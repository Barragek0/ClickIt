namespace ClickIt.UI.Settings.Panels;

internal static class PricingThresholdEditor
{
    private static readonly (PriceCurrency Currency, string Id)[] Units =
        [(PriceCurrency.Exalted, "exalted"), (PriceCurrency.Chaos, "chaos"), (PriceCurrency.Divine, "divine")];

    internal sealed class EditState
    {
        internal string Text = string.Empty;
        internal bool Editing;
        internal PriceCurrency Unit;
    }

    public static void DrawPickup(ClickItSettings settings)
        => Draw(settings, false, "Only Pick Up Items Worth at Least", settings.UiState.PickupPriceEdit,
            "Checks the Click and Don't Click columns first. Some item categories skip the price threshold. "
            + "If a stack's value is unavailable, the Click and Don't Click columns still decide.");

    public static void DrawEssence(ClickItSettings settings)
        => Draw(settings, true, "Only Corrupt if Essences Total Less than", settings.UiState.EssencePriceEdit,
            "Checks the combined price of every essence before each corruption. If the total is unavailable, the normal corruption rules apply.");

    private static void Draw(ClickItSettings settings, bool essence, string label, EditState state, string tooltip)
    {
        PricingPreferences preferences = settings.Pricing;
        PricingThresholdSettings threshold = essence ? preferences.Essence : preferences.Pickup;
        ImGui.PushID(essence ? "EssencePriceThreshold" : "PickupPriceThreshold");
        bool showOverlay = threshold.ShowPriceOverlay;
        if (ImGui.Checkbox("Show Price Overlay", ref showOverlay))
            threshold = threshold with { ShowPriceOverlay = showOverlay };

        PricingThresholdSettings good = essence ? preferences.EssenceGoodValue : preferences.ItemGoodValue;
        if (showOverlay)
        {
            ImGui.Indent();
            good = DrawGoodValue(essence ? "Good Essence Value" : "Good Item Value", good, preferences,
                essence ? settings.UiState.EssenceGoodValueEdit : settings.UiState.ItemGoodValueEdit);
            ImGui.Unindent();
        }

        bool enabled = threshold.Enabled;
        if (ImGui.Checkbox(label, ref enabled))
            threshold = threshold with { Enabled = enabled };

        threshold = DrawAmount(settings, preferences, threshold, state, tooltip, isGoodValue: false);
        ImGui.PopID();

        PricingPreferences updated = essence ? preferences with { Essence = threshold, EssenceGoodValue = good }
            : preferences with { Pickup = threshold, ItemGoodValue = good };
        if (updated != preferences)
            settings.Pricing = updated;
    }

    internal static PricingThresholdSettings DrawGoodValue(string label, PricingThresholdSettings value,
        PricingPreferences preferences, EditState state, string? tooltip = null, decimal maximumDivines = 10m)
    {
        ImGui.PushID(label);
        float labelWidth = SystemMath.Max(ImGui.CalcTextSize("Good Item Value").X,
            SystemMath.Max(ImGui.CalcTextSize("Good Essence Value").X, ImGui.CalcTextSize("Good Remnant Value").X));
        float amountSpacing = labelWidth - ImGui.CalcTextSize(label).X + ImGui.GetStyle().ItemSpacing.X;
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(label);
        PricingThresholdSettings result = DrawAmount(null, preferences, value, state,
            tooltip ?? "Prices at or above this value are green. Prices at or below one tenth are red.", isGoodValue: true,
            amountSpacing: SystemMath.Max(ImGui.GetStyle().ItemSpacing.X, amountSpacing), maximumDivines: maximumDivines);
        ImGui.PopID();
        return result;
    }

    internal static PricingThresholdSettings DrawRitualThreshold(PricingThresholdSettings value, PricingPreferences preferences, EditState state)
    {
        ImGui.PushID("RitualDeferAndBuy");
        bool enabled = value.Enabled;
        if (ImGui.Checkbox("Defer & Buy Items Worth More than", ref enabled))
            value = value with { Enabled = enabled };
        value = DrawAmount(null, preferences, value, state,
            "Hold the click key in Favours after completing all altars.\nOnly favours with a confirmed market price above this value qualify.\nBuy when Tribute covers the purchase and the other qualifying rewards.\nWith an affordable reroll available, defer favours above the purchase limit.", isGoodValue: true);
        ImGui.PopID();
        return value;
    }

