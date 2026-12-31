namespace ClickIt.Features.Strongboxes;

[Flags]
public enum StrongboxCurrency
{
    // Bit 8 was Vaal. Keep the other persisted permission values stable.
    None = 0, Wisdom = 1, Alchemy = 2, Exalted = 4, CrypticKey = 16, Regal = 32,
    All = Wisdom | Alchemy | Exalted | CrypticKey | Regal
}

internal sealed class StrongboxRolling(ClickItSettings settings, InventoryInteractionPolicy inventory)
{
    internal readonly record struct Currency(StrongboxCurrency Kind, string Name, string Path, string Tooltip);
    private const int TextUpdateTimeoutMs = 200;
    private const int ActionTimeoutMs = 750;
    private const StrongboxCurrency AddsModifiers = StrongboxCurrency.Alchemy | StrongboxCurrency.Regal | StrongboxCurrency.Exalted;

    internal static readonly Currency[] Currencies =
    [
        new(StrongboxCurrency.Wisdom, LabelActionButtons.ScrollOfWisdom, "/Currency/CurrencyIdentification", "Identify the strongbox before applying other currency."),
        new(StrongboxCurrency.Alchemy, LabelActionButtons.OrbOfAlchemy, "/Currency/CurrencyUpgradeToRare", "Upgrade an identified normal strongbox to rare."),
        new(StrongboxCurrency.Regal, LabelActionButtons.RegalOrb, "/Currency/CurrencyUpgradeMagicToRare", "Upgrade an identified magic strongbox to rare."),
        new(StrongboxCurrency.Exalted, LabelActionButtons.ExaltedOrb, "/Currency/CurrencyAddModToRare", "Add modifiers while the Exalted Orb button is available."),
        new(StrongboxCurrency.CrypticKey, LabelActionButtons.CrypticKey, "/Currency/StrongboxKey", "Open the strongbox with a key so it can be opened again. This is the final action.")
    ];

    internal readonly record struct BoxFacts(MonsterRarity Rarity, bool? Identified, bool Corrupted, int? Modifiers, string? Text = null);
    private readonly record struct BoxState(StrongboxCurrency Used, StrongboxCurrency Confirmed, StrongboxCurrency Pending,
        BoxFacts Before, long WaitUntil, int StockBefore, string? PreviousCurrencyTitle,
        long RowRefreshUntil = 0, long RetryUntil = 0, StrongboxCurrency Retrying = StrongboxCurrency.None,
        (int Row, int Index, bool Nested)? PreviousCurrencyButton = null);
    private sealed record Warning(string TypeId, StrongboxCurrency Kind, string Text, int Area, long Until);
    private readonly Dictionary<(long Id, long Address), BoxState> _boxes = [];
    private int _area = -1;
    private LabelCraftingMovementGuard _movementGuard;
    private Warning? _warning;

    internal static bool CanConfigure(string typeId, bool isPoE2) => isPoE2 && typeId != "unique-strongbox";

    internal static StrongboxCurrency DefaultCurrencies(string typeId)
        => typeId is "researcher" or "abyssal-coffer" ? StrongboxCurrency.All : StrongboxCurrency.None;

    internal string? GetWarning()
        => Volatile.Read(ref _warning) is { } warning && settings.Enable.Value
            && warning.Area == EntityEventHub.Instance.AreaRevision && Environment.TickCount64 < warning.Until
            && (settings.GetStrongboxCurrencies(warning.TypeId) & warning.Kind) != 0 ? warning.Text : null;

    internal bool TryHandle(LabelOnGround label, Vector2 windowTopLeft, GameController gameController,
        ClickLabelInteractionService interaction, bool allowWhenHotkeyInactive, out bool readyToOpen, out bool needsApproach)
    {
        lock (_boxes)
            return TryAdvance(label, windowTopLeft, gameController, interaction, allowWhenHotkeyInactive, out readyToOpen, out needsApproach);
    }

