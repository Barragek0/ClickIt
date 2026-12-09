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
        public void ContainsSingle_PathFragment_DoesNotMatchInsideLongerSegment()
        {
            bool result = MetadataIdentifierMatcher.ContainsSingle(
                "Metadata/Chests/StrongBoxes/StrongboxScarab",
                string.Empty,
                "StrongBoxes/Strongbox");

            result.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void StrongboxPath_RequiresCompleteSegmentInBothHosts()
        {
            const string path = "Metadata/Chests/StrongBoxes/ResearchStrongboxHigh";
            MetadataIdentifierMatcher.ContainsSingle(path, string.Empty, "StrongBoxes/Research").Should().BeFalse();
            MetadataIdentifierMatcher.ContainsSingle(path, string.Empty, "StrongBoxes/ResearchStrongboxHigh").Should().BeTrue();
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
