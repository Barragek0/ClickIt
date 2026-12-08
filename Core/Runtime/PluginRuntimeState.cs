namespace ClickIt.Core.Runtime
{
    public sealed class PluginRuntimeState
    {
        public Coroutine? AltarCoroutine { get; set; }
        public Coroutine? ClickLabelCoroutine { get; set; }
        public Coroutine? ManualUiHoverCoroutine { get; set; }
        public Coroutine? AreaBlockedUiRefreshCoroutine { get; set; }
        public Coroutine? DelveFlareCoroutine { get; set; }
        public Coroutine? LinkAutomationCoroutine { get; set; }
        public Coroutine? GameStateDumpCoroutine { get; set; }
        public Stopwatch LastRenderTimer { get; } = new();
        public Stopwatch LastTickTimer { get; } = new();
        public Stopwatch Timer { get; } = new();
        public Stopwatch SecondTimer { get; } = new();
        public bool WorkFinished { get; set; }
        public bool IsShuttingDown { get; set; }
        internal string FlareDebug { get; set; } = "No flare evaluation recorded";
        internal bool DumpAllHotkeyWasDown { get; set; }
        internal long LastPoE2TickAtMs;
    }
}