    private bool TryAdvance(LabelOnGround label, Vector2 windowTopLeft, GameController gameController,
        ClickLabelInteractionService interaction, bool allowWhenHotkeyInactive, out bool readyToOpen, out bool needsApproach)
    {
        readyToOpen = false;
        needsApproach = false;
        if (!DynamicAccess.TryGetLabelItemOnGround(label, out Entity? item) || item == null
            || !DynamicAccess.TryReadString(item, DynamicAccessProfiles.Path, out string path) || ReadRarity(item) == MonsterRarity.Unique)
            return false;

        string name = DynamicAccess.TryReadString(item, DynamicAccessProfiles.RenderName, out string renderName) ? renderName : string.Empty;
        string? typeId = ResolveType(path, name);
        if (typeId == null || item.Address == 0)
            return false;
        StrongboxCurrency configured = settings.GetStrongboxCurrencies(typeId);
        if (configured == StrongboxCurrency.None)
            return false;

        int area = EntityEventHub.Instance.AreaRevision;
        if (_area != area)
        {
            _boxes.Clear();
            _area = area;
            _movementGuard = default;
        }

        readyToOpen = true;
        (long, long) identity = (item.Id, item.Address);
        BoxState state = _boxes.GetValueOrDefault(identity);
        long now = Environment.TickCount64;
        if ((state.Used & StrongboxCurrency.CrypticKey) != 0 && state.Pending == StrongboxCurrency.None)
            return false;
        if (!IsUnopened(item) || LabelActionButtons.ReadVisibleLabelRoot(label) is not Element root)
            return state.Pending != StrongboxCurrency.None && now < state.WaitUntil
                || (state.Used & StrongboxCurrency.CrypticKey) == 0 && ((configured & (state.Pending | state.Retrying)) != 0 || Retry());

        BoxFacts facts = ReadFacts(item, root);
        Span<int> stock = stackalloc int[Currencies.Length];
        Entity?[]? currencyItems = null;
        StrongboxCurrency? inventorySnapshot = null;
        bool confirmedExalted = false;
        if (state.Pending != StrongboxCurrency.None)
        {
            bool updatedText = LabelTextChanged(state.Before, facts);
            bool confirmed = Acknowledged(state.Pending, state.Before, facts, ActionTimeoutMs - (state.WaitUntil - now));
            if (!confirmed && now < state.WaitUntil)
                return true;
            if (!confirmed && (configured & state.Pending) != 0)
            {
                inventorySnapshot = ReadCurrencyStock(gameController, stock, currencyItems = HostGame.IsPoE2 ? new Entity?[Currencies.Length] : null);
                int currentStock = stock[Array.FindIndex(Currencies, entry => entry.Kind == state.Pending)];
                if (currentStock != 0 && !CanRepeatCurrency(state.Before, facts, state.StockBefore, currentStock, state.Pending))
                    return true;
            }
            confirmedExalted = confirmed && updatedText && state.Pending == StrongboxCurrency.Exalted;
            interaction.LogLabelAction(() => $"[Strongbox] {typeId} #{item.Id}: {state.Pending} {(confirmed ? "confirmed" : "timed out")}; label text {(updatedText ? "changed" : facts.Text == null ? "unavailable" : "unchanged")}, explicit mods {state.Before.Modifiers?.ToString() ?? "?"} -> {facts.Modifiers?.ToString() ?? "?"}.");
            state = state with
            {
                Confirmed = state.Confirmed | (confirmed ? state.Pending : StrongboxCurrency.None),
                Used = confirmed ? state.Used : state.Used & ~state.Pending,
                Retrying = confirmed ? StrongboxCurrency.None : state.Pending,
                PreviousCurrencyTitle = confirmed ? state.PreviousCurrencyTitle : null,
                RowRefreshUntil = confirmed ? now + TextUpdateTimeoutMs : 0,
                RetryUntil = 0,
                Pending = StrongboxCurrency.None
            };
            _boxes[identity] = state;
            if ((state.Used & StrongboxCurrency.CrypticKey) != 0)
                return false;
        }

        StrongboxCurrency allowed = EligibleCurrencies(facts, state.Confirmed);
        StrongboxCurrency enabled = configured & ~state.Used;
        allowed &= enabled;
        StrongboxCurrency inInventory = StrongboxCurrency.None;
        if (allowed == StrongboxCurrency.None)
            return Finish();
        inInventory = inventorySnapshot ?? ReadCurrencyStock(gameController, stock, currencyItems = HostGame.IsPoE2 ? new Entity?[Currencies.Length] : null);

        Currency? missing = null;
        bool refreshing = now < state.RowRefreshUntil && state.PreviousCurrencyTitle != LabelActionButtons.ExaltedOrb;
        int? alternateRow = LabelActionButtons.CountButtons(root, 2, nested: false) > 0 ? 2 : null;
        for (int i = 0; i < Currencies.Length; i++)
        {
            Currency currency = Currencies[i];
            if ((allowed & currency.Kind) == 0)
                continue;
            if ((inInventory & currency.Kind) == 0)
            {
                if (stock[i] == 0 && (currency.Kind != StrongboxCurrency.Wisdom || facts.Identified == false))
                    missing ??= currency;
                continue;
            }

            var previousButton = state.PreviousCurrencyTitle == currency.Name ? state.PreviousCurrencyButton : null;
            int row = previousButton?.Row ?? LabelActionButtons.DefaultRowIndex;
            int? otherRow = row == LabelActionButtons.DefaultRowIndex ? alternateRow : LabelActionButtons.DefaultRowIndex;
            if (currency.Kind == StrongboxCurrency.Exalted && HasConfirmedEmptyRow(confirmedExalted, root, previousButton, otherRow))
            {
                interaction.LogLabelAction(() => $"[Strongbox] {typeId} #{item.Id}: confirmed Exalted and the known action rows are empty.");
                continue;
            }

            if (_movementGuard.ReadStationaryPosition(gameController) is not { } playerBaseline)
                return true;

            bool repeatingClick = inventorySnapshot.HasValue && state.Retrying == currency.Kind;
            string? texture = null;
            if (HostGame.IsPoE2 && currencyItems?[i] is Entity currencyItem && DynamicAccess.TryGetComponent(currencyItem, out RenderItem? render)
                && DynamicAccess.TryReadString(render, static component => component.ResourcePath, out string resource))
                texture = resource;
            (int Row, int Index, bool Nested)? clickedButton = null;
            var result = interaction.TryClickLabelAction(label, windowTopLeft, currency.Name,
                rowIndex: row, alternateRowIndex: otherRow,
                allowWhenHotkeyInactive: allowWhenHotkeyInactive,
                canStillClick: () => EntityEventHub.Instance.AreaRevision == area
                    && LabelCraftingMovementGuard.IsPlayerStillAt(LabelCraftingMovementGuard.ReadPlayerGridPos(gameController), playerBaseline)
                    && (settings.GetStrongboxCurrencies(typeId) & currency.Kind) != 0 && IsUnopened(item)
                    && ReadRarity(item) != MonsterRarity.Unique
                    && interaction.IsTrackedLabelStillEligible(label, MechanicIds.Strongboxes, allLabels: null)
                    && (!repeatingClick || LabelActionButtons.ReadVisibleLabelRoot(label) is Element latest && ReadFacts(item, latest) == facts),
                strongbox: true, verifiedIconsOnly: refreshing, previousCurrencyTitle: state.PreviousCurrencyTitle,
                iconTexture: texture,
                previousButtonIndex: previousButton?.Index, previousButtonNested: previousButton?.Nested,
                actionClicked: clicked => clickedButton = clicked);
            if (result == ClickLabelInteractionService.LabelActionResult.Clicked)
            {
                bool exalt = currency.Kind == StrongboxCurrency.Exalted;
                _boxes[identity] = new(state.Used | (exalt ? StrongboxCurrency.None : currency.Kind), state.Confirmed,
                    currency.Kind, facts, Environment.TickCount64 + ActionTimeoutMs, stock[i], currency.Name, PreviousCurrencyButton: clickedButton);
                return true;
            }
            if (currency.Kind == StrongboxCurrency.Exalted && state.Retrying == currency.Kind
                && result == ClickLabelInteractionService.LabelActionResult.Unavailable && !refreshing)
            {
                if (Retry()) return true;
                state = state with { Retrying = StrongboxCurrency.None, RetryUntil = 0 };
                _boxes[identity] = state;
                continue;
            }
            if (RetainCurrencyTarget(result, state.Retrying == currency.Kind))
            {
                if (state.Retrying != currency.Kind)
                    interaction.LogLabelAction(() => $"[Strongbox] {typeId} #{item.Id}: retrying {currency.Name} after {result}; opening is deferred.");
                _boxes[identity] = state with { Retrying = currency.Kind };
                needsApproach = CanApproachCurrency(result, now < state.WaitUntil || refreshing);
                return true;
            }
            if (refreshing || (result != ClickLabelInteractionService.LabelActionResult.NoMatch
                    || currency.Kind == StrongboxCurrency.Wisdom && facts.Identified == false) && Retry())
            {
                needsApproach = CanApproachCurrency(result, now < state.WaitUntil || refreshing);
                return true;
            }
        }

        if (missing is { } unavailable)
            Volatile.Write(ref _warning, new Warning(typeId, unavailable.Kind, $"Strongbox needs {unavailable.Name}", area, now + 3_000));
        return Finish();

        bool Retry()
        {
            long time = Environment.TickCount64;
            if (state.RetryUntil != 0) return time < state.RetryUntil;
            _boxes[identity] = state with { RetryUntil = time + 400 };
            return true;
        }

        bool Finish()
        {
            interaction.LogLabelAction(() => $"[Strongbox] {typeId} #{item.Id}: opening; rarity {facts.Rarity}, identified {facts.Identified?.ToString() ?? "?"}, corrupted {facts.Corrupted}, explicit mods {facts.Modifiers?.ToString() ?? "?"}, enabled {configured}, eligible {allowed}, found in inventory {inInventory}.");
            _boxes[identity] = state with { Used = StrongboxCurrency.All, WaitUntil = 0 };
            return false;
        }
    }

