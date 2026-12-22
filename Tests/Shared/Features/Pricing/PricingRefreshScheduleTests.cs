namespace ClickIt.Tests.Shared.Features.Pricing;

using global::ClickIt.Features.Pricing;

[TestClass]
public class PricingRefreshScheduleTests
{
    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
        public long Ticks { get; set; }
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => Ticks;
        public override DateTimeOffset GetUtcNow() => Now;
        public void Advance(TimeSpan amount) { Now += amount; Ticks += amount.Ticks; }
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void ThrottlesEachMarketAcrossSwitchAndRestart()
    {
        string directory = Path.Combine(Path.GetTempPath(), "clickit-schedule-" + Guid.NewGuid().ToString("N"));
        try
        {
            var clock = new TestClock();
            var store = new PricingSnapshotStore(directory, clock);
            var schedule = new PricingRefreshSchedule(store, clock);
            var market = new PricingMarket(PricingHost.PoE2, PricingProvider.PoeNinja, "Test");
            var other = market with { Provider = PricingProvider.PoeWatch };
            schedule.Remaining(market).Should().Be(TimeSpan.Zero);
            schedule.RecordAttempt(market);
            schedule.Remaining(other).Should().Be(TimeSpan.Zero);
            schedule.ExtendForRetryAfter(market, TimeSpan.FromMinutes(10));
            schedule.Remaining(market).Should().Be(TimeSpan.FromMinutes(15));
            clock.Advance(TimeSpan.FromMinutes(10));
            schedule.Remaining(market).Should().Be(TimeSpan.FromMinutes(5));
            new PricingRefreshSchedule(store, clock).Remaining(market).Should().Be(TimeSpan.FromMinutes(5));
            clock.Advance(TimeSpan.FromMinutes(5));
            schedule.Remaining(market).Should().Be(TimeSpan.Zero);
            clock.Now -= TimeSpan.FromHours(1);
            new PricingRefreshSchedule(store, clock).Remaining(market).Should().Be(TimeSpan.FromMinutes(15));
            clock.Now += TimeSpan.FromHours(1);
            schedule.RecordAttempt(other);
            schedule.ExtendForRetryAfter(other, TimeSpan.FromHours(2));
            schedule.Remaining(other).Should().Be(TimeSpan.FromHours(1));
            clock.Advance(TimeSpan.FromMinutes(20));
            new PricingRefreshSchedule(store, clock).Remaining(other).Should().Be(TimeSpan.FromMinutes(40));
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }
}
