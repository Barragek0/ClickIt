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
    public static PriceCurrency LowerCurrency(string structure, bool isPoE2)
        => isPoE2 && structure == "chaos-divine" ? PriceCurrency.Chaos : PriceCurrency.Exalted;

    public static PriceCurrency ThresholdCurrency(PricingThresholdSettings threshold, PricingPreferences preferences, bool isPoE2)
        => threshold.Unit switch
        {
            "exalted" => PriceCurrency.Exalted,
            "chaos" => PriceCurrency.Chaos,
            "divine" => PriceCurrency.Divine,
            _ => LowerCurrency(preferences.PoE2Structure, isPoE2)
        };

    public static decimal ThresholdAmount(PricingThresholdSettings threshold, PriceCurrency currency) => currency switch
    {
        PriceCurrency.Divine => threshold.DivineAmount,
        PriceCurrency.Chaos => threshold.ChaosAmount,
        _ => threshold.ExaltedAmount
    };

    public static string FormatPrice(decimal? divine, PriceRates rates, string structure, bool isPoe2)
    {
        if (divine is not > 0)
            return "Unavailable";
        if (divine > 1m)
            return FormatAmount(divine.Value, "div");
        PriceCurrency lower = LowerCurrency(structure, isPoe2);
        decimal? amount = FromDivines(divine.Value, lower, rates);
        return amount.HasValue ? FormatAmount(amount.Value, lower == PriceCurrency.Chaos ? "c" : "ex") : "Unavailable";
    }

    internal static string FormatAmount(decimal amount, string? unit = null)
    {
        string number = amount > 0 && amount < 0.01m ? "<0.01" : $"{amount:0.##}";
        return unit == null ? number : $"{number} {unit}";
    }

    internal static string FormatEssenceAmount(decimal? valueInDivines, PriceRates rates, bool total)
    {
        if (valueInDivines is not decimal value)
            return "?";
        if (total && value > 1m)
            return FormatAmount(value, "div");
        return FromDivines(value, PriceCurrency.Chaos, rates) is decimal chaos ? FormatAmount(chaos, "c") : "?";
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
