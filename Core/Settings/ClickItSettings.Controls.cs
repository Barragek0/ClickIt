namespace ClickIt
{
    public partial class ClickItSettings
    {
        [IgnoreMenu]
        public EmptyNode Click { get; set; } = new EmptyNode();

        [IgnoreMenu]
        public HotkeyNodeV2 ClickLabelKey { get; set; } = new HotkeyNodeV2(Keys.F1);

        [IgnoreMenu]
        public ToggleNode ClickHotkeyToggleMode { get; set; } = new ToggleNode(false);

        [IgnoreMenu]
        public ToggleNode ClickOnManualUiHoverOnly { get; set; } = new ToggleNode(false);

        [IgnoreMenu]
        public ToggleNode PortalScrollAutomation { get; set; } = new ToggleNode(false);

        [IgnoreMenu]
        public HotkeyNodeV2 PortalScrollHotkey { get; set; } = new HotkeyNodeV2(HostGame.IsPoE2 ? Keys.T : Keys.None);

        [IgnoreMenu]
        [JsonIgnore]
        public CustomNode ControlsPanel { get; internal set; } = new();

        [IgnoreMenu]
        [JsonIgnore]
        public CustomNode ControlsSliderWidthStart { get; internal set; } = new();

        [IgnoreMenu]
        public RangeNode<int> ClickDistance { get; set; } = new RangeNode<int>(100, 0, 300);

        [IgnoreMenu]
        public ToggleNode ClickDistanceEnabled { get; set; } = new ToggleNode(false);

        [IgnoreMenu]
        public ToggleNode HumaniseMouseMovement { get; set; } = new ToggleNode(true);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> HumaniseMouseSpeedPercent { get; set; } = new(100, 100, 200);

        [IgnoreMenu]
        public ToggleNode RandomiseClickTiming { get; set; } = new ToggleNode(true);

        internal const int RandomClickDelayMinMs = 5;
        internal const int RandomClickDelayMaxMs = 50;

        [IgnoreMenu]
        public RangeNode<int> RandomClickDelayMs { get; set; } = new(RandomClickDelayMinMs, RandomClickDelayMinMs, RandomClickDelayMaxMs);

        [IgnoreMenu]
        public RangeNode<int> ClickFrequencyTarget { get; set; } = new RangeNode<int>(80, 80, 250);

        [IgnoreMenu]
        public RangeNode<int> ChestHeightOffset { get; set; } = new RangeNode<int>(0, -100, 100);

        [IgnoreMenu]
        public EmptyNode InputAndSafetyCategory { get; set; } = new EmptyNode();

        [IgnoreMenu]
        public ToggleNode BlockOnOpenLeftRightPanel { get; internal set; } = new ToggleNode(true);

        [IgnoreMenu]
        public ToggleNode VerifyCursorInGameWindowBeforeClick { get; set; } = new ToggleNode(true);

        [IgnoreMenu]
        public ToggleNode AllowMouseInputWhilePaused { get; set; } = new ToggleNode(false);

        [IgnoreMenu]
        public ToggleNode LeftHanded { get; set; } = new ToggleNode(false);

        [IgnoreMenu]
        public ToggleNode ToggleItems { get; set; } = new ToggleNode(true);

        [IgnoreMenu]
        public HotkeyNodeV2 ToggleItemsHotkey { get; set; } = new HotkeyNodeV2(Keys.Z);

        [IgnoreMenu]
        public RangeNode<int> ToggleItemsIntervalMs { get; set; } = new RangeNode<int>(1500, 500, 10000);

        [IgnoreMenu]
        public RangeNode<int> ToggleItemsPostToggleClickBlockMs { get; set; } = new RangeNode<int>(20, 0, 250);

        [IgnoreMenu]
        [JsonIgnore]
        public CustomNode ControlsSliderWidthEnd { get; internal set; } = new();

        [IgnoreMenu]
        public ToggleNode VerifyUIHoverWhenNotLazy { get; set; } = new ToggleNode(false);

        [IgnoreMenu]
        public ToggleNode AvoidOverlappingLabelClickPoints { get; set; } = new ToggleNode(true);

        [IgnoreMenu]
        public RangeNode<int> BlockedUiRefreshIntervalMs { get; set; } = new RangeNode<int>(250, 50, 5000);

        [IgnoreMenu]
        public ToggleNode ShowChangelogOnUpdate { get; set; } = new ToggleNode(false);

        [IgnoreMenu]
        public bool ChangelogPreferenceInitialized { get; set; }

        [IgnoreMenu]
        public string ChangelogAcknowledgedRelease { get; set; } = string.Empty;

        [IgnoreMenu]
        public DateTimeOffset? ChangelogAcknowledgedPublishedAt { get; set; }

        [IgnoreMenu]
        public EmptyNode PathfindingCategory { get; set; } = new EmptyNode();

        [IgnoreMenu]
        public ToggleNode WalkTowardOffscreenLabels { get; set; } = new ToggleNode(false);

        [IgnoreMenu]
        public ToggleNode PrioritizeOnscreenClickableMechanicsOverPathfinding { get; set; } = new ToggleNode(true);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode PathAroundTerrainBlockedLabels { get; set; } = new(true);

        [IgnoreMenu]
        [JsonIgnore]
        public CustomNode PathfindingSliderWidthStart { get; internal set; } = new();

        [IgnoreMenu]
        public RangeNode<int> OffscreenPathfindingSearchBudget { get; set; } = new RangeNode<int>(6000, 1000, 50000);

        [IgnoreMenu]
        public RangeNode<int> OffscreenPathfindingLineTimeoutMs { get; set; } = new RangeNode<int>(1500, 250, 10000);

        [IgnoreMenu]
        public ToggleNode UseMovementSkillsForOffscreenPathfinding { get; set; } = new ToggleNode(false);

        [IgnoreMenu]
        public RangeNode<int> OffscreenMovementSkillMinPathSubsectionLength { get; set; } = new RangeNode<int>(8, 1, 100);

        [IgnoreMenu]
        public RangeNode<int> OffscreenShieldChargePostCastClickDelayMs { get; set; } = new RangeNode<int>(100, 0, 1000);

        [IgnoreMenu]
        public ToggleNode CastFlameLinkOnMercenaries { get; set; } = new ToggleNode(false);

        [IgnoreMenu]
        public ToggleNode CastFlameLinkOnAnimateGuardian { get; set; } = new ToggleNode(false);

        [IgnoreMenu]
        public ToggleNode CastFlameLinkOnSpectres { get; set; } = new ToggleNode(false);

        [IgnoreMenu]
        public ToggleNode CastDestructiveLinkOnMercenaries { get; set; } = new ToggleNode(false);

        [IgnoreMenu]
        public ToggleNode CastDestructiveLinkOnAnimateGuardian { get; set; } = new ToggleNode(false);

        [IgnoreMenu]
        public ToggleNode CastDestructiveLinkOnSpectres { get; set; } = new ToggleNode(false);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode OrderToMeEnabled { get; set; } = new ToggleNode(false);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ConvocationEnabled { get; set; } = new ToggleNode(false);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ContingencyPlanEnabled { get; set; } = new ToggleNode(false);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ContingencyPlanMagicEnabled { get; set; } = new ToggleNode(false);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ContingencyPlanRareEnabled { get; set; } = new ToggleNode(true);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ContingencyPlanUniqueEnabled { get; set; } = new ToggleNode(true);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> ContingencyPlanMagicCount { get; set; } = new RangeNode<int>(1, 1, 9);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> ContingencyPlanMagicDistance { get; set; } = new RangeNode<int>(90, 1, 99);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> ContingencyPlanRareCount { get; set; } = new RangeNode<int>(1, 1, 9);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> ContingencyPlanRareDistance { get; set; } = new RangeNode<int>(90, 1, 99);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> ContingencyPlanUniqueCount { get; set; } = new RangeNode<int>(1, 1, 9);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> ContingencyPlanUniqueDistance { get; set; } = new RangeNode<int>(90, 1, 99);

        [SettingsBackendOnly]
        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        public WhispersOfTheDamnedSettings WhispersOfTheDamned { get; set; } = new();

        internal (MonsterSkillRule Magic, MonsterSkillRule Rare, MonsterSkillRule Unique) GetMonsterSkillRules(bool whispers)
            => whispers
                ? (WhispersOfTheDamned.Magic, WhispersOfTheDamned.Rare, WhispersOfTheDamned.Unique)
                : (new(ContingencyPlanMagicEnabled, ContingencyPlanMagicCount, ContingencyPlanMagicDistance),
                    new(ContingencyPlanRareEnabled, ContingencyPlanRareCount, ContingencyPlanRareDistance),
                    new(ContingencyPlanUniqueEnabled, ContingencyPlanUniqueCount, ContingencyPlanUniqueDistance));

        [IgnoreMenu]
        public ToggleNode VaalMoltenShellAlways { get; set; } = new ToggleNode(false);

        [IgnoreMenu]
        public ToggleNode VaalMoltenShellLifeEnabled { get; set; } = new ToggleNode(true);

        [IgnoreMenu]
        public ToggleNode VaalMoltenShellEnergyShieldEnabled { get; set; } = new ToggleNode(false);

        [IgnoreMenu]
        public ToggleNode VaalMoltenShellNormalEnabled { get; set; } = new ToggleNode(false);

        [IgnoreMenu]
        public ToggleNode VaalMoltenShellMagicEnabled { get; set; } = new ToggleNode(true);

        [IgnoreMenu]
        public ToggleNode VaalMoltenShellRareEnabled { get; set; } = new ToggleNode(true);

        [IgnoreMenu]
        public ToggleNode VaalMoltenShellUniqueEnabled { get; set; } = new ToggleNode(true);

        [IgnoreMenu]
        public RangeNode<int> VaalMoltenShellLifePercent { get; set; } = new RangeNode<int>(90, 1, 100);

        [IgnoreMenu]
        public RangeNode<int> VaalMoltenShellEnergyShieldPercent { get; set; } = new RangeNode<int>(90, 1, 100);

        [IgnoreMenu]
        public RangeNode<int> VaalMoltenShellNormalCount { get; set; } = new RangeNode<int>(1, 1, 9);

        [IgnoreMenu]
        public RangeNode<int> VaalMoltenShellNormalDistance { get; set; } = new RangeNode<int>(50, 1, 99);

        [IgnoreMenu]
        public RangeNode<int> VaalMoltenShellMagicCount { get; set; } = new RangeNode<int>(1, 1, 9);

        [IgnoreMenu]
        public RangeNode<int> VaalMoltenShellMagicDistance { get; set; } = new RangeNode<int>(50, 1, 99);

        [IgnoreMenu]
        public RangeNode<int> VaalMoltenShellRareCount { get; set; } = new RangeNode<int>(1, 1, 9);

        [IgnoreMenu]
        public RangeNode<int> VaalMoltenShellRareDistance { get; set; } = new RangeNode<int>(50, 1, 99);

        [IgnoreMenu]
        public RangeNode<int> VaalMoltenShellUniqueCount { get; set; } = new RangeNode<int>(1, 1, 9);

        [IgnoreMenu]
        public RangeNode<int> VaalMoltenShellUniqueDistance { get; set; } = new RangeNode<int>(50, 1, 99);

        [IgnoreMenu]
        [JsonIgnore]
        public CustomNode PathfindingSliderWidthEnd { get; internal set; } = new();

        [IgnoreMenu]
        public EmptyNode LazyModeCategory { get; set; } = new EmptyNode();

        [IgnoreMenu]
        public ToggleNode LazyMode { get; set; } = new ToggleNode(false);

        [IgnoreMenu]
        [JsonIgnore]
        public CustomNode LazyModeSliderWidthStart { get; internal set; } = new();

        [IgnoreMenu]
        public RangeNode<int> LazyModeClickLimiting { get; set; } = new RangeNode<int>(80, 80, 1000);

        [IgnoreMenu]
        public HotkeyNodeV2 LazyModeDisableKey { get; set; } = new HotkeyNodeV2(Keys.F2);

        [IgnoreMenu]
        public ToggleNode LazyModeDisableKeyToggleMode { get; set; } = new ToggleNode(false);

        [IgnoreMenu]
        public ToggleNode RestoreCursorInLazyMode { get; set; } = new ToggleNode(true);

        [IgnoreMenu]
        public RangeNode<int> LazyModeRestoreCursorDelayMs { get; set; } = new RangeNode<int>(20, 0, 40);

        [IgnoreMenu]
        public RangeNode<int> LazyModeUIHoverSleep { get; set; } = new RangeNode<int>(20, 20, 40);

        [IgnoreMenu]
        public ToggleNode DisableLazyModeLeftClickHeld { get; set; } = new ToggleNode(true);

        [IgnoreMenu]
        public ToggleNode DisableLazyModeRightClickHeld { get; set; } = new ToggleNode(true);

        [IgnoreMenu]
        public RangeNode<int> LazyModeLeverReclickDelay { get; set; } = new RangeNode<int>(10000, 10000, 30000);

        [IgnoreMenu]
        [JsonIgnore]
        public CustomNode LazyModeNearbyMonsterRulesPanel { get; internal set; } = new();

        [IgnoreMenu]
        public int LazyModeNormalMonsterBlockCount { get; set; } = 0;

        [IgnoreMenu]
        public int LazyModeNormalMonsterBlockDistance { get; set; } = 50;

        [IgnoreMenu]
        public int LazyModeMagicMonsterBlockCount { get; set; } = 3;

        [IgnoreMenu]
        public int LazyModeMagicMonsterBlockDistance { get; set; } = 50;

        [IgnoreMenu]
        public int LazyModeRareMonsterBlockCount { get; set; } = 1;

        [IgnoreMenu]
        public int LazyModeRareMonsterBlockDistance { get; set; } = 50;

        [IgnoreMenu]
        public int LazyModeUniqueMonsterBlockCount { get; set; } = 1;

        [IgnoreMenu]
        public int LazyModeUniqueMonsterBlockDistance { get; set; } = 50;

        [IgnoreMenu]
        [JsonIgnore]
        public CustomNode LazyModeSliderWidthEnd { get; internal set; } = new();
    }

    public readonly record struct MonsterSkillRule(ToggleNode Enabled, RangeNode<int> Count, RangeNode<int> Distance);

    public sealed class WhispersOfTheDamnedSettings
    {
        public ToggleNode Enabled { get; set; } = new(false);
        public ToggleNode OnlyUnaffectedMonsters { get; set; } = new(false);
        public MonsterSkillRule Magic { get; set; } = new(new(false), new(3, 1, 9), new(70, 1, 99));
        public MonsterSkillRule Rare { get; set; } = new(new(true), new(3, 1, 9), new(70, 1, 99));
        public MonsterSkillRule Unique { get; set; } = new(new(true), new(1, 1, 9), new(70, 1, 99));
    }
}
