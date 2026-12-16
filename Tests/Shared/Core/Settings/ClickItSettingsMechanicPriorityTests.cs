namespace ClickIt.Tests.Core.Settings
{
    [TestClass]
    public class MechanicPrioritySettingsTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void ResetMechanicPriorityDefaults_RebuildsEveryDistanceWithCaseInsensitiveKeys()
        {
            var settings = new ClickItSettings();
            settings.MechanicPriorityIgnoreDistanceWithinById["custom"] = 7;

            SettingsDefaultsService.ResetMechanicPriorityDefaults(settings);

            settings.MechanicPriorityIgnoreDistanceWithinById.Keys.Should().BeEquivalentTo(MechanicPriorityCatalog.Ids);
            settings.MechanicPriorityIgnoreDistanceWithinById.Should().NotContainKey("custom");
            foreach (string id in MechanicPriorityCatalog.Ids)
                settings.MechanicPriorityIgnoreDistanceWithinById[id.ToUpperInvariant()]
                    .Should().Be(ClickItSettings.MechanicIgnoreDistanceWithinDefault);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void MechanicPriorityCatalog_IndexesEveryEntryCaseInsensitively()
        {
            MechanicPriorityCatalog.EntriesById.Should().HaveCount(MechanicPriorityCatalog.Entries.Length);
            MechanicPriorityCatalog.Ids.Should().HaveCount(MechanicPriorityCatalog.Entries.Length);
            foreach (MechanicPriorityEntry entry in MechanicPriorityCatalog.Entries)
            {
                MechanicPriorityCatalog.EntriesById[entry.Id.ToUpperInvariant()].Should().BeSameAs(entry);
                MechanicPriorityCatalog.Ids.Should().Contain(entry.Id.ToUpperInvariant());
            }
        }

        [TestMethod]
        public void MechanicPriority_DefaultsContainAllKnownMechanics()
        {
            var settings = new ClickItSettings();

            var priorities = settings.GetMechanicPriorityOrder();
            var ignoreDistanceWithinById = settings.GetMechanicPriorityIgnoreDistanceWithinById();

            priorities.Should().Contain("basic-chests");
            priorities.Should().Contain("league-chests");
            priorities.Should().Contain("doors");
            priorities.Should().Contain("levers");
            priorities.Should().Contain("betrayal");
            priorities.Should().Contain("sanctum");
            priorities.Should().Contain("essences");
            priorities.Should().Contain("altars-searing-exarch");
            priorities.Should().Contain("ultimatum-initial-overlay");
            priorities.Should().Contain("shrines");
            priorities.Should().Contain("strongboxes");
            priorities.Should().Contain("items");
            priorities.Should().Contain("delve-sulphite-veins");
            priorities.Should().Contain("settlers-crimson-iron");
            var priorityList = priorities.ToList();
            priorityList.IndexOf("shrines").Should().BeLessThan(priorityList.IndexOf("items"));
            priorities.Count.Should().Be(priorities.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            ignoreDistanceWithinById.Keys.Should().Contain(priorities);
            ignoreDistanceWithinById.Values.Should().OnlyContain(v => v == 100);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void MechanicPriority_MergesSavedRowsAtFirstPositionAndKeepsTheirDistanceSettings()
        {
            var settings = new ClickItSettings
            {
                MechanicPriorityOrder = [MechanicIds.UltimatumSoulCores, MechanicIds.Items, MechanicIds.UltimatumWindow, MechanicIds.RitualCompleted, MechanicIds.RitualInitiate],
                MechanicPriorityIgnoreDistanceIds = new(StringComparer.OrdinalIgnoreCase) { MechanicIds.UltimatumWindow },
                MechanicPriorityIgnoreDistanceWithinById = new(StringComparer.OrdinalIgnoreCase)
                {
                    [MechanicIds.UltimatumInitialOverlay] = 100,
                    [MechanicIds.UltimatumSoulCores] = 175
                }
            };
            var priorities = settings.GetMechanicPriorityOrder();
            priorities.Take(3).Should().Equal(MechanicIds.UltimatumInitialOverlay, MechanicIds.Items, MechanicIds.RitualInitiate);
            priorities.Should().NotContain(MechanicIds.UltimatumWindow).And.NotContain(MechanicIds.RitualCompleted);
            settings.GetMechanicPriorityIgnoreDistanceIds().Should().Contain(MechanicIds.UltimatumInitialOverlay);
            settings.GetMechanicPriorityIgnoreDistanceWithinById()[MechanicIds.UltimatumInitialOverlay].Should().Be(175);
        }

        [TestMethod]
        public void MechanicPriority_SanitizesUnknownAndDuplicateEntries()
        {
            var settings = new ClickItSettings
            {
                MechanicPriorityOrder = new List<string>
                {
                    "essences",
                    "unknown-mechanic",
                    "essences"
                },
                MechanicPriorityIgnoreDistanceIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "essences",
                    "unknown-mechanic"
                },
                MechanicPriorityIgnoreDistanceWithinById = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    ["essences"] = 999,
                    ["unknown-mechanic"] = 50
                }
            };

            var priorities = settings.GetMechanicPriorityOrder();
            var ignoreDistance = settings.GetMechanicPriorityIgnoreDistanceIds();
            var ignoreDistanceWithinById = settings.GetMechanicPriorityIgnoreDistanceWithinById();

            priorities.Should().Contain("essences");
            priorities.Should().NotContain("unknown-mechanic");
            priorities.Count.Should().Be(priorities.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            ignoreDistance.Should().Contain("essences");
            ignoreDistance.Should().NotContain("unknown-mechanic");
            ignoreDistanceWithinById.Should().ContainKey("essences");
            ignoreDistanceWithinById["essences"].Should().Be(500);
            ignoreDistanceWithinById.Should().NotContainKey("unknown-mechanic");
        }

        [TestMethod]
        public void MechanicPriority_PersistsOrderAndIgnoreDistanceAcrossJsonRoundTrip()
        {
            var settings = new ClickItSettings
            {
                MechanicPriorityOrder = new List<string>
                {
                    "essences",
                    "ultimatum",
                    "items"
                },
                MechanicPriorityIgnoreDistanceIds = new HashSet<string>(new[] { "essences", "ultimatum" }, StringComparer.OrdinalIgnoreCase),
                MechanicPriorityIgnoreDistanceWithinById = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    ["essences"] = 75,
                    ["ultimatum"] = 125
                }
            };

            string json = JsonConvert.SerializeObject(settings);
            var restored = JsonConvert.DeserializeObject<ClickItSettings>(json);

            restored.Should().NotBeNull();

            var priorities = restored!.GetMechanicPriorityOrder();
            var ignoreDistance = restored.GetMechanicPriorityIgnoreDistanceIds();
            var ignoreDistanceWithinById = restored.GetMechanicPriorityIgnoreDistanceWithinById();

            priorities[0].Should().Be("essences");
            priorities.Should().ContainInOrder("essences", "ultimatum-initial-overlay", "items");
            ignoreDistance.Should().Contain("essences");
            ignoreDistance.Should().Contain("ultimatum-initial-overlay");
            ignoreDistanceWithinById["essences"].Should().Be(75);
            ignoreDistanceWithinById["ultimatum-initial-overlay"].Should().Be(125);
        }

        [TestMethod]
        public void MechanicPriority_MigratesLegacyJsonWithoutOverwritingPrioritySettings()
        {
            const string legacyJson = "{\"MechanicPriorityOrder\":[\"altars\",\"ultimatum\",\"essences\",\"items\",\"shrines\"],\"MechanicPriorityIgnoreDistanceIds\":[\"ultimatum\"],\"MechanicPriorityDistancePenalty\":{\"Value\":25}}";

            var restored = JsonConvert.DeserializeObject<ClickItSettings>(legacyJson);

            restored.Should().NotBeNull();

            var priorities = restored!.GetMechanicPriorityOrder();
            var ignoreDistance = restored.GetMechanicPriorityIgnoreDistanceIds();
            var ignoreDistanceWithinById = restored.GetMechanicPriorityIgnoreDistanceWithinById();

            priorities.Should().ContainInOrder(
                "altars-searing-exarch",
                "ultimatum-initial-overlay",
                "essences",
                "items",
                "shrines");
            ignoreDistance.Should().Contain("ultimatum-initial-overlay");
            ignoreDistanceWithinById["ultimatum-initial-overlay"].Should().Be(100);
            ignoreDistanceWithinById["items"].Should().Be(100);
        }

        [TestMethod]
        public void MechanicPriority_MigratesLegacySettlersOreIds_ToGroupedSettlersId()
        {
            const string legacyJson = "{\"MechanicPriorityOrder\":[\"settlers-ore\",\"items\"],\"MechanicPriorityIgnoreDistanceIds\":[\"settlers-ore\"],\"MechanicPriorityIgnoreDistanceWithinById\":{\"settlers-ore\":90}}";

            var restored = JsonConvert.DeserializeObject<ClickItSettings>(legacyJson);

            restored.Should().NotBeNull();

            var priorities = restored!.GetMechanicPriorityOrder();
            var ignoreDistance = restored.GetMechanicPriorityIgnoreDistanceIds();
            var ignoreDistanceWithinById = restored.GetMechanicPriorityIgnoreDistanceWithinById();

            priorities.Should().ContainInOrder(
                "settlers-crimson-iron",
                "items");

            ignoreDistance.Should().Contain("settlers-crimson-iron");

            ignoreDistanceWithinById["settlers-crimson-iron"].Should().Be(90);
        }

        [TestMethod]
        public void MechanicsSubmenuLogic_GroundAzuriteIsImmediatelyAfterAzuriteVeins()
        {
            ClickItSettings settings = new();
            var ids = settings.GetMechanicTableEntries().Select(entry => entry.Id).ToList();
            int veinsIndex = ids.IndexOf(MechanicIds.DelveAzuriteVeins);
            veinsIndex.Should().BeGreaterThanOrEqualTo(0);
            ids[veinsIndex + 1].Should().Be(MechanicIds.DelveAzuriteOnGround);
            settings.ClickAzuriteOnGround.Value.Should().BeTrue();
        }

        [TestMethod]
        public void MechanicsSubmenuLogic_LeftAndRightColumnRenderingFollowNodeValue()
        {
            var settings = new ClickItSettings();

            IReadOnlyList<MechanicToggleTableEntry> entries = settings.GetMechanicTableEntries();
            MechanicToggleTableEntry ritualCompletedEntry = entries.First(entry =>
                string.Equals(entry.Id, MechanicIds.RitualCompleted, StringComparison.Ordinal));

            settings.ClickRitualCompleted.Value = true;
            ClickItSettings.ShouldRenderMechanicEntry(ritualCompletedEntry, false, string.Empty).Should().BeTrue();
            ClickItSettings.ShouldRenderMechanicEntry(ritualCompletedEntry, true, string.Empty).Should().BeFalse();

            settings.ClickRitualCompleted.Value = false;
            ClickItSettings.ShouldRenderMechanicEntry(ritualCompletedEntry, false, string.Empty).Should().BeFalse();
            ClickItSettings.ShouldRenderMechanicEntry(ritualCompletedEntry, true, string.Empty).Should().BeTrue();
        }

        [TestMethod]
        public void MechanicsSubmenuLogic_GroupToggleUpdatesUnderlyingMechanicStates()
        {
            var settings = new ClickItSettings();
            settings.ClickRitualInitiate.Value = true;
            settings.ClickRitualCompleted.Value = true;

            IReadOnlyList<MechanicToggleTableEntry> entries = settings.GetMechanicTableEntries();
            ClickItSettings.SetMechanicGroupState("ritual-altars", entries, false);

            settings.ClickRitualInitiate.Value.Should().BeFalse();
            settings.ClickRitualCompleted.Value.Should().BeFalse();
        }

        [TestMethod]
        public void MechanicsSubmenuLogic_DoorsGroupToggleUpdatesUnderlyingDoorStates()
        {
            var settings = new ClickItSettings();
            settings.ClickDoors.Value = true;
            settings.ClickHeistDoors.Value = true;
            settings.ClickAlvaTempleDoors.Value = true;

            IReadOnlyList<MechanicToggleTableEntry> entries = settings.GetMechanicTableEntries();
            ClickItSettings.SetMechanicGroupState("doors", entries, false);

            settings.ClickDoors.Value.Should().BeFalse();
            settings.ClickHeistDoors.Value.Should().BeTrue();
            settings.ClickAlvaTempleDoors.Value.Should().BeFalse();
        }

        [TestMethod]
        public void MechanicsSubmenuLogic_HeistGroupToggleUpdatesUnderlyingHeistStates()
        {
            var settings = new ClickItSettings();
            settings.ClickHeistDoors.Value = true;
            settings.ClickHeistSecureLocker.Value = true;
            settings.ClickHeistSecureRepository.Value = true;
            settings.ClickHeistHazards.Value = true;

            IReadOnlyList<MechanicToggleTableEntry> entries = settings.GetMechanicTableEntries();
            ClickItSettings.SetMechanicGroupState("heist", entries, false);

            settings.ClickHeistDoors.Value.Should().BeFalse();
            settings.ClickHeistSecureLocker.Value.Should().BeFalse();
            settings.ClickHeistSecureRepository.Value.Should().BeFalse();
            settings.ClickHeistHazards.Value.Should().BeFalse();
        }

        [TestMethod]
        public void MechanicsSubmenuLogic_TableEntriesContainSingleItemsEssencesAndStrongboxesRows()
        {
            var settings = new ClickItSettings();

            IReadOnlyList<MechanicToggleTableEntry> entries = settings.GetMechanicTableEntries();

            entries.Count(entry => string.Equals(entry.Id, MechanicIds.Items, StringComparison.Ordinal)).Should().Be(1);
            entries.Count(entry => string.Equals(entry.Id, MechanicIds.Essences, StringComparison.Ordinal)).Should().Be(1);
            entries.Count(entry => string.Equals(entry.Id, MechanicIds.Strongboxes, StringComparison.Ordinal)).Should().Be(1);
        }

    }
}
