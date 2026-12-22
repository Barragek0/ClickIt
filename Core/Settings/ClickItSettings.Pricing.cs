namespace ClickIt;

public sealed record PricingThresholdSettings
{
    public bool Enabled { get; init; }
    public bool ShowPriceOverlay { get; init; }
    public string Unit { get; init; } = "automatic";
    public decimal ExaltedAmount { get; init; } = 1m;
    public decimal ChaosAmount { get; init; } = 1m;
    public decimal DivineAmount { get; init; } = 1m;

    internal PricingThresholdSettings Normalize()
    {
        return this with
        {
            Unit = Unit is "exalted" or "chaos" or "divine" or "lower" ? Unit : "automatic",
            ExaltedAmount = SystemMath.Max(0m, ExaltedAmount),
            ChaosAmount = SystemMath.Max(0m, ChaosAmount),
            DivineAmount = SystemMath.Clamp(DivineAmount, 0m, 10m)
        };
    }
}

public sealed record PricingPreferences
{
    private static PricingThresholdSettings CreateDefaultPickup() => new() { Unit = "exalted" };
    private static PricingThresholdSettings CreateDefaultEssence() => new() { Enabled = true, Unit = "chaos" };

    public string PoE1Source { get; init; } = "poe.ninja";
    public string PoE2Source { get; init; } = "poe.ninja";
    public string PoE2Structure { get; init; } = "exalted-divine";
    public PricingThresholdSettings Pickup { get; init; } = CreateDefaultPickup();
    public PricingThresholdSettings Essence { get; init; } = CreateDefaultEssence();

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
        PoE2Structure = PoE2Structure == "chaos-divine" ? "chaos-divine" : "exalted-divine",
        Pickup = (Pickup ?? CreateDefaultPickup()).Normalize(),
        Essence = (Essence ?? CreateDefaultEssence()).Normalize()
    };

}

public partial class ClickItSettings
{
    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    [SettingsBackendOnly]
    public PricingPreferences Pricing { get; set; } = new();

    [IgnoreMenu]
    [JsonIgnore]
    public CustomNode PricingPanel { get; internal set; } = new();
}
