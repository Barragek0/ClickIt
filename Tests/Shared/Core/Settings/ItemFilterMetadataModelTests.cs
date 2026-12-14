namespace ClickIt.Tests.Core.Settings
{
    [TestClass]
    public class ItemFilterMetadataModelTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void StrongboxMetadataPair_RemainsCoherentWhileSelectionsMove()
        {
            var settings = new ClickItSettings();
            SettingsDefaultsService.EnsureStrongboxFiltersInitialized(settings);
            var panel = new StrongboxFilterPanelRenderer(settings);
            MethodInfo move = typeof(StrongboxFilterPanelRenderer).GetMethod("MoveStrongbox", BindingFlags.Instance | BindingFlags.NonPublic)!;
            string large = HostGame.IsPoE2 ? "all:StrongBoxes|Large|Strongbox" : "all:StrongBoxes|Large";

            Parallel.Invoke(
                () =>
                {
                    for (int i = 0; i < 300; i++)
                    {
                        move.Invoke(panel, ["large", false]);
                        move.Invoke(panel, ["large", true]);
                    }
                },
                () =>
                {
                    for (int i = 0; i < 600; i++)
                    {
                        var pair = settings.GetStrongboxMetadataIdentifiers();
                        (pair.Click.Contains(large) ^ pair.DontClick.Contains(large)).Should().BeTrue();
                    }
                });

            settings.StrongboxClickIds.Should().Contain("large");
            settings.StrongboxDontClickIds.Should().NotContain("large");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ItemMetadataPair_RemainsCoherentWhileCategoriesMove()
        {
            var settings = new ClickItSettings();
            SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);
            var panel = new ItemTypeFiltersPanelRenderer(settings);
            MethodInfo move = typeof(ItemTypeFiltersPanelRenderer).GetMethod("MoveItemTypeCategory", BindingFlags.Instance | BindingFlags.NonPublic)!;
            string currency = HostGame.IsPoE2 ? "special:poe2-general-currency" : "Items/Currency/";

            Parallel.Invoke(
                () =>
                {
                    for (int i = 0; i < 300; i++)
                    {
                        move.Invoke(panel, ["currency", false]);
                        move.Invoke(panel, ["currency", true]);
                    }
                },
                () =>
                {
                    for (int i = 0; i < 600; i++)
                    {
                        var pair = settings.GetItemTypeMetadataIdentifiers();
                        bool inWhitelist = pair.Whitelist.Contains(currency);
                        bool inBlacklist = pair.Blacklist.Contains(currency);
                        (inWhitelist ^ inBlacklist).Should().BeTrue();
                    }
                });

            settings.ItemTypeWhitelistIds.Should().Contain("currency");
            settings.ItemTypeBlacklistIds.Should().NotContain("currency");
        }

        [TestMethod]
        public void StrongboxMetadata_HidesOtherGameRulesWithoutDeletingSavedIds()
        {
            var settings = new ClickItSettings
            {
                StrongboxClickIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "arcanist", "large" },
                StrongboxDontClickIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "artisan" }
            };

            IReadOnlyList<string> click = settings.GetStrongboxClickMetadataIdentifiers();
            IReadOnlyList<string> dontClick = settings.GetStrongboxDontClickMetadataIdentifiers();

            click.Contains("all:StrongBoxes|Arcanist").Should().Be(!HostGame.IsPoE2);
            dontClick.Contains("all:StrongBoxes|Artisan").Should().Be(!HostGame.IsPoE2);
            click.Should().Contain(HostGame.IsPoE2 ? "all:StrongBoxes|Large|Strongbox" : "all:StrongBoxes|Large");
            settings.StrongboxClickIds.Should().Contain("arcanist");
            settings.StrongboxDontClickIds.Should().Contain("artisan");
        }

        private static IEnumerable<string> GetEffectiveMetadataIdentifiers(ClickItSettings settings, string categoryId, bool isWhitelist, bool includeOppositeSubtypeSelections)
        {
            object? result = typeof(ClickItSettings)
                .GetMethod("GetEffectiveMetadataIdentifiers", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(settings, [categoryId, isWhitelist, includeOppositeSubtypeSelections]);
            return (IEnumerable<string>)result!;
        }

        [TestMethod]
        public void GetEffectiveMetadataIdentifiers_SelectedSubtypes_ReturnsOnlySelectedSubtypeMetadata()
        {
            var settings = new ClickItSettings();
            settings.ItemTypeWhitelistSubtypeIds["jewels"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "regular-jewels" };

            var metadata = GetEffectiveMetadataIdentifiers(settings, "jewels", isWhitelist: true, includeOppositeSubtypeSelections: false);

            metadata.Should().Contain(HostGame.IsPoE2 ? "Items/Jewels/" : "special:jewels-regular");
            metadata.Should().NotContain("Items/Jewels/JewelAbyss");
            metadata.Should().NotContain("Items/Jewels/JewelPassiveTreeExpansion");
        }

        [TestMethod]
        public void GetEffectiveMetadataIdentifiers_OppositeSubtypeSelections_ReturnsNonSelectedSubtypes()
        {
            var settings = new ClickItSettings();
            settings.ItemTypeWhitelistSubtypeIds["jewels"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "regular-jewels" };

            var metadata = GetEffectiveMetadataIdentifiers(settings, "jewels", isWhitelist: true, includeOppositeSubtypeSelections: true);

            metadata.Contains("Items/Jewels/JewelAbyss").Should().Be(!HostGame.IsPoE2);
            metadata.Contains("Items/Jewels/JewelPassiveTreeExpansion").Should().Be(!HostGame.IsPoE2);
            metadata.Should().NotContain("special:jewels-regular");
        }

        [TestMethod]
        public void GetEffectiveMetadataIdentifiers_NoSubtypeSelection_ReturnsCategoryMetadata()
        {
            var settings = new ClickItSettings();
            settings.ItemTypeWhitelistSubtypeIds.Clear();

            var metadata = GetEffectiveMetadataIdentifiers(settings, "jewels", isWhitelist: true, includeOppositeSubtypeSelections: false);

            ItemCategoryCatalog.TryGet("jewels", out ItemCategoryDefinition category).Should().BeTrue();
            metadata.Should().BeEquivalentTo(category.MetadataIdentifiers);
        }

        [TestMethod]
        public void GetEffectiveMetadataIdentifiers_NoSubtypeSelection_OppositeReturnsEmpty()
        {
            var settings = new ClickItSettings();
            settings.ItemTypeWhitelistSubtypeIds.Clear();

            GetEffectiveMetadataIdentifiers(settings, "jewels", isWhitelist: true, includeOppositeSubtypeSelections: true).Should().BeEmpty();
        }

        [TestMethod]
        public void GetEffectiveMetadataIdentifiers_UnknownCategory_ReturnsEmpty()
        {
            var settings = new ClickItSettings();

            GetEffectiveMetadataIdentifiers(settings, "does-not-exist", isWhitelist: true, includeOppositeSubtypeSelections: false).Should().BeEmpty();
        }

        [TestMethod]
        public void GetItemTypeWhitelistMetadataIdentifiers_WithSelectedSubtypes_ExcludesOppositeSubtypeMetadata()
        {
            var settings = new ClickItSettings();
            settings.ItemTypeWhitelistIds = ["jewels"];
            settings.ItemTypeBlacklistIds = [];
            settings.ItemTypeWhitelistSubtypeIds["jewels"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "regular-jewels" };

            var metadata = settings.GetItemTypeWhitelistMetadataIdentifiers();

            metadata.Should().Contain(HostGame.IsPoE2 ? "Items/Jewels/" : "special:jewels-regular");
            metadata.Should().NotContain("Items/Jewels/JewelAbyss");
            metadata.Should().NotContain("Items/Jewels/JewelPassiveTreeExpansion");
        }
    }
}
