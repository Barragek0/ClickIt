namespace ClickIt.Features.Pricing;

internal sealed class GroundPriceOverlay(EssenceHelperBridge? bridge = null) : IOverlay
{
    private const float EssenceRowGap = 4f;
    private const float EssenceTotalGapY = 6f;
    private const int EssenceOutline = 1;
    private const int EssenceTotalOutline = 2;
    private readonly record struct PriceText(string Text, Color Color);
    private readonly record struct EssencePrice(EssenceEncounterLabelReader.Row Row, PriceText Price);
    private readonly record struct ProfitLine(Element Anchor, string Prefix, PriceText Amount);
    private sealed record EssenceDetails(EssencePrice[] Rows, EssencePrice[] Hidden, Element? HiddenAnchor, Element[] CraftingButtons, ProfitLine? ExpectedProfit);
    private readonly record struct PricedLabel(LabelOnGround Label, long ElementAddress, PriceText Price, EssenceDetails? Essences = null);
    private sealed record Frame(int Area, long At, PricingPreferences Preferences, PricingSnapshot? Market, int OrbRevision, PricedLabel[] Prices);
    private readonly OverlaySnapshot<Frame> _frame = new();

    public string Name => "Ground prices";
    public RenderSection Section => RenderSection.GroundPriceOverlay;
    public OverlayRefreshPolicy RefreshPolicy => OverlayRefreshPolicy.Throttled(50);
    public TimingChannel? RefreshTimingChannel => null;
    public ProcessingSection ProcessingSection => ProcessingSection.GroundPrices;

    public bool IsEnabled(ClickItSettings settings)
        => settings.Pricing.Pickup.ShowPriceOverlay || ShowsEssences(settings);

    private static bool ShowsEssences(ClickItSettings settings)
        => EssenceHelperBridge.IsEnabled(settings) ? EssenceHelperBridge.ShowsClickItPrices(settings)
            : settings.Pricing.Essence.ShowPriceOverlay;

    public void Refresh(OverlayRefreshContext ctx)
    {
        if (!IsEnabled(ctx.Settings))
        {
            _frame.Replace(null!);
            return;
        }
        PricingPreferences preferences = ctx.Settings.Pricing;
        PricingHost host = HostGame.IsPoE2 ? PricingHost.PoE2 : PricingHost.PoE1;
        PricingSnapshot? market = ctx.Settings.TransientState.PricingSnapshot?.Invoke().GetSelectedSnapshot(preferences, host);
        bool showProfit = bridge != null && EssenceHelperBridge.ShowsClickItPrices(ctx.Settings);
        if ((market == null && !showProfit) || ctx.Labels == null)
        {
            _frame.Replace(null!);
            return;
        }

        int area = EntityEventHub.Instance.AreaRevision;
        int orbRevision = bridge?.OrbRevision ?? 0;
        bool showEssences = ShowsEssences(ctx.Settings);
        List<PricedLabel> prices = [];
        for (int i = 0; i < ctx.Labels.Count; i++)
        {
            LabelOnGround label = ctx.Labels[i];
            if (!DynamicAccess.TryGetLabelItemOnGround(label, out Entity? item) || item == null)
                continue;
            bool worldItem = item.Type == EntityType.WorldItem;
            if (!(worldItem ? market != null && preferences.Pickup.ShowPriceOverlay : showEssences)
                || GetVisibleElement(label) is not { } element
                || !LabelGeometry.TryGetElementRectOnScreen(element, ctx.WindowArea, out _))
                continue;

            if (worldItem)
            {
                if (WorldItemPriceFactReader.Read(item, HostGame.IsPoE2) is { } facts
                    && market != null && GroundItemPricePolicy.Quote(market, facts) is decimal price)
                    prices.Add(new(label, element.Address, CreatePrice(preferences, market.Rates, price, essence: false)));
            }
            else
            {
                ProfitLine? profit = showProfit && orbRevision % 2 == 0 && bridge != null
                    && DynamicAccess.TryReadString(item, DynamicAccessProfiles.Path, out string path)
                    && path.StartsWith("Metadata/MiscellaneousObjects/Monolith", StringComparison.Ordinal)
                    && FormatExpectedProfit(bridge.Read(label), preferences, market?.Rates ?? default) is { } text
                    && LabelElementSearch.GetElementByString(element, ClickableLabelPolicy.EssenceImprisonmentText) is { Address: not 0 } anchor
                    && anchor.Address != element.Address
                        ? new(anchor, text.Prefix, new(text.Amount, text.Color)) : null;
                if (market != null && EssenceEncounterLabelReader.ReadRows(element) is { } rows)
                {
                    string[]? hidden = showProfit && orbRevision % 2 == 0 && bridge?.ReadEssences(item.Id) is { } names
                        ? FindHiddenEssences(rows.Select(static row => row.Name).ToArray(), names) : null;
                    Element? hiddenAnchor = hidden is { Length: > 0 }
                        ? EssenceEncounterLabelReader.ReadOverflowLine(element, hidden.Length) : null;
                    prices.Add(CreateEssencePrices(label, element, preferences, market, rows, hiddenAnchor == null ? null : hidden, hiddenAnchor, profit));
                }
                else if (profit != null)
                    prices.Add(new(label, element.Address, default, new([], [], null, [], profit)));
            }
        }

        _frame.Replace(new(area, Environment.TickCount64, preferences, market, orbRevision, prices.ToArray()));
    }

