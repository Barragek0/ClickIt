using System.Collections;
using ClickIt.Core.Runtime.Scheduling;

namespace ClickIt.Core.Runtime.Scheduling
{
    /// <summary>Schedules the coroutine steps used by the PoE2 host.</summary>
    internal sealed class PoE2PluginTaskScheduler(TimeProvider time, Action<Exception>? reportError = null, int maximumCandidatesPerPump = 64) : IPluginTaskScheduler
    {
        private readonly PluginTaskScheduler _scheduler = new(time, reportError, maximumCandidatesPerPump);
        private readonly object _namesGate = new();
        private readonly Dictionary<string, IPluginTaskHandle> _namedTasks = new(StringComparer.Ordinal);
        private bool _disposed;

        public IPluginTaskHandle Schedule(Func<IEnumerator<TimeSpan>> work) => _scheduler.Schedule(work);
        internal void SetHighPriority(IPluginTaskHandle handle, bool high) => _scheduler.SetHighPriority(handle, high);
        internal bool ResumeImmediately(IPluginTaskHandle handle, bool allowScheduled = false) => _scheduler.ResumeImmediately(handle, allowScheduled);
        internal IPluginTaskHandle ScheduleNested(Func<IEnumerator> work, Func<bool>? shouldYield = null,
            Func<IEnumerator<TimeSpan>, IEnumerator<TimeSpan>>? wrap = null, Action? onAbandoned = null)
        {
            ArgumentNullException.ThrowIfNull(work);
            return _scheduler.Schedule(() =>
            {
                IEnumerator<TimeSpan> iterator = NestedPluginTask.Flatten(work(), ConvertYield, shouldYield);
                return wrap == null ? iterator : wrap(iterator);
            }, onAbandoned);
        }

        private static TimeSpan? ConvertYield(object value)
            => value is PoE2WaitTime wait ? TimeSpan.FromMilliseconds(wait.Milliseconds) : null;

        internal IPluginTaskHandle ScheduleNamed(string name, Func<IEnumerator> work, Func<bool>? shouldYield = null,
            Func<IEnumerator<TimeSpan>, IEnumerator<TimeSpan>>? wrap = null, Action? onAbandoned = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ArgumentNullException.ThrowIfNull(work);
            lock (_namesGate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                if (_namedTasks.TryGetValue(name, out var previous) && IsActive(previous))
                    throw new InvalidOperationException("An active task already uses this name.");

                if (_namedTasks.Count >= 64 && !_namedTasks.ContainsKey(name))
                {
                    foreach (string finished in _namedTasks.AsValueEnumerable().Where(static pair => !IsActive(pair.Value)).Select(static pair => pair.Key).ToArray())
                        _namedTasks.Remove(finished);
                    if (_namedTasks.Count >= 64)
                        throw new InvalidOperationException("The named task limit has been reached.");
                }
                var task = ScheduleNested(work, shouldYield, wrap, onAbandoned);
                _namedTasks[name] = task;
                return task;
            }
        }

        internal IPluginTaskHandle? FindActive(string name)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            lock (_namesGate)
            {
                if (_disposed || !_namedTasks.TryGetValue(name, out var task))
                    return null;
                if (IsActive(task))
                    return task;
                _namedTasks.Remove(name);
                return null;
            }
        }

        internal bool CancelNamed(string name)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            IPluginTaskHandle task;
            lock (_namesGate)
            {
                if (_disposed || !_namedTasks.TryGetValue(name, out task!))
                    return false;
            }

            // Iterator disposal can invoke callers, so do not hold the name lock.
            bool cancelled = task.Cancel();
            lock (_namesGate)
            {
                if (_namedTasks.TryGetValue(name, out var current) && ReferenceEquals(current, task))
                    _namedTasks.Remove(name);
            }
            return cancelled;
        }

        private static bool IsActive(IPluginTaskHandle task)
            => task.IsExecuting || task.State is PluginTaskState.Scheduled or PluginTaskState.Paused;

        internal int Advance() => _scheduler.Advance();
        internal int AdvanceConcurrent(int maximumWorkers, Action? onWorkerFinished = null) => _scheduler.AdvanceConcurrent(maximumWorkers, onWorkerFinished);
        internal int GetNextWakeMilliseconds(int maximumWorkers) => _scheduler.GetNextWakeMilliseconds(maximumWorkers);
        internal bool WaitForBackgroundWorkers(TimeSpan timeout) => _scheduler.WaitForBackgroundWorkers(timeout);
        public void Dispose()
        {
            lock (_namesGate)
            {
                if (_disposed)
                    return;
                _disposed = true;
                _namedTasks.Clear();
            }
            _scheduler.Dispose();
        }
    }
}