    private StrongboxCurrency ReadCurrencyStock(GameController gameController, Span<int> stock, Entity?[]? currencyItems)
    {
        bool complete = inventory.TryReadCurrentInventoryItems(gameController, out var items);
        stock.Fill(complete ? 0 : -1);
        StrongboxCurrency available = StrongboxCurrency.None;
        if (!complete && items.Count == 0)
            try { items = inventory.ReadCurrentInventoryItems(gameController); } catch { return available; }

        foreach (Entity currencyItem in items)
        {
            if (!DynamicAccess.TryReadBool(currencyItem, DynamicAccessProfiles.IsValid, out bool valid) || !valid
                || !DynamicAccess.TryReadString(currencyItem, DynamicAccessProfiles.Path, out string path))
            {
                stock.Fill(-1);
                continue;
            }

            for (int i = 0; i < Currencies.Length; i++)
            {
                if (!path.EndsWith(Currencies[i].Path, StringComparison.OrdinalIgnoreCase))
                    continue;
                int count = 0;
                bool sized = DynamicAccess.TryGetComponent(currencyItem, out StackComponent? stack)
                    && InventoryStackMatchService.TryReadStackSize(stack, out count);
                if (!sized || count > 0)
                    available |= Currencies[i].Kind;
                if (currencyItems != null) currencyItems[i] ??= currencyItem;
                if (stock[i] >= 0)
                    stock[i] = sized && count >= 0 ? stock[i] + count : -1;
                break;
            }
        }
        return available;
    }

