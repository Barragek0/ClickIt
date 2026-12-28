namespace ClickIt.Shared.Input
{
    internal readonly record struct UiBlockingState(
        bool ChatOpen,
        bool AtlasPanelOpen,
        bool AtlasTreePanelOpen,
        bool PassiveTreePanelOpen,
        bool UltimatumPanelOpen,
        bool SyndicatePanelOpen,
        bool IncursionWindowOpen,
        bool RitualWindowOpen,
        bool SanctumFloorWindowOpen,
        bool SanctumRewardWindowOpen,
        bool MicrotransactionShopWindowOpen,
        bool ResurrectPanelOpen,
        bool NpcDialogOpen,
        bool WorldMapOpen = false,
        bool Unreadable = false);

    public class InputHandler(ClickItSettings settings, GameController? gameController = null)
    {
        public InputHandler(ClickItSettings settings) : this(settings, null) { }

        private readonly ClickItSettings _settings = settings;
        private readonly ToggleItemsController _toggleItemsController = new(settings, (_, delay) =>
            Keyboard.KeyPressHotkey(settings.ToggleItemsHotkey, delay));
        private readonly InputHotkeyStateService _hotkeyStateService = new(settings);
        private static readonly Func<Keys, bool> NoKeyPressed = static _ => false;
        internal Func<bool>? IsPortalScrollWaiting { get; set; }
        internal Func<bool>? IsShuttingDown { get; set; }
        internal Func<Action, bool>? DispatchInput { get; set; }
        internal bool IsInputAvailable => IsShuttingDown?.Invoke() != true;

        internal bool TryDispatchInput(Action input)
        {
            if (DispatchInput != null)
                return DispatchInput(input);
            if (!IsInputAvailable)
                return false;
            input();
            return true;
        }

        internal bool TryDispatchBackgroundInput(GameController gameController, Action input, bool allowWhenDisabled = false)
        {
            bool dispatched = false;
            return TryDispatchInput(() =>
            {
                if ((!allowWhenDisabled && !_settings.Enable.Value) || !CanPerformBackgroundAutomation(gameController))
                    return;
                input();
                dispatched = true;
            }) && dispatched;
        }

        public bool TriggerToggleItems()
        {
            bool toggled = false;
            return TryDispatchInput(() => toggled = _toggleItemsController.TriggerToggleItems(
                () => _settings.Enable.Value && _settings.ToggleItems.Value
                    && gameController != null && CanPerformBackgroundAutomation(gameController))) && toggled;
        }

        public int GetToggleItemsPostClickBlockMs()
            => _toggleItemsController.GetToggleItemsPostClickBlockMs();

        public bool CanClick(GameController gameController, bool hasLazyModeRestrictedItemsOnScreen = false, bool isRitualActive = false)
            => CanClick(gameController, hasLazyModeRestrictedItemsOnScreen, isRitualActive, allowWhenPaused: false, allowUltimatum: false);

        internal bool CanClickForPausedUiInteractions(GameController gameController, bool hasLazyModeRestrictedItemsOnScreen, bool isRitualActive)
            => CanClick(gameController, hasLazyModeRestrictedItemsOnScreen, isRitualActive, allowWhenPaused: true, allowUltimatum: true);

        internal bool CanClickForUltimatum(GameController gameController, bool restricted, bool ritualActive, bool allowWhenPaused)
            => CanClick(gameController, restricted, ritualActive, allowWhenPaused, allowUltimatum: true);

        internal bool CanClickForRitualWindow(GameController gameController, bool restricted)
            => CanClickForRitualWindow(gameController, restricted, out _);

        internal bool CanClickForRitualWindow(GameController gameController, bool restricted, out string? reason)
        {
            reason = null;
            if (!HostGame.IsPoE2) { reason = "Ritual input is unavailable for this host"; return false; }
            if (!IsInputAvailable || gameController == null) { reason = "input or game controller is unavailable"; return false; }
            if (!IsClickKeyStateActive(restricted)) { reason = "click key state is inactive"; return false; }
            return TryGetClickFailureReason(gameController, restricted, false, out reason, allowWhenPaused: false, allowUltimatum: false, allowRitual: true);
        }

        private bool CanClick(GameController gameController, bool hasLazyModeRestrictedItemsOnScreen, bool isRitualActive, bool allowWhenPaused, bool allowUltimatum, bool allowRitual = false)
        {
            if (!IsInputAvailable || gameController == null)
                return false;
            if (!IsClickKeyStateActive(hasLazyModeRestrictedItemsOnScreen))
                return false;
            return TryGetClickFailureReason(gameController, hasLazyModeRestrictedItemsOnScreen, isRitualActive, out _, allowWhenPaused, allowUltimatum, allowRitual);
        }

        internal bool CanPerformBackgroundAutomation(GameController gameController)
        {
            if (!IsInputAvailable || gameController == null || IsPortalScrollWaiting?.Invoke() == true)
                return false;

            bool foreground = IsPOEActive(gameController);
            bool sidePanelOpen = IsPanelOpen(gameController);
            bool blockOnOpenPanels = _settings?.BlockOnOpenLeftRightPanel?.Value == true;
            bool escapeOpen = IsEscapeState(gameController);
            string? uiBlockingReason = GetUiBlockingReason(gameController);
            bool isPausedInputBlocked = GameInputSafety.ShouldBlockInput(gameController, _settings);
            return ShouldAllowBackgroundAutomation(foreground, blockOnOpenPanels, sidePanelOpen, escapeOpen, uiBlockingReason, isPausedInputBlocked);
        }

        internal static bool ShouldAllowBackgroundAutomation(
            bool isPoeActive,
            bool blockOnOpenPanels,
            bool isPanelOpen,
            bool isEscapeState,
            string? uiBlockingReason,
            bool isGamePaused = false)
            => isPoeActive
                && (!blockOnOpenPanels || !isPanelOpen)
                && !isEscapeState
                && !isGamePaused
                && string.IsNullOrEmpty(uiBlockingReason);

        // Single gate walk shared by the click gate, the per-frame overlay, and the debug reason: one evaluation returns both whether clicking is allowed and the blocking reason, so the UI-panel reflection reads happen once instead of being re-run per caller.
        public bool TryGetClickFailureReason(
            GameController gameController,
            bool hasLazyModeRestrictedItemsOnScreen,
            bool isRitualActive,
            out string? failureReason)
            => TryGetClickFailureReason(gameController, hasLazyModeRestrictedItemsOnScreen, isRitualActive, out failureReason, allowWhenPaused: false, allowUltimatum: false);

        private bool TryGetClickFailureReason(
            GameController gameController,
            bool hasLazyModeRestrictedItemsOnScreen,
            bool isRitualActive,
            out string? failureReason,
            bool allowWhenPaused, bool allowUltimatum, bool allowRitual = false)
        {
            failureReason = null;
            if (!IsInputAvailable)
            {
                failureReason = "Plugin is shutting down.";
                return false;
            }
            if (IsPortalScrollWaiting?.Invoke() == true)
            {
                failureReason = "Waiting for portal scroll.";
                return false;
            }
            bool isPoeActive = IsPOEActive(gameController);
            Func<Keys, bool> keyStateProvider = GetKeyStateProvider(isPoeActive);
            bool keyState = EvaluateClickKeyState(hasLazyModeRestrictedItemsOnScreen, keyStateProvider, out bool clickHotkeyHeld);
            bool blockOnOpenPanels = _settings?.BlockOnOpenLeftRightPanel?.Value == true;
            bool isPanelOpen = IsPanelOpen(gameController, allowRitual);
            bool? isSafeArea = AreaClassification.IsSafeArea(gameController);
            bool isInTownOrHideout = isSafeArea != false;
            bool isInToggleItemsPostClickBlockWindow = IsInToggleItemsPostClickBlockWindow();
            bool isEscapeState = IsEscapeState(gameController);
            bool isPausedInputBlocked = GameInputSafety.ShouldBlockInput(gameController, _settings, allowWhenPaused);
            string? uiBlockingReason = GetUiBlockingReason(gameController, allowUltimatum, allowRitual);

            bool allowed = keyState
                && ShouldAllowClickWithoutInputState(
                    isPoeActive,
                    isPanelOpen,
                    isInTownOrHideout,
                    isInToggleItemsPostClickBlockWindow,
                    isEscapeState,
                    uiBlockingReason,
                    blockOnOpenPanels,
                    isPausedInputBlocked)
                && (!isRitualActive || clickHotkeyHeld)
                && (!allowRitual || clickHotkeyHeld);

            if (!allowed)
            {
                failureReason = ResolveCanClickFailureReason(
                    isPoeActive,
                    isPanelOpen,
                    isInTownOrHideout,
                    isInToggleItemsPostClickBlockWindow,
                    isEscapeState,
                    uiBlockingReason,
                    blockOnOpenPanels,
                    isPausedInputBlocked);
                if (isSafeArea == null && failureReason == "In town/hideout.")
                    failureReason = "Area is unavailable.";
                else if (failureReason == "Clicking disabled." && !clickHotkeyHeld && (allowRitual || isRitualActive))
                    failureReason = "Ritual click key is not held.";
            }

            return allowed;
        }

        private bool IsClickKeyStateActive(bool hasLazyModeRestrictedItemsOnScreen)
            => EvaluateClickKeyState(hasLazyModeRestrictedItemsOnScreen, GetKeyStateProvider(), out _);

        private bool EvaluateClickKeyState(bool hasLazyModeRestrictedItemsOnScreen, Func<Keys, bool> keyStateProvider, out bool clickHotkeyHeld)
        {
            bool disableKeyActive = _hotkeyStateService.IsLazyModeDisableActive(keyStateProvider, keyStateProvider != NoKeyPressed);
            bool mouseButtonBlocked = GetMouseButtonBlockingState(_settings, keyStateProvider).mouseButtonBlocks;
            clickHotkeyHeld = _hotkeyStateService.IsClickHotkeyActive(keyStateProvider, keyStateProvider != NoKeyPressed);
            return ResolveClickKeyStateActive(
                _settings?.LazyMode?.Value == true,
                hasLazyModeRestrictedItemsOnScreen,
                disableKeyActive,
                mouseButtonBlocked,
                clickHotkeyHeld);
        }

        internal static bool ResolveClickKeyStateActive(
            bool lazyModeEnabled,
            bool hasRestrictedItemsOnScreen,
            bool disableKeyActive,
            bool mouseButtonBlocked,
            bool clickHotkeyHeld)
            => (lazyModeEnabled && !hasRestrictedItemsOnScreen && !disableKeyActive && !mouseButtonBlocked)
                || clickHotkeyHeld;

        public bool IsClickHotkeyActiveForCurrentInputState()
        {
            Func<Keys, bool> provider = GetKeyStateProvider();
            return _hotkeyStateService.IsClickHotkeyActive(provider, provider != NoKeyPressed);
        }

        private Func<Keys, bool> GetKeyStateProvider(bool? isForeground = null)
            => (isForeground ?? IsPOEActive(gameController)) ? Keyboard.IsKeyDown : NoKeyPressed;

        private string? GetUiBlockingReason(GameController? gameController, bool allowUltimatum = false, bool allowRitual = false)
        {
            try
            {
                return ResolveUiBlockingReason(
                    CaptureUiBlockingState(gameController?.IngameState?.IngameUi),
                    allowUltimatum, allowRitual);
            }
            catch
            {
                return "UI state is unreadable.";
            }
        }

        private static readonly string[] ChatPanelNames = ["ChatTitlePanel"];
        private static readonly string[] AtlasPanelNames = ["Atlas", "AtlasPanel"];
        private static readonly string[] AtlasTreePanelNames = ["AtlasTreePanel"];
        private static readonly string[] PassiveTreePanelNames = ["TreePanel"];
        private static readonly string[] UltimatumPanelNames = ["UltimatumPanel"];
        private static readonly string[] SyndicatePanelNames = ["SyndicatePanel", "BetrayalWindow"];
        private static readonly string[] IncursionWindowNames = ["IncursionWindow"];
        private static readonly string[] RitualWindowNames = ["RitualWindow"];
        private static readonly string[] SanctumFloorWindowNames = ["SanctumFloorWindow"];
        private static readonly string[] SanctumRewardWindowNames = ["SanctumRewardWindow"];
        private static readonly string[] MicrotransactionShopWindowNames = ["MicrotransactionShopWindow"];
        private static readonly string[] ResurrectPanelNames = ["ResurrectPanel"];
        private static readonly string[] NpcDialogNames = ["NpcDialog"];
        private static readonly string[] WorldMapNames = ["WorldMap"];

        private static readonly ConcurrentDictionary<PropertyCacheKey, PropertyInfo?> PropertyInfoCache = new();

        private readonly record struct PropertyCacheKey(Type Type, string Name);

        internal static UiBlockingState CaptureUiBlockingState(object? uiState)
        {
            if (uiState == null)
                return default(UiBlockingState) with { Unreadable = true };
            try
            {
                return CaptureUiBlockingStateCore(uiState);
            }
            catch
            {
                // A changing host UI must never turn an unreadable panel into permission to click.
                return default(UiBlockingState) with { Unreadable = true };
            }
        }

        private static UiBlockingState CaptureUiBlockingStateCore(object? uiState)
        {
            return new UiBlockingState(
                ChatOpen: IsUiElementVisible(uiState, ChatPanelNames),
                AtlasPanelOpen: IsUiElementVisible(uiState, AtlasPanelNames),
                AtlasTreePanelOpen: IsUiElementVisible(uiState, AtlasTreePanelNames),
                PassiveTreePanelOpen: IsUiElementVisible(uiState, PassiveTreePanelNames),
                UltimatumPanelOpen: IsUiElementVisible(uiState, UltimatumPanelNames),
                SyndicatePanelOpen: IsUiElementVisible(uiState, SyndicatePanelNames),
                IncursionWindowOpen: IsUiElementVisible(uiState, IncursionWindowNames),
                RitualWindowOpen: IsUiElementVisible(uiState, RitualWindowNames),
                SanctumFloorWindowOpen: IsUiElementVisible(uiState, SanctumFloorWindowNames),
                SanctumRewardWindowOpen: IsUiElementVisible(uiState, SanctumRewardWindowNames),
                MicrotransactionShopWindowOpen: IsUiElementVisible(uiState, MicrotransactionShopWindowNames),
                ResurrectPanelOpen: IsUiElementVisible(uiState, ResurrectPanelNames),
                NpcDialogOpen: IsUiElementVisible(uiState, NpcDialogNames),
                WorldMapOpen: HostGame.IsPoE2 && IsUiElementVisible(uiState, WorldMapNames)
                );
        }

        internal static string? ResolveUiBlockingReason(UiBlockingState state, bool otherUltimatumClickEnabled, bool allowRitual = false)
        {
            if (state.Unreadable)
                return "UI state is unreadable.";
            if (state.ChatOpen)
                return "Chat is open.";
            if (state.AtlasPanelOpen)
                return "Atlas panel is open.";
            if (state.WorldMapOpen)
                return "World map is open.";
            if (state.AtlasTreePanelOpen)
                return "Atlas tree panel is open.";
            if (state.PassiveTreePanelOpen)
                return "Passive tree panel is open.";
            if (state.UltimatumPanelOpen && !otherUltimatumClickEnabled)
                return "Ultimatum panel is open.";
            if (state.SyndicatePanelOpen)
                return "Syndicate panel is open.";
            if (state.IncursionWindowOpen)
                return "Incursion window is open.";
            if (state.RitualWindowOpen && !allowRitual)
                return "Ritual window is open.";
            if (state.SanctumFloorWindowOpen)
                return "Sanctum floor window is open.";
            if (state.SanctumRewardWindowOpen)
                return "Sanctum reward window is open.";
            if (state.MicrotransactionShopWindowOpen)
                return "Microtransaction shop window is open.";
            if (state.ResurrectPanelOpen)
                return "Resurrect panel is open.";
            if (state.NpcDialogOpen)
                return "NPC dialog is open.";

            if (allowRitual && !state.RitualWindowOpen)
                return "Ritual window is not open.";

            return null;
        }

        private static bool IsUiElementVisible(object? uiState, string[] propertyNames)
        {
            if (uiState == null)
                return false;

            Type uiStateType = uiState.GetType();
            for (int i = 0; i < propertyNames.Length; i++)
            {
                object? element = GetCachedProperty(uiStateType, propertyNames[i])?.GetValue(uiState);
                if (element == null)
                    continue;

                if (GetCachedProperty(element.GetType(), "IsVisible")?.GetValue(element) is not bool visible)
                    throw new InvalidOperationException("UI element visibility is unreadable.");
                if (visible)
                    return true;
            }

            return false;
        }

        private static PropertyInfo? GetCachedProperty(Type type, string name)
        {
            PropertyCacheKey key = new(type, name);
            if (PropertyInfoCache.TryGetValue(key, out PropertyInfo? cached))
                return cached;

            PropertyInfo? resolved = type.GetProperty(name);
            PropertyInfoCache[key] = resolved;
            return resolved;
        }

        public string GetCanClickFailureReason(GameController gameController)
        {
            TryGetClickFailureReason(gameController, false, false, out string? reason);
            return reason ?? "Clicking disabled.";
        }

        public bool CanClickWithoutInputState(GameController gameController)
            => IsPortalScrollWaiting?.Invoke() != true && CanClickWithoutInputState(gameController, allowWhenPaused: false);

        internal bool CanClickWithoutInputStateForPausedUiInteractions(GameController gameController)
            => IsPortalScrollWaiting?.Invoke() != true && CanClickWithoutInputState(gameController, allowWhenPaused: true);

        internal bool CanClickPortal(GameController gameController)
            => CanClickWithoutInputState(gameController, allowWhenPaused: false);

        private bool CanClickWithoutInputState(GameController gameController, bool allowWhenPaused)
        {
            if (!IsInputAvailable || gameController == null)
                return false;

            return ShouldAllowClickWithoutInputState(
                isPoeActive: IsPOEActive(gameController),
                isPanelOpen: IsPanelOpen(gameController),
                isInTownOrHideout: IsInTownOrHideout(gameController),
                isInToggleItemsPostClickBlockWindow: IsInToggleItemsPostClickBlockWindow(),
                isEscapeState: IsEscapeState(gameController),
                uiBlockingReason: GetUiBlockingReason(gameController, allowUltimatum: allowWhenPaused),
                blockOnOpenPanels: _settings?.BlockOnOpenLeftRightPanel?.Value == true,
                isGamePaused: GameInputSafety.ShouldBlockInput(gameController, _settings, allowWhenPaused));
        }

        internal static bool ShouldAllowClickWithoutInputState(
            bool isPoeActive,
            bool isPanelOpen,
            bool isInTownOrHideout,
            bool isInToggleItemsPostClickBlockWindow,
            bool isEscapeState,
            string? uiBlockingReason,
            bool blockOnOpenPanels,
            bool isGamePaused = false,
            bool allowWhenPaused = false)
        {
            return isPoeActive
                && (!blockOnOpenPanels || !isPanelOpen)
                && !isInTownOrHideout
                && !isInToggleItemsPostClickBlockWindow
                && !isEscapeState
                && !GameInputSafety.ShouldBlockInput(isGamePaused, allowWhenPaused)
                && string.IsNullOrEmpty(uiBlockingReason);
        }

        internal static string ResolveCanClickFailureReason(
            bool isPoeActive,
            bool isPanelOpen,
            bool isInTownOrHideout,
            bool isInToggleItemsPostClickBlockWindow,
            bool isEscapeState,
            string? uiBlockingReason,
            bool blockOnOpenPanels,
            bool isGamePaused = false)
        {
            if (isGamePaused)
                return "Game is paused.";
            if (!isPoeActive)
                return "PoE not in focus.";
            if (uiBlockingReason == "Ritual window is open.")
                return uiBlockingReason;
            if (blockOnOpenPanels && isPanelOpen)
                return "Panel is open.";
            if (isInTownOrHideout)
                return "In town/hideout.";
            if (isInToggleItemsPostClickBlockWindow)
                return "Waiting after Toggle Item View.";
            if (!string.IsNullOrEmpty(uiBlockingReason))
                return uiBlockingReason;
            if (isEscapeState)
                return "Escape menu is open.";

            return "Clicking disabled.";
        }

        public bool IsClickHotkeyPressed(
            TimeCache<List<LabelOnGround>>? cachedLabels,
            Func<IReadOnlyList<LabelOnGround>?, bool>? hasLazyModeRestrictedItemsOnScreen)
        {
            Func<Keys, bool> keyStateProvider = GetKeyStateProvider();
            bool hotkeyHeld = _hotkeyStateService.IsClickHotkeyActive(keyStateProvider, keyStateProvider != NoKeyPressed);
            if (!_settings.LazyMode.Value)
            {
                return hotkeyHeld;
            }

            List<LabelOnGround>? labels = cachedLabels?.Value;
            bool hasRestricted = hasLazyModeRestrictedItemsOnScreen?.Invoke(labels) ?? false;
            bool disableKeyHeld = _hotkeyStateService.IsLazyModeDisableActive(keyStateProvider, keyStateProvider != NoKeyPressed);

            if (hotkeyHeld)
            {
                return true;
            }

            return ResolveLazyClickInputActive(hasRestricted, disableKeyHeld, GetMouseButtonBlockingState(_settings, keyStateProvider).mouseButtonBlocks);
        }

        internal static bool ResolveLazyClickInputActive(bool hasRestrictedItems, bool disableKeyActive, bool mouseButtonBlocked)
            => !hasRestrictedItems && !disableKeyActive && !mouseButtonBlocked;

        public bool IsLazyModeDisableActiveForCurrentInputState()
        {
            Func<Keys, bool> provider = GetKeyStateProvider();
            return _hotkeyStateService.IsLazyModeDisableActive(provider, provider != NoKeyPressed);
        }

        // Held mouse buttons pause lazy-mode clicking, but the click hotkey can override the block.
        public static (bool leftClickBlocks, bool rightClickBlocks, bool mouseButtonBlocks)
            GetMouseButtonBlockingState(ClickItSettings settings, Func<Keys, bool> keyStateProvider)
            => InputHotkeyStateService.GetMouseButtonBlockingState(settings, keyStateProvider);

        internal static bool IsPOEActive(GameController? gameController)
        {
            try
            {
                return DynamicAccess.TryReadBool(gameController?.Window, DynamicAccessProfiles.WindowIsForeground, out bool isForeground)
                    && isForeground;
            }
            catch { return false; }
        }

        private static bool IsEscapeState(GameController? gameController)
        {
            return DynamicAccess.TryReadBool(gameController?.Game, DynamicAccessProfiles.IsEscapeState, out bool isEscapeState)
                && isEscapeState;
        }

        private static bool IsPanelOpen(GameController gameController, bool ignoreRightPanel = false)
        {
            try
            {
                IngameUIElements? ui = gameController?.IngameState?.IngameUi;
                return ui == null || HasOpenSidePanels(ui.OpenLeftPanel?.Address ?? 0, ui.OpenRightPanel?.Address ?? 0, ignoreRightPanel);
            }
            catch
            {
                return true;
            }
        }

        private static bool IsInTownOrHideout(GameController gameController)
            => AreaClassification.IsSafeArea(gameController) != false;

        internal static bool HasOpenSidePanels(long leftPanelAddress, long rightPanelAddress, bool ignoreRightPanel = false)
            => leftPanelAddress != 0 || !ignoreRightPanel && rightPanelAddress != 0;

        private bool IsInToggleItemsPostClickBlockWindow()
            => _toggleItemsController.IsInPostClickBlockWindow();
    }
}
