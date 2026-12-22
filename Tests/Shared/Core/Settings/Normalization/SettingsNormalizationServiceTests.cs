namespace ClickIt.Tests.Core.Settings.Normalization
{
    [TestClass]
    public class SettingsNormalizationServiceTests
    {
        [DataTestMethod]
        [TestCategory("Settings")]
        [DataRow("{}")]
        [DataRow("""{"Pricing":{}}""")]
        [DataRow("""{"Pricing":{"Pickup":null,"Essence":null}}""")]
        [DataRow("""{"Pricing":{"Pickup":{},"Essence":{}}}""")]
        public void MissingPriceThresholdSettingsUseTheDefaultForEachEditor(string json)
        {
            var settings = JsonConvert.DeserializeObject<ClickItSettings>(json)!;
            new SettingsNormalizationService().Apply(settings);

            settings.Pricing.Pickup.Enabled.Should().BeFalse();
            settings.Pricing.Pickup.Unit.Should().Be("exalted");
            settings.Pricing.Pickup.ExaltedAmount.Should().Be(1m);
            settings.Pricing.Essence.Enabled.Should().BeTrue();
            settings.Pricing.Essence.Unit.Should().Be("chaos");
            settings.Pricing.Essence.ChaosAmount.Should().Be(1m);
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void PricingPreferencesRoundTripAndNormalizeWithoutLosingSeparateAmounts()
        {
            var settings = JsonConvert.DeserializeObject<ClickItSettings>("{}")!;
            settings.Pricing.Pickup.Enabled.Should().BeFalse();
            settings.Pricing = settings.Pricing with
            {
                PoE1Source = "poe2scout",
                PoE2Structure = "chaos-divine",
                Pickup = new PricingThresholdSettings { Enabled = true, Unit = "chaos", ChaosAmount = 7m, ExaltedAmount = 50m },
                Essence = new PricingThresholdSettings { Unit = "exalted", DivineAmount = 20m }
            };
            var restored = JsonConvert.DeserializeObject<ClickItSettings>(JsonConvert.SerializeObject(settings))!;
            new SettingsNormalizationService().Apply(restored);

            restored.Pricing.PoE1Source.Should().Be("poe.ninja");
            restored.Pricing.PoE2Structure.Should().Be("chaos-divine");
            restored.Pricing.Pickup.ChaosAmount.Should().Be(7m);
            restored.Pricing.Pickup.ExaltedAmount.Should().Be(50m);
            restored.Pricing.Pickup.Unit.Should().Be("chaos");
            restored.Pricing.Pickup.Enabled.Should().BeTrue();
            restored.Pricing.Essence.Unit.Should().Be("exalted");
            restored.Pricing.Essence.Enabled.Should().BeFalse();
            restored.Pricing.Essence.DivineAmount.Should().Be(10m);

            var fresh = new ClickItSettings();
            fresh.Pricing.Pickup.Enabled.Should().BeFalse();
            fresh.Pricing.Pickup.Unit.Should().Be("exalted");
            fresh.Pricing.Essence.Enabled.Should().BeTrue();
            fresh.Pricing.Essence.Unit.Should().Be("chaos");
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void PricingPreferencesIgnoreRemovedOverlaySettingWithoutLosingOtherChoices()
        {
            var settings = JsonConvert.DeserializeObject<ClickItSettings>("""{"Pricing":{"ShowGroundItemPrices":true,"PoE2PricingLeague":"Old League","PoE2Source":"poe.watch","Pickup":{"Enabled":true}}}""")!;
            new SettingsNormalizationService().Apply(settings);

            settings.Pricing.PoE2Source.Should().Be("poe.watch");
            settings.Pricing.Pickup.Enabled.Should().BeTrue();
            JsonConvert.SerializeObject(settings.Pricing).Should().NotContain("ShowGroundItemPrices");
        }

        [DataTestMethod]
        [DataRow(50, 80)]
        [DataRow(79, 80)]
        [DataRow(80, 80)]
        [DataRow(125, 125)]
        [TestCategory("Regression")]
        public void Apply_NormalizesSavedClickFrequencyMinimum(int saved, int expected)
        {
            var settings = new ClickItSettings { ClickFrequencyTarget = new(saved, 50, 250) };

            new SettingsNormalizationService().Apply(settings);

            settings.ClickFrequencyTarget.Value.Should().Be(expected);
        }

        [TestMethod]
        public void SanitizeLazyModeNearbyMonsterCount_ClampsToRange()
        {
            SettingsNormalizationService.SanitizeLazyModeNearbyMonsterCount(-5).Should().Be(0);
            SettingsNormalizationService.SanitizeLazyModeNearbyMonsterCount(0).Should().Be(0);
            SettingsNormalizationService.SanitizeLazyModeNearbyMonsterCount(87).Should().Be(87);
            SettingsNormalizationService.SanitizeLazyModeNearbyMonsterCount(200).Should().Be(200);
            SettingsNormalizationService.SanitizeLazyModeNearbyMonsterCount(500).Should().Be(200);
        }

        [TestMethod]
        public void SanitizeLazyModeNearbyMonsterDistance_ClampsToRange()
        {
            SettingsNormalizationService.SanitizeLazyModeNearbyMonsterDistance(0).Should().Be(1);
            SettingsNormalizationService.SanitizeLazyModeNearbyMonsterDistance(1).Should().Be(1);
            SettingsNormalizationService.SanitizeLazyModeNearbyMonsterDistance(42).Should().Be(42);
            SettingsNormalizationService.SanitizeLazyModeNearbyMonsterDistance(300).Should().Be(300);
            SettingsNormalizationService.SanitizeLazyModeNearbyMonsterDistance(1000).Should().Be(300);
        }

        [TestMethod]
        public void EnsureLazyModeNearbyMonsterFiltersInitialized_NormalizesAllRaritySettings()
        {
            var settings = new ClickItSettings
            {
                LazyModeNormalMonsterBlockCount = 500,
                LazyModeNormalMonsterBlockDistance = 0,
                LazyModeMagicMonsterBlockCount = -3,
                LazyModeMagicMonsterBlockDistance = 999,
                LazyModeRareMonsterBlockCount = 250,
                LazyModeRareMonsterBlockDistance = -50,
                LazyModeUniqueMonsterBlockCount = 123,
                LazyModeUniqueMonsterBlockDistance = 42,
            };

            SettingsNormalizationService.EnsureLazyModeNearbyMonsterFiltersInitialized(settings);

            settings.LazyModeNormalMonsterBlockCount.Should().Be(200);
            settings.LazyModeNormalMonsterBlockDistance.Should().Be(1);
            settings.LazyModeMagicMonsterBlockCount.Should().Be(0);
            settings.LazyModeMagicMonsterBlockDistance.Should().Be(300);
            settings.LazyModeRareMonsterBlockCount.Should().Be(200);
            settings.LazyModeRareMonsterBlockDistance.Should().Be(1);
            settings.LazyModeUniqueMonsterBlockCount.Should().Be(123);
            settings.LazyModeUniqueMonsterBlockDistance.Should().Be(42);
        }

        [TestMethod]
        public void Apply_Throws_WhenSettingsNull()
        {
            var service = new SettingsNormalizationService();

            Action act = () => service.Apply(null!);

            act.Should().Throw<ArgumentNullException>().WithParameterName("settings");
        }
    }
}
