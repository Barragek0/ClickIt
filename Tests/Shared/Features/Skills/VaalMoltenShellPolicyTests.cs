namespace ClickIt.Tests.Features.Skills;

[TestClass]
public sealed class VaalMoltenShellPolicyTests
{
    [TestMethod]
    [TestCategory("Settings")]
    public void CooldownSkills_AreDisabledByDefaultAndIndependent()
    {
        var settings = new ClickItSettings();
        settings.OrderToMeEnabled.Value.Should().BeFalse();
        settings.ConvocationEnabled.Value.Should().BeFalse();
        settings.OrderToMeEnabled.Value = true;
        settings.ConvocationEnabled.Value.Should().BeFalse();
    }

    [TestMethod]
    public void Settings_DefaultToLifeAndMagicRareUniqueMonsterConditions()
    {
        var settings = new ClickItSettings();
        settings.VaalMoltenShellLifeEnabled.Value.Should().BeTrue();
        settings.VaalMoltenShellLifePercent.Value.Should().Be(90);
        settings.VaalMoltenShellAlways.Value.Should().BeFalse();
        settings.VaalMoltenShellEnergyShieldEnabled.Value.Should().BeFalse();
        settings.VaalMoltenShellNormalEnabled.Value.Should().BeFalse();
        settings.VaalMoltenShellMagicEnabled.Value.Should().BeTrue();
        settings.VaalMoltenShellRareEnabled.Value.Should().BeTrue();
        settings.VaalMoltenShellUniqueEnabled.Value.Should().BeTrue();
        settings.VaalMoltenShellNormalCount.Value.Should().Be(1);
        settings.VaalMoltenShellMagicCount.Value.Should().Be(1);
        settings.VaalMoltenShellRareCount.Value.Should().Be(1);
        settings.VaalMoltenShellUniqueCount.Value.Should().Be(1);
        settings.VaalMoltenShellNormalDistance.Value.Should().Be(50);
        settings.VaalMoltenShellMagicDistance.Value.Should().Be(50);
        settings.VaalMoltenShellRareDistance.Value.Should().Be(50);
        settings.VaalMoltenShellUniqueDistance.Value.Should().Be(50);
    }

    [DataTestMethod]
    [DataRow(89, 100, 90, true)]
    [DataRow(90, 100, 90, false)]
    [DataRow(0, 0, 90, true)]
    [DataRow(-1, 100, 90, false)]
    public void BelowPercent_UsesStrictThreshold(int current, int max, int threshold, bool expected)
        => VaalMoltenShellPolicy.BelowPercent(current, max, threshold).Should().Be(expected);

