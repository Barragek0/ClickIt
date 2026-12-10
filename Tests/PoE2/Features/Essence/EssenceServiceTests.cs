namespace ClickIt.Tests.Features.Essence
{
    public partial class EssenceServiceTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void PoE2DontCorruptEssenceProtectsMixedEncounterUnlessCorruptAllIsEnabled()
        {
            var settings = new ClickItSettings();
            var label = new ElementAdapterStub("Greater Essence of Battle");
            label.AddChild(new ElementAdapterStub("Perfect Essence of Battle"));

            EssenceService.IsSelectedForCorruption(settings, label).Should().BeFalse();
            settings.CorruptAllEssences.Value = true;
            EssenceService.IsSelectedForCorruption(settings, label).Should().BeTrue();
        }
    }
}
