namespace ClickIt.Tests.Features.Essence
{
    [TestClass]
    public class EssenceCorruptionTableTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void EssenceCatalogs_PreserveTierOrderWithinEachEssence()
        {
            ClickItSettings.EssenceAllTableNames.Take(3).Should().Equal(
                "Screaming Essence of Greed", "Shrieking Essence of Greed", "Deafening Essence of Greed");
            ClickItSettings.PoE2EssenceAllNames.Take(4).Should().Equal(
                "Lesser Essence of Abrasion", "Essence of Abrasion", "Greater Essence of Abrasion", "Perfect Essence of Abrasion");
            ClickItSettings.PoE2EssenceTableNames.Take(3).Should().Equal(
                "Essence of Abrasion", "Greater Essence of Abrasion", "Perfect Essence of Abrasion");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void CorruptionSelectionPair_RemainsCoherentWhileEssencesMove()
        {
            var settings = new ClickItSettings();
            SettingsDefaultsService.EnsureEssenceCorruptionFiltersInitialized(settings);
            var panel = new EssenceCorruptionPanelRenderer(settings);
            MethodInfo move = typeof(EssenceCorruptionPanelRenderer).GetMethod("MoveEssence", BindingFlags.Instance | BindingFlags.NonPublic)!;
            string name = ClickItSettings.GetEssenceTableNames(HostGame.IsPoE2)[0];
            move.Invoke(panel, [name, true]);

            Parallel.Invoke(
                () =>
                {
                    for (int i = 0; i < 300; i++)
                    {
                        if (i % 10 == 0)
                            SettingsDefaultsService.ResetEssenceCorruptionDefaults(settings);
                        move.Invoke(panel, [name, false]);
                        move.Invoke(panel, [name, true]);
                    }
                },
                () =>
                {
                    for (int i = 0; i < 600; i++)
                    {
                        var pair = settings.GetEssenceCorruptionSelections();
                        (pair.Corrupt.Contains(name) ^ pair.DontCorrupt.Contains(name)).Should().BeTrue();
                        _ = EssenceService.HasCorruptionSelection(settings);
                    }
                });

            settings.EssenceCorruptNames.Should().Contain(name);
            settings.EssenceDontCorruptNames.Should().NotContain(name);
        }

        [TestMethod]
        public void Defaults_ContainOnlyScreamingShriekingAndDeafeningEssences()
        {
            var settings = new ClickItSettings();

            if (HostGame.IsPoE2)
            {
                settings.EssenceCorruptNames.Should().BeEquivalentTo(ClickItSettings.PoE2DefaultCorruptEssences);
                settings.EssenceDontCorruptNames.Should().NotIntersectWith(settings.EssenceCorruptNames);
                settings.EssenceCorruptNames.Concat(settings.EssenceDontCorruptNames).Should().BeEquivalentTo(ClickItSettings.PoE2EssenceTableNames);
                return;
            }
            settings.EssenceCorruptNames.Should().OnlyContain(x => x.StartsWith("Screaming Essence of ", StringComparison.OrdinalIgnoreCase)
                || x.StartsWith("Shrieking Essence of ", StringComparison.OrdinalIgnoreCase)
                || x.StartsWith("Deafening Essence of ", StringComparison.OrdinalIgnoreCase));
            settings.EssenceDontCorruptNames.Should().OnlyContain(x => x.StartsWith("Screaming Essence of ", StringComparison.OrdinalIgnoreCase)
                || x.StartsWith("Shrieking Essence of ", StringComparison.OrdinalIgnoreCase)
                || x.StartsWith("Deafening Essence of ", StringComparison.OrdinalIgnoreCase));
        }

        [TestMethod]
        public void Defaults_CorruptMeds_AndDontCorruptEverythingElse()
        {
            var settings = new ClickItSettings();

            if (HostGame.IsPoE2)
            {
                settings.GetCorruptEssenceNames().Should().Contain("Greater Essence of Battle")
                    .And.Contain("Greater Essence of Sorcery").And.Contain("Perfect Essence of Insulation")
                    .And.Contain("Perfect Essence of Ice").And.Contain("Perfect Essence of Grounding")
                    .And.Contain("Perfect Essence of Alacrity").And.Contain("Perfect Essence of the Mind");
                settings.EssenceDontCorruptNames.Should().Contain("Perfect Essence of Battle")
                    .And.Contain("Perfect Essence of Sorcery").And.Contain("Perfect Essence of Abrasion")
                    .And.Contain("Greater Essence of Abrasion");
                return;
            }

            var corrupt = settings.GetCorruptEssenceNames();
            corrupt.Should().Contain("Screaming Essence of Misery");
            corrupt.Should().Contain("Screaming Essence of Envy");
            corrupt.Should().Contain("Screaming Essence of Dread");
            corrupt.Should().Contain("Screaming Essence of Scorn");
            corrupt.Should().Contain("Shrieking Essence of Misery");
            corrupt.Should().Contain("Shrieking Essence of Envy");
            corrupt.Should().Contain("Shrieking Essence of Dread");
            corrupt.Should().Contain("Shrieking Essence of Scorn");
            corrupt.Should().Contain("Deafening Essence of Misery");
            corrupt.Should().Contain("Deafening Essence of Envy");
            corrupt.Should().Contain("Deafening Essence of Dread");
            corrupt.Should().Contain("Deafening Essence of Scorn");

            corrupt.Should().HaveCount(12);
            settings.EssenceDontCorruptNames.Should().HaveCount(48);
            settings.EssenceDontCorruptNames.Should().NotIntersectWith(corrupt);
        }

        [TestMethod]
        public void CorruptAndDontCorruptLists_TogetherCoverAllConfiguredEssences()
        {
            var settings = new ClickItSettings();

            var allConfigured = settings.EssenceCorruptNames
                .Concat(settings.EssenceDontCorruptNames)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            allConfigured.Should().HaveCount(HostGame.IsPoE2 ? 57 : 60);
        }

        [TestMethod]
        public void EssenceCorruption_RoundTrip_PreservesMovedEntries()
        {
            var settings = new ClickItSettings();

            string movedToDontCorrupt = HostGame.IsPoE2 ? "Greater Essence of Flames" : "Screaming Essence of Misery";
            string movedToCorrupt = HostGame.IsPoE2 ? "Perfect Essence of Enhancement" : "Screaming Essence of Greed";
            settings.EssenceCorruptNames.Add(movedToDontCorrupt);
            settings.EssenceDontCorruptNames.Remove(movedToDontCorrupt);

            settings.EssenceCorruptNames.Remove(movedToDontCorrupt);
            settings.EssenceDontCorruptNames.Add(movedToDontCorrupt);

            settings.EssenceDontCorruptNames.Remove(movedToCorrupt);
            settings.EssenceCorruptNames.Add(movedToCorrupt);

            string json = JsonConvert.SerializeObject(settings);
            var restored = JsonConvert.DeserializeObject<ClickItSettings>(json);

            restored.Should().NotBeNull();
            restored!.EssenceCorruptNames.Should().Contain(movedToCorrupt);
            restored.EssenceCorruptNames.Should().NotContain(movedToDontCorrupt);
            restored.EssenceDontCorruptNames.Should().Contain(movedToDontCorrupt);
            restored.EssenceDontCorruptNames.Should().NotContain(movedToCorrupt);
        }
    }
}
