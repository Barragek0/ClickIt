namespace ClickIt.Tests.Core.Settings
{
    [TestClass]
    public class MechanicPriorityLegacyNormalizerTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void Normalize_ExpandsLegacyIdsAndDeduplicatesCaseInsensitively()
        {
            var settings = new ClickItSettings
            {
                MechanicPriorityIgnoreDistanceIds = new HashSet<string>(StringComparer.Ordinal)
                {
                    "ultimatum", "ULTIMATUM", MechanicIds.UltimatumWindow, " ", "shrines"
                }
            };

            MechanicPriorityLegacyNormalizer.Normalize(settings);

            settings.MechanicPriorityIgnoreDistanceIds.Should().BeEquivalentTo(new[]
            {
                MechanicIds.UltimatumInitialOverlay, "shrines"
            });
            settings.MechanicPriorityIgnoreDistanceIds.Contains("SHRINES").Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void Normalize_MatchesOriginalSetConstructionForLegacyAndInvalidIds()
        {
            string[][] cases =
            [
                [],
                [null!, "", "  "],
                ["altars", "ULTIMATUM", "sulphite-veins", "azurite-veins", "delve-spawners", "settlers-ore"],
                ["shrines", "SHRINES", MechanicIds.HeistDoors, MechanicIds.Doors, "unknown"]
            ];
            foreach (string[] input in cases)
            {
                HashSet<string> original = new(input, StringComparer.Ordinal);
                HashSet<string> expected = new(StringComparer.OrdinalIgnoreCase);
                foreach (string id in original)
                    foreach (string expanded in MechanicPriorityLegacyNormalizer.ExpandLegacyMechanicId(id))
                        if (!string.IsNullOrWhiteSpace(expanded))
                            expected.Add(expanded);

                var settings = new ClickItSettings { MechanicPriorityIgnoreDistanceIds = original };
                MechanicPriorityLegacyNormalizer.Normalize(settings);

                if (expected.Count == 0)
                    settings.MechanicPriorityIgnoreDistanceIds.Should().BeSameAs(original);
                else
                {
                    settings.MechanicPriorityIgnoreDistanceIds.Should().BeEquivalentTo(expected);
                    settings.MechanicPriorityIgnoreDistanceIds.Comparer.Should().BeSameAs(StringComparer.OrdinalIgnoreCase);
                }
            }
        }

        [TestMethod]
        public void ExpandLegacyMechanicId_UsesTheParentMechanicForDoors()
        {
            MechanicPriorityLegacyNormalizer.ExpandLegacyMechanicId(MechanicIds.HeistDoors)
                .Should()
                .Equal(MechanicIds.HeistSecureLocker);

            MechanicPriorityLegacyNormalizer.ExpandLegacyMechanicId(MechanicIds.AlvaTempleDoors)
                .Should()
                .Equal(MechanicIds.Doors);
        }

        [TestMethod]
        public void ExpandLegacyUltimatumGroup_UsesOnePriority()
        {
            MechanicPriorityLegacyNormalizer.ExpandLegacyMechanicId("ultimatum")
                .Should()
                .Equal(MechanicIds.UltimatumInitialOverlay);
        }

        [DataTestMethod]
        [DataRow(MechanicIds.PrecursorRelay, MechanicIds.StoneAltar)]
        [DataRow(MechanicIds.CorruptedPrecursorBeacon, MechanicIds.StoneAltar)]
        [DataRow(MechanicIds.VesselOfEstazunti, MechanicIds.StoneAltar)]
        [DataRow(MechanicIds.RunicSeal, MechanicIds.StoneAltar)]
        [DataRow(MechanicIds.EzomyteMegalithRocks, MechanicIds.StoneAltar)]
        [DataRow(MechanicIds.EzomyteMegalithEmpoweredRune, MechanicIds.StoneAltar)]
        [DataRow(MechanicIds.DeliriumGrandMirror, MechanicIds.StoneAltar)]
        [DataRow(MechanicIds.SimulacrumEndMirror, MechanicIds.Simulacrum)]
        [DataRow(MechanicIds.Ballista, MechanicIds.StoneAltar)]
        [DataRow(MechanicIds.SetAblaze, MechanicIds.BasicChests)]
        [DataRow(MechanicIds.LostShipment, MechanicIds.SettlersCrimsonIron)]
        [DataRow(MechanicIds.HeistDoors, MechanicIds.HeistSecureLocker)]
        [TestCategory("Regression")]
        public void ExpandLegacyMechanicId_MigratesChildPrioritiesToTheirParent(string oldId, string parentId)
        {
            MechanicPriorityLegacyNormalizer.ExpandLegacyMechanicId(oldId).Should().Equal(parentId);
        }
    }
}
