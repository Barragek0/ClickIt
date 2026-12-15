namespace ClickIt.Tests.Features.Click
{
    [TestClass]
    public partial class UltimatumPreviewServiceTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void HoverProbe_RequiresPoE2ModifierSelectionEvenWhenOverlayIsEnabled()
        {
            var settings = new ClickItSettings();
            settings.ShowUltimatumOptionOverlay.Value = true;
            settings.ClickInitialUltimatum.Value = false;
            var dependencies = new UltimatumAutomationServiceDependencies(
                settings, null!, null!, _ => true, (_, _) => true, _ => { }, (_, _, _, _) => true,
                () => { }, () => false, _ => { }, CursorInteractionLock: new object());
            var preview = new UltimatumHoverPreview(dependencies);
            typeof(UltimatumHoverPreview).GetField("_count", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(preview, 3);
            int checks = 0;
            bool CanClick() { checks++; return false; }

            preview.TryProbeDuringClick(false, CanClick, (_, _) => { }, _ => { }).Should().BeFalse();
            checks.Should().Be(HostGame.IsPoE2 ? 0 : 1);

            settings.ClickInitialUltimatum.Value = true;
            checks = 0;
            preview.TryProbeDuringClick(false, CanClick, (_, _) => { }, _ => { }).Should().BeFalse();
            checks.Should().Be(1);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ProbedNames_AreResolvedOnlyWhenEveryConsideredModifierHasPriority()
        {
            IReadOnlyList<string> priorities = ["Stalking Ruin", "Razor Dance"];
            string?[] names = ["Stalking Ruin III", "Razor Dance II", null];
            UltimatumHoverPreview.AreProbedNamesResolved(names, 2, priorities).Should().BeTrue();
            UltimatumHoverPreview.AreProbedNamesResolved(names, 3, priorities).Should().BeFalse();
            names[2] = "Unknown";
            UltimatumHoverPreview.AreProbedNamesResolved(names, 3, priorities).Should().BeFalse();
            names[2] = "Razor Dance";
            UltimatumHoverPreview.AreProbedNamesResolved(names, 3, priorities).Should().BeTrue();
            UltimatumHoverPreview.AreProbedNamesResolved(names, 0, priorities).Should().BeTrue();
        }

        [DataTestMethod]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(2)]
        [DataRow(3)]
        [TestCategory("Regression")]
        public void ProbedNames_PreservesOriginalTakeAndAllResults(int count)
        {
            IReadOnlyList<string> priorities = ["Stalking Ruin", "Razor Dance"];
            string?[][] cases =
            [
                ["Stalking Ruin III", "Razor Dance II", "Stalking Ruin"],
                ["Stalking Ruin III", null, "Unknown"],
                ["Unknown", "Razor Dance", null]
            ];
            foreach (string?[] names in cases)
            {
                bool expected = names.Take(count).All(name => name != null
                    && UltimatumModifierPriorityMatcher.GetModifierPriorityIndex(name, priorities) != int.MaxValue);
                UltimatumHoverPreview.AreProbedNamesResolved(names, count, priorities).Should().Be(expected);
            }
        }


        [TestMethod]
        [TestCategory("Regression")]
        public void ApplyNames_ReplacesStaleRankAndSelectsNewBestChoice()
        {
            var first = (Element)RuntimeHelpers.GetUninitializedObject(typeof(Element));
            var second = (Element)RuntimeHelpers.GetUninitializedObject(typeof(Element));
            List<UltimatumPanelOptionPreview> cached =
            [
                new(default, first, "Razor Dance II", 1, false),
                new(default, second, "Stalking Ruin III", 0, true)
            ];

            var result = UltimatumHoverPreview.ApplyNames(cached, ["Stalking Ruin III", "Razor Dance II"],
                ["Stalking Ruin", "Razor Dance"], preserveSelection: false);

            result[0].IsSelected.Should().BeTrue();
            result[0].PriorityIndex.Should().Be(0);
            result[1].IsSelected.Should().BeFalse();
            result[1].PriorityIndex.Should().Be(1);
            cached[1].IsSelected.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ApplyNames_ReranksGrayChoiceWithoutChangingCachedPreview()
        {
            var first = (Element)RuntimeHelpers.GetUninitializedObject(typeof(Element));
            var second = (Element)RuntimeHelpers.GetUninitializedObject(typeof(Element));
            List<UltimatumPanelOptionPreview> cached =
            [
                new(default, first, "Razor Dance II", 1, true),
                new(default, second, "Unknown Option 2", int.MaxValue, false)
            ];

            List<UltimatumPanelOptionPreview> result = UltimatumHoverPreview.ApplyNames(
                cached, [null, "Stalking Ruin III"], ["Stalking Ruin", "Razor Dance"], preserveSelection: false);

            result[0].IsSelected.Should().BeFalse();
            result[1].IsSelected.Should().BeTrue();
            result[1].PriorityIndex.Should().Be(0);
            result[1].ModifierName.Should().Be("Stalking Ruin III");
            cached[1].PriorityIndex.Should().Be(int.MaxValue);
        }

        [TestMethod]
        public void TryGetOptionPreview_ReturnsFalse_WhenPanelIsMissing_AndCachedLabelsAreEmpty()
        {
            int gruelingChecks = 0;
            UltimatumPreviewService service = CreateService(
                useNullGameController: true,
                cachedLabels: new TimeCache<List<LabelOnGround>>(() => [], 50),
                isGruelingGauntletPassiveActive: () =>
                {
                    gruelingChecks++;
                    return false;
                });

            service.Refresh();

            bool result = service.TryGetOptionPreview(out List<UltimatumPanelOptionPreview> previews);

            result.Should().BeFalse();
            previews.Should().BeEmpty();
            gruelingChecks.Should().Be(0);
        }

        [TestMethod]
        public void TryGetOptionPreview_ReturnsFalse_WhenCachedLabelsServiceIsNull()
        {
            UltimatumPreviewService service = CreateService(
                useNullGameController: true,
                cachedLabels: null);

            service.Refresh();

            bool result = service.TryGetOptionPreview(out List<UltimatumPanelOptionPreview> previews);

            result.Should().BeFalse();
            previews.Should().BeEmpty();
        }

        [TestMethod]
        public void TryGetOptionPreview_ReturnsFalse_WhenCachedLabelsValueIsNull()
        {
            UltimatumPreviewService service = CreateService(
                useNullGameController: true,
                cachedLabels: new TimeCache<List<LabelOnGround>>(() => null!, 50));

            service.Refresh();

            bool result = service.TryGetOptionPreview(out List<UltimatumPanelOptionPreview> previews);

            result.Should().BeFalse();
            previews.Should().BeEmpty();
        }

        [TestMethod]
        public void TryGetOptionPreview_ReturnsFalse_WhenCachedLabelsContainOnlyNullEntries()
        {
            UltimatumPreviewService service = CreateService(
                useNullGameController: true,
                cachedLabels: new TimeCache<List<LabelOnGround>>(() => [null!], 50));

            service.Refresh();

            bool result = service.TryGetOptionPreview(out List<UltimatumPanelOptionPreview> previews);

            result.Should().BeFalse();
            previews.Should().BeEmpty();
        }

        [TestMethod]
        public void TryGetOptionPreview_WithWindowArea_SkipsUltimatumLabelFullyOffScreen()
        {
            RectangleF window = new(100f, 100f, 1280f, 720f);
            List<LabelOnGround> labels =
            [
                CreateUltimatumLabelWithOptions(
                    new RectangleF(9000f, 9000f, 300f, 40f),
                    [(new PreviewOptionElement(new RectangleF(150f, 200f, 300f, 40f)), "Ruin II")])
            ];

            UltimatumPreviewService service = CreateService(cachedLabels: new TimeCache<List<LabelOnGround>>(() => labels, 50));

            service.Refresh(window);

            bool result = service.TryGetOptionPreview(out List<UltimatumPanelOptionPreview> previews);

            result.Should().BeFalse();
            previews.Should().BeEmpty();
        }

        [TestMethod]
        public void TryGetOptionPreview_WithWindowArea_ProcessesUltimatumLabelOnScreen()
        {
            RectangleF window = new(100f, 100f, 1280f, 720f);
            List<LabelOnGround> labels =
            [
                CreateUltimatumLabelWithOptions(
                    new RectangleF(50f, 60f, 300f, 40f),
                    [(new PreviewOptionElement(new RectangleF(150f, 200f, 300f, 40f)), "Ruin II")])
            ];

            UltimatumPreviewService service = CreateService(cachedLabels: new TimeCache<List<LabelOnGround>>(() => labels, 50));

            service.Refresh(window);

            bool result = service.TryGetOptionPreview(out List<UltimatumPanelOptionPreview> previews);

            result.Should().BeTrue();
            previews.Should().HaveCount(1);
            previews[0].ModifierName.Should().Be("Ruin II");
            previews[0].Rect.Should().Be(new RectangleF(150f, 200f, 300f, 40f));
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void Refresh_SkipsUnusedPreviewButRetainsItForEnabledInteraction(bool initial)
        {
            var settings = new ClickItSettings();
            settings.ShowUltimatumOptionOverlay.Value = false;
            settings.ClickInitialUltimatum.Value = false;
            RectangleF window = new(100f, 100f, 1280f, 720f);
            List<LabelOnGround> labels =
            [
                CreateUltimatumLabelWithOptions(new RectangleF(50f, 60f, 300f, 40f),
                    [(new PreviewOptionElement(new RectangleF(150f, 200f, 300f, 40f)), "Ruin II")])
            ];
            int labelReads = 0;
            UltimatumPreviewService service = CreateService(settings: settings,
                cachedLabels: new TimeCache<List<LabelOnGround>>(() => { labelReads++; return labels; }, 50));

            service.Refresh(window);
            labelReads.Should().Be(0);
            service.TryGetOptionPreview(out _).Should().BeFalse();

            settings.ClickInitialUltimatum.Value = initial;
            settings.ClickUltimatumChoices.Value = !initial;
            service.Refresh(window);
            bool expectedPreview = initial || !HostGame.IsPoE2;
            service.TryGetOptionPreview(out var previews).Should().Be(expectedPreview);
            previews.Should().HaveCount(expectedPreview ? 1 : 0);

            settings.ClickInitialUltimatum.Value = false;
            settings.ClickUltimatumChoices.Value = false;
            service.Refresh(window);
            service.TryGetOptionPreview(out previews).Should().BeFalse();
            previews.Should().BeEmpty();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TryGetOptionPreview_DoesNotReturnHiddenGroundOptions()
        {
            RectangleF window = new(100f, 100f, 1280f, 720f);
            var hiddenOption = new PreviewOptionElement(new RectangleF(150f, 200f, 300f, 40f))
            {
                IsVisible = false
            };
            List<LabelOnGround> labels =
            [
                CreateUltimatumLabelWithOptions(
                    new RectangleF(50f, 60f, 300f, 40f),
                    [(hiddenOption, "Ruin II")])
            ];
            UltimatumPreviewService service = CreateService(cachedLabels: new TimeCache<List<LabelOnGround>>(() => labels, 50));

            service.Refresh(window);

            service.TryGetOptionPreview(out List<UltimatumPanelOptionPreview> previews).Should().BeFalse();
            previews.Should().BeEmpty();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TryGetOptionPreview_SelectsVisibleChoiceWhenHigherPriorityChoiceIsHidden()
        {
            var settings = new ClickItSettings();
            settings.ActiveUltimatumModifierPriority = ["Stormcaller Runes", "Reduced Recovery"];
            var hidden = new PreviewOptionElement(new RectangleF(150f, 200f, 100f, 40f)) { IsVisible = false };
            var visible = new PreviewOptionElement(new RectangleF(260f, 200f, 100f, 40f));
            List<LabelOnGround> labels = [CreateUltimatumLabelWithOptions(
                new RectangleF(50f, 60f, 300f, 40f), [(hidden, "Stormcaller Runes II"), (visible, "Reduced Recovery II")])];
            UltimatumPreviewService service = CreateService(settings: settings,
                cachedLabels: new TimeCache<List<LabelOnGround>>(() => labels, 50));

            service.Refresh(new RectangleF(100f, 100f, 1280f, 720f));

            service.TryGetOptionPreview(out List<UltimatumPanelOptionPreview> previews).Should().BeTrue();
            previews.Should().ContainSingle().Which.IsSelected.Should().BeTrue();
            previews[0].ModifierName.Should().Be("Reduced Recovery II");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TryGetOptionPreview_SelectsDrawableChoiceWhenHigherPriorityChoiceHasEmptyRect()
        {
            var settings = new ClickItSettings();
            settings.ActiveUltimatumModifierPriority = ["Stormcaller Runes", "Reduced Recovery"];
            var empty = new PreviewOptionElement(new RectangleF(150f, 200f, 0f, 40f));
            var visible = new PreviewOptionElement(new RectangleF(260f, 200f, 100f, 40f));
            List<LabelOnGround> labels = [CreateUltimatumLabelWithOptions(
                new RectangleF(50f, 60f, 300f, 40f), [(empty, "Stormcaller Runes II"), (visible, "Reduced Recovery II")])];
            UltimatumPreviewService service = CreateService(settings: settings,
                cachedLabels: new TimeCache<List<LabelOnGround>>(() => labels, 50));

            service.Refresh(new RectangleF(100f, 100f, 1280f, 720f));

            service.TryGetOptionPreview(out List<UltimatumPanelOptionPreview> previews).Should().BeTrue();
            previews.Should().ContainSingle().Which.IsSelected.Should().BeTrue();
            previews[0].ModifierName.Should().Be("Reduced Recovery II");
        }

        [TestMethod]
        [TestCategory("Parity")]
        public void TryGetOptionPreview_KeepsVisibleChoices_WhenLabelListAndOptionTreeAreUnchanged()
        {
            RectangleF window = new(100f, 100f, 1280f, 720f);
            List<LabelOnGround> labels =
            [
                CreateUltimatumLabelWithOptions(
                    new RectangleF(50f, 60f, 300f, 40f),
                    [(new PreviewOptionElement(new RectangleF(150f, 200f, 300f, 40f)), "Ruin II")])
            ];
            UltimatumPreviewService service = CreateService(cachedLabels: new TimeCache<List<LabelOnGround>>(() => labels, 50));

            service.Refresh(window);
            service.TryGetOptionPreview(out List<UltimatumPanelOptionPreview> first).Should().BeTrue();
            first.Should().ContainSingle().Which.ModifierName.Should().Be("Ruin II");

            service.Refresh(window);
            service.TryGetOptionPreview(out List<UltimatumPanelOptionPreview> second).Should().BeTrue();
            second.Should().ContainSingle().Which.ModifierName.Should().Be("Ruin II");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TryGetOptionPreview_DropsInitialOptions_WhenUiTreeChangesButLabelListReferenceStaysSame()
        {
            RectangleF window = new(100f, 100f, 1280f, 720f);
            LabelOnGround label = CreateUltimatumLabelWithOptions(
                new RectangleF(50f, 60f, 300f, 40f),
                [(new PreviewOptionElement(new RectangleF(150f, 200f, 300f, 40f)), "Ruin II")]);
            List<LabelOnGround> labels = [label];
            var cached = new TimeCache<List<LabelOnGround>>(() => labels, 50);
            UltimatumPreviewService service = CreateService(cachedLabels: cached);

            service.Refresh(window);
            service.TryGetOptionPreview(out List<UltimatumPanelOptionPreview> first).Should().BeTrue();
            first.Should().HaveCount(1);

            PreviewTreeElement root = (PreviewTreeElement)((PreviewLabelProbe)label).Label!;
            PreviewTreeElement rootChild = (PreviewTreeElement)root.Children![0]!;
            PreviewTreeElement branch = (PreviewTreeElement)rootChild.Children![0]!;
            branch.Children![HostGame.IsPoE2 ? 3 : 2] = null;

            service.Refresh(window);
            service.TryGetOptionPreview(out List<UltimatumPanelOptionPreview> second).Should().BeFalse();
            second.Should().BeEmpty();
        }

        [TestMethod]
        public void TryGetOptionPreview_Rescans_WhenLabelListReferenceChanges()
        {
            RectangleF window = new(100f, 100f, 1280f, 720f);
            List<LabelOnGround> currentLabels =
            [
                CreateUltimatumLabelWithOptions(
                    new RectangleF(50f, 60f, 300f, 40f),
                    [(new PreviewOptionElement(new RectangleF(150f, 200f, 300f, 40f)), "Ruin II")])
            ];
            var cached = new TimeCache<List<LabelOnGround>>(() => currentLabels, 50);
            UltimatumPreviewService service = CreateService(cachedLabels: cached);

            service.Refresh(window);
            service.TryGetOptionPreview(out _).Should().BeTrue();

            currentLabels = [];
            Thread.Sleep(60);

            service.Refresh(window);
            service.TryGetOptionPreview(out List<UltimatumPanelOptionPreview> previews).Should().BeFalse();
            previews.Should().BeEmpty();
        }

        private static LabelOnGround CreateUltimatumLabelWithOptions(
            RectangleF labelRect,
            IReadOnlyList<(Element OptionElement, string ModifierName)> options)
        {
            Entity item = EntityProbeFactory.Create(path: HostGame.IsPoE2 ? "Metadata/Terrain/Objects/UltimatumSelector" : "Metadata/Leagues/Ultimatum/Objects/UltimatumChallengeInteractable");
            PreviewTreeElement root = CreateUltimatumRoot(options);
            root.ClientRect = labelRect;

            PreviewLabelProbe label = (PreviewLabelProbe)RuntimeHelpers.GetUninitializedObject(typeof(PreviewLabelProbe));
            label.ItemOnGround = item;
            label.Label = root;
            return label;
        }

        private static PreviewTreeElement CreateUltimatumRoot(IReadOnlyList<(Element OptionElement, string ModifierName)> options)
        {
            UltimatumUiTreeResolverTests.ReflectionFriendlyNode optionContainer = new()
            {
                Children = options
                    .Select(static option => (object?)new UltimatumUiTreeResolverTests.ReflectionFriendlyChoiceOption
                    {
                        OptionElement = option.OptionElement,
                        Tooltip = UltimatumUiTreeResolverTests.CreateModifierTooltip(option.ModifierName)
                    })
                    .ToArray()
            };

            PreviewTreeElement branch = new()
            {
                Children = new object?[]
                {
                    null,
                    null,
                    new UltimatumUiTreeResolverTests.ReflectionFriendlyNode { Children = new object?[] { optionContainer } },
                    null,
                    new PreviewTreeElement { Children = Array.Empty<object?>() }
                }
            };

            if (HostGame.IsPoE2)
                branch.Children = new object?[] { null, null, null, new UltimatumUiTreeResolverTests.ReflectionFriendlyNode
                {
                    Children = new object?[] { null, null, new UltimatumUiTreeResolverTests.ReflectionFriendlyNode { Children = new object?[] { optionContainer } } }
                } };

            return new PreviewTreeElement
            {
                Children = new object?[] { new PreviewTreeElement { IsVisible = true, Children = new object?[] { branch } } }
            };
        }

        public sealed class PreviewLabelProbe : LabelOnGround
        {
            public new Entity? ItemOnGround { get; set; }

            public new Element? Label { get; set; }
        }

        public sealed class PreviewTreeElement : Element
        {
            public new bool IsVisible { get; set; } = true;

            public new IList? Children { get; set; }

            public RectangleF ClientRect { get; set; } = new(0f, 0f, 10f, 10f);

            public new object? GetChildAtIndex(int index)
                => Children != null && index >= 0 && index < Children.Count ? Children[index] : null;

            public override RectangleF GetClientRect() => ClientRect;
        }

        public sealed class PreviewOptionElement(RectangleF clientRect) : Element
        {
            public new bool IsValid { get; set; } = true;

            public new bool IsVisible { get; set; } = true;

            public override RectangleF GetClientRect() => clientRect;
        }

        private static UltimatumPreviewService CreateService(
            ClickItSettings? settings = null,
            GameController? gameController = null,
            TimeCache<List<LabelOnGround>>? cachedLabels = null,
            bool useNullGameController = false,
            Func<bool>? isGruelingGauntletPassiveActive = null)
        {
            settings ??= new ClickItSettings();
            if (!useNullGameController)
                gameController ??= (GameController)RuntimeHelpers.GetUninitializedObject(typeof(GameController));
            cachedLabels ??= new TimeCache<List<LabelOnGround>>(() => [], 50);
            isGruelingGauntletPassiveActive ??= static () => false;

            var automation = new UltimatumAutomationServiceDependencies(
                settings,
                gameController!,
                cachedLabels!,
                _ => true,
                (_, _) => true,
                _ => { },
                (_, _, _, _) => true,
                () => { },
                () => false,
                _ => { });

            return new UltimatumPreviewService(new UltimatumPreviewServiceDependencies(
                automation,
                isGruelingGauntletPassiveActive));
        }
    }
}
