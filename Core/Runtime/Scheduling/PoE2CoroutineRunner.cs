namespace ClickIt.Core.Runtime.Scheduling
{
    // Registration and pumping use one gate so a newly registered paused
    // coroutine cannot execute between registration and its initial pause.
    internal sealed class PoE2CoroutineRunner : IDisposable
    {
        private readonly object _gate = new();
        private readonly PoE2PluginTaskScheduler _scheduler;
        private readonly List<PoE2Coroutine> _coroutines = [];
        private readonly AutoResetEvent _wake = new(false);
        private readonly CancellationTokenSource _shutdown = new();
        private Task? _dispatcher;
        private readonly Action _workerFinished;
        private bool _disposed;
        private int _resourcesReleased;

        internal PoE2CoroutineRunner(TimeProvider time, Action<Exception>? reportError = null)
        {
            _scheduler = new(time, reportError);
            _workerFinished = Wake;
        }

        internal bool IsStopping
        {
            get { lock (_gate) return _disposed; }
        }

        internal PoE2Coroutine[] Coroutines
        {
            get
            {
                lock (_gate)
                {
                    _coroutines.RemoveAll(static coroutine => coroutine.IsDone);
                    return [.. _coroutines];
                }
            }
        }

        internal PoE2Coroutine Run(PoE2Coroutine coroutine)
        {
            ArgumentNullException.ThrowIfNull(coroutine);
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                _coroutines.RemoveAll(static existing => existing.IsDone);
                coroutine.Attach(_scheduler, Wake);
                _coroutines.Add(coroutine);
                _wake.Set();
                return coroutine;
            }
        }

        internal void StartBackground()
        {
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                _dispatcher ??= Task.Run(DispatchLoop);
            }
        }

        private void DispatchLoop()
        {
            while (!_shutdown.IsCancellationRequested)
            {
                lock (_gate)
                {
                    if (!_disposed)
                        _scheduler.AdvanceConcurrent(maximumWorkers: 4, _workerFinished);
                }
                _wake.WaitOne(_scheduler.GetNextWakeMilliseconds(maximumWorkers: 4));
            }
        }

        private void Wake()
        {
            lock (_gate)
            {
                if (!_disposed)
                    _wake.Set();
            }
        }

        internal int Advance()
        {
            lock (_gate)
                return _disposed ? 0 : _scheduler.Advance();
        }

        internal void Stop()
        {
            lock (_gate)
            {
                if (_disposed)
                    return;
                _disposed = true;
                _shutdown.Cancel();
                _wake.Set();
                _coroutines.Clear();
            }
            _scheduler.Dispose();
        }

        internal bool WaitForWorkers(TimeSpan timeout) => _scheduler.WaitForBackgroundWorkers(timeout);

        public void Dispose()
        {
            Stop();
            Task? dispatcher = _dispatcher;
            try { dispatcher?.Wait(TimeSpan.FromSeconds(2)); }
            catch (AggregateException) { }
            _scheduler.WaitForBackgroundWorkers(TimeSpan.FromSeconds(2));

            // The dispatcher can still be inside WaitOne after a timed-out wait.
            // Its continuation owns the handles until that loop has exited.
            if (dispatcher == null || dispatcher.IsCompleted)
                ReleaseResources();
            else
                _ = dispatcher.ContinueWith(_ => ReleaseResources(), CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        private void ReleaseResources()
        {
            if (Interlocked.Exchange(ref _resourcesReleased, 1) != 0)
                return;
            _wake.Dispose();
            _shutdown.Dispose();
        }
    }
}
