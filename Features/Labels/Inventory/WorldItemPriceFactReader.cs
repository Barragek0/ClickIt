namespace ClickIt.Features.Labels.Inventory;

internal readonly record struct GroundItemPriceFacts(MarketItemKey Key, int Quantity, string? Metadata = null);

internal static class WorldItemPriceFactReader
{
    // These exchange categories use the base name as the trade identity.
    private static readonly ItemCategoryDefinition[] StackableCategories = ItemCategoryCatalog.All
        .Where(category => category.Id is "currency" or "divination-cards" or "fossils" or "resonators"
            or "tattoos" or "runegrafts" or "scarabs" or "runes" or "soul-cores" or "idols" or "abyssal-eyes"
            or "augment-shards" or "catalysts" or "abyssal-bones" or "expedition-materials" or "liquid-emotions"
            or "map-fragments" or "breachstones" or "omens" or "rogue-markers")
        .ToArray();

    public static GroundItemPriceFacts? Read(Entity worldItem, bool isPoE2)
    {
        try
        {
            Entity? item = EntityHelpers.TryGetWorldItemEntity(worldItem);
            if (item == null)
                return null;
            string metadata = EntityHelpers.ResolveWorldItemMetadataPath(worldItem, item);
            return ReadItem(item, metadata, item.GetComponent<Base>(), isPoE2);
        }
        catch
        {
            return null;
        }
    }

    internal static GroundItemPriceFacts? ReadItem(Entity item, string metadata, Base? baseItem, bool isPoE2, bool includeOtherStackables = false)
    {
        try
        {
            string? name = baseItem?.Name;
            object? stack = item.GetComponent<StackComponent>();
            if (stack == null)
            {
                if (isPoE2)
                    return CreateUncutGem(metadata, name, 1);
#if !CLICKIT_POE2
                if (metadata.StartsWith("Metadata/Items/Gems/", StringComparison.OrdinalIgnoreCase)
                    && baseItem != null && item.GetComponent<SkillGem>() is { } gem && gem.ImbuedGem?.Address is null or 0
                    && item.GetComponent<Quality>() is { } quality
                    && MarketItemKey.CreatePoE1SkillGem(name, gem.Level, quality.ItemQuality, baseItem.isCorrupted) is { } key)
                    return new(key, 1, metadata);
#endif
                return null;
            }
            if (!InventoryStackMatchService.TryReadStackSize(stack, out int quantity) || quantity <= 0)
                return null;
            return Create(metadata, name, quantity, isPoE2, includeOtherStackables);
        }
        catch
        {
            return null;
        }
    }

    internal static GroundItemPriceFacts? Create(string? metadata, string? name, int quantity, bool isPoE2, bool includeOtherStackables = false)
    {
        if (string.IsNullOrWhiteSpace(metadata) || string.IsNullOrWhiteSpace(name) || quantity <= 0)
            return null;
        if (isPoE2 && CreateUncutGem(metadata, name, quantity) is { } gem)
            return gem;
        bool isEssence = isPoE2
            ? ItemCategoryCatalog.TryGet("essences", out ItemCategoryDefinition essenceCategory) && Matches(essenceCategory, metadata, name, true)
            : metadata.StartsWith("Metadata/Items/Currency/", StringComparison.OrdinalIgnoreCase)
                && ClickItSettings.EssenceAllTableNames.Contains(name, StringComparer.OrdinalIgnoreCase);
        if (isEssence)
            return new(MarketItemKey.Create(MarketItemKind.Essence, name), quantity, metadata);
        foreach (ItemCategoryDefinition category in StackableCategories)
        {
            if (category.IsAvailable(isPoE2) && Matches(category, metadata, name, isPoE2))
                return new(MarketItemKey.Create(MarketItemKind.Currency, name), quantity, metadata);
        }
        return includeOtherStackables && MarketItemKey.IsItemMetadata(metadata)
            ? new(MarketItemKey.Create(MarketItemKind.Currency, name), quantity, metadata) : null;
    }

    private static GroundItemPriceFacts? CreateUncutGem(string metadata, string? name, int quantity)
    {
        const string root = "Metadata/Items/Gems/";
        if (!metadata.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            return null;

        ReadOnlySpan<char> leaf = metadata.AsSpan(root.Length);
        string family;
        string baseName;
        int maximumLevel;
        if (leaf.StartsWith("SkillGemUncut", StringComparison.OrdinalIgnoreCase))
            (family, baseName, maximumLevel) = ("SkillGemUncut", "Uncut Skill Gem", 20);
        else if (leaf.StartsWith("ReservationGemUncut", StringComparison.OrdinalIgnoreCase))
            (family, baseName, maximumLevel) = ("ReservationGemUncut", "Uncut Spirit Gem", 20);
        else if (leaf.StartsWith("SupportGemUncut", StringComparison.OrdinalIgnoreCase))
            (family, baseName, maximumLevel) = ("SupportGemUncut", "Uncut Support Gem", 5);
        else
            return null;

        ReadOnlySpan<char> levelText = leaf[family.Length..];
        if (levelText.Length is < 1 or > 2 || levelText[0] == '0'
            || !int.TryParse(levelText, NumberStyles.None, CultureInfo.InvariantCulture, out int level)
            || level < 1 || level > maximumLevel)
            return null;

        string quoteName = $"{baseName} (Level {level.ToString(CultureInfo.InvariantCulture)})";
        if (!string.Equals(name, baseName, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(name, quoteName, StringComparison.OrdinalIgnoreCase))
            return null;
        return new(MarketItemKey.Create(MarketItemKind.Currency, quoteName), quantity, metadata);
    }

    private static bool Matches(ItemCategoryDefinition category, string metadata, string name, bool isPoE2)
        => MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(metadata, name, category.GetMetadataIdentifiers(isPoE2));
}
