namespace ClickIt.Features.Pricing;

// Immutable facts read from the host allow the same eligibility rule to serve the ground preview and click path.
internal static class ExpeditionRemnantOfferPolicy
{
    internal const float BlastExtent = 2.25f;
    internal readonly record struct Shape(int Sockets, int FixedSlot, string FixedRune, int AreaLevel, string League,
        string? LockedRecipeId);
    internal sealed record Recipe(string Id, int RuneCount, int MinimumLevel, int MaximumLevel, string[] Runes,
        string? RewardName, string? RewardMetadata, int RewardCount);
    internal readonly record struct Offer(string RecipeId, string Name, int Quantity, decimal Price);

    private const string AldursSaga = "Metadata/Items/Expedition/Expedition2LogbookSpecial";

    // False means that the facts cannot establish the offered recipes. An empty result after a true
    // return means the layout is known but none of its item rewards have a usable market quote.
    internal static bool TryBest(Shape shape, IReadOnlyList<Recipe>? recipes,
        Func<string, string?, int, decimal?> quote, out Offer? best)
    {
        best = null;
        if (shape.Sockets is < 1 or > 12 || shape.AreaLevel < 1 || recipes == null || recipes.Count == 0
            || shape.FixedSlot < -1 || shape.FixedSlot >= shape.Sockets || quote == null)
            return false;

        bool locked = !string.IsNullOrEmpty(shape.LockedRecipeId);
        bool pinned = shape.FixedSlot >= 0 && !string.IsNullOrEmpty(shape.FixedRune);
        if ((shape.FixedSlot >= 0) != !string.IsNullOrEmpty(shape.FixedRune))
            return false;
        bool foundRecipe = false;
        foreach (Recipe recipe in recipes)
        {
            if (locked)
            {
                if (!string.Equals(shape.LockedRecipeId, recipe.Id, StringComparison.Ordinal))
                    continue;
            }
            else
            {
                // Pin-generation weights do not restrict shorter recipes on an existing remnant.
                if (recipe.RuneCount < 1 || recipe.RuneCount > shape.Sockets || recipe.MinimumLevel > shape.AreaLevel || recipe.MaximumLevel < shape.AreaLevel)
                    continue;
                if (recipe.Runes == null)
                    return false;
                if (pinned && (shape.FixedSlot >= recipe.Runes.Length
                    || !string.Equals(recipe.Runes[shape.FixedSlot], shape.FixedRune, StringComparison.Ordinal)))
                    continue;
                if (shape.League?.Contains("Aldur", StringComparison.OrdinalIgnoreCase) != true
                    && string.Equals(recipe.RewardMetadata, AldursSaga, StringComparison.OrdinalIgnoreCase))
                    continue;
            }
            if (string.IsNullOrWhiteSpace(recipe.Id) || recipe.MinimumLevel < 0 || recipe.MaximumLevel < recipe.MinimumLevel
                || recipe.Runes == null)
                return false;
            foundRecipe = true;
            if (string.IsNullOrWhiteSpace(recipe.RewardName))
                continue;
            int quantity = SystemMath.Max(1, recipe.RewardCount);
            decimal? price = quote(recipe.RewardName, recipe.RewardMetadata, quantity);
            if (price is > 0m && (best == null || price > best.Value.Price))
                best = new Offer(recipe.Id, recipe.RewardName, quantity, price.Value);
        }
        return foundRecipe;
    }
}