    public void Draw(OverlayRenderContext ctx)
    {
        Frame? frame = _frame.Current;
        if (frame == null || frame.Area != EntityEventHub.Instance.AreaRevision || Environment.TickCount64 - frame.At > 250
            || frame.Preferences != ctx.Settings.Pricing)
            return;

        // Quote discovery is throttled. Read only the cached labels' geometry at draw cadence.
        bool hideItemPrices = ctx.DrawQueue.PriceOcclusion?.HideAll == true;
        bool drawMarketPrices = frame.Market != null && ReferenceEquals(frame.Market, ctx.Settings.TransientState.PricingSnapshot?.Invoke().Snapshot);
        bool drawEssences = ShowsEssences(ctx.Settings);
        foreach (PricedLabel entry in frame.Prices)
        {
            if ((entry.Essences == null ? hideItemPrices || !drawMarketPrices : !drawEssences)
                || GetVisibleElement(entry.Label) is not { } element || element.Address != entry.ElementAddress
                || !LabelGeometry.TryGetElementRectOnScreen(element, ctx.WindowArea, out RectangleF rect))
                continue;

            if (entry.Essences is { } essences)
            {
                float? totalX = null;
                if (drawMarketPrices && (!EssenceHelperBridge.ShowsClickItPrices(ctx.Settings)
                    || frame.OrbRevision == bridge?.OrbRevision && frame.OrbRevision % 2 == 0))
                    totalX = DrawEssencePrices(ctx, entry.Price, element, rect, essences);
                if (EssenceHelperBridge.ShowsClickItPrices(ctx.Settings) && frame.OrbRevision == bridge?.OrbRevision
                    && essences.ExpectedProfit is { } profit)
                    DrawExpectedProfit(ctx, profit, totalX);
            }
            else
                DrawPrice(ctx.DrawQueue, entry.Price, rect);
        }
    }

    private static Element? GetVisibleElement(LabelOnGround label)
        => DynamicAccess.TryReadBool(label, DynamicAccessProfiles.IsVisible, out bool visible) && visible
            && DynamicAccess.TryGetDynamicValue(label, DynamicAccessProfiles.Label, out object? raw)
            && raw is Element { Address: not 0, IsValid: true } element ? element : null;

