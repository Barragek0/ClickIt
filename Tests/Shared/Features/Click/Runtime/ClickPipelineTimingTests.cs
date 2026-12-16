namespace ClickIt.Tests.Features.Click.Runtime;

[TestClass]
public class ClickPipelineTimingTests
{
    [TestMethod]
    public void ReadSleepTimeMs_ReturnsAccumulatedSleep_WithoutConsuming()
    {
        // ReadSleepTimeMs must NOT reset the accumulator so the host's ConsumeSleepTimeMs() sees the full per-tick total.
        ClickPipelineTiming.ResetSleepTime();

        ClickPipelineTiming.Sleep(15);
        ClickPipelineTiming.Sleep(5);

        double read = ClickPipelineTiming.ReadSleepTimeMs();
        read.Should().BeGreaterThan(0, "the probe measures the elapsed wait");

        double afterRead = ClickPipelineTiming.ReadSleepTimeMs();
        afterRead.Should().Be(read, "reading again does not consume");

        double consumed = ClickPipelineTiming.ConsumeSleepTimeMs();
        consumed.Should().Be(read, "the host still consumes the full total after probes");
        ClickPipelineTiming.ReadSleepTimeMs().Should().BeApproximately(0.0, 0.01, "consume resets for the next tick");
    }

    [TestMethod]
    public void Sleep_DoesNotAccumulateZeroOrNegativeDelays()
    {
        ClickPipelineTiming.ResetSleepTime();

        ClickPipelineTiming.Sleep(0);
        ClickPipelineTiming.Sleep(-3);

        ClickPipelineTiming.ReadSleepTimeMs().Should().Be(0, "non-positive delays must not inflate the sleep total");
    }
}
