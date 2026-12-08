using ClickIt.Platforms.PoE2;

namespace ClickIt
{
    public partial class ClickIt
    {
        private PoE2CoroutineRunner? _coroutineRunner;
        private bool _deferredCoroutineCleanup;

        private void OnHostLoad()
        {
            var runner = new PoE2CoroutineRunner(TimeProvider.System, error => LogError($"[Scheduler] {error}"));
            try
            {
                PoE2CoroutineRuntime.Bind(runner);
                _coroutineRunner = runner;
                runner.StartBackground();
            }
            catch
            {
                PoE2CoroutineRuntime.Unbind(runner);
                _coroutineRunner = null;
                runner.Dispose();
                throw;
            }
        }

        private void OnHostShutdown()
        {
            if (_deferredCoroutineCleanup)
                return;
            PoE2CoroutineRunner? runner = _coroutineRunner;
            _coroutineRunner = null;
            if (runner == null)
                return;
            PoE2CoroutineRuntime.Unbind(runner);
            runner.Dispose();
        }

        internal bool DeferShutdownIfWorkersRunning(Action cleanup)
        {
            PoE2CoroutineRunner? runner = _coroutineRunner;
            if (runner == null)
                return false;

            runner.Stop();
            if (runner.WaitForWorkers(TimeSpan.Zero))
                return false;

            _deferredCoroutineCleanup = true;
            _ = Task.Run(() =>
            {
                while (!runner.WaitForWorkers(TimeSpan.FromSeconds(1))) { }
                lock (_platformLifecycleLock)
                {
                    try { cleanup(); }
                    finally
                    {
                        _deferredCoroutineCleanup = false;
                        OnHostShutdown();
                    }
                }
            });
            return true;
        }

        public override void Tick()
        {
            Interlocked.Exchange(ref State.Runtime.LastPoE2TickAtMs, Environment.TickCount64);
            lock (_platformLifecycleLock)
            {
                if (State.Runtime.IsShuttingDown)
                    return;
                PluginInputHost.Tick(State, Settings, GameController);
                ExileCorePerformanceApplier.ApplyPending();
            }
        }
    }
}
