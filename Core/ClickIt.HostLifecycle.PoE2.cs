using ClickIt.Core.Runtime.Scheduling;

namespace ClickIt
{
    public partial class ClickIt
    {
        private PoE2CoroutineRunner? _coroutineRunner;
        private PoE2CoroutineRunner? _pendingCoroutineRunner;
        private bool _deferredCoroutineCleanup;
        private bool _runnerAwaitingPredecessor;
        private bool _deferredInitialiseFailed;
        private ClickItSettings? _deferredInitialiseSettings;
        private int _dependencyResolverLeases;

        private void OnHostLoad()
        {
            lock (_platformLifecycleLock)
            {
                if ((_coroutineRunner != null && !_deferredCoroutineCleanup) || _pendingCoroutineRunner != null)
                    throw new InvalidOperationException("This PoE2 plugin instance has not completed its previous shutdown.");

                _deferredInitialiseFailed = false;
                var runner = new PoE2CoroutineRunner(TimeProvider.System, error => LogError($"[Scheduler] {error}"));
                try
                {
                    global::ClickIt.Core.Bootstrap.EmbeddedDependencyLoader.Acquire();
                    _dependencyResolverLeases++;
                    _runnerAwaitingPredecessor = _deferredCoroutineCleanup || !PoE2CoroutineRuntime.TryBindAfterShutdown(runner);
                    if (_runnerAwaitingPredecessor)
                        _pendingCoroutineRunner = runner;
                    else
                    {
                        _coroutineRunner = runner;
                        runner.StartBackground();
                    }
                }
                catch
                {
                    PoE2CoroutineRuntime.Unbind(runner);
                    if (ReferenceEquals(_coroutineRunner, runner))
                        _coroutineRunner = null;
                    _pendingCoroutineRunner = null;
                    _runnerAwaitingPredecessor = false;
                    runner.Dispose();
                    ReleaseDependencyResolver();
                    throw;
                }
            }
        }

        private void OnHostShutdown()
        {
            if (_deferredCoroutineCleanup)
                return;
            PoE2CoroutineRunner? runner = _coroutineRunner;
            _coroutineRunner = null;
            try
            {
                if (runner != null)
                {
                    PoE2CoroutineRuntime.Unbind(runner);
                    runner.Dispose();
                }
            }
            finally { ReleaseDependencyResolver(); }
        }

        private void CancelPendingHostStartup()
        {
            PoE2CoroutineRunner? runner = _pendingCoroutineRunner;
            _pendingCoroutineRunner = null;
            _runnerAwaitingPredecessor = false;
            _deferredInitialiseSettings = null;
            try { runner?.Dispose(); }
            finally { ReleaseDependencyResolver(); }
        }

        private void ReleaseDependencyResolver()
        {
            if (_dependencyResolverLeases == 0)
                return;
            _dependencyResolverLeases--;
            global::ClickIt.Core.Bootstrap.EmbeddedDependencyLoader.Release();
        }

        private bool DeferInitialiseForPreviousRunner(ClickItSettings settings)
        {
            lock (_platformLifecycleLock)
            {
                if (!_runnerAwaitingPredecessor)
                    return false;
                _deferredInitialiseSettings = settings;
                return true;
            }
        }

        private bool TryStartPendingRunner()
        {
            if (!_runnerAwaitingPredecessor)
                return true;

            PoE2CoroutineRunner runner = _pendingCoroutineRunner
                ?? throw new InvalidOperationException("The pending PoE2 coroutine runner is unavailable.");
            if (!PoE2CoroutineRuntime.TryBindAfterShutdown(runner))
                return false;

            _runnerAwaitingPredecessor = false;
            _pendingCoroutineRunner = null;
            _coroutineRunner = runner;
            State.Runtime.IsShuttingDown = false;
            runner.StartBackground();
            if (_deferredInitialiseSettings is { } settings)
            {
                _deferredInitialiseSettings = null;
                try
                {
                    PluginLifecycleCoordinator.Initialise(this, settings);
                }
                catch (Exception error)
                {
                    _deferredInitialiseFailed = true;
                    State.Runtime.IsShuttingDown = true;
                    try { PluginLifecycleCoordinator.Shutdown(this, settings); }
                    catch (Exception cleanupError)
                    {
                        try { LogError($"[Startup] Cleanup after deferred initialization failed: {cleanupError}"); }
                        catch { }
                    }
                    finally { OnHostShutdown(); }
                    try { LogError($"[Startup] Deferred initialization failed: {error}"); }
                    catch { }
                    return false;
                }
            }
            return true;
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
                if (State.Runtime.IsShuttingDown && !_runnerAwaitingPredecessor)
                    return;
                if (!TryStartPendingRunner())
                    return;
                PluginInputHost.Tick(State, Settings, GameController);
                ExileCorePerformanceApplier.ApplyPending();
            }
        }
    }
}
