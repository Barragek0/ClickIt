namespace ClickIt.Tests.Core.Settings
{
    [TestClass]
    public class UltimatumSettingsTests
    {
        [TestMethod]
        [TestCategory("Settings")]
        public void RewardDependentWagerProtection_DefaultsOnAndPersists()
        {
            var settings = new ClickItSettings();
            settings.ProtectUltimatumRewardsFromWagers.Value.Should().BeTrue();
            settings.ProtectUltimatumRewardsFromWagers.Value = false;
            var restored = JsonConvert.DeserializeObject<ClickItSettings>(JsonConvert.SerializeObject(settings))!;
            restored.ProtectUltimatumRewardsFromWagers.Value.Should().BeFalse();
            JsonConvert.DeserializeObject<ClickItSettings>("{}")!.ProtectUltimatumRewardsFromWagers.Value.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void UltimatumPriority_KeepsLegacyOrderAndAddsHostModifiers()
        {
            var settings = new ClickItSettings { UltimatumModifierPriority = ["Ruin", "Stormcaller Runes"] };
            if (HostGame.IsPoE2)
                settings.PoE2UltimatumModifierPriority.Clear();
            IReadOnlyList<string> priority = settings.GetUltimatumModifierPriority();
            if (HostGame.IsPoE2)
                priority[0].Should().Be("Stormcaller Runes");
            else
                priority.Take(2).Should().Equal("Ruin", "Stormcaller Runes");
            priority.Contains("Reduced Resistances").Should().Be(HostGame.IsPoE2);
            UltimatumModifiersConstants.IsModifierAvailable("Ruin").Should().Be(!HostGame.IsPoE2);
        }

        [TestMethod]
        public void UltimatumPriority_DefaultsToAllKnownModifiers()
        {
            var settings = new ClickItSettings();

            var priorities = settings.GetUltimatumModifierPriority();

            priorities.Should().HaveCount(HostGame.IsPoE2 ? UltimatumModifiersConstants.PoE2DefaultPriority.Length : UltimatumModifiersConstants.AllModifierNames.Length);
            if (!HostGame.IsPoE2)
                priorities.Should().Contain(["Choking Miasma", "Ruin"]);
            priorities.Should().Contain("Stormcaller Runes");
        }

        [TestMethod]
        public void UltimatumPriority_SanitizesUnknownAndDuplicateEntries()
        {
            var settings = new ClickItSettings
            {
                UltimatumModifierPriority = new List<string>
                {
                    "Stormcaller Runes",
                    "Unknown Modifier",
                    "Stormcaller Runes"
                }
            };

            var priorities = settings.GetUltimatumModifierPriority();

            priorities.Should().Contain("Stormcaller Runes");
            priorities.Should().NotContain("Unknown Modifier");
            priorities.Count.Should().Be(priorities.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }

        [TestMethod]
        public void UltimatumTakeRewardTable_DefaultsToContinueAllAndTakeRewardNone()
        {
            var settings = new ClickItSettings();

            settings.ClickUltimatumTakeRewardButton.Value.Should().BeTrue();
            settings.GetUltimatumTakeRewardModifierNames().Should().BeEmpty();
            settings.UltimatumContinueModifierNames.Should().HaveCount(UltimatumModifiersConstants.AllModifierNamesWithStages.Length);
        }

        [TestMethod]
        public void ShouldTakeRewardForGruelingGauntletModifier_MatchesExactAndTieredBaseEntries()
        {
            var settings = new ClickItSettings
            {
                UltimatumTakeRewardModifierNames = new HashSet<string>(new[] { "Restless Ground", "Ruin II" }, StringComparer.OrdinalIgnoreCase),
                UltimatumContinueModifierNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            };

            settings.ShouldTakeRewardForGruelingGauntletModifier("Restless Ground IV").Should().BeTrue();
            settings.ShouldTakeRewardForGruelingGauntletModifier("Ruin II").Should().BeTrue();
            settings.ShouldTakeRewardForGruelingGauntletModifier("Ruin IV").Should().BeFalse();
        }

        [TestMethod]
        public void ShouldTakeRewardForGruelingGauntletModifier_MatchesBaseInGameNameToTierOneTableEntry()
        {
            var settings = new ClickItSettings
            {
                UltimatumTakeRewardModifierNames = new HashSet<string>(new[] { "Ruin I" }, StringComparer.OrdinalIgnoreCase),
                UltimatumContinueModifierNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            };

            settings.ShouldTakeRewardForGruelingGauntletModifier("Ruin").Should().BeTrue();
            settings.ShouldTakeRewardForGruelingGauntletModifier("Stalking Ruin").Should().BeFalse();
        }

        [TestMethod]
        public void UltimatumClickModes_SplitTogglesCanBeEnabledIndependently()
        {
            var settings = new ClickItSettings();

            settings.ClickInitialUltimatum.Value = true;
            settings.IsInitialUltimatumClickEnabled().Should().BeTrue();
            settings.IsOtherUltimatumClickEnabled().Should().BeFalse();

            settings.ClickInitialUltimatum.Value = false;
            settings.ClickUltimatumChoices.Value = true;
            settings.IsInitialUltimatumClickEnabled().Should().BeFalse();
            settings.IsOtherUltimatumClickEnabled().Should().BeTrue();
            settings.ClickUltimatumChoices.Value.Should().BeTrue();
        }

        [TestMethod]
        public void UltimatumPriority_PersistsOrderAcrossJsonRoundTrip()
        {
            var settings = new ClickItSettings
            {
                UltimatumModifierPriority = new List<string>
                {
                    "Ruin",
                    "Choking Miasma",
                    "Stormcaller Runes"
                }
            };

            if (HostGame.IsPoE2)
                settings.PoE2UltimatumModifierPriority = ["Stormcaller Runes", "Wager of Rarity"];

            string json = JsonConvert.SerializeObject(settings);
            var restored = JsonConvert.DeserializeObject<ClickItSettings>(json);

            restored.Should().NotBeNull();
            var priorities = restored!.GetUltimatumModifierPriority();
            if (HostGame.IsPoE2)
                priorities[0].Should().Be("Stormcaller Runes");
            else
                priorities.Take(3).Should().Equal("Ruin", "Choking Miasma", "Stormcaller Runes");
        }
    }
}
