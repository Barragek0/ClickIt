namespace ClickIt.Tests.Shared.Features.Pricing;

using global::ClickIt.Features.Pricing;
using global::ClickIt.Features.Pricing.Providers;

[TestClass]
public class PricingRefreshWorkerTests
{
    private sealed class Provider : IPriceProvider
    {
        public TaskCompletionSource<PricingSnapshot> First { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<PricingMarket> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public CancellationToken RequestToken { get; private set; }
        public Task<PricingSnapshot> FetchAsync(PricingMarket market, CancellationToken cancellationToken)
        {
            RequestToken = cancellationToken;
            Started.TrySetResult(market);
            return First.Task;
        }
    }

    [TestMethod]
    [TestCategory("Regression")]
    public async Task ShutdownWaitsForAnInFlightFetchAndRejectsItsLateSnapshot()
    {
        string directory = Path.Combine(Path.GetTempPath(), "clickit-worker-" + Guid.NewGuid().ToString("N"));
        var clock = TimeProvider.System;
        var cache = new PricingCache(clock);
        var provider = new Provider();
        var store = new PricingSnapshotStore(directory, clock);
        var worker = new PricingRefreshWorker(cache, store,
            new Dictionary<PricingProvider, IPriceProvider> { [PricingProvider.PoeNinja] = provider }, clock);
        var market = new PricingMarket(PricingHost.PoE2, PricingProvider.PoeNinja, "Test League");
        try
        {
            worker.SetMarket(market);
            await provider.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Task firstShutdown = worker.DisposeAsync().AsTask();
            Task secondShutdown = worker.DisposeAsync().AsTask();
            firstShutdown.IsCompleted.Should().BeFalse();
            secondShutdown.Should().BeSameAs(firstShutdown);
            cache.Capture().Market.Should().BeNull();
            using var signal = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var registration = provider.RequestToken.Register(() => cancelled.TrySetResult());
            await cancelled.Task.WaitAsync(signal.Token);
            provider.First.TrySetResult(new PricingSnapshot(market, clock.GetUtcNow(), new PriceRates(100m, null),
                System.Collections.Frozen.FrozenDictionary<MarketItemKey, decimal>.Empty, []));
            await Task.WhenAll(firstShutdown, secondShutdown).WaitAsync(TimeSpan.FromSeconds(5));

            cache.Capture().Snapshot.Should().BeNull();
            store.Load(market).Should().BeNull();
        }
        finally
        {
            provider.First.TrySetCanceled();
            await worker.DisposeAsync();
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    [TestCategory("Regression")]
    public async Task MarketSwitchRejectsAnOldFetchEvenWhenProviderIgnoresCancellation()
    {
        string directory = Path.Combine(Path.GetTempPath(), "clickit-worker-" + Guid.NewGuid().ToString("N"));
        try
        {
            var cache = new PricingCache(TimeProvider.System);
            var provider = new Provider();
            var nextProvider = new Provider();
            var providers = new Dictionary<PricingProvider, IPriceProvider> { [PricingProvider.PoeNinja] = provider, [PricingProvider.PoeWatch] = nextProvider };
            await using var worker = new PricingRefreshWorker(cache, new PricingSnapshotStore(directory, TimeProvider.System), providers, TimeProvider.System);
            var oldMarket = new PricingMarket(PricingHost.PoE2, PricingProvider.PoeNinja, "Old");
            var newMarket = oldMarket with { Provider = PricingProvider.PoeWatch, League = "New" };
            worker.SetMarket(oldMarket);
            (await provider.Started.Task.WaitAsync(TimeSpan.FromSeconds(5))).Should().Be(oldMarket);
            worker.SetMarket(newMarket);
            var prices = new Dictionary<MarketItemKey, decimal>();
            provider.First.SetResult(new PricingSnapshot(oldMarket, DateTimeOffset.UtcNow, new PriceRates(100m, null),
                System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(prices), ImmutableArray<string>.Empty));
            (await nextProvider.Started.Task.WaitAsync(TimeSpan.FromSeconds(5))).Should().Be(newMarket);
            cache.Capture().Snapshot.Should().BeNull();
            nextProvider.First.SetResult(new PricingSnapshot(newMarket, DateTimeOffset.UtcNow, new PriceRates(100m, null),
                System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(prices), ImmutableArray<string>.Empty));
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }
}
