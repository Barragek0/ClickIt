using System.Collections;
using ClickIt.Platforms.Contracts;
using ExileCore.Shared;
using ExileCore.Shared.Interfaces;

namespace ClickIt.Platforms.PoE1
{
    /// <summary>Uses the native host coroutine to drive only the ordinary task contract.</summary>
    internal sealed class PoE1PluginTaskScheduler : IPluginTaskScheduler
    {
        private readonly OrdinaryPluginTaskScheduler _scheduler;
        private readonly Coroutine _driver;
        private int _disposed;

        internal PoE1PluginTaskScheduler(IPlugin owner, TimeProvider time, Action<Exception>? reportError = null, int maximumCandidatesPerPump = 64)
        {
            ArgumentNullException.ThrowIfNull(owner);
            _scheduler = new OrdinaryPluginTaskScheduler(time, reportError, maximumCandidatesPerPump);
            var driver = new Coroutine(Drive(), owner, "ClickIt.OrdinaryTaskScheduler", true);
            try
            {
                _driver = ExileCore.Core.ParallelRunner.Run(driver)
                    ?? throw new InvalidOperationException("The host did not register the ordinary task driver.");
            }
            catch
            {
                _scheduler.Dispose();
                try { driver.Done(); }
                catch (Exception error) { _scheduler.Report(error); }
                throw;
            }
        }

        public IPluginTaskHandle Schedule(Func<IEnumerator<TimeSpan>> work) => _scheduler.Schedule(work);

        private IEnumerator Drive()
        {
            while (!_scheduler.IsDisposed)
            {
                _scheduler.Advance();
                yield return null;
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
                return;

            _scheduler.Dispose();
            try { _driver.Done(); }
            catch (Exception error) { _scheduler.Report(error); }
        }
    }
}
