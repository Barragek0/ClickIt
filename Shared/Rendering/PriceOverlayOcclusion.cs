namespace ClickIt.Shared.Rendering;

internal sealed record PriceOverlayOcclusion(bool HideAll, RectangleF LeftPanel = default, RectangleF RightPanel = default)
{
    internal bool HasSidePanels => LeftPanel.Width > 0 || RightPanel.Width > 0;

    internal bool Covers(RectangleF bounds, float padding = 0f)
    {
        if (HideAll) return true;
        if (!HasSidePanels) return false;
        if (padding > 0f)
            bounds = new(bounds.Left - padding, bounds.Top - padding, bounds.Width + 2f * padding, bounds.Height + 2f * padding);
        return (LeftPanel.Width > 0 && LeftPanel.Intersects(bounds)) || (RightPanel.Width > 0 && RightPanel.Intersects(bounds));
    }

    internal static bool ShouldHideAll(UiBlockingState state)
        => !state.Unreadable && InputHandler.ResolveUiBlockingReason(state, otherUltimatumClickEnabled: false) != null;

    internal static PriceOverlayOcclusion? Capture(GameController controller)
    {
        try
        {
            var ui = controller.IngameState?.IngameUi;
            if (GameInputSafety.TryReadEscapeState(controller.Game, out bool escape) && escape
                || ShouldHideAll(InputHandler.CaptureUiBlockingState(ui)))
                return new(true);
            RectangleF left = ReadPanel(ui?.OpenLeftPanel), right = ReadPanel(ui?.OpenRightPanel);
            return left.Width > 0 || right.Width > 0 ? new(false, left, right) : null;
        }
        catch { return null; }
    }

    private static RectangleF ReadPanel(Element? panel)
        => panel is { Address: not 0, IsValid: true, IsVisible: true } && LabelGeometry.TryGetElementRect(panel, out RectangleF bounds)
            ? bounds : default;
}
