namespace ClickIt.Features.Strongboxes;

[Flags]
public enum StrongboxCurrency
{
    None = 0, Wisdom = 1, Alchemy = 2, Exalted = 4, Vaal = 8, CrypticKey = 16, Regal = 32,
    All = Wisdom | Alchemy | Exalted | Vaal | CrypticKey | Regal
}

internal sealed class StrongboxRolling(ClickItSettings settings, InventoryInteractionPolicy inventory)
{
    internal readonly record struct Currency(StrongboxCurrency Kind, string Name, string Path, string Tooltip);
    private const int ModifierTarget = 6;

    internal static readonly Currency[] Currencies =
    [
        new(StrongboxCurrency.Wisdom, LabelActionButtons.ScrollOfWisdom, "/Currency/CurrencyIdentification", "Identify the strongbox before applying other currency."),
        new(StrongboxCurrency.Alchemy, LabelActionButtons.OrbOfAlchemy, "/Currency/CurrencyUpgradeToRare", "Upgrade an identified normal strongbox to rare."),
        new(StrongboxCurrency.Regal, "Regal Orb", "/Currency/CurrencyUpgradeMagicToRare", "Upgrade an identified magic strongbox to rare."),
        new(StrongboxCurrency.Exalted, "Exalted Orb", "/Currency/CurrencyAddModToRare", "Add modifiers to a rare strongbox until it has six."),
        new(StrongboxCurrency.Vaal, LabelActionButtons.VaalOrb, "/Currency/CurrencyCorrupt", "Corrupt a rare strongbox with at least six confirmed modifiers."),
        new(StrongboxCurrency.CrypticKey, "Cryptic Key", "/Currency/StrongboxKey", "Open the strongbox with a key so it can be opened again. This is the final action.")
    ];

