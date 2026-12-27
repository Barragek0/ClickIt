namespace ClickIt.Tests.PoE2.Features.Click;

using global::ClickIt.Features.Pricing;

[TestClass]
public class ExpeditionRemnantAutomationTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void OffscreenWalkRequiresTheSameUnchosenRemnantAndCurrentOffer()
    {
        var offer = new ExpeditionRemnantOfferPolicy.Offer("reward", "Reward", 1, 1m);
        var remembered = new ExpeditionPriceOverlay.SiteRemnant(null!, 1, 2, new(667, 1058),
            new(1, -1, "", 81, "Test", null), offer, false, false, "", Color.Green, Loaded: false);
        ExpeditionRemnantAutomationPolicy.SameWalkTarget(remembered, remembered, autoChoose: true).Should().BeTrue();
        ExpeditionRemnantAutomationPolicy.SameWalkTarget(remembered, remembered with { HasSelection = true }, autoChoose: true).Should().BeFalse();
        ExpeditionRemnantAutomationPolicy.SameWalkTarget(remembered, remembered with { Offer = offer with { Price = 2m } }, autoChoose: true).Should().BeFalse();
        ExpeditionRemnantAutomationPolicy.SameWalkTarget(remembered, remembered with { Loaded = true }, autoChoose: true).Should().BeFalse();
        var unpriced = remembered with { Offer = null };
        ExpeditionRemnantAutomationPolicy.SameWalkTarget(unpriced, unpriced, autoChoose: false).Should().BeTrue();
        ExpeditionRemnantAutomationPolicy.SameWalkTarget(unpriced, unpriced, autoChoose: true).Should().BeFalse();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(false, 0, 0, true)]
    [DataRow(false, 301, 151, true)]
    [DataRow(false, 300, 0, false)]
    [DataRow(false, 0, 150, false)]
    [DataRow(true, 301, 151, false)]
    public void StandaloneRemnantDoesNotRequireAnExplosiveRoute(bool grand, int detonatorDistance, int markerDistance, bool standalone)
    {
        NumericsVector2 remnant = new(667, 1058);
        var evidence = new ExpeditionRemnantAutomationPolicy.SiteEvidence(grand,
            detonatorDistance == 0 ? [] : [remnant + new NumericsVector2(detonatorDistance, 0)],
            markerDistance == 0 ? [] : [remnant + new NumericsVector2(0, markerDistance)]);
        evidence.IsStandalone(remnant).Should().Be(standalone);
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(MechanicIds.ExpeditionShatterRemnants, true)]
    [DataRow(MechanicIds.ExpeditionBetterCurrencyChests, true)]
    [DataRow(MechanicIds.ExpeditionCurrencyChests, true)]
    [DataRow(MechanicIds.ExpeditionUniqueChests, true)]
    [DataRow(MechanicIds.ExpeditionGenericChests, true)]
    [DataRow(MechanicIds.ExpeditionOtherChests, true)]
    [DataRow(MechanicIds.Items, false)]
    [DataRow(null, false)]
    public void OpeningARemnantYieldsToOtherExpeditionLabels(string? mechanicId, bool yields)
        => ExpeditionRemnantAutomationPolicy.YieldsToExpeditionLabel(mechanicId).Should().Be(yields);

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(false, false, false, true)]
    [DataRow(false, true, false, false)]
    [DataRow(false, true, true, true)]
    [DataRow(true, false, false, false)]
    [DataRow(true, true, true, false)]
    public void RemnantOpeningRequiresAnUnselectedReward(bool chosen, bool autoChoose, bool priced, bool opens)
    {
        ExpeditionRemnantOfferPolicy.Offer? offer = priced ? new("reward", "Reward", 1, 1m) : null;
        ExpeditionRemnantAutomationPolicy.CanOpenReward(chosen, autoChoose, offer).Should().Be(opens);
    }

    [DataTestMethod]
    [TestCategory("Boundary")]
    [DataRow(false, null, true)]
    [DataRow(false, 99, true)]
    [DataRow(true, null, false)]
    [DataRow(true, 0, false)]
    [DataRow(true, 99, false)]
    [DataRow(true, 100, false)]
    [DataRow(true, 101, true)]
    public void GoodValueFilterRequiresAPriceAboveTheThreshold(bool enabled, int? priceUnits, bool expected)
    {
        var preferences = new PricingPreferences { ExpeditionGoodValue = new() { Unit = "chaos", ChaosAmount = 1m } };
        decimal? price = priceUnits / 10000m;
        ExpeditionRemnantAutomationPolicy.MeetsGoodValue(price, enabled, preferences, new PriceRates(20m, 100m))
            .Should().Be(expected);
    }

    [DataTestMethod]
    [TestCategory("Boundary")]
    [DataRow("chaos", 0.01, 0.0101)]
    [DataRow("exalted", 0.05, 0.0501)]
    [DataRow("divine", 1.0, 1.0001)]
    public void GoodValueFilterUsesTheSelectedCurrency(string unit, double threshold, double above)
    {
        var preferences = new PricingPreferences
        {
            ExpeditionGoodValue = new() { Unit = unit, ChaosAmount = 1m, ExaltedAmount = 1m, DivineAmount = 1m }
        };
        var rates = new PriceRates(20m, 100m);
        ExpeditionRemnantAutomationPolicy.MeetsGoodValue((decimal)threshold, true, preferences, rates).Should().BeFalse();
        ExpeditionRemnantAutomationPolicy.MeetsGoodValue((decimal)above, true, preferences, rates).Should().BeTrue();
        ExpeditionRemnantAutomationPolicy.MeetsGoodValue((decimal)above, true, preferences, null).Should().BeFalse();
        if (unit == "chaos")
            ExpeditionRemnantAutomationPolicy.MeetsGoodValue((decimal)above, true, preferences, new PriceRates(20m, null)).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Settings")]
    public void RemnantThresholdIgnoresTheOldOptionSetting()
    {
        var settings = new ClickItSettings();
        settings.ClickExpeditionRemnants.Value = true;
        settings.ExpeditionOptionGoodValueOnly.Value = true;
        ExpeditionRemnantAutomationPolicy.OnlyAboveGoodValue(settings).Should().BeFalse();
        settings.ExpeditionRemnantsGoodValueOnly.Value = true;
        ExpeditionRemnantAutomationPolicy.OnlyAboveGoodValue(settings).Should().BeTrue();
        settings.ClickExpeditionRemnants.Value = false;
        ExpeditionRemnantAutomationPolicy.OnlyAboveGoodValue(settings).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ANewClickHoldClearsPlacementFailureAndExhaustedAimProbes()
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var port = (ClickAutomationPort)RuntimeHelpers.GetUninitializedObject(typeof(ClickAutomationPort));
        var state = new PluginContext();
        state.Services.ClickAutomationPort = port;
        var block = typeof(ClickAutomationPort).GetField("_expeditionPlacementBlocked", flags)!;
        var aimSample = typeof(ClickAutomationPort).GetField("_expeditionAimSample", flags)!;
        block.SetValue(port, (1, 100L));
        aimSample.SetValue(port, ExpeditionPlacementPolicy.CoverageProbeCount);

        PluginInputHost.HandleHotkeyPressed(state);
        block.GetValue(port).Should().Be((1, 100L));
        aimSample.GetValue(port).Should().Be(ExpeditionPlacementPolicy.CoverageProbeCount);

        PluginInputHost.HandleHotkeyPressed(state, freshActivation: true);
        block.GetValue(port).Should().BeNull();
        aimSample.GetValue(port).Should().Be(0);
    }

    [DataTestMethod]
    [TestCategory("Scenario")]
    [DataRow(false, true, false, (int)ExpeditionPlacementPolicy.Step.ApproachChain)]
    [DataRow(false, true, true, (int)ExpeditionPlacementPolicy.Step.Toggle)]
    [DataRow(false, false, false, (int)ExpeditionPlacementPolicy.Step.WalkToPlacement)]
    [DataRow(false, false, true, (int)ExpeditionPlacementPolicy.Step.WalkToPlacement)]
    [DataRow(true, false, false, (int)ExpeditionPlacementPolicy.Step.Toggle)]
    [DataRow(true, false, true, (int)ExpeditionPlacementPolicy.Step.Toggle)]
    [DataRow(true, true, false, (int)ExpeditionPlacementPolicy.Step.Aim)]
    public void PlacementMovesOrTogglesAccordingToClickabilityAndTheGameMode(bool active, bool canAim, bool withinRange, int expected)
        => ((int)ExpeditionPlacementPolicy.NextStep(active, canAim, withinRange)).Should().Be(expected);

    [TestMethod]
    [TestCategory("Boundary")]
    public void PlacementKeyAndRangeRejectUnsafeInputs()
    {
        ExpeditionPlacementPolicy.WithinModeRange(new(100, 100), new(274, 100)).Should().BeTrue();
        ExpeditionPlacementPolicy.WithinModeRange(new(100, 100), new(275, 100)).Should().BeFalse();
        ExpeditionPlacementPolicy.WithinModeRange(default, new(100, 100)).Should().BeFalse();
        ExpeditionPlacementPolicy.WithinModeRange(new(float.NaN, 1), new(100, 100)).Should().BeFalse();
        ExpeditionPlacementPolicy.IsUsableKey(Keys.V).Should().BeTrue();
        ExpeditionPlacementPolicy.IsUsableKey(Keys.None).Should().BeFalse();
        ExpeditionPlacementPolicy.IsUsableKey(Keys.LButton).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Settings")]
    public void PlacementKeyDefaultsToVAndPreservesAReboundKey()
    {
        var settings = new ClickItSettings();
        settings.ExpeditionPlacementKey.Value.Key.Should().Be(Keys.V);
        settings.ExpeditionPlacementKey = new HotkeyNodeV2(Keys.F6);
        var restored = JsonConvert.DeserializeObject<ClickItSettings>(JsonConvert.SerializeObject(settings))!;
        restored.ExpeditionPlacementKey.Value.Key.Should().Be(Keys.F6);
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void PlacementRequiresAReadableHighlightedRemnant()
    {
        ExpeditionPlacementPolicy.RemnantHighlighted(null).Should().BeFalse();
        ExpeditionPlacementPolicy.RemnantHighlighted([new PoEMemoryComponents.StateMachineState("glow_epk", 0)]).Should().BeFalse();
        ExpeditionPlacementPolicy.RemnantHighlighted([new PoEMemoryComponents.StateMachineState("in_range", 1)]).Should().BeFalse();
        ExpeditionPlacementPolicy.RemnantHighlighted([new PoEMemoryComponents.StateMachineState("glow_epk", 1)]).Should().BeTrue();
        ExpeditionPlacementPolicy.RemnantHighlighted([new PoEMemoryComponents.StateMachineState("in_placing_range", 1)]).Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void ExplosiveLandingCanShiftWhenTheGameAllowsItAndEveryPlannedRewardRemainsCovered()
    {
        var target = new NumericsVector2(100, 200);
        ExpeditionPriceOverlay.SiteRemnant[] expected =
        [
            default(ExpeditionPriceOverlay.SiteRemnant) with { Grid = new(94, 200) },
            default(ExpeditionPriceOverlay.SiteRemnant) with { Grid = new(110, 200) }
        ];
        var probes = Enumerable.Range(0, ExpeditionPlacementPolicy.CoverageProbeCount)
            .Select(sample => ExpeditionPlacementPolicy.AimCell(target, sample, hasTargets: true)).ToArray();
        probes.Should().OnlyHaveUniqueItems().And.Contain(new NumericsVector2(104, 200));
        probes[0].Should().Be(target);
        ExpeditionPlacementPolicy.MatchesLanding(target, new(104, 200), expected, 10).Should().BeTrue();
        ExpeditionPlacementPolicy.MatchesLanding(target, new(105, 200), expected, 10).Should().BeFalse();
        ExpeditionPlacementPolicy.MatchesLanding(target, new(102, 200), [], 10).Should().BeTrue();
        ExpeditionPlacementPolicy.MatchesLanding(target, new(103, 200), [], 10).Should().BeFalse();
        ExpeditionPlacementPolicy.MatchesLanding(target, new(float.NaN, 200), expected, 10).Should().BeFalse();
        ExpeditionPlacementPolicy.AllowsLanding("marker.ao", 0).Should().BeTrue();
        ExpeditionPlacementPolicy.AllowsLanding("marker_fail.ao", 0).Should().BeFalse();
        ExpeditionPlacementPolicy.AllowsLanding("marker.ao", 1).Should().BeFalse();
        ExpeditionPlacementPolicy.AllowsLanding(null, null).Should().BeFalse();
        ExpeditionPlacementPolicy.AllowsLanding(null, 0).Should().BeTrue();
        NumericsVector2[] before = [new(10, 10), new(20, 20)];
        ExpeditionPlacementPolicy.Confirmed(before, [.. before, target], target).Should().BeTrue();
        ExpeditionPlacementPolicy.Confirmed(before, [new(11, 10), before[1], target], target).Should().BeFalse();
        ExpeditionPlacementPolicy.Confirmed(before, [.. before], target).Should().BeFalse();
        ExpeditionPlacementPolicy.Confirmed(before, [.. before, new(101, 200)], target).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void RouteModeOnlySelectsTheCurrentValuableRewardInsideAPlacedBlast()
    {
        var preferences = new PricingPreferences();
        var market = new PricingSnapshot(new(PricingHost.PoE2, PricingProvider.PoeNinja, "Test"), DateTimeOffset.UtcNow,
            new PriceRates(20m, 100m), System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<MarketItemKey, decimal>()), []);
        var offer = new ExpeditionRemnantOfferPolicy.Offer("reward", "Test", 1, 0.02m);
        var remnant = new ExpeditionPriceOverlay.SiteRemnant(null!, 5, 6, new(120, 100), default, offer, false, true, "", Color.Green);
        var frame = new ExpeditionPriceOverlay.SiteFrame(1, 0, preferences, market, true, [remnant]);
        var detonator = new ExpeditionPriceOverlay.Detonator(7, new(50, 100), 4,
            System.Collections.Immutable.ImmutableArray.Create(new NumericsVector2(100, 100)));
        var site = new ExpeditionPriceOverlay.RouteSite(frame, detonator, null!, null!, 8, new(30, 90),
            System.Collections.Immutable.ImmutableArray.Create(detonator.Grid));

        ExpeditionRemnantAutomationPolicy.IsCoveredValuable(site, 5, 6, "reward", 0.02m).Should().BeTrue();
        ExpeditionRemnantAutomationPolicy.IsCoveredValuable(site, 5, 6, "other", 0.02m).Should().BeFalse();
        ExpeditionRemnantAutomationPolicy.IsCoveredValuable(site, 5, 6, "reward", 0.01m).Should().BeFalse();
        ExpeditionRemnantAutomationPolicy.IsCoveredValuable(site with { Site = detonator with { Placed = [] } }, 5, 6, "reward", 0.02m).Should().BeFalse();
        ExpeditionRemnantAutomationPolicy.IsCoveredValuable(site with { Range = new(10, 90) }, 5, 6, "reward", 0.02m).Should().BeFalse();
        ExpeditionRemnantAutomationPolicy.IsCoveredValuable(site with { Remnants = frame with { Remnants = [remnant with { Grid = new(130, 100) }] } }, 5, 6, "reward", 0.02m).Should().BeTrue();
        ExpeditionRemnantAutomationPolicy.IsCoveredValuable(site with { Remnants = frame with { Remnants = [remnant with { Grid = new(131, 100) }] } }, 5, 6, "reward", 0.02m).Should().BeFalse();
        ExpeditionRemnantAutomationPolicy.IsCoveredValuable(site with { Remnants = frame with { Remnants = [remnant with { HasSelection = true }] } }, 5, 6, "reward", 0.02m).Should().BeFalse();
        ExpeditionRemnantAutomationPolicy.IsCoveredValuable(site with { Remnants = frame with { Preferences = preferences with
            { ExpeditionGoodValue = new PricingThresholdSettings { Unit = "chaos", ChaosAmount = 3m } } } }, 5, 6, "reward", 0.02m).Should().BeFalse();

        // Supplied dump: the remnant is inside the placed blast even though its in_range state is zero.
        var dumpDetonator = detonator with { Grid = new(775, 1125), Placed = System.Collections.Immutable.ImmutableArray.Create(new NumericsVector2(692, 1062)) };
        var dumpSite = site with { Site = dumpDetonator, Remnants = frame with { Remnants = [remnant with { Grid = new(685, 1052) }] },
            Sites = System.Collections.Immutable.ImmutableArray.Create(dumpDetonator.Grid), Range = new(37, 108) };
        ExpeditionRemnantAutomationPolicy.IsCoveredValuable(dumpSite, 5, 6, "reward", 0.02m).Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void PricedRemnantsUsePriorityRankingAndKeepSourceOrderForTies()
    {
        var priority = new MechanicPriorityContext(new Dictionary<string, int> { [MechanicIds.ExpeditionShatterRemnants] = 0 },
            new HashSet<string>(), new Dictionary<string, int>(), 0);
        var candidates = new List<ExpeditionRemnantAutomationPolicy.RankedRemnant>
        {
            new(0, 50f, CandidateRankingEngine.BuildRank(50f, MechanicIds.ExpeditionShatterRemnants, priority)),
            new(1, 10f, CandidateRankingEngine.BuildRank(10f, MechanicIds.ExpeditionShatterRemnants, priority)),
            new(2, 10f, CandidateRankingEngine.BuildRank(10f, MechanicIds.ExpeditionShatterRemnants, priority))
        };

        ExpeditionRemnantAutomationPolicy.SortCandidates(candidates);

        candidates.Select(candidate => candidate.Index).Should().Equal(1, 2, 0);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ChoiceDispatchPreventsRetryUntilAreaResetWhileFailedOpeningCanRetry()
    {
        ExpeditionRemnantAutomationPolicy.RetryAt(chosen: true, now: 1000).Should().Be(long.MaxValue);
        ExpeditionRemnantAutomationPolicy.RetryAt(chosen: false, now: 1000).Should().Be(3000);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ChoiceRequiresThePreviewedRecipeAndTheSameBestPrice()
    {
        ExpeditionPriceOverlay.Row[] rows =
        [
            new(null!, 1, "preview", 2m, "2 c"),
            new(null!, 2, "tie", 2m, "2 c"),
            new(null!, 3, "other", 1m, "1 c")
        ];
        ExpeditionRemnantAutomationPolicy.CanSelect(rows, 1, "preview", 2m).Should().BeTrue();
        ExpeditionRemnantAutomationPolicy.CanSelect(rows, 2, "preview", 2m).Should().BeFalse();
        ExpeditionRemnantAutomationPolicy.CanSelect(rows, 1, "missing", 2m).Should().BeFalse();
        ExpeditionRemnantAutomationPolicy.CanSelect(rows, -1, "preview", 2m).Should().BeFalse();
        ExpeditionRemnantAutomationPolicy.CanSelect(rows, 1, "preview", 0m).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ConsecutiveRemnantWindowsCanReuseThePanelAddress()
    {
        ExpeditionPriceOverlay.Row row = new(null!, 11, "first", 2m, "2 c");
        var chosen = new ExpeditionPriceOverlay.Frame(1, 10, new PricingPreferences(), null!, null!, 42, null!, [row], 0);

        ExpeditionRemnantAutomationPolicy.SameWindow(chosen, chosen with { At = 11, Rows = [row with { Price = 3m }] }).Should().BeTrue();
        ExpeditionRemnantAutomationPolicy.SameWindow(chosen, chosen with { At = 12, Rows = [row with { RecipeId = "second" }] }).Should().BeFalse();
        ExpeditionRemnantAutomationPolicy.SameWindow(chosen, chosen with { At = 13, Rows = [row with { Address = 12 }] }).Should().BeFalse();
        ExpeditionRemnantAutomationPolicy.SameWindow(chosen, chosen with { At = 14, OpenRevision = 1 }).Should().BeFalse();
    }

    [DataTestMethod]
    [TestCategory("Boundary")]
    [DataRow(20f, 0)]
    [DataRow(-1f, 120)]
    [DataRow(91f, -120)]
    public void ScrollDirectionFollowsTheClippedRow(float top, int expected)
    {
        ExpeditionRemnantAutomationPolicy.ScrollDelta(new RectangleF(0, top, 100, 10), new RectangleF(0, 0, 100, 100))
            .Should().Be(expected);
    }
}