    internal static bool RetainCurrencyTarget(ClickLabelInteractionService.LabelActionResult result, bool retrying)
        => result is ClickLabelInteractionService.LabelActionResult.Rejected or ClickLabelInteractionService.LabelActionResult.TargetBlocked
            || retrying && result is (ClickLabelInteractionService.LabelActionResult.Unavailable or ClickLabelInteractionService.LabelActionResult.Blocked);

    internal static bool HasConfirmedEmptyRow(bool confirmedExalted, object? root, (int Row, int Index, bool Nested)? previousButton, int? otherRow)
        => confirmedExalted && previousButton is { } known && otherRow == null
            && LabelActionButtons.IsKnownActionRowEmpty(root, known.Row, known.Nested)
            && DynamicAccess.TryReadInt(root, static element => element.ChildCount, out int sections) && sections is >= 2 and <= 64
            && (sections == 2 || LabelActionButtons.IsKnownActionRowEmpty(root, 2, nested: false));

    internal static bool CanApproachCurrency(ClickLabelInteractionService.LabelActionResult result, bool refreshing)
        => !refreshing && result is (ClickLabelInteractionService.LabelActionResult.Blocked or ClickLabelInteractionService.LabelActionResult.TargetBlocked);

    internal static bool CanRepeatCurrency(BoxFacts before, BoxFacts after, int beforeStock, int afterStock, StrongboxCurrency currency = StrongboxCurrency.None)
        => (currency != StrongboxCurrency.Exalted || before.Modifiers is > 0)
            && afterStock > 0 && afterStock == beforeStock && before == after;

