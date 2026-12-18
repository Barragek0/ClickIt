namespace ClickIt.Tests.Features.Blight;

[TestClass]
public class BlightOverlayTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void IsEnabled_FollowsTowerBuildingInEitherColumn()
    {
        var settings = new ClickItSettings();
        var overlay = new BlightOverlay(new BlightService(settings));

        settings.ClickBlightTowers.Value = true;
        settings.ClickBlight.Value = false;
        overlay.IsEnabled(settings).Should().BeTrue();

        settings.ClickBlight.Value = true;
        settings.ClickBlightTowers.Value = false;
        overlay.IsEnabled(settings).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ShouldRenderDebugLaneLabels_RequiresDebugMode()
    {
        var settings = new ClickItSettings();
        settings.BlightDebugShowLaneLabels.Value = true;

        BlightOverlay.ShouldRenderDebugLaneLabels(settings).Should().BeFalse();

        settings.DebugMode.Value = true;
        BlightOverlay.ShouldRenderDebugLaneLabels(settings).Should().BeTrue();
    }

    [TestMethod]
    public void MeteorLaneUsesTowerColourThenOrangeThenGreenWhenAllRolesAreCovered()
    {
        var strategy = new ChillingSeismicMeteorStrategy();
        Color orange = HostColor.Rgba(255, 128, 0, 100);
        Color green = HostColor.Rgba(0, 200, 0, 100);
        LaneCoverageResult chilling = new(0, true, default, HasChilling: true);

        BlightOverlay.LaneColorFor(default, strategy).Should().Be(HostColor.Rgba(200, 60, 60, 100));
        BlightOverlay.LaneColorFor(chilling, strategy).Should().Be(IBlightTowerStrategy.DefaultTowerColor(BlightTowerType.Chilling));
        BlightOverlay.LaneColorFor(new(0, true, default, HasSeismic: true), strategy).Should().Be(HostColor.Rgba(255, 189, 43, 100));
        BlightOverlay.LaneColorFor(chilling with { HasFireball = true }, strategy).Should().Be(orange);
        BlightOverlay.LaneColorFor(chilling with { HasEmpoweredChilling = true }, strategy).Should().Be(orange);
        BlightOverlay.LaneColorFor(chilling with { HasEmpowering = true, HasFireball = true }, strategy)
            .Should().Be(orange, "an Empowering Tower that does not reach the Chilling Tower is insufficient");

        LaneCoverageResult completed = chilling with { HasEmpoweredChilling = true, HasFireball = true };
        BlightOverlay.LaneColorFor(completed with { ControlRequired = BlightControl.Chilling }, strategy).Should().Be(green);
        BlightOverlay.LaneColorFor(completed, strategy).Should().Be(orange);
        BlightOverlay.LaneColorFor(completed with { HasSeismic = true, HasEmpoweredSeismic = true }, strategy).Should().Be(green);
    }

    [TestMethod]
    public void ArcAndScoutLanesUseTheirOwnDamageAndSupportRequirements()
    {
        Color orange = HostColor.Rgba(255, 128, 0, 100);
        Color green = HostColor.Rgba(0, 200, 0, 100);
        var arc = new LockdownArcStrategy();
        LaneCoverageResult lockdown = new(0, true, default, HasChilling: true, HasFireball: true, HasEmpoweredChilling: true, ControlRequired: BlightControl.Chilling);

        BlightOverlay.LaneColorFor(lockdown, arc).Should().Be(orange, "Fireball cannot fill the Arc role");
        BlightOverlay.LaneColorFor(lockdown with { HasFireball = false, HasShockNova = true }, arc).Should().Be(green);

        var scouts = new EmpoweredScoutsStrategy();
        LaneCoverageResult scout = new(0, false, default, HasSummoning: true, ControlRequired: BlightControl.Seismic);
        BlightOverlay.LaneColorFor(scout, scouts).Should().Be(IBlightTowerStrategy.DefaultTowerColor(BlightTowerType.Summoning));
        BlightOverlay.LaneColorFor(scout with { HasEmpowering = true }, scouts).Should().Be(orange);
        BlightOverlay.LaneColorFor(scout with { HasEmpoweredSummoning = true }, scouts).Should().Be(green);
    }

    [TestMethod]
    public void GetFoundationColour_UnbuiltFoundation_IsDefaultGrey()
    {
        Color dot = new TestStrategy().GetFoundationColour(hasTower: false, BlightTowerType.Chilling);
        dot.Should().Be(IBlightTowerStrategy.DefaultFoundationColour, "an unbuilt foundation dot top half is grey, regardless of planned type");
    }

    [TestMethod]
    public void GetFoundationColour_BuiltTower_UsesStrategyTowerColour()
    {
        Color dot = new TestStrategy().GetFoundationColour(hasTower: true, BlightTowerType.Seismic);
        dot.Should().Be(TestStrategy.SeismicColor, "a built tower dot uses the strategy colour for its current type");
    }

    [TestMethod]
    public void GetFoundationOutline_UsesPlannedTowerTypeColour()
    {
        Color planned = new TestStrategy().GetFoundationOutline(BlightTowerType.Fireball);
        planned.Should().Be(TestStrategy.FireballColor, "the bottom half represents the tower type the plan will build there");
    }

    [TestMethod]
    public void GetTowerRangeColor_DefaultsToPerTypePalette()
    {
        IBlightTowerStrategy strategy = new TestStrategy();
        strategy.GetTowerRangeColor(BlightTowerType.Chilling)
            .Should().Be(IBlightTowerStrategy.DefaultTowerColor(BlightTowerType.Chilling));
        strategy.GetTowerRangeColor(BlightTowerType.Seismic)
            .Should().Be(IBlightTowerStrategy.DefaultTowerColor(BlightTowerType.Seismic));
        strategy.GetTowerRangeColor(BlightTowerType.Fireball)
            .Should().Be(IBlightTowerStrategy.DefaultTowerColor(BlightTowerType.Fireball));
    }

    private static readonly NumericsVector2 ChillingPos = new(1193, 359);
    private static readonly NumericsVector2 SeismicPos = new(1268, 348);
    private static readonly NumericsVector2 FireballPos = new(1305, 342);

    private static BlightPlan BuildScenarioPlan()
        => new(
            new BlightPlanStep[]
            {
                new(BlightPlanAction.Build, ChillingPos, BlightTowerType.Chilling, 1),
                new(BlightPlanAction.Build, SeismicPos, BlightTowerType.Seismic, 1),
                new(BlightPlanAction.Upgrade, ChillingPos, BlightTowerType.Chilling, 2),
                new(BlightPlanAction.Upgrade, ChillingPos, BlightTowerType.Chilling, 3),
                new(BlightPlanAction.Upgrade, SeismicPos, BlightTowerType.Seismic, 2),
                new(BlightPlanAction.Upgrade, SeismicPos, BlightTowerType.Seismic, 3),
                new(BlightPlanAction.Build, FireballPos, BlightTowerType.Fireball, 1),
            },
            version: 5,
            debugSummary: "scenario",
            currentStepIndex: 0);

    [TestMethod]
    public void PendingPlanStepNumbers_ReturnsEmpty_ForNullPlan()
    {
        BlightOverlay.PendingPlanStepNumbers(plan: null, cursor: 0, ChillingPos).Should().BeEmpty();
    }

    [TestMethod]
    public void PendingPlanStepNumbers_ReturnsAllStepsForFoundation_AtCursorZero()
    {
        IReadOnlyList<int> chilling = BlightOverlay.PendingPlanStepNumbers(BuildScenarioPlan(), cursor: 0, ChillingPos);
        chilling.Should().Equal(new[] { 1, 3, 4 }, "build then two upgrades, in plan order");

        IReadOnlyList<int> seismic = BlightOverlay.PendingPlanStepNumbers(BuildScenarioPlan(), cursor: 0, SeismicPos);
        seismic.Should().Equal(new[] { 2, 5, 6 }, "build then two upgrades, interleaved with the chilling tower");

        IReadOnlyList<int> fireball = BlightOverlay.PendingPlanStepNumbers(BuildScenarioPlan(), cursor: 0, FireballPos);
        fireball.Should().Equal(new[] { 7 }, "only the build step is pending at cursor 0");
    }

    [TestMethod]
    public void PendingPlanStepNumbers_SkipsCompletedSteps_BeforeCursor()
    {
        IReadOnlyList<int> chilling = BlightOverlay.PendingPlanStepNumbers(BuildScenarioPlan(), cursor: 1, ChillingPos);
        chilling.Should().Equal(new[] { 3, 4 }, "the completed build step is dropped once the cursor passes it");

        IReadOnlyList<int> seismic = BlightOverlay.PendingPlanStepNumbers(BuildScenarioPlan(), cursor: 1, SeismicPos);
        seismic.Should().Equal(new[] { 2, 5, 6 }, "seismic steps are untouched by the chilling build completing");
    }

    [TestMethod]
    public void PendingPlanStepNumbers_ReturnsEmpty_WhenAllStepsDone()
    {
        IReadOnlyList<int> fireball = BlightOverlay.PendingPlanStepNumbers(BuildScenarioPlan(), cursor: 7, FireballPos);
        fireball.Should().BeEmpty("once every step has run, no numbers remain");
    }

    [TestMethod]
    public void PendingPlanStepNumbers_IgnoresPositionsNotInPlan()
    {
        IReadOnlyList<int> numbers = BlightOverlay.PendingPlanStepNumbers(
            BuildScenarioPlan(), cursor: 0, new NumericsVector2(1, 1));
        numbers.Should().BeEmpty();
    }

    [TestMethod]
    public void GetPendingPlanStepNumbers_MatchesStaticSemantics_AndReusesCachedList()
    {
        var overlay = new BlightOverlay(new BlightService(new ClickItSettings()));
        BlightPlan plan = BuildScenarioPlan();

        IReadOnlyList<int> first = overlay.GetPendingPlanStepNumbers(plan, cursor: 1, SeismicPos);
        first.Should().Equal(new[] { 2, 5, 6 }, "same result as the static tolerance scan from cursor 1");

        // Re-querying the same (plan, cursor, position) returns the cached instance — no per-frame allocation.
        IReadOnlyList<int> second = overlay.GetPendingPlanStepNumbers(plan, cursor: 1, SeismicPos);
        ReferenceEquals(first, second).Should().BeTrue("pending numbers are cached per (plan, cursor)");

        // Advancing the cursor rebuilds the cache, so a different instance comes back.
        IReadOnlyList<int> afterAdvance = overlay.GetPendingPlanStepNumbers(plan, cursor: 3, SeismicPos);
        afterAdvance.Should().Equal(new[] { 5, 6 });
        ReferenceEquals(first, afterAdvance).Should().BeFalse("a new cursor produces a fresh list");
    }

    [TestMethod]
    public void GetPendingPlanStepNumbers_ToleranceFallback_IsCachedToo()
    {
        var overlay = new BlightOverlay(new BlightService(new ClickItSettings()));
        BlightPlan plan = BuildScenarioPlan();
        NumericsVector2 fuzzyPos = new(SeismicPos.X + 0.5f, SeismicPos.Y);

        IReadOnlyList<int> fuzzy = overlay.GetPendingPlanStepNumbers(plan, cursor: 1, fuzzyPos);
        fuzzy.Should().Equal(new[] { 2, 5, 6 }, "positions within the <1 grid-unit tolerance still match");

        IReadOnlyList<int> fuzzyAgain = overlay.GetPendingPlanStepNumbers(plan, cursor: 1, fuzzyPos);
        ReferenceEquals(fuzzy, fuzzyAgain).Should().BeTrue("the tolerance fallback result is cached too");
    }

    [TestMethod]
    public void GetPendingPlanStepNumbers_ReturnsSharedEmpty_ForNullPlan()
    {
        var overlay = new BlightOverlay(new BlightService(new ClickItSettings()));

        IReadOnlyList<int> numbers = overlay.GetPendingPlanStepNumbers(plan: null, cursor: 0, SeismicPos);
        numbers.Should().BeEmpty();
    }

    [TestMethod]
    public void GetPendingNumberTexts_ReturnsFormattedStrings_CachedAcrossCalls()
    {
        var overlay = new BlightOverlay(new BlightService(new ClickItSettings()));
        BlightPlan plan = BuildScenarioPlan();

        IReadOnlyList<string> first = overlay.GetPendingNumberTexts(plan, cursor: 1, SeismicPos);
        first.Should().Equal("2", "5", "6");

        // Same (plan, cursor, position) returns the cached string list — no per-frame ToString.
        IReadOnlyList<string> second = overlay.GetPendingNumberTexts(plan, cursor: 1, SeismicPos);
        ReferenceEquals(first, second).Should().BeTrue("formatted numbers are cached per (plan, cursor)");

        // A new cursor produces a fresh list.
        IReadOnlyList<string> afterAdvance = overlay.GetPendingNumberTexts(plan, cursor: 3, SeismicPos);
        afterAdvance.Should().Equal("5", "6");
        ReferenceEquals(first, afterAdvance).Should().BeFalse("a new cursor produces a fresh list");
    }

    [TestMethod]
    public void IsCurrentStepAt_ReturnsFalse_ForNullPlanOrDonePlan()
    {
        BlightOverlay.IsCurrentStepAt(plan: null, cursor: 0, ChillingPos).Should().BeFalse();

        BlightOverlay.IsCurrentStepAt(BuildScenarioPlan(), cursor: 7, ChillingPos).Should().BeFalse();
    }

    [TestMethod]
    public void IsCurrentStepAt_TargetsOnlyTheFoundationsCurrentStep()
    {
        BlightOverlay.IsCurrentStepAt(BuildScenarioPlan(), cursor: 1, SeismicPos).Should().BeTrue(
            "the current step targets the seismic foundation");
        BlightOverlay.IsCurrentStepAt(BuildScenarioPlan(), cursor: 1, ChillingPos).Should().BeFalse(
            "the chilling foundation is not the current step");

        BlightOverlay.IsCurrentStepAt(BuildScenarioPlan(), cursor: 0, ChillingPos).Should().BeTrue();
        BlightOverlay.IsCurrentStepAt(BuildScenarioPlan(), cursor: 0, FireballPos).Should().BeFalse();
    }

    [TestMethod]
    public void IsCurrentStepAt_ReturnsFalse_ForPositionsNotInPlan()
    {
        BlightOverlay.IsCurrentStepAt(BuildScenarioPlan(), cursor: 0, new NumericsVector2(1, 1)).Should().BeFalse();
    }

    [TestMethod]
    public void DefaultTowerColor_MapsEveryTowerType()
    {
        foreach (BlightTowerType type in Enum.GetValues<BlightTowerType>())
        {
            Color c = IBlightTowerStrategy.DefaultTowerColor(type);
            c.Should().NotBe(default, $"tower type {type} must map to a non-default colour");
            c.A.Should().Be(100, $"tower type {type} colour uses the lane palette alpha so it matches the lanes");
        }
    }

    [TestMethod]
    public void DefaultTowerColor_IsPerTypeStable()
    {
        IBlightTowerStrategy.DefaultTowerColor(BlightTowerType.Chilling)
            .Should().Be(IBlightTowerStrategy.DefaultTowerColor(BlightTowerType.Chilling));
        IBlightTowerStrategy.DefaultTowerColor(BlightTowerType.Chilling)
            .Should().NotBe(IBlightTowerStrategy.DefaultTowerColor(BlightTowerType.Seismic),
                "different tower types use distinguishable colours");
    }

    [TestMethod]
    public void DefaultFoundationColour_IsGrey()
    {
        Color color = IBlightTowerStrategy.DefaultFoundationColour;
        (color.R, color.G, color.B).Should().Be(((byte)128, (byte)128, (byte)128));
    }

    [TestMethod]
    public void DefaultTowerColor_MatchesSharedPalette()
    {
        IBlightTowerStrategy.DefaultTowerColor(BlightTowerType.Fireball).Should().Be(
            HostColor.Rgba(242, 89, 77, 100), "Fireball/Meteor is red, matching the description colouring");
        IBlightTowerStrategy.DefaultTowerColor(BlightTowerType.ShockNova).Should().Be(
            HostColor.Rgba(242, 230, 51, 100), "ShockNova/Arc is yellow, matching the description colouring");
        IBlightTowerStrategy.DefaultTowerColor(BlightTowerType.Summoning).Should().Be(
            HostColor.Rgba(184, 107, 255, 100), "the Summoning/Scout family is purple, matching the description colouring");
        IBlightTowerStrategy.DefaultTowerColor(BlightTowerType.Seismic).Should().Be(
            HostColor.Rgba(255, 189, 43, 100), "Seismic is golden yellow, matching the description colouring");
        IBlightTowerStrategy.DefaultTowerColor(BlightTowerType.Chilling).Should().Be(
            HostColor.Rgba(77, 158, 255, 100), "Chilling is blue, matching the description colouring");
        IBlightTowerStrategy.DefaultTowerColor(BlightTowerType.Empowering).Should().Be(
            HostColor.Rgba(89, 217, 89, 100), "Empowering is green, matching the description colouring");
    }

    [TestMethod]
    public void ShouldRenderTowerDot_UnplannedPosition_ShowsNoDot()
    {
        BlightOverlay.ShouldRenderTowerDot(isCurrentStep: false, pendingStepCount: 0)
            .Should().BeFalse("an unplanned foundation shows no dot");
        BlightOverlay.ShouldRenderTowerDot(isCurrentStep: false, pendingStepCount: 3)
            .Should().BeTrue("a foundation targeted by pending plan steps shows a dot");
        BlightOverlay.ShouldRenderTowerDot(isCurrentStep: true, pendingStepCount: 0)
            .Should().BeTrue("the current step target shows a dot");
    }

    [TestMethod]
    public void ShouldRenderTowerDot_BuiltTower_ShowsOnlyWhileInPlan()
    {
        BlightOverlay.ShouldRenderTowerDot(isCurrentStep: false, pendingStepCount: 2)
            .Should().BeTrue("still part of the build plan (pending upgrades)");

        BlightOverlay.ShouldRenderTowerDot(isCurrentStep: true, pendingStepCount: 0)
            .Should().BeTrue("the current step target keeps its dot");

        BlightOverlay.ShouldRenderTowerDot(isCurrentStep: false, pendingStepCount: 0)
            .Should().BeFalse("a finished tower is no longer part of the plan");
    }

    // ── Lane label world-midpoint projection ──

    private static readonly NumericsVector2 LanePointA = new(100, 100);
    private static readonly NumericsVector2 LanePointB = new(200, 200);

    private static LaneCoverageResult[] LaneCoverageWithParent(int segmentIndex, int parentIndex)
    {
        LaneCoverageResult[] coverage = new LaneCoverageResult[segmentIndex + 1];
        coverage[segmentIndex] = new LaneCoverageResult(parentIndex, true, new NumericsVector2(150, 150));
        return coverage;
    }

    [TestMethod]
    public void ResolveSegmentWorldMidpoint_AveragesBothEndpointWorldPositions()
    {
        var worldByGrid = new Dictionary<NumericsVector2, NumericsVector3>
        {
            [LanePointA] = new(1000f, 1000f, 50f),
            [LanePointB] = new(2000f, 2000f, 70f),
        };
        NumericsVector2[] pathways = [LanePointA, LanePointB];

        NumericsVector3? midpoint = BlightOverlay.ResolveSegmentWorldMidpoint(
            pathways, LaneCoverageWithParent(1, 0), segmentIndex: 1, worldByGrid);

        midpoint.Should().NotBeNull();
        midpoint!.Value.X.Should().Be(1500f);
        midpoint.Value.Y.Should().Be(1500f);
        // Terrain Z is averaged too — projecting the grid point at Z=0 would sit off the lane.
        midpoint.Value.Z.Should().Be(60f);
    }

    [TestMethod]
    public void ResolveSegmentWorldMidpoint_ReturnsNull_WhenParentIndexOutOfRange()
    {
        var worldByGrid = new Dictionary<NumericsVector2, NumericsVector3>
        {
            [LanePointA] = new(1000f, 1000f, 50f),
            [LanePointB] = new(2000f, 2000f, 70f),
        };
        NumericsVector2[] pathways = [LanePointA, LanePointB];

        BlightOverlay.ResolveSegmentWorldMidpoint(
                pathways, LaneCoverageWithParent(1, -1), segmentIndex: 1, worldByGrid)
            .Should().BeNull("a segment without a parent has no line to centre the label on");
    }

    [TestMethod]
    public void ResolveSegmentWorldMidpoint_ReturnsNull_WhenEndpointWorldPositionUnavailable()
    {
        // Only one endpoint has a cached world position (the other streamed out) — fall back to the ground-plane projection rather than place the label off one of the line's ends.
        var worldByGrid = new Dictionary<NumericsVector2, NumericsVector3>
        {
            [LanePointA] = new(1000f, 1000f, 50f),
        };
        NumericsVector2[] pathways = [LanePointA, LanePointB];

        BlightOverlay.ResolveSegmentWorldMidpoint(
                pathways, LaneCoverageWithParent(1, 0), segmentIndex: 1, worldByGrid)
            .Should().BeNull();
    }

    private sealed class TestStrategy : IBlightTowerStrategy
    {
        internal static readonly Color SeismicColor = HostColor.Rgba(10, 20, 30, 255);
        internal static readonly Color FireballColor = HostColor.Rgba(40, 50, 60, 255);

        public string Name => "Test";
        public string Description => "";
        public IReadOnlyList<TowerBuildRule> Rules => [];

        public TowerBuildRule? GetRule(BlightTowerType type) => null;

        public Color GetFoundationColour(bool hasTower, BlightTowerType currentType)
            => hasTower ? SeismicColor : IBlightTowerStrategy.DefaultFoundationColour;

        public Color GetFoundationOutline(BlightTowerType plannedType)
            => plannedType == BlightTowerType.Fireball ? FireballColor : Color.Gray;

        public Color GetTowerRangeColor(BlightTowerType type)
            => IBlightTowerStrategy.DefaultTowerColor(type);
    }
}
