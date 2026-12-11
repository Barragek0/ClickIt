namespace ClickIt.Tests.Features.Altars
{
    [TestClass]
    public class AltarServiceTests
    {
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void ProcessAltarScanningLogic_RescansWhenClickEnabledWithOverlayDisabled(bool exarch)
        {
            var settings = new ClickItSettings();
            settings.HighlightExarchAltars.Value = false;
            settings.HighlightEaterAltars.Value = false;
            var labels = new List<LabelOnGround> { new() };
            var service = new AltarService(new ClickIt(), settings, new TimeCache<List<LabelOnGround>>(() => labels, 50));
            service.ProcessAltarScanningLogic();
            service.DebugInfo.LastScanExarchLabels = 99;

            (exarch ? settings.ClickExarchAltars : settings.ClickEaterAltars).Value = true;
            service.ProcessAltarScanningLogic();

            service.DebugInfo.LastScanExarchLabels.Should().Be(HostGame.IsPoE2 ? 99 : 0);
        }

        [TestMethod]
        public void ProcessAltarScanningLogic_ClearsComponents_WhenNoLabels()
        {
            var clickIt = new ClickIt();
            var settings = new ClickItSettings();

            var service = new AltarService(clickIt, settings, null);

            var topMods = new SecondaryAltarComponent(null, [], []);
            var bottomMods = new SecondaryAltarComponent(null, [], []);
            var topButton = new AltarButton(null);
            var bottomButton = new AltarButton(null);

            var component = new PrimaryAltarComponent(AltarType.Unknown, topMods, topButton, bottomMods, bottomButton);

            bool added = service.AddAltarComponent(component);
            added.Should().BeTrue();
            service.GetAltarComponentsReadOnly().Should().Contain(component);

            service.ProcessAltarScanningLogic();

            service.GetAltarComponentsReadOnly().Should().BeEmpty();
        }

        [TestMethod]
        public void AddAltarComponent_RejectsDuplicateComponentsWithSameKey()
        {
            var clickIt = new ClickIt();
            var settings = new ClickItSettings();
            var service = new AltarService(clickIt, settings, null);
            var first = TestBuilders.BuildPrimary();
            var duplicate = TestBuilders.BuildPrimary();

            service.AddAltarComponent(first).Should().BeTrue();
            service.AddAltarComponent(duplicate).Should().BeFalse();
            service.GetAltarComponentCount().Should().Be(1);
        }
    }
}