    private static bool LabelTextChanged(BoxFacts before, BoxFacts after)
        => before.Text != null && after.Text != null && !string.Equals(before.Text, after.Text, StringComparison.Ordinal);

    internal static bool Acknowledged(StrongboxCurrency currency, BoxFacts before, BoxFacts after, long elapsedMs)
    {
        bool upgraded = after.Rarity == MonsterRarity.Rare && before.Rarity != MonsterRarity.Rare;
        bool modifiersAdded = after.Modifiers > before.Modifiers || before.Modifiers == null && upgraded && after.Modifiers is > 0;
        if (currency == StrongboxCurrency.Exalted && before.Modifiers == null && after.Modifiers is > 0 && LabelTextChanged(before, after))
            modifiersAdded = true;
        if (after.Identified == false || (currency & AddsModifiers) != 0 && !modifiersAdded)
            return false;
        return LabelTextChanged(before, after)
            || (elapsedMs >= TextUpdateTimeoutMs || before.Text == null || after.Text == null)
                && (modifiersAdded || after.Identified == true && before.Identified != true || upgraded);
    }

    internal static StrongboxCurrency EligibleCurrencies(BoxFacts facts, StrongboxCurrency confirmed)
    {
        if (facts.Rarity == MonsterRarity.Unique)
            return default;
        bool identifiedByUs = confirmed != StrongboxCurrency.None;
        if (facts.Identified == false && !identifiedByUs)
            return StrongboxCurrency.Wisdom;
        if (facts.Corrupted)
            return default;

        // A chest can continue to report its spawn rarity after a confirmed upgrade.
        MonsterRarity rarity = (confirmed & (StrongboxCurrency.Alchemy | StrongboxCurrency.Regal)) != 0 ? MonsterRarity.Rare : facts.Rarity;
        StrongboxCurrency wisdom = facts.Identified == null && !identifiedByUs && rarity != MonsterRarity.Rare ? StrongboxCurrency.Wisdom : StrongboxCurrency.None;
        return wisdom | (rarity switch
        {
            MonsterRarity.White => StrongboxCurrency.Alchemy | StrongboxCurrency.CrypticKey,
            MonsterRarity.Magic => StrongboxCurrency.Regal | StrongboxCurrency.CrypticKey,
            MonsterRarity.Rare => StrongboxCurrency.CrypticKey | StrongboxCurrency.Exalted,
            _ => StrongboxCurrency.None
        });
    }

