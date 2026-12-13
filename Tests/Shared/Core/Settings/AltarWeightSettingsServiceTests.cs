namespace ClickIt.Tests.Core.Settings
{
    [TestClass]
    public class AltarWeightSettingsServiceTests
    {
        [TestMethod]
        [TestCategory("Settings")]
        public void ResetSection_RestoresDefaultsWithoutChangingOtherSectionsOrUnknownKeys()
        {
            var settings = new ClickItSettings();
            var upside = AltarModsConstants.UpsideMods[0];
            var downside = AltarModsConstants.DownsideMods[0];
            string upsideKey = AltarWeightSettingsService.BuildCompositeKey(upside.Type, upside.Id);
            string downsideKey = AltarWeightSettingsService.BuildCompositeKey(downside.Type, downside.Id);
            settings.ModTiers[upsideKey] = 2;
            settings.ModAlerts[upsideKey] = false;
            settings.ModTiers[downsideKey] = 17;
            settings.ModTiers["custom"] = 42;

            AltarWeightSettingsService.ResetSection(settings, true);

            settings.ModTiers[upsideKey].Should().Be(upside.DefaultValue);
            settings.ModAlerts[upsideKey].Should().BeTrue();
            settings.ModTiers[downsideKey].Should().Be(17);
            settings.ModTiers["custom"].Should().Be(42);

            AltarWeightSettingsService.ResetSection(settings, false);
            settings.ModTiers[downsideKey].Should().Be(downside.DefaultValue);
            settings.ModTiers[upsideKey].Should().Be(upside.DefaultValue);
        }

        [TestMethod]
        public void InitializeDefaultWeights_SeedsDivineOrbAlerts()
        {
            var settings = new ClickItSettings();

            AltarWeightSettingsService.InitializeDefaultWeights(settings);

            settings.ModAlerts[AltarWeightSettingsService.BuildCompositeKey(ClickItSettings.AltarTypeMinion, "#% chance to drop an additional Divine Orb")]
                .Should().BeTrue();
            settings.ModAlerts[AltarWeightSettingsService.BuildCompositeKey(ClickItSettings.AltarTypeBoss, "Final Boss drops # additional Divine Orbs")]
                .Should().BeTrue();
        }

        [TestMethod]
        public void GetModAlert_ReturnsFalse_WhenModIdIsMissing()
        {
            var settings = new ClickItSettings();

            AltarWeightSettingsService.GetModAlert(settings, string.Empty, ClickItSettings.AltarTypeBoss)
                .Should().BeFalse();
        }

        [TestMethod]
        public void GetModAlert_ReturnsCompositeAlert_WhenPresent()
        {
            var settings = new ClickItSettings();
            string compositeKey = AltarWeightSettingsService.BuildCompositeKey(ClickItSettings.AltarTypeBoss, "mod-id");
            settings.ModAlerts[compositeKey] = true;

            AltarWeightSettingsService.GetModAlert(settings, "mod-id", ClickItSettings.AltarTypeBoss)
                .Should().BeTrue();
        }

        [TestMethod]
        public void GetModAlert_FallsBackToLegacyBareModId_WhenCompositeAlertIsMissing()
        {
            var settings = new ClickItSettings();
            settings.ModAlerts["legacy-mod"] = true;

            AltarWeightSettingsService.GetModAlert(settings, "legacy-mod", ClickItSettings.AltarTypeMinion)
                .Should().BeTrue();
            settings.GetModAlert("legacy-mod", ClickItSettings.AltarTypeMinion)
                .Should().BeTrue();
        }

        [TestMethod]
        public void GetModAlert_ReturnsFalse_WhenNoAlertEntryExists()
        {
            var settings = new ClickItSettings();

            AltarWeightSettingsService.GetModAlert(settings, "missing-mod", ClickItSettings.AltarTypeMinion)
                .Should().BeFalse();
        }
    }
}
