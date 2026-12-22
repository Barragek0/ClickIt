namespace ClickIt.Features.Pricing;

internal sealed class GroundPriceOverlay : IOverlay
{
    private const float EssenceRowGap = 4f;
    private const float EssenceTotalGapY = 6f;
    private const int EssenceOutline = 1;
    private const int EssenceTotalOutline = 2;
    private readonly record struct PriceText(string Text, Color Color);
    private readonly record struct EssencePrice(EssenceEncounterLabelReader.Row Row, PriceText Price);
    private sealed record EssenceDetails(EssencePrice[] Rows, Element[] CraftingButtons);
    private readonly record struct PricedLabel(LabelOnGround Label, long ElementAddress, PriceText Price, EssenceDetails? Essences = null);
    private sealed record Frame(int Area, long At, PricingPreferences Preferences, PricingSnapshot Market, PricedLabel[] Prices);
    private readonly OverlaySnapshot<Frame> _frame = new();

    public string Name => "Ground prices";
    public RenderSection Section => RenderSection.GroundPriceOverlay;
    public OverlayRefreshPolicy RefreshPolicy => OverlayRefreshPolicy.Throttled(50);
    public TimingChannel? RefreshTimingChannel => null;
    public ProcessingSection ProcessingSection => ProcessingSection.GroundPrices;

    public bool IsEnabled(ClickItSettings settings)
        => settings.Pricing.Pickup.ShowPriceOverlay || settings.Pricing.Essence.ShowPriceOverlay;

    public void Refresh(OverlayRefreshContext ctx)
    {
        PricingPreferences preferences = ctx.Settings.Pricing;
        PricingHost host = HostGame.IsPoE2 ? PricingHost.PoE2 : PricingHost.PoE1;
        PricingSnapshot? market = ctx.Settings.TransientState.PricingSnapshot?.Invoke().GetSelectedSnapshot(preferences, host);
        if (market == null || ctx.Labels == null)
        {
            _frame.Replace(null!);
            return;
        }

        int area = EntityEventHub.Instance.AreaRevision;
        List<PricedLabel> prices = [];
        for (int i = 0; i < ctx.Labels.Count; i++)
        {
            LabelOnGround label = ctx.Labels[i];
            if (!DynamicAccess.TryGetLabelItemOnGround(label, out Entity? item) || item == null
                || GetVisibleElement(label) is not { } element
                || !LabelGeometry.TryGetElementRectOnScreen(element, ctx.WindowArea, out _))
                continue;

            if (item.Type == EntityType.WorldItem)
            {
                if (preferences.Pickup.ShowPriceOverlay && WorldItemPriceFactReader.Read(item, HostGame.IsPoE2) is { } facts
                    && GroundItemPricePolicy.Quote(market, facts) is decimal price)
                    prices.Add(new(label, element.Address, CreatePrice(preferences, market.Rates, price, essence: false)));
            }
            else if (preferences.Essence.ShowPriceOverlay
                && EssenceEncounterLabelReader.ReadRows(element) is { } rows)
            {
                prices.Add(CreateEssencePrices(label, element, preferences, market, rows));
            }
        }

        _frame.Replace(new(area, Environment.TickCount64, preferences, market, prices.ToArray()));
    }

    public void Draw(OverlayRenderContext ctx)
    {
        Frame? frame = _frame.Current;
        if (frame == null || frame.Area != EntityEventHub.Instance.AreaRevision || Environment.TickCount64 - frame.At > 250
            || frame.Preferences != ctx.Settings.Pricing
            || !ReferenceEquals(frame.Market, ctx.Settings.TransientState.PricingSnapshot?.Invoke().Snapshot))
            return;

        // Quote discovery is throttled. Read only the cached labels' geometry at draw cadence.
        foreach (PricedLabel entry in frame.Prices)
        {
            if (GetVisibleElement(entry.Label) is not { } element || element.Address != entry.ElementAddress
                || !LabelGeometry.TryGetElementRectOnScreen(element, ctx.WindowArea, out RectangleF rect))
                continue;

            if (entry.Essences is { } essences)
                DrawEssencePrices(ctx, entry.Price, element, rect, essences);
            else
                DrawPrice(ctx.DrawQueue, entry.Price, rect);
        }
    }

    private static Element? GetVisibleElement(LabelOnGround label)
        => DynamicAccess.TryReadBool(label, DynamicAccessProfiles.IsVisible, out bool visible) && visible
            && DynamicAccess.TryGetDynamicValue(label, DynamicAccessProfiles.Label, out object? raw)
            && raw is Element { Address: not 0, IsValid: true } element ? element : null;

    private static PricedLabel CreateEssencePrices(LabelOnGround label, Element root, PricingPreferences preferences,
        PricingSnapshot market, IReadOnlyList<EssenceEncounterLabelReader.Row> rows)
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
        PriceText totalPrice = CreatePrice(preferences, market.Rates, total, essence: true, total: true);
        return new(label, root.Address, totalPrice, new(prices, ReadCraftingButtons(root)));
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

    private static void DrawEssencePrices(OverlayRenderContext ctx, PriceText total, Element root, RectangleF label,
        EssenceDetails essences)
    {
        if (ctx.Graphics is not { } graphics)
            return;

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
        if (visibleRows == 0)
            return;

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
    }

    private static void DrawPrice(DeferredDrawQueue queue, PriceText price, RectangleF label)
        => queue.EnqueueRightAlignedTextBox(price.Text, label, price.Color, textScale: 2f);

    private static PriceText CreatePrice(PricingPreferences preferences, PriceRates rates, decimal? value,
        bool essence, bool total = false)
    {
        PricingThresholdSettings threshold = essence ? preferences.Essence : preferences.Pickup;
        PriceCurrency unit = PriceCurrencyMath.ThresholdCurrency(threshold, preferences, HostGame.IsPoE2);
        string text = essence ? PriceCurrencyMath.FormatEssenceAmount(value, rates, total)
            : value is decimal divines && PriceCurrencyMath.FromDivines(divines, unit, rates) is decimal priced
                ? PriceCurrencyMath.FormatAmount(priced) : "?";
        decimal? maximum = PriceCurrencyMath.EffectiveMaximum(unit, rates);
        decimal? target = maximum.HasValue
            ? PriceCurrencyMath.ToDivines(SystemMath.Min(PriceCurrencyMath.ThresholdAmount(threshold, unit), maximum.Value), unit, rates)
            : null;
        Color color = text != "?" && value.HasValue && target.HasValue
            ? PriceColor(value.Value, target.Value, essence) : Color.White;
        return new(text, color);
    }

    internal static Color PriceColor(decimal value, decimal target, bool essence)
    {
        if (value >= target)
            return essence ? Color.Red : Color.Lime;
        if (!essence)
            return Color.Red;

        decimal progress = 1m - value / target;
        int red = (int)(255m * SystemMath.Min(1m, 2m * (1m - progress)));
        int green = (int)(255m * SystemMath.Min(1m, 2m * progress));
        return HostColor.Rgba(red, green, 0);
    }
}
