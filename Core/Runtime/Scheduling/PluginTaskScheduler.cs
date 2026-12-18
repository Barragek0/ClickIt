namespace ClickIt.Core.Runtime.Scheduling
{
    /// <summary>Host-independent scheduler for ordinary tasks driven by an explicit callback.</summary>
    internal sealed class PluginTaskScheduler : IPluginTaskScheduler
    {
        private readonly object _gate = new();
        private readonly LinkedList<WorkItem> _tasks = new();
        private readonly TimeProvider _time;
        private readonly Action<Exception>? _reportError;
        private readonly int _maximumCandidatesPerPump;
        private bool _disposed;
        private bool _pumping;
        private long _pumpNumber;
        private int _backgroundWorkers;

        internal PluginTaskScheduler(TimeProvider time, Action<Exception>? reportError = null, int maximumCandidatesPerPump = 64)
        {
            ArgumentNullException.ThrowIfNull(time);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumCandidatesPerPump);
            _time = time;
            _reportError = reportError;
            _maximumCandidatesPerPump = maximumCandidatesPerPump;
        }

        internal bool IsDisposed
        {
            get
            {
                lock (_gate)
                    return _disposed;
            }
        }

        public IPluginTaskHandle Schedule(Func<IEnumerator<TimeSpan>> work)
            => Schedule(work, onAbandoned: null);

        internal IPluginTaskHandle Schedule(Func<IEnumerator<TimeSpan>> work, Action? onAbandoned)
        {
            ArgumentNullException.ThrowIfNull(work);
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                var task = new WorkItem(this, work, _pumpNumber + 1) { OnAbandoned = onAbandoned };
                task.Node = _tasks.AddLast(task);
                return task;
            }
        }

        internal void SetHighPriority(IPluginTaskHandle handle, bool high)
        {
            lock (_gate)
            {
                if (handle is not WorkItem task || !ReferenceEquals(task.Scheduler, this) ||
                    task.Node == null || task.HighPriority == high)
                    return;

                task.HighPriority = high;
                LinkedListNode<WorkItem> node = task.Node;
                _tasks.Remove(node);
                if (high)
                {
                    LinkedListNode<WorkItem>? next = _tasks.First;
                    while (next != null && next.Value.HighPriority)
                        next = next.Next;
                    if (next != null)
                        _tasks.AddBefore(next, node);
                    else
                        _tasks.AddLast(node);
                }
                else
                    _tasks.AddLast(node);
            }
        }

        internal int Advance()
        {
            int candidates;
            lock (_gate)
            {
                if (_disposed || _pumping)
                    return 0;

                _pumping = true;
                _pumpNumber++;
                candidates = SystemMath.Min(_tasks.Count, _maximumCandidatesPerPump);
            }

            int advanced = 0;
            try
            {
                while (candidates-- > 0)
                {
                    WorkItem task;
                    lock (_gate)
                    {
                        if (_disposed || _tasks.First == null)
                            break;

                        // Rotate the head so every registered task eventually gets a turn.
                        LinkedListNode<WorkItem> node = _tasks.First;
                        _tasks.RemoveFirst();
                        _tasks.AddLast(node);
                        task = node.Value;

                        if (task.StateUnsafe != PluginTaskState.Scheduled || task.Executing || task.EarliestPump > _pumpNumber ||
                            RemainingDelay(task) > TimeSpan.Zero)
                            continue;

                        task.Executing = true;
                        task.EarliestPump = _pumpNumber + 1;
                        task.Delay = TimeSpan.Zero;
                    }

                    // Do not hold the state lock while calling arbitrary ordinary work.
                    AdvanceOne(task);
                    advanced++;
                }
            }
            finally
            {
                lock (_gate)
                    _pumping = false;
            }

            return advanced;
        }

        internal int AdvanceConcurrent(int maximumWorkers, Action? onWorkerFinished = null)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumWorkers);
            List<WorkItem> ready = [];
            lock (_gate)
            {
                if (_disposed || _pumping)
                    return 0;

                _pumpNumber++;
                int candidates = SystemMath.Min(_tasks.Count, _maximumCandidatesPerPump);
                while (candidates-- > 0 && _backgroundWorkers < maximumWorkers && _tasks.First != null)
                {
                    LinkedListNode<WorkItem> node = _tasks.First;
                    _tasks.RemoveFirst();
                    _tasks.AddLast(node);
                    WorkItem task = node.Value;
                    if (task.StateUnsafe != PluginTaskState.Scheduled || task.Executing || task.EarliestPump > _pumpNumber
                        || RemainingDelay(task) > TimeSpan.Zero)
                        continue;

                    task.Executing = true;
                    task.EarliestPump = _pumpNumber + 1;
                    task.Delay = TimeSpan.Zero;
                    _backgroundWorkers++;
                    ready.Add(task);
                }
            }

            foreach (WorkItem task in ready)
            {
                bool queued = ThreadPool.UnsafeQueueUserWorkItem(static state =>
                {
                    WorkItem item = state.Task;
                    try { item.Scheduler.AdvanceOne(item); }
                    finally
                    {
                        lock (item.Scheduler._gate)
                        {
                            item.Scheduler._backgroundWorkers--;
                            Monitor.PulseAll(item.Scheduler._gate);
                        }
                        state.Notify?.Invoke();
                    }
                }, (Task: task, Notify: onWorkerFinished), preferLocal: false);
                if (!queued)
                {
                    PendingCleanup cleanup = default;
                    lock (_gate)
                    {
                        task.Executing = false;
                        if (task.StateUnsafe == PluginTaskState.Cancelled)
                            cleanup = TakeCleanup(task);
                    }
                    DisposeCleanup(cleanup);
                    lock (_gate)
                    {
                        _backgroundWorkers--;
                        Monitor.PulseAll(_gate);
                    }
                    Report(new InvalidOperationException("Unable to queue a background coroutine step."));
                }
            }
            return ready.Count;
        }

        internal int GetNextWakeMilliseconds(int maximumWorkers)
        {
            lock (_gate)
            {
                if (_disposed || _backgroundWorkers >= maximumWorkers)
                    return 100;

                double delay = 100;
                foreach (WorkItem task in _tasks)
                {
                    if (task.StateUnsafe != PluginTaskState.Scheduled || task.Executing)
                        continue;
                    TimeSpan remaining = RemainingDelay(task);
                    if (remaining <= TimeSpan.Zero)
                        return 1;
                    delay = SystemMath.Min(delay, remaining.TotalMilliseconds);
                }
                return SystemMath.Clamp((int)SystemMath.Ceiling(delay), 1, 100);
            }
        }

        internal bool WaitForBackgroundWorkers(TimeSpan timeout)
        {
            Stopwatch elapsed = Stopwatch.StartNew();
            lock (_gate)
            {
                while (_backgroundWorkers > 0)
                {
                    TimeSpan remaining = timeout - elapsed.Elapsed;
                    if (remaining <= TimeSpan.Zero || !Monitor.Wait(_gate, remaining))
                        return _backgroundWorkers == 0;
                }
                return true;
            }
        }

        public void Dispose()
        {
            List<PendingCleanup> cleanup = [];
            lock (_gate)
            {
                if (_disposed)
                    return;

                _disposed = true;
                while (_tasks.First != null)
                {
                    WorkItem task = _tasks.First.Value;
                    Finish(task, PluginTaskState.Cancelled);
                    if (!task.Executing)
                        cleanup.Add(TakeCleanup(task));
                }
            }

            foreach (PendingCleanup item in cleanup)
                DisposeCleanup(item);
        }

        private void AdvanceOne(WorkItem task)
        {
            PendingCleanup cancelled = default;
            bool wasCancelled;
            lock (_gate)
            {
                wasCancelled = task.StateUnsafe == PluginTaskState.Cancelled;
                if (wasCancelled)
                {
                    task.Executing = false;
                    cancelled = TakeCleanup(task);
                }
                else if (task.StateUnsafe == PluginTaskState.Paused)
                {
                    task.Executing = false;
                    return;
                }
            }
            if (wasCancelled)
            {
                DisposeCleanup(cancelled);
                return;
            }
            IEnumerator<TimeSpan>? enumerator = task.Enumerator;
            bool hasNext = false;
            TimeSpan delay = TimeSpan.Zero;
            Exception? failure = null;
            try
            {
                enumerator ??= task.Factory!() ?? throw new InvalidOperationException("Ordinary task returned no enumerator.");
                hasNext = enumerator.MoveNext();
                if (hasNext)
                {
                    delay = enumerator.Current;
                    if (delay < TimeSpan.Zero)
                        throw new InvalidOperationException("Ordinary task delays cannot be negative.");
                }
            }
            catch (Exception error)
            {
                failure = error;
            }

            PendingCleanup cleanup = default;
            lock (_gate)
            {
                task.Executing = false;
                task.Factory = null;
                task.Enumerator = enumerator;
                if (enumerator != null)
                    task.OnAbandoned = null;
                if (task.StateUnsafe == PluginTaskState.Cancelled)
                {
                    cleanup = TakeCleanup(task);
                }
                else if (failure != null || !hasNext)
                {
                    Finish(task, failure == null ? PluginTaskState.Completed : PluginTaskState.Faulted);
                    cleanup = TakeCleanup(task);
                }
                else
                {
                    task.Delay = delay;
                    task.DelayStarted = _time.GetTimestamp();
                }
            }

            if (failure != null)
                Report(failure);
            DisposeCleanup(cleanup);
        }

        private TimeSpan RemainingDelay(WorkItem task)
        {
            if (task.Delay <= TimeSpan.Zero || task.StateUnsafe == PluginTaskState.Paused)
                return task.Delay;

            TimeSpan elapsed = _time.GetElapsedTime(task.DelayStarted, _time.GetTimestamp());
            return elapsed >= task.Delay ? TimeSpan.Zero : task.Delay - elapsed;
        }

        private bool Pause(WorkItem task)
        {
            lock (_gate)
            {
                if (task.StateUnsafe != PluginTaskState.Scheduled)
                    return false;

                task.Delay = RemainingDelay(task);
                task.StateUnsafe = PluginTaskState.Paused;
                return true;
            }
        }

        private bool Resume(WorkItem task)
        {
            lock (_gate)
            {
                if (task.StateUnsafe != PluginTaskState.Paused)
                    return false;

                task.DelayStarted = _time.GetTimestamp();
                task.StateUnsafe = PluginTaskState.Scheduled;
                task.EarliestPump = _pumpNumber + 1;
                return true;
            }
        }

        internal bool ResumeImmediately(IPluginTaskHandle handle, bool allowScheduled = false)
        {
            lock (_gate)
            {
                if (handle is not WorkItem task || !ReferenceEquals(task.Scheduler, this)
                    || (task.StateUnsafe != PluginTaskState.Paused
                        && !(allowScheduled && task.StateUnsafe == PluginTaskState.Scheduled && !task.Executing)))
                    return false;

                // A running iterator may still yield an input-safety delay; preserve it.
                if (!task.Executing)
                    task.Delay = TimeSpan.Zero;
                task.DelayStarted = _time.GetTimestamp();
                task.StateUnsafe = PluginTaskState.Scheduled;
                task.EarliestPump = _pumpNumber + 1;
                return true;
            }
        }

        private bool Cancel(WorkItem task)
        {
            PendingCleanup cleanup = default;
            lock (_gate)
            {
                if (task.StateUnsafe is not (PluginTaskState.Scheduled or PluginTaskState.Paused))
                    return false;

                Finish(task, PluginTaskState.Cancelled);
                if (!task.Executing)
                    cleanup = TakeCleanup(task);
            }

            DisposeCleanup(cleanup);
            return true;
        }

        private void Finish(WorkItem task, PluginTaskState state)
        {
            task.StateUnsafe = state;
            if (task.Node != null)
            {
                _tasks.Remove(task.Node);
                task.Node = null;
            }
        }

        private readonly record struct PendingCleanup(IEnumerator<TimeSpan>? Enumerator, Action? Abandoned);

        private static PendingCleanup TakeCleanup(WorkItem task)
        {
            PendingCleanup cleanup = new(task.Enumerator, task.Enumerator == null ? task.OnAbandoned : null);
            task.Enumerator = null;
            task.Factory = null;
            task.OnAbandoned = null;
            return cleanup;
        }

        private void DisposeCleanup(PendingCleanup cleanup)
        {
            try
            {
                cleanup.Enumerator?.Dispose();
                cleanup.Abandoned?.Invoke();
            }
            catch (Exception error) { Report(error); }
        }

        internal void Report(Exception error)
        {
            try { _reportError?.Invoke(error); }
            catch (Exception) { /* An ordinary diagnostic sink must not interrupt other tasks. */ }
        }

        private sealed class WorkItem(PluginTaskScheduler scheduler, Func<IEnumerator<TimeSpan>> factory, long earliestPump) : IPluginTaskHandle
        {
            internal PluginTaskScheduler Scheduler => scheduler;
            internal Func<IEnumerator<TimeSpan>>? Factory = factory;
            internal Action? OnAbandoned;
            internal IEnumerator<TimeSpan>? Enumerator;
            internal LinkedListNode<WorkItem>? Node;
            internal PluginTaskState StateUnsafe = PluginTaskState.Scheduled;
            internal bool Executing;
            internal bool HighPriority;
            internal long EarliestPump = earliestPump;
            internal long DelayStarted;
            internal TimeSpan Delay;

            public PluginTaskState State
            {
                get
                {
                    lock (scheduler._gate)
                        return StateUnsafe;
                }
            }

            public bool IsExecuting
            {
                get { lock (scheduler._gate) return Executing; }
            }

            public bool Pause() => scheduler.Pause(this);
            public bool Resume() => scheduler.Resume(this);
            public bool Cancel() => scheduler.Cancel(this);
        }
    }
}