    internal static string? ResolveType(string path, string name)
        => MechanicClassifier.IsExpeditionStrongbox(path) ? null : ClickItSettings.StrongboxTableEntries.AsValueEnumerable()
            .FirstOrDefault(box => box.IsAvailable(true) && CanConfigure(box.Id, true)
                && MetadataIdentifierRuleSet.ContainsAnyMetadataIdentifier(path, name, box.PoE2MetadataIdentifiers ?? []))?.Id;

    private static bool IsUnopened(Entity item)
        => DynamicAccess.TryReadBool(item, DynamicAccessProfiles.IsValid, out bool valid) && valid
            && DynamicAccess.TryGetComponent(item, out Chest? chest)
            && DynamicAccess.TryReadBool(chest, DynamicAccessProfiles.IsOpened, out bool opened) && !opened
            && DynamicAccess.TryReadBool(chest, DynamicAccessProfiles.IsLocked, out bool locked) && !locked;

    private static MonsterRarity ReadRarity(Entity item)
        => DynamicAccess.TryReadInt(item, DynamicAccessProfiles.Rarity, out int rarity) ? (MonsterRarity)rarity : MonsterRarity.Error;

    private static BoxFacts ReadFacts(Entity item, Element root)
    {
        DynamicAccess.TryGetComponent(item, out ObjectMagicProperties? magic);
        DynamicAccess.TryGetComponent(item, out Mods? mods);
        var rarity = DynamicAccess.TryReadInt(magic, DynamicAccessProfiles.Rarity, out int boxRarity) && boxRarity is >= 0 and <= 3
            ? (MonsterRarity)boxRarity : ReadRarity(item);
        string? text = ReadLabelText(root);
        bool? identified = text?.Contains("\nUnidentified\n", StringComparison.Ordinal) == true ? false
            : DynamicAccess.TryReadBool(mods, static m => m.Identified, out bool id) ? id : null;
        bool corrupted = text?.Contains("\nCorrupted\n", StringComparison.Ordinal) == true
            || (DynamicAccess.TryGetComponent(item, out Base? itemBase)
                && DynamicAccess.TryReadBool(itemBase, static b => b.isCorrupted, out bool corrupt) && corrupt);
        bool hasCount = DynamicAccess.TryReadInt(magic, static m => m.ExplicitModData.Count, out int count);
        int? modifiers = count <= 0 && DynamicAccess.TryReadInt(mods, static m => m.ExplicitMods.Count, out int fallback)
            ? fallback : hasCount ? count : null;
        return new(rarity, identified, corrupted, modifiers, text);
    }

    internal static string? ReadLabelText(object? root)
    {
        const int maxElements = 48;
        int remaining = maxElements;
        StringBuilder text = new("\n");
        Read(root, 0);
        return text.Length > 1 ? text.ToString() : null;

        void Read(object? element, int depth)
        {
            if (remaining-- <= 0 || !DynamicAccess.TryReadBool(element, DynamicAccessProfiles.IsVisible, out bool visible) || !visible)
                return;
            if (DynamicAccess.TryReadString(element, static e => e.TextNoTags, out string line)
                || DynamicAccess.TryReadString(element, static e => e.GetText(512), out line))
                text.Append(line.Replace("\r\n", "\n")).Append('\n');
            if (depth == 6 || !DynamicAccess.TryReadInt(element, static e => e.ChildCount, out int count))
                return;
            for (int i = 0; i < SystemMath.Min(count, maxElements) && remaining > 0; i++)
            {
                // The quick-use rows and hover tooltips can update independently of the box.
                if ((depth != 0 || i is not (LabelActionButtons.DefaultRowIndex or LabelActionButtons.EssenceAlternateRowIndex))
                    && DynamicAccess.TryGetChildAtIndex(element, i, out object? child))
                    Read(child, depth + 1);
            }
        }
    }
}
