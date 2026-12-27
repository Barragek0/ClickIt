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
        [DataRow("""{"Pricing":{"ItemGoodValue":null,"EssenceGoodValue":null,"ExpeditionGoodValue":null}}""")]
        [DataRow("""{"Pricing":{"Pickup":{},"Essence":{}}}""")]
        public void MissingPriceThresholdSettingsUseTheDefaultForEachEditor(string json)
        {
            var settings = JsonConvert.DeserializeObject<ClickItSettings>(json)!;
            new SettingsNormalizationService().Apply(settings);

            settings.Pricing.Pickup.Enabled.Should().BeFalse();
            settings.Pricing.Pickup.Unit.Should().Be("exalted");
            settings.Pricing.Pickup.ExaltedAmount.Should().Be(1m);
            settings.Pricing.Pickup.ShowPriceOverlay.Should().BeFalse();
            settings.Pricing.Essence.Enabled.Should().Be(!HostGame.IsPoE2);
            settings.Pricing.Essence.ShowPriceOverlay.Should().Be(HostGame.IsPoE2);
            settings.Pricing.Essence.Unit.Should().Be("chaos");
            settings.Pricing.Essence.ChaosAmount.Should().Be(1m);
            settings.Pricing.ItemGoodValue.Unit.Should().Be(HostGame.IsPoE2 ? "chaos" : "exalted");
            settings.Pricing.EssenceGoodValue.Unit.Should().Be("chaos");
            settings.Pricing.ExpeditionGoodValue.Unit.Should().Be("chaos");
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void PricingPreferencesRoundTripAndNormalizeWithoutLosingSeparateAmounts()
        {
            var settings = JsonConvert.DeserializeObject<ClickItSettings>("{}")!;
            settings.Pricing.Pickup.Enabled.Should().BeFalse();
            settings.Pricing.RitualPurchaseLimit.Should().Be(3000);
            settings.ClickExpeditionPathfindToRemnants.Value = true;
            settings.ClickExpeditionPlaceExplosives.Value = true;
            settings.ClickExpeditionDetonator.Value = true;
            settings.Pricing = settings.Pricing with
            {
                PoE1Source = "poe2scout",
                ExpeditionPlanValuableRoute = true,
                RitualPurchaseLimit = 3500,
                ExpeditionGoodValue = new PricingThresholdSettings { Unit = "chaos", ChaosAmount = 2.5m },
                EssenceGoodValue = new PricingThresholdSettings { Unit = "divine", DivineAmount = 3m },
                ItemGoodValue = new PricingThresholdSettings { Unit = "exalted", ExaltedAmount = 4m },
                Pickup = new PricingThresholdSettings { Enabled = true, ShowPriceOverlay = true, Unit = "chaos", ChaosAmount = 7m, ExaltedAmount = 50m },
                Essence = new PricingThresholdSettings { Unit = "exalted", DivineAmount = 20m }
            };
            var restored = JsonConvert.DeserializeObject<ClickItSettings>(JsonConvert.SerializeObject(settings))!;
            new SettingsNormalizationService().Apply(restored);

            restored.Pricing.PoE1Source.Should().Be("poe.ninja");
            restored.Pricing.ExpeditionPlanValuableRoute.Should().BeTrue();
            restored.Pricing.RitualPurchaseLimit.Should().Be(3500);
            restored.ClickExpeditionPathfindToRemnants.Value.Should().BeTrue();
            restored.ClickExpeditionPlaceExplosives.Value.Should().BeTrue();
            restored.ClickExpeditionDetonator.Value.Should().BeTrue();
            restored.Pricing.ExpeditionGoodValue.ChaosAmount.Should().Be(2.5m);
            restored.Pricing.EssenceGoodValue.DivineAmount.Should().Be(3m);
            restored.Pricing.ItemGoodValue.ExaltedAmount.Should().Be(4m);
            restored.Pricing.Pickup.ChaosAmount.Should().Be(7m);
            restored.Pricing.Pickup.ExaltedAmount.Should().Be(50m);
            restored.Pricing.Pickup.Unit.Should().Be("chaos");
            restored.Pricing.Pickup.Enabled.Should().BeTrue();
            restored.Pricing.Pickup.ShowPriceOverlay.Should().BeTrue();
            restored.Pricing.Essence.Unit.Should().Be("exalted");
            restored.Pricing.Essence.Enabled.Should().BeFalse();
            restored.Pricing.Essence.DivineAmount.Should().Be(10m);

            var fresh = new ClickItSettings();
            fresh.Pricing.ExpeditionPlanValuableRoute.Should().Be(HostGame.IsPoE2);
            fresh.Pricing.ExpeditionShowPriceOverlay.Should().Be(HostGame.IsPoE2);
            fresh.ExpeditionPriceInWindow.Value.Should().Be(HostGame.IsPoE2);
            fresh.ExpeditionPriceOnMinimap.Value.Should().Be(HostGame.IsPoE2);
            fresh.ExpeditionPriceOnRemnants.Value.Should().Be(HostGame.IsPoE2);
            fresh.ExpeditionShowExplosiveOverlay.Value.Should().Be(HostGame.IsPoE2);
            fresh.ExpeditionExplosivesInWorld.Value.Should().Be(HostGame.IsPoE2);
            fresh.ExpeditionExplosivesOnMinimap.Value.Should().Be(HostGame.IsPoE2);
            fresh.ClickExpeditionRemnants.Value.Should().Be(HostGame.IsPoE2);
            fresh.ClickExpeditionMostValuableRemnantOption.Value.Should().BeTrue();
            fresh.ClickExpeditionPathfindToRemnants.Value.Should().Be(HostGame.IsPoE2);
            fresh.ClickExpeditionPlaceExplosives.Value.Should().Be(HostGame.IsPoE2);
            fresh.ClickExpeditionDetonator.Value.Should().Be(HostGame.IsPoE2);
            fresh.Pricing.Pickup.Enabled.Should().BeFalse();
            fresh.Pricing.Pickup.Unit.Should().Be("exalted");
            fresh.Pricing.Essence.Enabled.Should().Be(!HostGame.IsPoE2);
            fresh.Pricing.Essence.Unit.Should().Be("chaos");
            fresh.Pricing.ExpeditionGoodValue.ChaosAmount.Should().Be(1m);
        }

        [DataTestMethod]
        [TestCategory("Settings")]
        [DataRow("automatic")]
        [DataRow("lower")]
        public void LegacyCurrencyStructurePreservesImplicitSpendingThresholds(string unit)
        {
            var settings = JsonConvert.DeserializeObject<ClickItSettings>($$$"""
                {"Pricing":{"PoE2Structure":"chaos-divine","Pickup":{"Unit":"{{{unit}}}","ChaosAmount":7,"ExaltedAmount":50},
                  "Essence":{"Unit":"{{{unit}}}"},"RitualDeferAndBuy":{"Unit":"{{{unit}}}"},"RitualReviewValue":{"Unit":"{{{unit}}}"},
                  "ItemGoodValue":{"Unit":"divine"},"EssenceGoodValue":{"Unit":"exalted"}}
                }
                """)!;
            new SettingsNormalizationService().Apply(settings);

            string expected = HostGame.IsPoE2 ? "chaos" : "exalted";
            settings.Pricing.Pickup.Unit.Should().Be(expected);
            settings.Pricing.Pickup.ChaosAmount.Should().Be(7m);
            settings.Pricing.Pickup.ExaltedAmount.Should().Be(50m);
            settings.Pricing.Essence.Unit.Should().Be(expected);
            settings.Pricing.RitualDeferAndBuy.Unit.Should().Be(expected);
            settings.Pricing.RitualReviewValue.Unit.Should().Be(expected);
            settings.Pricing.ItemGoodValue.Unit.Should().Be("divine");
            settings.Pricing.EssenceGoodValue.Unit.Should().Be("exalted");
            JsonConvert.SerializeObject(settings).Should().NotContain("PoE2Structure");
            settings.Pricing.Normalize().Should().Be(settings.Pricing);
        }

        [DataTestMethod]
        [TestCategory("Settings")]
        [DataRow(499, 500)]
        [DataRow(5001, 5000)]
        public void RitualPurchaseLimitClampsPersistedValues(int saved, int expected)
            => (new PricingPreferences { RitualPurchaseLimit = saved }).Normalize().RitualPurchaseLimit.Should().Be(expected);

        [TestMethod]
        [TestCategory("Settings")]
        public void ExpeditionGoodValueFiltersDefaultOffAndPersistIndependently()
        {
            var settings = new ClickItSettings();
            settings.ExpeditionRemnantsGoodValueOnly.Value.Should().BeFalse();
            settings.ExpeditionOptionGoodValueOnly.Value.Should().BeFalse();
            settings.ExpeditionRemnantsGoodValueOnly.Value = true;

            var restored = JsonConvert.DeserializeObject<ClickItSettings>(JsonConvert.SerializeObject(settings))!;
            new SettingsNormalizationService().Apply(restored);
            restored.ExpeditionRemnantsGoodValueOnly.Value.Should().BeTrue();
            restored.ExpeditionOptionGoodValueOnly.Value.Should().BeFalse();

            restored.ExpeditionRemnantsGoodValueOnly.Value = false;
            restored.ExpeditionOptionGoodValueOnly.Value = true;
            restored = JsonConvert.DeserializeObject<ClickItSettings>(JsonConvert.SerializeObject(restored))!;
            new SettingsNormalizationService().Apply(restored);
            restored.ExpeditionRemnantsGoodValueOnly.Value.Should().BeFalse();
            restored.ExpeditionOptionGoodValueOnly.Value.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void ExplicitDisabledExpeditionAndOverlayChoicesSurviveTheNewDefaults()
        {
            var settings = new ClickItSettings();
            settings.ExpeditionPriceInWindow.Value = false;
            settings.ExpeditionPriceOnMinimap.Value = true;
            settings.ExpeditionPriceOnRemnants.Value = false;
            settings.ExpeditionShowExplosiveOverlay.Value = false;
            settings.ExpeditionExplosivesInWorld.Value = false;
            settings.ExpeditionExplosivesOnMinimap.Value = true;
            settings.ClickExpeditionRemnants.Value = false;
            settings.ClickExpeditionMostValuableRemnantOption.Value = false;
            settings.ClickExpeditionPathfindToRemnants.Value = false;
            settings.ClickExpeditionPlaceExplosives.Value = false;
            settings.ClickExpeditionDetonator.Value = false;
            settings.Pricing = settings.Pricing with
            {
                ExpeditionShowPriceOverlay = false,
                ExpeditionPlanValuableRoute = false,
                Pickup = settings.Pricing.Pickup with { ShowPriceOverlay = false },
                Essence = settings.Pricing.Essence with { ShowPriceOverlay = false, Enabled = true }
            };
            var restored = JsonConvert.DeserializeObject<ClickItSettings>(JsonConvert.SerializeObject(settings))!;
            new SettingsNormalizationService().Apply(restored);
            restored.ExpeditionPriceInWindow.Value.Should().BeFalse();
            restored.ExpeditionPriceOnMinimap.Value.Should().BeTrue();
            restored.ExpeditionPriceOnRemnants.Value.Should().BeFalse();
            restored.ExpeditionShowExplosiveOverlay.Value.Should().BeFalse();
            restored.ExpeditionExplosivesInWorld.Value.Should().BeFalse();
            restored.ExpeditionExplosivesOnMinimap.Value.Should().BeTrue();
            restored.ClickExpeditionRemnants.Value.Should().BeFalse();
            restored.ClickExpeditionMostValuableRemnantOption.Value.Should().BeFalse();
            restored.ClickExpeditionPathfindToRemnants.Value.Should().BeFalse();
            restored.ClickExpeditionPlaceExplosives.Value.Should().BeFalse();
            restored.ClickExpeditionDetonator.Value.Should().BeFalse();
            restored.Pricing.ExpeditionShowPriceOverlay.Should().BeFalse();
            restored.Pricing.ExpeditionPlanValuableRoute.Should().BeFalse();
            restored.Pricing.Pickup.ShowPriceOverlay.Should().BeFalse();
            restored.Pricing.Essence.ShowPriceOverlay.Should().BeFalse();
            restored.Pricing.Essence.Enabled.Should().BeTrue();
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

        [DataTestMethod]
        [DataRow(0, 50)]
        [DataRow(50, 50)]
        [DataRow(75, 75)]
        [DataRow(150, 150)]
        [DataRow(250, 200)]
        [TestCategory("Settings")]
        public void HumanisedMovementSpeed_PersistsAndNormalizes(int saved, int expected)
        {
            var settings = new ClickItSettings { HumaniseMouseSpeedPercent = new(saved, 0, 300) };
            var restored = JsonConvert.DeserializeObject<ClickItSettings>(JsonConvert.SerializeObject(settings))!;

            new SettingsNormalizationService().Apply(restored);

            restored.HumaniseMouseSpeedPercent.Value.Should().Be(expected);
            JsonConvert.DeserializeObject<ClickItSettings>("{}")!.HumaniseMouseSpeedPercent.Value.Should().Be(100);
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
