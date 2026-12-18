namespace ClickIt.Tests.Features.Labels.Selection
{
    [TestClass]
    public class LabelReadModelServiceTests
    {
        [TestMethod]
        [TestCategory("Boundary")]
        public void GroundItemObservation_VisitsTenThousandLabelsInBoundedRotatingBatches()
        {
            List<LabelOnGround> labels = Enumerable.Range(0, 10_000).Select(_ => (LabelOnGround)new LabelProbe()).ToList();
            HashSet<LabelOnGround> observed = new(ReferenceEqualityComparer.Instance);
            int calls = 0;
            var service = new LabelReadModelService(ExileCoreOpaqueFactory.CreateOpaqueGameController(),
                observeGroundItem: label => { calls++; observed.Add(label); }, shouldObserveGroundItems: () => true);

            service.ObserveGroundItems(labels, 1);
            calls.Should().BeInRange(1, 256);
            for (int i = 1; i < labels.Count && observed.Count < labels.Count; i++)
            {
                int before = calls;
                service.ObserveGroundItems(labels, i + 1);
                (calls - before).Should().BeInRange(1, 256);
            }
            observed.Should().HaveCount(10_000);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void VisibleLabelSnapshot_IsClearedWhenRefreshCannotReadTheHost()
        {
            var service = new LabelReadModelService(ExileCoreOpaqueFactory.CreateOpaqueGameController());
            PublishVisibleLabels(service, [new LabelProbe()], EntityEventHub.Instance.AreaRevision);

            service.GetVisibleLabels().Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void GroundItemObservation_OnlySamplesCurrentAreaAndNewPublications()
        {
            int calls = 0;
            var service = new LabelReadModelService(ExileCoreOpaqueFactory.CreateOpaqueGameController(),
                observeGroundItem: _ => calls++, shouldObserveGroundItems: () => true);
            int area = EntityEventHub.Instance.AreaRevision;
            List<LabelOnGround> labels = [new LabelProbe()];
            PublishVisibleLabels(service, labels, area - 1);
            service.ObserveLatestGroundItems(100);
            calls.Should().Be(0);

            PublishVisibleLabels(service, labels, area);
            service.ObserveLatestGroundItems(100);
            service.ObserveLatestGroundItems(600);
            calls.Should().Be(1);

            PublishVisibleLabels(service, labels, area);
            service.ObserveLatestGroundItems(650);
            calls.Should().Be(2);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void GroundItemObservation_SkipsDisabledAndThrottlesSmallLists()
        {
            bool enabled = false;
            int calls = 0;
            var service = new LabelReadModelService(ExileCoreOpaqueFactory.CreateOpaqueGameController(),
                observeGroundItem: _ => calls++, shouldObserveGroundItems: () => enabled);
            List<LabelOnGround> labels = [new LabelProbe()];

            service.ObserveGroundItems(labels, 100);
            calls.Should().Be(0);
            enabled = true;
            service.ObserveGroundItems(labels, 100);
            service.ObserveGroundItems(labels, 599);
            calls.Should().Be(1);
            service.ObserveGroundItems(labels, 600);
            calls.Should().Be(2);
        }

        private static void PublishVisibleLabels(LabelReadModelService service, IList<LabelOnGround> labels, int areaRevision)
            => typeof(LabelReadModelService).GetMethod("PublishVisibleLabels", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(service, [labels, areaRevision]);
    }
}
