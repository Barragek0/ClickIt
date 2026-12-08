using System.Collections;
using ClickIt.Platforms.Contracts;

namespace ClickIt.Platforms.PoE2
{
    // This is the part of the PoE1 coroutine contract used by ClickIt. The
    // actual iterator execution and cancellation remain owned by the scheduler.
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

        internal void Attach(PoE2PluginTaskScheduler scheduler, Action? wake = null)
        {
            lock (_gate)
            {
                if (_handle != null || _finished)
                    throw new InvalidOperationException("Coroutine is already registered or finished.");
                _handle = scheduler.ScheduleNamed(Name, () => _work, ShouldYield);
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
            return handle?.Cancel() ?? true;
        }
    }

    public enum PoE2CoroutinePriority
    {
        Normal,
        High
    }
}
