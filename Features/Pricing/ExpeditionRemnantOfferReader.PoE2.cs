namespace ClickIt.Features.Pricing;

// Reads the same encounter and recipe tables used by the combinations window. One instance is
// owned by the Expedition refresh path; the resulting facts are never read from the draw callback.
internal sealed class ExpeditionRemnantOfferReader
{
    // AutoExpedition identifies this component on Expedition2Encounter entities. The data and
    // its contents are validated on every read so an absent component cannot authorize a click.
    private const ushort EncounterDataHash = 0x87B2;
    private int _area = -1;
    private long _retryTablesAt;
    private ExpeditionRemnantOfferPolicy.Recipe[]? _recipes;
    private sealed record Cached(long Address, ExpeditionRemnantOfferPolicy.Shape Shape, string? Selection,
        PricingSnapshot Market, bool Available, ExpeditionRemnantOfferPolicy.Offer? Best);
    private readonly Dictionary<long, Cached> _cached = [];

    internal IReadOnlyList<ExpeditionRemnantOfferPolicy.Recipe>? RecipesForArea(int area) => _area == area ? _recipes : null;

    internal static bool MatchesOpenWindow(Entity entity, IReadOnlyList<Expedition2WindowOption> options)
    {
        try
        {
            if (ReadEncounterData(entity) is not { } data || data.RuneCount is < 1 or > 12 || data.SelectedRecipe is { Address: not 0 })
                return false;
            int slot = data.FixedRunePosition;
            string runeId = FixedRuneId(data);
            bool pinned = slot >= 0 && !string.IsNullOrWhiteSpace(runeId);
            if (slot < -1 || slot >= data.RuneCount || (slot >= 0) != pinned || options.Count is < 1 or > 512)
                return false;
            foreach (Expedition2WindowOption option in options)
            {
                Expedition2Recipe? recipe = option?.Recipe;
                if (recipe == null || recipe.Address == 0 || string.IsNullOrWhiteSpace(recipe.Id)
                    || recipe.RuneCountRequired is < 1 || recipe.RuneCountRequired > data.RuneCount)
                    return false;
                if (pinned && (recipe.Runes == null || slot >= recipe.Runes.Count
                    || !string.Equals(recipe.Runes[slot]?.Id, runeId, StringComparison.Ordinal)))
                    return false;
            }
            return true;
        }
        catch { return false; }
    }

    internal bool TryRead(GameController controller, Entity entity, PricingSnapshot market,
        out ExpeditionRemnantOfferPolicy.Offer? best, out bool hasSelection, out ExpeditionRemnantOfferPolicy.Shape shape)
    {
        best = null;
        hasSelection = false;
        shape = default;
        try
        {
            int area = EntityEventHub.Instance.AreaRevision;
            if (_area != area)
            {
                _area = area;
                _recipes = null;
                _retryTablesAt = 0;
                _cached.Clear();
            }
            if (_recipes == null)
            {
                long now = Environment.TickCount64;
                if (now < _retryTablesAt)
                    return false;
                _retryTablesAt = now + 1000;
                if (!TryReadRecipes(controller, out var recipes) || EntityEventHub.Instance.AreaRevision != area)
                    return false;
                _recipes = recipes;
            }
            if (ReadEncounterData(entity) is not { } data)
                return false;
            long address = data.Address;

            var states = entity.GetComponent<StateMachine>()?.States;
            if (states == null)
                return false;
            bool? rerolled = null;
            foreach (var state in states)
                if (state?.Name == "is_rerolled")
                {
                    rerolled = state.Value > 0;
                    break;
                }
            Expedition2Recipe? selected = data.SelectedRecipe;
            string? selectedId = selected is { Address: not 0 } ? selected.Id : null;
            if (selected is { Address: not 0 } && string.IsNullOrWhiteSpace(selectedId))
                return false;
            hasSelection = !string.IsNullOrWhiteSpace(selectedId);
            // A rolled remnant must have a selected recipe. Without a state entry an unselected
            // remnant can still be evaluated; a selected one cannot safely be classified as rolled.
            if (!rerolled.HasValue && hasSelection)
                return false;
            rerolled ??= false;
            if (rerolled.Value && !hasSelection)
                return false;
            shape = new ExpeditionRemnantOfferPolicy.Shape(data.RuneCount, data.FixedRunePosition, FixedRuneId(data),
                controller.IngameState.Data.CurrentAreaLevel, controller.IngameState.ServerData.League ?? string.Empty,
                rerolled.Value ? selectedId : null);
            long id = entity.Id;
            if (id <= 0)
                return false;
            if (_cached.TryGetValue(id, out Cached? cached) && cached.Address == address && cached.Shape == shape
                && cached.Selection == selectedId && ReferenceEquals(cached.Market, market))
            {
                best = cached.Best;
                return cached.Available;
            }
            bool available = ExpeditionRemnantOfferPolicy.TryBest(shape, _recipes,
                (name, metadata, quantity) => ExpeditionPriceOverlay.Quote(market, name, metadata, quantity), out best);
            if (_cached.Count >= 512 && !_cached.ContainsKey(id))
                _cached.Clear();
            _cached[id] = new(address, shape, selectedId, market, available, best);
            return available;
        }
        catch
        {
            // Remnants and the game's data tables can disappear while the area changes.
            return false;
        }
    }

