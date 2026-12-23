namespace ClickIt.Features.Pricing;

internal sealed class PricingRefreshWorker : IAsyncDisposable
{
    private readonly object _sync = new();
    private readonly PricingCache _cache;
    private readonly PricingSnapshotStore _store;
    private readonly IReadOnlyDictionary<PricingProvider, Providers.IPriceProvider> _providers;
    private readonly PricingRefreshSchedule _schedule;
    private readonly SemaphoreSlim _changed = new(0, 1);
    private readonly CancellationTokenSource _shutdown = new();
    private readonly Task _worker;
    private CancellationTokenSource? _request;
    private PricingMarket? _market;
    private long _generation;
    private Task? _disposeTask;
    private string? _lastError;
    private DateTimeOffset? _nextAttemptUtc;
    private readonly TimeProvider _clock;

    public PricingReadContext CaptureStatus()
    {
        lock (_sync)
            return _cache.Capture() with { LastError = _lastError, NextAttemptUtc = _nextAttemptUtc };
    }

    public PricingRefreshWorker(PricingCache cache, PricingSnapshotStore store,
        IReadOnlyDictionary<PricingProvider, Providers.IPriceProvider> providers, TimeProvider clock)
    {
        _cache = cache;
        _store = store;
        _providers = providers;
        _clock = clock;
        _schedule = new PricingRefreshSchedule(store, clock);
        _worker = Task.Run(RunAsync);
    }

    public void SetMarket(PricingMarket? market)
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposeTask != null, this);
            if (_market == market)
                return;
            _market = market;
            _lastError = null;
            _nextAttemptUtc = null;
            _generation = _cache.SetMarket(market);
            _request?.Cancel();
            SignalChange();
        }
    }

    private void SignalChange()
    {
        if (_changed.CurrentCount == 0)
            _changed.Release();
    }

    private async Task RunAsync()
    {
        long loadedGeneration = -1;
        TimeSpan delay = TimeSpan.Zero;
        try
        {
            while (!_shutdown.IsCancellationRequested)
            {
                PricingMarket? market;
                long generation;
                CancellationTokenSource request;
                lock (_sync)
                {
                    _changed.Wait(0);
                    market = _market;
                    generation = _generation;
                    _request = request = CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token);
                }

                try
                {
                    request.Token.ThrowIfCancellationRequested();
                    if (market is { } active && _providers.TryGetValue(active.Provider, out Providers.IPriceProvider? provider))
                    {
                        if (loadedGeneration != generation)
                        {
                            loadedGeneration = generation;
                            PricingSnapshot? saved = _store.Load(active);
                            request.Token.ThrowIfCancellationRequested();
                            if (saved != null)
                            {
                                _cache.TryPublish(generation, saved with { TableIndex = PricingTableIndex.Create(saved.DisplayRows, saved.CategoryLabels) });
                                if (active is { Host: PricingHost.PoE2, Provider: PricingProvider.PoeWatch }
                                    && saved.ExpeditionUniqueRows.IsEmpty && _schedule.Remaining(active) > TimeSpan.Zero
                                    && provider is Providers.PoeWatchPriceProvider watch)
                                {
                                    var uniqueRows = await watch.FetchExpeditionUniquesAsync(active, saved.Rates, request.Token).ConfigureAwait(false);
                                    if (!uniqueRows.IsEmpty && _cache.TryPublish(generation, saved with
                                    { ExpeditionUniqueRows = uniqueRows, TableIndex = PricingTableIndex.Create(saved.DisplayRows, saved.CategoryLabels) }))
                                        try { _store.Save(saved with { ExpeditionUniqueRows = uniqueRows }); }
                                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                                }
                            }
                        }

                        delay = _schedule.Remaining(active);
                        if (delay == TimeSpan.Zero)
                        {
                            lock (_sync)
                            {
                                if (_generation == generation)
                                {
                                    _nextAttemptUtc = null;
                                    _lastError = null;
                                }
                            }
                            request.Token.ThrowIfCancellationRequested();
                            _schedule.RecordAttempt(active);
                            request.Token.ThrowIfCancellationRequested();
                            PricingSnapshot snapshot = await provider.FetchAsync(active, request.Token).ConfigureAwait(false);
                            request.Token.ThrowIfCancellationRequested();
                            snapshot = snapshot with { TableIndex = PricingTableIndex.Create(snapshot.DisplayRows, snapshot.CategoryLabels) };
                            if (_cache.TryPublish(generation, snapshot))
                            {
                                try { _store.Save(snapshot); }
                                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                            }
                            lock (_sync) if (_generation == generation) _lastError = null;
                            delay = _schedule.Remaining(active);
                        }
                    }
                    else
                        delay = Timeout.InfiniteTimeSpan;
                }
                catch (OperationCanceledException) when (request.IsCancellationRequested)
                {
                    delay = TimeSpan.Zero;
                }
                catch (Providers.PriceFeedRequestException ex) when (market is { } && ex.RetryAfter.HasValue)
                {
                    lock (_sync) if (_generation == generation) _lastError = DescribeFailure(ex);
                    try { _schedule.ExtendForRetryAfter(market.Value, ex.RetryAfter.Value); }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
                    delay = _schedule.Remaining(market.Value);
                }
                catch (Exception ex)
                {
                    lock (_sync) if (_generation == generation) _lastError = DescribeFailure(ex);
                    delay = market is { } failedMarket ? _schedule.Remaining(failedMarket) : TimeSpan.FromMinutes(15);
                    if (delay == TimeSpan.Zero)
                        delay = TimeSpan.FromMinutes(15);
                }
                finally
                {
                    lock (_sync)
                    {
                        if (ReferenceEquals(_request, request))
                            _request = null;
                        if (_generation == generation)
                            _nextAttemptUtc = market.HasValue && delay > TimeSpan.Zero ? _clock.GetUtcNow() + delay : null;
                    }
                    request.Dispose();
                }

                if (_shutdown.IsCancellationRequested)
                    break;
                bool changed = await _changed.WaitAsync(delay, _shutdown.Token).ConfigureAwait(false);
                delay = TimeSpan.Zero;
                if (changed)
                    loadedGeneration = -1;
            }
        }
        catch (OperationCanceledException) when (_shutdown.IsCancellationRequested) { }
    }

    private static string DescribeFailure(Exception error) => error switch
    {
        Providers.PriceFeedRequestException response when response.StatusCode.HasValue => $"Source returned HTTP {(int)response.StatusCode.Value}.",
        InvalidDataException invalid => invalid.Message,
        JsonException => "Source returned unreadable price data.",
        HttpRequestException => "Could not connect to the source.",
        OperationCanceledException => "The price request timed out.",
        _ => "The pricing cache could not refresh."
    };

    public ValueTask DisposeAsync()
    {
        lock (_sync)
        {
            if (_disposeTask != null)
                return new ValueTask(_disposeTask);
            _market = null;
            _lastError = null;
            _nextAttemptUtc = null;
            _generation = _cache.SetMarket(null);
            _disposeTask = FinishDisposalAsync(_shutdown.CancelAsync());
            return new ValueTask(_disposeTask);
        }
    }

    private async Task FinishDisposalAsync(Task cancellation)
    {
        try
        {
            try { await cancellation.ConfigureAwait(false); }
            finally { await _worker.ConfigureAwait(false); }
        }
        finally
        {
            _shutdown.Dispose();
            _changed.Dispose();
        }
    }
}
