namespace ClickIt.Tests.Shared.Game
{
    [TestClass]
    public class MetadataIdentifierMatcherTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void ItemIdentifiers_PreserveHostMatchingAndPathBoundaries()
        {
            string[] paths = ["", "Items/Currency/Orb", "metadata/items/currency/orb", "OtherItems/Currency/Orb", "OtherItems/Currency/Orb/Items/Currency/Orb", "Metadata/Items/Currency/Other", "Metadata/Items/Currency/Orb", "Metadata/Items/Weapons/Sword"];
            string[] identifiers = ["Items/Currency/Orb", "items/currency", "Items/Missing"];
            foreach (string path in paths)
                foreach (string identifier in identifiers)
                {
                    bool expected = HostGame.IsPoE2
                        ? path.StartsWith(identifier, StringComparison.OrdinalIgnoreCase) || path.Contains("/" + identifier, StringComparison.OrdinalIgnoreCase)
                        : path.Contains(identifier, StringComparison.OrdinalIgnoreCase) || path.Contains("Metadata/" + identifier, StringComparison.OrdinalIgnoreCase);
                    MetadataIdentifierMatcher.ContainsSingle(path, string.Empty, identifier).Should().Be(expected, "path {0}, identifier {1}", path, identifier);
                }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ContainsAny_WalksRulesThroughLastMatchAndRejectsMissing()
        {
            const string path = "Metadata/Chests/Reward";
            MetadataIdentifierMatcher.ContainsAny(path, "", ["not-in-path", "all:Chest|Reward"]).Should().BeTrue();
            MetadataIdentifierMatcher.ContainsAny(path, "", ["not-in-path", null!, "also-absent"]).Should().BeFalse();
            MetadataIdentifierMatcher.ContainsAny(path, "", []).Should().BeFalse();
            MetadataIdentifierMatcher.ContainsAny(path, "", null!).Should().BeFalse();
        }

        [TestMethod]
        public void ContainsSingle_PathFragment_WithSegmentBoundaries_Matches()
        {
            bool result = MetadataIdentifierMatcher.ContainsSingle(
                "Metadata/Chests/StrongBoxes/Arcanist",
                string.Empty,
                "StrongBoxes/Arcanist");

            result.Should().BeTrue();
        }

        [TestMethod]
        public void ContainsSingle_StrongboxPath_UsesHostMatchingRules()
        {
            bool result = MetadataIdentifierMatcher.ContainsSingle(
                "Metadata/Chests/StrongBoxes/StrongboxScarab",
                string.Empty,
                "StrongBoxes/Strongbox");

            result.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void StrongboxPath_AllowsPrefixesInPoE2()
        {
            const string path = "Metadata/Chests/StrongBoxes/ResearchStrongboxHigh";
            MetadataIdentifierMatcher.ContainsSingle(path, string.Empty, "StrongBoxes/Research").Should().BeFalse();
            MetadataIdentifierMatcher.ContainsSingle(path, string.Empty, "StrongBoxes/ResearchStrongboxHigh").Should().BeTrue();
        }

        [TestMethod]
        public void StrongboxCatalog_MatchesBothHostMetadataAndSeparatesRegularTypes()
        {
            var regular = ClickItSettings.StrongboxTableEntriesById["regular"].GetMetadataIdentifiers(HostGame.IsPoE2).ToArray();
            var blacksmith = ClickItSettings.StrongboxTableEntriesById["blacksmith"].GetMetadataIdentifiers(HostGame.IsPoE2).ToArray();
            string path = HostGame.IsPoE2 ? "Metadata/Chests/StrongBoxes/MartialStrongboxHigh" : "Metadata/Chests/StrongBoxes/Arsenal";
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, "", blacksmith).Should().BeTrue();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, "", regular).Should().BeFalse();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier("Metadata/Chests/StrongBoxes/StrongboxHigh", "", regular).Should().BeTrue();
            MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier("Metadata/Chests/StrongBoxes/StrongboxScarab", "", regular).Should().BeFalse();
        }

        [TestMethod]
        public void MultiTermRule_UsesOnlyMetadataAndRequiresEveryTerm()
        {
            const string rule = "all:StrongBoxes|Ornate|Strongbox";
            MetadataIdentifierMatcher.ContainsSingle("Metadata/Chests/StrongBoxes/OrnateStrongboxHigh", "", rule).Should().BeTrue();
            MetadataIdentifierMatcher.ContainsSingle("Metadata/Chests/StrongBoxes/Other", "Ornate Strongbox", rule).Should().BeFalse();
            MetadataIdentifierMatcher.ContainsSingle("Metadata/Chests/OtherStrongBoxes/OrnateStrongboxHigh", "", rule).Should().BeFalse();
        }

        [TestMethod]
        public void ContainsSingle_NameIdentifier_UsesItemNameContains()
        {
            bool result = MetadataIdentifierMatcher.ContainsSingle(
                "Metadata/Chests/StrongBoxes/Strongbox",
                "Perandus Bank",
                "name:Perandus Bank");

            result.Should().BeTrue();
        }
    }
}
