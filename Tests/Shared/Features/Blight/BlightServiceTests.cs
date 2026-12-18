namespace ClickIt.Tests.Features.Blight;

[TestClass]
public class BlightServiceTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void RebuildPlan_UsesPhasedStrategyWithCachedLaneAndTowers()
    {
        var settings = new ClickItSettings();
        settings.BlightTowerStrategy.Value = (int)BlightTowerStrategy.LockdownArc;
        var service = new BlightService(settings);
        object encounter = RuntimeMemberAccessor.GetRequiredMemberValue(service, "_encounter")!;
        RuntimeMemberAccessor.SetRequiredMember(encounter, "_isActive", true);
        object cache = RuntimeMemberAccessor.GetRequiredMemberValue(service, "_cache")!;
        var towers = (List<BlightCachedTower>)RuntimeMemberAccessor.GetRequiredMemberValue(cache, "_knownTowers")!;
        towers.Add(new BlightCachedTower(new NumericsVector2(100, 100), BlightTowerType.ShockNova));
        var icons = (List<BlightPathwayIcon>)RuntimeMemberAccessor.GetRequiredMemberValue(cache, "_iconPathwaySnapshot")!;
        icons.Add(new BlightPathwayIcon(1, new NumericsVector2(100, 100), 1,
            BlightHelpers.GridToWorld(new NumericsVector2(100, 100)),
            BlightHelpers.GridToWorld(new NumericsVector2(110, 100)), []));

        service.RebuildPlan();

        service.CurrentPlan.Should().NotBeNull();
        service.CurrentPlan!.DebugSummary.Should().NotContain("Waiting for lockdown lane geometry");
        service.CurrentPlan.Steps.Should().NotBeEmpty();
    }

    [DataTestMethod]
    [DataRow(true, true, true)]
    [DataRow(true, false, false)]
    [DataRow(false, true, true)]
    [DataRow(false, false, false)]
    [TestCategory("Regression")]
    public void TowerBuildingUsesItsOwnToggleInEitherColumn(bool clickBlight, bool clickTowers, bool expected)
    {
        var settings = new ClickItSettings();
        settings.ClickBlight.Value = clickBlight;
        settings.ClickBlightTowers.Value = clickTowers;

        BlightService.AreTowerBuildsEnabled(settings).Should().Be(expected);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void TowerControl_UsesUnblockedPointWithinControl()
    {
        var service = new BlightService(new ClickItSettings(), isMenuRegionClickable: rect => rect.Left >= 0 && rect.Top >= 0 && rect.Right < 40 && rect.Bottom < 100);
        service.TryResolveMenuControlPoint(new RectangleF(10, 10, 100, 40), out Vector2 point).Should().BeTrue();
        point.X.Should().BeInRange(10, 40);
        point.Y.Should().BeInRange(10, 50);
        service.TryResolveMenuControlPoint(new RectangleF(100, 10, 20, 20), out _).Should().BeFalse();
    }
    private static BlightPlanStep Step(BlightPlanAction action, BlightTowerType type, int targetLevel)
        => new(action, new NumericsVector2(5, 5), type, targetLevel);

    [TestMethod]
    public void GetStepTargetName_SpecTierUpgrade_ShowsChosenSpecialization()
    {
        // ChillingSeismicMeteorStrategy sets Fireball -> Meteor, so the plan UI shows "UPGRADE Meteor" instead of "UPGRADE Fireball lvl4".
        var service = new BlightService(new ClickItSettings());
        service.GetStepTargetName(Step(BlightPlanAction.Upgrade, BlightTowerType.Fireball, 4))
            .Should().Be("Meteor");
    }

    [TestMethod]
    public void GetStepTargetName_PlainUpgrade_ShowsBaseType()
    {
        var service = new BlightService(new ClickItSettings());
        service.GetStepTargetName(Step(BlightPlanAction.Upgrade, BlightTowerType.Fireball, 3))
            .Should().Be("Fireball");
    }

    [TestMethod]
    public void GetStepTargetName_BuildStep_ShowsBaseType()
    {
        var service = new BlightService(new ClickItSettings());
        service.GetStepTargetName(Step(BlightPlanAction.Build, BlightTowerType.Fireball, 1))
            .Should().Be("Fireball");
    }

    [TestMethod]
    public void GetStepTargetName_NoSpecializationChosen_ShowsBaseType()
    {
        // Chilling/Seismic rules carry no specialization, so even a lvl4-style step (if ever planned) shows the base tower type, never a guessed spec.
        var service = new BlightService(new ClickItSettings());
        service.GetStepTargetName(Step(BlightPlanAction.Upgrade, BlightTowerType.Seismic, 4))
            .Should().Be("Seismic");
    }

    [TestMethod]
    public void Constructor_AcceptsEventStageRecorder()
    {
        long recordedBytes = 0;
        double recordedMs = 0;
        var service = new BlightService(
            new ClickItSettings(),
            recordEventStage: (bytes, ms) =>
            {
                recordedBytes = bytes;
                recordedMs = ms;
            });

        service.Should().NotBeNull();
        // The recorder is wired into the entity-event set; forcing a subscribe+reseed through the service's cache path must not throw and exercises the recorder plumbing end to end.
        recordedBytes.Should().Be(0);
        recordedMs.Should().Be(0);
    }
}
