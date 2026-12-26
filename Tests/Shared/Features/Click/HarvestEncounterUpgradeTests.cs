namespace ClickIt.Tests.Features.Click;

[TestClass]
public class HarvestEncounterUpgradeTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void DescribeAndTargets_PreservesEmptyAndStableCaseInsensitiveOrder()
    {
        var describe = typeof(HarvestEncounterUpgrade).GetMethod("DescribeAndTargets", BindingFlags.Static | BindingFlags.NonPublic)!;
        string Invoke(IReadOnlyCollection<string>? targets) => (string)describe.Invoke(null, [targets])!;

        Invoke(null).Should().Be("none");
        Invoke(Array.Empty<string>()).Should().Be("none");
        Invoke(new[] { "zeta", "beta", "ALPHA", "alpha" }).Should().Be("ALPHA, alpha, beta, zeta");
        Invoke(new EnumeratorOnlyReadOnlyList<string>("zeta", "ALPHA", "alpha"))
            .Should().Be("ALPHA, alpha, zeta");
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("Spawns 4 additional Rare Tier 3 Sacred Fauna\nSacred Fauna drop 121% increased Quantity of Lifeforce", true)]
    [DataRow("Spawns 3 additional Rare Tier 3 Sacred Fauna\nSacred Fauna drop 121% increased Quantity of Lifeforce", false)]
    [DataRow("Spawns 4 additional Rare Tier 3 Sacred Fauna", false)]
    public void MatchesTarget_RequiresRareFaunaAndAnEnabledOrTarget(string modifiers, bool expected)
    {
        HashSet<string> andTargets = ["fauna"];
        HarvestEncounterUpgrade.MatchesTarget(modifiers, true, 1, true, 2, duplicated: true,
            lifeforce: true, minLifeforce: 100, additionalRareTier3SacredFauna: true,
            minAdditionalRareTier3SacredFauna: 4, andTargets: andTargets).Should().Be(expected);
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("Tier 3 Sacred Fauna drop 2 additional Stacked Decks\nSacred Fauna drop 100% increased Quantity of Lifeforce\nItems dropped by Sacred Fauna are Duplicated", true)]
    [DataRow("Tier 3 Sacred Fauna drop 2 additional Stacked Decks\nItems dropped by Sacred Fauna are Duplicated", false)]
    [DataRow("Tier 3 Sacred Fauna drop 2 additional Stacked Decks\nSacred Fauna drop 100% increased Quantity of Lifeforce", false)]
    public void MatchesTarget_RequiresAllAndTargetsAndOneOrTarget(string text, bool expected)
    {
        HashSet<string> andTargets = ["decks", "lifeforce"];
        HarvestEncounterUpgrade.MatchesTarget(text, true, 2, false, 1, duplicated: true,
            lifeforce: true, minLifeforce: 100, andTargets: andTargets).Should().Be(expected);
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void MatchesTarget_AllAndTargetsNeedNoOrMatch()
    {
        HashSet<string> andTargets = ["decks"];
        HarvestEncounterUpgrade.MatchesTarget("Tier 3 Sacred Fauna drop 2 additional Stacked Decks",
            true, 2, false, 1, andTargets: andTargets).Should().BeTrue();
    }

    [DataTestMethod]
    [TestCategory("Settings")]
    [DataRow(false, false, false)]
    [DataRow(false, true, false)]
    [DataRow(true, false, false)]
    [DataRow(true, true, true)]
    public void RerollRequiresBothHarvestClickingAndTheRerollToggle(bool clickHarvest, bool reroll, bool expected)
    {
        var settings = new ClickItSettings();
        settings.ClickHarvest.Value = clickHarvest;
        settings.HarvestRerollTargetMods.Value = reroll;
        settings.HarvestIdentifyScourAlchMagic.Value = true;
        settings.HarvestAlchNormal.Value = true;

        HarvestEncounterUpgrade.IsRerollEnabled(settings).Should().Be(expected);
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("Other modifier\nTier 3 Sacred Fauna drop 2 additional Stacked Decks", true, 2, false, 2, true)]
    [DataRow("Tier 3 Sacred Fauna drop 1 additional Stacked Decks", true, 2, true, 2, false)]
    [DataRow("Other modifier\nTier 3 Sacred Fauna drop 3 additional Threads", false, 2, true, 2, true)]
    [DataRow("Tier 3 Sacred Fauna drop 3 additional Threads\nOther modifier", false, 2, true, 2, true)]
    [DataRow("Tier 3 Sacred Fauna drop 3 additional Stacked Decks\nTier 3 Sacred Fauna drop an additional Unique Item", true, 3, false, 1, true)]
    [DataRow("Tier 3 Sacred Fauna drop 1 additional Stacked Deck\nTier 3 Sacred Fauna drop 2 additional Threads", true, 3, true, 2, true)]
    [DataRow("Tier 3 Sacred Fauna drop 4 additional Threads", true, 1, false, 1, false)]
    [DataRow("Tier 3 Sacred Fauna drop 4 additional Stacked Decks", false, 2, false, 1, true)]
    [DataRow("Tier 3 Sacred Fauna drop 3 additional Stacked Decks", true, 100, false, 1, true)]
    [DataRow("Tier 3 Sacred Fauna drop 3 additional Threads", false, 1, true, 100, true)]
    [DataRow("Tier 3 Sacred Fauna drop an additional Stacked Deck", true, 1, false, 1, true)]
    [DataRow("Tier 3 Sacred Fauna drop an additional Stacked Deck", true, 2, false, 1, false)]
    [DataRow("Tier 3 Sacred Fauna drop an additional Thread", false, 1, true, 1, true)]
    [DataRow("Tier 3 Sacred Fauna drop an additional Thread", false, 1, true, 2, false)]
    public void RerollTarget_ChecksEveryModifierAndEnabledMinimum(string text, bool decks, int minDecks, bool threads, int minThreads, bool expected)
        => HarvestEncounterUpgrade.MatchesTarget(text, decks, minDecks, threads, minThreads).Should().Be(expected);

    [TestMethod]
    [TestCategory("Regression")]
    public void RerollTargets_CurrencyAndUniqueRespectSelectionsAndMinimums()
    {
        const string currency = "Tier 3 Sacred Fauna drop 3 additional Currency Items";
        const string unique = "Tier 3 Sacred Fauna drop an additional Unique Item";
        HarvestEncounterUpgrade.MatchesTarget(currency, false, 1, false, 2, true, 3, false).Should().BeTrue();
        HarvestEncounterUpgrade.MatchesTarget(currency, false, 1, false, 2, true, 4, false).Should().BeFalse();
        HarvestEncounterUpgrade.MatchesTarget(currency, false, 1, false, 2, false, 1, true).Should().BeFalse();
        HarvestEncounterUpgrade.MatchesTarget(unique, false, 1, false, 2, false, 1, true).Should().BeTrue();
        HarvestEncounterUpgrade.MatchesTarget("Tier 3 Sacred Fauna drop 1 additional Unique Items", false, 1, false, 2, false, 1, true).Should().BeTrue();
        HarvestEncounterUpgrade.MatchesTarget(unique, false, 1, false, 2, true, 1, false).Should().BeFalse();
        HarvestEncounterUpgrade.MatchesTarget("Tier 3 Sacred Fauna drop 3 additional Threads", false, 1, true, 3).Should().BeTrue();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("Items dropped by Sacred Fauna are Duplicated", true, true)]
    [DataRow("Other modifier\nitems dropped by sacred fauna are duplicated\nAnother modifier", true, true)]
    [DataRow("Items dropped by Sacred Fauna are Duplicated", false, false)]
    [DataRow("Some Items dropped by Sacred Fauna are Duplicated", true, false)]
    public void RerollTarget_DuplicatedItemsRespectsToggleAndChecksEveryLine(string text, bool enabled, bool expected)
        => HarvestEncounterUpgrade.MatchesTarget(text, false, 1, false, 2, false, 4, false, enabled).Should().Be(expected);

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("Tier 3 Sacred Fauna drop 1 additional Unique Item")]
    [DataRow("Tier 3 Sacred Fauna drop 1 additional Unique Items")]
    [DataRow("Tier 3 Sacred Fauna drop an additional Unique Item")]
    public void RerollTarget_UniqueItemAcceptsEachGameWording(string text)
    {
        HarvestEncounterUpgrade.MatchesTarget(text, false, 1, false, 2, false, 4, true).Should().BeTrue();
        HarvestEncounterUpgrade.MatchesTarget(text, true, 1, false, 2, false, 4, false).Should().BeFalse();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("Sacred Fauna drop 74% increased Quantity of Lifeforce", 75, true, false)]
    [DataRow("Other modifier\nSacred Fauna drop 75% increased Quantity of Lifeforce\nOther modifier", 75, true, true)]
    [DataRow("Sacred Fauna drop 50% increased Quantity of Lifeforce", 50, true, true)]
    [DataRow("Sacred Fauna drop 100% increased Quantity of Lifeforce", 100, true, true)]
    [DataRow("Sacred Fauna drop 141% increased Quantity of Lifeforce", 100, true, true)]
    [DataRow("Sacred Fauna drop 119% increased Quantity of Lifeforce", 120, true, false)]
    [DataRow("Sacred Fauna drop 120% increased Quantity of Lifeforce", 120, true, true)]
    [DataRow("Sacred Fauna drop 149% increased Quantity of Lifeforce", 150, true, false)]
    [DataRow("Sacred Fauna drop 150% increased Quantity of Lifeforce", 150, true, true)]
    [DataRow("Sacred Fauna drop 100% increased Quantity of Lifeforce", 75, false, false)]
    public void RerollTarget_LifeforceQuantityRespectsMinimum(string text, int minimum, bool enabled, bool expected)
        => HarvestEncounterUpgrade.MatchesTarget(text, false, 1, false, 2, false, 4, false, false, enabled, minimum).Should().Be(expected);

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("Spawns 2 additional Rare Tier 3 Sacred Fauna", 2, true, true)]
    [DataRow("Spawns 4 additional Rare Tier 3 Sacred Fauna", 6, true, false)]
    [DataRow("Spawns 6 additional Rare Tier 3 Sacred Fauna", 6, true, true)]
    [DataRow("Spawns 6 additional Rare Tier 3 Sacred Fauna", 1, true, true)]
    [DataRow("Spawns 6 additional Rare Tier 3 Sacred Fauna", 2, false, false)]
    [DataRow("Spawns 6 additional Sacred Fauna", 2, true, false)]
    public void RerollTarget_AdditionalRareTier3SacredFaunaRespectsSelectionAndMinimum(
        string text,
        int minimum,
        bool enabled,
        bool expected)
        => HarvestEncounterUpgrade.MatchesTarget(
            text,
            decks: false,
            minDecks: 1,
            threads: false,
            minThreads: 1,
            additionalRareTier3SacredFauna: enabled,
            minAdditionalRareTier3SacredFauna: minimum).Should().Be(expected);

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("Sacred Fauna have 50% increased chance to be Rare", 50, true, true)]
    [DataRow("Other modifier\nSacred Fauna have 149% increased chance to be Rare", 150, true, false)]
    [DataRow("Sacred Fauna have 150% increased chance to be Rare", 150, true, true)]
    [DataRow("Sacred Fauna have 150% increased chance to be Rare", 50, false, false)]
    [DataRow("Monsters have 150% increased chance to be Rare", 50, true, false)]
    public void RerollTarget_RareFaunaChanceRespectsSelectionAndMinimum(
        string text,
        int minimum,
        bool enabled,
        bool expected)
        => HarvestEncounterUpgrade.MatchesTarget(
            text,
            decks: false,
            minDecks: 1,
            threads: false,
            minThreads: 1,
            rareFaunaChance: enabled,
            minRareFaunaChance: minimum).Should().Be(expected);

    [TestMethod]
    [TestCategory("Regression")]
    public void RerollTargets_NewFaunaModifiersUseOrMatching()
    {
        const string text = "Spawns 2 additional Rare Tier 3 Sacred Fauna\nSacred Fauna have 150% increased chance to be Rare";

        HarvestEncounterUpgrade.MatchesTarget(
            text,
            decks: false,
            minDecks: 1,
            threads: false,
            minThreads: 1,
            additionalRareTier3SacredFauna: true,
            minAdditionalRareTier3SacredFauna: 6,
            rareFaunaChance: true,
            minRareFaunaChance: 150).Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Settings")]
    public void HarvestReroll_DefaultsMatchRequestedTargets()
    {
        var settings = new ClickItSettings();
        settings.HarvestBossSeeds.Value.Should().BeTrue();
        settings.HarvestRerollTargetMods.Value.Should().BeFalse();
        settings.HarvestRerollMethod.Value.Should().Be(1);
        settings.HarvestRerollAndTargets.Should().BeEmpty();
        settings.HarvestTargetStackedDecks.Value.Should().BeTrue();
        settings.HarvestMinStackedDecks.Value.Should().Be(1);
        settings.HarvestTargetThreads.Value.Should().BeTrue();
        settings.HarvestMinThreads.Value.Should().Be(1);
        settings.HarvestTargetCurrencyItems.Value.Should().BeFalse();
        settings.HarvestMinCurrencyItems.Value.Should().Be(4);
        settings.HarvestTargetUniqueItems.Value.Should().BeFalse();
        settings.HarvestTargetDuplicatedItems.Value.Should().BeTrue();
        settings.HarvestTargetLifeforceQuantity.Value.Should().BeTrue();
        settings.HarvestMinLifeforceQuantity.Value.Should().Be(100);
        settings.HarvestTargetAdditionalRareTier3SacredFauna.Value.Should().BeFalse();
        settings.HarvestMinAdditionalRareTier3SacredFauna.Value.Should().Be(4);
        settings.HarvestTargetRareFaunaChance.Value.Should().BeFalse();
        settings.HarvestMinRareFaunaChance.Value.Should().Be(100);
    }

    [TestMethod]
    [TestCategory("Settings")]
    public void ResetHarvestTargets_RestoresTableDefaultsWithoutChangingRerollControls()
    {
        var settings = new ClickItSettings();
        var defaults = new ClickItSettings();
        settings.HarvestRerollTargetMods.Value = true;
        settings.HarvestRerollMethod.Value = 0;
        settings.HarvestRerollAndTargets.Add("decks");
        settings.HarvestTargetStackedDecks.Value = false;
        settings.HarvestTargetThreads.Value = false;
        settings.HarvestTargetCurrencyItems.Value = true;
        settings.HarvestTargetUniqueItems.Value = true;
        settings.HarvestTargetDuplicatedItems.Value = false;
        settings.HarvestTargetAdditionalRareTier3SacredFauna.Value = true;
        settings.HarvestTargetLifeforceQuantity.Value = false;
        settings.HarvestTargetRareFaunaChance.Value = true;
        settings.HarvestMinStackedDecks.Value = 3;
        settings.HarvestMinThreads.Value = 3;
        settings.HarvestMinCurrencyItems.Value = 1;
        settings.HarvestMinAdditionalRareTier3SacredFauna.Value = 2;
        settings.HarvestMinLifeforceQuantity.Value = 50;
        settings.HarvestMinRareFaunaChance.Value = 50;

        SettingsDefaultsService.ResetHarvestTargetDefaults(settings);

        settings.HarvestRerollAndTargets.Should().BeEquivalentTo(defaults.HarvestRerollAndTargets);
        settings.HarvestTargetStackedDecks.Value.Should().Be(defaults.HarvestTargetStackedDecks.Value);
        settings.HarvestTargetThreads.Value.Should().Be(defaults.HarvestTargetThreads.Value);
        settings.HarvestTargetCurrencyItems.Value.Should().Be(defaults.HarvestTargetCurrencyItems.Value);
        settings.HarvestTargetUniqueItems.Value.Should().Be(defaults.HarvestTargetUniqueItems.Value);
        settings.HarvestTargetDuplicatedItems.Value.Should().Be(defaults.HarvestTargetDuplicatedItems.Value);
        settings.HarvestTargetAdditionalRareTier3SacredFauna.Value.Should().Be(defaults.HarvestTargetAdditionalRareTier3SacredFauna.Value);
        settings.HarvestTargetLifeforceQuantity.Value.Should().Be(defaults.HarvestTargetLifeforceQuantity.Value);
        settings.HarvestTargetRareFaunaChance.Value.Should().Be(defaults.HarvestTargetRareFaunaChance.Value);
        settings.HarvestMinStackedDecks.Value.Should().Be(defaults.HarvestMinStackedDecks.Value);
        settings.HarvestMinThreads.Value.Should().Be(defaults.HarvestMinThreads.Value);
        settings.HarvestMinCurrencyItems.Value.Should().Be(defaults.HarvestMinCurrencyItems.Value);
        settings.HarvestMinAdditionalRareTier3SacredFauna.Value.Should().Be(defaults.HarvestMinAdditionalRareTier3SacredFauna.Value);
        settings.HarvestMinLifeforceQuantity.Value.Should().Be(defaults.HarvestMinLifeforceQuantity.Value);
        settings.HarvestMinRareFaunaChance.Value.Should().Be(defaults.HarvestMinRareFaunaChance.Value);
        settings.HarvestRerollTargetMods.Value.Should().BeTrue();
        settings.HarvestRerollMethod.Value.Should().Be(0);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ChaosReroll_WaitsForChangedModifiersOrTimeout()
    {
        const long checkAfter = 1080; // Click at 1000ms, first check at 1080ms.
        HarvestEncounterUpgrade.ChaosRerollConfirmed("a", "b", 1080, checkAfter).Should().BeTrue();
        HarvestEncounterUpgrade.ChaosRerollConfirmed("a", "a", 1199, checkAfter).Should().BeFalse();
        HarvestEncounterUpgrade.ChaosRerollConfirmed("a", "a", 1200, checkAfter).Should().BeTrue();
        HarvestEncounterUpgrade.ChaosRerollConfirmed("a", "", 1200, checkAfter).Should().BeFalse();
        HarvestEncounterUpgrade.ChaosRerollConfirmed("a", null, 1200, checkAfter).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void IsPlayerStillAt_RequiresTheCharacterToStandStill()
    {
        NumericsVector2 baseline = new(1500f, 900f);

        // Only very small position noise is tolerated during the final click validation.
        LabelCraftingMovementGuard.IsPlayerStillAt(baseline, baseline).Should().BeTrue();
        LabelCraftingMovementGuard.IsPlayerStillAt(new NumericsVector2(1500.02f, 900.01f), baseline).Should().BeTrue();

        LabelCraftingMovementGuard.IsPlayerStillAt(new NumericsVector2(1500.1f, 900f), baseline).Should().BeFalse();
        LabelCraftingMovementGuard.IsPlayerStillAt(new NumericsVector2(1500.5f, 900f), baseline).Should().BeFalse();
        LabelCraftingMovementGuard.IsPlayerStillAt(new NumericsVector2(1500f, 900.5f), baseline).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void PlayerStationaryGate_RequiresStableSamplesBeforeCrafting()
    {
        NumericsVector2 position = new(1500f, 900f);
        LabelCraftingMovementGuard.PlayerStationaryObservation state = default;

        state = LabelCraftingMovementGuard.ObservePlayerPosition(state, position, 1_000);
        LabelCraftingMovementGuard.IsPlayerStationary(state, 1_000).Should().BeFalse();
        state = LabelCraftingMovementGuard.ObservePlayerPosition(state, position, 1_060);
        LabelCraftingMovementGuard.IsPlayerStationary(state, 1_060).Should().BeFalse();
        state = LabelCraftingMovementGuard.ObservePlayerPosition(state, position, 1_120);
        LabelCraftingMovementGuard.IsPlayerStationary(state, 1_120).Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void PlayerStationaryGate_RestartsWhenMovementOrAStaleSampleIsObserved()
    {
        NumericsVector2 position = new(1500f, 900f);
        LabelCraftingMovementGuard.PlayerStationaryObservation state =
            new(position, 1_000, 1_060);

        state = LabelCraftingMovementGuard.ObservePlayerPosition(state, new NumericsVector2(1500.1f, 900f), 1_080);
        state.Since.Should().Be(1_080);
        LabelCraftingMovementGuard.IsPlayerStationary(state, 1_200).Should().BeTrue();

        state = LabelCraftingMovementGuard.ObservePlayerPosition(state, position, 1_400);
        state.Since.Should().Be(1_400);
        LabelCraftingMovementGuard.IsPlayerStationary(state, 1_400).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void PlayerStationaryGate_ResetsWhenPositionCannotBeRead()
    {
        LabelCraftingMovementGuard.PlayerStationaryObservation state =
            new(new NumericsVector2(1500f, 900f), 1_000, 1_060);

        state = LabelCraftingMovementGuard.ObservePlayerPosition(state, null, 1_080);

        state.Should().Be(default(LabelCraftingMovementGuard.PlayerStationaryObservation));
        LabelCraftingMovementGuard.IsPlayerStationary(state, 2_000).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void IsPlayerStillAt_RejectsUnreadablePositions()
    {
        NumericsVector2 baseline = new(1500f, 900f);

        // An unreadable boundary must never grant a click.
        LabelCraftingMovementGuard.IsPlayerStillAt(null, baseline).Should().BeFalse();
        LabelCraftingMovementGuard.IsPlayerStillAt(baseline, null).Should().BeFalse();
        LabelCraftingMovementGuard.IsPlayerStillAt(null, null).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void Reroll_ChoosesActionFromIdentificationRarityAndTarget()
    {
        HarvestEncounterUpgrade.ChooseRerollStep(MonsterRarity.Magic, false, false, true).Should().Be(HarvestEncounterUpgrade.UpgradeStep.Identify);
        HarvestEncounterUpgrade.ChooseRerollStep(MonsterRarity.Rare, false, true, true).Should().Be(HarvestEncounterUpgrade.UpgradeStep.Identify);
        HarvestEncounterUpgrade.ChooseRerollStep(MonsterRarity.Magic, true, true, true).Should().Be(HarvestEncounterUpgrade.UpgradeStep.Open);
        HarvestEncounterUpgrade.ChooseRerollStep(MonsterRarity.Rare, true, true, true).Should().Be(HarvestEncounterUpgrade.UpgradeStep.Open);
        HarvestEncounterUpgrade.ChooseRerollStep(MonsterRarity.Magic, true, false, true).Should().Be(HarvestEncounterUpgrade.UpgradeStep.Scour);
        HarvestEncounterUpgrade.ChooseRerollStep(MonsterRarity.Rare, true, false, true).Should().Be(HarvestEncounterUpgrade.UpgradeStep.Chaos);
        HarvestEncounterUpgrade.ChooseRerollStep(MonsterRarity.Rare, true, false, false).Should().Be(HarvestEncounterUpgrade.UpgradeStep.Scour);
        HarvestEncounterUpgrade.ChooseRerollStep(MonsterRarity.White, null, false, true).Should().Be(HarvestEncounterUpgrade.UpgradeStep.Alchemy);
        HarvestEncounterUpgrade.ChooseRerollStep(MonsterRarity.Rare, null, false, true).Should().Be(HarvestEncounterUpgrade.UpgradeStep.Wait);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void Reroll_WarnsOnlyForTheCurrentStepCurrency()
    {
        HarvestEncounterUpgrade.GetMissingRerollCurrency(HarvestEncounterUpgrade.UpgradeStep.Identify, false, false, false, false).Should().Be("Scrolls of Wisdom");
        HarvestEncounterUpgrade.GetMissingRerollCurrency(HarvestEncounterUpgrade.UpgradeStep.Scour, false, false, false, false).Should().Be("Orbs of Scouring");
        HarvestEncounterUpgrade.GetMissingRerollCurrency(HarvestEncounterUpgrade.UpgradeStep.Alchemy, false, false, false, false).Should().Be("Orbs of Alchemy");
        HarvestEncounterUpgrade.GetMissingRerollCurrency(HarvestEncounterUpgrade.UpgradeStep.Chaos, false, false, false, false).Should().Be("Chaos Orbs");
        HarvestEncounterUpgrade.GetMissingRerollCurrency(HarvestEncounterUpgrade.UpgradeStep.Identify, true, false, false, false).Should().BeNull();
        HarvestEncounterUpgrade.GetMissingRerollCurrency(HarvestEncounterUpgrade.UpgradeStep.Scour, false, true, false, false).Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void RerollState_ResetsWhenTreeBecomesNormalOutsideExpectedScour()
    {
        HarvestEncounterUpgrade.ShouldResetRerollForRarity(HarvestEncounterUpgrade.UpgradeStep.Chaos, MonsterRarity.White).Should().BeTrue();
        HarvestEncounterUpgrade.ShouldResetRerollForRarity(HarvestEncounterUpgrade.UpgradeStep.Identify, MonsterRarity.White).Should().BeTrue();
        HarvestEncounterUpgrade.ShouldResetRerollForRarity(HarvestEncounterUpgrade.UpgradeStep.Scour, MonsterRarity.White).Should().BeFalse();
        HarvestEncounterUpgrade.ShouldResetRerollForRarity(HarvestEncounterUpgrade.UpgradeStep.Alchemy, MonsterRarity.White).Should().BeFalse();
        HarvestEncounterUpgrade.ShouldResetRerollForRarity(HarvestEncounterUpgrade.UpgradeStep.Chaos, MonsterRarity.Magic).Should().BeTrue();
        HarvestEncounterUpgrade.ShouldResetRerollForRarity(HarvestEncounterUpgrade.UpgradeStep.Chaos, MonsterRarity.Rare).Should().BeFalse();
    }

    [TestMethod]
    public void VisibleWisdomActionTakesPrecedenceOverIdentifiedFlag()
    {
        bool? identified = HarvestEncounterUpgrade.ResolveIdentification(true, hasWisdomButton: true, hasScouringButton: true);
        HarvestEncounterUpgrade.ChooseStep(default, MonsterRarity.Magic, identified, false)
            .Should().Be(HarvestEncounterUpgrade.UpgradeStep.Identify);
        HarvestEncounterUpgrade.ChooseStep(HarvestEncounterUpgrade.UpgradeStep.Identify, MonsterRarity.Magic, identified, false)
            .Should().Be(HarvestEncounterUpgrade.UpgradeStep.Wait);
    }

    [TestMethod]
    public void MagicTree_WaitsForEachCurrencyResultBeforeOpening()
    {
        var identify = HarvestEncounterUpgrade.ChooseStep(default, MonsterRarity.Magic, false, false);
        identify.Should().Be(HarvestEncounterUpgrade.UpgradeStep.Identify);
        HarvestEncounterUpgrade.ChooseStep(identify, MonsterRarity.Magic, false, false)
            .Should().Be(HarvestEncounterUpgrade.UpgradeStep.Wait);

        var scour = HarvestEncounterUpgrade.ChooseStep(identify, MonsterRarity.Magic, true, false);
        scour.Should().Be(HarvestEncounterUpgrade.UpgradeStep.Scour);
        HarvestEncounterUpgrade.ChooseStep(scour, MonsterRarity.Magic, true, false)
            .Should().Be(HarvestEncounterUpgrade.UpgradeStep.Wait);

        var alchemy = HarvestEncounterUpgrade.ChooseStep(scour, MonsterRarity.White, null, false);
        alchemy.Should().Be(HarvestEncounterUpgrade.UpgradeStep.Alchemy);
        HarvestEncounterUpgrade.ChooseStep(alchemy, MonsterRarity.White, null, false)
            .Should().Be(HarvestEncounterUpgrade.UpgradeStep.Wait);
        HarvestEncounterUpgrade.ChooseStep(alchemy, MonsterRarity.Rare, null, false)
            .Should().Be(HarvestEncounterUpgrade.UpgradeStep.Open);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CurrencyChecks_AllowIdentificationBeforeCheckingScourAndAlchemy()
    {
        HarvestEncounterUpgrade.GetMissingUpgradeCurrency(HarvestEncounterUpgrade.UpgradeStep.Identify, false, false, false)
            .Should().Be("Scrolls of Wisdom");
        HarvestEncounterUpgrade.GetMissingUpgradeCurrency(HarvestEncounterUpgrade.UpgradeStep.Identify, true, false, false)
            .Should().BeNull("the tree can be identified before later currency is available");
        HarvestEncounterUpgrade.GetMissingUpgradeCurrency(HarvestEncounterUpgrade.UpgradeStep.Scour, true, false, false)
            .Should().Be("Orbs of Scouring");
        HarvestEncounterUpgrade.GetMissingUpgradeCurrency(HarvestEncounterUpgrade.UpgradeStep.Alchemy, false, false, false)
            .Should().Be("Orbs of Alchemy");
    }

    [TestMethod]
    public void NormalTree_UsesAlchemyOnceAndWaitsForRareBeforeOpening()
    {
        var alchemy = HarvestEncounterUpgrade.ChooseStep(default, MonsterRarity.White, null, false, alchNormal: true);
        alchemy.Should().Be(HarvestEncounterUpgrade.UpgradeStep.Alchemy);
        HarvestEncounterUpgrade.ChooseStep(alchemy, MonsterRarity.White, null, false, alchNormal: true)
            .Should().Be(HarvestEncounterUpgrade.UpgradeStep.Wait);
        HarvestEncounterUpgrade.ChooseStep(alchemy, MonsterRarity.Rare, null, false, alchNormal: true)
            .Should().Be(HarvestEncounterUpgrade.UpgradeStep.Open);
        HarvestEncounterUpgrade.ChooseStep(default, MonsterRarity.Rare, null, false, alchNormal: true)
            .Should().Be(HarvestEncounterUpgrade.UpgradeStep.Open);
    }

    [TestMethod]
    public void AlreadyIdentifiedMagicTree_ScoursWithoutAnotherIdentification()
    {
        HarvestEncounterUpgrade.ChooseStep(default, MonsterRarity.Magic, true, false)
            .Should().Be(HarvestEncounterUpgrade.UpgradeStep.Scour);
        HarvestEncounterUpgrade.ChooseStep(HarvestEncounterUpgrade.UpgradeStep.Identify, MonsterRarity.White, null, false)
            .Should().Be(HarvestEncounterUpgrade.UpgradeStep.Alchemy);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void InitialRarity_ChoosesScourForMagicAndAlchemyForNormal()
    {
        HarvestEncounterUpgrade.ChooseStep(default, MonsterRarity.Magic, null, false).Should().Be(HarvestEncounterUpgrade.UpgradeStep.Scour);
        HarvestEncounterUpgrade.ChooseStep(default, MonsterRarity.Magic, false, false).Should().Be(HarvestEncounterUpgrade.UpgradeStep.Identify);
        HarvestEncounterUpgrade.ChooseStep(default, MonsterRarity.White, null, false, alchNormal: true).Should().Be(HarvestEncounterUpgrade.UpgradeStep.Alchemy);
    }

    [TestMethod]
    public void Identification_WaitsForLabelConfirmationEvenIfWisdomWasConsumed()
    {
        HarvestEncounterUpgrade.ChooseStep(HarvestEncounterUpgrade.UpgradeStep.Identify, MonsterRarity.Magic, null, false)
            .Should().Be(HarvestEncounterUpgrade.UpgradeStep.Wait);
        HarvestEncounterUpgrade.ChooseStep(HarvestEncounterUpgrade.UpgradeStep.Identify, MonsterRarity.Magic, null, true)
            .Should().Be(HarvestEncounterUpgrade.UpgradeStep.Wait);
    }

    [DataTestMethod]
    [DataRow(MonsterRarity.White)]
    [DataRow(MonsterRarity.Rare)]
    [DataRow(MonsterRarity.Unique)]
    public void NonMagicTree_UsesNormalOpenPath(MonsterRarity rarity)
    {
        HarvestEncounterUpgrade.ChooseStep(default, rarity, null, false)
            .Should().Be(HarvestEncounterUpgrade.UpgradeStep.Open);
    }
}
