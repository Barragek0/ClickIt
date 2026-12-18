namespace ClickIt.Tests.Features.Click
{
    [TestClass]
    public class GroundLabelEntityAddressProviderTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void FreshWorldItems_RejectsUnreadableItemButAcceptsReadableNullAndRecovers()
        {
            var unreadable = new UnreadableLabel();
            var empty = new LabelProbe { ItemOnGround = null };
            var item = new LabelProbe { ItemOnGround = EntityProbeFactory.Create(address: 0x111, type: EntityType.WorldItem) };
            IList<LabelOnGround> labels = [item, unreadable];
            var provider = CreateProvider(() => labels);

            provider.TryCollectFreshWorldItems(out var addresses).Should().BeFalse();
            addresses.Should().BeEmpty();
            labels = [empty, item];
            provider.TryCollectFreshWorldItems(out addresses).Should().BeTrue();
            addresses.Should().Equal(0x111L);
        }

        private sealed class UnreadableLabel : LabelOnGround
        {
            public new object? ItemOnGround => throw new InvalidOperationException("Unreadable item");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void FreshVisibility_RequiresMatchingLabelAndEntityAndFailsClosed()
        {
            var target = CreateLabel(CreateItem(0x111), 0x2001);
            IList<LabelOnGround>? visible = [target];
            var provider = new GroundLabelEntityAddressProvider(() => visible, () => visible);
            provider.IsVisibleLabelFresh(target).Should().BeTrue();
            ((LabelProbe)target).IsVisible = false;
            provider.IsVisibleLabelFresh(target).Should().BeFalse();
            ((LabelProbe)target).IsVisible = true;
            visible = [CreateLabel(CreateItem(0x222), 0x2001)];
            provider.IsVisibleLabelFresh(target).Should().BeFalse();
            visible = [];
            provider.IsVisibleLabelFresh(target).Should().BeFalse();
            visible = null;
            provider.IsVisibleLabelFresh(target).Should().BeFalse();
        }

        private static GroundLabelEntityAddressProvider CreateProvider(Func<IList<LabelOnGround>?> getLabels)
            => new(getLabels);

        private static LabelOnGround CreateLabel(Entity item, long address)
            => ClickPipelineScenarioFactory.CreateLabel(
                new RectangleF(100f, 100f, 60f, 20f),
                item,
                address);

        private static Entity CreateItem(long address)
            => EntityProbeFactory.Create(path: "Metadata/MiscellaneousObjects/WorldItem", address: address);

        [TestMethod]
        public void Collect_ReturnsEntityAddresses_ForLabelsWithItems()
        {
            List<LabelOnGround> labels =
            [
                CreateLabel(CreateItem(0x111), 0x2001),
                CreateLabel(CreateItem(0x222), 0x2002),
                CreateLabel(CreateItem(0x333), 0x2003),
            ];
            GroundLabelEntityAddressProvider provider = CreateProvider(() => labels);

            IReadOnlySet<long> addresses = provider.Collect();

            addresses.Should().BeEquivalentTo(new HashSet<long> { 0x111, 0x222, 0x333 });
        }

        [TestMethod]
        public void Collect_ReturnsEmpty_WhenNoLabels()
        {
            GroundLabelEntityAddressProvider provider = CreateProvider(() => null);

            provider.Collect().Should().BeEmpty();
        }

        [TestMethod]
        public void Collect_ReturnsEmpty_WhenLabelsHaveNoItems()
        {
            List<LabelOnGround> labels = [new LabelOnGround()];
            GroundLabelEntityAddressProvider provider = CreateProvider(() => labels);

            provider.Collect().Should().BeEmpty();
        }

        [TestMethod]
        public void Collect_CachesByLabelCount_WithinWindow()
        {
            List<LabelOnGround> labels = [CreateLabel(CreateItem(0x111), 0x2001)];
            GroundLabelEntityAddressProvider provider = CreateProvider(() => labels);

            provider.Collect().Should().BeEquivalentTo(new HashSet<long> { 0x111 });

            labels[0] = CreateLabel(CreateItem(0x999), 0x2009);

            provider.Collect().Should().BeEquivalentTo(new HashSet<long> { 0x111 }, "the same label count within the cache window must serve the cached set");
        }
    }
}
