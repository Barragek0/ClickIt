namespace ClickIt.Tests.Shared.Game
{
    [TestClass]
    public class ClickableLabelPolicyTests
    {
        [DataTestMethod]
        [DataRow(EntityType.WorldItem, null, false, true)]
        [DataRow(EntityType.AreaTransition, null, false, true)]
        [DataRow(EntityType.Monster, "Metadata/Terrain/AreaTransition/SomeExit", false, true)]
        [DataRow(EntityType.Chest, "Metadata/Chests/Basic", false, true)]
        [DataRow(EntityType.Chest, "Metadata/Chests/Basic", true, false)]
        [DataRow(EntityType.Monster, "Metadata/Monsters/NotClickable", false, false)]
        public void IsValidEntityTypeCore_ReturnsExpected(EntityType type, string? path, bool chestOpenOnDamage, bool expected)
        {
            ClickableLabelPolicy.IsValidEntityTypeCore(type, path, chestOpenOnDamage).Should().Be(expected);
        }

        [TestMethod]
        public void IsValidEntityPath_DetectsClickablePathAndHandlesNull()
        {
            ClickableLabelPolicy.IsValidEntityPathCore(null).Should().BeFalse();
            ClickableLabelPolicy.IsValidEntityPathCore("some/thing/PetrifiedWood/abc").Should().BeTrue();
        }

        [TestMethod]
        public void IsValidClickableLabelCore_HarvestEncounterTreeIsClickableWithoutRootChildCheck()
        {
            const string clickableHarvestPath = "Metadata/Terrain/Leagues/Harvest/Objects/HarvestEncounterTree";

            bool allowed = ClickableLabelPolicy.IsValidClickableLabelCore(
                labelNotNull: true,
                itemNotNull: true,
                isVisible: true,
                labelElementValid: true,
                inClickableArea: true,
                type: EntityType.WorldItem,
                path: clickableHarvestPath,
                chestOpenOnDamage: false,
                hasEssenceImprisonment: false);

            allowed.Should().BeTrue();
        }

        [TestMethod]
        public void IsValidClickableLabelCore_NonHarvestPathIsClickable()
        {
            const string nonHarvestPath = "Metadata/Terrain/Leagues/Ritual/SomeObject";

            bool result = ClickableLabelPolicy.IsValidClickableLabelCore(
                labelNotNull: true,
                itemNotNull: true,
                isVisible: true,
                labelElementValid: true,
                inClickableArea: true,
                type: EntityType.WorldItem,
                path: nonHarvestPath,
                chestOpenOnDamage: false,
                hasEssenceImprisonment: false);

            result.Should().BeTrue();
        }

        [DataTestMethod]
        [DataRow(false, true, true, true, true, false)]
        [DataRow(true, false, true, true, true, false)]
        [DataRow(true, true, false, true, true, false)]
        [DataRow(true, true, true, false, true, false)]
        [DataRow(true, true, true, true, false, false)]
        public void IsValidClickableLabelCore_ReturnsFalse_ForEarlyGuardFailures(
            bool labelNotNull,
            bool itemNotNull,
            bool isVisible,
            bool labelElementValid,
            bool inClickableArea,
            bool expected)
        {
            bool result = ClickableLabelPolicy.IsValidClickableLabelCore(
                labelNotNull,
                itemNotNull,
                isVisible,
                labelElementValid,
                inClickableArea,
                type: EntityType.WorldItem,
                path: "Metadata/Terrain/Leagues/Ritual/SomeObject",
                chestOpenOnDamage: false,
                hasEssenceImprisonment: false);

            result.Should().Be(expected);
        }

        [TestMethod]
        public void IsValidClickableLabelCore_ReturnsFalse_WhenClickableAreaRejectsOtherwiseValidPath()
        {
            bool result = ClickableLabelPolicy.IsValidClickableLabelCore(
                labelNotNull: true,
                itemNotNull: true,
                isVisible: true,
                labelElementValid: true,
                inClickableArea: false,
                type: EntityType.WorldItem,
                path: "Metadata/Terrain/Leagues/Ritual/SomeObject",
                chestOpenOnDamage: false,
                hasEssenceImprisonment: false);

            result.Should().BeFalse();
        }

        [TestMethod]
        public void IsValidClickableLabelCore_AllowsClickableObjectPath_WhenEntityTypeIsOtherwiseInvalid()
        {
            bool result = ClickableLabelPolicy.IsValidClickableLabelCore(
                labelNotNull: true,
                itemNotNull: true,
                isVisible: true,
                labelElementValid: true,
                inClickableArea: true,
                type: EntityType.Monster,
                path: "Metadata/MiscellaneousObjects/Door/TempleDoor",
                chestOpenOnDamage: false,
                hasEssenceImprisonment: false);

            result.Should().BeTrue();
        }

        [TestMethod]
        public void IsValidClickableLabelCore_AllowsEssenceFallback_WhenPathAndEntityTypeDoNotMatch()
        {
            bool result = ClickableLabelPolicy.IsValidClickableLabelCore(
                labelNotNull: true,
                itemNotNull: true,
                isVisible: true,
                labelElementValid: true,
                inClickableArea: true,
                type: EntityType.Monster,
                path: "Metadata/Monsters/NotClickable",
                chestOpenOnDamage: false,
                hasEssenceImprisonment: true);

            result.Should().BeTrue();
        }

        [TestMethod]
        public void IsValidClickableLabelCore_ReturnsFalse_WhenNoFallbacksMatch()
        {
            bool result = ClickableLabelPolicy.IsValidClickableLabelCore(
                labelNotNull: true,
                itemNotNull: true,
                isVisible: true,
                labelElementValid: true,
                inClickableArea: true,
                type: EntityType.Monster,
                path: "Metadata/Monsters/NotClickable",
                chestOpenOnDamage: false,
                hasEssenceImprisonment: false);

            result.Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow("DelveMineral/col1", true)]
        [DataRow("some/Delve/Objects/Encounter/abc", true)]
        [DataRow("CleansingFireAltar/something", true)]
        [DataRow("copper_altar", true)]
        [DataRow("Leagues/Ritual/blah", true)]
        [DataRow("Metadata/Heist/Objects/Level/Door_NPCCatburglar", true)]
        [DataRow("Metadata/Heist/Objects/Level/Door_Basic", true)]
        [DataRow("Metadata/Heist/Objects/Level/DoorSecretLaboratory", true)]
        [DataRow("Metadata/Heist/Objects/Level/Hazards/Strength_SmashMarker", true)]
        [DataRow("Metadata/Terrain/Leagues/Harvest/Objects/HarvestEncounterTree", true)]
        [DataRow("Metadata/Terrain/Leagues/Harvest/Objects/BossSeed", true)]
        [DataRow("Metadata/Terrain/Leagues/BeyondDemons/BeyondInitiator", true)]
        [DataRow("Metadata/Terrain/Leagues/Sentinel/SentinelRandomEncounter", true)]
        [DataRow("Metadata/Terrain/Leagues/Augury/Objects/AuguryCardObject", true)]
        [DataRow("Metadata/Terrain/Leagues/Augury/Objects/AuguryBoss", true)]
        [DataRow("Metadata/Terrain/Leagues/Harvest/Objects/Harvest/Extractor", false)]
        [DataRow("Metadata/Terrain/Leagues/Sanctum/Start", true)]
        [DataRow("Metadata/Terrain/Leagues/Blight/BlightPump", true)]
        [DataRow("Metadata/Leagues/Ultimatum/Objects/UltimatumChallengeInteractable", true)]
        [DataRow("metadata/leagues/ultimatum/objects/ultimatumchallengeinteractable", false)]
        [DataRow("Metadata/Terrain/Leagues/Ritual/RitualRuneInteractable", true)]
        [DataRow("Metadata/Heist/Objects/Level/DoorwayDecoration", true)]
        [DataRow("Metadata/Heist/Objects/Level/SideProp", false)]
        [DataRow("not/a/match", false)]
        [DataRow("", false)]
        [DataRow("DELVeMINERAL", false)]
        public void IsPathForClickableObject_VariousPatterns(string path, bool expected)
        {
            if (HostGame.IsPoE2 && path.Contains("UltimatumChallengeInteractable", StringComparison.Ordinal))
                expected = false;
            ClickableLabelPolicy.IsPathForClickableObject(path).Should().Be(expected);
        }

        [DataTestMethod]
        [DataRow("Metadata/Terrain/Gallows/Objects/Deliriumnator")]
        [DataRow("Metadata/Terrain/Gallows/Objects/SimulacrumEscalationShardElite")]
        [DataRow("Metadata/Terrain/Gallows/Objects/SimulacrumEndMirror")]
        public void PoE2SimulacrumObjects_AreClickable(string path)
            => ClickableLabelPolicy.IsPathForClickableObject(path).Should().Be(HostGame.IsPoE2);

        [DataTestMethod]
        [DataRow("Metadata/MiscellaneousObjects/Endgame/AnomalyObjectMaraketh")]
        [DataRow("Metadata/MiscellaneousObjects/Endgame/AnomalyObjectEzomyte")]
        public void PoE2MiscellaneousPaths_RequireExactSuffix(string path)
        {
            ClickableLabelPolicy.IsValidEntityPathCore(path).Should().Be(HostGame.IsPoE2);
            ClickableLabelPolicy.IsValidEntityPathCore(path + "/Other").Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void EzomyteMegalithRocksMatchContainedPathOnlyOnPoE2()
        {
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/UniqueMegalith/Objects/RuneRockVariant")
                .Should().Be(HostGame.IsPoE2);
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Chests/UniqueMegalithChestVariant")
                .Should().Be(HostGame.IsPoE2);
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/UniqueMegalith/Objects/OtherRock")
                .Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void DeliriumGrandMirrorMatchesContainedPathOnlyOnPoE2()
        {
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/Delirium/DeliriumGigaMirrorVariant")
                .Should().Be(HostGame.IsPoE2);
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/Delirium/OtherMirror")
                .Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void CorruptedPrecursorBeaconMatchesContainedPathOnlyOnPoE2()
        {
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/Precursor/CorruptedPrecursorDevice/CorruptedDeviceVariant")
                .Should().Be(HostGame.IsPoE2);
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/Terrain/Precursor/CorruptedPrecursorDevice/OtherDevice")
                .Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void VesselOfEstazuntiMatchesContainedPathOnlyOnPoE2()
        {
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/MiscellaneousObjects/Endgame/AnomalyObjectVaalVariant")
                .Should().Be(HostGame.IsPoE2);
            ClickableLabelPolicy.IsValidEntityPathCore("Metadata/MiscellaneousObjects/Endgame/AnomalyObjectOther")
                .Should().BeFalse();
        }

        [TestMethod]
        public void IsBasicLabelValid_ReturnsTrue_WhenItemEntityIsValid()
        {
            LabelOnGround label = CreateBasicValidLabel(EntityProbeFactory.Create(address: 0x100, type: EntityType.WorldItem));

            ClickableLabelPolicy.IsBasicLabelValid(label).Should().BeTrue();
        }

        [TestMethod]
        public void IsBasicLabelValid_ReturnsFalse_WhenItemEntityIsInvalid()
        {
            LabelOnGround label = CreateBasicValidLabel(EntityProbeFactory.Create(isValid: false, address: 0x100, type: EntityType.WorldItem));

            ClickableLabelPolicy.IsBasicLabelValid(label).Should().BeFalse();
        }

        [TestMethod]
        public void IsValidClickableLabel_ReturnsFalse_WhenItemIsNull()
        {
            LabelOnGround label = CreateBasicValidLabel(null);

            ClickableLabelPolicy.IsValidClickableLabel(label, static _ => true).Should().BeFalse();
        }

        private static LabelOnGround CreateBasicValidLabel(Entity? item)
        {
            var label = (BasicValidProbeLabel)RuntimeHelpers.GetUninitializedObject(typeof(BasicValidProbeLabel));
            label.ItemOnGround = item;
            label.IsVisible = true;
            label.Label = new BasicValidProbeElement { IsValid = true, IsVisible = true };
            return label;
        }
    }

    public sealed class BasicValidProbeLabel : LabelOnGround
    {
        public new bool IsVisible { get; set; }

        public new Entity? ItemOnGround { get; set; }

        public new Element? Label { get; set; }
    }

    public sealed class BasicValidProbeElement : Element
    {
        public new bool IsValid { get; set; } = true;

        public new bool IsVisible { get; set; } = true;

        public override RectangleF GetClientRect() => new(10f, 10f, 40f, 20f);
    }
}
