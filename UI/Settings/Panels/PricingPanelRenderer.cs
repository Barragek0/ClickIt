namespace ClickIt.UI.Settings.Panels;

internal sealed class PricingPanelRenderer(ClickItSettings settings)
{
    private static readonly Vector4 Accent = new(.56f, .80f, .97f, 1f);
    private static readonly Vector4 Gold = new(.96f, .80f, .48f, 1f);
    private static readonly Vector4 Muted = new(.68f, .73f, .80f, 1f);
    private static readonly Vector4 Warning = new(.97f, .68f, .49f, 1f);
    private static readonly Vector4 Ready = new(.59f, .82f, .64f, 1f);
    private static readonly string[] PoE1Sources = ["poe.ninja", "poe.watch"];
    private static readonly string[] PoE2Sources = ["poe.ninja", "poe.watch", "poe2scout"];

    private (PricingTableIndex Index, PriceRates Rates, string Structure, float FontSize, float FramePadding)? _measuredTable;
    private NumericsVector3 _columnWidths;

    public void Draw()
    {
        PricingPreferences preferences = settings.Pricing ?? new();
        bool isPoE2 = HostGame.IsPoE2;
        PricingHost host = isPoE2 ? PricingHost.PoE2 : PricingHost.PoE1;
        PricingReadContext? context = settings.TransientState.PricingStatus?.Invoke();
        PricingPreferences next = preferences;
        string source = isPoE2 ? preferences.PoE2Source : preferences.PoE1Source;
        ImGui.TextColored(Accent, "Market");
        if (BeginCompactCombo("Price Source", source, isPoE2 ? "poe2scout" : "poe.watch"))
        {
            foreach (string option in isPoE2 ? PoE2Sources : PoE1Sources)
            {
                if (ImGui.Selectable(option, source == option, ImGuiSelectableFlags.None, NumericsVector2.Zero))
                    next = isPoE2 ? preferences with { PoE2Source = option } : preferences with { PoE1Source = option };
            }
            ImGui.EndCombo();
        }

        if (isPoE2)
        {
            string structure = preferences.PoE2Structure == "chaos-divine" ? "Chaos / Divine" : "Exalted / Divine";
            if (BeginCompactCombo("Currency Structure", structure, "Exalted / Divine"))
            {
                if (ImGui.Selectable("Exalted / Divine", structure == "Exalted / Divine", ImGuiSelectableFlags.None, NumericsVector2.Zero))
                    next = next with { PoE2Structure = "exalted-divine" };
                if (ImGui.Selectable("Chaos / Divine", structure == "Chaos / Divine", ImGuiSelectableFlags.None, NumericsVector2.Zero))
                    next = next with { PoE2Structure = "chaos-divine" };
                ImGui.EndCombo();
            }
        }
        else
            ImGui.TextColored(Muted, "Exalted / Divine");

        ImGui.Spacing();
        DrawMarket(context, preferences, host);
        if (next != preferences)
            settings.Pricing = next;
    }

