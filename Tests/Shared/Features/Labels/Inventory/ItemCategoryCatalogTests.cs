namespace ClickIt.Tests.Features.Labels.Inventory;

[TestClass]
public class ItemCategoryCatalogTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void CurrencyExceptions_ExcludeEveryOtherPoe2CurrencyCategory()
    {
        string[] exceptions = ItemCategoryCatalog.All
            .Where(static category => category.Id != "currency" && category.IsAvailable(isPoE2: true))
            .SelectMany(static category => category.GetMetadataIdentifiers(isPoE2: true))
            .Where(static identifier => identifier.Contains("Items/Currency/", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        exceptions.Should().NotBeEmpty();
        foreach (string identifier in exceptions)
        {
            ItemCategoryCatalog.IsPoE2GeneralCurrency("Metadata/" + identifier).Should().BeFalse(identifier);
            ItemCategoryCatalog.IsPoE2GeneralCurrency(("Metadata/" + identifier).ToUpperInvariant()).Should().BeFalse(identifier);
        }
        ItemCategoryCatalog.IsPoE2GeneralCurrency("Metadata/Items/Currency/CurrencyModValues").Should().BeTrue();
        ItemCategoryCatalog.IsPoE2GeneralCurrency("metadata/items/currency/currencymodvalues").Should().BeTrue();
        ItemCategoryCatalog.IsPoE2GeneralCurrency("Metadata/Items/Armours/Helmet").Should().BeFalse();
        ItemCategoryCatalog.IsPoE2GeneralCurrency("Metadata/Items/Currency/CurrencyGreaterEssence").Should().BeFalse();
        ItemCategoryCatalog.IsPoE2GeneralCurrency("").Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void DefaultCategorySets_ContainExactlyTheCatalogDefaultsIgnoringCase()
    {
        ItemCategoryCatalog.AllIds.Should().BeEquivalentTo(ItemCategoryCatalog.All.Select(static category => category.Id));
        foreach (ItemCategoryDefinition category in ItemCategoryCatalog.All)
        {
            ItemCategoryCatalog.AllIds.Should().Contain(category.Id.ToUpperInvariant());
            ItemCategoryCatalog.DefaultWhitelistIds.Contains(category.Id.ToUpperInvariant()).Should().Be(category.DefaultList == ItemListKind.Whitelist);
            ItemCategoryCatalog.DefaultBlacklistIds.Contains(category.Id.ToUpperInvariant()).Should().Be(category.DefaultList == ItemListKind.Blacklist);
        }
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("CURRENCY", true)]
    [DataRow("currency", true)]
    [DataRow("not-a-category", false)]
    [DataRow("", false)]
    public void TryGet_UsesCaseInsensitiveIdsAndRejectsMissingIds(string id, bool expected)
    {
        bool found = ItemCategoryCatalog.TryGet(id, out ItemCategoryDefinition category);
        found.Should().Be(expected);
        if (expected)
            category.Id.Should().Be("currency");
        else
            category.Should().BeNull();
    }
}
