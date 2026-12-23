namespace ClickIt.Features.Labels.Inventory;

internal static class SalvageEquipment
{
    internal const string CategoryId = "salvageable-equipment";
    private const string RulePrefix = "special:salvage-";
    private const int TwoCurrencyQuality = 10;

    private static readonly ClickItSettings.ItemSubtypeDefinition[] Whetstones =
        Create("Whetstone", "Martial weapons, including bows, crossbows, quarterstaves, spears, talismans, and traps");
    private static readonly ClickItSettings.ItemSubtypeDefinition[] Etchers = Create("Etcher", "Wands, staves (excluding quarterstaves), and sceptres");
    private static readonly ClickItSettings.ItemSubtypeDefinition[] Armourers = Create("Armourer", "Helmets, body armour, gloves, boots, shields, and foci");
    private static readonly ClickItSettings.ItemSubtypeDefinition[] Glassblowers = Create("Glassblower", "Flasks and charms");

    internal static readonly ClickItSettings.ItemSubtypeDefinition[] Subtypes = [.. Whetstones, .. Etchers, .. Armourers, .. Glassblowers];

    internal static readonly string[] Rules = Subtypes.SelectMany(static subtype => subtype.MetadataIdentifiers).ToArray();

    private static ClickItSettings.ItemSubtypeDefinition[] Create(string currency, string equipment)
    {
        string id = currency.ToLowerInvariant() + "s";
        return
        [
            new("2-plus-" + id, "2+ " + currency + "s", [RulePrefix + "2-plus-" + id], ItemCategoryCatalog.Game.PoE2,
                Tooltip: equipment + " with 10 quality or higher. Each 5 quality gives one currency, and leftover quality can give one extra."),
            new("1-" + id, "1 " + currency, [RulePrefix + "1-" + id], ItemCategoryCatalog.Game.PoE2,
                Tooltip: equipment + " with 1-9 quality. At 1-4 quality there is a chance of one. At 5-9 quality one is guaranteed, with a chance of two at 6-9 quality.")
        ];
    }

    internal static bool IsRule(string rule) => rule.StartsWith(RulePrefix, StringComparison.OrdinalIgnoreCase);

    internal static string? GetRule(string metadata, int quality)
    {
        return quality > 0 && GetRecipe(metadata) is { } recipe
            ? recipe[quality >= TwoCurrencyQuality ? 0 : 1].MetadataIdentifiers[0] : null;
    }

    internal static int ReadQuality(string metadata, Entity? item, bool onGround = false)
    {
        if (item == null || GetRecipe(metadata) == null)
            return 0;
        try
        {
            return (onGround ? EntityHelpers.TryGetWorldItemEntity(item) : item)?.GetComponent<Quality>()?.ItemQuality ?? 0;
        }
        catch { return 0; }
    }

    private static ClickItSettings.ItemSubtypeDefinition[]? GetRecipe(string metadata)
    {
        ReadOnlySpan<char> path = metadata.AsSpan();
        if (path.StartsWith("Metadata/", StringComparison.OrdinalIgnoreCase))
            path = path["Metadata/".Length..];
        if (path.StartsWith("Items/Armours/", StringComparison.OrdinalIgnoreCase))
            return Armourers;
        if (path.StartsWith("Items/Flasks/", StringComparison.OrdinalIgnoreCase))
            return Glassblowers;
        if (!path.StartsWith("Items/Weapons/", StringComparison.OrdinalIgnoreCase))
            return null;
        if (path.Contains("/Wands/", StringComparison.OrdinalIgnoreCase)
            || path.Contains("/Sceptres/", StringComparison.OrdinalIgnoreCase)
            || path.Contains("/Staves/FourStaff", StringComparison.OrdinalIgnoreCase))
            return Etchers;
        ReadOnlySpan<string> martialClasses = ["/Axes/", "/OneHandAxes/", "/TwoHandAxes/", "/Bows/", "/Claws/",
            "/Crossbows/", "/Daggers/", "/Flails/", "/OneHandMaces/", "/TwoHandMaces/", "/Staves/FourQuarterstaff",
            "/OneHandSpears/", "/OneHandSwords/", "/TwoHandSwords/", "/Talismans/", "/Traps/"];
        foreach (string itemClass in martialClasses)
            if (path.Contains(itemClass, StringComparison.OrdinalIgnoreCase))
                return Whetstones;
        return null;
    }
}
