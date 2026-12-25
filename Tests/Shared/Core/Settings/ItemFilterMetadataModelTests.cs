namespace ClickIt.Tests.Core.Settings
{
    [TestClass]
    public class ItemFilterMetadataModelTests
    {
        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        [TestCategory("Regression")]
        public void ItemSubtypeCatalog_FiltersByHostAndKeepsDefaultOrderForOtherCategories(bool isPoE2)
        {
            MethodInfo build = typeof(ClickItSettings).GetMethod("BuildItemSubtypes", BindingFlags.Static | BindingFlags.NonPublic)!;
            var actual = (Dictionary<string, ClickItSettings.ItemSubtypeDefinition[]>)build.Invoke(null, [isPoE2])!;
            var expected = ClickItSettings.ItemSubtypeCatalog.ToDictionary(static entry => entry.Key,
                entry => entry.Value.Where(subtype => ItemCategoryCatalog.IsAvailable(subtype.Availability, isPoE2)).ToArray(),
                StringComparer.OrdinalIgnoreCase);

            actual.Keys.Should().Equal(expected.Keys);
            foreach ((string key, ClickItSettings.ItemSubtypeDefinition[] entries) in expected)
            {
                if (isPoE2 && key == "weapons")
                    actual[key.ToUpperInvariant()].Should().BeEquivalentTo(entries);
                else
                    actual[key.ToUpperInvariant()].Should().Equal(entries);
            }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void StrongboxIdLookup_RejectsCaseInsensitiveDuplicateIds()
        {
            MethodInfo build = typeof(ClickItSettings).GetMethod("BuildIdLookup", BindingFlags.Static | BindingFlags.NonPublic)!
                .MakeGenericMethod(typeof(string));
            Func<string, string> identity = static id => id;
            Action invoke = () => build.Invoke(null, [new[] { "unique", "UNIQUE" }, identity]);

            invoke.Should().Throw<TargetInvocationException>().WithInnerException<ArgumentException>();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SanitizeMutuallyExclusiveSets_SnapshotsBeforeRemovingFromAliasedSet()
        {
            HashSet<string> shared = new(StringComparer.OrdinalIgnoreCase) { "one", "two", "invalid" };
            HashSet<string> allowed = new(StringComparer.OrdinalIgnoreCase) { "one", "two", "three" };

            SettingsDefaultsService.SanitizeMutuallyExclusiveSets(shared, shared, allowed, ["one", "two", "three"]);

            shared.Should().BeEquivalentTo("one", "two", "three");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void StrongboxSanitization_PreservesClickPrecedenceAndFillsMissingInCatalogOrder()
        {
            var settings = new ClickItSettings
            {
                StrongboxClickIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "regular", "unknown" },
                StrongboxDontClickIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "REGULAR" }
            };

            SettingsDefaultsService.EnsureStrongboxFiltersInitialized(settings);

            settings.StrongboxClickIds.Should().Contain("regular").And.NotContain("unknown");
            settings.StrongboxDontClickIds.Should().NotContain("regular");
            string[] expectedMissing = ClickItSettings.StrongboxTableEntries.Select(static entry => entry.Id)
                .Where(id => !settings.StrongboxClickIds.Contains(id)).ToArray();
            settings.StrongboxDontClickIds.Should().Equal(expectedMissing);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void MetadataSignatureHash_IsOrderAndCaseInsensitiveAndHandlesNull()
        {
            MethodInfo hash = typeof(ClickItSettings).GetMethod("ComputeCaseInsensitiveSetHash", BindingFlags.Static | BindingFlags.NonPublic)!;
            int first = (int)hash.Invoke(null, [new string?[] { "alpha", null, "BETA" }])!;
            int reordered = (int)hash.Invoke(null, [new string?[] { "beta", "ALPHA", null }])!;
            int empty = (int)hash.Invoke(null, [Array.Empty<string>()])!;

            first.Should().Be(reordered);
            empty.Should().Be(0);
            first.Should().Be(StringComparer.OrdinalIgnoreCase.GetHashCode("alpha")
                ^ StringComparer.OrdinalIgnoreCase.GetHashCode(string.Empty)
                ^ StringComparer.OrdinalIgnoreCase.GetHashCode("beta"));
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void MetadataSignatureHash_EnumeratesCustomReadOnlyLists()
        {
            MethodInfo hash = typeof(ClickItSettings).GetMethod("ComputeCaseInsensitiveSetHash", BindingFlags.Static | BindingFlags.NonPublic)!;
            var values = new EnumeratorOnlyReadOnlyList<string>("alpha", "BETA");

            ((int)hash.Invoke(null, [values])!).Should().Be(
                StringComparer.OrdinalIgnoreCase.GetHashCode("alpha") ^ StringComparer.OrdinalIgnoreCase.GetHashCode("beta"));
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void StrongboxMetadata_PreservesFirstOrderAndSkipsUnavailableEntries()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal) { "large", "LARGE", "unknown", "arcanist", "regular" };
            var expected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string id in ids)
            {
                var entry = SettingsDefaultsService.TryGetStrongboxFilterById(id);
                if (entry == null || (HostGame.IsPoE2 && !entry.IsAvailable(isPoE2: true)))
                    continue;
                foreach (string identifier in entry.GetMetadataIdentifiers(HostGame.IsPoE2))
                    if (!string.IsNullOrWhiteSpace(identifier))
                        expected.Add(identifier);
            }

            var settings = new ClickItSettings
            {
                StrongboxClickIds = ids,
                StrongboxDontClickIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "campaign-act4", "campaign-act6" }
            };
            settings.GetStrongboxClickMetadataIdentifiers().Should().Equal(expected);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void StrongboxMetadata_MatchesOriginalProjectionForEveryCatalogEntry()
        {
            MethodInfo build = typeof(ClickItSettings).GetMethod("BuildStrongboxMetadataIdentifiers", BindingFlags.Static | BindingFlags.NonPublic)!;
            foreach (ClickItSettings.StrongboxFilterEntry selected in ClickItSettings.StrongboxTableEntries)
            {
                HashSet<string> ids = new(StringComparer.Ordinal) { selected.Id, selected.Id.ToUpperInvariant(), "unknown" };
                HashSet<string> expected = new(StringComparer.OrdinalIgnoreCase);
                foreach (string id in ids)
                {
                    ClickItSettings.StrongboxFilterEntry? entry = SettingsDefaultsService.TryGetStrongboxFilterById(id);
                    if (entry == null || (HostGame.IsPoE2 && !entry.IsAvailable(isPoE2: true)))
                        continue;
                    foreach (string identifier in entry.GetMetadataIdentifiers(HostGame.IsPoE2))
                        if (!string.IsNullOrWhiteSpace(identifier))
                            expected.Add(identifier);
                }

                ((string[])build.Invoke(null, [ids])!).Should().Equal(expected, "for strongbox {0}", selected.Id);
            }
            ((string[])build.Invoke(null, [new HashSet<string>()])!).Should().BeEmpty();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void StrongboxCatalog_LookupPreservesEveryEntryAndIgnoresCase()
        {
            foreach (ClickItSettings.StrongboxFilterEntry entry in ClickItSettings.StrongboxTableEntries)
                SettingsDefaultsService.TryGetStrongboxFilterById(entry.Id.ToUpperInvariant()).Should().BeSameAs(entry);
            SettingsDefaultsService.TryGetStrongboxFilterById("unknown-strongbox").Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void InitializeItemFilters_RemovesUnknownParentsAndSubtypesWithoutLosingValidSelection()
        {
            var settings = new ClickItSettings();
            settings.ItemTypeWhitelistIds.Add("jewels");
            settings.ItemTypeBlacklistIds.Remove("jewels");
            settings.ItemTypeWhitelistSubtypeIds["jewels"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "regular-jewels", "unknown-subtype" };
            settings.ItemTypeWhitelistSubtypeIds["unknown-parent"] = new HashSet<string> { "unknown-subtype" };

            SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);

            settings.ItemTypeWhitelistSubtypeIds.Should().NotContainKey("unknown-parent");
            settings.ItemTypeWhitelistSubtypeIds["jewels"].Should().Equal("regular-jewels");
        }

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

        [DataTestMethod]
        [DataRow(true)]
        [DataRow(false)]
        [TestCategory("Regression")]
        public void WombgiftTransfer_MovesOnlySelectedSubtypeAndFollowsTheLastOne(bool initiallyClicks)
        {
            const string category = "wombgifts";
            var settings = new ClickItSettings();
            SettingsDefaultsService.EnsureItemTypeFiltersInitialized(settings);
            settings.ItemTypeWhitelistIds.Remove(category);
            settings.ItemTypeBlacklistIds.Remove(category);
            (initiallyClicks ? settings.ItemTypeWhitelistIds : settings.ItemTypeBlacklistIds).Add(category);
            ClickItSettings.TryGetSubtypeDefinitions(category, out var definitions).Should().BeTrue();
            var panel = new ItemTypeFiltersPanelRenderer(settings);
            string[] firstMetadata = [.. definitions[0].GetMetadataIdentifiers(HostGame.IsPoE2)];
            string[] otherMetadata = [.. definitions[1].GetMetadataIdentifiers(HostGame.IsPoE2)];

            panel.MoveSubtype(category, definitions[0].Id, !initiallyClicks);
            var (click, dontClick) = settings.GetItemTypeMetadataIdentifiers();
            (initiallyClicks ? dontClick : click).Should().Contain(firstMetadata);
            (initiallyClicks ? click : dontClick).Should().NotContain(firstMetadata).And.Contain(otherMetadata);
            (initiallyClicks ? settings.ItemTypeWhitelistIds : settings.ItemTypeBlacklistIds).Should().Contain(category);

            foreach (var subtype in definitions.Skip(1))
                panel.MoveSubtype(category, subtype.Id, !initiallyClicks);
            (initiallyClicks ? settings.ItemTypeBlacklistIds : settings.ItemTypeWhitelistIds).Should().Contain(category);
            (click, dontClick) = settings.GetItemTypeMetadataIdentifiers();
            (initiallyClicks ? dontClick : click).Should().Contain(firstMetadata).And.Contain(otherMetadata);
            (initiallyClicks ? click : dontClick).Should().NotContain(firstMetadata).And.NotContain(otherMetadata);

            panel.MoveSubtype(category, definitions[0].Id, initiallyClicks);
            (click, dontClick) = settings.GetItemTypeMetadataIdentifiers();
            (initiallyClicks ? click : dontClick).Should().Contain(firstMetadata).And.NotContain(otherMetadata);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void WombgiftColumns_UseCatalogOrderAndIgnoreSelectionsForUnavailableSubtypes()
        {
            ClickItSettings.TryGetSubtypeDefinitions("wombgifts", out var definitions).Should().BeTrue();
            string otherHostSubtype = HostGame.IsPoE2 ? "mysterious-wombgift" : "ornate-wombgift";
            HashSet<string> selected = new(StringComparer.OrdinalIgnoreCase) { otherHostSubtype };
            var sides = ItemTypeFiltersPanelRenderer.SplitSubtypes(definitions, selected, true);
            sides.Click.Should().Equal(definitions);
            sides.DontClick.Should().BeEmpty();

            selected.Add(definitions[^1].Id.ToUpperInvariant());
            sides = ItemTypeFiltersPanelRenderer.SplitSubtypes(definitions, selected, false);
            sides.Click.Should().Equal(definitions.Take(definitions.Length - 1));
            sides.DontClick.Should().ContainSingle().Which.Should().Be(definitions[^1]);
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

        [TestMethod]
        [TestCategory("Regression")]
        public void ActiveSubtypeSelection_OnlyRecognizesCatalogEntriesUsingTheSelectionComparer()
        {
            ClickItSettings.TryGetSubtypeDefinitions("armour", out var definitions).Should().BeTrue();
            var selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "unknown" };
            ClickItSettings.HasActiveSubtypeSelection(definitions, selected).Should().BeFalse();
            selected.Add(definitions[0].Id.ToUpperInvariant());
            ClickItSettings.HasActiveSubtypeSelection(definitions, selected).Should().BeTrue();
            ClickItSettings.HasActiveSubtypeSelection([], selected).Should().BeFalse();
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
