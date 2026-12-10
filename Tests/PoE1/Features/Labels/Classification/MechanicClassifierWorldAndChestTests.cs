namespace ClickIt.Tests.Features.Labels.Classification
{
    public partial class MechanicClassifierWorldAndChestTests
    {
        [TestMethod]
        public void ShouldClickChest_RecognizesBasicChest_WhenSettingsAllow()
        {
            var res = InvokeChestMechanicFromConfiguredRules(true, false, true, true, true, true, true, true, false, true, true, true, EntityType.Chest, "content/some/chest", "Tribal Chest");
            res.Should().Be(HostGame.IsPoE2 ? null : "basic-chests");

            var vase = InvokeChestMechanicFromConfiguredRules(true, false, true, true, true, true, true, true, false, true, true, true, EntityType.Chest, "content/some/vase", "Vase");
            vase.Should().Be("basic-chests");
        }

        [TestMethod]
        public void ShouldClickChest_UsesOtherLeagueToggle_ForNonMirageLeagueChests()
        {
            var disabled = InvokeChestMechanicFromConfiguredRules(false, true, false, true, true, true, true, true, false, true, true, true, EntityType.Chest, "content/some/chest", "Some League Chest");
            var enabled = InvokeChestMechanicFromConfiguredRules(false, true, true, true, true, true, true, true, false, true, true, true, EntityType.Chest, "content/some/chest", "Some League Chest");

            disabled.Should().BeNull();
            enabled.Should().Be("league-chests");
        }

        [TestMethod]
        public void BrinerotPlunderChest_ClickableWhenUnopened_NotClickableWhenOpened()
        {
            HashSet<string> enabled = [MechanicIds.AllflameBrinerotPlunder];

            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(
                clickBasicChests: false,
                clickLeagueChests: true,
                clickLeagueChestsOther: false,
                enabledSpecificLeagueChestIds: enabled,
                type: EntityType.Chest,
                path: "Metadata/LeagueDeepwater/BrinerotStores/Chest",
                renderName: "Brinerot Plunder",
                brinerotPlunderOpened: false).Should().Be(MechanicIds.AllflameBrinerotPlunder);

            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(
                clickBasicChests: false,
                clickLeagueChests: true,
                clickLeagueChestsOther: false,
                enabledSpecificLeagueChestIds: enabled,
                type: EntityType.Chest,
                path: "Metadata/LeagueDeepwater/BrinerotStores/Chest",
                renderName: "Brinerot Plunder",
                brinerotPlunderOpened: true).Should().BeNull();

            MechanicClassifier.GetChestMechanicIdFromConfiguredRules(
                clickBasicChests: false,
                clickLeagueChests: true,
                clickLeagueChestsOther: false,
                enabledSpecificLeagueChestIds: new HashSet<string> { MechanicIds.AllflameCoralNest },
                type: EntityType.Chest,
                path: "Metadata/LeagueDeepwater/GiantCoralChest",
                renderName: "Coral Nest",
                brinerotPlunderOpened: true).Should().Be(MechanicIds.AllflameCoralNest);
        }

        [DataTestMethod]
        [DataRow("Golden Djinn's Cache", true, false, false, "mirage-golden-djinn-cache")]
        [DataRow("Silver Djinn's Cache", false, true, false, "mirage-silver-djinn-cache")]
        [DataRow("Bronze Djinn's Cache", false, false, true, "mirage-bronze-djinn-cache")]
        public void ShouldClickChest_UsesSpecificMirageMechanicId_WhenMatchingTierIsEnabled(
            string renderName,
            bool goldenEnabled,
            bool silverEnabled,
            bool bronzeEnabled,
            string expectedMechanicId)
        {
            string? disabled = InvokeChestMechanicFromConfiguredRules(
                clickBasicChests: false,
                clickLeagueChests: true,
                clickLeagueChestsOther: false,
                clickMirageGoldenDjinnCache: false,
                clickMirageSilverDjinnCache: false,
                clickMirageBronzeDjinnCache: false,
                clickHeistSecureLocker: true,
                clickHeistSecureRepository: true,
                clickHeistHazards: true,
                clickBlightCyst: true,
                clickBreachGraspingCoffers: true,
                clickSynthesisSynthesisedStash: true,
                type: EntityType.Chest,
                path: "Metadata/Chests/Mirage",
                renderName: renderName);

            string? enabled = InvokeChestMechanicFromConfiguredRules(
                clickBasicChests: false,
                clickLeagueChests: true,
                clickLeagueChestsOther: false,
                clickMirageGoldenDjinnCache: goldenEnabled,
                clickMirageSilverDjinnCache: silverEnabled,
                clickMirageBronzeDjinnCache: bronzeEnabled,
                clickHeistSecureLocker: true,
                clickHeistSecureRepository: true,
                clickHeistHazards: true,
                clickBlightCyst: true,
                clickBreachGraspingCoffers: true,
                clickSynthesisSynthesisedStash: true,
                type: EntityType.Chest,
                path: "Metadata/Chests/Mirage",
                renderName: renderName);

            disabled.Should().BeNull();
            enabled.Should().Be(expectedMechanicId);
        }

        [TestMethod]
        public void ShouldClickChest_UsesHeistToggle_ForSecureLockerRenderName()
        {
            var disabled = InvokeChestMechanicFromConfiguredRules(false, true, false, true, true, true, false, false, false, true, true, true, EntityType.Chest, "content/heist/chest", "Secure Locker");
            var enabled = InvokeChestMechanicFromConfiguredRules(false, true, false, true, true, true, true, false, false, true, true, true, EntityType.Chest, "content/heist/chest", "Secure Locker");

            disabled.Should().BeNull();
            enabled.Should().Be(MechanicIds.HeistSecureLocker);
        }

        [TestMethod]
        public void ShouldClickChest_AllowsUnidentifiedHeistChestWhenBothTypesAreEnabled()
        {
            const string heistPath = "Metadata/Chests/LeagueHeist/MilitaryChests/HeistChestPathMilitary";

            var disabled = InvokeChestMechanicFromConfiguredRules(false, true, true, true, true, true, false, false, false, true, true, true, EntityType.Chest, heistPath, "Military Supplies");
            var enabled = InvokeChestMechanicFromConfiguredRules(false, true, true, true, true, true, true, true, false, true, true, true, EntityType.Chest, heistPath, "Military Supplies");

            disabled.Should().BeNull();
            enabled.Should().Be("league-chests");
        }

        [TestMethod]
        public void ShouldClickChest_UsesHeistToggle_ForSecureRepositoryRenderName()
        {
            var disabled = InvokeChestMechanicFromConfiguredRules(false, true, false, true, true, true, true, false, false, false, true, true, EntityType.Chest, "content/heist/chest", "Secure Repository");
            var enabled = InvokeChestMechanicFromConfiguredRules(false, true, false, true, true, true, true, true, false, false, true, true, EntityType.Chest, "content/heist/chest", "Secure Repository");

            disabled.Should().BeNull();
            enabled.Should().Be(MechanicIds.HeistSecureRepository);
        }

        [TestMethod]
        public void ShouldClickChest_UsesBlightCystToggle_ForBlightChestMetadataPath()
        {
            const string blightPath = "Metadata/Chests/Blight/BlightChestObject";

            var disabled = InvokeChestMechanicFromConfiguredRules(false, true, false, true, true, true, true, true, false, false, true, true, EntityType.Chest, blightPath, "Blight Cyst");
            var enabled = InvokeChestMechanicFromConfiguredRules(false, true, false, true, true, true, true, true, false, true, true, true, EntityType.Chest, blightPath, "Blight Cyst");

            disabled.Should().BeNull();
            enabled.Should().Be(MechanicIds.BlightCyst);
        }

        [TestMethod]
        public void ShouldClickChest_UsesSynthesisToggle_ForSynthesisedStashMetadataPath()
        {
            const string synthesisPath = "Metadata/Chests/SynthesisChests/SynthesisChest";

            var disabled = InvokeChestMechanicFromConfiguredRules(false, true, false, true, true, true, true, true, false, true, true, false, EntityType.Chest, synthesisPath, "Synthesised Stash");
            var enabled = InvokeChestMechanicFromConfiguredRules(false, true, false, true, true, true, true, true, false, true, true, true, EntityType.Chest, synthesisPath, "Synthesised Stash");

            disabled.Should().BeNull();
            enabled.Should().Be(MechanicIds.SynthesisSynthesisedStash);
        }
    }
}
