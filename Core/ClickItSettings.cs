#pragma warning disable CA1822 // Settings members must stay instance — ExileCore reflects on them.
namespace ClickIt
{
    public partial class ClickItSettings : ISettings
    {
        internal const int MechanicIgnoreDistanceWithinDefault = 100;
        internal const int MechanicIgnoreDistanceWithinMin = 10;
        internal const int MechanicIgnoreDistanceWithinMax = 500;
        internal static readonly StringComparer PriorityComparer = StringComparer.OrdinalIgnoreCase;
        [JsonIgnore]
        internal ClickItSettingsTransientState TransientState { get; } = new();
        [JsonIgnore]
        internal ClickItSettingsUiState UiState => TransientState.UiState;

        public ToggleNode Enable { get; set; } = new ToggleNode(true);

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        [SettingsBackendOnly]
        public List<string> MechanicPriorityOrder { get; set; } = [];

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        [SettingsBackendOnly]
        public HashSet<string> MechanicPriorityIgnoreDistanceIds { get; set; } = new(PriorityComparer);

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        [SettingsBackendOnly]
        public Dictionary<string, int> MechanicPriorityIgnoreDistanceWithinById { get; set; } = new(PriorityComparer);

        [Menu("Mechanics", 1400)]
        public EmptyNode WorldInteractionsCategory { get; set; } = new EmptyNode();
        [Menu("", 101, 1400)]
        [JsonIgnore]
        public CustomNode MechanicsTablePanel { get; internal set; } = new();
        [JsonIgnore]
        [SettingsBackendOnly]
        public bool ShowLegacySettingsTreeNodes => false;
        [Menu("Basic Chests", "Click normal (non-league related) chests.", 1, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickBasicChests { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickOtherRareBasicChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickOtherMagicBasicChests { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickOtherNormalBasicChests { get; set; } = new ToggleNode(false);
        [SettingsBackendOnly]
        public bool PoE2BasicChestRarityMigrated { get; set; } = true;
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickGrelwoodRunicSeal { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickTombOfTheConsortChest { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickCemeteryOfTheEternalsSarcophagus { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickOghamFarmlandsLuteBox { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickManorRampartsBody { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickVastiriOutskirtsChest { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickTraitorsPassageBellChest { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickTitanGrottoSword { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickDesharFallenDekhara { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickSpiresOfDesharSisters { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickFaridunWarCache { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickImpaledCorpse { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickEffigyChest { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickKethChest { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickKethLowerChest { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickUnrememberedChest { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickDesharCorpseChest { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickPathOfMourningChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickSandsweptMarshBasket { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickJungleRuinsChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickVenomCryptsSarcophagi { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickVenomCryptsVial { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickChimeralWetlandsChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickDrownedCityBarrels { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickIsleOfKinFossil { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickIsleOfKinFlayedSailer { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickKedgeBayDeadMansChest { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickWhakapanuPetrifiedPirate { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickShrikeIslandCorpseNest { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickShrikeIslandImpaledKarui { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickHeartOfTheTribeChest { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickSingingCavernsBeckoningClam { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickHallsOfTheDeadTotem { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickArastasBells { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickExcavationChest { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickOriathHarbourChest { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickPlazaOfPatronsChest { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickTheUndercroftChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickSlumsOfTheopolisChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickCisternsChest { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickHallowedTombs { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickGardensOfCeciliaMazeChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickFallenEstates { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickHighTemplarGemChest { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickHighTemplarCurrency { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickCradleOfTheNineChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickProcessionHall { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickNobleTerracesBell { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickSquareOfTheSaviour { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickLumeriusLoot { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickTheBeastLoot { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickAbandonedPrisonLever { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickAbandonedPrisonRiotArmaments { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickJourneysEndExplodingChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickIsleOfKinBeastPen { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickIsleOfKinRhoaPen { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickUtzaalGoldenIdol { get; set; } = new ToggleNode(true);
        [IgnoreMenu]
        public ToggleNode ClickUtzaalGloriousIdol { get; set; } = new ToggleNode(true);
        [IgnoreMenu]
        public bool PoE2IdolSettingsMerged { get; set; }
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickAggoratExceptionalIdol { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickUtzaalChests { get; set; } = new ToggleNode(true);
        [Menu("League Mechanic 'Chests'", "Click league mechanic related 'chests' (blight pustules, legion war hoards / chests, sentinel caches, etc).", 2, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickLeagueChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickLeagueChestsOther { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickMirageGoldenDjinnCache { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickMirageSilverDjinnCache { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickMirageBronzeDjinnCache { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickHeistSecureLocker { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickHeistSecureRepository { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickHeistHazards { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickBreachGraspingCoffers { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickAbyssChests { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickAbyssWeaponChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickAbyssGenericChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickAbyssArmourChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickAbyssCurrencyChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickAbyssJewelleryChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickAbyssFinalDepthsChests { get; set; } = new ToggleNode(true);
        [IgnoreMenu]
        public ToggleNode ClickBreachHands { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickExpeditionChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickExpeditionShatterRemnants { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickExpeditionRemnants { get; set; } = new ToggleNode(HostGame.IsPoE2);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ExpeditionRemnantsGoodValueOnly { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickExpeditionMostValuableRemnantOption { get; set; } = new ToggleNode(true);
        // Retain the old saved value for compatibility; it no longer affects reward selection.
        [IgnoreMenu]
        public ToggleNode ExpeditionOptionGoodValueOnly { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickExpeditionPathfindToRemnants { get; set; } = new ToggleNode(HostGame.IsPoE2);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickExpeditionPlaceExplosives { get; set; } = new ToggleNode(HostGame.IsPoE2);
#if CLICKIT_POE2
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public HotkeyNodeV2 ExpeditionPlacementKey { get; set; } = new HotkeyNodeV2(Keys.V);
#endif
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickExpeditionDetonator { get; set; } = new ToggleNode(HostGame.IsPoE2);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ExpeditionPriceInWindow { get; set; } = new ToggleNode(HostGame.IsPoE2);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ExpeditionPriceOnMinimap { get; set; } = new ToggleNode(HostGame.IsPoE2);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ExpeditionPriceOnRemnants { get; set; } = new ToggleNode(HostGame.IsPoE2);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ExpeditionShowExplosiveOverlay { get; set; } = new ToggleNode(HostGame.IsPoE2);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ExpeditionExplosivesInWorld { get; set; } = new ToggleNode(HostGame.IsPoE2);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ExpeditionExplosivesOnMinimap { get; set; } = new ToggleNode(HostGame.IsPoE2);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickStoneAltar { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickPrecursorRelay { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickPrecursorBeacon { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickCorruptedPrecursorBeacon { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickVesselOfEstazunti { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickTemporalTether { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickDraiochtHengestone { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickRunicSeal { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickEzomyteMegalithRocks { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickEzomyteMegalithEmpoweredRune { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickDeliriumGrandMirror { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickBallista { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickExpeditionBetterCurrencyChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickExpeditionCurrencyChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickExpeditionUniqueChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickExpeditionGenericChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickExpeditionOtherChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickSekhemasCaches { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickConquerorsChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickConquerorsSmallChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickConquerorsTreasuryChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickSanctumBasicChests { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickUltimatumWaveRewardChest { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickConquerorsSpoilsChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickConquerorsGoldCoffers { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickVaalBeaconChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickVaalBeacon { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickSummoningCircles { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickSummoningCircleRunes { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickSetAblaze { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickConquerors { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickConquerorsCorpse { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickConquerorsWarProvisions { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickDelveResonatorStash { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickDelveFossil { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickDelveEssence { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickDelveMaps { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickDelveFlareChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickDelveDynamiteChests { get; set; } = new ToggleNode(true);
        [IgnoreMenu]
        public ToggleNode ClickDelveSealedLockbox { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickDelveSpecialArmour { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickDelveSpecialWeapon { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickDelveSpecialTrinket { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickDelveCurrency { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickDelveFallbackJewellery { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickDelveFallbackArmour { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickDelveFallbackWeapons { get; set; } = new ToggleNode(false);
        [IgnoreMenu]
        public ToggleNode ClickDelveFallbackCurrency { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickBlightCyst { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickLegionChest { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickSynthesisSynthesisedStash { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickAllflameCursedTreasure { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickAllflameBrinerotPlunder { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickAllflameCoralNest { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode PauseAfterOpeningBasicChests { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> PauseAfterOpeningBasicChestsInitialDelayMs { get; set; } = new RangeNode<int>(500, 100, 1500);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> PauseAfterOpeningBasicChestsPollIntervalMs { get; set; } = new RangeNode<int>(100, 50, 500);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> PauseAfterOpeningBasicChestsQuietWindowMs { get; set; } = new RangeNode<int>(500, 100, 2000);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode AllowNearbyMechanicsWhileWaitingForChestDropsToSettle { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> AllowNearbyMechanicsWhileWaitingForChestDropsToSettleDistance { get; set; } = new RangeNode<int>(70, 1, 100);
        [Menu("Shrines", "Click shrines", 3, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickShrines { get; set; } = new ToggleNode(true);
        [Menu("Lost Shipment", "Click Lost Shipment crates.", 41, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickLostShipmentCrates { get; set; } = new ToggleNode(true);
        [Menu("Area Transitions", "Click area transitions.", 4, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickAreaTransitions { get; set; } = new ToggleNode(false);
        [Menu("Labyrinth Trials", "Click labyrinth trial portals.", 5, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickLabyrinthTrials { get; set; } = new ToggleNode(false);
        [Menu("Crafting Recipes", "Click crafting recipes.", 6, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickCraftingRecipes { get; set; } = new ToggleNode(true);
        [Menu("Doors", "Click doors", 7, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickDoors { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickAbyssDoors { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickTreasuryDoors { get; set; } = new ToggleNode(true);
        [Menu("Heist Doors", "Click Heist specific door labels. ", 8, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickHeistDoors { get; set; } = new ToggleNode(false);
        [Menu("Levers", "Click levers", 8, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickLevers { get; set; } = new ToggleNode(false);

        [JsonIgnore]
        [SettingsBackendOnly]
        public EmptyNode Mechanics { get; set; } = new EmptyNode();
        [Menu("Alva Temple Doors", "Click Alva Temple Doors.", 9, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickAlvaTempleDoors { get; set; } = new ToggleNode(true);
        [Menu("Betrayal", "Click betrayal labels", 10, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickBetrayal { get; set; } = new ToggleNode(false);
        [IgnoreMenu]
        public ToggleNode ClickBetrayalCorpseSculpture { get; set; } = new ToggleNode(true);
        [Menu("Blight", "Click blight pumps and build towers during encounters.", 11, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickBlight { get; set; } = new ToggleNode(true);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickBlightPump { get; set; } = new ToggleNode(true);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickBlightTowers { get; set; } = new ToggleNode(false);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> BlightTowerStrategy { get; set; } = new RangeNode<int>(0, 0, 3);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode BlightVisualizeTowers { get; set; } = new ToggleNode(true);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode BlightVisualizeTowersMap { get; set; } = new ToggleNode(true);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode BlightVisualizeTowersGame { get; set; } = new ToggleNode(true);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode BlightVisualizeTowerRanges { get; set; } = new ToggleNode(true);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode BlightVisualizeTowerRangesMap { get; set; } = new ToggleNode(true);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode BlightVisualizeTowerRangesGame { get; set; } = new ToggleNode(true);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode BlightPathfindToBuild { get; set; } = new ToggleNode(true);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> BlightTowerBuildDelayMs { get; set; } = new RangeNode<int>(200, 200, 400);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> BlightTowerUpgradeDelayMs { get; set; } = new RangeNode<int>(200, 200, 400);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode BlightBlockOtherInteractions { get; set; } = new ToggleNode(true);

        [Menu("Breach Nodes", "Click breach nodes.", 12, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickBreachNodes { get; set; } = new ToggleNode(false);
        [Menu("Legion Pillars", "Click legion encounter pillars.", 13, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickLegionPillars { get; set; } = new ToggleNode(true);
        [IgnoreMenu]
        public ToggleNode ClickBeyond { get; set; } = new ToggleNode(false);
        [IgnoreMenu]
        public ToggleNode ClickSentinel { get; set; } = new ToggleNode(true);
        [IgnoreMenu]
        public ToggleNode ClickFates { get; set; } = new ToggleNode(false);
        [IgnoreMenu]
        public ToggleNode ClickMemories { get; set; } = new ToggleNode(true);
        [IgnoreMenu]
        public ToggleNode ClickRecommendedFates { get; set; } = new ToggleNode(false);
        [Menu("Harvest", "Click Harvest encounter trees to start the encounter.", 14, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickHarvest { get; set; } = new ToggleNode(true);

        [IgnoreMenu]
        public ToggleNode HarvestBossSeeds { get; set; } = new ToggleNode(true);

        [IgnoreMenu]
        public ToggleNode HarvestIdentifyScourAlchMagic { get; set; } = new ToggleNode(false);

        [IgnoreMenu]
        public ToggleNode HarvestAlchNormal { get; set; } = new ToggleNode(false);

        [IgnoreMenu]
        public ToggleNode HarvestRerollTargetMods { get; set; } = new ToggleNode(false);
        [IgnoreMenu]
        public RangeNode<int> HarvestRerollMethod { get; set; } = new RangeNode<int>(1, 0, 1);
        [IgnoreMenu]
        public HashSet<string> HarvestRerollAndTargets { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        [IgnoreMenu]
        public ToggleNode HarvestTargetStackedDecks { get; set; } = new ToggleNode(true);
        [IgnoreMenu]
        public ToggleNode HarvestTargetThreads { get; set; } = new ToggleNode(true);
        [IgnoreMenu]
        public ToggleNode HarvestTargetCurrencyItems { get; set; } = new ToggleNode(false);
        [IgnoreMenu]
        public ToggleNode HarvestTargetUniqueItems { get; set; } = new ToggleNode(false);
        [IgnoreMenu]
        public ToggleNode HarvestTargetDuplicatedItems { get; set; } = new ToggleNode(true);
        [IgnoreMenu]
        public ToggleNode HarvestTargetLifeforceQuantity { get; set; } = new ToggleNode(true);
        [IgnoreMenu]
        public ToggleNode HarvestTargetAdditionalRareTier3SacredFauna { get; set; } = new ToggleNode(false);
        [IgnoreMenu]
        public ToggleNode HarvestTargetRareFaunaChance { get; set; } = new ToggleNode(false);
        [IgnoreMenu]
        public RangeNode<int> HarvestMinLifeforceQuantity { get; set; } = new RangeNode<int>(100, 50, 150);
        [IgnoreMenu]
        public RangeNode<int> HarvestMinAdditionalRareTier3SacredFauna { get; set; } = new RangeNode<int>(4, 2, 6);
        [IgnoreMenu]
        public RangeNode<int> HarvestMinRareFaunaChance { get; set; } = new RangeNode<int>(100, 50, 150);
        [IgnoreMenu]
        public RangeNode<int> HarvestMinStackedDecks { get; set; } = new RangeNode<int>(1, 1, 3);
        [IgnoreMenu]
        public RangeNode<int> HarvestMinThreads { get; set; } = new RangeNode<int>(1, 1, 3);
        [IgnoreMenu]
        public RangeNode<int> HarvestMinCurrencyItems { get; set; } = new RangeNode<int>(4, 1, 4);

        // Keep obsolete keys readable from existing settings files; Harvest no longer uses pricing or estimate options.
        [IgnoreMenu]
        public ToggleNode ShowHarvestLifeforceEstimation { get; set; } = new ToggleNode(true);

        [IgnoreMenu]
        public ToggleNode ClickHigherHarvestEstimate { get; set; } = new ToggleNode(true);

        [Menu("Sanctum", "Click sanctum related stuff", 15, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickSanctum { get; set; } = new ToggleNode(true);
        [Menu("Settlers Ore Deposits", "Click settlers league ore deposits (CrimsonIron, Orichalcum, etc).", 16, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickSettlersOre { get; set; } = new ToggleNode(true);
        [Menu("Settlers Crimson Iron", "Click settlers Crimson Iron deposits.", 17, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickSettlersCrimsonIron { get; set; } = new ToggleNode(true);
        [Menu("Settlers Copper", "Click settlers Copper deposits.", 18, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickSettlersCopper { get; set; } = new ToggleNode(true);
        [Menu("Settlers Petrified Wood", "Click settlers Petrified Wood deposits.", 19, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickSettlersPetrifiedWood { get; set; } = new ToggleNode(true);
        [Menu("Settlers Bismuth", "Click settlers Bismuth deposits.", 20, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickSettlersBismuth { get; set; } = new ToggleNode(true);
        [Menu("Settlers Verisium", "Click settlers Verisium deposits.", 21, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickSettlersVerisium { get; set; } = new ToggleNode(true);
        [Menu("Items", "Click items", 30, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickItems { get; set; } = new ToggleNode(true);
        [Menu("Essences", "Click essences", 31, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickEssences { get; set; } = new ToggleNode(true);
        [Menu("Strongboxes", "Click strongboxes based on the configured strongbox filter lists.", 42, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickStrongboxes { get; set; } = new ToggleNode(true);
        [Menu("Click Initial Ultimatum", "Click the first Ultimatum interaction from the ground label, then click Begin using configured modifier priority.", 32, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickInitialUltimatum { get; set; } = new ToggleNode(HostGame.IsPoE2);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ProtectUltimatumRewardsFromWagers { get; set; } = new ToggleNode(true);
        [Menu("Click Ultimatum Choices", "Click later Ultimatum panel choices/confirm interactions using configured modifier priority.", 33, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickUltimatumChoices { get; set; } = new ToggleNode(false);
        [Menu("Click Cursed Currency", "Click Cursed Currency objects in Ultimatum encounters.", 38, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickUltimatumCursedCurrency { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickUltimatumEntrancePedestal { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickUltimatumCorruptionTrial { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickUltimatumSoulCores { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickUltimatumTrialRewards { get; set; } = new ToggleNode(true);
        [Menu("Searing Exarch", "Clicks searing exarch altars for you based on a decision tree created from your settings.\n\nIf both options are as good as each other (according to your weights), this won't click for you.", 34, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickExarchAltars { get; set; } = new ToggleNode(false);
        [Menu("Eater of Worlds", "Clicks eater of worlds altars for you based on a decision tree created from your settings.\n\nIf both options are as good as each other (according to your weights), this won't click for you.", 35, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickEaterAltars { get; set; } = new ToggleNode(false);
        [Menu("Ritual (Initiate)", "Click ritual altars that have not been completed yet.", 36, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickRitualInitiate { get; set; } = new ToggleNode(true);
        [Menu("Ritual (Completed)", "Click ritual altars that have been completed.", 37, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickRitualCompleted { get; set; } = new ToggleNode(true);
        [Menu("Azurite Veins", "Click azurite veins.", 38, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickAzuriteVeins { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickAzuriteOnGround { get; set; } = new ToggleNode(true);
        [Menu("Sulphite Veins", "Click sulphite veins.", 39, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickSulphiteVeins { get; set; } = new ToggleNode(true);
        [Menu("Encounter Initiators", "Click delve encounter initiators.", 40, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickDelveSpawners { get; set; } = new ToggleNode(true);
        [Menu("Crawler", "Click the Delve Crawler after other available targets.", 41, 1400)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickDelveCrawler { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickSimulacrum { get; set; } = new(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickSimulacrumEndMirror { get; set; } = new(true);

        [IgnoreMenu]
        public RangeNode<int> SimulacrumEscalationChoice { get; set; } = new(2, 0, 3);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode WaitForSimulacrumDropsToSettle { get; set; } = new(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> SimulacrumInitialDelayMs { get; set; } = new(500, 100, 1500);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> SimulacrumPollIntervalMs { get; set; } = new(100, 50, 500);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> SimulacrumQuietWindowMs { get; set; } = new(1000, 100, 2000);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode RevealDelveMap { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ShowDelveTargetRoutes { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode RevealDelveFracturedWalls { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ShowDelveTargetNodeCounts { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ShowDelveTargetRouteNodes { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        [JsonProperty("IncludeNearbyDelveTargets")]
        public ToggleNode CombineDelveTargetRoutes { get; set; } = new ToggleNode(true);
        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        [SettingsBackendOnly]
        public List<string> DelveEncounterPriorityOrder { get; set; } = [];
        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        [SettingsBackendOnly]
        public List<string> EnabledDelveEncounterPriorities { get; set; } = ["Primeval Chamber", "Abyssal Chamber", "Ruined Chamber"];
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode TargetDelveAul { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode TargetDelveLich { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode TargetDelveArchitect { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode TargetDelveCrystalSpire { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode TargetDelveMoltenCavity { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode TargetDelveHumidFissure { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode TargetDelveMinionAuraItems { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode TargetDelveTimeLostCavern { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode AvoidDelveTimeLostCavern { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode TargetDelveStonewoodHollow { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode AvoidDelveStonewoodHollow { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode TargetDelveHauntedTomb { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode TargetDelveSmugglersStash { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode TargetDelveAzurite1 { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode TargetDelveAzurite2 { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode TargetDelveAzurite3 { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode AvoidDelveAzurite3 { get; set; } = new ToggleNode(false);

        [Menu("Priorities", 124, 1400)]
        public EmptyNode PrioritiesCategory { get; set; } = new EmptyNode();

        [Menu("", 10007, 124)]
        [JsonIgnore]
        public CustomNode PrioritiesSliderWidthStart { get; internal set; } = new();
        [Menu("Priority Distance Penalty", "Applies an extra distance cost per lower-priority row when comparing non-ignored mechanics.\n\nHigher values make table order matter more while still considering distance.\n\nSetting this to 0 will effectively disable the priorities feature, however, ignore distance values will still be respected.\n\nWhen priorities are disabled, distance will be the only factor considered in what to click.", 1, 124)]
        public RangeNode<int> MechanicPriorityDistancePenalty { get; set; } = new RangeNode<int>(25, 0, 100);

        [Menu("", 2, 124)]
        [JsonIgnore]
        public CustomNode MechanicPriorityTablePanel { get; internal set; } = new();
        [Menu("", 10008, 124)]
        [JsonIgnore]
        public CustomNode PrioritiesSliderWidthEnd { get; internal set; } = new();

        [Menu("", 2, 117)]
        [JsonIgnore]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public CustomNode ItemTypeFiltersPanel { get; internal set; } = new();

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        [SettingsBackendOnly]
        public HashSet<string> ItemTypeWhitelistIds { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        [SettingsBackendOnly]
        public HashSet<string> ItemTypeBlacklistIds { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        [SettingsBackendOnly]
        public Dictionary<string, HashSet<string>> ItemTypeWhitelistSubtypeIds { get; set; } = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        [SettingsBackendOnly]
        public Dictionary<string, HashSet<string>> ItemTypeBlacklistSubtypeIds { get; set; } = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        [SettingsBackendOnly]
        public int PoE2EquipmentFilterVersion { get; set; }

        [IgnoreMenu]
        public ToggleNode UseEssenceHelperBridge { get; set; } = new ToggleNode(false);
        // These replace ClickIt's own essence settings, which keep their values, while the EssenceHelper bridge is on.
        [IgnoreMenu]
        public ToggleNode EssenceHelperExalt { get; set; } = new ToggleNode(true);
        [IgnoreMenu]
        public ToggleNode EssenceHelperCorrupt { get; set; } = new ToggleNode(true);
        [IgnoreMenu]
        public ToggleNode EssenceHelperRelease { get; set; } = new ToggleNode(true);
        // Who draws the prices: 0 = EssenceHelper, 1 = ClickIt.
        [IgnoreMenu]
        public RangeNode<int> EssenceHelperOverlay { get; set; } = new RangeNode<int>(0, 0, 1);
        [Menu("Corrupt All Essences", "Overrides the essence table and attempts to corrupt every eligible essence encounter.", 1, 118)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode CorruptAllEssences { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        [JsonProperty("EssenceSecondCorruptionOnlyWhenNoDeafening")]
        public ToggleNode EssenceCorruptionSkipIfDeafening { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        [JsonProperty("EssenceSecondCorruptionOnlyWhenNoCorruptionEssences")]
        public ToggleNode EssenceCorruptionSkipIfSpecialEssence { get; set; } = new ToggleNode(true);
        [JsonIgnore]
        [SettingsBackendOnly]
        public bool ShowEssenceCorruptionTablePanel => CorruptAllEssences?.Value != true;
        [Menu("", 2, 118)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        [JsonIgnore]
        public CustomNode EssenceCorruptionTablePanel { get; internal set; } = new();

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        [SettingsBackendOnly]
        public HashSet<string> EssenceCorruptNames { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        [SettingsBackendOnly]
        public HashSet<string> EssenceDontCorruptNames { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        [SettingsBackendOnly]
        public int PoE2EssenceDefaultsVersion { get; set; }

        [Menu("Show Option Overlay", "Draws outlines on Ultimatum options: green for the selected option and priority colors for the other options.", 3, 119)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ShowUltimatumOptionOverlay { get; set; } = new ToggleNode(true);
        [Menu("", 4, 119)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        [JsonIgnore]
        public CustomNode UltimatumModifierTablePanel { get; internal set; } = new();

        [Menu("Click Take Reward Button", "When enabled, ClickIt can press the Take Reward button for Grueling Gauntlet based on your table decisions.\nWhen disabled, ClickIt will never press Take Reward and will only continue/confirm.", 1, 1195)]
        [JsonProperty("GruelingGauntletAutoDecision")]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickUltimatumTakeRewardButton { get; set; } = new ToggleNode(true);
        [Menu("", 2, 1195)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        [JsonIgnore]
        public CustomNode UltimatumTakeRewardModifierTablePanel { get; internal set; } = new();

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        [SettingsBackendOnly]
        public List<string> UltimatumModifierPriority { get; set; } = [];

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        [SettingsBackendOnly]
        public List<string> PoE2UltimatumModifierPriority { get; set; } = [];

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        [SettingsBackendOnly]
        public HashSet<string> UltimatumTakeRewardModifierNames { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        [SettingsBackendOnly]
        public HashSet<string> UltimatumContinueModifierNames { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        [Menu("Show Strongbox Overlay", "When enabled, draws a visual frame around strongboxes indicating whether or not they are locked.", 1, 120)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ShowStrongboxFrames { get; set; } = new ToggleNode(true);
        [Menu("", 2, 120)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        [JsonIgnore]
        public CustomNode StrongboxFilterTablePanel { get; internal set; } = new();

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        [SettingsBackendOnly]
        public HashSet<string> StrongboxClickIds { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        [SettingsBackendOnly]
        public HashSet<string> StrongboxDontClickIds { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        [SettingsBackendOnly]
        public Dictionary<string, StrongboxCurrency> StrongboxCurrencyPermissions { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        internal StrongboxCurrency GetStrongboxCurrencies(string typeId)
        {
            lock (StrongboxFilterSync)
                return (StrongboxCurrencyPermissions?.GetValueOrDefault(typeId, StrongboxRolling.DefaultCurrencies(typeId))
                    ?? StrongboxRolling.DefaultCurrencies(typeId)) & StrongboxCurrency.All;
        }

        [Menu("Settings", 1, 121)]
        [JsonIgnore]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public CustomNode AltarsPanel { get; internal set; } = new();

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public EmptyNode ExarchAltar { get; set; } = new EmptyNode();
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode HighlightExarchAltars { get; set; } = new ToggleNode(true);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public EmptyNode EaterAltar { get; set; } = new EmptyNode();
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode HighlightEaterAltars { get; set; } = new ToggleNode(true);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public EmptyNode WeightOverrides { get; set; } = new EmptyNode();
        [JsonIgnore]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public CustomNode AltarModWeights { get; internal set; } = new();

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ValuableUpside { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> ValuableUpsideThreshold { get; set; } = new RangeNode<int>(90, 1, 100);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode UnvaluableUpside { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> UnvaluableUpsideThreshold { get; set; } = new RangeNode<int>(1, 1, 100);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode DangerousDownside { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> DangerousDownsideThreshold { get; set; } = new RangeNode<int>(90, 1, 100);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode MinWeightThresholdEnabled { get; set; } = new ToggleNode(false);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> MinWeightThreshold { get; set; } = new RangeNode<int>(25, 1, 100);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        [JsonProperty("ChooseHigherUpsideWhenAltarWeightsTie")]
        public ToggleNode ChooseHigherUpsideWhenAltarWeightsTie { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ChooseRandomOptionWhenAltarUpsidesTie { get; set; } = new ToggleNode(true);

        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public EmptyNode AlertSoundCategory { get; set; } = new EmptyNode();
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode AutoDownloadAlertSound { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ButtonNode OpenConfigDirectory { get; set; } = new ButtonNode();
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ButtonNode ReloadAlertSound { get; set; } = new ButtonNode();
        [JsonIgnore]
        internal ButtonNode TestAlertSound { get; set; } = new ButtonNode();
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> AlertSoundVolume { get; set; } = new RangeNode<int>(5, 0, 100);

        [Menu("Ritual", 122, 1400)]
        public EmptyNode Ritual { get; set; } = new EmptyNode();

        [Menu("Use Flares", "Use flares when all of these conditions are true:\n\n-> Your darkness debuff stacks are at least the 'Darkness Debuff Stacks' value.\n-> Your health is below the 'Use flare below Health' value.\n-> Your energy shield is below the 'Use flare below Energy Shield' value.\n\nIf you're playing CI and have 1 max life, set Health to 100.\n\nIf you have no energy shield, set Energy Shield to 100.", 4, 123)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ClickDelveFlares { get; set; } = new ToggleNode(false);
        [Menu("Flare Hotkey", "Set this to your in-game keybind for flares. The plugin will press this button to use a flare.", 5, 123)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public HotkeyNodeV2 DelveFlareHotkey { get; set; } = new HotkeyNodeV2(Keys.D6);
        [Menu("", 10009, 123)]
        [JsonIgnore]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public CustomNode DelveSliderWidthStart { get; internal set; } = new();
        [Menu("Darkness Debuff Stacks", 6, 123)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> DarknessDebuffStacks { get; set; } = new RangeNode<int>(5, 1, 10);
        [Menu("Flare Health %", 7, 123)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> DelveFlareHealthThreshold { get; set; } = new RangeNode<int>(75, 2, 100);
        [Menu("Flare Energy Shield %", 8, 123)]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> DelveFlareEnergyShieldThreshold { get; set; } = new RangeNode<int>(75, 2, 100);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ShowLowDelveFlaresWarning { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> LowDelveFlaresThreshold { get; set; } = new RangeNode<int>(3, 1, 10);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public ToggleNode ShowLowDelveDynamiteWarning { get; set; } = new ToggleNode(true);
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public RangeNode<int> LowDelveDynamiteThreshold { get; set; } = new RangeNode<int>(3, 1, 10);
        [Menu("", 10010, 123)]
        [JsonIgnore]
        [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
        public CustomNode DelveSliderWidthEnd { get; internal set; } = new();

        [JsonIgnore]
        internal Keys ClickLabelKeyBinding => ClickLabelKey is null ? Keys.None : ClickLabelKey.Value.Key;

        [JsonIgnore]
        internal Keys ToggleItemsHotkeyBinding => ToggleItemsHotkey is null ? Keys.None : ToggleItemsHotkey.Value.Key;

        [JsonIgnore]
        internal Keys LazyModeDisableKeyBinding => LazyModeDisableKey is null ? Keys.None : LazyModeDisableKey.Value.Key;

        [JsonIgnore]
        internal Keys DelveFlareHotkeyBinding => DelveFlareHotkey is null ? Keys.None : DelveFlareHotkey.Value.Key;

        public ClickItSettings()
        {
            InitializeDefaultWeights();
            ClickItSettingsMigrationService.Apply(this);
            SettingsUiBootstrapper.InitializeScreenNodes(this);
        }

    }
}
#pragma warning restore CA1822
