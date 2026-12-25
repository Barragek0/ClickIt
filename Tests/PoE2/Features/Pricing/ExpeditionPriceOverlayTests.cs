namespace ClickIt.Tests.PoE2.Features.Pricing;

using global::ClickIt.Features.Pricing;

[TestClass]
public class ExpeditionPriceOverlayTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void UniqueRewardRangesUsePricedItemsFromTheirOwnAccessoryCategory()
    {
        System.Collections.Immutable.ImmutableArray<PricingDisplayRow> rows =
        [
            new("stash:UniqueAccessories", "Ring A", "baseType: Gold Ring", 1m, "chaos", 0.01m),
            new("stash:UniqueAccessories", "Ring B", "baseType: Iron Ring", 2m, "divine", 2m),
            new("stash:UniqueAccessories", "Belt", "baseType: Heavy Belt", 50m, "divine", 50m),
            new("Uniques:amulet", "Amulet", "Azure Amulet", 4m, "divine", 4m),
            new("Uniques:accessory", "Scout Ring", "Gold Ring", 3m, "divine", 3m),
            new("stash:Currency", "Ring", "Gold Ring", 100m, "divine", 100m),
            new("stash:UniqueAccessories", "Unpriced", "baseType: Gold Ring", null, "chaos", null)
        ];
        var ranges = ExpeditionPriceOverlay.UniqueRewardRanges(rows);
        ranges["Ring"].Should().Be((0.01m, 3m));
        ranges["Belt"].Should().Be((50m, 50m));
        ranges["Amulet"].Should().Be((4m, 4m));
        ranges["Jewellery"].Should().Be((0.01m, 50m));
        ExpeditionPriceOverlay.BestIndex([ranges["Ring"].Max, ranges["Belt"].Max, ranges["Amulet"].Max]).Should().Be(1);
        ExpeditionPriceOverlay.Row[] options =
        [new(null!, 1, "ring", 2m, ""), new(null!, 2, "belt", 50m, ""), new(null!, 3, "item", 0.01m, "")];
        ExpeditionPriceOverlay.BestRewardIndex(options, [true, true, true]).Should().Be(1);
        ExpeditionPriceOverlay.BestRewardIndex(options, [true, true, false]).Should().Be(2);
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("[Rarity|Unique] Ring", "Ring")]
    [DataRow("[Rarity|Unique] Belt", "Belt")]
    [DataRow("[Rarity|Unique] Amulet", "Amulet")]
    [DataRow("unique jewellery", "jewellery")]
    [DataRow("Ring", null)]
    public void UniqueRewardsUseGameRarityMarkup(string name, string? expected)
        => ExpeditionPriceOverlay.UniqueRewardType(name).Should().Be(expected);

    [TestMethod]
    [TestCategory("Regression")]
    [DoNotParallelize]
    public void DetonatorStaysEligibleUntilActivationIsObservedInTheCurrentArea()
    {
        var prices = new ExpeditionPriceOverlay();
        int area = EntityEventHub.Instance.AreaRevision;
        var frame = new ExpeditionPriceOverlay.SiteFrame(area, 0, new PricingPreferences(), null!, true, []);
        var detonator = new ExpeditionPriceOverlay.Detonator(7, new(100, 100), 4, [new(150, 100)]);
        var site = new ExpeditionPriceOverlay.RouteSite(frame, detonator, null!, null!, 1, new(30, 90), [detonator.Grid]);

        prices.ConfirmDetonatedSite(site, activated: false).Should().BeFalse();
        prices.ConfirmDetonatedSite(site with { Remnants = frame with { Area = area + 1 } }, activated: true).Should().BeFalse();
        prices.IsDetonatedSite(area, detonator.Grid).Should().BeFalse();

        prices.ConfirmDetonatedSite(site, activated: true).Should().BeTrue();
        prices.IsDetonatedSite(area, detonator.Grid).Should().BeTrue();
        prices.IsDetonatedSite(area, new(200, 100)).Should().BeFalse();
        prices.ConfirmDetonatedSite(site, activated: true).Should().BeTrue();
        prices.DetonatedSitePositions(area).Should().Equal(detonator.Grid);
        prices.DetonatedSitePositions(area + 1).Should().BeEmpty();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void RouteIdentityIgnoresMinimapVisibilityButTracksChangesThatAffectPlanning()
    {
        var offer = new ExpeditionRemnantOfferPolicy.Offer("reward", "Item", 1, 0.02m);
        var remnant = new ExpeditionPriceOverlay.SiteRemnant(null!, 5, 6, new(100, 100), default, offer, false, true, "", Color.Green);
        ExpeditionPriceOverlay.SameRouteRemnant(remnant, remnant with { MapIconVisible = false }).Should().BeTrue();
        ExpeditionPriceOverlay.SameRouteRemnant(remnant, remnant with { Grid = new(101, 100) }).Should().BeFalse();
        ExpeditionPriceOverlay.SameRouteRemnant(remnant, remnant with { HasSelection = true }).Should().BeFalse();
        ExpeditionPriceOverlay.SameRouteRemnant(remnant, remnant with { Offer = offer with { Price = 0.03m } }).Should().BeFalse();
        ExpeditionPriceOverlay.SameRouteRemnant(remnant, remnant with { Loaded = false }).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void RemembersStreamedOutRewardsWithoutRetainingLiveHandlesOrMapIcons()
    {
        var preferences = new PricingPreferences();
        var market = new PricingSnapshot(new(PricingHost.PoE2, PricingProvider.PoeNinja, "Test"), DateTimeOffset.UtcNow,
            default, System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<MarketItemKey, decimal>()), []);
        var offer = new ExpeditionRemnantOfferPolicy.Offer("reward", "Item", 1, 0.02m);
        var shape = new ExpeditionRemnantOfferPolicy.Shape(1, -1, "", 81, "Test", null);
        var old = new ExpeditionPriceOverlay.SiteRemnant(null!, 5, 6, new(100, 100), shape, offer, false, true, "2 c", Color.Green);
        var previous = new ExpeditionPriceOverlay.SiteFrame(7, 1000, preferences, market, true, [old]);

        var remembered = ExpeditionPriceOverlay.MergeRemembered(previous, 7, market, [], null) ?? throw new AssertFailedException("Missing remembered remnant.");
        remembered.Should().ContainSingle();
        remembered[0].Offer.Should().Be(offer);
        remembered[0].Loaded.Should().BeFalse();
        remembered[0].MapIconVisible.Should().BeFalse();
        remembered[0].Entity.Should().BeNull();

        var reloaded = old with { Address = 8, EntityId = 9, HasSelection = true };
        ExpeditionPriceOverlay.MergeRemembered(previous, 7, market, [reloaded], null).Should().Equal(reloaded);
        var finished = new NumericsVector2(90, 100);
        var other = new NumericsVector2(300, 100);
        var elsewhere = old with { Grid = new(280, 100), Address = 10, EntityId = 11 };
        var detonated = System.Collections.Immutable.ImmutableDictionary<NumericsVector2,
            System.Collections.Immutable.ImmutableArray<NumericsVector2>>.Empty.Add(finished, [finished, other]);
        var afterDetonation = ExpeditionPriceOverlay.MergeRemembered(previous with { Remnants = [old, elsewhere] },
            7, market, [reloaded], null, detonated);
        afterDetonation.Should().Equal(elsewhere with { MapIconVisible = false, Loaded = false });
        var standalone = old with { Grid = new(550, 100), Address = 12, EntityId = 13 };
        var onlySiteDetonated = detonated.SetItem(finished, [finished]);
        var mixedArea = previous with { Remnants = [old, standalone] };
        ExpeditionPriceOverlay.MergeRemembered(mixedArea, 7, market, [], null, onlySiteDetonated)
            .Should().Equal(standalone with { MapIconVisible = false, Loaded = false });
        ExpeditionPriceOverlay.MergeRemembered(mixedArea, 7, market, [], null, onlySiteDetonated, grand: true)
            .Should().BeEmpty();
        ExpeditionPriceOverlay.MergeRemembered(previous, 8, market, [], null).Should().BeEmpty();
        ExpeditionPriceOverlay.MergeRemembered(previous, 7, market with { }, [], null).Should().BeNull();

        ExpeditionRemnantOfferPolicy.Recipe[] recipes =
        [new("reward", 1, 1, 100, [], "Item", null, 1), new("other", 1, 1, 100, [], "Other", null, 2)];
        var refreshed = market with { Prices = System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<MarketItemKey, decimal>
        {
            [MarketItemKey.Create(MarketItemKind.Item, "Item")] = 0.01m,
            [MarketItemKey.Create(MarketItemKind.Item, "Other")] = 0.03m
        }) };
        var repriced = ExpeditionPriceOverlay.MergeRemembered(previous, 7, refreshed, [], recipes);
        repriced.Should().NotBeNull();
        repriced![0].Offer.Should().Be(new ExpeditionRemnantOfferPolicy.Offer("other", "Other", 2, 0.06m));
        repriced[0].Loaded.Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void DrawnBlastMatchesTheGameRingRatherThanTheCatchRadius()
    {
        new ExpeditionPriceOverlay.RouteRange(37f, 108f).DrawnBlast.Should().Be(34.75f);
        new ExpeditionPriceOverlay.RouteRange(30f, 90f).DrawnBlast.Should().Be(27.75f);
        new ExpeditionPriceOverlay.RouteRange(1f, 1f).DrawnBlast.Should().Be(1f);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void RouteDisplayAdvancesOnlyForTheConfirmedPlannedPrefix()
    {
        NumericsVector2[] before = [new(10, 10)];
        NumericsVector2[] planned = [new(30, 30), new(50, 50)];
        ExpeditionRouteOverlay.ConfirmedPrefix(before, planned, before).Should().Be(0);
        ExpeditionRouteOverlay.ConfirmedPrefix(before, planned, [.. before, planned[0]]).Should().Be(1);
        ExpeditionRouteOverlay.ConfirmedPrefix(before, planned, [.. before, .. planned]).Should().Be(2);
        ExpeditionRouteOverlay.ConfirmedPrefix(before, planned, [.. before, new NumericsVector2(31, 30)]).Should().Be(-1);
        ExpeditionRouteOverlay.ConfirmedPrefix(before, planned, [.. before, new NumericsVector2(31, 30), planned[1]], i => i == 0).Should().Be(2);
        ExpeditionRouteOverlay.ConfirmedPrefix(before, planned, []).Should().Be(-1);
        ExpeditionRouteOverlay.ConfirmedPrefix(before, planned, [new(11, 10), planned[0]], _ => true).Should().Be(-1);
        ExpeditionRouteOverlay.ConfirmedPrefix(before, planned, [.. before, .. planned, new NumericsVector2(70, 70)]).Should().Be(-1);
    }

    [TestMethod]
    [TestCategory("Settings")]
    public void RouteAndPriceOverlaysHaveIndependentDisplaySettings()
    {
        var settings = new ClickItSettings { Pricing = new PricingPreferences { ExpeditionPlanValuableRoute = false, ExpeditionShowPriceOverlay = false } };
        var prices = new ExpeditionPriceOverlay();
        using var route = new ExpeditionRouteOverlay(prices);
        settings.ClickExpeditionRemnants.Value = true;
        settings.ClickExpeditionMostValuableRemnantOption.Value = true;
        route.IsEnabled(settings).Should().BeFalse();
        prices.IsEnabled(settings).Should().BeFalse();
        ExpeditionPriceOverlay.ShouldReadWindowPrices(settings).Should().BeTrue();

        settings.Pricing = settings.Pricing with { ExpeditionPlanValuableRoute = true };
        route.IsEnabled(settings).Should().BeTrue();
        prices.IsEnabled(settings).Should().BeFalse();
        settings.ExpeditionShowExplosiveOverlay.Value = false;
        route.IsEnabled(settings).Should().BeFalse();
        settings.Pricing.ExpeditionPlanValuableRoute.Should().BeTrue();

        settings.ExpeditionShowExplosiveOverlay.Value = true;
        settings.ExpeditionExplosivesInWorld.Value = false;
        route.IsEnabled(settings).Should().BeTrue("the minimap can be used on its own");
        settings.ExpeditionExplosivesOnMinimap.Value = false;
        route.IsEnabled(settings).Should().BeFalse();
        settings.ExpeditionExplosivesInWorld.Value = true;
        route.IsEnabled(settings).Should().BeTrue("the world can be used on its own");

        settings.ClickExpeditionMostValuableRemnantOption.Value = false;
        ExpeditionPriceOverlay.ShouldReadWindowPrices(settings).Should().BeFalse();
        settings.Pricing = settings.Pricing with { ExpeditionPlanValuableRoute = false, ExpeditionShowPriceOverlay = true };
        route.IsEnabled(settings).Should().BeFalse();
        prices.IsEnabled(settings).Should().BeTrue();
        ExpeditionPriceOverlay.ShouldReadWindowPrices(settings).Should().BeTrue();

        settings.ExpeditionPriceInWindow.Value = false;
        ExpeditionPriceOverlay.ShouldReadWindowPrices(settings).Should().BeFalse();
        settings.ExpeditionPriceOnRemnants.Value = false;
        prices.IsEnabled(settings).Should().BeTrue("minimap prices can be shown by themselves");
        settings.ExpeditionPriceOnMinimap.Value = false;
        prices.IsEnabled(settings).Should().BeFalse();
        settings.ClickExpeditionMostValuableRemnantOption.Value = true;
        ExpeditionPriceOverlay.ShouldReadWindowPrices(settings).Should().BeTrue("reward selection still needs window prices");
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void RouteRemnantsCanReorderButStillInvalidateOnStateChanges()
    {
        ExpeditionPriceOverlay.SiteRemnant first = default(ExpeditionPriceOverlay.SiteRemnant) with { EntityId = 1 };
        var second = first with { EntityId = 2 };
        ExpeditionPriceOverlay.SiteRemnant[] planned = [first, second];

        ExpeditionPriceOverlay.SameRouteRemnants(planned, [first, second]).Should().BeTrue();
        ExpeditionPriceOverlay.SameRouteRemnants(planned, [second, first]).Should().BeTrue();
        ExpeditionPriceOverlay.SameRouteRemnants(planned, [second, first with { HasSelection = true }]).Should().BeFalse();
        ExpeditionPriceOverlay.SameRouteRemnants(planned, [first, second with { Loaded = true }]).Should().BeFalse();
        ExpeditionRouteOverlay.SamePlanTargets(planned, [second, first with { HasSelection = true }, first with { EntityId = 3 }],
            static remnant => remnant.EntityId < 3).Should().BeTrue();
        ExpeditionRouteOverlay.SamePlanTargets(planned, [first, second with { Grid = new(10, 10) }], static _ => true).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void RemnantsAreAssignedOnlyToTheirClosestUnambiguousSite()
    {
        var first = new NumericsVector2(100, 100);
        var second = new NumericsVector2(300, 100);
        var sites = System.Collections.Immutable.ImmutableArray.Create(first, second);

        ExpeditionPriceOverlay.BelongsToSite(new(120, 100), first, sites).Should().BeTrue();
        ExpeditionPriceOverlay.BelongsToSite(new(280, 100), first, sites).Should().BeFalse();
        ExpeditionPriceOverlay.BelongsToSite(new(200, 100), first, sites).Should().BeFalse();
        ExpeditionPriceOverlay.BelongsToSite(new(120, 100), new(50, 50), sites).Should().BeFalse();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(5, 0, 0, 0, 30f, 90f)]
    [DataRow(5, 8, 0, 0, 30f, 90f)]
    [DataRow(5, 44, 0, 20, 36f, 108f)]
    [DataRow(15, 0, 0, 20, 37f, 129f)]
    [DataRow(15, 0, 10, 0, 40f, 108f)]
    [DataRow(5, -100, -100, -100, 1f, 0f)]
    public void RouteRangesFollowSiteSizeAndMapModifiers(int explosives, int area, int radius, int placement, float blast, float reach)
    {
        var range = ExpeditionPriceOverlay.RouteRange.Calculate(explosives, area, radius, placement);
        range.Blast.Should().Be(blast);
        range.Reach.Should().Be(reach);
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(true, false, true)]
    [DataRow(false, false, false)]
    [DataRow(true, true, false)]
    [DataRow(false, true, false)]
    public void MinimapPriceRequiresAVisibleNonHiddenIcon(bool visible, bool hidden, bool expected)
    {
        ExpeditionPriceOverlay.IsMapIconVisible(visible, hidden).Should().Be(expected);
        ExpeditionPriceOverlay.IsMapIconVisible(null, hidden).Should().BeFalse();
        ExpeditionPriceOverlay.IsMapIconVisible(visible, null).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void WireGridRetainsCellMasksAndUsesGameCoordinateConversion()
    {
        byte[] cells = [1, 0, 2, 3];
        var grid = ExpeditionPriceOverlay.WireGrid.Create(2, 2, 10, 20, cells);

        grid.Should().NotBeNull();
        cells[0] = 0;
        grid!.MaskAt(225, 455).Should().Be(1);
        grid.MaskAt(237, 455).Should().Be(0);
        grid.MaskAt(225, 467).Should().Be(2);
        grid.MaskAt(260, 455).Should().BeNull();
        ExpeditionPriceOverlay.WireGrid.Create(2, 2, 10, 20, [1, 2]).Should().BeNull();
        ExpeditionPriceOverlay.WireGrid.Create(0, 2, 10, 20, []).Should().BeNull();
        ExpeditionPriceOverlay.WireGrid.Create(ushort.MaxValue, ushort.MaxValue, 0, 0, []).Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void DetonatorSnapshotRequiresConsistentCountsAndConfirmedChain()
    {
        var origin = new NumericsVector2(775, 1125);
        NumericsVector2[] placed = [new(687, 1170), new(692, 1062)];
        var site = ExpeditionPriceOverlay.Detonator.Create(42, origin, 15, 13, placed[1], placed);

        site.Should().NotBeNull();
        site!.Remaining.Should().Be(13);
        placed[0] = new NumericsVector2(1, 1);
        site.Placed[0].Should().Be(new NumericsVector2(687, 1170));
        ExpeditionPriceOverlay.Detonator.Create(0, origin, 15, 13, placed[1], placed).Should().BeNull();
        ExpeditionPriceOverlay.Detonator.Create(-1, origin, 15, 13, placed[1], placed).Should().BeNull();
        ExpeditionPriceOverlay.Detonator.Create(42, origin, 15, 14, placed[1], placed).Should().BeNull();
        ExpeditionPriceOverlay.Detonator.Create(42, origin, 15, 13, origin, placed).Should().BeNull();
        ExpeditionPriceOverlay.Detonator.Create(42, origin, 15, 15, origin, null).Should().BeNull();
        ExpeditionPriceOverlay.Detonator.Create(42, origin, 15, 15, origin, []).Should().NotBeNull();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void RemnantSnapshotExpiresWhenAreaMarketPreferencesOrTimeChange()
    {
        var preferences = new PricingPreferences();
        var market = new PricingSnapshot(new(PricingHost.PoE2, PricingProvider.PoeNinja, "Test"), DateTimeOffset.UtcNow,
            default, System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<MarketItemKey, decimal>()), []);
        var frame = new ExpeditionPriceOverlay.SiteFrame(7, 1000, preferences, market, true, []);

        frame.IsCurrent(7, 1500, preferences, market).Should().BeTrue();
        frame.IsCurrent(7, 1501, preferences, market).Should().BeFalse();
        frame.IsCurrent(7, 999, preferences, market).Should().BeFalse();
        frame.IsCurrent(8, 1000, preferences, market).Should().BeFalse();
        frame.IsCurrent(7, 1000, preferences, market with { }).Should().BeFalse();
        frame.IsCurrent(7, 1000, preferences with { ExpeditionShowPriceOverlay = !preferences.ExpeditionShowPriceOverlay }, market).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void QuotesTheWholeRewardAndRejectsConflictingOrMissingPrices()
    {
        var prices = new Dictionary<MarketItemKey, decimal>
        {
            [MarketItemKey.Create(MarketItemKind.Currency, "Chaos Orb")] = 0.01m,
            [MarketItemKey.Create(MarketItemKind.Item, "Conflict")] = 0.1m,
            [MarketItemKey.Create(MarketItemKind.Currency, "Conflict")] = 0.2m
        };
        var snapshot = new PricingSnapshot(new(PricingHost.PoE2, PricingProvider.PoeNinja, "Test"), DateTimeOffset.UtcNow,
            default, System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(prices), []);
        ExpeditionPriceOverlay.Quote(snapshot, "Chaos Orb", null, 3).Should().Be(0.03m);
        ExpeditionPriceOverlay.Quote(snapshot, "Conflict", null, 1).Should().BeNull();
        ExpeditionPriceOverlay.Quote(snapshot, "Missing", null, 1).Should().BeNull();
        ExpeditionPriceOverlay.Quote(snapshot, "Chaos Orb", null, 0).Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ScoutUsesUnambiguousEssenceNameWhenMetadataIsMissingFromTheFeed()
    {
        var prices = new Dictionary<MarketItemKey, decimal>
        {
            [MarketItemKey.Create(MarketItemKind.Essence, "Essence of Test")] = 0.1m,
            [MarketItemKey.Create(MarketItemKind.Currency, "Ambiguous Orb")] = 0.2m
        };
        var snapshot = new PricingSnapshot(new(PricingHost.PoE2, PricingProvider.Poe2Scout, "Test"), DateTimeOffset.UtcNow,
            default, System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(prices), []);

        ExpeditionPriceOverlay.Quote(snapshot, "Essence of Test", "Metadata/Items/Essence/Test", 2).Should().Be(0.2m);
        ExpeditionPriceOverlay.Quote(snapshot, "Essence of Test", null, 1).Should().Be(0.1m);
        ExpeditionPriceOverlay.Quote(snapshot, "Ambiguous Orb", null, 1).Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void GradientUsesVisibleMinimumAndMaximum()
    {
        PriceCurrencyMath.Gradient(1m, 1m, 10m).Should().Be(System.Drawing.Color.FromArgb(255, 255, 72, 72));
        PriceCurrencyMath.Gradient(10m, 1m, 10m).Should().Be(System.Drawing.Color.FromArgb(255, 88, 255, 122));
        PriceCurrencyMath.Gradient(5.5m, 1m, 10m).Should().Be(System.Drawing.Color.FromArgb(255, 255, 196, 54));
        PriceCurrencyMath.Gradient(1m, 1m, 1m).Should().Be(System.Drawing.Color.FromArgb(255, 88, 255, 122));
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void BestOptionUsesAllPricedRowsAndKeepsTheFirstTie()
    {
        ExpeditionPriceOverlay.BestIndex([null, 1m, 3m, 3m, 2m]).Should().Be(2);
        ExpeditionPriceOverlay.BestIndex([null, null]).Should().Be(-1);
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void PriceUsesDivinesAtOneAndPreservesConfiguredLowerCurrency()
    {
        var rates = new PriceRates(200m, 100m);
        ExpeditionPriceOverlay.FormatPrice(1m, rates, "chaos-divine").Should().Be("1 div");
        ExpeditionPriceOverlay.FormatPrice(1.5m, rates, "chaos-divine").Should().Be("1.5 div");
        ExpeditionPriceOverlay.FormatPrice(0.5m, rates, "chaos-divine").Should().Be("50 c");
        ExpeditionPriceOverlay.FormatPrice(0.5m, rates, "exalted-divine").Should().Be("100 ex");
        var preferences = new PricingPreferences { PoE2Structure = "chaos-divine", ExpeditionGoodValue = new() { Unit = "exalted" } };
        ExpeditionPriceOverlay.FormatPrice(0.5m, rates, preferences).Should().Be("100 ex");
        ExpeditionPriceOverlay.FormatPrice(1m, rates, preferences).Should().Be("1 div");
        ExpeditionPriceOverlay.FormatPrice(0.5m, rates, preferences with { PoE2Structure = "exalted-divine", ExpeditionGoodValue = new() { Unit = "chaos" } })
            .Should().Be("50 c");
    }

    [DataTestMethod]
    [TestCategory("Boundary")]
    [DataRow(10f, 10f, 80f, 20f, true)]
    [DataRow(10f, -1f, 80f, 20f, false)]
    [DataRow(10f, 90f, 80f, 20f, false)]
    [DataRow(30f, 10f, 80f, 20f, false)]
    [DataRow(10f, 10f, 0f, 20f, false)]
    public void OnlyRowsFullyInsideTheScrollViewportAreUsable(float x, float y, float width, float height, bool expected)
    {
        ExpeditionPriceOverlay.IsInsideViewport(new RectangleF(x, y, width, height), new RectangleF(0, 0, 100, 100))
            .Should().Be(expected);
    }
}