    private static PricingThresholdSettings DrawAmount(ClickItSettings? settings, PricingPreferences preferences,
        PricingThresholdSettings threshold, EditState state, string tooltip, bool isGoodValue, float? amountSpacing = null, decimal maximumDivines = 10m)
    {
        bool isPoE2 = HostGame.IsPoE2;
        PriceCurrency unit = PriceCurrencyMath.ThresholdCurrency(threshold, preferences, isPoE2);
        PricingSnapshot? snapshot = settings?.TransientState.PricingSnapshot?.Invoke()
            .GetSelectedSnapshot(preferences, isPoE2 ? PricingHost.PoE2 : PricingHost.PoE1);
        decimal? maximum = isGoodValue ? unit == PriceCurrency.Divine ? maximumDivines : 10000000m
            : PriceCurrencyMath.EffectiveMaximum(unit, snapshot?.Rates ?? default);
        decimal saved = PriceCurrencyMath.ThresholdAmount(threshold, unit);
        decimal effective = maximum.HasValue ? SystemMath.Min(saved, maximum.Value) : saved;
        if (!state.Editing || state.Unit != unit)
        {
            state.Text = effective.ToString("0.##", CultureInfo.InvariantCulture);
            state.Unit = unit;
            state.Editing = false;
        }

        if (amountSpacing is float spacing)
            ImGui.SameLine(0f, spacing);
        else
            ImGui.SameLine();
        ImGui.BeginDisabled(!maximum.HasValue);
        ImGui.SetNextItemWidth(ImGui.CalcTextSize("000").X + 2 * ImGui.GetStyle().FramePadding.X);
        bool submitted = ImGui.InputText("##Amount", ref state.Text, 64, ImGuiInputTextFlags.EnterReturnsTrue);
        state.Editing = ImGui.IsItemActive();
        if ((submitted || ImGui.IsItemDeactivatedAfterEdit()) && TryParseAmount(state.Text, maximum, out decimal parsed))
        {
            effective = parsed;
            threshold = SetAmount(threshold, unit, parsed);
        }
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
        {
            if (!maximum.HasValue)
                ImGui.SetTooltip("Waiting for the selected currency rate.");
            else if (saved > maximum.Value)
                ImGui.SetTooltip($"Current maximum is {maximum.Value:0.##} {UnitName(unit)}.");
        }
        float stepSize = ImGui.GetFrameHeight();
        NumericsVector2 stepButton = new(stepSize, stepSize);
        ImGui.SameLine(0f, 0f);
        if (ImGui.Button("-", stepButton) && maximum.HasValue)
            threshold = SetAmount(threshold, unit, SystemMath.Max(0m, effective - 1m));
        ImGui.SameLine(0f, 0f);
        if (ImGui.Button("+", stepButton) && maximum.HasValue)
            threshold = SetAmount(threshold, unit, effective >= maximum.Value - 1m ? maximum.Value : effective + 1m);
        ImGui.EndDisabled();

        ImGui.SameLine();
        string unitName = UnitName(unit);
        ImGui.SetNextItemWidth(ImGui.CalcTextSize(unitName).X + ImGui.GetFrameHeight() + 2 * ImGui.GetStyle().FramePadding.X);
        if (ImGui.BeginCombo("##Unit", unitName))
        {
            foreach ((PriceCurrency option, string id) in Units)
                if (ImGui.Selectable(UnitName(option), unit == option))
                    threshold = threshold with { Unit = id };
            ImGui.EndCombo();
        }
        SettingsUiRenderHelpers.DrawInlineTooltip(tooltip);
        return threshold;
    }

    internal static bool TryParseAmount(string text, decimal? maximum, out decimal value)
    {
        value = 0m;
        const NumberStyles styles = NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite;
        if (!maximum.HasValue || !(decimal.TryParse(text, styles, CultureInfo.InvariantCulture, out decimal parsed)
            || decimal.TryParse(text, styles, CultureInfo.CurrentCulture, out parsed)))
            return false;
        value = SystemMath.Clamp(decimal.Round(parsed, 2, MidpointRounding.ToZero), 0m, maximum.Value);
        return true;
    }

    private static PricingThresholdSettings SetAmount(PricingThresholdSettings threshold, PriceCurrency unit, decimal amount) => unit switch
    {
        PriceCurrency.Divine => threshold with { DivineAmount = amount },
        PriceCurrency.Chaos => threshold with { ChaosAmount = amount },
        _ => threshold with { ExaltedAmount = amount }
    };

    private static string UnitName(PriceCurrency unit) => unit switch
    {
        PriceCurrency.Divine => "Divine",
        PriceCurrency.Chaos => "Chaos",
        _ => "Exalted"
    };
}
