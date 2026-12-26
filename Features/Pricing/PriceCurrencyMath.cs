namespace ClickIt.Features.Pricing;

internal enum PriceCurrency
{
    Exalted,
    Chaos,
    Divine
}

internal readonly record struct PriceRates(decimal? ExaltedPerDivine, decimal? ChaosPerDivine)
{
    public decimal? UnitsPerDivine(PriceCurrency currency) => currency switch
    {
        PriceCurrency.Exalted => ExaltedPerDivine is > 0 ? ExaltedPerDivine : null,
        PriceCurrency.Chaos => ChaosPerDivine is > 0 ? ChaosPerDivine : null,
        PriceCurrency.Divine => 1m,
        _ => null
    };
}

internal static class PriceCurrencyMath
{
    internal static Color Gradient(decimal value, decimal minimum, decimal maximum)
    {
        decimal fraction = maximum <= minimum ? 1m : SystemMath.Clamp((value - minimum) / (maximum - minimum), 0m, 1m);
        Color red = HostColor.Rgba(255, 72, 72);
        Color amber = HostColor.Rgba(255, 196, 54);
        Color green = HostColor.Rgba(88, 255, 122);
        Color from = fraction <= 0.5m ? red : amber;
        Color to = fraction <= 0.5m ? amber : green;
        decimal t = fraction <= 0.5m ? fraction * 2m : (fraction - 0.5m) * 2m;
        return HostColor.Rgba((int)decimal.Round(from.R + (to.R - from.R) * t),
            (int)decimal.Round(from.G + (to.G - from.G) * t), (int)decimal.Round(from.B + (to.B - from.B) * t));
    }

    internal static Color GoodValueColor(decimal value, PricingThresholdSettings goodValue, PriceRates rates)
    {
        decimal? target = GoodValueThreshold(goodValue, rates);
        return target.HasValue ? Gradient(value, target.Value / 10m, target.Value) : Color.White;
    }

    internal static decimal? GoodValueThreshold(PricingThresholdSettings goodValue, PriceRates rates)
    {
        PriceCurrency unit = ThresholdCurrency(goodValue);
        return ToDivines(ThresholdAmount(goodValue, unit), unit, rates);
    }

    internal static PriceCurrency LowerCurrency(PricingThresholdSettings goodValue, PriceCurrency fallback) => goodValue.Unit switch
    {
        "exalted" => PriceCurrency.Exalted,
        "chaos" => PriceCurrency.Chaos,
        _ => fallback
    };

    internal static PriceCurrency ItemCurrency(PricingPreferences preferences, bool isPoE2)
        => LowerCurrency(preferences.ItemGoodValue, isPoE2 ? PriceCurrency.Chaos : PriceCurrency.Exalted);

    internal static PriceCurrency DisplayCurrency(decimal value, PriceCurrency lower) => value >= 1m ? PriceCurrency.Divine : lower;

    public static PriceCurrency ThresholdCurrency(PricingThresholdSettings threshold)
        => threshold.Unit == "divine" ? PriceCurrency.Divine : LowerCurrency(threshold, PriceCurrency.Exalted);

    public static decimal ThresholdAmount(PricingThresholdSettings threshold, PriceCurrency currency) => currency switch
    {
        PriceCurrency.Divine => threshold.DivineAmount,
        PriceCurrency.Chaos => threshold.ChaosAmount,
        _ => threshold.ExaltedAmount
    };

    internal static string? FormatPrice(decimal? divine, PriceRates rates, PriceCurrency lower, bool includeLowerUnit = true)
    {
        if (divine is not > 0)
            return null;
        PriceCurrency unit = DisplayCurrency(divine.Value, lower);
        string? suffix = unit == PriceCurrency.Divine ? "div" : !includeLowerUnit ? null : unit == PriceCurrency.Chaos ? "c" : "ex";
        return FromDivines(divine.Value, unit, rates) is decimal amount ? FormatAmount(amount, suffix) : null;
    }

    internal static string FormatAmount(decimal amount, string? unit = null)
    {
        string number = amount > 0 && amount < 0.01m ? "<0.01" : $"{amount:0.##}";
        return unit == null ? number : $"{number} {unit}";
    }

    public static string? FormatChaosToExaltedRate(PriceRates rates)
    {
        if (rates.UnitsPerDivine(PriceCurrency.Exalted) is not decimal exalted ||
            rates.UnitsPerDivine(PriceCurrency.Chaos) is not decimal chaos)
            return null;

        try
        {
            decimal ratio = exalted / chaos;
            return ratio == 0m ? "<0.01 ex" : FormatAmount(ratio, "ex");
        }
        catch (OverflowException) { return null; }
    }

    public static decimal? EffectiveMaximum(PriceCurrency currency, PriceRates rates)
    {
        if (currency == PriceCurrency.Divine)
            return 10m;

        decimal? rate = rates.UnitsPerDivine(currency);
        if (!rate.HasValue)
            return null;

        return decimal.Truncate(rate.Value) + decimal.Floor(rate.Value % 1m * 100m) / 100m;
    }

    public static decimal? ToDivines(decimal amount, PriceCurrency currency, PriceRates rates)
    {
        decimal? rate = rates.UnitsPerDivine(currency);
        if (amount < 0 || !rate.HasValue)
            return null;

        try { return amount / rate.Value; }
        catch (OverflowException) { return null; }
    }

    public static decimal? FromDivines(decimal amount, PriceCurrency currency, PriceRates rates)
    {
        decimal? rate = rates.UnitsPerDivine(currency);
        if (amount < 0 || !rate.HasValue)
            return null;

        try { return amount * rate.Value; }
        catch (OverflowException) { return null; }
    }
}
