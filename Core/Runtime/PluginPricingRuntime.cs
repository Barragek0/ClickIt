namespace ClickIt.Core.Runtime;

internal sealed class PluginPricingRuntime : IDisposable
{
    private readonly PriceFeedHttpClient _http = new();
    private readonly PricingRefreshWorker _worker;
    private GameController? _controller;
    private int _areaRevision = -1;
    private long _nextRead;
    private string? _league;

    public PricingCache Cache { get; } = new(TimeProvider.System);
    public PricingReadContext CaptureStatus() => _worker.CaptureStatus();

    public PluginPricingRuntime(string configDirectory)
    {
        var providers = new Dictionary<PricingProvider, IPriceProvider>
        {
            [PricingProvider.PoeWatch] = new PoeWatchPriceProvider(_http, TimeProvider.System),
            [PricingProvider.PoeNinja] = new PoeNinjaPriceProvider(_http, TimeProvider.System),
            [PricingProvider.Poe2Scout] = new Poe2ScoutPriceProvider(_http, TimeProvider.System)
        };
        _worker = new PricingRefreshWorker(Cache, new PricingSnapshotStore(configDirectory, TimeProvider.System), providers, TimeProvider.System);
    }

    public void Tick(GameController? controller, ClickItSettings? settings, int areaRevision, long now)
    {
        if (settings == null || controller == null)
        {
            _controller = null;
            _league = null;
            _worker.SetMarket(null);
            return;
        }
        if (!ReferenceEquals(_controller, controller) || _areaRevision != areaRevision)
        {
            _controller = controller;
            _areaRevision = areaRevision;
            _nextRead = 0;
            _league = null;
        }
        if (now >= _nextRead)
        {
            _nextRead = now + 1000;
            _league = PricingLeagueReader.TryRead(controller, out string league) ? league : null;
        }
        PricingPreferences preferences = settings.Pricing ?? new();
        PricingHost host = HostGame.IsPoE2 ? PricingHost.PoE2 : PricingHost.PoE1;
        _worker.SetMarket(_league == null ? null : new PricingMarket(host, preferences.GetProvider(host), _league));
        Cache.SetPreferences(preferences);
    }

    public void Dispose()
    {
        try { _worker.DisposeAsync().AsTask().GetAwaiter().GetResult(); }
        finally { _http.Dispose(); }
    }
}