    private void DrawMarket(PricingReadContext? context, PricingPreferences preferences, PricingHost host)
    {
        PricingMarket? market = context?.Market;
        bool selected = context?.MatchesSelection(preferences, host) == true;
        PricingSnapshot? snapshot = context?.GetSelectedSnapshot(preferences, host);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string? error = selected ? context?.LastError : null;
        DateTimeOffset? retry = selected ? context?.NextAttemptUtc : null;

        ImGui.TextColored(Accent, market?.League ?? "Waiting for the current character's league.");
        if (snapshot == null)
        {
            string message = market == null ? "Prices unavailable."
                : !selected ? "Switching price source..."
                : error != null ? "Price refresh failed."
                : context?.LastSuccessfulRefresh.HasValue == true ? "Cached prices have expired."
                : retry > now ? "Waiting for the next refresh." : "Loading prices...";
            ImGui.TextColored(error != null ? Warning : Muted, message);
            if (error != null && ImGui.IsItemHovered())
                ImGui.SetTooltip(error);
            ImGui.TextColored(Muted, retry > now ? $"Next attempt at {retry.Value.LocalDateTime:t}" : " ");
            ImGui.Spacing();
            ImGui.TextColored(Muted, " ");
            ImGui.Dummy(new NumericsVector2(0, TableHeight()));
            return;
        }

        ImGui.TextColored(error != null || now - snapshot.FetchedAt >= TimeSpan.FromMinutes(15) ? Warning : Ready,
            GetStatus(snapshot.FetchedAt, now, error));
        ImGui.SameLine();
        ImGui.TextColored(Muted, $"Updated {snapshot.FetchedAt.LocalDateTime:g}");
        if (snapshot.Rates.ExaltedPerDivine is decimal exalted)
            ImGui.TextColored(Gold, $"1 div = {exalted:0.##} ex");
        if (snapshot.Rates.ChaosPerDivine is decimal chaos)
        {
            if (snapshot.Rates.ExaltedPerDivine.HasValue)
                ImGui.SameLine();
            ImGui.TextColored(Accent, $"1 div = {chaos:0.##} c");
            if (PriceCurrencyMath.FormatChaosToExaltedRate(snapshot.Rates) is { } chaosToExalted)
            {
                ImGui.SameLine();
                ImGui.TextColored(Ready, $"1 c = {chaosToExalted}");
            }
        }
        else if (!snapshot.Rates.ExaltedPerDivine.HasValue)
            ImGui.TextColored(Muted, " ");
        ImGui.Spacing();
        DrawPriceTable(snapshot, preferences.PoE2Structure);
    }

    private static bool BeginCompactCombo(string label, string value, string widthText)
    {
        var style = ImGui.GetStyle();
        float width = SystemMath.Max(ImGui.CalcTextSize(value).X, ImGui.CalcTextSize(widthText).X)
            + ImGui.GetFrameHeight() + 2 * style.FramePadding.X;
        ImGui.SetNextItemWidth(width);
        return ImGui.BeginCombo(label, value);
    }

    private static float TableHeight() => ImGui.GetTextLineHeightWithSpacing() * 15;

    private unsafe void DrawPriceTable(PricingSnapshot snapshot, string structure)
    {
        if (snapshot.TableIndex is not { } index)
            return;

        ClickItSettingsUiState state = settings.UiState;
        bool resetScroll = state.PricingTableMarket != snapshot.Market;
        state.PricingTableMarket = snapshot.Market;
        ImmutableArray<PricingDisplayRow> rows = index.GetRows(state.PricingSort);
        bool exchangeOnly = snapshot.Market is { Host: PricingHost.PoE2, Provider: PricingProvider.PoeWatch };
        ImGui.TextColored(Muted, exchangeOnly ? $"{rows.Length:N0} exchange entries" : $"{rows.Length:N0} entries");

        var style = ImGui.GetStyle();
        NumericsVector3 widths = MeasureColumns(index, snapshot.Rates, structure, style.FramePadding.X);
        float contentWidth = widths.X + widths.Y + widths.Z + 6 * style.CellPadding.X + 4;
        float outerWidth = SystemMath.Min(contentWidth + style.ScrollbarSize, SystemMath.Max(1, ImGui.GetContentRegionAvail().X));
        ImGuiTableFlags flags = ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersOuter | ImGuiTableFlags.BordersInnerV |
            ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.ScrollX | ImGuiTableFlags.ScrollY;
        ImGui.PushStyleColor(ImGuiCol.TableHeaderBg, new Vector4(.16f, .25f, .34f, 1f));
        ImGui.PushStyleColor(ImGuiCol.TableRowBgAlt, new Vector4(.30f, .44f, .58f, .13f));
        if (!ImGui.BeginTable("PricingMarketTable", 3, flags, new NumericsVector2(outerWidth, TableHeight()), contentWidth))
        {
            ImGui.PopStyleColor(2);
            return;
        }
        ImGui.TableSetupColumn("Item", ImGuiTableColumnFlags.WidthFixed, widths.X);
        ImGui.TableSetupColumn("Category", ImGuiTableColumnFlags.WidthFixed, widths.Y);
        ImGui.TableSetupColumn("Price", ImGuiTableColumnFlags.WidthFixed, widths.Z);
        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableNextRow(ImGuiTableRowFlags.Headers);
        resetScroll |= DrawSortHeader("Item", PricingTableSort.Item, state);
        resetScroll |= DrawSortHeader("Category", PricingTableSort.Category, state);
        resetScroll |= DrawSortHeader("Price", PricingTableSort.Price, state);
        if (resetScroll)
            ImGui.SetScrollY(0);
        rows = index.GetRows(state.PricingSort);
        ImGuiListClipperPtr clipper = ImGui.ImGuiListClipper();
        try
        {
            clipper.Begin(rows.Length);
            while (clipper.Step())
                for (int i = clipper.DisplayStart; i < clipper.DisplayEnd; i++)
                    DrawPriceRow(rows[state.PricingSortDescending ? rows.Length - 1 - i : i], index, snapshot.Rates, structure);
        }
        finally
        {
            clipper.Destroy();
            ImGui.EndTable();
            ImGui.PopStyleColor(2);
        }
    }

