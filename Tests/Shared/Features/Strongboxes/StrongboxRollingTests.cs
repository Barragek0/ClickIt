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
    public void ExplicitPermissionsRoundTripIndependentlyOfDefaults()
    {
        var settings = new ClickItSettings();
        settings.StrongboxCurrencyPermissions["researcher"] = StrongboxCurrency.None;
        settings.StrongboxCurrencyPermissions["ornate"] = StrongboxCurrency.Alchemy | StrongboxCurrency.Vaal | StrongboxCurrency.Regal;

        var restored = JsonConvert.DeserializeObject<ClickItSettings>(JsonConvert.SerializeObject(settings))!;

        restored.GetStrongboxCurrencies("researcher").Should().Be(StrongboxCurrency.None);
        restored.GetStrongboxCurrencies("ornate").Should().Be(StrongboxCurrency.Alchemy | StrongboxCurrency.Vaal | StrongboxCurrency.Regal);
        restored.GetStrongboxCurrencies("abyssal-coffer").Should().Be(StrongboxCurrency.All);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CurrencyOrderIdentifiesThenUpgradesThenCraftsThenOpens()
    {
        StrongboxRolling.Currencies.Select(currency => currency.Kind).Should().Equal(
            StrongboxCurrency.Wisdom, StrongboxCurrency.Alchemy, StrongboxCurrency.Regal, StrongboxCurrency.Exalted,
            StrongboxCurrency.Vaal, StrongboxCurrency.CrypticKey);
        StrongboxRolling.Currencies.Single(currency => currency.Kind == StrongboxCurrency.Regal).Name.Should().Be("Regal Orb");
        (StrongboxRolling.DefaultCurrencies("researcher") & StrongboxCurrency.Regal).Should().Be(StrongboxCurrency.Regal);
        (StrongboxRolling.DefaultCurrencies("abyssal-coffer") & StrongboxCurrency.Regal).Should().Be(StrongboxCurrency.Regal);
        (StrongboxRolling.DefaultCurrencies("ornate") & StrongboxCurrency.Regal).Should().Be(StrongboxCurrency.None);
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
    [DataRow(MonsterRarity.Rare, true, false, 6, StrongboxCurrency.None, StrongboxCurrency.Vaal | StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Rare, true, false, 7, StrongboxCurrency.None, StrongboxCurrency.Vaal | StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Rare, true, false, null, StrongboxCurrency.None, StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Rare, true, false, 0, StrongboxCurrency.None, StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Rare, true, true, 6, StrongboxCurrency.None, StrongboxCurrency.None)]
    [DataRow(MonsterRarity.Rare, true, true, 6, StrongboxCurrency.Vaal, StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Unique, false, false, null, StrongboxCurrency.None, StrongboxCurrency.None)]
    public void EligibleCurrenciesRespectBoxState(MonsterRarity rarity, bool? identified, bool corrupted, int? modifiers,
        StrongboxCurrency confirmed, StrongboxCurrency expected)
        => StrongboxRolling.EligibleCurrencies(new(rarity, identified, corrupted, modifiers), confirmed).Should().Be(expected);

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(4, 5, -1, -1, true)]
    [DataRow(5, 6, -1, -1, true)]
    [DataRow(6, 7, -1, -1, true)]
    [DataRow(4, 4, 2, 2, false)]
    [DataRow(4, 4, 2, 1, false)]
    [DataRow(null, null, 1, 0, false)]
    [DataRow(null, 4, -1, -1, false)]
    [DataRow(4, null, 2, -1, false)]
    public void ExaltedRequiresAnAddedAffixBeforeContinuing(int? modsBefore, int? modsAfter, int stockBefore, int stockAfter, bool expected)
        => StrongboxRolling.Acknowledged(StrongboxCurrency.Exalted, new(MonsterRarity.Rare, true, false, modsAfter),
            modsBefore, stockBefore, stockAfter).Should().Be(expected);

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(StrongboxCurrency.Wisdom, MonsterRarity.Magic, true, false, 4, 4, true)]
    [DataRow(StrongboxCurrency.Wisdom, MonsterRarity.Magic, null, false, 4, 3, true)]
    [DataRow(StrongboxCurrency.Wisdom, MonsterRarity.Magic, null, false, 4, -1, false)]
    [DataRow(StrongboxCurrency.Vaal, MonsterRarity.Rare, true, true, -1, -1, true)]
    public void WisdomAndVaalUseStateOrAConfirmedDebit(StrongboxCurrency currency, MonsterRarity rarity, bool? identified,
        bool corrupted, int stockBefore, int stockAfter, bool expected)
        => StrongboxRolling.Acknowledged(currency, new(rarity, identified, corrupted, null), null, stockBefore, stockAfter).Should().Be(expected);

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(StrongboxCurrency.Alchemy, MonsterRarity.White, 0, 0, false, StrongboxCurrency.None)]
    [DataRow(StrongboxCurrency.Alchemy, MonsterRarity.Rare, 0, 0, false, StrongboxCurrency.None)]
    [DataRow(StrongboxCurrency.Alchemy, MonsterRarity.White, 0, 5, true, StrongboxCurrency.Exalted)]
    [DataRow(StrongboxCurrency.Alchemy, MonsterRarity.White, 0, 6, true, StrongboxCurrency.Vaal)]
    [DataRow(StrongboxCurrency.Regal, MonsterRarity.Magic, 2, 2, false, StrongboxCurrency.None)]
    [DataRow(StrongboxCurrency.Regal, MonsterRarity.Rare, 2, 2, false, StrongboxCurrency.None)]
    [DataRow(StrongboxCurrency.Regal, MonsterRarity.Magic, 2, 3, true, StrongboxCurrency.Exalted)]
    [DataRow(StrongboxCurrency.Regal, MonsterRarity.Rare, null, 3, true, StrongboxCurrency.Exalted)]
    [DataRow(StrongboxCurrency.Regal, MonsterRarity.Rare, null, null, false, StrongboxCurrency.None)]
    public void UpgradeWaitsForFreshModifiersBeforeContinuing(StrongboxCurrency currency, MonsterRarity rarity,
        int? modsBefore, int? modsAfter, bool expectedAcknowledged, StrongboxCurrency nextCurrency)
    {
        var facts = new StrongboxRolling.BoxFacts(rarity, null, false, modsAfter);
        bool acknowledged = StrongboxRolling.Acknowledged(currency, facts, modsBefore, stockBefore: 21, stockAfter: 20);
        acknowledged.Should().Be(expectedAcknowledged);
        if (acknowledged)
            StrongboxRolling.EligibleCurrencies(facts, currency).Should().Be(nextCurrency | StrongboxCurrency.CrypticKey);
    }
}
