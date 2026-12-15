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
        [TestCategory("Regression")]
        public void MatchesSearch_UsesEnumerableContractForCustomReadOnlyLists()
        {
            IEnumerable<string?> values = new EnumeratorOnlyReadOnlyList<string?>("first", "Target");
            SettingsUiRenderHelpers.MatchesSearch("target", values).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void MatchesSearch_WithSurroundingValuesPreservesOrderAndShortCircuits()
        {
            int reads = 0;
            IEnumerable<string?> Values()
            {
                reads++;
                yield return "middle";
            }

            SettingsUiRenderHelpers.MatchesSearch(" ", "first", Values(), "last").Should().BeTrue();
            SettingsUiRenderHelpers.MatchesSearch("FIRST", "first", Values(), "last").Should().BeTrue();
            reads.Should().Be(0);
            SettingsUiRenderHelpers.MatchesSearch("middle", "first", Values(), "last").Should().BeTrue();
            SettingsUiRenderHelpers.MatchesSearch("last", "first", Values(), "last").Should().BeTrue();
            SettingsUiRenderHelpers.MatchesSearch("missing", "first", Values(), "last").Should().BeFalse();
            reads.Should().Be(3);
            SettingsUiRenderHelpers.MatchesSearch("target", "first", new EnumeratorOnlyReadOnlyList<string?>("target"), "last").Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Parity")]
        public void MatchesSearch_ReturnsFalse_WhenNoValueMatches()
        {
            SettingsUiRenderHelpers.MatchesSearch("gamma", "alpha", "beta").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void MatchesSearch_BlankFilterDoesNotEnumerateAndMatchStopsEarly()
        {
            int reads = 0;
            bool disposed = false;
            IEnumerable<string?> Values()
            {
                try
                {
                    reads++;
                    yield return "match";
                    reads++;
                    yield return "unused";
                }
                finally { disposed = true; }
            }

            SettingsUiRenderHelpers.MatchesSearch(" ", Values()).Should().BeTrue();
            reads.Should().Be(0);
            SettingsUiRenderHelpers.MatchesSearch("MATCH", Values()).Should().BeTrue();
            reads.Should().Be(1);
            disposed.Should().BeTrue();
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
