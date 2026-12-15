namespace ClickIt.Features.Click.Application;

internal sealed class UltimatumHoverPreview(UltimatumAutomationServiceDependencies dependencies)
{
    private const int HoverPollMs = 20;
    private const int HoverWaitLimitMs = 100;
    private readonly Lock _stateLock = new();
    private readonly long[] _addresses = new long[3];
    private readonly string?[] _names = new string?[3];
    private long _panelAddress;
    private int _count;
    private int _nextProbe;
    private long _lastManuallyHoveredAddress;
    private List<UltimatumPanelOptionPreview> _choices = [];
    private bool _preserveSelection;
    private bool _dispatchingFreshProbe;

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
        _preserveSelection = preserveSelection;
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

    internal bool TryProbeDuringClick(bool allowWhenPaused, Func<bool> canClick, Action<bool, Vector2> handleChoices, Action<List<UltimatumPanelOptionPreview>> publish)
    {
        if (dependencies.CursorInteractionLock is not object inputLock)
            return false;

        lock (_stateLock)
        {
            if ((HostGame.IsPoE2 && !dependencies.Settings.IsInitialUltimatumClickEnabled())
                || _count != 3 || _nextProbe >= _count || _lastManuallyHoveredAddress != 0
                || (allowWhenPaused && _panelAddress == 0 && !HostGame.IsPoE2)
                || !Monitor.TryEnter(inputLock))
                return false;

            try
            {
                bool CanProbe() => (!HostGame.IsPoE2 || dependencies.Settings.IsInitialUltimatumClickEnabled()) && canClick();
                if (!CanProbe())
                    return false;

                UltimatumPanel? panel = null;
                bool panelVisible = !HostGame.IsPoE2 && UltimatumPanelUiQuery.TryGetVisiblePanel(
                    dependencies.GameController, logFailures: false, static _ => { }, out panel);
                if ((panelVisible ? panel?.Address ?? 0 : 0) != _panelAddress
                    || (dependencies.Settings.ShowUltimatumOptionOverlay?.Value != true
                        && !(panelVisible ? dependencies.Settings.IsOtherUltimatumClickEnabled() : dependencies.Settings.IsInitialUltimatumClickEnabled()))
                    || Keyboard.IsHostKeyDown(Keys.LButton) || Keyboard.IsHostKeyDown(Keys.RButton)
                    || !Mouse.GetCursorPos(out Mouse.POINT original))
                    return false;

                RectangleF window = GameWindowRectResolver.Resolve(dependencies.GameController);
                if (!IsInside(window, original))
                    return false;

                Mouse.POINT current = original;
                try
                {
                    for (int slot = 0; slot < _count; slot++)
                    {
                        _names[slot] = null;
                        if (!Probe(_choices[slot], slot, window, ref current, CanProbe))
                            return true;
                        publish(ApplyNames(_choices, _names, dependencies.Settings.GetUltimatumModifierPriority(), _preserveSelection));
                    }
                    IReadOnlyList<string> priorities = dependencies.Settings.GetUltimatumModifierPriority();
                    for (int slot = 0; slot < _count; slot++)
                    {
                        if (_names[slot] is string name && UltimatumModifierPriorityMatcher.GetModifierPriorityIndex(name, priorities) != int.MaxValue)
                            continue;
                        if (!Probe(_choices[slot], slot, window, ref current, CanProbe))
                            return true;
                        publish(ApplyNames(_choices, _names, priorities, _preserveSelection));
                    }
                    bool allResolved = AreProbedNamesResolved(_names, _count, priorities);
                    _nextProbe = allResolved && !HostGame.IsPoE2 ? _count : 0;
                    if (allResolved && CanProbe() && CursorStillAt(current.X, current.Y))
                    {
                        _dispatchingFreshProbe = true;
                        try
                        {
                            handleChoices(panelVisible, new Vector2(window.X, window.Y));
                        }
                        finally
                        {
                            _dispatchingFreshProbe = false;
                            if (HostGame.IsPoE2)
                            {
                                Array.Clear(_names);
                                _nextProbe = 0;
                            }
                        }
                        if (Mouse.GetCursorPos(out Mouse.POINT afterAction))
                            current = afterAction;
                    }
                }
                finally
                {
                    if (dependencies.GameController.Window?.IsForeground() == true && CursorStillAt(current.X, current.Y))
                        TryMoveCursor(original.X, original.Y);
                }
                return true;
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

    internal static bool AreProbedNamesResolved(string?[] names, int count, IReadOnlyList<string> priorities)
        => names.AsValueEnumerable().Take(count).All(name => name != null
            && UltimatumModifierPriorityMatcher.GetModifierPriorityIndex(name, priorities) != int.MaxValue);

    internal string ReadProbedModifier(long panelAddress, Element element)
    {
        lock (_stateLock)
        {
            if ((!HostGame.IsPoE2 || _dispatchingFreshProbe) && panelAddress == _panelAddress && element.Address != 0)
                for (int i = 0; i < _count; i++)
                    if (_addresses[i] == element.Address)
                        return _names[i] ?? string.Empty;
        }
        return string.Empty;
    }

    private bool Probe(UltimatumPanelOptionPreview choice, int slot, RectangleF window, ref Mouse.POINT current, Func<bool> canClick)
    {
        Element element = choice.Element;
        if (_addresses[slot] == 0 || !element.IsValid || !element.IsVisible)
            return false;

        RectangleF rect = element.GetClientRect();
        Vector2 point = rect.Center;
        int x = (int)MathF.Round(window.X + point.X);
        int y = (int)MathF.Round(window.Y + point.Y);
        string previousTooltip = UltimatumUiTreeResolver.ResolveKnownTooltipModifier(dependencies.GameController.IngameState?.UIHoverTooltip);
        if (rect.Width <= 0 || rect.Height <= 0 || !IsInside(window, new Mouse.POINT { X = x, Y = y })
            || !dependencies.IsClickableInEitherSpace(point, "Ultimatum")
            || dependencies.GameController.Window?.IsForeground() != true
            || !CursorStillAt(current.X, current.Y) || !canClick() || !TryMoveCursor(x, y, canClick))
            return false;
        current = new Mouse.POINT { X = x, Y = y };
        long deadline = Environment.TickCount64 + HoverWaitLimitMs;
        ClickPipelineTiming.Sleep(HoverPollMs);
        while (dependencies.GameController.Window?.IsForeground() == true
            && CursorStillAt(x, y) && canClick()
            && element.IsValid && element.IsVisible)
        {
            if (AutoAuguryFatesClickService.IsHoverOnElement(dependencies.GameController.IngameState?.UIHoverElement, _addresses[slot]))
            {
                string attached = UltimatumUiTreeResolver.ReadAttachedModifierName(element);
                string tooltip = UltimatumUiTreeResolver.ResolveKnownTooltipModifier(dependencies.GameController.IngameState?.UIHoverTooltip);
                if (attached.Length > 0)
                    _names[slot] = attached;
                else if (tooltip.Length > 0 && !string.Equals(tooltip, previousTooltip, StringComparison.OrdinalIgnoreCase))
                    _names[slot] = tooltip;
                if (_names[slot] != null)
                    break;
            }
            if (Environment.TickCount64 >= deadline)
                break;
            ClickPipelineTiming.Sleep(HoverPollMs);
        }
        return dependencies.GameController.Window?.IsForeground() == true && CursorStillAt(x, y) && canClick();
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
            if (names[i] is string name)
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

    private bool TryMoveCursor(int x, int y, Func<bool>? canMove = null)
    {
        if (dependencies.DispatchInput == null)
            return (!HostGame.IsPoE2 || canMove?.Invoke() != false) && Mouse.SetCursorPos(x, y);
        bool moved = false;
        return dependencies.DispatchInput(() =>
        {
            if (!HostGame.IsPoE2 || canMove?.Invoke() != false)
                moved = Mouse.SetCursorPos(x, y);
        }) && moved;
    }

    private static bool IsInside(RectangleF window, Mouse.POINT cursor)
        => cursor.X >= window.Left && cursor.X < window.Right && cursor.Y >= window.Top && cursor.Y < window.Bottom;
}
