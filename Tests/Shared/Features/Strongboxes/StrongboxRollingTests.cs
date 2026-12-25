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
    public void RegalPrecedesAlchemyAndDefaultsToCurrencyBoxes()
    {
        StrongboxRolling.Currencies.Select(currency => currency.Kind).Should().ContainInOrder(
            StrongboxCurrency.Wisdom, StrongboxCurrency.Regal, StrongboxCurrency.Alchemy, StrongboxCurrency.Exalted);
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
    [DataRow(MonsterRarity.White, false, false, StrongboxCurrency.All & ~StrongboxCurrency.Wisdom)]
    [DataRow(MonsterRarity.Magic, true, false, StrongboxCurrency.Wisdom)]
    [DataRow(MonsterRarity.Magic, false, false, StrongboxCurrency.All & ~StrongboxCurrency.Wisdom)]
    [DataRow(MonsterRarity.Rare, false, false, StrongboxCurrency.All & ~StrongboxCurrency.Wisdom)]
    [DataRow(MonsterRarity.Rare, false, true, StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Unique, false, false, StrongboxCurrency.None)]
    public void EligibleCurrenciesRespectBoxState(MonsterRarity rarity, bool unidentified, bool corrupted, StrongboxCurrency expected)
        => StrongboxRolling.EligibleCurrencies(rarity, unidentified, corrupted).Should().Be(expected);

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(2, 3, -1, -1, true)]
    [DataRow(2, 2, 1, 1, false)]
    [DataRow(4, 5, -1, -1, true)]
    [DataRow(5, 6, -1, -1, true)]
    [DataRow(6, 7, -1, -1, true)]
    [DataRow(4, 4, 2, 2, false)]
    [DataRow(4, 4, 2, 1, true)]
    [DataRow(null, null, 1, 0, true)]
    [DataRow(null, 4, -1, -1, false)]
    [DataRow(4, null, 2, -1, false)]
    public void ModifierCurrencyRequiresAnAddedAffixOrAnObservedDebit(int? modsBefore, int? modsAfter, int stockBefore, int stockAfter, bool expected)
        => StrongboxRolling.HasModifierProgress(modsBefore, modsAfter, stockBefore, stockAfter).Should().Be(expected);
}
