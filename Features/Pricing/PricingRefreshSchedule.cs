namespace ClickIt.Features.Pricing;

internal sealed class PricingRefreshSchedule(PricingSnapshotStore store, TimeProvider clock)
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);
    private readonly Dictionary<PricingMarket, (long Started, TimeSpan InitialWait)> _attempts = [];

    public TimeSpan Remaining(PricingMarket market)
    {
        if (!_attempts.TryGetValue(market, out var entry))
        {
            (DateTimeOffset? attempt, DateTimeOffset? retryUntil) = store.LoadAttemptState(market);
            DateTimeOffset? saved = attempt ?? store.Load(market)?.FetchedAt;
            if (!saved.HasValue)
                return TimeSpan.Zero;
            TimeSpan elapsed = clock.GetUtcNow() - saved.Value;
            TimeSpan wait = elapsed < TimeSpan.Zero ? Interval : TimeSpan.FromTicks(SystemMath.Max(0, (Interval - elapsed).Ticks));
            if (retryUntil.HasValue)
            {
                TimeSpan retryWait = retryUntil.Value - clock.GetUtcNow();
                if (retryWait > wait)
                    wait = retryWait > TimeSpan.FromHours(1) ? TimeSpan.FromHours(1) : retryWait;
            }
            _attempts[market] = entry = (clock.GetTimestamp(), wait);
        }
        TimeSpan remaining = entry.InitialWait - clock.GetElapsedTime(entry.Started);
        return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
    }

    public void RecordAttempt(PricingMarket market)
    {
        store.SaveAttempt(market, clock.GetUtcNow());
        _attempts[market] = (clock.GetTimestamp(), Interval);
    }

    public void ExtendForRetryAfter(PricingMarket market, TimeSpan retryAfter)
    {
        if (retryAfter <= TimeSpan.Zero)
            return;
        TimeSpan wait = retryAfter > TimeSpan.FromHours(1) ? TimeSpan.FromHours(1) : retryAfter;
        TimeSpan existing = Remaining(market);
        if (wait <= existing)
            return;
        DateTimeOffset now = clock.GetUtcNow();
        _attempts[market] = (clock.GetTimestamp(), wait);
        store.SaveAttempt(market, now, now + wait);
    }
}
