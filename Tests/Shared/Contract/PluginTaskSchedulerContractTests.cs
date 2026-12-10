using ClickIt.Platforms.Contracts;

namespace ClickIt.Tests.Platforms.Contract
{
    [TestClass]
    public partial class PluginTaskSchedulerContractTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void CancelQueuedWorker_CleansAbandonedWorkWithoutCallingItsFactory()
        {
            using var scheduler = new OrdinaryPluginTaskScheduler(TimeProvider.System);
            object gate = RuntimeMemberAccessor.GetRequiredMemberValue(scheduler, "_gate")!;
            int factoryCalls = 0;
            int abandoned = 0;
            lock (gate)
            {
                IPluginTaskHandle handle = scheduler.Schedule(() =>
                {
                    factoryCalls++;
                    return Enumerable.Empty<TimeSpan>().GetEnumerator();
                }, () => Interlocked.Increment(ref abandoned));
                scheduler.AdvanceConcurrent(maximumWorkers: 1).Should().Be(1);
                handle.Cancel().Should().BeTrue();
                abandoned.Should().Be(0);
            }

            scheduler.WaitForBackgroundWorkers(TimeSpan.FromSeconds(5)).Should().BeTrue();
            factoryCalls.Should().Be(0);
            abandoned.Should().Be(1);
        }
    }
}
