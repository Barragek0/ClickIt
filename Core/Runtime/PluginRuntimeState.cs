namespace ClickIt.Core.Runtime
{
    public sealed class PluginRuntimeState
    {
        private volatile bool _workFinished;
        private volatile bool _isShuttingDown;
        private readonly object _inputDispatchLock = new();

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
        public bool WorkFinished { get => _workFinished; set => _workFinished = value; }
        public bool IsShuttingDown
        {
            get => _isShuttingDown;
            set
            {
                if (value)
                    _isShuttingDown = true;
                lock (_inputDispatchLock)
                    _isShuttingDown = value;
            }
        }

        internal bool TryDispatchInput(Action input)
        {
            if (_isShuttingDown)
                return false;
            lock (_inputDispatchLock)
            {
                if (_isShuttingDown)
                    return false;
                input();
                return true;
            }
        }
        internal string FlareDebug { get; set; } = "No flare evaluation recorded";
        internal bool DumpAllHotkeyWasDown { get; set; }
        internal bool ClickInputWasActive { get; set; }
        internal long PendingClickActivationTimestamp;
        internal long LastPoE2TickAtMs;
    }
}