    private NumericsVector3 MeasureColumns(PricingTableIndex index, PriceRates rates, string structure, float padding)
    {
        var key = (index, rates, structure, ImGui.GetFontSize(), padding);
        if (_measuredTable == key)
            return _columnWidths;

        float item = ImGui.CalcTextSize("Item ^").X + 2 * padding;
        float category = ImGui.CalcTextSize("Category ^").X + 2 * padding;
        float price = ImGui.CalcTextSize("Price ^").X + 2 * padding;
        foreach (string name in index.ItemNames)
            item = SystemMath.Max(item, ImGui.CalcTextSize(name).X);
        foreach (string name in index.CategoryNames)
            category = SystemMath.Max(category, ImGui.CalcTextSize(name).X);
        foreach (decimal? quote in index.Prices)
        {
            string text = FormatPrice(quote, rates, structure, HostGame.IsPoE2);
            price = SystemMath.Max(price, ImGui.CalcTextSize(text == "Unavailable" ? "-" : text).X);
        }
        _measuredTable = key;
        return _columnWidths = new(item, category, price);
    }

    private static void DrawPriceRow(PricingDisplayRow row, PricingTableIndex index, PriceRates rates, string structure)
    {
        ImGui.TableNextRow(ImGuiTableRowFlags.None);
        ImGui.TableNextColumn();
        ImGui.TextUnformatted(row.Name);
        if (row.Variant.Length > 0 && ImGui.IsItemHovered())
            ImGui.SetTooltip(row.Variant);
        ImGui.TableNextColumn();
        ImGui.TextColored(Muted, index.GetCategoryLabel(row.Category));
        ImGui.TableNextColumn();
        string price = FormatPrice(row.DivinePrice, rates, structure, HostGame.IsPoE2);
        ImGui.TextColored(price == "Unavailable" ? Muted : row.DivinePrice > 1m ? Gold : Ready, price == "Unavailable" ? "-" : price);
    }
    internal static string GetStatus(DateTimeOffset fetchedAt, DateTimeOffset now, string? error)
    {
        if (error != null)
            return "Price refresh failed. Showing last available prices.";
        return now - fetchedAt >= TimeSpan.FromMinutes(15) ? "Prices are stale. Refresh pending." : "Prices are current.";
    }

    private static bool DrawSortHeader(string label, PricingTableSort sort, ClickItSettingsUiState state)
    {
        ImGui.TableNextColumn();
        string indicator = state.PricingSort == sort ? state.PricingSortDescending ? " v" : " ^" : "";
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0, 0, 0, 0));
        ImGui.PushStyleColor(ImGuiCol.Text, Accent);
        bool clicked = ImGui.Button($"{label}{indicator}###PricingSort{sort}");
        ImGui.PopStyleColor(2);
        if (!clicked)
            return false;
        state.PricingSortDescending = state.PricingSort == sort && !state.PricingSortDescending;
        state.PricingSort = sort;
        return true;
    }

    internal static string FormatPrice(decimal? divine, PriceRates rates, string structure, bool isPoE2)
        => PriceCurrencyMath.FormatPrice(divine, rates, structure, isPoE2);
}
