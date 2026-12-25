namespace ClickIt.Tests.PoE2.Features.Pricing;

using global::ClickIt.Features.Pricing;

[TestClass]
public class ExpeditionRemnantOfferPolicyTests
{
    private static readonly ExpeditionRemnantOfferPolicy.Recipe[] Recipes =
    [
        new("low", 2, 1, 100, ["A", "B"], "Low", "Metadata/Items/Currency/Low", 1),
        new("high", 3, 1, 100, ["A", "C", "D"], "High", "Metadata/Items/Currency/High", 3),
        new("wrong-rune", 3, 1, 100, ["X", "C", "D"], "Wrong", "Metadata/Items/Currency/Wrong", 1),
        new("skill", 2, 1, 100, ["A", "B"], null, null, 1)
    ];

    private static decimal? Quote(string name, string? metadata, int count)
        => name switch { "Low" => 1m, "High" => 2m * count, "Wrong" => 100m, _ => null };

    [TestMethod]
    [TestCategory("Regression")]
    public void ShorterRecipeCanBeMostValuableOnFourSocketRemnant()
    {
        var shape = new ExpeditionRemnantOfferPolicy.Shape(4, 0, "Moon", 81, "Standard", null);
        ExpeditionRemnantOfferPolicy.Recipe[] recipes =
        [
            new("blossom", 4, 1, 100, ["Moon", "Cyclonic", "Lightning", "Protective"], "Blossom", null, 1),
            new("scrap4", 2, 1, 100, ["Moon", "Adaptive"], "Scrap", null, 4),
            new("scrap6", 3, 1, 100, ["Moon", "Adaptive", "Cold"], "Scrap", null, 6),
            new("wrong", 3, 1, 100, ["Other", "Adaptive", "Cold"], "Wrong", null, 1)
        ];
        ExpeditionRemnantOfferPolicy.TryBest(shape, recipes,
            static (name, _, count) => name switch { "Blossom" => 0.68m, "Scrap" => 0.187m * count, _ => 10m }, out var best).Should().BeTrue();
        best!.Value.RecipeId.Should().Be("scrap6");
        best.Value.Quantity.Should().Be(6);
        best.Value.Price.Should().Be(1.122m);
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void UnpricedRewardsAreDistinctFromMissingOrInconsistentFacts()
    {
        var shape = new ExpeditionRemnantOfferPolicy.Shape(2, 0, "A", 80, "Standard", null);
        ExpeditionRemnantOfferPolicy.TryBest(shape, Recipes, static (_, _, _) => null, out var best).Should().BeTrue();
        best.Should().BeNull();
        ExpeditionRemnantOfferPolicy.TryBest(shape, null, Quote, out _).Should().BeFalse();
        ExpeditionRemnantOfferPolicy.TryBest(shape with { FixedRune = "" }, Recipes, Quote, out _).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void NoFixedRuneAndLockedRecipeFollowTheirOwnAvailabilityRules()
    {
        var unpinned = new ExpeditionRemnantOfferPolicy.Shape(3, -1, "", 80, "Standard", null);
        ExpeditionRemnantOfferPolicy.TryBest(unpinned, Recipes, Quote, out var best).Should().BeTrue();
        best!.Value.RecipeId.Should().Be("wrong-rune");
        ExpeditionRemnantOfferPolicy.TryBest(unpinned with { LockedRecipeId = "low" }, Recipes, Quote, out best).Should().BeTrue();
        best!.Value.RecipeId.Should().Be("low");
        ExpeditionRemnantOfferPolicy.TryBest(unpinned with { LockedRecipeId = "unknown" }, Recipes, Quote, out _).Should().BeFalse();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(false)]
    [DataRow(true)]
    public void AnUnreadableRecipeCannotBePresentedAsASkillReward(bool locked)
    {
        var recipe = Recipes[0] with { Runes = null! };
        var shape = new ExpeditionRemnantOfferPolicy.Shape(2, 0, "A", 80, "Standard", locked ? recipe.Id : null);
        ExpeditionRemnantOfferPolicy.TryBest(shape, [recipe], Quote, out var best).Should().BeFalse();
        best.Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ALeagueRewardAndInvalidRecipeRecordsDoNotDisplaceTheBestRealOffer()
    {
        var normal = Recipes[0];
        var special = normal with { Id = "saga", RewardName = "Saga", RewardMetadata = "Metadata/Items/Expedition/Expedition2LogbookSpecial" };
        var shape = new ExpeditionRemnantOfferPolicy.Shape(2, 0, "A", 80, "Standard", null);
        static decimal? RewardPrice(string name, string? _, int count) => name == "Saga" ? 500m : count;
        ExpeditionRemnantOfferPolicy.TryBest(shape, [normal, special], RewardPrice, out var best).Should().BeTrue();
        best!.Value.RecipeId.Should().Be(normal.Id);
        ExpeditionRemnantOfferPolicy.TryBest(shape with { League = "Aldur" }, [normal, special], RewardPrice, out best).Should().BeTrue();
        best!.Value.RecipeId.Should().Be(special.Id);
        ExpeditionRemnantOfferPolicy.TryBest(shape, [normal with { Id = " " }], RewardPrice, out best).Should().BeFalse();
        best.Should().BeNull();
    }
}