    internal static bool MatchesUnselectedShape(GameController controller, Entity entity, ExpeditionRemnantOfferPolicy.Shape shape)
        => TryReadUnselectedShape(controller, entity, out var current) && current == shape;

    internal static bool TryReadUnselectedShape(GameController controller, Entity entity, out ExpeditionRemnantOfferPolicy.Shape shape)
    {
        shape = default;
        try
        {
            if (ReadEncounterData(entity) is not { } data || data.SelectedRecipe is { Address: not 0 }
                || data.RuneCount is < 1 or > 12 || entity.GetComponent<StateMachine>()?.States is not { } states
                || states.AsValueEnumerable().Any(state => state is { Name: "is_rerolled", Value: > 0 }))
                return false;
            shape = new(data.RuneCount, data.FixedRunePosition, FixedRuneId(data), controller.IngameState.Data.CurrentAreaLevel,
                controller.IngameState.ServerData.League ?? string.Empty, null);
            return true;
        }
        catch { return false; }
    }

    private static Expedition2EncounterData? ReadEncounterData(Entity entity)
        => entity.IsValid && entity.Address != 0 && entity.HashComponents is { } components
            && components.TryGetValue(EncounterDataHash, out long address) && address != 0
            && RemoteMemoryObject.GetObjectStatic<Expedition2EncounterData>(address) is { } data && data.Address == address
            ? data : null;

    private static string FixedRuneId(Expedition2EncounterData data)
        => data.FixedRune is { Address: not 0 } rune ? rune.Id ?? string.Empty : string.Empty;

    private static bool TryReadRecipes(GameController controller, out ExpeditionRemnantOfferPolicy.Recipe[] recipes)
    {
        recipes = [];
        int area = EntityEventHub.Instance.AreaRevision;
        var sourceRecipes = controller.Files.Expedition2Recipes.EntriesList;
        if (sourceRecipes == null || sourceRecipes.Count is < 1 or > 10000)
            return false;

        List<ExpeditionRemnantOfferPolicy.Recipe> readRecipes = new(sourceRecipes.Count);
        foreach (var recipe in sourceRecipes)
        {
            if (recipe == null || recipe.Address == 0)
                return false;
            string id = recipe.Id ?? string.Empty;
            var runes = recipe.Runes;
            if (string.IsNullOrWhiteSpace(id) || runes == null || runes.Count > 12)
                return false;
            string[] runeIds = runes.Select(rune => rune?.Id ?? string.Empty).ToArray();
            var reward = recipe.Reward;
            readRecipes.Add(new(id, recipe.RuneCountRequired, recipe.MinLevelReq, recipe.MaxLevelReq,
                runeIds, reward?.BaseName, reward?.Metadata, recipe.RewardCount));
        }
        if (EntityEventHub.Instance.AreaRevision != area)
            return false;
        recipes = readRecipes.ToArray();
        return true;
    }
}
