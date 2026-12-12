namespace ClickIt.Tests.Core.Settings
{
    [TestClass]
    public class UltimatumSettingsRuntimeServiceTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void ModifierPriority_RemainsValidDuringConcurrentUiSwapsAndReads()
        {
            var settings = new ClickItSettings();
            settings.EnsureUltimatumModifiersInitialized();
            string first = settings.ActiveUltimatumModifierPriority[0];
            string second = settings.ActiveUltimatumModifierPriority[1];
            var panel = new UltimatumSettingsPanelRenderer(settings);
            MethodInfo swap = typeof(UltimatumSettingsPanelRenderer).GetMethod("SwapModifierPriority", BindingFlags.Instance | BindingFlags.NonPublic)!;

            Parallel.Invoke(
                () =>
                {
                    for (int i = 0; i < 300; i++)
                    {
                        swap.Invoke(panel, [0, 1, first, second]);
                        swap.Invoke(panel, [0, 1, second, first]);
                    }
                },
                () =>
                {
                    for (int i = 0; i < 600; i++)
                        settings.GetUltimatumModifierPriority().Take(2).Should().BeEquivalentTo(new[] { first, second });
                });

            settings.GetUltimatumModifierPriority().Take(2).Should().Equal(first, second);
        }

        [TestMethod]
        public void ShouldTakeRewardForGruelingGauntletModifier_MatchesGroupedBaseModifierNames()
        {
            var settings = new ClickItSettings
            {
                UltimatumTakeRewardModifierNames = new HashSet<string>(new[] { "Ruin I" }, System.StringComparer.OrdinalIgnoreCase),
                UltimatumContinueModifierNames = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase)
            };

            UltimatumSettingsRuntimeService.ShouldTakeRewardForGruelingGauntletModifier(settings, "Ruin").Should().BeTrue();
            UltimatumSettingsRuntimeService.ShouldTakeRewardForGruelingGauntletModifier(settings, "Random Modifier").Should().BeFalse();
        }
    }
}
