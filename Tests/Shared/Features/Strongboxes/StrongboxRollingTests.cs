namespace ClickIt.Tests.Features.Strongboxes;

[TestClass]
public sealed class StrongboxRollingTests
{
    [TestMethod]
    public void DefaultsEnableOnlyResearcherAndAbyssalCoffer()
    {
        var settings = new ClickItSettings();

        foreach (var box in ClickItSettings.StrongboxTableEntries)
            settings.GetStrongboxCurrencies(box.Id).Should().Be(box.Id is "researcher" or "abyssal-coffer"
                ? StrongboxCurrency.All : StrongboxCurrency.None, box.Id);
    }

    [TestMethod]
    public void SavedPermissionsKeepSupportedCurrencyAndIgnoreTheFormerVaalFlag()
    {
        var settings = new ClickItSettings();
        const StrongboxCurrency formerVaal = (StrongboxCurrency)8;
        settings.StrongboxCurrencyPermissions["researcher"] = formerVaal;
        settings.StrongboxCurrencyPermissions["ornate"] = StrongboxCurrency.Alchemy | formerVaal | StrongboxCurrency.Regal;

        var restored = JsonConvert.DeserializeObject<ClickItSettings>(JsonConvert.SerializeObject(settings))!;

        restored.GetStrongboxCurrencies("researcher").Should().Be(StrongboxCurrency.None);
        restored.GetStrongboxCurrencies("ornate").Should().Be(StrongboxCurrency.Alchemy | StrongboxCurrency.Regal);
        restored.GetStrongboxCurrencies("abyssal-coffer").Should().Be(StrongboxCurrency.All);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CurrencyOrderIdentifiesThenUpgradesThenCraftsThenOpens()
    {
        StrongboxRolling.Currencies.Select(currency => currency.Kind).Should().Equal(
            StrongboxCurrency.Wisdom, StrongboxCurrency.Alchemy, StrongboxCurrency.Regal, StrongboxCurrency.Exalted,
            StrongboxCurrency.CrypticKey);
        StrongboxRolling.Currencies.Single(currency => currency.Kind == StrongboxCurrency.Regal).Name.Should().Be("Regal Orb");
        (StrongboxRolling.DefaultCurrencies("researcher") & StrongboxCurrency.Regal).Should().Be(StrongboxCurrency.Regal);
        (StrongboxRolling.DefaultCurrencies("abyssal-coffer") & StrongboxCurrency.Regal).Should().Be(StrongboxCurrency.Regal);
        (StrongboxRolling.DefaultCurrencies("ornate") & StrongboxCurrency.Regal).Should().Be(StrongboxCurrency.None);
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(nameof(ClickLabelInteractionService.LabelActionResult.TargetBlocked), false, true)]
    [DataRow(nameof(ClickLabelInteractionService.LabelActionResult.Rejected), false, true)]
    [DataRow(nameof(ClickLabelInteractionService.LabelActionResult.Blocked), true, true)]
    [DataRow(nameof(ClickLabelInteractionService.LabelActionResult.Unavailable), true, true)]
    [DataRow(nameof(ClickLabelInteractionService.LabelActionResult.Unavailable), false, false)]
    [DataRow(nameof(ClickLabelInteractionService.LabelActionResult.NoMatch), true, false)]
    public void KeepsTheKnownCurrencyTargetThroughBlockedOrStaleControls(string result, bool retrying, bool expected)
        => StrongboxRolling.RetainCurrencyTarget(Enum.Parse<ClickLabelInteractionService.LabelActionResult>(result), retrying).Should().Be(expected);

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(nameof(ClickLabelInteractionService.LabelActionResult.Blocked), true, false)]
    [DataRow(nameof(ClickLabelInteractionService.LabelActionResult.Blocked), false, true)]
    [DataRow(nameof(ClickLabelInteractionService.LabelActionResult.TargetBlocked), true, false)]
    [DataRow(nameof(ClickLabelInteractionService.LabelActionResult.TargetBlocked), false, true)]
    public void OnlyApproachesBlockedCurrencyControlsAfterThePreviousClickSettles(string result, bool refreshing, bool expected)
        => StrongboxRolling.CanApproachCurrency(Enum.Parse<ClickLabelInteractionService.LabelActionResult>(result), refreshing).Should().Be(expected);

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(5, 5, 2, true)]
    [DataRow(5, 4, 2, false)]
    [DataRow(5, 5, 3, false)]
    [DataRow(5, -1, 2, false)]
    [DataRow(-1, -1, 2, false)]
    [DataRow(0, 0, 2, false)]
    public void OnlyRepeatsAnUnconfirmedClickWhenBoxAndStockAreUnchanged(int stockBefore, int stockAfter, int modsAfter, bool expected)
    {
        var before = new StrongboxRolling.BoxFacts(MonsterRarity.Magic, true, false, 2, "Magic box");
        StrongboxRolling.CanRepeatCurrency(before, before with { Modifiers = modsAfter }, stockBefore, stockAfter).Should().Be(expected);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void UnconfirmedExaltIsNotRepeatedWithoutAKnownPriorModifierCount()
    {
        var before = new StrongboxRolling.BoxFacts(MonsterRarity.Rare, true, false, null, "Rare box");
        StrongboxRolling.CanRepeatCurrency(before, before, 5, 5, StrongboxCurrency.Exalted).Should().BeFalse();
        before = before with { Modifiers = 0 };
        StrongboxRolling.CanRepeatCurrency(before, before, 5, 5, StrongboxCurrency.Exalted).Should().BeFalse();
        before = before with { Modifiers = 8 };
        StrongboxRolling.CanRepeatCurrency(before, before, 5, 5, StrongboxCurrency.Exalted).Should().BeTrue();
    }

    [DataTestMethod]
    [DataRow("researcher", true, true)]
    [DataRow("abyssal-coffer", true, true)]
    [DataRow("unique-strongbox", true, false)]
    [DataRow("researcher", false, false)]
    public void CurrencyRowsAreLimitedToPoE2NonUniqueBoxes(string id, bool isPoE2, bool expected)
        => StrongboxRolling.CanConfigure(id, isPoE2).Should().Be(expected);

    [DataTestMethod]
    [DataRow("Metadata/Chests/StrongBoxes/ResearchStrongboxHigh", "researcher")]
    [DataRow("Metadata/Chests/Abyss/AbyssStrongboxCurrency", "abyssal-coffer")]
    [DataRow("Metadata/Chests/StrongBoxes/MartialStrongbox", "blacksmith")]
    [DataRow("Metadata/Chests/StrongBoxes/ResearchStrongboxExpedition", null)]
    public void ResolvesCurrencyPermissionsByActualBoxType(string path, string? expected)
        => StrongboxRolling.ResolveType(path, string.Empty).Should().Be(expected);

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(MonsterRarity.Error, false, false, null, StrongboxCurrency.None, StrongboxCurrency.Wisdom)]
    [DataRow(MonsterRarity.Magic, false, false, 2, StrongboxCurrency.None, StrongboxCurrency.Wisdom)]
    [DataRow(MonsterRarity.Rare, false, true, 6, StrongboxCurrency.None, StrongboxCurrency.Wisdom)]
    [DataRow(MonsterRarity.White, null, false, 0, StrongboxCurrency.None, StrongboxCurrency.Wisdom | StrongboxCurrency.Alchemy | StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.White, true, false, 0, StrongboxCurrency.None, StrongboxCurrency.Alchemy | StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Magic, false, false, 2, StrongboxCurrency.Wisdom, StrongboxCurrency.Regal | StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Magic, true, false, 3, StrongboxCurrency.Regal, StrongboxCurrency.Exalted | StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.White, true, false, 4, StrongboxCurrency.Alchemy, StrongboxCurrency.Exalted | StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Rare, true, false, 5, StrongboxCurrency.None, StrongboxCurrency.Exalted | StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Rare, true, false, 6, StrongboxCurrency.None, StrongboxCurrency.Exalted | StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Rare, true, false, 7, StrongboxCurrency.None, StrongboxCurrency.Exalted | StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Rare, true, false, 8, StrongboxCurrency.None, StrongboxCurrency.Exalted | StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Rare, true, false, 9, StrongboxCurrency.None, StrongboxCurrency.Exalted | StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Rare, true, false, 10, StrongboxCurrency.None, StrongboxCurrency.Exalted | StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Rare, true, false, 11, StrongboxCurrency.None, StrongboxCurrency.Exalted | StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Rare, true, false, 20, StrongboxCurrency.None, StrongboxCurrency.Exalted | StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Rare, true, false, null, StrongboxCurrency.None, StrongboxCurrency.Exalted | StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Rare, true, false, 0, StrongboxCurrency.None, StrongboxCurrency.Exalted | StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Rare, null, false, null, StrongboxCurrency.None, StrongboxCurrency.Exalted | StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Rare, true, true, 6, StrongboxCurrency.None, StrongboxCurrency.None)]
    [DataRow(MonsterRarity.Unique, false, false, null, StrongboxCurrency.None, StrongboxCurrency.None)]
    public void EligibleCurrenciesRespectBoxState(MonsterRarity rarity, bool? identified, bool corrupted, int? modifiers,
        StrongboxCurrency confirmed, StrongboxCurrency expected)
        => StrongboxRolling.EligibleCurrencies(new(rarity, identified, corrupted, modifiers), confirmed).Should().Be(expected);

    [TestMethod]
    [TestCategory("Regression")]
    public void IdentifyingARareBoxWithStaleModifiersCanStillLookForExalted()
    {
        var facts = new StrongboxRolling.BoxFacts(MonsterRarity.Rare, null, false, 0, "Large Strongbox");
        var unidentified = facts with { Identified = false, Text = "Large Strongbox\nUnidentified" };
        StrongboxRolling.Acknowledged(StrongboxCurrency.Wisdom, unidentified, facts, elapsedMs: 30).Should().BeTrue();

        StrongboxRolling.EligibleCurrencies(facts, StrongboxCurrency.Wisdom)
            .Should().Be(StrongboxCurrency.Exalted | StrongboxCurrency.CrypticKey);

        foreach (int count in new[] { 4, 5, 6, 8, 9, 10, 11 })
        {
            var updated = StrongboxRolling.EligibleCurrencies(facts with { Modifiers = count }, StrongboxCurrency.Wisdom);
            updated.Should().Be(StrongboxCurrency.Exalted | StrongboxCurrency.CrypticKey);
        }
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(4, 5, true)]
    [DataRow(5, 6, true)]
    [DataRow(8, 9, true)]
    [DataRow(9, 10, true)]
    [DataRow(9, 9, false)]
    [DataRow(4, 4, false)]
    [DataRow(null, null, false)]
    [DataRow(null, 4, true)]
    [DataRow(4, null, false)]
    public void ExaltedRequiresAnAddedAffixOrARefreshedLabelWithReadableModifiers(int? modsBefore, int? modsAfter, bool expected)
        => StrongboxRolling.Acknowledged(StrongboxCurrency.Exalted, new(MonsterRarity.Rare, true, false, modsBefore, "Old mods"),
            new(MonsterRarity.Rare, true, false, modsAfter, "Changed text"), elapsedMs: 30).Should().Be(expected);

    [TestMethod]
    [TestCategory("Regression")]
    public void ExaltedWithoutPriorCountNeedsBothRefreshedLabelAndReadableModifiers()
    {
        var before = new StrongboxRolling.BoxFacts(MonsterRarity.Rare, true, false, null, "Old mods");
        StrongboxRolling.Acknowledged(StrongboxCurrency.Exalted, before, before with { Modifiers = 7 }, 500).Should().BeFalse();
        StrongboxRolling.Acknowledged(StrongboxCurrency.Exalted, before, before with { Text = "Changed text" }, 500).Should().BeFalse();
        StrongboxRolling.Acknowledged(StrongboxCurrency.Exalted, before, before with { Modifiers = 7, Text = "Changed text" }, 30).Should().BeTrue();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(StrongboxCurrency.Wisdom)]
    [DataRow(StrongboxCurrency.CrypticKey)]
    public void OneShotCurrencyWaitsForAReadableChange(StrongboxCurrency currency)
    {
        var before = new StrongboxRolling.BoxFacts(MonsterRarity.Rare, null, false, 6, "Old label");
        StrongboxRolling.Acknowledged(currency, before, before, elapsedMs: 300).Should().BeFalse();
        StrongboxRolling.Acknowledged(currency, before, before with { Text = null }, elapsedMs: 300).Should().BeFalse();
        StrongboxRolling.Acknowledged(currency, before, before with { Text = "New label" }, elapsedMs: 30).Should().BeTrue();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("Old label", 199, false)]
    [DataRow("Old label", 200, true)]
    [DataRow("New label", 1, true)]
    [DataRow(null, 1, true)]
    public void ComponentChangeCanConfirmWhenTheTextDoesNotRefresh(string? text, int elapsedMs, bool expected)
    {
        var before = new StrongboxRolling.BoxFacts(MonsterRarity.Rare, true, false, 4, "Old label");
        StrongboxRolling.Acknowledged(StrongboxCurrency.Exalted, before, before with { Modifiers = 5, Text = text }, elapsedMs)
            .Should().Be(expected);
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(StrongboxCurrency.Alchemy, MonsterRarity.White, 0, 0, false, StrongboxCurrency.None)]
    [DataRow(StrongboxCurrency.Alchemy, MonsterRarity.Rare, 0, 0, false, StrongboxCurrency.None)]
    [DataRow(StrongboxCurrency.Alchemy, MonsterRarity.White, 0, 5, true, StrongboxCurrency.Exalted)]
    [DataRow(StrongboxCurrency.Alchemy, MonsterRarity.White, 0, 6, true, StrongboxCurrency.Exalted)]
    [DataRow(StrongboxCurrency.Alchemy, MonsterRarity.White, 0, 10, true, StrongboxCurrency.Exalted)]
    [DataRow(StrongboxCurrency.Regal, MonsterRarity.Magic, 2, 2, false, StrongboxCurrency.None)]
    [DataRow(StrongboxCurrency.Regal, MonsterRarity.Rare, 2, 2, false, StrongboxCurrency.None)]
    [DataRow(StrongboxCurrency.Regal, MonsterRarity.Magic, 2, 3, true, StrongboxCurrency.Exalted)]
    [DataRow(StrongboxCurrency.Regal, MonsterRarity.Rare, null, 3, true, StrongboxCurrency.Exalted)]
    [DataRow(StrongboxCurrency.Regal, MonsterRarity.Rare, null, null, false, StrongboxCurrency.None)]
    public void UpgradeWaitsForFreshModifiersBeforeContinuing(StrongboxCurrency currency, MonsterRarity rarity,
        int? modsBefore, int? modsAfter, bool expectedAcknowledged, StrongboxCurrency nextCurrency)
    {
        var facts = new StrongboxRolling.BoxFacts(rarity, null, false, modsAfter);
        var before = new StrongboxRolling.BoxFacts(currency == StrongboxCurrency.Alchemy ? MonsterRarity.White : MonsterRarity.Magic,
            null, false, modsBefore);
        bool acknowledged = StrongboxRolling.Acknowledged(currency, before, facts, elapsedMs: 30);
        acknowledged.Should().Be(expectedAcknowledged);
        if (acknowledged)
            StrongboxRolling.EligibleCurrencies(facts, currency).Should().Be(nextCurrency | StrongboxCurrency.CrypticKey);
    }
}
