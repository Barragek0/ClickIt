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
        settings.StrongboxCurrencyPermissions["ornate"] = StrongboxCurrency.Alchemy | StrongboxCurrency.Vaal;

        var restored = JsonConvert.DeserializeObject<ClickItSettings>(JsonConvert.SerializeObject(settings))!;

        restored.GetStrongboxCurrencies("researcher").Should().Be(StrongboxCurrency.None);
        restored.GetStrongboxCurrencies("ornate").Should().Be(StrongboxCurrency.Alchemy | StrongboxCurrency.Vaal);
        restored.GetStrongboxCurrencies("abyssal-coffer").Should().Be(StrongboxCurrency.All);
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
    [DataRow(MonsterRarity.White, false, false, StrongboxCurrency.Alchemy | StrongboxCurrency.Vaal | StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Magic, true, false, StrongboxCurrency.Wisdom)]
    [DataRow(MonsterRarity.Magic, false, false, StrongboxCurrency.Alchemy | StrongboxCurrency.Vaal | StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Rare, false, false, StrongboxCurrency.Exalted | StrongboxCurrency.Vaal | StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Rare, false, true, StrongboxCurrency.CrypticKey)]
    [DataRow(MonsterRarity.Unique, false, false, StrongboxCurrency.None)]
    public void EligibleCurrenciesRespectBoxState(MonsterRarity rarity, bool unidentified, bool corrupted, StrongboxCurrency expected)
        => StrongboxRolling.EligibleCurrencies(rarity, unidentified, corrupted).Should().Be(expected);
}
