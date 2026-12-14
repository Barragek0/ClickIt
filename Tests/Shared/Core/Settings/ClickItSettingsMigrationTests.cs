namespace ClickIt.Tests.Core.Settings
{
    [TestClass]
    public class ClickItSettingsMigrationTests
    {
        [TestMethod]
        [TestCategory("Settings")]
        public void LegacyOrdinaryPreferences_PreserveHiddenSavedValuesAndNewDefaults()
        {
            const string legacy = """
                {
                    "DebugMode": { "Value": true },
                    "LogMessages": { "Value": true },
                    "AlertSoundVolume": { "Value": 23 },
                    "FutureOrdinaryPreference": "unused"
                }
                """;
            var settings = JsonConvert.DeserializeObject<ClickItSettings>(legacy)!;

            settings.DebugMode.Value.Should().BeTrue();
            settings.LogMessages.Value.Should().BeTrue();
            settings.AlertSoundVolume.Value.Should().Be(23);
            settings.DebugWindowVisible.Value.Should().BeFalse();
            var restored = JsonConvert.DeserializeObject<ClickItSettings>(JsonConvert.SerializeObject(settings))!;
            restored.DebugMode.Value.Should().BeTrue();
            restored.LogMessages.Value.Should().BeTrue();
            restored.AlertSoundVolume.Value.Should().Be(23);
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void AllowMouseInputWhilePaused_DefaultsOffAndPreservesSavedOptIn()
        {
            var settings = JsonConvert.DeserializeObject<ClickItSettings>("{}")!;
            settings.AllowMouseInputWhilePaused.Value.Should().BeFalse();

            settings.AllowMouseInputWhilePaused.Value = true;
            string json = JsonConvert.SerializeObject(settings);
            JsonConvert.DeserializeObject<ClickItSettings>(json)!.AllowMouseInputWhilePaused.Value.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void SettingsWithoutDelveRevealOptions_UseTheNewDefaults()
        {
            var settings = JsonConvert.DeserializeObject<ClickItSettings>("{}")!;

            settings.RevealDelveMap.Value.Should().BeFalse();
            settings.ShowDelveTargetRoutes.Value.Should().BeTrue();
            settings.RevealDelveFracturedWalls.Value.Should().BeFalse();
            settings.ShowDelveTargetNodeCounts.Value.Should().BeTrue();
            settings.ShowDelveTargetRouteNodes.Value.Should().BeTrue();
            settings.AvoidDelveStonewoodHollow.Value.Should().BeTrue();
            settings.AvoidDelveAzurite3.Value.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void AvoidDelveStonewoodHollow_RestoresSavedOptOut()
        {
            ClickItSettings settings = new();
            settings.AvoidDelveStonewoodHollow.Value = false;

            string json = JsonConvert.SerializeObject(settings);
            JsonConvert.DeserializeObject<ClickItSettings>(json)!.AvoidDelveStonewoodHollow.Value.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void AvoidDelveAzurite3_RestoresSavedOptIn()
        {
            ClickItSettings settings = new();
            settings.AvoidDelveAzurite3.Value = true;

            string json = JsonConvert.SerializeObject(settings);
            JsonConvert.DeserializeObject<ClickItSettings>(json)!.AvoidDelveAzurite3.Value.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void DelveTargetRouteNodes_RestoresSavedOptOut()
        {
            var settings = new ClickItSettings();
            settings.ShowDelveTargetRouteNodes.Value = false;

            string json = JsonConvert.SerializeObject(settings);
            JsonConvert.DeserializeObject<ClickItSettings>(json)!.ShowDelveTargetRouteNodes.Value.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void DelveTargetNodeCounts_RestoresSavedOptOut()
        {
            var settings = new ClickItSettings();
            settings.ShowDelveTargetNodeCounts.Value = false;

            string json = JsonConvert.SerializeObject(settings);
            JsonConvert.DeserializeObject<ClickItSettings>(json)!.ShowDelveTargetNodeCounts.Value.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Settings")]
        [DataRow(false, true)]
        [DataRow(true, false)]
        public void OlderDelveSettings_LoadSavedTogglesAndIgnoreObsoleteOptions(bool reveal, bool green)
        {
            string json = JsonConvert.SerializeObject(new
            {
                RevealDelveMap = new ToggleNode(reveal),
                ShowDelveTargetRoutes = new ToggleNode(green),
                IncludeNearbyDelveTargets = new ToggleNode(green),
                ShowDelveHiddenConnections = new ToggleNode(false),
                DelveRevealModesIndependent = true
            });
            var settings = JsonConvert.DeserializeObject<ClickItSettings>(json)!;

            settings.ShowDelveTargetRoutes.Value.Should().Be(green);
            settings.RevealDelveMap.Value.Should().Be(reveal);
            settings.RevealDelveFracturedWalls.Value.Should().BeFalse();
            settings.CombineDelveTargetRoutes.Value.Should().Be(green);
            settings.AvoidDelveTimeLostCavern.Value.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void ChestSettlementDistance_DefaultsToSeventy_AndPreservesSavedValue()
        {
            var settings = new ClickItSettings();
            settings.AllowNearbyMechanicsWhileWaitingForChestDropsToSettleDistance.Value = 35;
            string json = JsonConvert.SerializeObject(settings);

            JsonConvert.DeserializeObject<ClickItSettings>("{}")!.AllowNearbyMechanicsWhileWaitingForChestDropsToSettleDistance.Value.Should().Be(70);
            JsonConvert.DeserializeObject<ClickItSettings>(json)!.AllowNearbyMechanicsWhileWaitingForChestDropsToSettleDistance.Value.Should().Be(35);
        }

        [TestMethod]
        public void NearbyMonsterDistances_DefaultToFifty_AndPreserveSavedValues()
        {
            var settings = JsonConvert.DeserializeObject<ClickItSettings>("{\"LazyModeNormalMonsterBlockDistance\":17}");
            settings.Should().NotBeNull();
            settings!.LazyModeNormalMonsterBlockDistance.Should().Be(17);
            settings.LazyModeMagicMonsterBlockDistance.Should().Be(50);
            settings.LazyModeRareMonsterBlockDistance.Should().Be(50);
            settings.LazyModeUniqueMonsterBlockDistance.Should().Be(50);
            new ClickItSettings().LazyModeNormalMonsterBlockDistance.Should().Be(50);
        }

        [TestMethod]
        public void LegacyJsonWithoutVersion_IsMigrated()
        {
            const string legacyJson = "{\"UltimatumModifierPriority\":[\"Ruin\",\"Choking Miasma\"]}";

            var restored = JsonConvert.DeserializeObject<ClickItSettings>(legacyJson);

            restored.Should().NotBeNull();
            restored!.UltimatumModifierPriority.Take(2).Should().Equal("Ruin", "Choking Miasma");
            if (HostGame.IsPoE2)
                restored.GetUltimatumModifierPriority().Should().NotContain("Ruin");
            else
                restored.GetUltimatumModifierPriority().Take(2).Should().Equal("Ruin", "Choking Miasma");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void LegacyUltimatumOrder_MigratesAvailableModifiersWithoutChangingSavedPoe1Order()
        {
            const string legacyJson = "{\"UltimatumModifierPriority\":[\"Ruin\",\"Stormcaller Runes\",\"Drought\"]}";
            var restored = JsonConvert.DeserializeObject<ClickItSettings>(legacyJson)!;

            restored.UltimatumModifierPriority.Take(3).Should().Equal("Ruin", "Stormcaller Runes", "Drought");
            if (HostGame.IsPoE2)
                restored.GetUltimatumModifierPriority().Take(2).Should().Equal("Stormcaller Runes", "Drought");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PreviousPoe2AutomaticPriority_UsesNewPoe2Defaults()
        {
            if (!HostGame.IsPoE2)
                return;
            string[] previousDefaults = UltimatumModifiersConstants.AllModifierNames
                .Where(name => !name.StartsWith("Wager of ", StringComparison.OrdinalIgnoreCase)).ToArray();
            string json = JsonConvert.SerializeObject(new { UltimatumModifierPriority = previousDefaults });
            var restored = JsonConvert.DeserializeObject<ClickItSettings>(json)!;

            restored.GetUltimatumModifierPriority().Should().Equal(UltimatumModifiersConstants.PoE2DefaultPriority);
            restored.UltimatumModifierPriority.Should().Equal(previousDefaults);
        }

        [TestMethod]
        public void LegacyJson_NormalizesLazyModeNearbyMonsterBounds()
        {
            const string legacyJson = "{\"LazyModeNormalMonsterBlockCount\":999,\"LazyModeNormalMonsterBlockDistance\":-15}";

            var restored = JsonConvert.DeserializeObject<ClickItSettings>(legacyJson);

            restored.Should().NotBeNull();
            restored!.LazyModeNormalMonsterBlockCount.Should().Be(200);
            restored.LazyModeNormalMonsterBlockDistance.Should().Be(1);
        }

        [TestMethod]
        public void UiState_IsTransient_AndNotSerialized()
        {
            var settings = new ClickItSettings();
            const string searchToken = "__ui_search_token_sentinel__";
            const string errorToken = "__ui_error_token_sentinel__";
            settings.UiState.ItemTypeSearchFilter = searchToken;
            settings.UiState.LastSettingsUiError = errorToken;

            string json = JsonConvert.SerializeObject(settings);

            json.Should().NotContain("\"UiState\"");
            json.Should().NotContain(searchToken);
            json.Should().NotContain(errorToken);
        }
    }
}
