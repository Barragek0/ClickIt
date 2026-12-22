namespace ClickIt.Features.Pricing;

internal sealed class PricingCache(TimeProvider clock)
{
    private static readonly TimeSpan MaximumAge = TimeSpan.FromHours(2);
    private readonly object _sync = new();
    private PricingMarket? _market;
    private PricingPreferences _preferences = new();
    private PricingSnapshot? _snapshot;
    private long _generation;
    private long _revision;
    private bool _expired;

    public long SetMarket(PricingMarket? market)
    {
        lock (_sync)
        {
            if (_market == market)
                return _generation;

            _market = market;
            _snapshot = null;
            _expired = false;
            _generation++;
            _revision++;
            return _generation;
        }
    }

    public void SetPreferences(PricingPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        lock (_sync)
        {
            if (_preferences == preferences)
                return;

            _preferences = preferences;
            _revision++;
        }
    }

    public bool TryPublish(long generation, PricingSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        lock (_sync)
        {
            DateTimeOffset now = clock.GetUtcNow();
            if (generation != _generation || snapshot.Market != _market || snapshot.FetchedAt > now ||
                now - snapshot.FetchedAt >= MaximumAge || snapshot.Prices.Count > 100_000)
                return false;

            _snapshot = snapshot;
            _expired = false;
            _revision++;
            return true;
        }
    }

    public PricingReadContext Capture()
    {
        lock (_sync)
        {
            bool expired = _snapshot != null && (_expired || clock.GetUtcNow() < _snapshot.FetchedAt ||
                clock.GetUtcNow() - _snapshot.FetchedAt >= MaximumAge);
            if (expired && !_expired)
            {
                _expired = true;
                _revision++;
            }

            return new(_market, _preferences, expired ? null : _snapshot, _revision)
            {
                LastSuccessfulRefresh = _snapshot?.FetchedAt
            };
        }
    }
}
