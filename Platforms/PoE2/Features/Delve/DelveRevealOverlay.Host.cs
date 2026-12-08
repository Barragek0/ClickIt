namespace ClickIt.Features.Delve;

internal sealed partial class DelveRevealOverlay
{
    // ExileAPI2 does not expose the PoE1 subterranean chart API.
    private void RefreshChart(OverlayRefreshContext ctx)
    {
        _rememberedStops = [];
        ClearChart();
    }
}
