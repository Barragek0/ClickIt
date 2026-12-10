namespace ClickIt.Tests.Shared.Game
{
    [TestClass]
    public class MetadataIdentifierMatcherTests
    {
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