    internal readonly record struct BoxFacts(MonsterRarity Rarity, bool? Identified, bool Corrupted, int? Modifiers);
    private readonly record struct BoxState(StrongboxCurrency Used, StrongboxCurrency Confirmed, StrongboxCurrency Pending,
        int StockBefore, int? ModsBefore, long WaitUntil, long RetryUntil = 0);
    private sealed record Warning(string TypeId, StrongboxCurrency Kind, string Text, int Area, long Until);
    private readonly Dictionary<(long Id, long Address), BoxState> _boxes = [];
    private int _area = -1;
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
        }

        readyToOpen = true;
        (long, long) identity = (item.Id, item.Address);
        BoxState state = _boxes.GetValueOrDefault(identity);
        long now = Environment.TickCount64;
        if ((state.Used & StrongboxCurrency.CrypticKey) != 0)
            return now < state.WaitUntil;
        if (!IsUnopened(item) || LabelActionButtons.ReadVisibleLabelRoot(label) is not Element root)
            return state.Pending != StrongboxCurrency.None && now < state.WaitUntil || Retry();

        BoxFacts facts = ReadFacts(item, root);
        StrongboxCurrency allowed = EligibleCurrencies(facts, state.Confirmed) & configured & ~state.Used;
        StrongboxCurrency inInventory = StrongboxCurrency.None;
        if (allowed == StrongboxCurrency.None && state.Pending == StrongboxCurrency.None)
            return Finish();

        Span<int> stock = stackalloc int[Currencies.Length];
        inInventory = ReadCurrencyStock(gameController, stock);

        if (state.Pending != StrongboxCurrency.None)
        {
            int pendingIndex = Array.FindIndex(Currencies, entry => entry.Kind == state.Pending);
            int currentStock = stock[pendingIndex];
            bool confirmed = Acknowledged(state.Pending, facts, state.ModsBefore, state.StockBefore, currentStock);
            if (!confirmed && now < state.WaitUntil)
                return true;
            interaction.LogLabelAction(() => $"[Strongbox] {typeId} #{item.Id}: {Currencies[pendingIndex].Name} {(confirmed ? "confirmed" : "unconfirmed")}; explicit mods {state.ModsBefore?.ToString() ?? "?"} -> {facts.Modifiers?.ToString() ?? "?"}, stock {state.StockBefore} -> {currentStock}.");
            state = state with
            {
                Confirmed = state.Confirmed | (confirmed ? state.Pending : StrongboxCurrency.None),
                Used = state.Used | (confirmed ? StrongboxCurrency.None : state.Pending),
                Pending = StrongboxCurrency.None
            };
            _boxes[identity] = state;
            allowed = EligibleCurrencies(facts, state.Confirmed) & configured & ~state.Used;
        }

        Currency? missing = null;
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

            var result = interaction.TryClickLabelAction(label, windowTopLeft, currency.Name,
                alternateRowIndex: alternateRow,
                allowWhenHotkeyInactive: allowWhenHotkeyInactive,
                canStillClick: () => EntityEventHub.Instance.AreaRevision == area
                    && (settings.GetStrongboxCurrencies(typeId) & currency.Kind) != 0 && IsUnopened(item)
                    && ReadRarity(item) != MonsterRarity.Unique
                    && interaction.IsTrackedLabelStillEligible(label, MechanicIds.Strongboxes, allLabels: null),
                strongbox: true);
            if (result == ClickLabelInteractionService.LabelActionResult.Clicked)
            {
                bool exalt = currency.Kind == StrongboxCurrency.Exalted;
                _boxes[identity] = new(state.Used | (exalt ? StrongboxCurrency.None : currency.Kind), state.Confirmed,
                    currency.Kind, stock[i], facts.Modifiers, Environment.TickCount64 + 750);
                return true;
            }
            if ((result != ClickLabelInteractionService.LabelActionResult.NoMatch
                    || currency.Kind == StrongboxCurrency.Wisdom && facts.Identified == false) && Retry())
            {
                needsApproach = result == ClickLabelInteractionService.LabelActionResult.Blocked;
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

    private StrongboxCurrency ReadCurrencyStock(GameController gameController, Span<int> stock)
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
                if (stock[i] >= 0)
                    stock[i] = sized && count >= 0 ? stock[i] + count : -1;
                break;
            }
        }
        return available;
    }

    internal static bool Acknowledged(StrongboxCurrency currency, BoxFacts facts, int? modsBefore, int stockBefore, int stockAfter)
    {
        bool spent = stockBefore > 0 && stockAfter >= 0 && stockAfter < stockBefore;
        return currency switch
        {
            StrongboxCurrency.Wisdom => facts.Identified == true || spent,
            StrongboxCurrency.Alchemy or StrongboxCurrency.Regal => facts.Modifiers is > 0
                && (facts.Modifiers > modsBefore || modsBefore == null && facts.Rarity == MonsterRarity.Rare),
            StrongboxCurrency.Exalted => facts.Modifiers > modsBefore,
            StrongboxCurrency.Vaal => facts.Corrupted || spent,
            _ => false
        };
    }

    internal static StrongboxCurrency EligibleCurrencies(BoxFacts facts, StrongboxCurrency confirmed)
    {
        if (facts.Rarity == MonsterRarity.Unique)
            return StrongboxCurrency.None;
        bool identifiedByUs = confirmed != StrongboxCurrency.None;
        if (facts.Identified == false && !identifiedByUs)
            return StrongboxCurrency.Wisdom;
        if ((confirmed & StrongboxCurrency.Vaal) != 0)
            return StrongboxCurrency.CrypticKey;
        if (facts.Corrupted)
            return StrongboxCurrency.None;

        // A chest can continue to report its spawn rarity after a confirmed upgrade.
        MonsterRarity rarity = (confirmed & (StrongboxCurrency.Alchemy | StrongboxCurrency.Regal)) != 0 ? MonsterRarity.Rare : facts.Rarity;
        StrongboxCurrency wisdom = facts.Identified == null && !identifiedByUs ? StrongboxCurrency.Wisdom : StrongboxCurrency.None;
        return wisdom | (rarity switch
        {
            MonsterRarity.White => StrongboxCurrency.Alchemy | StrongboxCurrency.CrypticKey,
            MonsterRarity.Magic => StrongboxCurrency.Regal | StrongboxCurrency.CrypticKey,
            MonsterRarity.Rare => StrongboxCurrency.CrypticKey | (facts.Modifiers switch
            {
                >= ModifierTarget => StrongboxCurrency.Vaal,
                > 0 => StrongboxCurrency.Exalted,
                _ => StrongboxCurrency.None
            }),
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
        bool? identified = LabelElementSearch.GetElementByString(root, "Unidentified") is { IsVisible: true } ? false
            : DynamicAccess.TryReadBool(mods, static m => m.Identified, out bool id) ? id : null;
        bool corrupted = LabelElementSearch.GetElementByString(root, "Corrupted") is { IsVisible: true }
            || (DynamicAccess.TryGetComponent(item, out Base? itemBase)
                && DynamicAccess.TryReadBool(itemBase, static b => b.isCorrupted, out bool corrupt) && corrupt);
        int? modifiers = DynamicAccess.TryReadInt(magic, static m => m.ExplicitModData.Count, out int count)
            || DynamicAccess.TryReadInt(mods, static m => m.ExplicitMods.Count, out count) ? count : null;
        return new(rarity, identified, corrupted, modifiers);
    }
}
