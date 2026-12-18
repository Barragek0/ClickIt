
namespace ClickIt.Tests.Features.Blight;

[TestClass]
public class BlightPlannerTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void PhasedStrategyDamageRule_MatchesOriginalEnumerationForEveryResolvedStrategy()
    {
        foreach (BlightTowerStrategy id in Enum.GetValues<BlightTowerStrategy>())
        {
            IBlightTowerStrategy strategy = BlightStrategyResolver.Resolve(id);
            if (!strategy.UsesPhasedLockdown)
                continue;

            strategy.Rules.Should().BeOfType<TowerBuildRule[]>();
            TowerBuildRule expected = strategy.Rules.First(static rule => rule.Specialization >= 0);
            strategy.Rules.AsValueEnumerable().First(static rule => rule.Specialization >= 0).Should().Be(expected);
        }

        TowerBuildRule[] noRules = [];
        Action original = () => noRules.First(static rule => rule.Specialization >= 0);
        Action converted = () => noRules.AsValueEnumerable().First(static rule => rule.Specialization >= 0);
        original.Should().Throw<InvalidOperationException>();
        converted.Should().Throw<InvalidOperationException>();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void StrategyRuleLookup_ReturnsFirstMatchingRuleOrNull()
    {
        IBlightTowerStrategy[] strategies =
        [new ChillingSeismicMeteorStrategy(), new LockdownArcStrategy(), new EmpoweredScoutsStrategy()];
        foreach (IBlightTowerStrategy strategy in strategies)
        {
            foreach (BlightTowerType type in Enum.GetValues<BlightTowerType>().Append((BlightTowerType)(-1)))
            {
                TowerBuildRule? expected = null;
                foreach (TowerBuildRule rule in strategy.Rules)
                {
                    if (rule.TowerType != type)
                        continue;
                    expected = rule;
                    break;
                }
                strategy.GetRule(type).Should().Be(expected);
            }
        }

        var scouts = new EmpoweredScoutsStrategy();
        scouts.Rules.Count(rule => rule.TowerType == BlightTowerType.Summoning).Should().BeGreaterThan(1);
        scouts.GetRule(BlightTowerType.Summoning)!.Value.IsCoverageTower.Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void AllBranchesCovered_RequiresEveryBranchOfEveryType()
    {
        var method = typeof(BlightPlanner).GetMethod("AllBranchesCovered", BindingFlags.NonPublic | BindingFlags.Static)!;
        var planned = new Dictionary<BlightTowerType, bool[]>
        {
            [BlightTowerType.Chilling] = [true, true],
            [BlightTowerType.Seismic] = [true, false]
        };
        ((bool)method.Invoke(null, [planned])!).Should().BeFalse();
        planned[BlightTowerType.Seismic][1] = true;
        ((bool)method.Invoke(null, [planned])!).Should().BeTrue();
        planned.Clear();
        ((bool)method.Invoke(null, [planned])!).Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void LockdownCoverage_RequiresAnySegmentWithinTheInclusiveRadius()
    {
        var covers = typeof(BlightLockdownPlanner).GetMethod("Covers", BindingFlags.NonPublic | BindingFlags.Static)!;
        var tower = new BlightCachedTower(new NumericsVector2(0, 0), BlightTowerType.Chilling);
        var outside = new BlightLockdownPlanner.Lane([new NumericsVector2(6, 0)], false);
        var boundaryAfterOutside = new BlightLockdownPlanner.Lane([new NumericsVector2(6, 0), new NumericsVector2(3, 4)], false);
        var empty = new BlightLockdownPlanner.Lane([], false);

        ((bool)covers.Invoke(null, [tower, outside, 25f])!).Should().BeFalse();
        ((bool)covers.Invoke(null, [tower, boundaryAfterOutside, 25f])!).Should().BeTrue();
        ((bool)covers.Invoke(null, [tower, empty, 25f])!).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void LockdownPlanner_EnumeratesReadOnlyTowersLanesAndSegments()
    {
        var segments = new EnumeratorOnlyReadOnlyList<NumericsVector2>(new NumericsVector2(100, 100));
        var lane = new BlightLockdownPlanner.Lane(segments, false);
        BlightCachedTower[] towers =
        [
            new(new(100, 99), BlightTowerType.Chilling),
            new(new(99, 100), BlightTowerType.Chilling)
        ];
        var enumeratedTowers = new EnumeratorOnlyReadOnlyList<BlightCachedTower>(towers);
        var enumeratedLanes = new EnumeratorOnlyReadOnlyList<BlightLockdownPlanner.Lane>(lane);
        TowerBuildRule meteor = new ChillingSeismicMeteorStrategy().GetRule(BlightTowerType.Fireball)!.Value;

        BlightPlan expected = BlightLockdownPlanner.Build(towers, [lane], meteor, 1, NumericsVector2.Zero);
        BlightPlan actual = BlightLockdownPlanner.Build(enumeratedTowers, enumeratedLanes, meteor, 1, NumericsVector2.Zero);

        expected.Steps.Should().NotBeEmpty();
        actual.Steps.Should().Equal(expected.Steps);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void Planner_EnumeratesRulesForPriorityGrouping()
    {
        TowerBuildRule rule = new ChillingSeismicMeteorStrategy().GetRule(BlightTowerType.Fireball)!.Value;
        var rules = new CountingRuleList([rule]);
        BlightCachedTower[] towers = [new(new NumericsVector2(0, 0), BlightTowerType.Chilling)];

        _ = BlightPlanner.Build(towers, [], rules, 1);

        rules.EnumerationCount.Should().Be(1);
    }

    private sealed class CountingRuleList(TowerBuildRule[] rules) : IReadOnlyList<TowerBuildRule>
    {
        public int EnumerationCount { get; private set; }
        public int Count => rules.Length;
        public TowerBuildRule this[int index] => rules[index];
        public IEnumerator<TowerBuildRule> GetEnumerator()
        {
            EnumerationCount++;
            return ((IEnumerable<TowerBuildRule>)rules).GetEnumerator();
        }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    [TestMethod]
    [TestCategory("Parity")]
    public void LockdownStrategies_PreserveRuleOrderFlagsAndDescriptions()
    {
        IBlightTowerStrategy meteor = new ChillingSeismicMeteorStrategy();
        IBlightTowerStrategy arc = new LockdownArcStrategy();
        BlightTowerType[] expectedTypes = [BlightTowerType.Chilling, BlightTowerType.Seismic, BlightTowerType.Fireball, BlightTowerType.Empowering];

        meteor.Rules.Select(rule => rule.TowerType).Should().Equal(expectedTypes);
        arc.Rules.Select(rule => rule.TowerType).Should().Equal(BlightTowerType.Chilling, BlightTowerType.Seismic, BlightTowerType.ShockNova, BlightTowerType.Empowering);
        meteor.Rules[0].Should().Be(arc.Rules[0]);
        meteor.Rules[1].Should().Be(arc.Rules[1]);

        foreach (IBlightTowerStrategy strategy in new[] { meteor, arc })
        {
            strategy.UsesPhasedLockdown.Should().BeTrue();
            strategy.Rules[0].Priority.Should().Be(TowerBuildPriority.Critical);
            strategy.Rules[0].MaxUpgradeLevel.Should().Be(3);
            strategy.Rules[0].IsCoverageTower.Should().BeTrue();
            strategy.Rules[0].UpgradePolicy.Should().Be(TowerUpgradePolicy.BuildThenUpgradeForCoverage);
            strategy.Rules[0].UpgradeBeforeMovingOntoLowerPriority.Should().BeTrue();
            strategy.Rules[1].Should().Be(strategy.Rules[0] with { TowerType = BlightTowerType.Seismic });
            strategy.Rules[2].Priority.Should().Be(TowerBuildPriority.High);
            strategy.Rules[2].MaxUpgradeLevel.Should().Be(4);
            strategy.Rules[2].AlwaysUpgradeBeforeBuildingNew.Should().BeTrue();
            strategy.Rules[3].EmpowerTargets.Should().Equal(BlightTowerType.Seismic, BlightTowerType.Chilling);
        }

        meteor.Rules[2].Specialization.Should().Be((int)TowerSpecialization.Meteor);
        arc.Rules[2].Specialization.Should().Be((int)TowerSpecialization.ArcTower);
        meteor.Description.Should().Contain("Covers every lane segment with Meteors");
        arc.Description.Should().Contain("Covers every lane segment with Arc Towers");
        meteor.Description.Should().EndWith("- Indigo + Violet -> Meteor Tower (Burning Ground)\n");
        arc.Description.Should().EndWith("- Silver + Clear -> Arc Tower (+1 repeat)");
        meteor.Rules[3].TowersToEmpower.Should().NotBeSameAs(arc.Rules[3].TowersToEmpower);
    }

    [TestMethod]
    public void CoverageRule_TowersPerBranch2_PlacesTwoTowersOnBranch()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = Foundations(
            (5, 0),  // F0 — closest to pump, covers segment 1 at base level
            (15, 0), // F1 — redundancy slot
            (25, 0)); // F2 — unused

        TowerBuildRule chilling = TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Chilling)
            .SetPriority(TowerBuildPriority.Critical)
            .SetMaxUpgradeLevel(3)
            .TreatAsCoverageTower()
            .TowersPerBranch(2)
            .Build();

        BlightPlan plan = BuildPlan(lane, foundations, [chilling], pump: new NumericsVector2(0, 0));

        var chillBuilds = plan.Steps
            .Where(s => s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Chilling)
            .ToList();

        chillBuilds.Should().HaveCount(2, "TowersPerBranch(2) should place two Chilling towers");
        chillBuilds[0].FoundationPosition.X.Should().BeApproximately(5f, 0.01f, "first slot hugs the pump");
        chillBuilds[1].FoundationPosition.X.Should().BeApproximately(15f, 0.01f, "second slot is the redundancy tower");
    }

    [TestMethod]
    public void CoverageRule_MaxBuildCount1_CapsPerBranchSlots()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = Foundations((5, 0), (15, 0), (25, 0));

        TowerBuildRule chilling = TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Chilling)
            .SetPriority(TowerBuildPriority.Critical)
            .SetMaxUpgradeLevel(3)
            .TreatAsCoverageTower()
            .TowersPerBranch(3)
            .MaxBuildCount(1)
            .Build();

        BlightPlan plan = BuildPlan(lane, foundations, [chilling], pump: new NumericsVector2(0, 0));

        int chillBuilds = plan.Steps.Count(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Chilling);
        chillBuilds.Should().Be(1, "MaxBuildCount(1) caps coverage towers");
    }

    [TestMethod]
    public void FillRule_MaxBuildCount2_OnlyAssignsTwoFoundations()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = Foundations(
            (5, 0),   // Chilling
            (5, 5),   // Seismic
            (20, 0),  // fill candidate 1
            (25, 5),  // fill candidate 2
            (30, 0),  // fill candidate 3
            (35, 5),  // fill candidate 4
            (40, 0)); // fill candidate 5

        var rules = CoverageRules();
        rules.Add(TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Fireball)
            .SetPriority(TowerBuildPriority.High)
            .SetMaxUpgradeLevel(4)
            .MaxBuildCount(2)
            .Build());

        BlightPlan plan = BuildPlan(lane, foundations, rules, pump: new NumericsVector2(0, 0));

        int fireballBuilds = plan.Steps.Count(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Fireball);
        fireballBuilds.Should().Be(2, "MaxBuildCount(2) caps fill towers even with many foundations");
    }

    [TestMethod]
    public void FillRule_PreferCloseFoundationToPump_PlacesOnPumpFoundation()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = Foundations(
            (5, 0),   // Chilling
            (5, 5),   // Seismic
            (20, 0),  // nearest to pump
            (25, 5),  // mid
            (35, 5)); // far from pump

        var rules = CoverageRules();
        rules.Add(TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Fireball)
            .SetPriority(TowerBuildPriority.High)
            .SetMaxUpgradeLevel(4)
            .PreferCloseFoundationToPump()
            .MaxBuildCount(1)
            .Build());

        BlightPlan plan = BuildPlan(lane, foundations, rules,
            pump: new NumericsVector2(0, 0), player: new NumericsVector2(35, 5));

        BlightPlanStep fireballBuild = plan.Steps.Single(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Fireball);
        fireballBuild.FoundationPosition.X.Should().BeApproximately(20f, 0.01f,
            "the fill tower goes on the foundation nearest the pump");
        fireballBuild.FoundationPosition.Y.Should().BeApproximately(0f, 0.01f);
    }

    [TestMethod]
    public void FillRule_PreferCloseFoundationToPump_BuildsNearestPumpFirst()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = new List<BlightCachedTower>
        {
            new(new NumericsVector2(5, 0), BlightTowerType.Chilling, 3),  // built — covers branch
            new(new NumericsVector2(5, 5), BlightTowerType.Seismic, 3),   // built — covers branch
            new(new NumericsVector2(20, 0), BlightTowerType.Chilling),    // nearest to pump
            new(new NumericsVector2(25, 5), BlightTowerType.Chilling),    // mid distance
            new(new NumericsVector2(35, 5), BlightTowerType.Chilling),    // far from pump
        };

        var rules = CoverageRules();
        rules.Add(TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Fireball)
            .SetPriority(TowerBuildPriority.High)
            .SetMaxUpgradeLevel(4)
            .PreferCloseFoundationToPump()
            .AlwaysUpgradeBeforeBuildingNew()
            .Build());

        LaneCoverageResult[] coverage = BlightLaneTopology.ComputeCoverage(
            lane, _ => (true, true, false), ChainParents(lane.Count));

        BlightPlan plan = BlightPlanner.Build(
            foundations, coverage, rules, 1,
            new NumericsVector2(0, 0), new NumericsVector2(36, 5), lane);

        var fireballBuilds = plan.Steps
            .Where(s => s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Fireball)
            .ToList();

        fireballBuilds.Should().HaveCount(3);
        fireballBuilds[0].FoundationPosition.X.Should().BeApproximately(20f, 0.01f,
            "nearest foundation to the pump is built first");
        fireballBuilds[1].FoundationPosition.X.Should().BeApproximately(25f, 0.01f,
            "second-nearest foundation is built next");
        fireballBuilds[2].FoundationPosition.X.Should().BeApproximately(35f, 0.01f,
            "farthest from the pump is built last");
    }

    [TestMethod]
    public void CoverageTower_PreferCloseToPump_DoesNotReduceBranchCoverage()
    {
        var lane = new List<NumericsVector2>
        {
            new(0, 0), new(20, 0), new(0, 0), new(20, 40),
        };
        LaneCoverageResult[] coverage =
        [
            new(BlightLaneTopology.OrphanSentinel, false, new NumericsVector2(0, 0)),
            new(0, false, new NumericsVector2(10, 0), HasChilling: false, HasSeismic: false),  // branch A base
            new(BlightLaneTopology.OrphanSentinel, false, new NumericsVector2(0, 0)),
            new(2, false, new NumericsVector2(10, 40), HasChilling: false, HasSeismic: false), // branch B base
        ];

        var foundations = new List<BlightCachedTower>
        {
            new(new NumericsVector2(5, 0), BlightTowerType.Chilling),   // close to pump — covers only branch A
            new(new NumericsVector2(10, 20), BlightTowerType.Chilling), // farther from pump — covers both branches
        };

        TowerBuildRule chilling = TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Chilling)
            .SetPriority(TowerBuildPriority.Critical)
            .SetMaxUpgradeLevel(3)
            .TreatAsCoverageTower()
            .PreferCloseFoundationToPump()
            .Build();

        BlightPlan plan = BlightPlanner.Build(
            foundations, coverage, [chilling], 1,
            new NumericsVector2(0, 0), null, lane);

        BlightPlanStep build = plan.Steps.Single(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Chilling);
        build.FoundationPosition.X.Should().BeApproximately(10f, 0.01f,
            "the multi-branch foundation wins even though it is farther from the pump");
        build.FoundationPosition.Y.Should().BeApproximately(20f, 0.01f);
    }

    [TestMethod]
    public void MixedFillTier_DefaultFirstRule_StillBuildsNearestPumpFirst()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = new List<BlightCachedTower>
        {
            new(new NumericsVector2(35, 5), BlightTowerType.Chilling),  // far — index 0
            new(new NumericsVector2(25, 5), BlightTowerType.Chilling),  // mid — index 1
            new(new NumericsVector2(20, 0), BlightTowerType.Chilling),  // nearest — index 2
        };

        var rules = new List<TowerBuildRule>
        {
            TowerStrategyBuilder.CreateRule()
                .SetTower(BlightTowerType.Empowering)
                .SetPriority(TowerBuildPriority.Normal)
                .SetMaxUpgradeLevel(3)
                .BuildUntilTowersAreEmpowered(BlightTowerType.Summoning)
                .Build(),
            TowerStrategyBuilder.CreateRule()
                .SetTower(BlightTowerType.Summoning)
                .SetPriority(TowerBuildPriority.Normal)
                .SetMaxUpgradeLevel(4)
                .SetSpecialization(TowerSpecialization.ScoutMinion)
                .PreferCloseFoundationToPump()
                .AlwaysUpgradeBeforeBuildingNew()
                .Build(),
        };

        BlightPlan plan = BlightPlanner.Build(
            foundations,
            BlightLaneTopology.ComputeCoverage(lane, _ => (true, true, false), ChainParents(lane.Count)),
            rules, 1,
            new NumericsVector2(0, 0), new NumericsVector2(36, 5), lane);

        var summoningBuilds = plan.Steps
            .Where(s => s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Summoning)
            .ToList();

        summoningBuilds.Should().HaveCount(3);
        summoningBuilds[0].FoundationPosition.X.Should().BeApproximately(20f, 0.01f,
            "the fill Scout tower nearest the pump is built first despite the Empowering rule leading the tier");
        summoningBuilds[1].FoundationPosition.X.Should().BeApproximately(25f, 0.01f);
        summoningBuilds[2].FoundationPosition.X.Should().BeApproximately(35f, 0.01f);
    }

    [TestMethod]
    public void FillRule_PlaceNearExistingTowers_ClustersNextToAssignedTower()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = Foundations(
            (5, 0),   // Chilling (assigned first)
            (5, 5),   // Seismic
            (10, 0),  // adjacent to the Chilling tower
            (30, 0)); // far away

        var rules = CoverageRules();
        rules.Add(TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Fireball)
            .SetPriority(TowerBuildPriority.High)
            .SetMaxUpgradeLevel(4)
            .PlaceNearExistingTowers()
            .MaxBuildCount(1)
            .Build());

        BlightPlan plan = BuildPlan(lane, foundations, rules, pump: new NumericsVector2(0, 0));

        BlightPlanStep fireballBuild = plan.Steps.Single(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Fireball);
        fireballBuild.FoundationPosition.X.Should().BeApproximately(10f, 0.01f,
            "NearExistingTowers should pick the foundation next to the built Chilling tower");
        fireballBuild.FoundationPosition.Y.Should().BeApproximately(0f, 0.01f);
    }

    [TestMethod]
    public void FillRule_PlaceNearUncoveredLane_TargetsUncoveredChain()
    {
        var lane = CreateChain(
            (0, 0), (10, 0), (20, 0), (30, 0),
            (100, 100), (110, 100), (120, 100));

        var foundations = Foundations(
            (5, 0),    // near covered chain 1
            (5, 5),    // near covered chain 1
            (15, 0),   // near covered chain 1
            (25, 0),   // near covered chain 1
            (105, 100)); // on the uncovered chain 2

        var rules = CoverageRules();
        rules.Add(TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Fireball)
            .SetPriority(TowerBuildPriority.High)
            .SetMaxUpgradeLevel(4)
            .PlaceNearUncoveredLane()
            .Build());

        LaneCoverageResult[] coverage = BlightLaneTopology.ComputeCoverage(
            lane,
            midpoint => midpoint.X <= 25f ? (true, true, false) : (false, false, false),
            [-1, 0, 1, 2, -1, 4, 5]);

        BlightPlan plan = BlightPlanner.Build(
            foundations, coverage, rules, 1,
            new NumericsVector2(0, 0), null, lane);

        BlightPlanStep fireballBuild = plan.Steps.Single(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Fireball);
        fireballBuild.FoundationPosition.X.Should().BeApproximately(105f, 0.01f,
            "NearestUncoveredLane should place on the uncovered chain");
        fireballBuild.FoundationPosition.Y.Should().BeApproximately(100f, 0.01f);
    }

    [TestMethod]
    public void FillRule_AlwaysUpgradeBeforeBuildingNew_UpgradesExistingTowersFirst()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = new List<BlightCachedTower>
        {
            new(new NumericsVector2(5, 0), BlightTowerType.Chilling),            // coverage
            new(new NumericsVector2(5, 5), BlightTowerType.Seismic),             // coverage
            new(new NumericsVector2(10, 0), BlightTowerType.Fireball, 1),        // existing lvl 1
            new(new NumericsVector2(20, 0), BlightTowerType.Fireball, 1),        // existing lvl 1
            new(new NumericsVector2(30, 0), BlightTowerType.Chilling),           // new foundation
        };

        var rules = CoverageRules();
        rules.Add(TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Fireball)
            .SetPriority(TowerBuildPriority.High)
            .SetMaxUpgradeLevel(4)
            .AlwaysUpgradeBeforeBuildingNew()
            .Build());

        BlightPlan plan = BuildPlan(lane, foundations, rules, pump: new NumericsVector2(0, 0));

        var fireballSteps = plan.Steps
            .Where(s => s.TowerType == BlightTowerType.Fireball)
            .ToList();

        fireballSteps.Take(6).Should().OnlyContain(s => s.Action == BlightPlanAction.Upgrade);

        BlightPlanStep build = fireballSteps.Single(s => s.Action == BlightPlanAction.Build);
        build.FoundationPosition.X.Should().BeApproximately(30f, 0.01f, "new tower is the last built");

        int firstBuildIdx = fireballSteps.FindIndex(s => s.Action == BlightPlanAction.Build);
        fireballSteps.Take(firstBuildIdx).Should().OnlyContain(s => s.Action == BlightPlanAction.Upgrade,
            "every existing tower is maxed before any new tower is built");
        fireballSteps.Skip(firstBuildIdx).Should().HaveCount(4, "build + upgrades 2,3,4 for the new tower");
    }

    [TestMethod]
    public void CoverageRule_DefaultUpgradeToMax_UpgradesCoverageTowerToMax()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = Foundations((5, 0), (15, 0), (25, 0));

        TowerBuildRule chilling = TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Chilling)
            .SetPriority(TowerBuildPriority.Critical)
            .SetMaxUpgradeLevel(3)
            .TreatAsCoverageTower()
            .Build();

        BlightPlan plan = BuildPlan(lane, foundations, [chilling], pump: new NumericsVector2(0, 0));

        var chillingUpgrades = plan.Steps
            .Where(s => s.TowerType == BlightTowerType.Chilling && s.Action == BlightPlanAction.Upgrade)
            .Select(s => s.TargetLevel)
            .ToList();

        chillingUpgrades.Should().ContainInOrder(2, 3);
    }

    [TestMethod]
    public void BuiltCoverageTowerDownstream_StillUpgradedToMaxBeforeFill()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = new List<BlightCachedTower>
        {
            new(new NumericsVector2(5, 0), BlightTowerType.Chilling, 3),  // built near base — already max
            new(new NumericsVector2(100, 0), BlightTowerType.Seismic, 1), // built downstream, beyond anchor range
            new(new NumericsVector2(15, 5), BlightTowerType.Chilling),    // unbuilt fill candidate
            new(new NumericsVector2(25, 5), BlightTowerType.Chilling),    // unbuilt fill candidate
        };

        var rules = new List<TowerBuildRule>
        {
            TowerStrategyBuilder.CreateRule()
                .SetTower(BlightTowerType.Chilling)
                .SetPriority(TowerBuildPriority.Critical)
                .SetMaxUpgradeLevel(3)
                .TreatAsCoverageTower()
                .Build(),
            TowerStrategyBuilder.CreateRule()
                .SetTower(BlightTowerType.Seismic)
                .SetPriority(TowerBuildPriority.Critical)
                .SetMaxUpgradeLevel(3)
                .TreatAsCoverageTower()
                .UpgradeOnlyWhenNeededForCoverage()
                .UpgradeBeforeMovingOntoLowerPriority()
                .Build(),
            TowerStrategyBuilder.CreateRule()
                .SetTower(BlightTowerType.Fireball)
                .SetPriority(TowerBuildPriority.High)
                .SetMaxUpgradeLevel(4)
                .Build(),
        };

        LaneCoverageResult[] coverage = BlightLaneTopology.ComputeCoverage(
            lane, _ => (true, true, false), ChainParents(lane.Count));

        BlightPlan plan = BlightPlanner.Build(
            foundations, coverage, rules, 1,
            new NumericsVector2(0, 0), null, lane);

        var seismicUpgrades = plan.Steps
            .Where(s => s.TowerType == BlightTowerType.Seismic && s.Action == BlightPlanAction.Upgrade)
            .Select(s => s.TargetLevel)
            .ToList();
        seismicUpgrades.Should().ContainInOrder(new[] { 2, 3 },
            "the downstream built Seismic must still be upgraded to max");

        int firstFireballBuild = plan.Steps.ToList().FindIndex(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Fireball);
        int lastSeismicUpgrade = plan.Steps.ToList().FindIndex(s =>
            s.TowerType == BlightTowerType.Seismic && s.Action == BlightPlanAction.Upgrade);
        lastSeismicUpgrade.Should().BeLessThan(firstFireballBuild,
            "Seismic upgrades must complete before Fireball building starts");
    }

    [TestMethod]
    public void BuiltCoverageTowerBelowCoverageLevel_NoDuplicateTowerPlaced()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = new List<BlightCachedTower>
        {
            new(new NumericsVector2(54, 0), BlightTowerType.Chilling, 1), // built lvl1 — only covers the branch leaf within effective radius
            new(new NumericsVector2(60, 5), BlightTowerType.Seismic, 3),  // built max — seismic covered
            new(new NumericsVector2(15, 5), BlightTowerType.Chilling),    // unbuilt — would be a duplicate Chilling
            new(new NumericsVector2(25, 5), BlightTowerType.Chilling),    // unbuilt
        };

        var rules = CoverageRules();
        rules.Add(TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Fireball)
            .SetPriority(TowerBuildPriority.High)
            .SetMaxUpgradeLevel(4)
            .Build());

        LaneCoverageResult[] coverage = BlightLaneTopology.ComputeCoverage(
            lane, _ => (false, false, false), ChainParents(lane.Count));

        BlightPlan plan = BlightPlanner.Build(
            foundations, coverage, rules, 1,
            new NumericsVector2(0, 0), null, lane);

        int chillBuilds = plan.Steps.Count(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Chilling);
        chillBuilds.Should().Be(0,
            "the in-progress Chilling is upgraded, not duplicated");

        var chillUpgrades = plan.Steps
            .Where(s => s.TowerType == BlightTowerType.Chilling && s.Action == BlightPlanAction.Upgrade)
            .Select(s => s.TargetLevel)
            .ToList();
        chillUpgrades.Should().ContainInOrder(new[] { 2, 3 },
            "the built Chilling is still upgraded to max");
    }

    [TestMethod]
    public void NoCoverageStrategy_SingleFillRule_BuildsOnEveryFoundation()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = Foundations((5, 0), (15, 0), (25, 0));

        TowerBuildRule fireball = TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Fireball)
            .SetPriority(TowerBuildPriority.Critical)
            .SetMaxUpgradeLevel(4)
            .SetSpecialization(TowerSpecialization.Meteor)
            .PreferCloseFoundationToPump()
            .Build();

        BlightPlan plan = BuildPlan(lane, foundations, [fireball], pump: new NumericsVector2(0, 0));

        int fireballBuilds = plan.Steps.Count(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Fireball);
        fireballBuilds.Should().Be(3, "a strategy with no coverage towers should build fill towers immediately");
    }

    [TestMethod]
    public void PlanSteps_CappedAtMaxPlanSteps()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = new List<BlightCachedTower>();
        for (int i = 0; i < 60; i++)
            foundations.Add(new BlightCachedTower(new NumericsVector2(40 + (i * 5), 10), BlightTowerType.Chilling));

        var rules = CoverageRules();
        rules.Add(TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Fireball)
            .SetPriority(TowerBuildPriority.High)
            .SetMaxUpgradeLevel(4)
            .AlwaysUpgradeBeforeBuildingNew()
            .Build());

        BlightPlan plan = BuildPlan(lane, foundations, rules, pump: new NumericsVector2(0, 0));

        plan.Steps.Count.Should().BeLessThanOrEqualTo(BlightFillPlanner.MaxPlanSteps,
            "the plan must never carry more than the hard cap");
        plan.Steps.Count.Should().BeGreaterThan(0, "with 60 foundations the plan still has work");
        plan.Steps[0].Action.Should().Be(BlightPlanAction.Build);
        plan.Steps[0].TowerType.Should().BeOneOf(BlightTowerType.Chilling, BlightTowerType.Seismic);
    }

    [TestMethod]
    public void MixedTier_NonCoverageRuleSamePriority_AssignedAfterCoverage()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = Foundations((5, 0), (5, 5), (15, 0), (25, 0));

        var rules = new List<TowerBuildRule>
        {
            TowerStrategyBuilder.CreateRule()
                .SetTower(BlightTowerType.Chilling)
                .SetPriority(TowerBuildPriority.Critical)
                .SetMaxUpgradeLevel(3)
                .TreatAsCoverageTower()
                .Build(),
            TowerStrategyBuilder.CreateRule()
                .SetTower(BlightTowerType.Seismic)
                .SetPriority(TowerBuildPriority.Critical)
                .SetMaxUpgradeLevel(3)
                .TreatAsCoverageTower()
                .Build(),
            TowerStrategyBuilder.CreateRule()
                .SetTower(BlightTowerType.Fireball)
                .SetPriority(TowerBuildPriority.Critical)
                .SetMaxUpgradeLevel(4)
                .PreferCloseFoundationToPump()
                .Build(),
        };

        BlightPlan plan = BuildPlan(lane, foundations, rules, pump: new NumericsVector2(0, 0));

        int fireballBuilds = plan.Steps.Count(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Fireball);
        fireballBuilds.Should().Be(2, "same-tier non-coverage rules become fill after coverage completes");
    }

    [TestMethod]
    public void FillRuleHigherPriorityThanCoverage_WaitsForCoverageThenAssigns()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = Foundations((5, 0), (5, 5), (15, 0), (25, 0));

        var rules = new List<TowerBuildRule>
        {
            TowerStrategyBuilder.CreateRule()
                .SetTower(BlightTowerType.Fireball)
                .SetPriority(TowerBuildPriority.Critical)
                .SetMaxUpgradeLevel(4)
                .PreferCloseFoundationToPump()
                .Build(),
            TowerStrategyBuilder.CreateRule()
                .SetTower(BlightTowerType.Chilling)
                .SetPriority(TowerBuildPriority.High)
                .SetMaxUpgradeLevel(3)
                .TreatAsCoverageTower()
                .Build(),
            TowerStrategyBuilder.CreateRule()
                .SetTower(BlightTowerType.Seismic)
                .SetPriority(TowerBuildPriority.High)
                .SetMaxUpgradeLevel(3)
                .TreatAsCoverageTower()
                .Build(),
        };

        BlightPlan plan = BuildPlan(lane, foundations, rules, pump: new NumericsVector2(0, 0));

        int fireballBuilds = plan.Steps.Count(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Fireball);
        fireballBuilds.Should().Be(2, "a fill rule above the coverage tier is assigned once coverage completes");
    }

    [TestMethod]
    public void TwoRootChainsStartingNearPump_SingleTowerCoversBothAtBaseRadius()
    {
        var lane = new List<NumericsVector2>
        {
            new(24, 0), new(34, 0), new(44, 0),     // branch A — +X, base midpoint (29,0) within Chilling's EFFECTIVE radius (30)
            new(-24, 0), new(-34, 0), new(-44, 0),  // branch B — -X, base midpoint (-29,0) within effective radius
        };
        var foundations = Foundations(
            (0, 0),    // Chilling — reaches both bases at Chilling's effective radius (35 − 5)
            (0, -4),   // Seismic — reaches both bases at Seismic's effective radius (45 − 5)
            (30, 0),   // covers branch A only
            (-30, 0),  // covers branch B only
            (40, 0),   // branch A only
            (-40, 0)); // branch B only

        // Branch A = positions 0-2, branch B = positions 3-5 (two separate root chains).
        BlightPlan plan = BuildPlan(lane, foundations, CoverageRules(), pump: new NumericsVector2(0, 0),
            parents: [-1, 0, 1, -1, 3, 4]);

        int chillBuilds = plan.Steps.Count(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Chilling);
        int seismicBuilds = plan.Steps.Count(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Seismic);

        chillBuilds.Should().Be(1, "one Chilling tower covers both root chains at base radius");
        seismicBuilds.Should().Be(1, "one Seismic tower covers both root chains at base radius");
        plan.DebugSummary.Should().Contain("full coverage", "both branches are covered by the single towers");
    }

    [TestMethod]
    public void SingleTowerAtSharedPump_CoversAllBranches()
    {
        var lane = new List<NumericsVector2>
        {
            new(5, 0), new(25, 0), new(45, 0),        // branch A — +X
            new(-5, 10), new(-25, 20), new(-45, 30),  // branch B — diagonal
            new(5, -10), new(25, -20), new(45, -30),  // branch C — diagonal
        };
        var foundations = Foundations(
            (0, 0),    // right on the pump — covers all three branch bases
            (20, 0),   // covers branches A + C
            (-20, 20), // covers branch B
            (20, -20));// covers branch C

        // Branch A = positions 0-2, branch B = positions 3-5, branch C = positions 6-8.
        BlightPlan plan = BuildPlan(lane, foundations, CoverageRules(), pump: new NumericsVector2(0, 0),
            parents: [-1, 0, 1, -1, 3, 4, -1, 6, 7]);

        int chillBuilds = plan.Steps.Count(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Chilling);
        int seismicBuilds = plan.Steps.Count(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Seismic);

        chillBuilds.Should().Be(1, "a single Chilling tower at the shared pump covers all branches");
        seismicBuilds.Should().Be(1, "a single Seismic tower at the shared pump covers all branches");

        plan.DebugSummary.Should().Contain("full coverage");
        plan.DebugSummary.Should().Contain("3 branches");
    }

    [TestMethod]
    public void BranchesBeyondSingleTowerRadius_EachBranchGetsOwnTower()
    {
        var lane = new List<NumericsVector2>
        {
            new(20, 0), new(52, 0), new(84, 0),    // branch A — base midpoint (36,0)
            new(-20, 0), new(-52, 0), new(-84, 0), // branch B — base midpoint (-36,0)
        };
        var foundations = Foundations((0, 0), (0, -4), (40, 0), (-40, 0));

        // Branch A = positions 0-2, branch B = positions 3-5 (two separate root chains).
        BlightPlan plan = BuildPlan(lane, foundations, CoverageRules(), pump: new NumericsVector2(0, 0),
            parents: [-1, 0, 1, -1, 3, 4]);

        int chillBuilds = plan.Steps.Count(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Chilling);
        int seismicBuilds = plan.Steps.Count(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Seismic);

        chillBuilds.Should().Be(2, "Chilling's base radius cannot reach both branches — one per branch");
        seismicBuilds.Should().Be(1, "Seismic's base radius reaches both branches — one tower covers both");
    }

    [TestMethod]
    public void RootChainStartingBeyondRadius_NotCountedAsBranch()
    {
        var lane = new List<NumericsVector2>
        {
            new(5, 0), new(15, 0), new(25, 0), new(35, 0),   // branch A — starts 5 from pump
            new(45, 50), new(55, 50), new(65, 50),           // starts 67 from pump — not a branch
        };
        var foundations = Foundations(
            (5, 0),   // branch A Chilling
            (15, 0),  // branch A Seismic
            (25, 0)); // unused

        // Branch A = positions 0-3, far chain B = positions 4-6 (separate root).
        BlightPlan plan = BuildPlan(lane, foundations, CoverageRules(), pump: new NumericsVector2(0, 0),
            parents: [-1, 0, 1, 2, -1, 4, 5]);

        int chillBuilds = plan.Steps.Count(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Chilling);
        int seismicBuilds = plan.Steps.Count(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Seismic);

        chillBuilds.Should().Be(1, "only the root chain starting within the pump radius is a branch");
        seismicBuilds.Should().Be(1, "only the root chain starting within the pump radius is a branch");
    }

    [TestMethod]
    public void CachedBranchAnchors_KeepBranchesAliveWhenEntitiesStreamOut()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = Foundations((5, 0), (15, 0), (25, 0));

        var cache = new ConcurrentDictionary<NumericsVector2, byte>();

        BlightPlan first = BuildPlan(lane, foundations, CoverageRules(),
            pump: new NumericsVector2(0, 0), cachedAnchors: cache);
        first.Steps.Count(s => s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Chilling)
            .Should().Be(1, "initial build detects the branch");
        cache.Should().NotBeEmpty("freshly detected branch anchors are persisted");

        BlightPlan second = BuildPlan(lane, foundations, CoverageRules(),
            pump: new NumericsVector2(1000, 1000), cachedAnchors: cache);
        second.Steps.Count(s => s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Chilling)
            .Should().Be(1, "cached branch anchors keep branches alive when entities stream out");
    }

    [TestMethod]
    public void CachedBranchWithoutNearbySegment_IsNotFalselyCoveredByAnotherBranch()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = Foundations((5, 0), (15, 0), (25, 0));

        var cache = new ConcurrentDictionary<NumericsVector2, byte> { [new(200, 200)] = 0 };

        BlightPlan plan = BuildPlan(lane, foundations, CoverageRules(),
            pump: new NumericsVector2(0, 0), cachedAnchors: cache);

        plan.DebugSummary.Should().Contain("2 branches", "the cached branch stays detected");
        plan.DebugSummary.Should().Contain("partial coverage",
            "an unverifiable cached branch must not inherit another branch's coverage");
    }

    [TestMethod]
    public void CachedBranch_BuiltCoverageNearAnchor_KeepsCoverageWhenEntitiesStreamOut()
    {
        var lane = CreateChain((200, 200), (210, 200));
        var foundations = new List<BlightCachedTower>
        {
            new(new NumericsVector2(4, 0), BlightTowerType.Chilling, 3),  // built — reaches cached anchor
            new(new NumericsVector2(6, 0), BlightTowerType.Seismic, 3),   // built — reaches cached anchor
            new(new NumericsVector2(200, 210), BlightTowerType.Chilling), // unbuilt fill candidate
            new(new NumericsVector2(210, 205), BlightTowerType.Chilling), // unbuilt fill candidate
        };

        var rules = CoverageRules();
        rules.Add(TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Fireball)
            .SetPriority(TowerBuildPriority.High)
            .SetMaxUpgradeLevel(4)
            .Build());

        LaneCoverageResult[] coverage = BlightLaneTopology.ComputeCoverage(
            lane, _ => (false, false, false), ChainParents(lane.Count));

        BlightPlan plan = BlightPlanner.Build(
            foundations, coverage, rules, 1,
            new NumericsVector2(0, 0), null, lane, new ConcurrentDictionary<NumericsVector2, byte> { [new(5, 0)] = 0 });

        int fireballBuilds = plan.Steps.Count(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Fireball);
        fireballBuilds.Should().Be(2,
            "a cached branch with built coverage reaching its anchor keeps coverage, so the fill tier stays unlocked");
    }

    [TestMethod]
    public void NoPumpPosition_FallbackChainBasesStillPlanned()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = Foundations((5, 0), (15, 0), (25, 0));

        TowerBuildRule chilling = TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Chilling)
            .SetPriority(TowerBuildPriority.Critical)
            .SetMaxUpgradeLevel(3)
            .TreatAsCoverageTower()
            .Build();

        BlightPlan plan = BuildPlan(lane, foundations, [chilling]);

        int chillBuilds = plan.Steps.Count(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Chilling);
        chillBuilds.Should().Be(1, "the no-pump fallback still plans the single chain base");
    }

    [TestMethod]
    public void BranchWithOnlyDownstreamReachableFoundation_GetsSeismicThere_BeforeFill()
    {
        var lane = CreateChain((0, 0), (20, 0), (70, 0), (120, 0));
        LaneCoverageResult[] coverage =
        [
            new(BlightLaneTopology.OrphanSentinel, false, new NumericsVector2(0, 0)),
            new(0, true, new NumericsVector2(10, 0), HasChilling: true, HasSeismic: false),   // base segment — no foundation in range
            new(1, true, new NumericsVector2(60, 0), HasChilling: true, HasSeismic: false),   // mid segment
            new(2, true, new NumericsVector2(110, 0), HasChilling: true, HasSeismic: false),  // downstream segment
        ];

        var foundations = new List<BlightCachedTower>
        {
            new(new NumericsVector2(115, 0), BlightTowerType.Chilling), // only reachable from the downstream segment
            new(new NumericsVector2(200, 200), BlightTowerType.Chilling),
            new(new NumericsVector2(210, 205), BlightTowerType.Chilling),
        };

        var rules = CoverageRules();
        for (int r = 0; r < rules.Count; r++)
        {
            rules[r] = rules[r] with { UpgradePolicy = TowerUpgradePolicy.BuildThenUpgradeForCoverage };
        }
        rules.Add(TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Fireball)
            .SetPriority(TowerBuildPriority.High)
            .SetMaxUpgradeLevel(4)
            .Build());

        BlightPlan plan = BlightPlanner.Build(
            foundations, coverage, rules, 1,
            new NumericsVector2(0, 0), null, lane);

        BlightPlanStep seismicBuild = plan.Steps.Single(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Seismic);
        seismicBuild.FoundationPosition.X.Should().BeApproximately(115f, 0.01f,
            "the seismic goes on the only foundation that reaches the branch");

        plan.Steps.Where(s => s.TowerType == BlightTowerType.Seismic)
            .Select(s => s.TargetLevel).Should().OnlyContain(v => v == 1,
                "radius does not grow with upgrades, so no coverage upgrade is needed");

        int seismicIdx = plan.Steps.ToList().FindIndex(s => s.Equals(seismicBuild));
        int firstFireballIdx = plan.Steps.ToList().FindIndex(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Fireball);
        seismicIdx.Should().BeGreaterThanOrEqualTo(0, "the seismic build step exists in the plan");
        seismicIdx.Should().BeLessThan(firstFireballIdx, "coverage towers always precede fill towers");
        plan.DebugSummary.Should().Contain("full coverage", "the branch is covered once the seismic is placed");
    }

    [TestMethod]
    public void UnreachableBranch_BestEffort_AllowsFill()
    {
        var lane = CreateChain((5, 0), (15, 0), (25, 0), (5, 20), (15, 20));
        LaneCoverageResult[] coverage =
        [
            new(BlightLaneTopology.OrphanSentinel, false, new NumericsVector2(5, 0)),
            new(0, true, new NumericsVector2(10, 0), HasChilling: true, HasSeismic: true),  // branch A base — fully covered
            new(1, true, new NumericsVector2(20, 0), HasChilling: true, HasSeismic: true),  // branch A extension
            new(BlightLaneTopology.OrphanSentinel, false, new NumericsVector2(5, 20)),
            new(3, true, new NumericsVector2(10, 20), HasChilling: true, HasSeismic: false), // branch B base — seismic unreachable
        ];

        var foundations = new List<BlightCachedTower>
        {
            new(new NumericsVector2(8, 0), BlightTowerType.Chilling, 3),  // built — covers branch A
            new(new NumericsVector2(8, 2), BlightTowerType.Seismic, 3),   // built — covers branch A only
            new(new NumericsVector2(200, 200), BlightTowerType.Chilling), // unbuilt — too far from branch B
            new(new NumericsVector2(210, 205), BlightTowerType.Chilling), // unbuilt — too far from branch B
        };

        var rules = CoverageRules();
        rules.Add(TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Fireball)
            .SetPriority(TowerBuildPriority.High)
            .SetMaxUpgradeLevel(4)
            .Build());

        BlightPlan plan = BlightPlanner.Build(
            foundations, coverage, rules, 1,
            new NumericsVector2(0, 0), null, lane);

        plan.Steps.Should().Contain(s => s.TowerType == BlightTowerType.Fireball,
            "an unreachable branch is skipped best-effort and does not gate the fill tier");
        plan.DebugSummary.Should().Contain("full coverage", "the unreachable branch is treated as skipped");
    }

    [TestMethod]
    public void Fork_NewBranchWithoutSeismic_PlansSeismicOnNewBranch()
    {
        var lane = new List<NumericsVector2>
        {
            new(0, 0),   // 0 root (pump)
            new(10, 10), // 1
            new(20, 20), // 2
            new(30, 30), // 3 fork
            new(40, 30), // 4 main branch
            new(50, 30), // 5 main branch
            new(30, 40), // 6 new branch
            new(30, 50), // 7 new branch
        };

        // Fork at 3: main branch 4 -> 5, new branch 6 -> 7.
        int[] parents = [-1, 0, 1, 2, 3, 4, 3, 6];
        LaneCoverageResult[] coverage = BlightLaneTopology.ComputeCoverage(
            lane,
            midpoint => (
                chilling: midpoint.Y < 30f,                       // Chilling tower on the trunk
                seismic: midpoint.Y == 30f && midpoint.X >= 35f,  // Seismic tower on the main branch only
                fireball: false),
            parents);

        var foundations = new List<BlightCachedTower>
        {
            new(new NumericsVector2(20, 20), BlightTowerType.Chilling, 3), // built — covers trunk + fork + both branches (Chilling complete)
            new(new NumericsVector2(45, 30), BlightTowerType.Seismic, 3),   // built — covers main branch only
            new(new NumericsVector2(30, 45), BlightTowerType.Chilling),     // unbuilt foundation on the new branch
        };

        List<TowerBuildRule> rules = CoverageRules();
        rules.Add(TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Fireball)
            .SetPriority(TowerBuildPriority.High)
            .SetMaxUpgradeLevel(4)
            .Build());

        BlightPlan plan = BlightPlanner.Build(
            foundations, coverage, rules, 1,
            new NumericsVector2(0, 0), null, lane);

        plan.Steps.Should().Contain(s =>
            s.Action == BlightPlanAction.Build &&
            s.TowerType == BlightTowerType.Seismic &&
            MathF.Abs(s.FoundationPosition.X - 30f) < 1f &&
            MathF.Abs(s.FoundationPosition.Y - 45f) < 1f,
            "the plan must build a Seismic tower on the new fork branch");
    }

    [TestMethod]
    public void Fork_NoFoundationReachesBase_DescendsOntoNewBranchForSeismic()
    {
        var lane = new List<NumericsVector2>
        {
            new(0, 0),    // 0 root (pump)
            new(10, 10),  // 1
            new(20, 20),  // 2
            new(30, 30),  // 3 fork
            new(40, 30),  // 4 main branch
            new(50, 30),  // 5 main branch
            new(30, 40),  // 6 new branch
            new(30, 70),  // 7 new branch
            new(30, 100), // 8 new branch
        };

        // Fork at 3: main branch 4 -> 5, new branch 6 -> 7 -> 8.
        int[] parents = [-1, 0, 1, 2, 3, 4, 3, 6, 7];
        LaneCoverageResult[] coverage = BlightLaneTopology.ComputeCoverage(
            lane,
            midpoint => (
                chilling: midpoint.Y < 30f || MathF.Abs(midpoint.X - 30f) < 1f, // Chilling tower on the trunk covers the fork + new branch
                seismic: midpoint.Y == 30f && midpoint.X >= 35f,                 // Seismic tower on the main branch only
                fireball: false),
            parents);

        var foundations = new List<BlightCachedTower>
        {
            new(new NumericsVector2(20, 20), BlightTowerType.Chilling, 3),  // built — trunk (Chilling complete)
            new(new NumericsVector2(45, 30), BlightTowerType.Seismic, 3),    // built — covers main branch only
            new(new NumericsVector2(30, 110), BlightTowerType.Chilling),     // unbuilt foundation deep on the new branch (> 75 from the base/fork)
        };

        List<TowerBuildRule> rules = CoverageRules();

        BlightPlan plan = BlightPlanner.Build(
            foundations, coverage, rules, 1,
            new NumericsVector2(0, 0), null, lane);

        plan.Steps.Should().Contain(s =>
            s.Action == BlightPlanAction.Build &&
            s.TowerType == BlightTowerType.Seismic &&
            MathF.Abs(s.FoundationPosition.X - 30f) < 1f &&
            MathF.Abs(s.FoundationPosition.Y - 110f) < 1f,
            "the plan must descend into the fork and build Seismic on the new branch");
    }

    [TestMethod]
    public void WindingLane_BaseTowerCoversWholeLane_NoDuplicateTower()
    {
        var lane = new List<NumericsVector2>
        {
            new(10, 10), // 0 root
            new(40, 10), // 1
            new(70, 10), // 2
            new(70, 40), // 3
            new(70, 70), // 4
            new(40, 70), // 5
            new(10, 70), // 6 far end — beyond the tower's current radius (35)
        };

        LaneCoverageResult[] coverage = BlightLaneTopology.ComputeCoverage(
            lane,
            midpoint =>
            {
                float dx = midpoint.X - 10f;
                float dy = midpoint.Y - 10f;
                return (chilling: (dx * dx) + (dy * dy) <= 35f * 35f, seismic: false, fireball: false);
            },
            ChainParents(lane.Count));

        for (int i = 1; i <= 6; i++)
            coverage[i].HasChilling.Should().BeTrue($"segment {i} inherits coverage through the winding lane");

        var foundations = new List<BlightCachedTower>
        {
            new(new NumericsVector2(10, 10), BlightTowerType.Chilling, 3), // built — base
            new(new NumericsVector2(65, 40), BlightTowerType.Chilling),    // unbuilt — near the far end
            new(new NumericsVector2(40, 70), BlightTowerType.Chilling),    // unbuilt
        };

        List<TowerBuildRule> rules = CoverageRules();
        rules.Add(TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Fireball)
            .SetPriority(TowerBuildPriority.High)
            .SetMaxUpgradeLevel(4)
            .Build());

        BlightPlan plan = BlightPlanner.Build(
            foundations, coverage, rules, 1,
            new NumericsVector2(0, 0), null, lane);

        int chillingBuilds = plan.Steps.Count(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Chilling);
        chillingBuilds.Should().Be(0,
            "the built base tower covers the whole winding lane; no duplicate Chilling is planned");
        plan.DebugSummary.Should().Contain("full coverage",
            "the winding lane is fully covered once the built base tower is upgraded");
    }

    [TestMethod]
    public void ForkAtPumpRoot_IsOneBranch_NotOnePerArm()
    {
        var lane = new List<NumericsVector2>
        {
            new(5, 0),      // 0 root (pump-near)
            new(25, 0),     // 1 arm A
            new(45, 0),     // 2 arm A
            new(5, -25),    // 3 arm B
            new(5, -45),    // 4 arm B
            new(65, 0),     // 5 arm A
            new(85, 0),     // 6 arm A
            new(105, 0),    // 7 arm A far
            new(5, -65),    // 8 arm B
            new(5, -85),    // 9 arm B
            new(5, -105),   // 10 arm B far
        };

        // Fork at the pump-near root 0: arm A = 1 -> 2 -> 5 -> 6 -> 7, arm B = 3 -> 4 -> 8 -> 9 -> 10.
        int[] parents = [-1, 0, 1, 0, 3, 2, 5, 6, 4, 8, 9];
        LaneCoverageResult[] coverage = BlightLaneTopology.ComputeCoverage(
            lane, _ => (false, false, false), parents);

        coverage[1].ParentIndex.Should().Be(0, "arm A starts at the root");
        coverage[3].ParentIndex.Should().Be(0, "arm B starts at the root");

        var foundations = Foundations((5, 0), (25, 5), (5, -30));

        BlightPlan plan = BlightPlanner.Build(
            foundations, coverage, CoverageRules(), 1,
            new NumericsVector2(0, 0), null, lane);

        plan.DebugSummary.Should().Contain(" 1 branches,",
            "a lane forking at the pump is ONE branch, not one branch per arm");

        int chillingBuilds = plan.Steps.Count(s =>
            s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Chilling);
        chillingBuilds.Should().BeGreaterThanOrEqualTo(1, "the forked lane needs Chilling coverage");
    }

    [TestMethod]
    public void ReorderStepsByProximity_KeepsCoverageStepsBeforeFillSteps()
    {
        var rules = new List<TowerBuildRule>
        {
            TowerStrategyBuilder.CreateRule()
                .SetTower(BlightTowerType.Seismic)
                .SetPriority(TowerBuildPriority.Critical)
                .SetMaxUpgradeLevel(3)
                .TreatAsCoverageTower()
                .Build(),
            TowerStrategyBuilder.CreateRule()
                .SetTower(BlightTowerType.Fireball)
                .SetPriority(TowerBuildPriority.High)
                .SetMaxUpgradeLevel(4)
                .Build(),
        };

        List<BlightPlanStep> steps =
        [
            new(BlightPlanAction.Build, new NumericsVector2(0, 0), BlightTowerType.Fireball, 1),
            new(BlightPlanAction.Build, new NumericsVector2(200, 200), BlightTowerType.Seismic, 1),
            new(BlightPlanAction.Upgrade, new NumericsVector2(200, 200), BlightTowerType.Seismic, 2),
            new(BlightPlanAction.Build, new NumericsVector2(300, 0), BlightTowerType.Fireball, 1),
        ];

        List<BlightPlanStep> reordered = BlightPlanner.ReorderStepsByProximity(
            steps,
            [new NumericsVector2(200, 200)]);

        reordered.Should().HaveCount(4);
        int lastCoverage = reordered.FindLastIndex(s => s.TowerType == BlightTowerType.Seismic);
        int firstFill = reordered.FindIndex(s => s.TowerType == BlightTowerType.Fireball);
        lastCoverage.Should().BeLessThan(firstFill, "coverage steps must never be pushed after fill steps");
        reordered.Where(s => s.TowerType == BlightTowerType.Seismic)
            .Select(s => s.Action)
            .Should().Equal(BlightPlanAction.Build, BlightPlanAction.Upgrade);
    }

    [TestMethod]
    public void EmpoweringRule_OnlyPlacesFoundationsInRangeOfEmpowerTargets()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = new List<BlightCachedTower>
        {
            new(new NumericsVector2(0, 0), BlightTowerType.Chilling, 3),  // built target tower
            new(new NumericsVector2(20, 0), BlightTowerType.Seismic, 3),  // built target tower
            new(new NumericsVector2(5, 0), BlightTowerType.Chilling),     // in range of both targets
            new(new NumericsVector2(15, 0), BlightTowerType.Chilling),    // in range of the Seismic target
            new(new NumericsVector2(100, 100), BlightTowerType.Chilling), // far from every target
        };

        var rules = new List<TowerBuildRule>
        {
            TowerStrategyBuilder.CreateRule()
                .SetTower(BlightTowerType.Empowering)
                .SetPriority(TowerBuildPriority.High)
                .SetMaxUpgradeLevel(3)
                .BuildUntilTowersAreEmpowered(BlightTowerType.Seismic, BlightTowerType.Chilling)
                .Build(),
        };

        BlightPlan plan = BuildPlan(lane, foundations, rules, pump: new NumericsVector2(0, 0));

        var empoweringBuilds = plan.Steps
            .Where(s => s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Empowering)
            .Select(s => s.FoundationPosition)
            .ToList();

        empoweringBuilds.Should().NotContain(new NumericsVector2(100, 100),
            "an Empowering tower must never be placed where it empowers no target tower");
        empoweringBuilds.Should().NotBeEmpty("at least one in-range foundation should be assigned");
    }

    [TestMethod]
    public void EmpoweringRule_StopsOnceEveryTargetIsInRange()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = new List<BlightCachedTower>
        {
            new(new NumericsVector2(0, 0), BlightTowerType.Chilling, 3),
            new(new NumericsVector2(10, 0), BlightTowerType.Seismic, 3),
            new(new NumericsVector2(5, 5), BlightTowerType.Chilling),   // covers both targets
            new(new NumericsVector2(5, -5), BlightTowerType.Chilling),  // also covers both — must NOT be used
        };

        var rules = new List<TowerBuildRule>
        {
            TowerStrategyBuilder.CreateRule()
                .SetTower(BlightTowerType.Empowering)
                .SetPriority(TowerBuildPriority.High)
                .SetMaxUpgradeLevel(3)
                .BuildUntilTowersAreEmpowered(BlightTowerType.Seismic, BlightTowerType.Chilling)
                .Build(),
        };

        BlightPlan plan = BuildPlan(lane, foundations, rules, pump: new NumericsVector2(0, 0));

        var empoweringBuilds = plan.Steps
            .Where(s => s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Empowering)
            .ToList();

        empoweringBuilds.Should().HaveCount(1,
            "one Empowering tower in range of both targets is enough — the rule stops there");
    }

    [TestMethod]
    public void EmpoweringRule_NoTargets_NeverPlacesAnyEmpoweringTower()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = Foundations((5, 0), (15, 0), (25, 0));

        var rules = new List<TowerBuildRule>
        {
            TowerStrategyBuilder.CreateRule()
                .SetTower(BlightTowerType.Empowering)
                .SetPriority(TowerBuildPriority.High)
                .SetMaxUpgradeLevel(3)
                .BuildUntilTowersAreEmpowered(BlightTowerType.Seismic, BlightTowerType.Chilling)
                .Build(),
        };

        BlightPlan plan = BuildPlan(lane, foundations, rules, pump: new NumericsVector2(0, 0));

        plan.Steps.Should().NotContain(s => s.TowerType == BlightTowerType.Empowering,
            "with no Seismic/Chilling towers to empower, no Empowering tower may be planned");
    }

    [TestMethod]
    public void EmpoweringRule_InterleavesWithOtherFillRuleInSameTier()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = new List<BlightCachedTower>
        {
            new(new NumericsVector2(0, 0), BlightTowerType.Chilling, 3),
            new(new NumericsVector2(20, 0), BlightTowerType.Seismic, 3),
            new(new NumericsVector2(5, 0), BlightTowerType.Chilling),
            new(new NumericsVector2(15, 0), BlightTowerType.Chilling),
            new(new NumericsVector2(100, 100), BlightTowerType.Chilling),
        };

        var rules = new List<TowerBuildRule>
        {
            TowerStrategyBuilder.CreateRule()
                .SetTower(BlightTowerType.Fireball)
                .SetPriority(TowerBuildPriority.High)
                .SetMaxUpgradeLevel(4)
                .Build(),
            TowerStrategyBuilder.CreateRule()
                .SetTower(BlightTowerType.Empowering)
                .SetPriority(TowerBuildPriority.High)
                .SetMaxUpgradeLevel(3)
                .BuildUntilTowersAreEmpowered(BlightTowerType.Seismic, BlightTowerType.Chilling)
                .Build(),
        };

        BlightPlan plan = BuildPlan(lane, foundations, rules, pump: new NumericsVector2(0, 0));

        plan.Steps.Should().Contain(s => s.TowerType == BlightTowerType.Fireball,
            "the normal fill rule must still run alongside the empowering rule");
        plan.Steps.Should().NotContain(s =>
                s.TowerType == BlightTowerType.Empowering &&
                MathF.Abs(s.FoundationPosition.X - 100f) < 1f && MathF.Abs(s.FoundationPosition.Y - 100f) < 1f,
            "the far foundation may be a Fireball tower but never an Empowering tower");
    }

    [TestMethod]
    public void ReorderStepsByProximity_GroupsNearbyPositionsConsecutively()
    {
        var rules = new List<TowerBuildRule>
        {
            TowerStrategyBuilder.CreateRule()
                .SetTower(BlightTowerType.Fireball)
                .SetPriority(TowerBuildPriority.Critical)
                .SetMaxUpgradeLevel(3)
                .Build(),
        };

        List<BlightPlanStep> steps =
        [
            new(BlightPlanAction.Build, new NumericsVector2(0, 0), BlightTowerType.Fireball, 1),
            new(BlightPlanAction.Build, new NumericsVector2(500, 500), BlightTowerType.Fireball, 1),
            new(BlightPlanAction.Upgrade, new NumericsVector2(0, 0), BlightTowerType.Fireball, 2),
            new(BlightPlanAction.Upgrade, new NumericsVector2(500, 500), BlightTowerType.Fireball, 2),
            new(BlightPlanAction.Upgrade, new NumericsVector2(0, 0), BlightTowerType.Fireball, 3),
            new(BlightPlanAction.Upgrade, new NumericsVector2(500, 500), BlightTowerType.Fireball, 3),
        ];

        List<BlightPlanStep> reordered = BlightPlanner.ReorderStepsByProximity(steps, []);

        reordered[0].FoundationPosition.X.Should().Be(0f, "the plan starts at the first step's cluster");
        reordered.Where(s => s.FoundationPosition.X == 0f).Select(s => s.TargetLevel)
            .Should().Equal(new[] { 1, 2, 3 }, "each position's build+upgrades stay together, in order");
        reordered.Where(s => s.FoundationPosition.X == 500f).Select(s => s.TargetLevel)
            .Should().Equal(new[] { 1, 2, 3 });
    }

    [TestMethod]
    public void EmpoweredScoutsStrategy_BuildsScoutsAndEmpoweringTowers()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = new List<BlightCachedTower>
        {
            new(new NumericsVector2(0, 0), BlightTowerType.Chilling),
            new(new NumericsVector2(10, 0), BlightTowerType.Chilling),
            new(new NumericsVector2(20, 0), BlightTowerType.Chilling),
            new(new NumericsVector2(30, 0), BlightTowerType.Chilling),
        };

        var strategy = new EmpoweredScoutsStrategy();
        BlightPlan plan = BuildPlan(lane, foundations, [.. strategy.Rules], pump: new NumericsVector2(0, 0));

        plan.Steps.Should().Contain(s => s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Summoning,
            "coverage scouts are planned first");
        plan.Steps.Should().Contain(s => s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Empowering,
            "empowering towers are planned to cover the scouts");

        int scoutBuilds = plan.Steps.Count(s => s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Summoning);
        int empowerBuilds = plan.Steps.Count(s => s.Action == BlightPlanAction.Build && s.TowerType == BlightTowerType.Empowering);
        empowerBuilds.Should().BeGreaterThan(0);
        empowerBuilds.Should().BeLessThanOrEqualTo(scoutBuilds,
            "an Empowering tower may cover one or more Scouts, never more Empowering towers than Scouts");
    }

    [TestMethod]
    public void EmpoweredScoutsStrategy_Rules_DeclareScoutCoverageAndEmpowerTargets()
    {
        var strategy = new EmpoweredScoutsStrategy();

        TowerBuildRule coverage = strategy.GetRule(BlightTowerType.Summoning).GetValueOrDefault();
        coverage.IsCoverageTower.Should().BeTrue();
        coverage.MaxUpgradeLevel.Should().Be(4);
        coverage.Specialization.Should().Be((int)TowerSpecialization.ScoutMinion);

        TowerBuildRule empowering = strategy.GetRule(BlightTowerType.Empowering).GetValueOrDefault();
        empowering.EmpowerTargets.Should().Contain(BlightTowerType.Summoning);
        empowering.MaxUpgradeLevel.Should().Be(3);
    }

    [TestMethod]
    public void LockdownArcStrategy_UsesArcSpecializationAndEmpowersLockdownTowers()
    {
        var strategy = new LockdownArcStrategy();

        strategy.Name.Should().Be("Empowered Lockdown + Arc");
        strategy.UsesPhasedLockdown.Should().BeTrue();
        TowerBuildRule shock = strategy.GetRule(BlightTowerType.ShockNova).GetValueOrDefault();
        shock.MaxUpgradeLevel.Should().Be(4);
        shock.Specialization.Should().Be((int)TowerSpecialization.ArcTower);

        TowerBuildRule empowering = strategy.GetRule(BlightTowerType.Empowering).GetValueOrDefault();
        empowering.EmpowerTargets.Should().Contain(BlightTowerType.Seismic);
        empowering.EmpowerTargets.Should().Contain(BlightTowerType.Chilling);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void Lockdown_EqualPlayerDistanceUsesPositionTieBreakers()
    {
        BlightLockdownPlanner.Lane[] lanes = [new([new(100, 100)], false)];
        BlightCachedTower[] towers =
        [
            new(new(100, 99), BlightTowerType.Chilling),
            new(new(99, 100), BlightTowerType.Chilling)
        ];
        TowerBuildRule meteor = new ChillingSeismicMeteorStrategy().GetRule(BlightTowerType.Fireball)!.Value;

        BlightPlan plan = BlightLockdownPlanner.Build(towers, lanes, meteor, 1, NumericsVector2.Zero);

        plan.Steps.Should().NotBeEmpty();
        plan.Steps[0].FoundationPosition.Should().Be(new NumericsVector2(99, 100));
        plan.Steps[0].TowerType.Should().Be(BlightTowerType.Chilling);
    }

    [TestMethod]
    public void LockdownInterleavesOrdinaryAndImmuneRoutesBeforeRushingTheirEffectiveControl()
    {
        BlightLockdownPlanner.Lane[] lanes =
        [
            new([new(100, 100)], false),
            new([new(300, 100)], true),
            new([new(500, 100)], false, IsPhysical: true)
        ];
        BlightCachedTower[] towers =
        [
            new(new(100, 100), BlightTowerType.Chilling),
            new(new(110, 100), BlightTowerType.Seismic),
            new(new(120, 100), BlightTowerType.Empowering),
            new(new(300, 100), BlightTowerType.Seismic),
            new(new(310, 100), BlightTowerType.Empowering),
            new(new(500, 100), BlightTowerType.Chilling),
            new(new(510, 100), BlightTowerType.Empowering),
            new(new(440, 100), BlightTowerType.Fireball)
        ];
        TowerBuildRule meteor = new ChillingSeismicMeteorStrategy().GetRule(BlightTowerType.Fireball)!.Value;

        var plan = BlightLockdownPlanner.Build(towers, lanes, meteor, 1, new(100, 100));

        plan.Steps.Select(step => (step.FoundationPosition.X, step.TowerType, step.TargetLevel)).Should().Equal(
            (100f, BlightTowerType.Chilling, 1), (500f, BlightTowerType.Chilling, 1),
            (110f, BlightTowerType.Seismic, 1), (300f, BlightTowerType.Seismic, 1),
            (310f, BlightTowerType.Empowering, 1), (510f, BlightTowerType.Empowering, 1),
            (500f, BlightTowerType.Chilling, 2), (500f, BlightTowerType.Chilling, 3),
            (300f, BlightTowerType.Seismic, 2), (300f, BlightTowerType.Seismic, 3),
            (310f, BlightTowerType.Empowering, 2), (310f, BlightTowerType.Empowering, 3),
            (510f, BlightTowerType.Empowering, 2), (510f, BlightTowerType.Empowering, 3),
            (100f, BlightTowerType.Chilling, 2), (100f, BlightTowerType.Chilling, 3),
            (110f, BlightTowerType.Seismic, 2), (110f, BlightTowerType.Seismic, 3),
            (120f, BlightTowerType.Empowering, 1),
            (440f, BlightTowerType.Fireball, 1), (440f, BlightTowerType.Fireball, 2),
            (440f, BlightTowerType.Fireball, 3), (440f, BlightTowerType.Fireball, 4),
            (120f, BlightTowerType.Empowering, 2), (120f, BlightTowerType.Empowering, 3));
    }


    [TestMethod]
    public void LockdownAddsMeteorForUncoveredSegmentsInTheChillingLaneFromTheDump()
    {
        BlightLockdownPlanner.Lane[] lanes =
        [
            new([new(673, 340), new(664, 348), new(656, 357), new(647, 365), new(638, 376),
                new(630, 384), new(625, 393), new(622, 404), new(622, 412), new(621.5f, 420.5f)], false),
            new([new(674, 338), new(668, 338), new(660, 335), new(652, 329), new(641, 319), new(633, 311),
                new(626, 302), new(619, 293), new(614, 285), new(607, 280), new(597, 276), new(589, 276),
                new(580.5f, 276.5f)], false)
        ];
        NumericsVector2 existingFireball = new(613, 298);
        NumericsVector2 additionalFireball = new(611, 414);
        BlightCachedTower[] towers =
        [
            new(new(660, 365), BlightTowerType.Chilling, 3),
            new(new(671, 345), BlightTowerType.Seismic, 3),
            new(existingFireball, BlightTowerType.Fireball, 2),
            new(additionalFireball, BlightTowerType.Fireball),
            new(new(589, 266), BlightTowerType.Fireball)
        ];
        TowerBuildRule meteor = new ChillingSeismicMeteorStrategy().GetRule(BlightTowerType.Fireball)!.Value;

        BlightPlan plan = BlightLockdownPlanner.Build(towers, lanes, meteor, 1, new(613, 298), pump: new(666, 351));

        plan.Steps.Select(step => (step.FoundationPosition, step.TargetLevel)).Should().Equal(
            (additionalFireball, 1), (additionalFireball, 2), (additionalFireball, 3), (additionalFireball, 4),
            (existingFireball, 3), (existingFireball, 4));
        plan.DebugSummary.Should().Contain("damage segments=23/23");
    }

    [TestMethod]
    public void LockdownPrioritizesDamageNearControlAndSkipsAlreadyCoveredSegments()
    {
        BlightLockdownPlanner.Lane[] lanes =
        [
            new([new(120, 100), new(170, 100), new(320, 100)], false)
        ];
        BlightCachedTower[] towers =
        [
            new(new(120, 100), BlightTowerType.Chilling, 3),
            new(new(122, 100), BlightTowerType.Seismic, 3),
            new(new(120, 110), BlightTowerType.Empowering, 3),
            new(new(320, 100), BlightTowerType.Fireball),
            new(new(130, 100), BlightTowerType.Fireball),
            new(new(140, 100), BlightTowerType.Fireball)
        ];
        TowerBuildRule meteor = new ChillingSeismicMeteorStrategy().GetRule(BlightTowerType.Fireball)!.Value;

        BlightPlan plan = BlightLockdownPlanner.Build(towers, lanes, meteor, 1, new(320, 100), pump: new(100, 100));

        plan.Steps.Where(step => step.Action == BlightPlanAction.Build)
            .Select(step => step.FoundationPosition).Should().Equal(new NumericsVector2(130, 100), new NumericsVector2(320, 100));
        plan.Steps.Should().HaveCount(8);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void LockdownIgnoresFinishedBranchesButKeepsUnknownAndSharedRoutes()
    {
        NumericsVector2[] starts = [new(100, 100), new(110, 100), new(110, 100), new(110, 100)];
        NumericsVector2[] ends = [new(110, 100), new(120, 100), new(120, 110), new(120, 90)];
        int[] states = [3, 3, 2, 0];
        BlightPathwayIcon[] icons = [.. starts.Select((start, i) => new BlightPathwayIcon(i, start, states[i],
            BlightHelpers.GridToWorld(start), BlightHelpers.GridToWorld(ends[i]), i == 0 ? [] : [0]))];
        LaneCoverageResult[] coverage = [new(-2, false, default), new(0, false, default),
            new(0, false, default), new(0, false, default)];

        var lanes = BlightLockdownPlanner.FindLanes(icons, new Dictionary<NumericsVector2, string>(), coverage, out var damage);

        lanes.Should().HaveCount(2, "the finished branch no longer needs towers, but unknown and active branches do");
        damage.Should().NotContain(new NumericsVector2(115, 100));
        damage.Should().Contain(new NumericsVector2(105, 100), "the shared pump route is still used by live branches");
        damage.Should().Contain(new NumericsVector2(115, 105));
        damage.Should().Contain(point => NumericsVector2.DistanceSquared(point, new NumericsVector2(115, 95)) < 0.001f);

        NumericsVector2[] distantStarts = [new(100, 100), new(500, 100)];
        BlightPathwayIcon[] separate = [.. distantStarts.Select((start, i) => new BlightPathwayIcon(i, start, i == 0 ? 3 : 2,
            BlightHelpers.GridToWorld(start), BlightHelpers.GridToWorld(start + new NumericsVector2(10, 0)), []))];
        var liveLanes = BlightLockdownPlanner.FindLanes(separate, new Dictionary<NumericsVector2, string>(), [], out var liveDamage);
        BlightCachedTower[] towers =
        [new(new(100, 100), BlightTowerType.Empowering, 1),
            new(new(500, 100), BlightTowerType.Chilling, 3),
            new(new(501, 100), BlightTowerType.Seismic, 3),
            new(new(502, 100), BlightTowerType.Empowering, 3),
            new(new(503, 100), BlightTowerType.Fireball)];
        TowerBuildRule meteor = new ChillingSeismicMeteorStrategy().GetRule(BlightTowerType.Fireball)!.Value;
        BlightLockdownPlanner.Build(towers, liveLanes, meteor, 1, new(500, 100), damageSegments: liveDamage).Steps
            .Should().NotContain(step => step.FoundationPosition == new NumericsVector2(100, 100),
                "an empowering tower supporting only a finished branch must not be upgraded");
    }

    [TestMethod]
    public void LockdownUpgradesFireballNearBothControlTowersBeforeBuildingCloserToPump()
    {
        BlightLockdownPlanner.Lane[] lanes = [new([new(500, 960), new(680, 960)], false)];
        BlightCachedTower[] towers =
        [
            new(new(490, 960), BlightTowerType.Chilling, 3),
            new(new(495, 960), BlightTowerType.Seismic, 3),
            new(new(492, 950), BlightTowerType.Empowering, 3),
            new(new(502, 958), BlightTowerType.Fireball, 2),
            new(new(680, 960), BlightTowerType.Fireball)
        ];
        TowerBuildRule meteor = new ChillingSeismicMeteorStrategy().GetRule(BlightTowerType.Fireball)!.Value;
        BlightPlan plan = BlightLockdownPlanner.Build(towers, lanes, meteor, 1, new(680, 960), pump: new(700, 961));

        plan.Steps.Where(step => step.TowerType == BlightTowerType.Fireball).First()
            .FoundationPosition.Should().Be(new NumericsVector2(502, 958));
        plan.Steps.Should().Contain(step => step.Action == BlightPlanAction.Build && step.FoundationPosition == new NumericsVector2(680, 960));
    }

    [TestMethod]
    public void LockdownPlansDamageForSecondaryBeamAtAConvergence()
    {
        NumericsVector2 junction = new(50, 100);
        BlightPathwayIcon[] icons =
        [
            new(1, new(10, 100), 2, BlightHelpers.GridToWorld(new(10, 100)), BlightHelpers.GridToWorld(junction), []),
            new(2, new(300, 100), 2, BlightHelpers.GridToWorld(new(300, 100)), BlightHelpers.GridToWorld(junction), []),
            new(3, junction, 2, BlightHelpers.GridToWorld(junction), BlightHelpers.GridToWorld(new(60, 100)), [0, 1])
        ];
        var lanes = BlightLockdownPlanner.FindLanes(icons, new Dictionary<NumericsVector2, string>(), [], out var damageSegments);
        BlightCachedTower[] towers =
        [
            new(new(30, 100), BlightTowerType.Chilling, 3),
            new(new(31, 100), BlightTowerType.Seismic, 3),
            new(new(30, 105), BlightTowerType.Empowering, 3),
            new(new(30, 110), BlightTowerType.Fireball, 4),
            new(new(175, 100), BlightTowerType.Fireball)
        ];
        TowerBuildRule meteor = new ChillingSeismicMeteorStrategy().GetRule(BlightTowerType.Fireball)!.Value;

        BlightPlan plan = BlightLockdownPlanner.Build(towers, lanes, meteor, 1, new(30, 100),
            damageSegments: damageSegments);

        lanes.Should().ContainSingle().Which.Segments.Should().HaveCount(2);
        plan.Steps.Should().Contain(new BlightPlanStep(BlightPlanAction.Build, new(175, 100), BlightTowerType.Fireball, 1));
        plan.DebugSummary.Should().Contain("damage segments=3/3");
    }

    [TestMethod]
    public void LockdownMatchesColdPortalToBeamEnd_WithDumpCoordinates()
    {
        NumericsVector3 join = new(9391.304f, 9228.261f, 0f);
        BlightPathwayIcon[] icons =
        [
            new(74, default, 2, join, new(9505.435f, 9255.435f, 0f), [1]),
            new(75, default, 2, new(9315.218f, 9195.652f, 7.8125f), join, []),
            new(76, default, 2, join, new(9380f, 9170f, 0f), [1])
        ];
        Dictionary<NumericsVector2, string> portals = new() { [new(874, 851)] = "BlightPortalCold" };

        var lanes = BlightLockdownPlanner.FindLanes(icons, portals, [], out _);

        lanes.Should().HaveCount(2);
        lanes[0].IsCold.Should().BeTrue();
        lanes[0].Segments.Should().HaveCount(2);
        lanes[1].IsCold.Should().BeFalse();

        LaneCoverageResult[] coverage =
        [
            new(1, false, default), new(-1, false, default), new(1, false, default)
        ];
        BlightLockdownPlanner.MarkControlRoutes(icons, portals, coverage);
        coverage.Select(segment => segment.ControlRequired).Should().Equal(BlightControl.Seismic, BlightControl.Both, BlightControl.Both);
    }

    [TestMethod]
    public void LockdownReusesChillingOnSharedPumpRouteWhenSecondBeamChainIsAttached()
    {
        List<BlightPathwayIcon> icons = [];
        AddPath([(515.5f, 841.5f), (527.2f, 845.9f), (534.8f, 846.6f), (545.5f, 844.5f),
            (556.0f, 848.9f), (563.0f, 850.6f), (573.5f, 851.5f), (583.4f, 844.3f),
            (590.1f, 841.8f), (600.5f, 841.5f), (611.0f, 842.9f), (618.0f, 840.6f),
            (628.5f, 832.5f), (636.0f, 822.1f), (637.0f, 815.4f), (632.5f, 805.5f)]);
        AddPath([(586.5f, 839.5f), (594.2f, 839.3f), (597.8f, 838.8f), (600.5f, 837.5f),
            (611.0f, 832.8f), (618.0f, 832.2f), (628.5f, 835.5f), (637.5f, 845.9f),
            (641.5f, 852.6f), (644.5f, 862.5f)]);

        Dictionary<NumericsVector2, string> portals = new() { [new(632, 805)] = "BlightPortalPhysical" };
        BlightCachedTower[] towers =
        [
            new(new NumericsVector2(548, 834), BlightTowerType.Chilling, 3),
            new(new NumericsVector2(653, 814), BlightTowerType.Fireball, 2),
            new(new NumericsVector2(653, 838), BlightTowerType.Chilling)
        ];
        TowerBuildRule meteor = new ChillingSeismicMeteorStrategy().GetRule(BlightTowerType.Fireball)!.Value;
        NumericsVector2[] positions = [.. icons.Select(icon => icon.GridPos)];
        int[] parents = [.. icons.Select(icon => icon.Parents.Length == 0 ? -1 : icon.Parents[0])];
        LaneCoverageResult[] coverage = BlightLaneTopology.ComputeCoverage(positions, static _ => default, parents);
        List<PumpBranch> branches = BlightBranches.FindPumpBranches(coverage, new NumericsVector2(530, 852), positions, null);

        BlightLockdownPlanner.Build(towers, BlightLockdownPlanner.FindLanes(icons, portals, [], out _), meteor, 1, new(548, 834))
            .Steps.Should().Contain(step => step.Action == BlightPlanAction.Build && step.TowerType == BlightTowerType.Chilling);
        BlightBranches.AttachParallelLanes(coverage, positions, branches).Should().BeTrue();
        coverage[15].ParentIndex.Should().Be(7, "the inferred link should attach before the fragment start without doubling back");

        var lanes = BlightLockdownPlanner.FindLanes(icons, portals, coverage, out var damageSegments);
        lanes.Should().HaveCount(2).And.OnlyContain(lane => !lane.IsCold);
        lanes.Should().ContainSingle(lane => lane.IsPhysical);
        BlightLockdownPlanner.Build(towers, lanes, meteor, 2, new(548, 834), damageSegments: damageSegments)
            .Steps.Should().NotContain(step => step.TowerType == BlightTowerType.Chilling);

        void AddPath((float X, float Y)[] points)
        {
            for (int i = 0; i + 1 < points.Length; i++)
            {
                NumericsVector2 start = new(points[i].X, points[i].Y);
                NumericsVector2 end = new(points[i + 1].X, points[i + 1].Y);
                int index = icons.Count;
                icons.Add(new BlightPathwayIcon(index, start, 2,
                    BlightHelpers.GridToWorld(start), BlightHelpers.GridToWorld(end), i == 0 ? [] : [index - 1]));
            }
        }
    }

    [TestMethod]
    public void LockdownBuildsSeismicBeforeEmpoweringWhenBothNeedAFoundation()
    {
        BlightCachedTower[] towers =
        [
            new(new NumericsVector2(325, 100), BlightTowerType.Chilling, 1),
            new(new NumericsVector2(305, 100), BlightTowerType.Seismic),
            new(new NumericsVector2(350, 100), BlightTowerType.Empowering)
        ];
        BlightLockdownPlanner.Lane[] lanes = [new([new NumericsVector2(300, 100)], false)];
        TowerBuildRule meteor = new ChillingSeismicMeteorStrategy().GetRule(BlightTowerType.Fireball)!.Value;

        BlightLockdownPlanner.Build(towers, lanes, meteor, 1, new NumericsVector2(300, 100))
            .Steps.Where(step => step.Action == BlightPlanAction.Build).Should().Equal(
                new BlightPlanStep(BlightPlanAction.Build, towers[1].WorldPosition, BlightTowerType.Seismic, 1),
                new BlightPlanStep(BlightPlanAction.Build, towers[2].WorldPosition, BlightTowerType.Empowering, 1));
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void RushControlTowers_PreservesGroupOrderAndFinishesStartedTowerFirst()
    {
        NumericsVector2 first = new(1, 1), started = new(2, 2), damage = new(3, 3);
        List<BlightPlanStep> steps =
        [
            new(BlightPlanAction.Build, first, BlightTowerType.Chilling, 1),
            new(BlightPlanAction.Build, damage, BlightTowerType.Fireball, 1),
            new(BlightPlanAction.Upgrade, started, BlightTowerType.Seismic, 2),
            new(BlightPlanAction.Upgrade, first, BlightTowerType.Chilling, 2),
            new(BlightPlanAction.Upgrade, started, BlightTowerType.Seismic, 3)
        ];
        var method = typeof(BlightLockdownPlanner).GetMethod("RushControlTowers", BindingFlags.Static | BindingFlags.NonPublic)!;

        var result = (List<BlightPlanStep>)method.Invoke(null, [steps, BlightTowerType.Fireball])!;

        result.Should().Equal(steps[2], steps[4], steps[0], steps[3], steps[1]);
    }

    [TestMethod]
    public void FreeLockdownRushesEachControlTowerToTierThreeAndFinishesPartialTowersFirst()
    {
        BlightCachedTower[] towers =
        [
            new(new NumericsVector2(300, 100), BlightTowerType.Chilling),
            new(new NumericsVector2(305, 100), BlightTowerType.Seismic),
            new(new NumericsVector2(315, 100), BlightTowerType.Empowering),
            new(new NumericsVector2(330, 100), BlightTowerType.Fireball)
        ];
        BlightLockdownPlanner.Lane[] lanes = [new([new NumericsVector2(300, 100)], false)];
        TowerBuildRule meteor = new ChillingSeismicMeteorStrategy().GetRule(BlightTowerType.Fireball)!.Value;

        var paid = BlightLockdownPlanner.Build(towers, lanes, meteor, 1, new(300, 100));
        var free = BlightLockdownPlanner.Build(towers, lanes, meteor, 2, new(300, 100), freeConstruction: true);

        paid.Steps.Take(2).Should().OnlyContain(step => step.Action == BlightPlanAction.Build);
        free.Steps.Should().BeEquivalentTo(paid.Steps);
        BlightPlanStep[] controls = [.. free.Steps.Where(step => step.TowerType != BlightTowerType.Fireball)];
        controls.Select(step => step.TargetLevel).Should().Equal(1, 2, 3, 1, 2, 3, 1, 2, 3);
        controls.Select(step => step.TowerType).Distinct().Should().Contain(BlightTowerType.Empowering);
        for (int i = 0; i < controls.Length; i += 3)
            controls.Skip(i).Take(3).Should().OnlyContain(step => step.FoundationPosition == controls[i].FoundationPosition);

        var started = controls[3];
        towers[Array.FindIndex(towers, tower => tower.WorldPosition == started.FoundationPosition)] =
            new BlightCachedTower(started.FoundationPosition, started.TowerType, 1);
        var refreshed = BlightLockdownPlanner.Build(towers, lanes, meteor, 3, new(300, 100), freeConstruction: true);
        refreshed.Steps.Take(2).Should().Equal(
            started with { Action = BlightPlanAction.Upgrade, TargetLevel = 2 },
            started with { Action = BlightPlanAction.Upgrade, TargetLevel = 3 });
    }

    [TestMethod]
    public void BlightStrategyResolver_ResolvesNewStrategies()
    {
        BlightStrategyResolver.StrategyNames.Should().Contain("Empowered Lockdown + Arc");
        BlightStrategyResolver.StrategyNames.Should().Contain("Empowered Scouts");

        var settings = new ClickItSettings { BlightTowerStrategy = new RangeNode<int>(2, 0, 3) };
        BlightStrategyResolver.Resolve(settings).Should().BeOfType<LockdownArcStrategy>();

        settings.BlightTowerStrategy = new RangeNode<int>(3, 0, 3);
        BlightStrategyResolver.Resolve(settings).Should().BeOfType<EmpoweredScoutsStrategy>();
    }

    private static List<TowerBuildRule> CoverageRules()
    {
        return
        [
            TowerStrategyBuilder.CreateRule()
                .SetTower(BlightTowerType.Chilling)
                .SetPriority(TowerBuildPriority.Critical)
                .SetMaxUpgradeLevel(3)
                .TreatAsCoverageTower()
                .Build(),
            TowerStrategyBuilder.CreateRule()
                .SetTower(BlightTowerType.Seismic)
                .SetPriority(TowerBuildPriority.Critical)
                .SetMaxUpgradeLevel(3)
                .TreatAsCoverageTower()
                .Build(),
        ];
    }

    [TestMethod]
    public void AdoptedExistingTower_RespectsRuleMaxUpgradeLevel_NotGameMax()
    {
        var lane = CreateChain((0, 0), (10, 0), (20, 0), (30, 0));
        var foundations = new List<BlightCachedTower>
        {
            new(new NumericsVector2(5, 0), BlightTowerType.Chilling),         // coverage
            new(new NumericsVector2(10, 0), BlightTowerType.Empowering, 2),   // existing Empowering lvl 2
        };

        var rules = CoverageRules();
        rules.Add(TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Empowering)
            .SetPriority(TowerBuildPriority.High)
            .SetMaxUpgradeLevel(3)
            .AlwaysUpgradeBeforeBuildingNew()
            .Build());

        BlightPlan plan = BuildPlan(lane, foundations, rules, pump: new NumericsVector2(0, 0));

        var empoweringSteps = plan.Steps
            .Where(s => s.TowerType == BlightTowerType.Empowering)
            .ToList();

        empoweringSteps.Should().NotBeEmpty();
        empoweringSteps.Max(s => s.TargetLevel).Should().BeLessThanOrEqualTo(3,
            "an adopted tower must never be planned past its strategy rule's MaxUpgradeLevel (was: game max 4)");
        empoweringSteps.Should().NotContain(s => s.TargetLevel > 3);
    }

    private static BlightPlan BuildPlan(
        List<NumericsVector2> lane,
        List<BlightCachedTower> foundations,
        List<TowerBuildRule> rules,
        NumericsVector2? pump = null,
        NumericsVector2? player = null,
        ConcurrentDictionary<NumericsVector2, byte>? cachedAnchors = null,
        IReadOnlyList<int>? parents = null)
    {
        LaneCoverageResult[] coverage = BlightLaneTopology.ComputeCoverage(
            lane, _ => (false, false, false), parents ?? ChainParents(lane.Count));
        return BlightPlanner.Build(
            foundations, coverage, rules, 1, pump, player, lane, cachedAnchors);
    }

    private static List<BlightCachedTower> Foundations(params (float X, float Y)[] positions)
        => positions
            .Select(p => new BlightCachedTower(new NumericsVector2(p.X, p.Y), BlightTowerType.Chilling))
            .ToList();

    private static List<NumericsVector2> CreateChain(params (float X, float Y)[] points)
        => points.Select(p => new NumericsVector2(p.X, p.Y)).ToList();

    private static int[] ChainParents(int count)
    {
        int[] parents = new int[count];
        for (int i = 1; i < count; i++)
            parents[i] = i - 1;
        parents[0] = -1;
        return parents;
    }
}
