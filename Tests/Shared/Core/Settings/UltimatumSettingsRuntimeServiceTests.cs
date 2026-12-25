namespace ClickIt.Tests.Core.Settings
{
    [TestClass]
    public class UltimatumSettingsRuntimeServiceTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void TieredModifierNames_MatchesOriginalGroupAndMemberInsertionOrder()
        {
            HashSet<string> expected = new(StringComparer.OrdinalIgnoreCase);
            foreach (UltimatumModifierGroupEntry group in UltimatumModifierGroupCatalog.Groups)
            {
                expected.Add(group.Id);
                foreach (string member in group.Members)
                    expected.Add(member);
            }

            UltimatumModifierGroupCatalog.TieredModifierNames.Should().Equal(expected);
            foreach (string name in expected)
                UltimatumModifierGroupCatalog.TieredModifierNames.Contains(name.ToUpperInvariant()).Should().BeTrue();
        }

        [DataTestMethod]
        [TestCategory("Boundary")]
        [DataRow(null, false, "", "")]
        [DataRow("", false, "", "")]
        [DataRow(" I", false, "", "")]
        [DataRow("Ruin V", false, "", "")]
        [DataRow("RuinIV", false, "", "")]
        [DataRow("Ruin\tIV", false, "", "")]
        [DataRow(" Ruin I ", true, "Ruin", "I")]
        [DataRow("Ruin ii", true, "Ruin", "II")]
        [DataRow("Ruin III", true, "Ruin", "III")]
        [DataRow("Ruin  IV", true, "Ruin", "IV")]
        public void ModifierDescriptionTier_ParsesRecognizedSuffixes(string? input, bool expected, string expectedName, string expectedTier)
        {
            MethodInfo method = typeof(UltimatumModifiersConstants).GetMethod("TryGetTieredModifierBaseName", BindingFlags.Static | BindingFlags.NonPublic)!;
            object?[] arguments = [input, null, null];
            ((bool)method.Invoke(null, arguments)!).Should().Be(expected);
            arguments[1].Should().Be(expectedName);
            arguments[2].Should().Be(expectedTier);
        }

        [DataTestMethod]
        [TestCategory("Boundary")]
        [DataRow(null, false, "")]
        [DataRow("", false, "")]
        [DataRow("  ", false, "")]
        [DataRow(" I", false, "")]
        [DataRow("Ruin V", false, "")]
        [DataRow(" Ruin I ", true, "Ruin")]
        [DataRow("Ruin ii", true, "Ruin")]
        [DataRow("Ruin III", true, "Ruin")]
        [DataRow("Ruin IV", true, "Ruin")]
        [DataRow("Ruin  IV", true, "Ruin")]
        [DataRow("Blood Mist IV", true, "Blood Mist")]
        [DataRow("Blood Mist", false, "")]
        [DataRow("Blood Mist\tIV", false, "")]
        [DataRow("Blood Mist ii", true, "Blood Mist")]
        public void ModifierGroupBaseName_ParsesOnlyRecognizedTiers(string? input, bool expected, string expectedName)
        {
            UltimatumModifierGroupCatalog.TryGetUltimatumModifierBaseName(input!, out string name).Should().Be(expected);
            name.Should().Be(expectedName);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ModifierPrioritySnapshot_ReusesCaseInsensitiveMatchAndRebuildsAfterReordering()
        {
            var settings = new ClickItSettings();
            IReadOnlyList<string> first = settings.GetUltimatumModifierPriority();
            string originalFirst = first[0];
            string originalSecond = first[1];

            settings.ActiveUltimatumModifierPriority[0] = originalFirst.ToUpperInvariant();
            settings.GetUltimatumModifierPriority().Should().BeSameAs(first);

            (settings.ActiveUltimatumModifierPriority[0], settings.ActiveUltimatumModifierPriority[1]) =
                (settings.ActiveUltimatumModifierPriority[1], settings.ActiveUltimatumModifierPriority[0]);
            IReadOnlyList<string> reordered = settings.GetUltimatumModifierPriority();

            reordered.Should().NotBeSameAs(first);
            reordered[0].Should().Be(originalSecond);
            reordered[1].Should().Be(originalFirst.ToUpperInvariant());
            first[0].Should().Be(originalFirst);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ModifierGroups_PreserveFirstOccurrenceOrderAndCaseInsensitiveUniqueness()
        {
            string[] expectedGroups = UltimatumModifiersConstants.AllModifierNamesWithStages
                .Select(name => UltimatumModifierGroupCatalog.TryGetUltimatumModifierBaseName(name, out string baseName) ? baseName : null)
                .Where(static name => name != null).Select(static name => name!).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            UltimatumModifierGroupCatalog.Groups.Select(static group => group.Id).Should().Equal(expectedGroups);
            foreach (UltimatumModifierGroupEntry group in UltimatumModifierGroupCatalog.Groups)
            {
                string[] expected = UltimatumModifiersConstants.AllModifierNamesWithStages
                    .Where(name => UltimatumModifierGroupCatalog.TryGetUltimatumModifierBaseName(name, out string baseName)
                        && string.Equals(baseName, group.Id, StringComparison.OrdinalIgnoreCase))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                group.Members.Should().Equal(expected);
            }
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("BLOOD MIST I", "blood", true)]
        [DataRow("Blood Mist I", "lightning", false)]
        [DataRow("Other I", "", false)]
        public void UltimatumGroupSearch_RequiresCaseInsensitiveMembershipAndSearchMatch(string modifier, string filter, bool expected)
        {
            var settings = new ClickItSettings();
            settings.UiState.UltimatumTakeRewardSearchFilter = filter;
            var panel = new UltimatumSettingsPanelRenderer(settings);
            var group = new UltimatumModifierGroupEntry("blood", "Blood", ["Blood Mist I"]);
            MethodInfo method = typeof(UltimatumSettingsPanelRenderer).GetMethod("ShouldRenderUltimatumGroupSubmenuModifier", BindingFlags.Instance | BindingFlags.NonPublic)!;

            ((bool)method.Invoke(panel, [group, modifier])!).Should().Be(expected);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ModifierPriority_RemainsValidDuringConcurrentUiSwapsAndReads()
        {
            var settings = new ClickItSettings();
            settings.EnsureUltimatumModifiersInitialized();
            string first = settings.ActiveUltimatumModifierPriority[0];
            string second = settings.ActiveUltimatumModifierPriority[1];
            var panel = new UltimatumSettingsPanelRenderer(settings);
            MethodInfo swap = typeof(UltimatumSettingsPanelRenderer).GetMethod("SwapModifierPriority", BindingFlags.Instance | BindingFlags.NonPublic)!;

            Parallel.Invoke(
                () =>
                {
                    for (int i = 0; i < 300; i++)
                    {
                        swap.Invoke(panel, [0, 1, first, second]);
                        swap.Invoke(panel, [0, 1, second, first]);
                    }
                },
                () =>
                {
                    for (int i = 0; i < 600; i++)
                        settings.GetUltimatumModifierPriority().Take(2).Should().BeEquivalentTo(new[] { first, second });
                });

            settings.GetUltimatumModifierPriority().Take(2).Should().Equal(first, second);
        }

        [TestMethod]
        public void ShouldTakeRewardForGruelingGauntletModifier_MatchesGroupedBaseModifierNames()
        {
            var settings = new ClickItSettings
            {
                UltimatumTakeRewardModifierNames = new HashSet<string>(new[] { "Ruin I" }, StringComparer.OrdinalIgnoreCase),
                UltimatumContinueModifierNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            };

            UltimatumSettingsRuntimeService.ShouldTakeRewardForGruelingGauntletModifier(settings, "Ruin").Should().BeTrue();
            UltimatumSettingsRuntimeService.ShouldTakeRewardForGruelingGauntletModifier(settings, "Random Modifier").Should().BeFalse();
        }
    }
}
