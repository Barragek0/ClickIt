namespace ClickIt.Shared.Game
{
    internal static class HostUi
    {
        internal static object? GetDelveChart(GameController? controller)
        {
#if CLICKIT_POE2
            return null;
#else
            return controller?.IngameState?.IngameUi?.DelveWindow;
#endif
        }
    }
}