    [TestMethod]
    [TestCategory("Regression")]
    public void AnyMonsterConditionMet_AcceptsAnyEnabledRarityAtItsThreshold()
    {
        var rules = LazyModeBlockerService.BuildNearbyMonsterRestrictionSettings(0, 30, 2, 40, 1, 50, 1, 50);
        VaalMoltenShellPolicy.AnyMonsterConditionMet(rules, new NearbyMonsterCounts(10, 1, 0, 0)).Should().BeFalse();
        VaalMoltenShellPolicy.AnyMonsterConditionMet(rules, new NearbyMonsterCounts(0, 2, 0, 0)).Should().BeTrue();
        VaalMoltenShellPolicy.AnyMonsterConditionMet(rules, new NearbyMonsterCounts(0, 0, 1, 0)).Should().BeTrue();
        VaalMoltenShellPolicy.AnyMonsterConditionMet(rules, new NearbyMonsterCounts(0, 0, 0, 1)).Should().BeTrue();
        VaalMoltenShellPolicy.AnyMonsterConditionMet(rules, new NearbyMonsterCounts(0, 0, 0, 0)).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ContingencyPlan_UsesEnabledMonsterRulesAsAlternatives()
    {
        var settings = new ClickItSettings();
        settings.ContingencyPlanEnabled.Value.Should().BeFalse();
        settings.ContingencyPlanMagicEnabled.Value.Should().BeFalse();
        settings.ContingencyPlanRareEnabled.Value.Should().BeTrue();
        settings.ContingencyPlanUniqueEnabled.Value.Should().BeTrue();
        settings.ContingencyPlanMagicDistance.Value.Should().Be(90);
        settings.ContingencyPlanRareDistance.Value.Should().Be(90);
        settings.ContingencyPlanUniqueDistance.Value.Should().Be(90);
        settings.ContingencyPlanMagicEnabled.Value = true;
        settings.ContingencyPlanMagicCount.Value = 2;
        settings.ContingencyPlanMagicDistance.Value = 30;
        settings.ContingencyPlanRareDistance.Value = 40;
        settings.ContingencyPlanUniqueDistance.Value = 50;
        var rules = ContingencyPlanAutomationService.BuildMonsterRules(settings);
        var monsters = new[]
        {
            new NearbyMonsterCandidate(true, EntityType.Monster, 20f, MonsterRarity.Magic, true, true),
            new NearbyMonsterCandidate(true, EntityType.Monster, 31f, MonsterRarity.Magic, true, true),
            new NearbyMonsterCandidate(true, EntityType.Monster, 41f, MonsterRarity.Rare, true, true),
            new NearbyMonsterCandidate(true, EntityType.Monster, 50f, MonsterRarity.Unique, true, true)
        };
        var counts = LazyModeBlockerService.CountNearbyMonsters(monsters, rules);
        VaalMoltenShellPolicy.AnyMonsterConditionMet(rules, counts).Should().BeTrue();
        settings.ContingencyPlanUniqueEnabled.Value = false;
        rules = ContingencyPlanAutomationService.BuildMonsterRules(settings);
        VaalMoltenShellPolicy.AnyMonsterConditionMet(rules, LazyModeBlockerService.CountNearbyMonsters(monsters, rules)).Should().BeFalse();
        settings.ContingencyPlanMagicEnabled.Value = false;
        settings.ContingencyPlanRareEnabled.Value = false;
        ContingencyPlanAutomationService.BuildMonsterRules(settings).HasEnabledRestrictions.Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ContingencyPlan_BuffMustBeAbsentAndReadable()
    {
        ContingencyPlanAutomationService.IsBuffAbsent([]).Should().BeTrue();
        ContingencyPlanAutomationService.IsBuffAbsent(["other_buff", "CONTINGENCY_PLAN"]).Should().BeFalse();
        ContingencyPlanAutomationService.IsBuffAbsent(["other_buff"]).Should().BeTrue();
        ContingencyPlanAutomationService.IsBuffAbsent([null]).Should().BeFalse();
        ContingencyPlanAutomationService.IsBuffAbsent(["  "]).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Settings")]
    public void WhispersHasIndependentDefaultsAndPersistsItsMonsterConditions()
    {
        var settings = new ClickItSettings();
        var whispers = settings.WhispersOfTheDamned;
        whispers.Enabled.Value.Should().BeFalse();
        whispers.OnlyUnaffectedMonsters.Value.Should().BeFalse();
        (whispers.Magic.Enabled.Value, whispers.Magic.Count.Value, whispers.Magic.Distance.Value).Should().Be((false, 3, 70));
        (whispers.Rare.Enabled.Value, whispers.Rare.Count.Value, whispers.Rare.Distance.Value).Should().Be((true, 3, 70));
        (whispers.Unique.Enabled.Value, whispers.Unique.Count.Value, whispers.Unique.Distance.Value).Should().Be((true, 1, 70));
        whispers.Enabled.Value = true;
        whispers.OnlyUnaffectedMonsters.Value = true;
        whispers.Magic.Enabled.Value = true;
        whispers.Rare.Distance.Value = 65;

        var restored = JsonConvert.DeserializeObject<ClickItSettings>(JsonConvert.SerializeObject(settings))!;
        restored.WhispersOfTheDamned.Enabled.Value.Should().BeTrue();
        restored.WhispersOfTheDamned.OnlyUnaffectedMonsters.Value.Should().BeTrue();
        restored.ContingencyPlanEnabled.Value.Should().BeFalse();
        var rules = ContingencyPlanAutomationService.BuildMonsterRules(restored, whispers: true);
        (rules.MagicThreshold, rules.MagicDistance).Should().Be((3, 70));
        (rules.RareThreshold, rules.RareDistance).Should().Be((3, 65));
        (rules.UniqueThreshold, rules.UniqueDistance).Should().Be((1, 70));
    }

    [DataTestMethod]
    [DataRow(69f, true, true, true)]
    [DataRow(70f, true, true, true)]
    [DataRow(70.1f, true, true, false)]
    [DataRow(60f, false, true, false)]
    [DataRow(60f, true, false, false)]
    [TestCategory("Regression")]
    public void WhispersCountsALivingHostileUniqueAtOrInsideItsRangeInACrowd(float distance, bool alive, bool hostile, bool expected)
    {
        var rules = ContingencyPlanAutomationService.BuildMonsterRules(new ClickItSettings(), whispers: true);
        var normal = new NearbyMonsterCandidate(true, EntityType.Monster, 20f, MonsterRarity.White, true, true);
        var unique = new NearbyMonsterCandidate(true, EntityType.Monster, distance, MonsterRarity.Unique, alive, hostile);
        var counts = LazyModeBlockerService.CountNearbyMonsters(Enumerable.Repeat(normal, 512).Append(unique), rules);

        counts.Unique.Should().Be(expected ? 1 : 0);
        VaalMoltenShellPolicy.AnyMonsterConditionMet(rules, counts).Should().Be(expected);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void OnlyWhispersWithTheLiveToggleEnabledReadsTargetBuffs()
    {
        var settings = new ClickItSettings();
        ContingencyPlanAutomationService.GetMonsterFilter(settings, whispers: true).Should().BeNull();

        settings.WhispersOfTheDamned.OnlyUnaffectedMonsters.Value = true;
        ContingencyPlanAutomationService.GetMonsterFilter(settings, whispers: true).Should().NotBeNull();
        ContingencyPlanAutomationService.GetMonsterFilter(settings, whispers: false).Should().BeNull();

        settings.WhispersOfTheDamned.OnlyUnaffectedMonsters.Value = false;
        ContingencyPlanAutomationService.GetMonsterFilter(settings, whispers: true).Should().BeNull();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("shadow_dark_whispers", false)]
    [DataRow("SHADOW_DARK_WHISPERS", false)]
    [DataRow("contingency_plan", true)]
    [DataRow(null, false)]
    public void WhispersFilterRequiresReadableBuffNamesAndRejectsAffectedMonsters(string? name, bool unaffected)
        => ContingencyPlanAutomationService.IsBuffAbsent([name], whispers: true).Should().Be(unaffected);

    [TestMethod]
    [TestCategory("Regression")]
    public void ContingencyPlan_BuffNamesUseEnumerableContractForCustomReadOnlyLists()
    {
        IEnumerable<string?> names = new EnumeratorOnlyReadOnlyList<string?>("other", "contingency_plan");
        ContingencyPlanAutomationService.IsBuffAbsent(names).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ContingencyPlan_BuffEnumerationStopsAndDisposesAfterFirstBlockingName()
    {
        int reads = 0;
        bool disposed = false;
        IEnumerable<string?> Names()
        {
            try
            {
                reads++;
                yield return "other_buff";
                reads++;
                yield return "contingency_plan";
                reads++;
                yield return "must_not_be_read";
            }
            finally { disposed = true; }
        }

        ContingencyPlanAutomationService.IsBuffAbsent(Names()).Should().BeFalse();
        reads.Should().Be(2);
        disposed.Should().BeTrue();
    }

    [DataTestMethod]
    [TestCategory("Boundary")]
    [DataRow(false, 1000L, 6000L, true)]
    [DataRow(false, 1000L, 6001L, false)]
    [DataRow(true, 1000L, 1500L, false)]
    [DataRow(false, 0L, 1000L, false)]
    [DataRow(false, 1000L, 999L, false)]
    public void ContingencyPlan_RetainsDiagnosticBrieflyOnlyAfterFocusLoss(bool focused, long previous, long now, bool expected)
        => ContingencyPlanAutomationService.ShouldRetainFocusedDiagnostic(focused, previous, now).Should().Be(expected);

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(true, true, true, true, false)]
    [DataRow(false, true, true, true, true)]
    [DataRow(true, true, false, true, true)]
    [DataRow(true, true, true, false, true)]
    [DataRow(true, true, true, null, true)]
    public void MonsterSkill_RuntimeFlagsRespectWhispersSkillState(bool whispers, bool usingSkill, bool? allowed, bool? usable, bool blocked)
        => ContingencyPlanAutomationService.RuntimeFlagsBlockCast(whispers, usingSkill, allowed, usable).Should().Be(blocked);

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(true, "whispers_of_the_damned", 3000L, 800d, true)]
    [DataRow(true, null, 3000L, 800d, true)]
    [DataRow(true, "other_skill", 3000L, 800d, false)]
    [DataRow(false, null, 1200L, 2000d, true)]
    [DataRow(false, null, 2000L, 2000d, false)]
    public void Whispers_WaitsForCurrentCastOrHostCastTime(bool usingAbility, string? skill, long elapsed, double castTime, bool pending)
        => ContingencyPlanAutomationService.WhispersCastPending(usingAbility, skill, elapsed, castTime).Should().Be(pending);

    [TestMethod]
    [TestCategory("Regression")]
    public void ContingencyPlan_DisabledStateIsReportedByItsService()
    {
        var settings = new ClickItSettings();
        var controller = (GameController)RuntimeHelpers.GetUninitializedObject(typeof(GameController));
        var service = new ContingencyPlanAutomationService(settings, controller, new InputHandler(settings));
        service.Update();
        var snapshot = service.GetDebugSnapshot();
        snapshot.ServiceAvailable.Should().BeTrue();
        snapshot.IsContingencyPlan.Should().BeTrue();
        snapshot.Status.Should().Be("Disabled");
    }
}
