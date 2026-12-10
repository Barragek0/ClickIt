namespace ClickIt.Tests.Core.Settings
{
    [TestClass]
    public class SettingsUiRenderHelpersTests
    {
        [TestMethod]
        [TestCategory("Parity")]
        public void MatchesSearch_ReturnsTrue_WhenAnyValueMatches()
        {
            SettingsUiRenderHelpers.MatchesSearch("beta", "alpha", "Beta value", null).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Parity")]
        public void MatchesSearch_TrimsWhitespaceAroundFilter()
        {
            SettingsUiRenderHelpers.MatchesSearch("  beta  ", "alpha", "Beta value").Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Parity")]
        public void MatchesSearch_SupportsEnumerableInputs()
        {
            IEnumerable<string?> values = ["alpha", null, "Beta value"];

            SettingsUiRenderHelpers.MatchesSearch("beta", values).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Parity")]
        public void MatchesSearch_ReturnsFalse_WhenNoValueMatches()
        {
            SettingsUiRenderHelpers.MatchesSearch("gamma", "alpha", "beta").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Parity")]
        public void MoveTransferListEntry_RemovesSelectedEntryAndAddsItToTarget()
        {
            var source = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "selected", "remaining" };
            var target = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "already there" };

            SettingsUiRenderHelpers.MoveTransferListEntry(source, target, "SELECTED");

            source.Should().BeEquivalentTo("remaining");
            target.Should().BeEquivalentTo("already there", "SELECTED");
        }

        private sealed class FakeHotkeyNode
        {
            public int CallCount { get; private set; }
            public string LastLabel { get; private set; } = string.Empty;

            public void DrawPickerButton(string label)
            {
                CallCount++;
                LastLabel = label;
            }
        }

    }
}
