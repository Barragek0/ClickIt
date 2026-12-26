namespace ClickIt.Tests.PoE2.Features.Ritual;

using global::ClickIt.Features.Pricing;
using global::ClickIt.Features.Pricing.Providers;

[TestClass]
public class RitualPriceOverlayTests
{
    [DataTestMethod]
    [TestCategory("Settings")]
    [DataRow(false, false, false, false, false, false)]
    [DataRow(true, false, false, false, false, true)]
    [DataRow(false, true, false, false, false, true)]
    [DataRow(false, false, true, false, false, true)]
    [DataRow(false, false, false, true, true, true)]
    [DataRow(false, false, false, false, true, false)]
    public void PricingRefreshStaysEnabledForAnyRitualConsumer(bool prices, bool buy, bool offerAll, bool close, bool earnings, bool expected)
    {
        var settings = new ClickItSettings();
        settings.Pricing = settings.Pricing with
        {
            RitualShowPriceOverlay = prices,
            RitualDeferAndBuy = settings.Pricing.RitualDeferAndBuy with { Enabled = buy },
            RitualDeferAllTributeToKing = offerAll,
            RitualCloseFavoursAfterProcessing = close,
            RitualShowCurrencyMade = earnings
        };
        var overlay = new RitualPriceOverlay();
        overlay.IsEnabled(settings).Should().Be(expected);
        var queue = new DeferredDrawQueue();
        overlay.Refresh(new(null, null, default, settings));
        overlay.Current(settings).Should().BeNull();
        overlay.Draw(new(settings, null, null, default, null, queue));
        queue.GetPendingCount().Should().Be(0);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void DeferredReviewWarningIsScopedToTheExactOfferVersion()
    {
        RitualPriceOverlay.Offer warned = new(null!, 1, 101, 10, 45m, "45 d", default, Pause: RitualSpendingPolicy.Review.HighValue);
        RitualPriceOverlay.Frame frame = new(1, 0, 2, new(), default, null!, 1, [warned], true, 45m, 45m);
        frame.NeedsReview(warned).Should().BeTrue();
        frame.NeedsReview(warned with { Pause = RitualSpendingPolicy.Review.None }).Should().BeFalse();
        var deferred = frame with { DeferredReviews = [10] };
        deferred.NeedsReview(warned).Should().BeFalse();
        deferred.NeedsReview(warned with { Version = 11 }).Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void RitualFillsMissingCurrencyRatesInProviderOrder()
    {
        var primary = new PricingSnapshot(new(PricingHost.PoE2, PricingProvider.PoeNinja, "Test"), DateTimeOffset.UtcNow,
            new PriceRates(null, 20m), System.Collections.Frozen.FrozenDictionary<MarketItemKey, decimal>.Empty, []);
        var first = primary with { Market = primary.Market with { Provider = PricingProvider.Poe2Scout }, Rates = new PriceRates(250m, 25m) };
        var second = primary with { Market = primary.Market with { Provider = PricingProvider.PoeWatch }, Rates = new PriceRates(260m, 26m) };
        var sources = new RitualPriceOverlay.Sources(primary, first, second);

        sources.Rates.Should().Be(new PriceRates(250m, 20m));
        (sources with { First = null }).Rates.Should().Be(new PriceRates(260m, 20m));
        (sources with { Primary = null }).Rates.Should().Be(first.Rates);
        default(RitualPriceOverlay.Sources).Rates.Should().Be(default(PriceRates));
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CurrencySummaryUsesGoodItemValueCurrencyBelowOneDivine()
    {
        var rates = new PriceRates(200m, 20m);
        var preferences = new PricingPreferences();
        var chaos = preferences with { RitualGoodValue = new() { Unit = "chaos" } };
        RitualPriceOverlay.FormatEarnings(0.05m, rates, preferences).Should().Be("+10 ex");
        RitualPriceOverlay.FormatEarnings(0.05m, rates, chaos).Should().Be("+1 c");
        RitualPriceOverlay.FormatEarnings(1m, rates, chaos).Should().Be("+1 div");
        RitualPriceOverlay.FormatEarnings(0m, rates, preferences).Should().BeNull();
    }

    [DataTestMethod]
    [TestCategory("Boundary")]
    [DataRow(-1, 0)]
    [DataRow(0, 255)]
    [DataRow(3000, 255)]
    [DataRow(3500, 127)]
    [DataRow(4000, 0)]
    public void CurrencySummaryHoldsForThreeSecondsThenFadesOverOneSecond(int elapsed, int alpha)
        => RitualPriceOverlay.EarningsAlpha(elapsed).Should().Be(alpha);

    [TestMethod]
    [TestCategory("Regression")]
    public void RitualPricesUseGoodItemValueCurrencyBelowOneDivine()
    {
        var rates = new PriceRates(200m, 20m);
        var preferences = new PricingPreferences
        {
            RitualGoodValue = new() { Unit = "exalted", ExaltedAmount = 5m },
            RitualDeferAndBuy = new() { Unit = "chaos" }
        };
        RitualPriceOverlay.FormatPrice(0.025m, rates, preferences).Should().Be("5");
        RitualPriceOverlay.FormatPrice(0.04085m, rates, preferences).Should().Be("8.1");
        RitualPriceOverlay.FormatPrice(0.999m, rates, preferences).Should().Be("199.8");
        RitualPriceOverlay.FormatPrice(1m, rates, preferences).Should().Be("1 d");
        RitualPriceOverlay.FormatPrice(5.59m, rates, preferences).Should().Be("5.5 d");
        RitualPriceOverlay.FormatPrice(0.0001m, rates, preferences).Should().Be("<0.1");
        RitualPriceOverlay.FormatPrice(0.025m, rates, preferences with { RitualGoodValue = new() { Unit = "chaos" } })
            .Should().Be("0.5");
        RitualPriceOverlay.FormatPrice(0.025m, rates, preferences with { RitualGoodValue = new() { Unit = "divine" } })
            .Should().Be("5");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void RuneforgedQuoteDoesNotPriceTheOriginalGatecrasher()
    {
        var market = new PricingSnapshot(new(PricingHost.PoE2, PricingProvider.PoeNinja, "Test"), DateTimeOffset.UtcNow,
            default, System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<MarketItemKey, decimal>()), [])
        {
            DisplayRows = [new("stash:UniqueWeapons", "Gatecrasher", "baseType: Runeforged Sturdy Crossbow", 0.06578m, "divine", 0.06578m)]
        };
        RitualPriceOverlay.QuoteUnique(market, "Gatecrasher", "Sturdy Crossbow").Should().BeNull();
        RitualPriceOverlay.QuoteUnique(market, "Gatecrasher", "Runeforged Sturdy Crossbow").Should().Be(0.06578m);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void HornsOfByndenUsesTheRenamedQuoteForTheExactBase()
    {
        var price = new PricingDisplayRow("stash:UniqueArmours", "Horns of Brynden", "baseType: Rusted Greathelm", 0.003m, "divine", 0.003m);
        var market = new PricingSnapshot(new(PricingHost.PoE2, PricingProvider.PoeNinja, "Test"), DateTimeOffset.UtcNow,
            default, System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<MarketItemKey, decimal>()), [])
        {
            DisplayRows = [price]
        };
        decimal? quote = RitualPriceOverlay.QuoteUnique(market, "Horns of Bynden", "Rusted Greathelm");
        quote.Should().Be(0.003m);
        RitualSpendingPolicy.JoinedOffer offer = new(new(44, quote, 101), new(44, 410, false, RitualServerDataItemState.Available));
        RitualSpendingPolicy.CanReroll([offer], 0.0342m, 2608, true, 1000).Should().BeTrue();
        RitualPriceOverlay.QuoteUnique(market, "Horns of Bynden", "Runemastered Rusted Greathelm").Should().BeNull();
        RitualPriceOverlay.QuoteUnique(market with { DisplayRows = [price, new("stash:UniqueArmours", "Horns of Bynden",
            "baseType: Rusted Greathelm", 100m, "divine", 100m)] }, "Horns of Bynden", "Rusted Greathelm").Should().BeNull();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow((int)PricingProvider.PoeWatch, (int)PricingProvider.PoeNinja, (int)PricingProvider.Poe2Scout)]
    [DataRow((int)PricingProvider.PoeNinja, (int)PricingProvider.Poe2Scout, (int)PricingProvider.PoeWatch)]
    [DataRow((int)PricingProvider.Poe2Scout, (int)PricingProvider.PoeNinja, (int)PricingProvider.PoeWatch)]
    public void SameLeagueBackupPricesAnExactUniqueOnlyWhenThePreferredQuoteIsMissing(int primaryId, int firstId, int secondId)
    {
        PricingSnapshot Market(int id, string league, string baseType, decimal? value)
        {
            var provider = (PricingProvider)id;
            bool scout = provider == PricingProvider.Poe2Scout;
            var row = new PricingDisplayRow(scout ? "Uniques:accessory" : "stash:UniqueAccessories", "Mageblood",
                scout ? baseType : "baseType: " + baseType, value, "divine", value);
            return new(new(PricingHost.PoE2, provider, league), DateTimeOffset.UtcNow, default,
                System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<MarketItemKey, decimal>()), [])
            {
                DisplayRows = provider == PricingProvider.PoeWatch ? [] : [row],
                ExpeditionUniqueRows = provider == PricingProvider.PoeWatch ? [row] : []
            };
        }

        var missing = Market(primaryId, "Test", "Utility Belt", null);
        var exact = Market(firstId, "Test", "Utility Belt", 430m);
        var last = Market(secondId, "Test", "Utility Belt", 440m);
        var sources = new RitualPriceOverlay.Sources(missing, exact, last);
        RitualPriceOverlay.QuoteUnique(sources, "Mageblood", "Utility Belt").Price.Should().Be(430m);
        RitualPriceOverlay.QuoteUnique(sources with { Primary = Market(primaryId, "Test", "Utility Belt", 450m) }, "Mageblood", "Utility Belt")
            .Price.Should().Be(450m);
        RitualPriceOverlay.QuoteUnique(sources with { First = Market(firstId, "Other League", "Utility Belt", 1m) }, "Mageblood", "Utility Belt")
            .Price.Should().Be(440m);
        RitualPriceOverlay.QuoteUnique(sources with { First = null, Second = null }, "Mageblood", "Utility Belt").Price.Should().BeNull();
        RitualPriceOverlay.QuoteUnique(sources, "Mageblood", "Heavy Belt").Price.Should().BeNull();
        RitualPriceOverlay.QuoteUnique(sources with { Primary = Market(primaryId, "Test", "Heavy Belt", 450m) },
            "Mageblood", "Utility Belt").Price.Should().Be(430m);
        RitualPriceOverlay.QuoteUnique(sources with { Primary = Market(primaryId, "Test", "Utility Belt, variant: unknown", 450m) },
            "Mageblood", "Utility Belt").Price.Should().BeNull();

        var noData = new RitualPriceOverlay.Sources(missing, Market(firstId, "Test", "Utility Belt", null),
            Market(secondId, "Test", "Utility Belt", null));
        var noQuote = RitualPriceOverlay.QuoteUnique(noData, "Mageblood", "Utility Belt");
        noData.CanIgnoreMissingUnique(true, "Mageblood", "Utility Belt", noQuote).Should().BeTrue();
        noData.CanIgnoreMissingUnique(false, "Mageblood", "Utility Belt", noQuote).Should().BeFalse();
        noData.CanIgnoreMissingUnique(true, null, "Utility Belt", noQuote).Should().BeFalse();
        (noData with { Second = null }).CanIgnoreMissingUnique(true, "Mageblood", "Utility Belt", noQuote).Should().BeFalse();
        (noData with { Second = Market(secondId, "Other League", "Utility Belt", null) })
            .CanIgnoreMissingUnique(true, "Mageblood", "Utility Belt", noQuote).Should().BeFalse();
        var ambiguous = noData with { Primary = Market(primaryId, "Test", "Utility Belt, variant: unknown", 450m) };
        ambiguous.CanIgnoreMissingUnique(true, "Mageblood", "Utility Belt", RitualPriceOverlay.QuoteUnique(ambiguous, "Mageblood", "Utility Belt"))
            .Should().BeFalse();
        sources.CanIgnoreMissingUnique(true, "Mageblood", "Utility Belt", RitualPriceOverlay.QuoteUnique(sources, "Mageblood", "Utility Belt"))
            .Should().BeFalse();
        sources.CanIgnoreMissingUnique(true, "Mageblood", "Heavy Belt", RitualPriceOverlay.QuoteUnique(sources, "Mageblood", "Heavy Belt"))
            .Should().BeFalse("a priced name paired with an unexpected base requires investigation");
        noData.CanIgnoreMissingUnique(true, "Guiding Palm", "Shrine Sceptre", default).Should().BeFalse();
        noData.CanIgnoreMissingUnique(true, "Sekhema's Resolve", "Ring", default).Should().BeFalse();
        const string item = "New Currency";
        const string metadata = "Metadata/Items/Currency/New";
        noData.CanIgnoreMissingItem(true, item, metadata, default).Should().BeTrue();
        noData.CanIgnoreMissingItem(false, item, metadata, default).Should().BeFalse();
        noData.CanIgnoreMissingItem(true, null, metadata, default).Should().BeFalse();
        (noData with { First = null }).CanIgnoreMissingItem(true, item, metadata, default).Should().BeFalse();
        var unmatched = noData with { First = exact with { DisplayRows = [new("currency", "Old Currency Name", metadata, 2m, "exalted", null)] } };
        unmatched.CanIgnoreMissingItem(true, item, metadata, default).Should().BeFalse();
        noData.CanIgnoreMissingItem(true, item, metadata, (1m, (PricingProvider)firstId)).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ScoutAggregateCannotHideKnownNinjaVariantAmbiguity()
    {
        var scout = new PricingSnapshot(new(PricingHost.PoE2, PricingProvider.Poe2Scout, "Test"), DateTimeOffset.UtcNow, default,
            System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<MarketItemKey, decimal>()), [])
        {
            DisplayRows = [new("Uniques:jewel", "Voices", "Sapphire", 1m, "divine", 1m)]
        };
        var ninja = scout with
        {
            Market = scout.Market with { Provider = PricingProvider.PoeNinja },
            DisplayRows = [new("stash:UniqueJewels", "Voices", "baseType: Sapphire, corrupted: True", 400m, "divine", 400m)]
        };
        var pending = new RitualPriceOverlay.Sources(scout, null, null);
        pending.HasNinjaVariantData.Should().BeFalse();
        var sources = pending with { First = ninja };
        sources.HasNinjaVariantData.Should().BeTrue();
        var quote = RitualPriceOverlay.QuoteUnique(sources, "Voices", "Sapphire");
        quote.Price.Should().BeNull();
        quote.Provider.Should().Be(PricingProvider.PoeNinja);
        RitualPriceOverlay.QuoteUnique(sources with { First = ninja with { DisplayRows = [] } }, "Voices", "Sapphire").Price.Should().Be(1m);
        var watch = ninja with { Market = ninja.Market with { Provider = PricingProvider.PoeWatch },
            ExpeditionUniqueRows = ninja.DisplayRows, DisplayRows = [] };
        var delegated = pending with { First = watch };
        delegated.HasNinjaVariantData.Should().BeTrue();
        RitualPriceOverlay.QuoteUnique(delegated, "Voices", "Sapphire").Should().Be(quote);
        (delegated with { First = watch with { ExpeditionUniqueRows = [] } }).HasNinjaVariantData.Should().BeFalse();
    }

    [TestMethod]
    public void ConflictingPricesForOneUniqueBaseRequireManualReview()
    {
        var market = new PricingSnapshot(new(PricingHost.PoE2, PricingProvider.PoeNinja, "Test"), DateTimeOffset.UtcNow, default,
            System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<MarketItemKey, decimal>()), [])
        {
            DisplayRows = [
                new("stash:UniqueArmours", "Unique", "baseType: Jacket", 0.003m, "divine", 0.003m),
                new("stash:UniqueArmours", "Unique", "baseType: Jacket", 100m, "divine", 100m),
                new("stash:UniqueArmours", "Unique", "baseType: Runemastered Jacket", 2m, "divine", 2m)]
        };
        var sources = new RitualPriceOverlay.Sources(market, null, null);
        RitualPriceOverlay.QuoteUnique(sources, "Unique", "Jacket", out bool variable).Price.Should().BeNull();
        variable.Should().BeTrue();
        RitualPriceOverlay.QuoteUnique(sources, "Unique", "Runemastered Jacket", out variable).Price.Should().Be(2m);
        variable.Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void NormalVowOfNaomaUsesItsOwnPriceWhenPoeWatchHasNoUniqueData()
    {
        var watch = new PricingSnapshot(new(PricingHost.PoE2, PricingProvider.PoeWatch, "Conquerors of Wraeclast"), DateTimeOffset.UtcNow, default,
            System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<MarketItemKey, decimal>()), []);
        var ninja = watch with
        {
            Market = watch.Market with { Provider = PricingProvider.PoeNinja },
            DisplayRows = PoeNinjaStashParser.Parse(JToken.Parse("""
                {"core":{"primary":"divine"},"lines":[
                  {"name":"Vow of Naoma","baseType":"Wayfarer Jacket","primaryValue":0.00333,"corrupted":false},
                  {"name":"Vow of Naoma","baseType":"Runemastered Wayfarer Jacket","primaryValue":0.1011,"corrupted":false}
                ]}
                """), PricingHost.PoE2, "UniqueArmours", default)
        };
        var sources = new RitualPriceOverlay.Sources(watch, ninja, null);
        var quote = RitualPriceOverlay.QuoteUnique(sources, "Vow of Naoma", "Wayfarer Jacket");
        quote.Price.Should().Be(0.00333m);
        quote.Provider.Should().Be(PricingProvider.PoeNinja);
        RitualPriceOverlay.QuoteUnique(sources, "Vow of Naoma", "Runemastered Wayfarer Jacket").Price.Should().Be(0.1011m);
        RitualPriceOverlay.QuoteUnique(sources, "The Dancing Mirage", "Wayfarer Jacket").Should().Be(quote);
        RitualPriceOverlay.QuoteUnique(sources, "The Dancing Mirage", "Runemastered Wayfarer Jacket").Price.Should().Be(0.1011m);
        RitualPriceOverlay.QuoteUnique(sources, "The Dancing Mirage", "Different Jacket").Price.Should().BeNull();
        RitualPriceOverlay.QuoteUnique(ninja with { Market = ninja.Market with { League = "Standard" } }, "The Dancing Mirage", "Wayfarer Jacket")
            .Should().BeNull("the permanent league can have the old unique");
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("Aerisvane's Wings", "Pledge of Absolution", "Burnished Gauntlets")]
    [DataRow("Infernoclasp", "Molten Tenet", "Plate Belt")]
    [DataRow("Kingsguard", "The Biting Gale", "Full Plate")]
    [DataRow("Husk of Dreams", "Reverie", "Shaman Mantle")]
    [DataRow("Keeper's Oblation", "Benevolence", "Commander Sword")]
    [DataRow("Rod of Enervation", "Sable Edge", "Covetous Blade")]
    [DataRow("Feast of Entropy", "Vile Communion", "Lapis Amulet")]
    [DataRow("Brynabas", "Byrnabas", "Wide Belt")]
    [DataRow("Splinter of Loratta", "Splinter of Lorrata", "Hardwood Spear")]
    [DataRow("Sekhema's Resolve Fire", "Safrin's Resolve", "Ring")]
    [DataRow("Sekhema's Resolve Cold", "Eshtera's Path", "Ring")]
    [DataRow("Sekhema's Resolve Lightning", "Zaida's Longevity", "Ring")]
    public void CatalogueRenamesResolveOnlyTheMatchingBaseThroughEachFeed(string oldName, string name, string baseName)
    {
        foreach (PricingProvider provider in new[] { PricingProvider.PoeNinja, PricingProvider.Poe2Scout, PricingProvider.PoeWatch })
        {
            bool scout = provider == PricingProvider.Poe2Scout;
            var row = new PricingDisplayRow(scout ? "Uniques:equipment" : "stash:UniqueArmours", name,
                scout ? baseName : $"baseType: {baseName}", 0.03m, "divine", 0.03m);
            var market = new PricingSnapshot(new(PricingHost.PoE2, provider, "Conquerors of Wraeclast"), DateTimeOffset.UtcNow, default,
                System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<MarketItemKey, decimal>()), [])
            {
                DisplayRows = provider == PricingProvider.PoeWatch ? [] : [row],
                ExpeditionUniqueRows = provider == PricingProvider.PoeWatch ? [row] : []
            };
            RitualPriceOverlay.QuoteUnique(market, oldName, baseName).Should().Be(0.03m);
            RitualPriceOverlay.QuoteUnique(market, oldName, $"Runemastered {baseName}").Should().BeNull();
        }
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("Guiding Palm", "GuidingPalmFire", "Guiding Palm of the Heart")]
    [DataRow("Guiding Palm", "GuidingPalmCold", "Guiding Palm of the Eye")]
    [DataRow("Guiding Palm", "GuidingPalmLightning", "Guiding Palm of the Mind")]
    [DataRow("Sekhema's Resolve", "EmberheartSeal", "Safrin's Resolve")]
    [DataRow("Sekhema's Resolve", "RimeveilSeal", "Eshtera's Path")]
    [DataRow("Sekhema's Resolve", "StormforgedSeal", "Zaida's Longevity")]
    public void SharedLegacyNameRequiresDisambiguatingArtwork(string name, string asset, string expected)
    {
        const string league = "Conquerors of Wraeclast";
        string folder = name == "Guiding Palm" ? "Weapons/OneHandWeapons/Scepters" : "Rings";
        string art = $"Art/2DItems/{folder}/Uniques/{asset}.dds";
        RitualPriceOverlay.ResolveSharedUniqueName(name, art, league).Should().Be(expected);
        RitualPriceOverlay.ResolveSharedUniqueName(null, art, league).Should().Be(expected);
        RitualPriceOverlay.ResolveSharedUniqueName(name, art + ".metadata", league).Should().Be(name);
        RitualPriceOverlay.ResolveSharedUniqueName(name, $"Art/Other/{asset}.dds", league).Should().Be(name);
        RitualPriceOverlay.ResolveSharedUniqueName(name, null, league).Should().Be(name);
        RitualPriceOverlay.ResolveSharedUniqueName(name, art, "Standard").Should().Be(name);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ChangedTabletBaseNamesMatchAndCorruptedQuotesCannotOverridePristineOffers()
    {
        var market = new PricingSnapshot(new(PricingHost.PoE2, PricingProvider.PoeNinja, "Conquerors of Wraeclast"), DateTimeOffset.UtcNow, default,
            System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<MarketItemKey, decimal>()), [])
        {
            DisplayRows = [
                new("stash:UniqueTablets", "Freedom of Faith", "baseType: Ritual Tablet", 0.3m, "divine", 0.3m),
                new("stash:UniqueArmours", "Vow of Naoma", "baseType: Wayfarer Jacket", 0.003m, "divine", 0.003m),
                new("stash:UniqueArmours", "Vow of Naoma", "baseType: Wayfarer Jacket, corrupted: True", 5m, "divine", 5m),
                new("stash:UniqueJewels", "Voices", "baseType: Sapphire, corrupted: True", 430m, "divine", 430m)]
        };
        RitualPriceOverlay.QuoteUnique(market, "Freedom of Faith", "Ritual Precursor Tablet").Should().Be(0.3m);
        RitualPriceOverlay.QuoteUnique(market, "Freedom of Faith", "Abyss Precursor Tablet").Should().BeNull();
        RitualPriceOverlay.QuoteUnique(market, "The Dancing Mirage", "Wayfarer Jacket").Should().Be(0.003m);
        RitualPriceOverlay.QuoteUnique(market, "Voices", "Sapphire").Should().BeNull();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("Chaos Orb", "Metadata/Items/Currency/CurrencyRerollRare", 3)]
    [DataRow("Omen of Sinistral Crystallisation", "Metadata/Items/Currency/OmenOnPerfectEssencePrefix", 2)]
    [DataRow("Bat Idol", "Metadata/Items/SoulCores/IdolBat", 1)]
    public void ExchangePriceUsesExactMetadataWhenAMarketLacksTheDisplayName(string name, string path, int count)
    {
        var facts = new GroundItemPriceFacts(MarketItemKey.Create(MarketItemKind.Currency, name), count, path);
        var absent = new PricingSnapshot(new(PricingHost.PoE2, PricingProvider.PoeNinja, "Test"), DateTimeOffset.UtcNow, default,
            System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<MarketItemKey, decimal>()), []);
        var watch = absent with
        {
            Market = absent.Market with { Provider = PricingProvider.PoeWatch },
            Prices = System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<MarketItemKey, decimal>
                { [MarketItemKey.Create(MarketItemKind.Currency, path)] = 0.025m })
        };
        var scout = absent with
        {
            Market = absent.Market with { Provider = PricingProvider.Poe2Scout },
            Prices = System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<MarketItemKey, decimal>
                { [MarketItemKey.Create(MarketItemKind.Currency, name, path)] = 0.03m })
        };
        var sources = new RitualPriceOverlay.Sources(absent, watch, scout);
        sources.QuoteItem(facts).Price.Should().Be(count * 0.025m);
        sources.QuoteItem(facts with { Metadata = path + "Other" }).Price.Should().BeNull();
        (sources with { First = null }).QuoteItem(facts).Price.Should().Be(count * 0.03m);
        (sources with { First = null }).QuoteItem(facts with { Metadata = null }).Price.Should().BeNull();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(0f, 90f, 20f, 10.001f, true, 0f, 90f, 20f, 10f)]
    [DataRow(-5f, 10f, 20f, 20f, true, 0f, 10f, 15f, 20f)]
    [DataRow(90f, 10f, 20f, 20f, true, 90f, 10f, 10f, 20f)]
    [DataRow(100f, 10f, 20f, 20f, false, 0f, 0f, 0f, 0f)]
    [DataRow(10f, 10f, 0f, 20f, false, 0f, 0f, 0f, 0f)]
    public void PricesUseOnlyTheVisiblePartOfEachItem(float x, float y, float width, float height,
        bool expected, float visibleX, float visibleY, float visibleWidth, float visibleHeight)
    {
        bool result = RitualPriceOverlay.TryVisibleItemRect(new RectangleF(x, y, width, height), new RectangleF(0, 0, 100, 100), out RectangleF visible);
        result.Should().Be(expected);
        if (expected) visible.Should().Be(new RectangleF(visibleX, visibleY, visibleWidth, visibleHeight));
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void PriceViewportRejectsNonfiniteGeometry()
    {
        RitualPriceOverlay.TryVisibleItemRect(new RectangleF(float.NaN, 0, 20, 20), new RectangleF(0, 0, 100, 100), out _).Should().BeFalse();
        RitualPriceOverlay.TryVisibleItemRect(new RectangleF(0, 0, 20, 20), new RectangleF(0, 0, float.PositiveInfinity, 100), out _).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void MissingSnapshotReportsTheSelectedProvider()
    {
        var settings = new ClickItSettings();
        settings.Pricing = settings.Pricing with { PoE2Source = "poe.ninja" };
        new RitualPriceOverlay().GetPricingDiagnostics(settings).Should().ContainSingle().Which
            .Should().Contain("No current Ritual pricing snapshot").And.Contain("Selected=poe.ninja");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void MissingUniqueDiagnosticsDistinguishIdentityAndProviderFailures()
    {
        var prices = new Dictionary<(string Name, string Base), decimal?>
        {
            [("BIRTHRIGHT BUCKLE", "WIDE BELT")] = 0.00296m,
            [("AMBIGUOUS", "WIDE BELT")] = null
        };
        RitualPriceOverlay.UniquePriceFailure(prices, null, "Wide Belt", false, false, null, false).Should().Contain("index unavailable");
        RitualPriceOverlay.UniquePriceFailure(prices, null, "Wide Belt", false, false, "art/path", true).Should().Contain("no unambiguous");
        RitualPriceOverlay.UniquePriceFailure(prices, "Birthright Buckle", "Wide Belt", false, true, null, true).Should().Be("quote available");
        RitualPriceOverlay.UniquePriceFailure(prices, "Birthright Buckle", "Other Belt", false, true, null, true).Should().Contain("different base");
        RitualPriceOverlay.UniquePriceFailure(prices, "Ambiguous", "Wide Belt", false, true, null, true).Should().Contain("ambiguous");
        RitualPriceOverlay.UniquePriceFailure(prices, "Birthright Buckle", "Wide Belt", true, true, null, true).Should().Contain("corrupted");
    }

    private sealed class ScoutHandler(bool includeUnpricedDuplicate) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string path = request.RequestUri!.AbsolutePath;
            string body = path.EndsWith("/Leagues", StringComparison.Ordinal) ? """[{"Value":"Test League","ShortName":"test"}]"""
                : path.EndsWith("/Categories", StringComparison.Ordinal) ? """{"CurrencyCategories":[{"ApiId":"currency"},{"ApiId":"essences"}],"UniqueCategories":[{"ApiId":"accessory"}]}"""
                : path.Contains("/Uniques/", StringComparison.Ordinal) ?
                    """{"CurrentPage":1,"Pages":1,"Items":[{"Name":"Mageblood","ItemMetadata":{"base_type":"Heavy Belt"},"CurrentPrice":45000}"""
                        + (includeUnpricedDuplicate ? """,{"Name":"Mageblood","ItemMetadata":{"base_type":"Heavy Belt"}}""" : "") + "]}"
                : request.RequestUri.Query.Contains("category=currency", StringComparison.OrdinalIgnoreCase) ?
                    """{"CurrentPage":1,"Pages":1,"Items":[{"Text":"Exalted Orb","CurrentPrice":1},{"Text":"Divine Orb","CurrentPrice":100},{"Text":"Chaos Orb","CurrentPrice":5}]}"""
                : """{"CurrentPage":1,"Pages":1,"Items":[{"Text":"Essence of Test","CurrentPrice":10}]}""";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = request, Content = new StringContent(body) });
        }
    }

    [DataTestMethod]
    [TestCategory("Scenario")]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ScoutProviderQuoteAndSpendingDecisionPreserveAnUncertainMageblood(bool includeUnpricedDuplicate)
    {
        using var client = new PriceFeedHttpClient(new ScoutHandler(includeUnpricedDuplicate));
        var provider = new Poe2ScoutPriceProvider(client, TimeProvider.System);
        PricingSnapshot snapshot = await provider.FetchAsync(new(PricingHost.PoE2, PricingProvider.Poe2Scout, "Test League"), CancellationToken.None);
        decimal? quote = RitualPriceOverlay.QuoteUnique(snapshot, "Mageblood", "Heavy Belt");
        quote.Should().Be(includeUnpricedDuplicate ? null : 450m);
        RitualSpendingPolicy.JoinedOffer offer = new(new(1, quote, 101), new(1, 10000, false, RitualServerDataItemState.Available));
        RitualSpendingPolicy.CanReroll([offer], 0.01m, 1000, true, 0).Should().BeFalse();
        RitualSpendingPolicy.PlanDeferrals([offer], 0.01m).Should().Equal(includeUnpricedDuplicate ? [] : [1]);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ArtworkRequiresOneKnownUniqueIdentity()
    {
        var index = RitualPriceOverlay.BuildArtworkIndex([
            ("art/mageblood", "Mageblood"), ("ART/MAGEBLOOD", "Mageblood"),
            ("art/shared", "First"), ("art/shared", "Second"), ("art/shared", "First"),
            (null, "Unknown"), ("art/missing", null), ("art/missing", "Unknown")]);
        index["ART/MAGEBLOOD"].Should().Be("Mageblood");
        index["art/shared"].Should().BeNull();
        index["art/missing"].Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void BelowThresholdNeverReachesGreenAndQualifyingMaximumDoes()
    {
        RitualPriceOverlay.ColorFor(1m, 1m, 20m, 10m).Should().Be(PriceCurrencyMath.Gradient(0m, 0m, 1m));
        RitualPriceOverlay.ColorFor(9m, 1m, 20m, 10m).G.Should().BeLessThan(255);
        RitualPriceOverlay.ColorFor(20m, 1m, 20m, 10m).Should().Be(PriceCurrencyMath.Gradient(1m, 0m, 1m));
        RitualPriceOverlay.ColorFor(3m, 1m, 3m, 10m).Should().Be(PriceCurrencyMath.Gradient(0.5m, 0m, 1m));
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void UniqueQuoteRequiresExactBaseAndUnambiguousValue()
    {
        var market = new PricingSnapshot(new(PricingHost.PoE2, PricingProvider.PoeNinja, "Test"), DateTimeOffset.UtcNow,
            default, System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<MarketItemKey, decimal>()), [])
        {
            DisplayRows = [new("stash:UniqueAccessories", "Test Ring", "baseType: Gold Ring", 1m, "divine", 1m)]
        };
        RitualPriceOverlay.QuoteUnique(market, "Test Ring", "Gold Ring").Should().Be(1m);
        RitualPriceOverlay.QuoteUnique(market, "Test Ring", "Iron Ring").Should().BeNull();
        RitualPriceOverlay.QuoteUnique(market with { DisplayRows = [.. market.DisplayRows,
            new("stash:UniqueAccessories", "Test Ring", "baseType: Gold Ring", 2m, "divine", 2m)] }, "Test Ring", "Gold Ring").Should().BeNull();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow((int)PricingProvider.PoeNinja)]
    [DataRow((int)PricingProvider.PoeWatch)]
    public void ParsedNinjaOrWatchSupplementNeverDiscardsAnUnpricedDuplicate(int providerId)
    {
        var rows = PoeNinjaStashParser.Parse(JToken.Parse("""
            {"core":{"primary":"divine"},"lines":[
              {"name":"Mageblood","baseType":"Heavy Belt","primaryValue":450},
              {"name":"Mageblood","baseType":"Heavy Belt"},
              {"name":"Other Belt","baseType":"Heavy Belt","primaryValue":2}
            ]}
            """), PricingHost.PoE2, "UniqueAccessories", default);
        var provider = (PricingProvider)providerId;
        var market = new PricingSnapshot(new(PricingHost.PoE2, provider, "Test"), DateTimeOffset.UtcNow, default,
            System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<MarketItemKey, decimal>()), [])
        {
            DisplayRows = provider == PricingProvider.PoeNinja ? rows : [],
            ExpeditionUniqueRows = provider == PricingProvider.PoeWatch ? rows : []
        };
        RitualPriceOverlay.QuoteUnique(market, "Mageblood", "Heavy Belt").Should().BeNull();
        RitualPriceOverlay.QuoteUnique(market, "Other Belt", "Heavy Belt").Should().Be(2m);
        RitualPriceOverlay.QuoteUnique(new RitualPriceOverlay.Sources(market, null, null), "Other Belt", "Heavy Belt")
            .Provider.Should().Be(PricingProvider.PoeNinja);
        var missingBase = PoeNinjaStashParser.Parse(JToken.Parse("""
            {"core":{"primary":"divine"},"lines":[
              {"name":"Mageblood","baseType":"Heavy Belt","primaryValue":450},
              {"name":"Mageblood","variant":"unknown","primaryValue":2}
            ]}
            """), PricingHost.PoE2, "UniqueAccessories", default);
        var unresolved = provider == PricingProvider.PoeWatch ? market with { ExpeditionUniqueRows = missingBase }
            : market with { DisplayRows = missingBase };
        RitualPriceOverlay.QuoteUnique(unresolved, "Mageblood", "Heavy Belt").Should().BeNull();
        var onlyUnknownBase = unresolved with
        {
            ExpeditionUniqueRows = provider == PricingProvider.PoeWatch ? [missingBase[1]] : [],
            DisplayRows = provider == PricingProvider.PoeNinja ? [missingBase[1]] : []
        };
        var scout = market with
        {
            Market = market.Market with { Provider = PricingProvider.Poe2Scout },
            ExpeditionUniqueRows = [],
            DisplayRows = [new("Uniques:accessory", "Mageblood", "Heavy Belt", 450m, "divine", 450m)]
        };
        RitualPriceOverlay.QuoteUnique(new RitualPriceOverlay.Sources(onlyUnknownBase, scout, null), "Mageblood", "Heavy Belt")
            .Price.Should().BeNull();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow((int)PricingProvider.PoeNinja, "stash:UniqueAccessories", "baseType: Heavy Belt")]
    [DataRow((int)PricingProvider.Poe2Scout, "Uniques:accessory", "Heavy Belt")]
    [DataRow((int)PricingProvider.PoeWatch, "stash:UniqueAccessories", "baseType: Heavy Belt")]
    public void MagebloodPricingUsesProviderIdentityAndRejectsUnresolvedVariants(int providerId, string category, string variant)
    {
        var provider = (PricingProvider)providerId;
        var rows = System.Collections.Immutable.ImmutableArray.Create(
            new PricingDisplayRow(category, "Mageblood", variant, 450m, "divine", 450m),
            new PricingDisplayRow(category, "Other Belt", variant, 1m, "divine", 1m));
        var market = new PricingSnapshot(new(PricingHost.PoE2, provider, "Test"), DateTimeOffset.UtcNow,
            default, System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<MarketItemKey, decimal>()), [])
        {
            DisplayRows = provider == PricingProvider.PoeWatch ? [] : rows,
            ExpeditionUniqueRows = provider == PricingProvider.PoeWatch ? rows : []
        };
        RitualPriceOverlay.QuoteUnique(market, "Mageblood", "Heavy Belt").Should().Be(450m);
        RitualPriceOverlay.QuoteUnique(market, null, "Heavy Belt").Should().BeNull();
        RitualPriceOverlay.QuoteUnique(market, "Mageblood", "Leather Belt").Should().BeNull();
        var variantRow = new PricingDisplayRow(category, "Mageblood", variant + ", variant: unknown", 500m, "divine", 500m);
        var ambiguous = provider == PricingProvider.PoeWatch ? market with { ExpeditionUniqueRows = [.. rows, variantRow] }
            : market with { DisplayRows = [.. rows, variantRow] };
        RitualPriceOverlay.QuoteUnique(ambiguous, "Mageblood", "Heavy Belt").Should().BeNull();
    }
}
