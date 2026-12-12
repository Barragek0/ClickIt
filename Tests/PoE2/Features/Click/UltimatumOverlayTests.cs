namespace ClickIt.Tests.Features.Click
{
    public partial class UltimatumOverlayTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        [DataRow("Wager of Rarity", true, 2)]
        [DataRow("Wager of Rarity", false, 4)]
        [DataRow("Wager of Danger", true, 4)]
        public void Draw_DoesNotHighlightASelectionBlockedByWagerProtection(string wager, bool protection, int thickness)
        {
            var previews = new List<UltimatumPanelOptionPreview>
            {
                new(new RectangleF(10f, 20f, 30f, 40f), new ProbeOptionElement(new RectangleF(10f, 20f, 30f, 40f)), wager, 0, true),
                new(new RectangleF(50f, 20f, 30f, 40f), new ProbeOptionElement(new RectangleF(50f, 20f, 30f, 40f)), "Blood Mist", 1, false),
                new(new RectangleF(90f, 20f, 30f, 40f), new ProbeOptionElement(new RectangleF(90f, 20f, 30f, 40f)), "Stalking Shade", 2, false)
            };
            var settings = new ClickItSettings();
            settings.ProtectUltimatumRewardsFromWagers.Value = protection;
            var queue = new DeferredDrawQueue();
            var context = new OverlayRenderContext(settings, GameController: null, Graphics: null, WindowArea: default, Labels: null, queue);

            new UltimatumOverlay(() => previews, () => { }).Draw(context);

            queue.GetPendingFrameSnapshot()[0].Thickness.Should().Be(thickness);
        }
    }
}
