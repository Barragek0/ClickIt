namespace ClickIt.Tests.Platforms.PoE2.Shared.Game;

[TestClass]
[DoNotParallelize]
public class ExileCorePerformanceApplierTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void UnavailableHostReportsFailureAndShutdownClearsStatus()
    {
        ExileCorePerformanceApplier.SetGameControllerProvider(static () => null);
        try
        {
            ExileCorePerformanceApplier.TryQueueRecommended().Should().BeFalse();
            ExileCorePerformanceApplier.ApplyStatus.Should().Be(PerformanceApplyStatus.Failed);
            ExileCorePerformanceApplier.ApplyPending().Should().BeFalse();
        }
        finally
        {
            ExileCorePerformanceApplier.SetGameControllerProvider(null);
        }

        ExileCorePerformanceApplier.ApplyStatus.Should().Be(PerformanceApplyStatus.Idle);
    }
}
