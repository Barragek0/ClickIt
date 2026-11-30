namespace ClickIt.Features.Click.Application;

internal sealed class UltimatumHoverPreview(UltimatumAutomationServiceDependencies dependencies)
{
    private const int HoverSettleMs = 65;
    private readonly Lock _stateLock = new();
    private readonly long[] _addresses = new long[3];
    private readonly string?[] _names = new string?[3];
    private long _panelAddress;
    private int _count;
    private int _nextProbe;
    private long _lastManuallyHoveredAddress;
    private List<UltimatumPanelOptionPreview> _choices = [];

    internal List<UltimatumPanelOptionPreview> Resolve(
        List<UltimatumPanelOptionPreview> previews, long panelAddress, bool preserveSelection)
    {
        if (dependencies.CursorInteractionLock is not object inputLock)
            return previews;

        lock (_stateLock)
            return ResolvePassive(previews, panelAddress, preserveSelection, inputLock);
    }

    private List<UltimatumPanelOptionPreview> ResolvePassive(
        List<UltimatumPanelOptionPreview> previews, long panelAddress, bool preserveSelection, object inputLock)
    {
        _choices = previews;
        if (previews.Count is 0 or > 3)
        {
            _count = 0;
            return previews;
        }

        bool changed = _count != previews.Count || _panelAddress != panelAddress;
        for (int i = 0; i < previews.Count; i++)
            changed |= _addresses[i] != previews[i].Element.Address;
        if (changed)
        {
            _count = previews.Count;
            _panelAddress = panelAddress;
            _nextProbe = 0;
            _lastManuallyHoveredAddress = 0;
            Array.Clear(_names);
            for (int i = 0; i < _count; i++)
                _addresses[i] = previews[i].Element.Address;
        }

        if (!previews.Any(static choice => choice.PriorityIndex == int.MaxValue))
        {
            Array.Clear(_names);
            _nextProbe = 0;
            return previews;
        }

        try
        {
            if (dependencies.GameController.Window?.IsForeground() == true && Monitor.TryEnter(inputLock))
            {
                try
                {
                    Element? hovered = dependencies.GameController.IngameState?.UIHoverElement;
                    long hoveredChoiceAddress = 0;
                    for (int i = 0; i < _count; i++)
                    {
                        if (AutoAuguryFatesClickService.IsHoverOnElement(hovered, _addresses[i]))
                        {
                            hoveredChoiceAddress = _addresses[i];
                            if (hoveredChoiceAddress == _lastManuallyHoveredAddress)
                                ReadTooltip(previews[i].Element, i);
                            break;
                        }
                    }
                    _lastManuallyHoveredAddress = hoveredChoiceAddress;
                }
                finally
                {
                    Monitor.Exit(inputLock);
                }
            }
        }
        catch (Exception ex)
        {
            dependencies.DebugLog(() => $"Ultimatum hover preview unavailable: {ex.GetType().Name}");
        }

        return ApplyNames(previews, _names, dependencies.Settings.GetUltimatumModifierPriority(), preserveSelection);
    }

    internal bool TryProbeDuringClick(bool allowWhenPaused, Func<bool> canClick)
    {
        if (dependencies.CursorInteractionLock is not object inputLock)
            return false;

        lock (_stateLock)
        {
            if (_nextProbe >= _count || _lastManuallyHoveredAddress != 0
                || !_choices.Any(static choice => choice.PriorityIndex == int.MaxValue)
                || !_names.Any(static name => name == null) || (allowWhenPaused && _panelAddress == 0)
                || !Monitor.TryEnter(inputLock))
                return false;

            try
            {
                if (!canClick())
                    return false;

                bool panelVisible = UltimatumPanelUiQuery.TryGetVisiblePanel(
                    dependencies.GameController, logFailures: false, static _ => { }, out UltimatumPanel? panel);
                if ((panelVisible ? panel?.Address ?? 0 : 0) != _panelAddress
                    || (dependencies.Settings.ShowUltimatumOptionOverlay?.Value != true
                        && !(panelVisible ? dependencies.Settings.IsOtherUltimatumClickEnabled() : dependencies.Settings.IsInitialUltimatumClickEnabled()))
                    || Input.GetKeyState(Keys.LButton) || Input.GetKeyState(Keys.RButton)
                    || !Mouse.GetCursorPos(out Mouse.POINT original))
                    return false;

                RectangleF window = GameWindowRectResolver.Resolve(dependencies.GameController);
                if (!IsInside(window, original))
                    return false;

                int slot = _nextProbe++;
                return Probe(_choices[slot], slot, window, original, canClick);
            }
            catch (Exception ex)
            {
                dependencies.DebugLog(() => $"Ultimatum hover probe unavailable: {ex.GetType().Name}");
                return false;
            }
            finally
            {
                Monitor.Exit(inputLock);
            }
        }
    }

