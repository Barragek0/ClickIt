using System.Collections;
using ClickIt.Core.Runtime.Scheduling;

namespace ClickIt.Core.Runtime.Scheduling
{
    // Coroutines don't exist in PoE2, but we can emulate them with a multi-threaded scheduler and a state machine.
    public sealed class PoE2Coroutine(IEnumerator work, object owner, string name, bool autoStart = true)
    {
        private readonly object _gate = new();
        private readonly IEnumerator _work = work ?? throw new ArgumentNullException(nameof(work));
        private IPluginTaskHandle? _handle;
        private PoE2PluginTaskScheduler? _scheduler;
        private PoE2CoroutinePriority _priority;
        private bool _running = autoStart;
        private bool _finished;
        private Action? _wake;
        private int _dlrSection;
        private long _sleepTicks;

        public string Name { get; } = name ?? throw new ArgumentNullException(nameof(name));
        public object Owner { get; } = owner ?? throw new ArgumentNullException(nameof(owner));
        public PoE2CoroutinePriority Priority
        {
            get { lock (_gate) return _priority; }
            set
            {
                lock (_gate)
                {
                    _priority = value;
                    if (_handle != null)
                        _scheduler?.SetHighPriority(_handle, value == PoE2CoroutinePriority.High);
                }
            }
        }

        public bool IsDone
        {
            get
            {
                lock (_gate)
                    return _handle == null
                        ? _finished
                        : !_handle.IsExecuting && (_handle.State is PluginTaskState.Completed or PluginTaskState.Cancelled or PluginTaskState.Faulted);
            }
        }

        internal bool IsExecuting
        {
            get { lock (_gate) return _handle?.IsExecuting == true; }
        }

        internal void Attach(PoE2PluginTaskScheduler scheduler, Action? wake = null)
        {
            lock (_gate)
            {
                if (_handle != null || _finished)
                    throw new InvalidOperationException("Coroutine is already registered or finished.");
                _handle = scheduler.ScheduleNamed(Name, () => _work, ShouldYield, PreserveThreadContext, DisposeUnstartedWork);
                _scheduler = scheduler;
                _wake = wake;
                scheduler.SetHighPriority(_handle, _priority == PoE2CoroutinePriority.High);
                if (!_running)
                    _handle.Pause();
            }
        }

        private bool ShouldYield()
        {
            lock (_gate)
                return !_running || _finished;
        }

        private IEnumerator<TimeSpan> PreserveThreadContext(IEnumerator<TimeSpan> iterator)
        {
            try
            {
                while (true)
                {
                    bool hasNext;
                    TimeSpan current = default;
                    EnterThreadContext(out int previousSection, out long previousSleepTicks);
                    try
                    {
                        hasNext = iterator.MoveNext();
                        if (hasNext)
                            current = iterator.Current;
                    }
                    finally { LeaveThreadContext(previousSection, previousSleepTicks); }
                    if (!hasNext)
                        yield break;
                    yield return current;
                }
            }
            finally
            {
                EnterThreadContext(out int previousSection, out long previousSleepTicks);
                try { iterator.Dispose(); }
                finally { LeaveThreadContext(previousSection, previousSleepTicks); }
            }
        }

        private void EnterThreadContext(out int previousSection, out long previousSleepTicks)
        {
            previousSection = DynamicAccess.CurrentDlrSection;
            previousSleepTicks = ClickPipelineTiming.CurrentSleepTicks;
            DynamicAccess.CurrentDlrSection = _dlrSection;
            ClickPipelineTiming.CurrentSleepTicks = _sleepTicks;
        }

        private void LeaveThreadContext(int previousSection, long previousSleepTicks)
        {
            _dlrSection = DynamicAccess.CurrentDlrSection;
            _sleepTicks = ClickPipelineTiming.CurrentSleepTicks;
            DynamicAccess.CurrentDlrSection = previousSection;
            ClickPipelineTiming.CurrentSleepTicks = previousSleepTicks;
        }

        private void DisposeUnstartedWork()
        {
            EnterThreadContext(out int previousSection, out long previousSleepTicks);
            try { (_work as IDisposable)?.Dispose(); }
            finally { LeaveThreadContext(previousSection, previousSleepTicks); }
        }

        public void Pause()
        {
            lock (_gate)
            {
                _running = false;
                _handle?.Pause();
            }
        }

        public void Resume()
        {
            Action? wake;
            lock (_gate)
            {
                _running = true;
                _handle?.Resume();
                wake = _wake;
            }
            wake?.Invoke();
        }

        // Only callers at a completed step boundary may discard its pending wait.
        internal void ResumeImmediately(bool allowScheduled = false)
        {
            Action? wake;
            lock (_gate)
            {
                _running = true;
                if (_handle != null)
                    _scheduler?.ResumeImmediately(_handle, allowScheduled);
                wake = _wake;
            }
            wake?.Invoke();
        }

        public bool Done()
        {
            IPluginTaskHandle? handle;
            lock (_gate)
            {
                if (_finished)
                    return false;
                _finished = true;
                handle = _handle;
            }
            // Cancellation may dispose user iterators; do not hold the coroutine lock.
            if (handle != null)
                return handle.Cancel();
            DisposeUnstartedWork();
            return true;
        }
    }

    public enum PoE2CoroutinePriority
    {
        Normal,
        High
    }
}
