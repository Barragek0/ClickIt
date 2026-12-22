namespace ClickIt.Features.Pricing;

internal enum PricingTableSort { Item, Category, Price }

internal sealed class PricingTableIndex
{
    private readonly FrozenDictionary<string, string> _labels;
    private readonly ImmutableArray<PricingDisplayRow> _byItem;
    private readonly ImmutableArray<PricingDisplayRow> _byCategory;
    private readonly ImmutableArray<PricingDisplayRow> _byPrice;

    private PricingTableIndex(ImmutableArray<PricingDisplayRow> rows, ImmutableArray<PricingCategoryLabel> categoryLabels)
    {
        _labels = categoryLabels.DistinctBy(category => category.Id, StringComparer.OrdinalIgnoreCase)
            .ToFrozenDictionary(category => category.Id, category => category.Label, StringComparer.OrdinalIgnoreCase);
        _byItem = rows.OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Variant, StringComparer.OrdinalIgnoreCase).ToImmutableArray();
        _byCategory = _byItem.OrderBy(row => GetCategoryLabel(row.Category), StringComparer.OrdinalIgnoreCase).ToImmutableArray();
        _byPrice = _byItem.OrderBy(row => row.DivinePrice ?? decimal.MaxValue).ToImmutableArray();
        ItemNames = _byItem.Select(row => row.Name).Distinct().ToImmutableArray();
        CategoryNames = _byCategory.Select(row => GetCategoryLabel(row.Category)).Distinct().ToImmutableArray();
        Prices = _byPrice.Select(row => row.DivinePrice).Distinct().ToImmutableArray();
    }

    public static PricingTableIndex Create(ImmutableArray<PricingDisplayRow> rows, ImmutableArray<PricingCategoryLabel> categoryLabels)
        => new(rows, categoryLabels);

    public ImmutableArray<string> ItemNames { get; }
    public ImmutableArray<string> CategoryNames { get; }
    public ImmutableArray<decimal?> Prices { get; }

    public string GetCategoryLabel(string id) => _labels.GetValueOrDefault(id, id);

    public ImmutableArray<PricingDisplayRow> GetRows(PricingTableSort sort) => sort switch
    {
        PricingTableSort.Category => _byCategory,
        PricingTableSort.Price => _byPrice,
        _ => _byItem
    };
}
