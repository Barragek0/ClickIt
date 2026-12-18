namespace ClickIt.Tests.Features.Blight;

[TestClass]
public class BlightPlanExecutorTests
{
    private static BlightPlanStep Step(BlightPlanAction action, float x, float y, BlightTowerType type, int targetLevel)
        => new(action, new NumericsVector2(x, y), type, targetLevel);

    private static BlightPlan Plan(string name, params BlightPlanStep[] steps)
        => new(steps, version: 1, debugSummary: name);

    [TestMethod]
    [TestCategory("Regression")]
    public void Tick_WaitsWithoutSkippingWhenTowerControlAndWalkTargetAreUnavailable()
    {
        var service = new BlightService(new ClickItSettings());
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var cache = (BlightEntityCache)typeof(BlightService).GetField("_cache", fields)!.GetValue(service)!;
        var towers = (List<BlightCachedTower>)typeof(BlightEntityCache).GetField("_knownTowers", fields)!.GetValue(cache)!;
        towers.Add(new BlightCachedTower(new NumericsVector2(920, 723), BlightTowerType.Seismic, upgradeLevel: 1));
        var executor = new BlightPlanExecutor();
        BlightPlanStep step = Step(BlightPlanAction.Upgrade, 920, 723, BlightTowerType.Seismic, 2);
        executor.SetPlan(Plan("unavailable control", step));

        for (int i = 0; i < 30; i++)
        {
            BlightBuildAction action = executor.Tick(null, [], service);
            action.Kind.Should().Be(BlightBuildActionKind.None);
            action.DebugMessage.Should().NotContain("control hidden");
            executor.CurrentPlan!.CurrentStep.Should().Be(step);
        }
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void TowerApproach_AllowsUnknownVisibilityButBlocksKnownHiddenControls()
    {
        BlightPlanExecutor.CanApproachTowerControl(null).Should().BeTrue("a streamed-out label gives no visibility information");
        BlightPlanExecutor.CanApproachTowerControl(true).Should().BeTrue();
        BlightPlanExecutor.CanApproachTowerControl(false).Should().BeFalse();
        BlightPlanExecutor.ResolveWalkActionKind(false, true).Should().Be(BlightBuildActionKind.WalkToPosition);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void Tick_AdvancesReplayedBuildToUpgrade_WhenTowerAlreadyExistsAndLabelIsMissing()
    {
        var service = new BlightService(new ClickItSettings());
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var cache = (BlightEntityCache)typeof(BlightService).GetField("_cache", fields)!.GetValue(service)!;
        var towers = (List<BlightCachedTower>)typeof(BlightEntityCache).GetField("_knownTowers", fields)!.GetValue(cache)!;
        towers.Add(new BlightCachedTower(new NumericsVector2(920, 723), BlightTowerType.Seismic, upgradeLevel: 1));

        var executor = new BlightPlanExecutor();
        BlightPlanStep upgrade = Step(BlightPlanAction.Upgrade, 920, 723, BlightTowerType.Seismic, 2);
        executor.SetPlan(Plan("refreshed", Step(BlightPlanAction.Build, 920, 723, BlightTowerType.Seismic, 1), upgrade));

        BlightBuildAction action = executor.Tick(null, [], service);

        action.Kind.Should().Be(BlightBuildActionKind.Complete);
        executor.CurrentPlan!.CurrentStep.Should().Be(upgrade);
        towers[0].UpgradeLevel.Should().Be(1);
    }


    public void SetPlan_ReplacesActivePlan()
    {
        var executor = new BlightPlanExecutor();
        executor.CurrentPlan.Should().BeNull();

        BlightPlan first = Plan("first", Step(BlightPlanAction.Build, 5, 5, BlightTowerType.Seismic, 1));
        executor.SetPlan(first);
        executor.CurrentPlan.Should().NotBeNull();
        executor.CurrentPlan!.Steps.Should().BeSameAs(first.Steps);

        BlightPlan second = Plan("second", Step(BlightPlanAction.Build, 10, 10, BlightTowerType.Chilling, 1));
        executor.SetPlan(second);
        executor.CurrentPlan!.Steps.Should().BeSameAs(second.Steps);
    }

    [TestMethod]
    public void ClearPlan_DropsActivePlan()
    {
        var executor = new BlightPlanExecutor();
        executor.SetPlan(Plan("plan", Step(BlightPlanAction.Build, 5, 5, BlightTowerType.Seismic, 1)));

        executor.ClearPlan();

        executor.CurrentPlan.Should().BeNull();
        executor.CurrentCursor.Should().Be(0);
    }

    [TestMethod]
    public void Reset_PreservesActivePlanButRewindsCursor()
    {
        var executor = new BlightPlanExecutor();
        BlightPlan first = Plan(
            "first",
            Step(BlightPlanAction.Build, 5, 5, BlightTowerType.Seismic, 1),
            Step(BlightPlanAction.Build, 10, 10, BlightTowerType.Chilling, 1));
        executor.SetPlan(first);

        BlightPlan replacement = new(
            new[]
            {
                Step(BlightPlanAction.Build, 20, 20, BlightTowerType.Fireball, 1),
                Step(BlightPlanAction.Upgrade, 20, 20, BlightTowerType.Fireball, 2),
            },
            version: 2,
            debugSummary: "replacement",
            currentStepIndex: 1);
        executor.SetPlan(replacement);
        executor.CurrentCursor.Should().Be(0);
        executor.CurrentPlan.Should().NotBeNull();
        executor.CurrentPlan!.Steps.Should().BeSameAs(replacement.Steps);

        executor.Reset();
        executor.CurrentPlan!.Steps.Should().BeSameAs(replacement.Steps);
        executor.CurrentCursor.Should().Be(0);
    }

    [TestMethod]
    public void SetPlan_AlwaysRewindsToFirstStep_OnRegeneration()
    {
        var executor = new BlightPlanExecutor();
        BlightPlan first = new(
            new[]
            {
                Step(BlightPlanAction.Build, 5, 5, BlightTowerType.Seismic, 1),
                Step(BlightPlanAction.Build, 10, 10, BlightTowerType.Chilling, 1),
                Step(BlightPlanAction.Build, 20, 20, BlightTowerType.Fireball, 1),
            },
            version: 1,
            debugSummary: "first",
            currentStepIndex: 1);
        executor.SetPlan(first);
        executor.CurrentCursor.Should().Be(0);
        executor.CurrentPlan!.CurrentStepIndex.Should().Be(0);

        BlightPlan second = new(
            new[]
            {
                Step(BlightPlanAction.Build, 30, 30, BlightTowerType.Fireball, 1),
                Step(BlightPlanAction.Build, 40, 40, BlightTowerType.Seismic, 1),
                Step(BlightPlanAction.Build, 10, 10, BlightTowerType.Chilling, 1),
            },
            version: 2,
            debugSummary: "second");
        executor.SetPlan(second);

        executor.CurrentCursor.Should().Be(0);
        executor.CurrentPlan.Should().NotBeNull();
        executor.CurrentPlan!.CurrentStepIndex.Should().Be(0);
        executor.CurrentPlan.CurrentStep.Should().Be(second.Steps[0]);
    }

    // ── Specialization gating (only 3→4 with a chosen specialization) ──

    [TestMethod]
    public void IsSpecializationStep_OnlyForSpecTierUpgrade_WithChosenSpecialization()
    {
        const int meteor = 0; // TowerSpecialization.Meteor

        BlightPlanExecutor.IsSpecializationStep(meteor, targetLevel: 2)
            .Should().BeFalse("Fireball 1→2 is a plain upgrade");
        BlightPlanExecutor.IsSpecializationStep(meteor, targetLevel: 3)
            .Should().BeFalse("Fireball 2→3 is a plain upgrade");

        BlightPlanExecutor.IsSpecializationStep(meteor, targetLevel: 4)
            .Should().BeTrue("Fireball 3→4 is the specialization step");
    }

    [TestMethod]
    public void IsSpecializationStep_TargetsSpecTier_RegardlessOfCachedLevel()
    {
        const int meteor = 0;

        BlightPlanExecutor.IsSpecializationStep(meteor, targetLevel: 4)
            .Should().BeTrue("Fireball 3->4 is the specialization step");
    }

    [TestMethod]
    public void IsSpecializationStep_RequiresChosenSpecialization()
    {
        const int noSpecialization = -1; // TowerSpecialization.None

        BlightPlanExecutor.IsSpecializationStep(noSpecialization, targetLevel: 4)
            .Should().BeFalse("no chosen specialization means a plain upgrade");
    }

    [TestMethod]
    public void ShouldSkipPlainUpgradeClick_True_WhenButtonIsASpecializationTower()
    {
        BlightPlanExecutor.ShouldSkipPlainUpgradeClick("PetrificationTower")
            .Should().BeTrue("Seismic's Stone Gaze is a spec button — never click on a plain upgrade");
        BlightPlanExecutor.ShouldSkipPlainUpgradeClick("MeteorTower")
            .Should().BeTrue("Fireball's Meteor is a spec button — never click on a plain upgrade");
    }

    [TestMethod]
    public void ShouldSkipPlainUpgradeClick_False_ForPlainTierButtonsOrUnreadableId()
    {
        BlightPlanExecutor.ShouldSkipPlainUpgradeClick("StunningTower3")
            .Should().BeFalse();
        BlightPlanExecutor.ShouldSkipPlainUpgradeClick("FlameTower2")
            .Should().BeFalse();
        BlightPlanExecutor.ShouldSkipPlainUpgradeClick(null)
            .Should().BeFalse("an unreadable button id must not block the click");
    }

    [DataTestMethod]
    [DataRow(1L, "StunningTower3", true)]
    [DataRow(1L, "StunningTower2", false)]
    [DataRow(1L, "FlameTower3", false)]
    [DataRow(1L, "PetrificationTower", false)]
    [DataRow(2L, null, false)]
    [DataRow(1L, null, true)]
    public void PlainTierThreeUpgrade_RequiresOneSlotAndMatchingResultWhenReadable(long slots, string? id, bool expected)
        => BlightPlanExecutor.CanClickPlainUpgrade(slots, id, BlightTowerType.Seismic, 3).Should().Be(expected);

    [TestMethod]
    public void ShouldSkipAfterVerifyFailures_OnlyBuildStepsSkip_UpgradesPause()
    {
        BlightPlanExecutor.ShouldSkipAfterVerifyFailures(BlightPlanAction.Build, 3)
            .Should().BeTrue();
        BlightPlanExecutor.ShouldSkipAfterVerifyFailures(BlightPlanAction.Build, 2)
            .Should().BeFalse("below the 3-failure threshold it retries");

        BlightPlanExecutor.ShouldSkipAfterVerifyFailures(BlightPlanAction.Upgrade, 3)
            .Should().BeFalse("an unaffordable upgrade must pause, not skip");
        BlightPlanExecutor.ShouldSkipAfterVerifyFailures(BlightPlanAction.Upgrade, 9)
            .Should().BeFalse("an upgrade never skips on verify failures");
    }

    [TestMethod]
    public void ResolveWalkActionKind_UsesEntityWalk_WhenEntityIsCached()
    {
        BlightPlanExecutor.ResolveWalkActionKind(hasWalkEntity: true, positionOffScreen: true)
            .Should().Be(BlightBuildActionKind.WalkToTarget);
        BlightPlanExecutor.ResolveWalkActionKind(hasWalkEntity: true, positionOffScreen: false)
            .Should().Be(BlightBuildActionKind.WalkToTarget);
    }

    [TestMethod]
    public void ResolveWalkActionKind_NeverRequestsEntityWalk_WithoutAnEntity()
    {
        BlightPlanExecutor.ResolveWalkActionKind(hasWalkEntity: false, positionOffScreen: true)
            .Should().Be(BlightBuildActionKind.WalkToPosition);
        BlightPlanExecutor.ResolveWalkActionKind(hasWalkEntity: false, positionOffScreen: false)
            .Should().Be(BlightBuildActionKind.None);
    }

    [TestMethod]
    public void ResolveWalkActionKind_WalksTowardPosition_WhenOffScreen_ButWaits_WhenOnScreen()
    {
        BlightPlanExecutor.ResolveWalkActionKind(hasWalkEntity: false, positionOffScreen: true)
            .Should().Be(BlightBuildActionKind.WalkToPosition);
        BlightPlanExecutor.ResolveWalkActionKind(hasWalkEntity: false, positionOffScreen: false)
            .Should().Be(BlightBuildActionKind.None);
    }

    [TestMethod]
    public void WantsWalkForCurrentPhase_OnlyWalksInWalkingPhase()
    {
        BlightPlanExecutor.WantsWalkForCurrentPhase(BlightPlanExecutor.Phase.Walking).Should().BeTrue();
        BlightPlanExecutor.WantsWalkForCurrentPhase(BlightPlanExecutor.Phase.StopPlayer).Should().BeFalse();
        BlightPlanExecutor.WantsWalkForCurrentPhase(BlightPlanExecutor.Phase.OpenMenu).Should().BeFalse();
        BlightPlanExecutor.WantsWalkForCurrentPhase(BlightPlanExecutor.Phase.SelectTower).Should().BeFalse();
        BlightPlanExecutor.WantsWalkForCurrentPhase(BlightPlanExecutor.Phase.SelectSpecialization).Should().BeFalse();
        BlightPlanExecutor.WantsWalkForCurrentPhase(BlightPlanExecutor.Phase.WaitVerify).Should().BeFalse();
        BlightPlanExecutor.WantsWalkForCurrentPhase(BlightPlanExecutor.Phase.Done).Should().BeFalse();
    }

    // ── Spec-result verification (wrong-spec guard) ──

    [TestMethod]
    public void PathShowsOtherSpecialization_FlamethrowerPath_WhenTargetingMeteor_ReturnsTrue()
    {
        BlightPlanExecutor.PathShowsOtherSpecialization(
                "Metadata/Monsters/LeagueBlight/BlightTower/FlamethrowerTower@83",
                BlightTowerType.Fireball, TowerSpecialization.Meteor)
            .Should().BeTrue("a Flamethrower path must never pass a Meteor spec step");
    }

    [TestMethod]
    public void PathShowsOtherSpecialization_MeteorPath_WhenTargetingMeteor_ReturnsFalse()
    {
        BlightPlanExecutor.PathShowsOtherSpecialization(
                "Metadata/Monsters/LeagueBlight/BlightTower/MeteorTower@83",
                BlightTowerType.Fireball, TowerSpecialization.Meteor)
            .Should().BeFalse("the chosen Meteor path is the correct result");
    }

    [TestMethod]
    public void PathShowsOtherSpecialization_UnrelatedOrUnreadablePath_ReturnsFalse()
    {
        BlightPlanExecutor.PathShowsOtherSpecialization(
                "Metadata/Monsters/LeagueBlight/BlightTower/FlameTower3@83",
                BlightTowerType.Fireball, TowerSpecialization.Meteor)
            .Should().BeFalse("a plain rank path (pre-verify) must not trip the guard");

        BlightPlanExecutor.PathShowsOtherSpecialization(
                string.Empty, BlightTowerType.Fireball, TowerSpecialization.Meteor)
            .Should().BeFalse("an unreadable path is fail-open — never a false trip");
    }

    [TestMethod]
    public void DatIdShowsOtherSpecialization_Flamethrower_WhenTargetingMeteor_ReturnsTrue()
    {
        BlightPlanExecutor.DatIdShowsOtherSpecialization("FlamethrowerTower", BlightTowerType.Fireball, TowerSpecialization.Meteor)
            .Should().BeTrue("a Flamethrower dat id must never pass a Meteor spec step");
        BlightPlanExecutor.DatIdShowsOtherSpecialization("TemporalTower", BlightTowerType.Seismic, TowerSpecialization.StoneGaze)
            .Should().BeTrue("Temporal is the other Seismic spec — never pass a Stone Gaze step");
    }

    [TestMethod]
    public void DatIdShowsOtherSpecialization_ChosenSpec_ReturnsFalse()
    {
        BlightPlanExecutor.DatIdShowsOtherSpecialization("MeteorTower", BlightTowerType.Fireball, TowerSpecialization.Meteor)
            .Should().BeFalse("the chosen Meteor dat id is the correct result");
        BlightPlanExecutor.DatIdShowsOtherSpecialization("PetrificationTower", BlightTowerType.Seismic, TowerSpecialization.StoneGaze)
            .Should().BeFalse("the chosen Stone Gaze dat id is the correct result");
    }

    [TestMethod]
    public void DatIdShowsOtherSpecialization_UnrelatedOrEmpty_ReturnsFalse()
    {
        BlightPlanExecutor.DatIdShowsOtherSpecialization("FlameTower3", BlightTowerType.Fireball, TowerSpecialization.Meteor)
            .Should().BeFalse("a plain Mk dat id (pre-verify) must not trip the guard");
        BlightPlanExecutor.DatIdShowsOtherSpecialization(string.Empty, BlightTowerType.Fireball, TowerSpecialization.Meteor)
            .Should().BeFalse("an unreadable dat id is fail-open — never a false trip");
        BlightPlanExecutor.DatIdShowsOtherSpecialization("MeteorTower", BlightTowerType.Seismic, TowerSpecialization.StoneGaze)
            .Should().BeFalse("a Fireball dat id is unrelated to a Seismic step");
    }

    [TestMethod]
    public void SpecializationChecks_IgnoreCase_AndPreferChosenPath()
    {
        BlightPlanExecutor.DatIdShowsOtherSpecialization("flamethrowertower", BlightTowerType.Fireball, TowerSpecialization.Meteor)
            .Should().BeTrue();
        BlightPlanExecutor.PathShowsOtherSpecialization("flamethrowertower", BlightTowerType.Fireball, TowerSpecialization.Meteor)
            .Should().BeTrue();
        BlightPlanExecutor.PathShowsOtherSpecialization("flamethrowertower/meteortower", BlightTowerType.Fireball, TowerSpecialization.Meteor)
            .Should().BeFalse();
    }

    // ── Build sub-menu toggle-race guard ──

    [TestMethod]
    public void ShouldWaitForBuildSubMenu_True_WithinWaitWindowAfterClick()
    {
        BlightPlanExecutor.ShouldWaitForBuildSubMenu(
                lastBuildMenuClickTimestampMs: 1000, nowMs: 1300, waitMs: 500)
            .Should().BeTrue("still inside the wait window — re-clicking would toggle the menu closed");
    }

    [TestMethod]
    public void ShouldWaitForBuildSubMenu_False_BeforeFirstClick()
    {
        BlightPlanExecutor.ShouldWaitForBuildSubMenu(
                lastBuildMenuClickTimestampMs: 0, nowMs: 1000, waitMs: 500)
            .Should().BeFalse("no build-icon click yet — the first click must go through immediately");
    }

    [TestMethod]
    public void ShouldWaitForBuildSubMenu_False_AfterWaitWindowElapsed()
    {
        BlightPlanExecutor.ShouldWaitForBuildSubMenu(
                lastBuildMenuClickTimestampMs: 1000, nowMs: 1600, waitMs: 500)
            .Should().BeFalse("past the retry timeout — a re-click is allowed");
    }
}
