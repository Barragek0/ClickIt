namespace ClickIt.Core.Runtime.Scheduling
{
    internal enum PluginTaskState
    {
        Scheduled,
        Paused,
        Completed,
        Cancelled,
        Faulted
    }

    internal interface IPluginTaskHandle
    {
        PluginTaskState State { get; }

        bool IsExecuting { get; }

        bool Pause();
        bool Resume();
        bool Cancel();
    }

    /// <summary>
    /// Registers ordinary cooperative tasks. Each yielded delay is measured from the end
    /// of the current step; a zero delay still requires a subsequent pump. Cancellation
    /// prevents further steps, while an already running step is allowed to return.
    /// </summary>
    internal interface IPluginTaskScheduler : IDisposable
    {
        IPluginTaskHandle Schedule(Func<IEnumerator<TimeSpan>> work);
    }
}
