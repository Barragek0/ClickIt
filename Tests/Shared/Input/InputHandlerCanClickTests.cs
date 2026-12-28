namespace ClickIt.Tests.Shared.Input
{
    [TestClass]
    public class InputHandlerCanClickTests
    {
        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(0L, 1L, true, false)]
        [DataRow(1L, 1L, true, true)]
        [DataRow(1L, 0L, true, true)]
        [DataRow(0L, 1L, false, true)]
        [DataRow(0L, 0L, false, false)]
        public void RitualInputMayIgnoreOnlyTheRightPanel(long left, long right, bool allowRitual, bool expected)
            => InputHandler.HasOpenSidePanels(left, right, allowRitual).Should().Be(expected);

        [TestMethod]
        [TestCategory("Regression")]
        public void RitualWindowReasonReachesItsDedicatedGateWhenPanelIsAlsoOpen()
        {
            InputHandler.ResolveCanClickFailureReason(true, true, false, false, false, "Ritual window is open.", true)
                .Should().Be("Ritual window is open.");
            InputHandler.ResolveCanClickFailureReason(true, true, false, false, false, null, true)
                .Should().Be("Panel is open.");
            InputHandler.ResolveCanClickFailureReason(false, true, false, false, false, "Ritual window is open.", true)
                .Should().Be("PoE not in focus.");
            InputHandler.ResolveCanClickFailureReason(true, true, false, false, false, "Ritual window is open.", true, true)
                .Should().Be("Game is paused.");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void RitualAllowanceOnlyIgnoresTheRitualWindow()
        {
            var ritual = default(UiBlockingState) with { RitualWindowOpen = true };
            InputHandler.ResolveUiBlockingReason(ritual, false).Should().Be("Ritual window is open.");
            InputHandler.ResolveUiBlockingReason(ritual, false, allowRitual: true).Should().BeNull();
            InputHandler.ResolveUiBlockingReason(ritual with { ChatOpen = true }, false, true).Should().Be("Chat is open.");
            InputHandler.ResolveUiBlockingReason(ritual with { UltimatumPanelOpen = true }, false, true).Should().Be("Ultimatum panel is open.");
            InputHandler.ResolveUiBlockingReason(ritual with { NpcDialogOpen = true }, false, true).Should().Be("NPC dialog is open.");
            InputHandler.ResolveUiBlockingReason(ritual with { Unreadable = true }, false, true).Should().Be("UI state is unreadable.");
            InputHandler.ResolveUiBlockingReason(default, false, true).Should().Be("Ritual window is not open.");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void RitualWindowInputDoesNotRejectBlockersBeforeCheckingTheClickKey()
        {
            if (!HostGame.IsPoE2) return;
            Entity blocker = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(
                address: 700, path: "Metadata/Terrain/Ritual/RitualBlocker");
            GameController controller = ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(blocker);
            var handler = new InputHandler(new ClickItSettings());

            EntityHelpers.IsRitualActive(controller).Should().BeTrue();
            handler.CanClickForRitualWindow(controller, restricted: false, out string? reason).Should().BeFalse();
            reason.Should().Be("click key state is inactive");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void BackgroundDispatch_RechecksMasterEnableInsideDispatchBoundary()
        {
            var settings = new ClickItSettings();
            settings.Enable.Value = true;
            var handler = new InputHandler(settings)
            {
                DispatchInput = action =>
                {
                    settings.Enable.Value = false;
                    action();
                    return true;
                }
            };
            var controller = (GameController)RuntimeHelpers.GetUninitializedObject(typeof(GameController));
            bool sent = false;

            bool result = handler.TryDispatchBackgroundInput(controller, () => sent = true);

            result.Should().BeFalse();
            sent.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ShutdownBlocksClickAndToggleBeforeReadingHostState()
        {
            var handler = new InputHandler(new ClickItSettings()) { IsShuttingDown = () => true };

            handler.TryGetClickFailureReason(null!, false, false, out string? reason).Should().BeFalse();
            reason.Should().Be("Plugin is shutting down.");
            handler.TriggerToggleItems().Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow(true, false, false, false, false, false, false, false, false, false, false, false, false, false, "Chat is open.")]
        [DataRow(false, true, false, false, false, false, false, false, false, false, false, false, false, false, "Atlas panel is open.")]
        [DataRow(false, false, true, false, false, false, false, false, false, false, false, false, false, false, "Atlas tree panel is open.")]
        [DataRow(false, false, false, true, false, false, false, false, false, false, false, false, false, false, "Passive tree panel is open.")]
        [DataRow(false, false, false, false, true, false, false, false, false, false, false, false, false, false, "Ultimatum panel is open.")]
        [DataRow(false, false, false, false, true, true, false, false, false, false, false, false, false, false, null)]
        [DataRow(false, false, false, false, false, false, true, false, false, false, false, false, false, false, "Syndicate panel is open.")]
        [DataRow(false, false, false, false, false, false, false, true, false, false, false, false, false, false, "Incursion window is open.")]
        [DataRow(false, false, false, false, false, false, false, false, true, false, false, false, false, false, "Ritual window is open.")]
        [DataRow(false, false, false, false, false, false, false, false, false, true, false, false, false, false, "Sanctum floor window is open.")]
        [DataRow(false, false, false, false, false, false, false, false, false, false, true, false, false, false, "Sanctum reward window is open.")]
        [DataRow(false, false, false, false, false, false, false, false, false, false, false, true, false, false, "Microtransaction shop window is open.")]
        [DataRow(false, false, false, false, false, false, false, false, false, false, false, false, true, false, "Resurrect panel is open.")]
        [DataRow(false, false, false, false, false, false, false, false, false, false, false, false, false, true, "NPC dialog is open.")]
        public void ResolveUiBlockingReason_ReturnsExpectedReasonInPriorityOrder(
            bool chatOpen,
            bool atlasPanelOpen,
            bool atlasTreePanelOpen,
            bool passiveTreePanelOpen,
            bool ultimatumPanelOpen,
            bool otherUltimatumClickEnabled,
            bool syndicatePanelOpen,
            bool incursionWindowOpen,
            bool ritualWindowOpen,
            bool sanctumFloorWindowOpen,
            bool sanctumRewardWindowOpen,
            bool microtransactionShopWindowOpen,
            bool resurrectPanelOpen,
            bool npcDialogOpen,
            string? expected)
        {
            var state = new UiBlockingState(
                ChatOpen: chatOpen,
                AtlasPanelOpen: atlasPanelOpen,
                AtlasTreePanelOpen: atlasTreePanelOpen,
                PassiveTreePanelOpen: passiveTreePanelOpen,
                UltimatumPanelOpen: ultimatumPanelOpen,
                SyndicatePanelOpen: syndicatePanelOpen,
                IncursionWindowOpen: incursionWindowOpen,
                RitualWindowOpen: ritualWindowOpen,
                SanctumFloorWindowOpen: sanctumFloorWindowOpen,
                SanctumRewardWindowOpen: sanctumRewardWindowOpen,
                MicrotransactionShopWindowOpen: microtransactionShopWindowOpen,
                ResurrectPanelOpen: resurrectPanelOpen,
                NpcDialogOpen: npcDialogOpen);

            string? reason = InputHandler.ResolveUiBlockingReason(state, otherUltimatumClickEnabled);

            reason.Should().Be(expected);
        }

        [TestMethod]
        public void CaptureUiBlockingState_ReadsVisibleElements_FromReflectionFriendlyUiState()
        {
            var uiState = new FakeUiState
            {
                ChatTitlePanel = new FakeVisibleElement { IsVisible = true },
                Atlas = new FakeVisibleElement { IsVisible = true },
                UltimatumPanel = new FakeVisibleElement { IsVisible = true },
                NpcDialog = new FakeVisibleElement { IsVisible = true }
            };

            UiBlockingState state = InputHandler.CaptureUiBlockingState(uiState);

            state.ChatOpen.Should().BeTrue();
            state.AtlasPanelOpen.Should().BeTrue();
            state.UltimatumPanelOpen.Should().BeTrue();
            state.NpcDialogOpen.Should().BeTrue();
            state.RitualWindowOpen.Should().BeFalse();
        }

        [TestMethod]
        public void CaptureUiBlockingState_UsesAlternatePropertyNames_ForAtlasAndBetrayalPanels()
        {
            var uiState = new AlternateNamedUiState
            {
                AtlasPanel = new FakeVisibleElement { IsVisible = true },
                BetrayalWindow = new FakeVisibleElement { IsVisible = true }
            };

            UiBlockingState state = InputHandler.CaptureUiBlockingState(uiState);

            state.AtlasPanelOpen.Should().BeTrue();
            state.SyndicatePanelOpen.Should().BeTrue();
            state.ChatOpen.Should().BeFalse();
        }

        [TestMethod]
        public void CaptureUiBlockingState_ReturnsFalse_WhenElementsAreInvisibleOrMissing()
        {
            var uiState = new FakeUiState
            {
                ChatTitlePanel = new FakeVisibleElement { IsVisible = false },
                RitualWindow = null
            };

            UiBlockingState state = InputHandler.CaptureUiBlockingState(uiState);

            state.ChatOpen.Should().BeFalse();
            state.RitualWindowOpen.Should().BeFalse();
            state.MicrotransactionShopWindowOpen.Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow(true, false, true)]
        [DataRow(false, true, true)]
        [DataRow(false, false, false)]
        public void PriceOverlaysUseTheExistingModalListWithoutTheClickExceptions(bool ritual, bool ultimatum, bool expected)
        {
            var ui = new FakeUiState
            {
                RitualWindow = new FakeVisibleElement { IsVisible = ritual },
                UltimatumPanel = new FakeVisibleElement { IsVisible = ultimatum }
            };
            PriceOverlayOcclusion.ShouldHideAll(InputHandler.CaptureUiBlockingState(ui)).Should().Be(expected);
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void UnreadablePanelOrVisibility_BlocksNormalAndUltimatumInteraction()
        {
            object?[] states = [null, new ThrowingUiState(), new UnreadableUltimatumUiState(), new MissingVisibilityUiState()];
            foreach (object? ui in states)
            {
                UiBlockingState state = InputHandler.CaptureUiBlockingState(ui);
                state.Unreadable.Should().BeTrue();
                foreach (bool allowUltimatum in new[] { false, true })
                {
                    string? reason = InputHandler.ResolveUiBlockingReason(state, allowUltimatum);
                    reason.Should().Be("UI state is unreadable.");
                    InputHandler.ShouldAllowClickWithoutInputState(true, false, false, false, false, reason, false)
                        .Should().BeFalse();
                }
            }
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void UnavailableSidePanels_AreTreatedAsOpenWhenPanelBlockingIsEnabled()
        {
            MethodInfo method = typeof(InputHandler).GetMethod("IsPanelOpen", BindingFlags.Static | BindingFlags.NonPublic)!;
            foreach (bool allowRitual in new[] { false, true })
            {
                bool panelOpen = (bool)method.Invoke(null, [null, allowRitual])!;
                panelOpen.Should().BeTrue();
                InputHandler.ShouldAllowClickWithoutInputState(true, panelOpen, false, false, false, null, true)
                    .Should().BeFalse();
            }
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void UnavailableArea_BlocksInputUntilAreaClassificationIsKnown()
        {
            MethodInfo method = typeof(InputHandler).GetMethod("IsInTownOrHideout", BindingFlags.Static | BindingFlags.NonPublic)!;
            bool blocked = (bool)method.Invoke(null, [null])!;
            blocked.Should().BeTrue();
            InputHandler.ShouldAllowClickWithoutInputState(true, false, blocked, false, false, null, false)
                .Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow(true, false, false, false, false, null, false, true)]
        [DataRow(false, false, false, false, false, null, false, false)]
        [DataRow(true, true, false, false, false, null, true, false)]
        [DataRow(true, false, true, false, false, null, false, false)]
        [DataRow(true, false, false, true, false, null, false, false)]
        [DataRow(true, false, false, false, true, null, false, false)]
        [DataRow(true, false, false, false, false, "Chat is open.", false, false)]
        public void ShouldAllowClickWithoutInputState_ReturnsExpectedResult(
            bool isPoeActive,
            bool isPanelOpen,
            bool isInTownOrHideout,
            bool isInToggleItemsPostClickBlockWindow,
            bool isEscapeState,
            string? uiBlockingReason,
            bool blockOnOpenPanels,
            bool expected)
        {
            bool allowed = InputHandler.ShouldAllowClickWithoutInputState(
                isPoeActive,
                isPanelOpen,
                isInTownOrHideout,
                isInToggleItemsPostClickBlockWindow,
                isEscapeState,
                uiBlockingReason,
                blockOnOpenPanels);

            allowed.Should().Be(expected);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ShouldAllowClickWithoutInputState_BlocksWhenGameIsPaused()
        {
            InputHandler.ShouldAllowClickWithoutInputState(
                isPoeActive: true,
                isPanelOpen: false,
                isInTownOrHideout: false,
                isInToggleItemsPostClickBlockWindow: false,
                isEscapeState: false,
                uiBlockingReason: null,
                blockOnOpenPanels: false,
                isGamePaused: true).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ShouldAllowClickWithoutInputState_CanOverridePauseWhileRetainingOtherGates()
        {
            InputHandler.ShouldAllowClickWithoutInputState(
                isPoeActive: true,
                isPanelOpen: false,
                isInTownOrHideout: false,
                isInToggleItemsPostClickBlockWindow: false,
                isEscapeState: false,
                uiBlockingReason: null,
                blockOnOpenPanels: false,
                isGamePaused: true,
                allowWhenPaused: true).Should().BeTrue();

            InputHandler.ShouldAllowClickWithoutInputState(
                isPoeActive: true,
                isPanelOpen: false,
                isInTownOrHideout: false,
                isInToggleItemsPostClickBlockWindow: false,
                isEscapeState: false,
                uiBlockingReason: "Chat is open.",
                blockOnOpenPanels: false,
                isGamePaused: true,
                allowWhenPaused: true).Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow(true, false, false, false, null, true)]
        [DataRow(false, false, false, false, null, false)]
        [DataRow(true, true, true, false, null, false)]
        [DataRow(true, false, false, true, null, false)]
        [DataRow(true, false, false, false, "Chat is open.", false)]
        [TestCategory("Boundary")]
        public void ShouldAllowBackgroundAutomation_ReturnsExpectedResultWithoutClickHotkeyGate(
            bool isPoeActive,
            bool blockOnOpenPanels,
            bool isPanelOpen,
            bool isEscapeState,
            string? uiBlockingReason,
            bool expected)
        {
            InputHandler.ShouldAllowBackgroundAutomation(
                isPoeActive,
                blockOnOpenPanels,
                isPanelOpen,
                isEscapeState,
                uiBlockingReason).Should().Be(expected);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ShouldAllowBackgroundAutomation_BlocksWhenGameIsPaused()
        {
            InputHandler.ShouldAllowBackgroundAutomation(
                isPoeActive: true,
                blockOnOpenPanels: false,
                isPanelOpen: false,
                isEscapeState: false,
                uiBlockingReason: null,
                isGamePaused: true).Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow(false, false, false, false, false, null, false, "PoE not in focus.")]
        [DataRow(true, true, false, false, false, null, true, "Panel is open.")]
        [DataRow(true, false, true, false, false, null, false, "In town/hideout.")]
        [DataRow(true, false, false, true, false, null, false, "Waiting after Toggle Item View.")]
        [DataRow(true, false, false, false, false, "Chat is open.", false, "Chat is open.")]
        [DataRow(true, false, false, false, true, null, false, "Escape menu is open.")]
        [DataRow(true, false, false, false, false, null, false, "Clicking disabled.")]
        public void ResolveCanClickFailureReason_ReturnsExpectedReason(
            bool isPoeActive,
            bool isPanelOpen,
            bool isInTownOrHideout,
            bool isInToggleItemsPostClickBlockWindow,
            bool isEscapeState,
            string? uiBlockingReason,
            bool blockOnOpenPanels,
            string expected)
        {
            string reason = InputHandler.ResolveCanClickFailureReason(
                isPoeActive,
                isPanelOpen,
                isInTownOrHideout,
                isInToggleItemsPostClickBlockWindow,
                isEscapeState,
                uiBlockingReason,
                blockOnOpenPanels);

            reason.Should().Be(expected);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ResolveCanClickFailureReason_ReportsPausedState()
        {
            InputHandler.ResolveCanClickFailureReason(
                isPoeActive: true,
                isPanelOpen: false,
                isInTownOrHideout: false,
                isInToggleItemsPostClickBlockWindow: false,
                isEscapeState: false,
                uiBlockingReason: null,
                blockOnOpenPanels: false,
                isGamePaused: true).Should().Be("Game is paused.");
        }

        [TestMethod]
        public void IsClickHotkeyPressed_ReturnsFalse_WhenLazyModeDisabled_AndHotkeyInactive()
        {
            var settings = new ClickItSettings();
            var handler = new InputHandler(settings);

            bool pressed = handler.IsClickHotkeyPressed(cachedLabels: null, hasLazyModeRestrictedItemsOnScreen: null);

            pressed.Should().BeFalse();
        }

        [TestMethod]
        public void IsClickHotkeyPressed_ReturnsTrue_WhenLazyModeEnabled_AndNoRestrictionsOrDisableState()
        {
            var settings = new ClickItSettings();
            settings.LazyMode.Value = true;
            settings.DisableLazyModeLeftClickHeld.Value = false;
            settings.DisableLazyModeRightClickHeld.Value = false;

            var handler = new InputHandler(settings);
            List<LabelOnGround> labels = [ExileCoreVisibleObjectBuilder.CreateSelectableLabel()];
            var cachedLabels = new TimeCache<List<LabelOnGround>>(() => labels, 50);
            IReadOnlyList<LabelOnGround>? observedLabels = null;

            bool pressed = handler.IsClickHotkeyPressed(
                cachedLabels,
                hasLazyModeRestrictedItemsOnScreen: currentLabels =>
                {
                    observedLabels = currentLabels;
                    return false;
                });

            pressed.Should().BeTrue();
            observedLabels.Should().BeSameAs(labels);
        }

        [TestMethod]
        public void IsClickHotkeyPressed_ReturnsFalse_WhenLazyModeEnabled_AndRestrictedItemsPresent()
        {
            var settings = new ClickItSettings();
            settings.LazyMode.Value = true;

            var handler = new InputHandler(settings);
            var cachedLabels = new TimeCache<List<LabelOnGround>>(() => [], 50);

            bool pressed = handler.IsClickHotkeyPressed(cachedLabels, hasLazyModeRestrictedItemsOnScreen: _ => true);

            pressed.Should().BeFalse();
        }

        [TestMethod]
        public void IsClickHotkeyPressed_ReturnsFalse_WhenLazyModeDisableHotkeyIsLatched()
        {
            var settings = new ClickItSettings();
            settings.LazyMode.Value = true;
            settings.LazyModeDisableKeyToggleMode.Value = true;
            settings.DisableLazyModeLeftClickHeld.Value = false;
            settings.DisableLazyModeRightClickHeld.Value = false;

            var handler = new InputHandler(settings);
            SeedHotkeyState(handler, lazyModeDisableToggled: true);

            bool pressed = handler.IsClickHotkeyPressed(
                new TimeCache<List<LabelOnGround>>(() => [], 50),
                hasLazyModeRestrictedItemsOnScreen: _ => false);

            pressed.Should().BeFalse();
        }

        [TestMethod]
        public void IsClickHotkeyPressed_ReturnsTrue_WhenClickHotkeyIsLatched_EvenIfLazyModeWouldOtherwiseBlock()
        {
            var settings = new ClickItSettings();
            settings.LazyMode.Value = true;
            settings.ClickHotkeyToggleMode.Value = true;
            settings.LazyModeDisableKeyToggleMode.Value = true;
            settings.DisableLazyModeLeftClickHeld.Value = false;
            settings.DisableLazyModeRightClickHeld.Value = false;

            var handler = new InputHandler(settings);
            SeedHotkeyState(handler, clickHotkeyToggled: true, lazyModeDisableToggled: true);

            bool pressed = handler.IsClickHotkeyPressed(
                new TimeCache<List<LabelOnGround>>(() => [], 50),
                hasLazyModeRestrictedItemsOnScreen: _ => true);

            pressed.Should().BeTrue();
        }

        [TestMethod]
        public void IsClickKeyStateActive_ReturnsFalse_WhenLazyModeDisabled_AndHotkeyInactive()
        {
            var settings = new ClickItSettings();
            settings.DisableLazyModeLeftClickHeld.Value = false;
            settings.DisableLazyModeRightClickHeld.Value = false;
            var handler = new InputHandler(settings);

            bool active = InvokeIsClickKeyStateActive(handler, hasLazyModeRestrictedItemsOnScreen: false);

            active.Should().BeFalse();
        }

        [TestMethod]
        public void IsClickKeyStateActive_ReturnsTrue_WhenLazyModeEnabled_AndNoRestrictionsOrDisableState()
        {
            var settings = new ClickItSettings();
            settings.LazyMode.Value = true;
            settings.DisableLazyModeLeftClickHeld.Value = false;
            settings.DisableLazyModeRightClickHeld.Value = false;
            var handler = new InputHandler(settings);

            bool active = InvokeIsClickKeyStateActive(handler, hasLazyModeRestrictedItemsOnScreen: false);

            active.Should().BeTrue();
        }

        [TestMethod]
        public void IsClickKeyStateActive_ReturnsFalse_WhenLazyModeDisableHotkeyIsLatched_AndHotkeyInactive()
        {
            var settings = new ClickItSettings();
            settings.LazyMode.Value = true;
            settings.LazyModeDisableKeyToggleMode.Value = true;
            settings.DisableLazyModeLeftClickHeld.Value = false;
            settings.DisableLazyModeRightClickHeld.Value = false;
            var handler = new InputHandler(settings);
            SeedHotkeyState(handler, lazyModeDisableToggled: true);

            bool active = InvokeIsClickKeyStateActive(handler, hasLazyModeRestrictedItemsOnScreen: false);

            active.Should().BeFalse();
        }

        [TestMethod]
        public void IsClickKeyStateActive_ReturnsTrue_WhenHotkeyIsLatched_EvenIfLazyModeIsRestricted()
        {
            var settings = new ClickItSettings();
            settings.LazyMode.Value = true;
            settings.ClickHotkeyToggleMode.Value = true;
            settings.DisableLazyModeLeftClickHeld.Value = false;
            settings.DisableLazyModeRightClickHeld.Value = false;
            var handler = new InputHandler(settings);
            SeedHotkeyState(handler, clickHotkeyToggled: true);

            bool active = InvokeIsClickKeyStateActive(handler, hasLazyModeRestrictedItemsOnScreen: true);

            active.Should().BeTrue();
        }

        [DataTestMethod]
        [DataRow(false, false, false, false, false, false)]
        [DataRow(true, false, false, false, false, true)]
        [DataRow(true, false, false, true, false, false)]
        [DataRow(true, false, false, true, true, true)]
        [DataRow(true, true, false, false, false, false)]
        [DataRow(true, false, true, false, false, false)]
        [DataRow(false, false, false, true, false, false)]
        public void ResolveClickKeyStateActive_TruthTable(
            bool lazyModeEnabled, bool hasRestricted, bool disableKeyActive, bool mouseButtonBlocked, bool clickHotkeyHeld, bool expected)
        {
            InputHandler.ResolveClickKeyStateActive(lazyModeEnabled, hasRestricted, disableKeyActive, mouseButtonBlocked, clickHotkeyHeld)
                .Should().Be(expected);
        }

        [TestMethod]
        public void ResolveLazyClickInputActive_ReturnsFalse_WhenMouseButtonBlocked()
        {
            InputHandler.ResolveLazyClickInputActive(hasRestrictedItems: false, disableKeyActive: false, mouseButtonBlocked: true)
                .Should().BeFalse("a held left/right click with the disable setting on pauses lazy-mode input");
            InputHandler.ResolveLazyClickInputActive(hasRestrictedItems: true, disableKeyActive: false, mouseButtonBlocked: false)
                .Should().BeFalse();
            InputHandler.ResolveLazyClickInputActive(hasRestrictedItems: false, disableKeyActive: true, mouseButtonBlocked: false)
                .Should().BeFalse();
            InputHandler.ResolveLazyClickInputActive(hasRestrictedItems: false, disableKeyActive: false, mouseButtonBlocked: false)
                .Should().BeTrue();
        }

        [TestMethod]
        public void CanClick_ReturnsFalse_WhenHotkeyInactive_AndGameControllerGraphIsPartial()
        {
            var handler = new InputHandler(new ClickItSettings());
            GameController gameController = ExileCoreVisibleObjectBuilder.CreateGameControllerWithWindowAndGame(new RectangleF(100f, 200f, 1280f, 720f));

            bool canClick = handler.CanClick(gameController);

            canClick.Should().BeFalse();
        }

        [TestMethod]
        public void GetCanClickFailureReason_ReturnsNotInFocus_WhenWindowForegroundLookupThrows_OnPartialGraph()
        {
            var handler = new InputHandler(new ClickItSettings());
            GameController gameController = ExileCoreVisibleObjectBuilder.CreateGameControllerWithWindowAndGame(new RectangleF(100f, 200f, 1280f, 720f));

            string reason = handler.GetCanClickFailureReason(gameController);

            reason.Should().Be(HostGame.IsPoE2 ? "Game is paused." : "PoE not in focus.");
        }

        private static bool InvokeIsClickKeyStateActive(InputHandler handler, bool hasLazyModeRestrictedItemsOnScreen)
        {
            MethodInfo method = typeof(InputHandler).GetMethod("IsClickKeyStateActive", BindingFlags.Instance | BindingFlags.NonPublic)!;
            return (bool)method.Invoke(handler, [hasLazyModeRestrictedItemsOnScreen])!;
        }

        private static void SeedHotkeyState(
            InputHandler handler,
            bool? clickHotkeyToggled = null,
            bool? clickHotkeyWasDown = null,
            bool? lazyModeDisableToggled = null,
            bool? lazyModeDisableKeyWasDown = null)
        {
            object hotkeyStateService = RuntimeMemberAccessor.GetRequiredMemberValue(handler, "_hotkeyStateService")!;

            if (clickHotkeyToggled.HasValue)
                RuntimeMemberAccessor.SetRequiredMember(hotkeyStateService, "_clickHotkeyToggled", clickHotkeyToggled.Value);

            if (clickHotkeyWasDown.HasValue)
                RuntimeMemberAccessor.SetRequiredMember(hotkeyStateService, "_clickHotkeyWasDown", clickHotkeyWasDown.Value);

            if (lazyModeDisableToggled.HasValue)
                RuntimeMemberAccessor.SetRequiredMember(hotkeyStateService, "_lazyModeDisableToggled", lazyModeDisableToggled.Value);

            if (lazyModeDisableKeyWasDown.HasValue)
                RuntimeMemberAccessor.SetRequiredMember(hotkeyStateService, "_lazyModeDisableKeyWasDown", lazyModeDisableKeyWasDown.Value);
        }

        private sealed class FakeUiState
        {
            public FakeVisibleElement? ChatTitlePanel { get; init; }
            public FakeVisibleElement? Atlas { get; init; }
            public FakeVisibleElement? AtlasTreePanel { get; init; }
            public FakeVisibleElement? TreePanel { get; init; }
            public FakeVisibleElement? UltimatumPanel { get; init; }
            public FakeVisibleElement? SyndicatePanel { get; init; }
            public FakeVisibleElement? IncursionWindow { get; init; }
            public FakeVisibleElement? RitualWindow { get; init; }
            public FakeVisibleElement? SanctumFloorWindow { get; init; }
            public FakeVisibleElement? SanctumRewardWindow { get; init; }
            public FakeVisibleElement? MicrotransactionShopWindow { get; init; }
            public FakeVisibleElement? ResurrectPanel { get; init; }
            public FakeVisibleElement? NpcDialog { get; init; }
        }

        private sealed class AlternateNamedUiState
        {
            public FakeVisibleElement? AtlasPanel { get; init; }
            public FakeVisibleElement? BetrayalWindow { get; init; }
        }

        private sealed class FakeVisibleElement
        {
            public bool IsVisible { get; init; }
        }

        private sealed class ThrowingUiState
        {
            public object ChatTitlePanel => throw new InvalidOperationException("unavailable");
        }

        private sealed class UnreadableUltimatumUiState
        {
            public ThrowingVisibleElement UltimatumPanel { get; } = new();
        }

        private sealed class ThrowingVisibleElement
        {
            public bool IsVisible => throw new InvalidOperationException("unavailable");
        }

        private sealed class MissingVisibilityUiState
        {
            public object NpcDialog { get; } = new();
        }
    }
}
