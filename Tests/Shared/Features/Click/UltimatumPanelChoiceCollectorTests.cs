namespace ClickIt.Tests.Features.Click
{
    [TestClass]
    public class UltimatumPanelChoiceCollectorTests
    {
        [DataTestMethod]
        [DataRow(true, 1, "B")]
        [DataRow(false, 0, "")]
        [TestCategory("Regression")]
        public void ResolveGruelingSaturation_RechecksIndexedCountDuringTraversal(bool grows, int expectedCount, string expectedModifier)
        {
            var candidates = new ChangingCandidates(grows);
            UltimatumPanelChoiceCollector.ResolveGruelingSaturation(candidates, static _ => true,
                out bool hasSaturated, out string modifier, out bool takeReward, out int count);

            count.Should().Be(expectedCount);
            modifier.Should().Be(expectedModifier);
            hasSaturated.Should().Be(expectedCount != 0);
            takeReward.Should().Be(expectedCount != 0);
        }

        private sealed class ChangingCandidates(bool grows) : IReadOnlyList<UltimatumPanelChoiceCandidate>
        {
            private bool _read;
            public int Count => _read ? (grows ? 2 : 1) : (grows ? 1 : 2);
            public UltimatumPanelChoiceCandidate this[int index]
            {
                get
                {
                    _read = true;
                    return index == 0
                        ? new UltimatumPanelChoiceCandidate(null!, "A", 0, false)
                        : new UltimatumPanelChoiceCandidate(null!, "B", 1, true);
                }
            }
            public IEnumerator<UltimatumPanelChoiceCandidate> GetEnumerator() => throw new InvalidOperationException("Expected indexed traversal.");
            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }

        [TestMethod]
        public void ResolveGruelingSaturation_ComputesSaturationCountAndRewardDecision()
        {
            var candidates = new[]
            {
                new UltimatumPanelChoiceCandidate(null!, "A", 2, false),
                new UltimatumPanelChoiceCandidate(null!, "B", 5, true),
                new UltimatumPanelChoiceCandidate(null!, "C", 1, true)
            };

            UltimatumPanelChoiceCollector.ResolveGruelingSaturation(
                candidates,
                modifier => modifier == "B",
                out bool hasSaturatedChoice,
                out string saturatedModifier,
                out bool shouldTakeReward,
                out int saturatedCount);

            hasSaturatedChoice.Should().BeTrue();
            saturatedModifier.Should().Be("B");
            shouldTakeReward.Should().BeTrue();
            saturatedCount.Should().Be(2);
        }

        [DataTestMethod]
        [TestCategory("Boundary")]
        [DataRow(false)]
        [DataRow(true)]
        public void ResolveGruelingSaturation_HandlesNoSaturatedCandidates(bool empty)
        {
            UltimatumPanelChoiceCandidate[] candidates = empty ? [] :
            [
                new UltimatumPanelChoiceCandidate(null!, "A", 2, false),
                new UltimatumPanelChoiceCandidate(null!, "B", 5, false)
            ];

            UltimatumPanelChoiceCollector.ResolveGruelingSaturation(
                candidates,
                _ => true,
                out bool hasSaturatedChoice,
                out string saturatedModifier,
                out bool shouldTakeReward,
                out int saturatedCount);

            hasSaturatedChoice.Should().BeFalse();
            saturatedModifier.Should().BeEmpty();
            shouldTakeReward.Should().BeFalse();
            saturatedCount.Should().Be(0);
        }
    }
}