    internal string ReadProbedModifier(long panelAddress, Element element)
    {
        lock (_stateLock)
        {
            if (panelAddress == _panelAddress && element.Address != 0)
                for (int i = 0; i < _count; i++)
                    if (_addresses[i] == element.Address)
                        return _names[i] ?? string.Empty;
        }
        return string.Empty;
    }

    private bool Probe(UltimatumPanelOptionPreview choice, int slot, RectangleF window, Mouse.POINT original, Func<bool> canClick)
    {
        Element element = choice.Element;
        if (_addresses[slot] == 0 || !element.IsValid || !element.IsVisible)
            return false;

        RectangleF rect = element.GetClientRect();
        Vector2 point = rect.Center;
        int x = (int)MathF.Round(window.X + point.X);
        int y = (int)MathF.Round(window.Y + point.Y);
        if (rect.Width <= 0 || rect.Height <= 0 || !IsInside(window, new Mouse.POINT { X = x, Y = y })
            || !dependencies.IsClickableInEitherSpace(point, "Ultimatum")
            || dependencies.GameController.Window?.IsForeground() != true
            || !CursorStillAt(original.X, original.Y) || !canClick() || !Mouse.SetCursorPos(x, y))
            return false;

        try
        {
            ClickPipelineTiming.Sleep(HoverSettleMs);
            if (dependencies.GameController.Window?.IsForeground() == true
                && CursorStillAt(x, y) && canClick()
                && element.IsValid && element.IsVisible
                && AutoAuguryFatesClickService.IsHoverOnElement(dependencies.GameController.IngameState?.UIHoverElement, _addresses[slot]))
                ReadTooltip(element, slot);
        }
        finally
        {
            if (dependencies.GameController.Window?.IsForeground() == true && CursorStillAt(x, y))
                Mouse.SetCursorPos(original.X, original.Y);
        }

        return true;
    }

    private void ReadTooltip(Element element, int slot)
    {
        Element? globalTooltip = dependencies.GameController.IngameState?.UIHoverTooltip;
        string name = UltimatumUiTreeResolver.ReadHoveredModifierName(element, globalTooltip);
        if (name.Length > 0)
            _names[slot] = name;
    }

    internal static List<UltimatumPanelOptionPreview> ApplyNames(
        List<UltimatumPanelOptionPreview> previews, IReadOnlyList<string?> names, IReadOnlyList<string> priorities, bool preserveSelection)
    {
        List<UltimatumPanelOptionPreview>? updated = null;
        int best = -1;
        int bestPriority = int.MaxValue;
        for (int i = 0; i < previews.Count; i++)
        {
            UltimatumPanelOptionPreview preview = previews[i];
            if (preview.PriorityIndex == int.MaxValue && names[i] is string name)
            {
                int rank = UltimatumModifierPriorityMatcher.GetModifierPriorityIndex(name, priorities);
                if (rank != int.MaxValue)
                {
                    updated ??= [.. previews];
                    preview = updated[i] = new(preview.Rect, preview.Element, name, rank, preview.IsSelected);
                }
            }

            if (preview.PriorityIndex < bestPriority)
            {
                best = i;
                bestPriority = preview.PriorityIndex;
            }
        }

        if (updated == null)
            return previews;
        if (!preserveSelection)
            for (int i = 0; i < updated.Count; i++)
            {
                UltimatumPanelOptionPreview preview = updated[i];
                updated[i] = new(preview.Rect, preview.Element, preview.ModifierName, preview.PriorityIndex, i == best);
            }
        return updated;
    }

    private static bool CursorStillAt(int x, int y)
        => Mouse.GetCursorPos(out Mouse.POINT cursor) && cursor.X == x && cursor.Y == y;

    private static bool IsInside(RectangleF window, Mouse.POINT cursor)
        => cursor.X >= window.Left && cursor.X < window.Right && cursor.Y >= window.Top && cursor.Y < window.Bottom;
}