    private static PricedLabel CreateEssencePrices(LabelOnGround label, Element root, PricingPreferences preferences,
        PricingSnapshot market, IReadOnlyList<EssenceEncounterLabelReader.Row> rows, string[]? hidden, Element? hiddenAnchor, ProfitLine? expectedProfit)
    {
        decimal? total = 0m;
        var prices = new EssencePrice[rows.Count];
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            decimal? value = market.Quote(MarketItemKey.Create(MarketItemKind.Essence, row.Name), 1);
            try { total += value; }
            catch (OverflowException) { total = null; }
            prices[i] = new(row, CreatePrice(preferences, market.Rates, value, essence: true));
        }
        var hiddenPrices = new EssencePrice[hidden?.Length ?? 0];
        for (int i = 0; i < hiddenPrices.Length; i++)
        {
            decimal? value = market.Quote(MarketItemKey.Create(MarketItemKind.Essence, hidden![i]), 1);
            try { total += value; }
            catch (OverflowException) { total = null; }
            hiddenPrices[i] = new(new(hidden[i], null, 0, 1), CreatePrice(preferences, market.Rates, value, essence: true));
        }
        PriceText totalPrice = CreatePrice(preferences, market.Rates, total, essence: true);
        return new(label, root.Address, totalPrice, new(prices, hiddenPrices, hiddenAnchor, ReadCraftingButtons(root), expectedProfit));
    }

    internal static string[]? FindHiddenEssences(IReadOnlyList<string> visible, IReadOnlyList<string> all)
    {
        List<string> remaining = all.ToList();
        foreach (string name in visible)
        {
            int index = remaining.FindIndex(value => string.Equals(value, name, StringComparison.OrdinalIgnoreCase));
            if (index < 0) return null;
            remaining.RemoveAt(index);
        }
        return remaining.ToArray();
    }

    internal static (string Prefix, string Amount, Color Color)? FormatExpectedProfit(
        EssenceHelperBridge.Advice advice, PricingPreferences preferences, PriceRates rates)
    {
        if (advice.ExpectedProfit is not { } profit || !double.IsFinite(profit))
            return null;
        string? orb = advice.Step switch
        {
            EssenceHelperBridge.Step.Exalt => "Exalt",
            EssenceHelperBridge.Step.Corrupt => "Vaal",
            _ => null
        };
        if (orb == null || profit > (double)decimal.MaxValue || profit < (double)decimal.MinValue)
            return null;
        decimal exalted;
        try { exalted = (decimal)profit; }
        catch (OverflowException) { return null; }
        decimal? divine = PriceCurrencyMath.ToDivines(decimal.Abs(exalted), PriceCurrency.Exalted, rates);
        PriceCurrency unit = PriceCurrencyMath.LowerCurrency(preferences.EssenceGoodValue, PriceCurrency.Chaos);
        string? amount = divine == 0m ? PriceCurrencyMath.FormatAmount(0m, unit == PriceCurrency.Chaos ? "c" : "ex")
            : PriceCurrencyMath.FormatPrice(divine, rates, unit);
        if (amount == null && unit == PriceCurrency.Exalted && divine == null)
            amount = PriceCurrencyMath.FormatAmount(decimal.Abs(exalted), "ex");
        Color color = divine is decimal value
            ? PriceCurrencyMath.GoodValueColor(exalted < 0 ? -value : value, preferences.EssenceGoodValue, rates) : Color.White;
        return ($"Estimated Profit from using {orb}:", amount == null ? "?" : $"{(exalted < 0 ? "-" : "+")}{amount}", color);
    }

    private static void DrawExpectedProfit(OverlayRenderContext ctx, ProfitLine line, float? totalX)
    {
        if (ctx.Graphics is not { } graphics || !line.Anchor.IsValid || !line.Anchor.IsVisible
            || !LabelGeometry.TryGetElementRectOnScreen(line.Anchor, ctx.WindowArea, out RectangleF bounds)
            || bounds.Width <= 4f || ctx.DrawQueue.PriceOcclusion?.Covers(bounds) == true)
            return;

        using var normalScale = graphics.SetTextScale(1f);
        NumericsVector2 prefix = graphics.MeasureText(line.Prefix), amount = graphics.MeasureText(line.Amount.Text);
        float width = prefix.X + EssenceRowGap + amount.X, height = MathF.Max(prefix.Y, amount.Y);
        if (prefix.X <= 0f || amount.X <= 0f || height <= 0f)
            return;
        float scale = MathF.Min(1f, MathF.Min((bounds.Width - 4f) / width, bounds.Height / height));
        var start = new NumericsVector2(bounds.Center.X - width * scale / 2f, bounds.Center.Y - height * scale / 2f);
        if (totalX is float center)
            start.X = center - (prefix.X + EssenceRowGap + amount.X / 2f) * scale;
        float left = MathF.Min(bounds.Left, start.X - 2f), right = MathF.Max(bounds.Right, start.X + width * scale + 2f);
        RectangleF background = new(left, bounds.Top, right - left, bounds.Height);
        if (ctx.DrawQueue.PriceOcclusion?.Covers(background) == true)
            return;
        graphics.DrawBox(new NumericsVector2(background.Left, background.Top), new NumericsVector2(background.Right, background.Bottom), Color.Black);
        using var textScale = graphics.SetTextScale(scale);
        graphics.DrawText(line.Prefix, start, Color.White, FontAlign.Left);
        graphics.DrawText(line.Amount.Text, start + new NumericsVector2((prefix.X + EssenceRowGap) * scale, 0), line.Amount.Color, FontAlign.Left);
    }

    private static Element[] ReadCraftingButtons(Element root)
    {
        List<Element> buttons = [];
        for (int row = LabelActionButtons.DefaultRowIndex; row <= LabelActionButtons.EssenceAlternateRowIndex; row++)
        {
            int count = LabelActionButtons.CountButtons(root, row);
            for (int index = 0; index < count; index++)
                if (LabelActionButtons.ReadButtonElement(root, row, index) is Element { Address: not 0 } button)
                    buttons.Add(button);
        }
        return buttons.ToArray();
    }

    private static float? DrawEssencePrices(OverlayRenderContext ctx, PriceText total, Element root, RectangleF label,
        EssenceDetails essences)
    {
        if (ctx.Graphics is not { } graphics)
            return null;

        using var rowScale = graphics.SetTextScale(1f);
        float bottom = float.NegativeInfinity;
        int visibleRows = 0;
        float priceCenterSum = 0f;
        Element? lastAnchor = root;
        RectangleF bounds = label;
        foreach (EssencePrice entry in essences.Rows)
        {
            Element? anchor = entry.Row.Element;
            if (anchor == null)
                continue;
            if (!ReferenceEquals(lastAnchor, anchor))
            {
                lastAnchor = anchor;
                LabelGeometry.TryGetElementRectOnScreen(anchor, ctx.WindowArea, out bounds);
            }
            if (bounds.Width <= 0)
                continue;
            RectangleF rect = entry.Row.GetLineRect(bounds);
            bottom = SystemMath.Max(bottom, rect.Bottom);
            float priceX = MathF.Round(rect.Right + EssenceRowGap);
            priceCenterSum += priceX + graphics.MeasureText(entry.Price.Text).X / 2f;
            visibleRows++;
            ctx.DrawQueue.EnqueueScaledText(entry.Price.Text,
                new RectangleF(priceX, rect.Top, 0f, rect.Height), entry.Price.Color,
                textScale: 1f, outline: EssenceOutline);
        }
        if (essences.Hidden.Length > 0 && essences.Rows.Length > 0
            && essences.Rows[0].Row.Element is { IsValid: true, IsVisible: true } firstAnchor
            && LabelGeometry.TryGetElementRectOnScreen(firstAnchor, ctx.WindowArea, out RectangleF firstBounds)
            && essences.HiddenAnchor is { IsValid: true, IsVisible: true } hiddenAnchor
            && LabelGeometry.TryGetElementRectOnScreen(hiddenAnchor, ctx.WindowArea, out RectangleF hiddenBounds))
        {
            var sizes = essences.Hidden.Select(entry => graphics.MeasureText(entry.Row.Name)).ToArray();
            float textHeight = sizes.Max(size => size.Y);
            float rowHeight = MathF.Max(MathF.Max(hiddenBounds.Height, firstBounds.Height / essences.Rows[0].Row.LineCount), textHeight);
            float iconSize = MathF.Min(rowHeight * 0.8f, textHeight * 1.6f);
            for (int i = 0; i < essences.Hidden.Length; i++)
            {
                float width = sizes[i].X + 6f + iconSize;
                float priceX = MathF.Round(hiddenBounds.Center.X + width / 2f + EssenceRowGap);
                float top = hiddenBounds.Top + rowHeight * i;
                ctx.DrawQueue.EnqueueScaledText(essences.Hidden[i].Price.Text, new RectangleF(priceX, top, 0f, rowHeight),
                    essences.Hidden[i].Price.Color, textScale: 1f, outline: EssenceOutline);
                bottom = MathF.Max(bottom, top + rowHeight);
                priceCenterSum += priceX + graphics.MeasureText(essences.Hidden[i].Price.Text).X / 2f;
                visibleRows++;
            }
        }
        if (visibleRows == 0)
            return null;

        RectangleF? rightmostButton = null;
        foreach (Element button in essences.CraftingButtons)
        {
            if (DynamicAccess.TryReadBool(button, DynamicAccessProfiles.IsVisible, out bool visible) && visible
                && LabelGeometry.TryGetElementRectOnScreen(button, ctx.WindowArea, out RectangleF buttonRect)
                && buttonRect.Top >= bottom && (rightmostButton == null || buttonRect.Right > rightmostButton.Value.Right))
                rightmostButton = buttonRect;
        }

        float totalX = priceCenterSum / visibleRows;
        RectangleF totalBounds = rightmostButton is { } crafting
            ? new(totalX, crafting.Top, 0f, crafting.Height)
            : new(totalX, label.Bottom + EssenceTotalGapY, 0f, 0f);
        ctx.DrawQueue.EnqueueScaledText(total.Text, totalBounds, total.Color, textScale: 2f,
            outline: EssenceTotalOutline, centerHorizontally: true);
        return totalX;
    }

    private static void DrawPrice(DeferredDrawQueue queue, PriceText price, RectangleF label)
        => queue.EnqueueRightAlignedTextBox(price.Text, label, price.Color, textScale: 2f, clipAgainstPriceWindows: true);

    private static PriceText CreatePrice(PricingPreferences preferences, PriceRates rates, decimal? value, bool essence)
    {
        PricingThresholdSettings colorThreshold = essence ? preferences.EssenceGoodValue : preferences.ItemGoodValue;
        PriceCurrency unit = essence ? PriceCurrencyMath.LowerCurrency(colorThreshold, PriceCurrency.Chaos)
            : PriceCurrencyMath.ItemCurrency(preferences, HostGame.IsPoE2);
        string? text = PriceCurrencyMath.FormatPrice(value, rates, unit, includeLowerUnit: essence);
        Color color = text != null && value is decimal amount
            ? PriceCurrencyMath.GoodValueColor(amount, colorThreshold, rates) : Color.White;
        return new(text ?? "?", color);
    }
}
