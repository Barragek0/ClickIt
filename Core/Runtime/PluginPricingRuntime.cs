namespace ClickIt.Core.Runtime;

internal sealed class PluginPricingRuntime : IDisposable
{
    private readonly PriceFeedHttpClient _http = new();
    private readonly PricingRefreshWorker _worker;
    private readonly (PricingCache Cache, PricingRefreshWorker Worker)[] _ritualFallbacks;
    private int _ritualFallbackRequested;
    private GameController? _controller;
    private int _areaRevision = -1;
    private long _nextRead;
    private long _nextPriceWindowRead;
    private PriceOverlayOcclusion? _priceOcclusion;
    private string? _league;

    public PricingCache Cache { get; } = new(TimeProvider.System);
    internal PriceOverlayOcclusion? PriceOcclusion => Volatile.Read(ref _priceOcclusion);
    public PricingReadContext CaptureStatus() => _worker.CaptureStatus();

    public PluginPricingRuntime(string configDirectory)
    {
        var providers = new Dictionary<PricingProvider, IPriceProvider>
        {
            [PricingProvider.PoeWatch] = new PoeWatchPriceProvider(_http, TimeProvider.System),
            [PricingProvider.PoeNinja] = new PoeNinjaPriceProvider(_http, TimeProvider.System),
            [PricingProvider.Poe2Scout] = new Poe2ScoutPriceProvider(_http, TimeProvider.System)
        };
        var store = new PricingSnapshotStore(configDirectory, TimeProvider.System);
        _worker = new PricingRefreshWorker(Cache, store, providers, TimeProvider.System);
        _ritualFallbacks = HostGame.IsPoE2 ? Enumerable.Range(0, 2).Select(_ =>
        {
            var cache = new PricingCache(TimeProvider.System);
            return (cache, new PricingRefreshWorker(cache, store, providers, TimeProvider.System));
        }).ToArray() : [];
    }

    private static (PricingProvider First, PricingProvider Second) FallbackProviders(PricingProvider selected)
        => selected switch
        {
            PricingProvider.PoeNinja => (PricingProvider.Poe2Scout, PricingProvider.PoeWatch),
            PricingProvider.Poe2Scout => (PricingProvider.PoeNinja, PricingProvider.PoeWatch),
            _ => (PricingProvider.PoeNinja, PricingProvider.Poe2Scout)
        };

    internal (PricingSnapshot? First, PricingSnapshot? Second) CaptureRitualFallbacks(PricingMarket market, bool request)
    {
        if (market.Host != PricingHost.PoE2 || _ritualFallbacks.Length == 0) return default;
        if (request) Volatile.Write(ref _ritualFallbackRequested, 1);
        if (Volatile.Read(ref _ritualFallbackRequested) == 0) return default;
        var order = FallbackProviders(market.Provider);
        PricingSnapshot? Read(int index, PricingProvider provider)
            => _ritualFallbacks[index].Cache.Capture().Snapshot is { } snapshot && snapshot.Market == (market with { Provider = provider })
                ? snapshot : null;
        return (Read(0, order.First), Read(1, order.Second));
    }

    public void Tick(GameController? controller, ClickItSettings? settings, int areaRevision, long now)
    {
        if (settings == null || controller == null)
        {
            Volatile.Write(ref _priceOcclusion, null);
            _controller = null;
            _league = null;
            _worker.SetMarket(null);
            foreach (var fallback in _ritualFallbacks) fallback.Worker.SetMarket(null);
            return;
        }
        if (!ReferenceEquals(_controller, controller) || _areaRevision != areaRevision)
        {
            _controller = controller;
            _areaRevision = areaRevision;
            _nextRead = 0;
            _nextPriceWindowRead = 0;
            _league = null;
        }
        if (now >= _nextRead)
        {
            _nextRead = now + 1000;
            _league = PricingLeagueReader.TryRead(controller, out string league) ? league : null;
        }
        PricingPreferences preferences = settings.Pricing ?? new();
        if (settings.Enable.Value && (preferences.Pickup.ShowPriceOverlay || HostGame.IsPoE2 && preferences.ExpeditionShowPriceOverlay))
        {
            if (now >= _nextPriceWindowRead)
            {
                _nextPriceWindowRead = now + 50;
                Volatile.Write(ref _priceOcclusion, PriceOverlayOcclusion.Capture(controller));
            }
        }
        else if (_nextPriceWindowRead != 0)
        {
            _nextPriceWindowRead = 0;
            Volatile.Write(ref _priceOcclusion, null);
        }
        PricingHost host = HostGame.IsPoE2 ? PricingHost.PoE2 : PricingHost.PoE1;
        PricingMarket? market = _league == null ? null : new PricingMarket(host, preferences.GetProvider(host), _league);
        _worker.SetMarket(market);
        if (_ritualFallbacks.Length > 0)
        {
            bool enabled = settings.Enable.Value && (preferences.RitualShowPriceOverlay || preferences.RitualDeferAndBuy.Enabled);
            if (!enabled) Volatile.Write(ref _ritualFallbackRequested, 0);
            var order = FallbackProviders(preferences.GetProvider(host));
            PricingMarket? fallbackMarket = enabled && Volatile.Read(ref _ritualFallbackRequested) != 0 ? market : null;
            _ritualFallbacks[0].Worker.SetMarket(fallbackMarket is { } first ? first with { Provider = order.First } : null);
            _ritualFallbacks[1].Worker.SetMarket(fallbackMarket is { } second ? second with { Provider = order.Second } : null);
        }
        Cache.SetPreferences(preferences);
    }

    public void Dispose()
    {
        try { Task.WhenAll(_ritualFallbacks.Select(worker => worker.Worker.DisposeAsync().AsTask()).Append(_worker.DisposeAsync().AsTask())).GetAwaiter().GetResult(); }
        finally { _http.Dispose(); }
    }
}
