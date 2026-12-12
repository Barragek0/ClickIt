namespace ClickIt.Tests.Features.Click
{
    public partial class UltimatumPreviewServiceTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void PoE2Selector_UsesItsOwnPathAndCompleteModifierDefaults()
        {
            Constants.IsUltimatumInteractablePath("Metadata/Terrain/Objects/UltimatumSelector").Should().BeTrue();
            Constants.IsUltimatumInteractablePath("Metadata/Leagues/Ultimatum/Objects/UltimatumChallengeInteractable").Should().BeFalse();
            var settings = new ClickItSettings();
            var priority = settings.GetUltimatumModifierPriority();
            priority.Should().HaveCount(42);
            priority.Should().OnlyHaveUniqueItems();
            priority.Should().Contain(["Wager of Rarity", "Wager of Rerolling", "Wager of Danger", "Wager of the Present", "Wager of the Future", "Wager of Upgrades", "Wager of Chaos", "Wager of Mystery", "Wager of Ruin"]);
            UltimatumUiTreeResolver.ResolveKnownTooltipModifier(new TooltipProbe { Text = "Wager of Ruin" }).Should().Be("Wager of Ruin");
            UltimatumUiTreeResolver.ResolveKnownTooltipModifier(new TooltipProbe { Text = "Reduced Resistances V" }).Should().Be("Reduced Resistances V");
            var choice = new UltimatumUiTreeResolverTests.ReflectionFriendlyChoiceOption
            {
                Tooltip = new UltimatumUiTreeResolverTests.ReflectionFriendlyNode
                {
                    Children = new object?[] { null, new UltimatumUiTreeResolverTests.ReflectionFriendlyNode
                    {
                        Children = new object?[] { null, null, null, new UltimatumUiTreeResolverTests.TooltipTextProbe { TextNoTags = "Wager of Ruin" } }
                    } }
                }
            };
            UltimatumUiTreeResolver.ReadAttachedModifierName(choice).Should().Be("Wager of Ruin");
        }

        public sealed class TooltipProbe
        {
            public string Text { get; init; } = string.Empty;
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ProbedNames_AreOnlyAvailableDuringTheCurrentProbeDispatch()
        {
            var dependencies = new UltimatumAutomationServiceDependencies(new ClickItSettings(), null!,
                new TimeCache<List<LabelOnGround>>(() => [], 50), _ => true, (_, _) => true, _ => { },
                (_, _, _, _) => true, () => { }, () => false, _ => { });
            var preview = new UltimatumHoverPreview(dependencies);
            var element = (Element)RuntimeHelpers.GetUninitializedObject(typeof(Element));
            (RuntimeMemberAccessor.TrySetMember(element, "_address", 0x1234L)
                || RuntimeMemberAccessor.TrySetMember(element, "address", 0x1234L)
                || RuntimeMemberAccessor.TrySetMember(element, "<Address>k__BackingField", 0x1234L)).Should().BeTrue();
            var type = typeof(UltimatumHoverPreview);
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            ((long[])type.GetField("_addresses", flags)!.GetValue(preview)!)[0] = element.Address;
            ((string?[])type.GetField("_names", flags)!.GetValue(preview)!)[0] = "Wager of Rarity";
            type.GetField("_count", flags)!.SetValue(preview, 1);

            preview.ReadProbedModifier(0, element).Should().BeEmpty();
            type.GetField("_dispatchingFreshProbe", flags)!.SetValue(preview, true);
            preview.ReadProbedModifier(0, element).Should().Be("Wager of Rarity");
            type.GetField("_dispatchingFreshProbe", flags)!.SetValue(preview, false);
            preview.ReadProbedModifier(0, element).Should().BeEmpty();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void HoverProbe_RechecksAuthorizationInsideCursorDispatch()
        {
            var settings = new ClickItSettings();
            settings.Enable.Value = true;
            bool dispatched = false;
            var dependencies = new UltimatumAutomationServiceDependencies(settings, null!,
                new TimeCache<List<LabelOnGround>>(() => [], 50), _ => true, (_, _) => true, _ => { },
                (_, _, _, _) => true, () => { }, () => false, _ => { },
                DispatchInput: action =>
                {
                    dispatched = true;
                    settings.Enable.Value = false;
                    action();
                    return true;
                });
            var preview = new UltimatumHoverPreview(dependencies);
            var method = typeof(UltimatumHoverPreview).GetMethod("TryMoveCursor", BindingFlags.Instance | BindingFlags.NonPublic)!;
            bool moved = (bool)method.Invoke(preview, [1, 1, (Func<bool>)(() => settings.Enable.Value)])!;
            dispatched.Should().BeTrue();
            moved.Should().BeFalse();
        }
    }
}
