namespace ClickIt;

public sealed record PricingThresholdSettings
{
    public bool Enabled { get; init; }
    public bool ShowPriceOverlay { get; init; }
    public string Unit { get; init; } = "automatic";
    public decimal ExaltedAmount { get; init; } = 1m;
    public decimal ChaosAmount { get; init; } = 1m;
    public decimal DivineAmount { get; init; } = 1m;

    internal PricingThresholdSettings Normalize(string fallbackUnit, decimal maximumDivines = 10m)
    {
        return this with
        {
            Unit = Unit is "exalted" or "chaos" or "divine" ? Unit : fallbackUnit,
            ExaltedAmount = SystemMath.Max(0m, ExaltedAmount),
            ChaosAmount = SystemMath.Max(0m, ChaosAmount),
            DivineAmount = SystemMath.Clamp(DivineAmount, 0m, maximumDivines)
        };
    }
}

public sealed record PricingPreferences
{
    internal const int MaximumRitualDelayMs = 50;
    internal const int MinimumRitualPurchaseLimit = 500;
    internal const int MaximumRitualPurchaseLimit = 5000;
    internal const decimal MaximumRitualReviewValue = 10000000m;
    private static string DefaultItemGoodUnit => HostGame.IsPoE2 ? "chaos" : "exalted";
    private static PricingThresholdSettings CreateDefaultPickup() => new() { Unit = "exalted" };
    private static PricingThresholdSettings CreateDefaultEssence() => new() { Enabled = !HostGame.IsPoE2, Unit = "chaos", ShowPriceOverlay = HostGame.IsPoE2 };
    private static PricingThresholdSettings CreateDefaultItemGoodValue() => new() { Unit = DefaultItemGoodUnit };
    private static PricingThresholdSettings CreateDefaultRitualValue(bool enabled = false) => new() { Enabled = enabled, Unit = "exalted", ExaltedAmount = 10m };

    public string PoE1Source { get; init; } = "poe.ninja";
    public string PoE2Source { get; init; } = "poe.ninja";
    private string? _legacyPoE2Structure;

    [JsonProperty("PoE2Structure")]
    private string? LegacyPoE2Structure { set => _legacyPoE2Structure = value; }

    private string LegacyThresholdUnit => HostGame.IsPoE2 && _legacyPoE2Structure == "chaos-divine" ? "chaos" : "exalted";
    public PricingThresholdSettings Pickup { get; init; } = CreateDefaultPickup();
    public PricingThresholdSettings Essence { get; init; } = CreateDefaultEssence();
    public PricingThresholdSettings ItemGoodValue { get; init; } = CreateDefaultItemGoodValue();
    public PricingThresholdSettings EssenceGoodValue { get; init; } = new() { Unit = "chaos" };
    public bool ExpeditionShowPriceOverlay { get; init; } = HostGame.IsPoE2;
    public bool ExpeditionPlanValuableRoute { get; init; } = HostGame.IsPoE2;
    public PricingThresholdSettings ExpeditionGoodValue { get; init; } = new() { Unit = "chaos" };
    public bool RitualShowPriceOverlay { get; init; } = HostGame.IsPoE2;
    public bool RitualDeferAllTributeToKing { get; init; }
    public bool RitualIgnoreItemsWithoutPriceData { get; init; } = HostGame.IsPoE2;
    public bool RitualRerollAfterProcessing { get; init; } = HostGame.IsPoE2;
    public bool RitualOfferLeftoverTribute { get; init; } = HostGame.IsPoE2;
    public bool RitualCloseFavoursAfterProcessing { get; init; } = HostGame.IsPoE2;
    public bool RitualShowCurrencyMade { get; init; } = HostGame.IsPoE2;
    public bool RitualSkipCompletedAltarsAfterClosing { get; init; } = HostGame.IsPoE2;
    public PricingThresholdSettings RitualGoodValue { get; init; } = CreateDefaultRitualValue();
    public PricingThresholdSettings RitualDeferAndBuy { get; init; } = CreateDefaultRitualValue(HostGame.IsPoE2);
    public bool RitualPauseForHighValueItems { get; init; } = true;
    public PricingThresholdSettings RitualReviewValue { get; init; } = new() { Unit = "divine", DivineAmount = 20m };
    public bool RitualOnlyBuyOmens { get; init; }
    public int RitualActionDelayMs { get; init; }
    public int RitualPurchaseLimit { get; init; } = 3000;

    internal bool RitualAutomationEnabled => RitualDeferAllTributeToKing || RitualDeferAndBuy.Enabled;
    internal bool ShowRitualCurrencyMade => RitualCloseFavoursAfterProcessing && RitualShowCurrencyMade;

    internal PricingProvider GetProvider(PricingHost host)
        => (host == PricingHost.PoE2 ? PoE2Source : PoE1Source) switch
        {
            "poe.watch" => PricingProvider.PoeWatch,
            "poe2scout" when host == PricingHost.PoE2 => PricingProvider.Poe2Scout,
            _ => PricingProvider.PoeNinja
        };

    internal bool MatchesMarket(PricingMarket market, PricingHost host)
        => market.Host == host && market.Provider == GetProvider(host);

    internal PricingPreferences Normalize() => this with
    {
        PoE1Source = PoE1Source is "poe.watch" or "poe.ninja" ? PoE1Source : "poe.ninja",
        PoE2Source = PoE2Source is "poe.watch" or "poe.ninja" or "poe2scout" ? PoE2Source : "poe.ninja",
        _legacyPoE2Structure = null,
        Pickup = (Pickup ?? CreateDefaultPickup()).Normalize(LegacyThresholdUnit),
        Essence = (Essence ?? CreateDefaultEssence()).Normalize(LegacyThresholdUnit),
        ItemGoodValue = (ItemGoodValue ?? CreateDefaultItemGoodValue()).Normalize(DefaultItemGoodUnit),
        EssenceGoodValue = (EssenceGoodValue ?? new PricingThresholdSettings { Unit = "chaos" }).Normalize("chaos"),
        ExpeditionGoodValue = (ExpeditionGoodValue ?? new PricingThresholdSettings { Unit = "chaos" }).Normalize("chaos"),
        RitualGoodValue = (RitualGoodValue ?? CreateDefaultRitualValue()).Normalize("exalted"),
        RitualDeferAndBuy = (RitualDeferAndBuy ?? CreateDefaultRitualValue(HostGame.IsPoE2)).Normalize(LegacyThresholdUnit),
        RitualReviewValue = (RitualReviewValue ?? new() { Unit = "divine", DivineAmount = 20m }).Normalize(LegacyThresholdUnit, MaximumRitualReviewValue),
        RitualActionDelayMs = SystemMath.Clamp(RitualActionDelayMs, 0, MaximumRitualDelayMs),
        RitualPurchaseLimit = SystemMath.Clamp(RitualPurchaseLimit, MinimumRitualPurchaseLimit, MaximumRitualPurchaseLimit)
    };

}

public partial class ClickItSettings
{
    internal bool CanClickCompletedRitualAltars(int areaRevision)
        => ClickRitualCompleted.Value && (!HostGame.IsPoE2 || !Pricing.RitualCloseFavoursAfterProcessing
            || TransientState.RuntimeCache.RitualFavoursClosedArea != areaRevision
            || !Pricing.RitualSkipCompletedAltarsAfterClosing && Environment.TickCount64 >= TransientState.RuntimeCache.RitualFavoursReopenUntil);

    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    [SettingsBackendOnly]
    public PricingPreferences Pricing { get; set; } = new();

    [IgnoreMenu]
    [JsonIgnore]
    public CustomNode PricingPanel { get; internal set; } = new();
}
