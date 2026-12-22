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

        bool enabled = threshold.Enabled;
        if (ImGui.Checkbox(label, ref enabled))
            threshold = threshold with { Enabled = enabled };

        bool isPoE2 = HostGame.IsPoE2;
        PriceCurrency unit = PriceCurrencyMath.ThresholdCurrency(threshold, preferences, isPoE2);
        PricingSnapshot? snapshot = settings.TransientState.PricingSnapshot?.Invoke()
            .GetSelectedSnapshot(preferences, isPoE2 ? PricingHost.PoE2 : PricingHost.PoE1);
        decimal? maximum = PriceCurrencyMath.EffectiveMaximum(unit, snapshot?.Rates ?? default);
        decimal saved = PriceCurrencyMath.ThresholdAmount(threshold, unit);
        decimal effective = maximum.HasValue ? SystemMath.Min(saved, maximum.Value) : saved;
        if (!state.Editing || state.Unit != unit)
        {
            state.Text = effective.ToString("0.##", CultureInfo.InvariantCulture);
            state.Unit = unit;
            state.Editing = false;
        }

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
        ImGui.PopID();

        if (threshold != (essence ? preferences.Essence : preferences.Pickup))
            settings.Pricing = essence ? preferences with { Essence = threshold } : preferences with { Pickup = threshold };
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
