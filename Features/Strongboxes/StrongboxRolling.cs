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
    private const StrongboxCurrency Upgrades = StrongboxCurrency.Regal | StrongboxCurrency.Alchemy;

    internal static readonly Currency[] Currencies =
    [
        new(StrongboxCurrency.Wisdom, LabelActionButtons.ScrollOfWisdom, "/Currency/CurrencyIdentification", "Identify the strongbox before applying other currency."),
        new(StrongboxCurrency.Regal, "Regal Orb", "/Currency/CurrencyUpgradeMagicToRare", "Upgrade an identified magic strongbox to rare. Used before an Orb of Alchemy when available."),
        new(StrongboxCurrency.Alchemy, LabelActionButtons.OrbOfAlchemy, "/Currency/CurrencyUpgradeToRare", "Upgrade an identified normal or magic strongbox to rare when the game offers the button."),
        new(StrongboxCurrency.Exalted, "Exalted Orb", "/Currency/CurrencyAddModToRare", "Add modifiers to a rare strongbox while the game offers the button."),
        new(StrongboxCurrency.Vaal, LabelActionButtons.VaalOrb, "/Currency/CurrencyCorrupt", "Corrupt the strongbox after applying the other orbs."),
        new(StrongboxCurrency.CrypticKey, "Cryptic Key", "/Currency/StrongboxKey", "Open the strongbox with a key so it can be opened again. This is the final action.")
    ];

    private readonly record struct BoxState(StrongboxCurrency Used, StrongboxCurrency Pending, int StockBefore, int? ModsBefore, long WaitUntil);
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
            || !DynamicAccess.TryReadString(item, DynamicAccessProfiles.Path, out string path)
            || !TryReadRarity(item, out MonsterRarity rarity))
            return false;

        string name = DynamicAccess.TryReadString(item, DynamicAccessProfiles.RenderName, out string renderName) ? renderName : string.Empty;
        string? typeId = ResolveType(path, name);
        if (typeId == null || !IsUnopened(item) || item.Address == 0)
            return false;
        StrongboxCurrency configured = settings.GetStrongboxCurrencies(typeId);
        if (configured == StrongboxCurrency.None || LabelActionButtons.ReadVisibleLabelRoot(label) is not Element root)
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

        bool unidentified = LabelElementSearch.ElementContainsAnyStrings(root, ["Unidentified"]);
        bool corrupted = LabelElementSearch.ElementContainsAnyStrings(root, ["Corrupted"]);
        StrongboxCurrency allowed = EligibleCurrencies(rarity, unidentified, corrupted) & configured & ~state.Used;
        if (allowed == StrongboxCurrency.None && state.Pending == StrongboxCurrency.None)
            return false;

        Span<int> stock = stackalloc int[Currencies.Length];
        ReadCurrencyStock(gameController, stock);
        int? modifiers = ((allowed | state.Pending) & (StrongboxCurrency.Exalted | Upgrades)) != 0
            && DynamicAccess.TryGetComponent(item, out Mods? mods)
            && DynamicAccess.TryReadInt(mods, static component => component.ExplicitMods.Count, out int count) ? count : null;

        if (state.Pending != StrongboxCurrency.None)
        {
            int pendingIndex = Array.FindIndex(Currencies, entry => entry.Kind == state.Pending);
            int currentStock = stock[pendingIndex];
            bool confirmed = state.Pending switch
            {
                StrongboxCurrency.Wisdom => !unidentified,
                StrongboxCurrency.Regal or StrongboxCurrency.Alchemy or StrongboxCurrency.Exalted
                    => HasModifierProgress(state.ModsBefore, modifiers, state.StockBefore, currentStock),
                StrongboxCurrency.Vaal => corrupted,
                _ => false
            };
            if (!confirmed && now < state.WaitUntil)
                return true;
            interaction.LogLabelAction(() => $"[Strongbox] {typeId} #{item.Id}: {Currencies[pendingIndex].Name} {(confirmed ? "confirmed" : "unconfirmed")}; explicit mods {state.ModsBefore?.ToString() ?? "?"} -> {modifiers?.ToString() ?? "?"}, stock {state.StockBefore} -> {currentStock}.");
            StrongboxCurrency finished = confirmed ? StrongboxCurrency.None : state.Pending;
            if (confirmed && (state.Pending & (Upgrades | StrongboxCurrency.Exalted)) != 0)
                finished = Upgrades;
            allowed &= ~finished;
            state = state with { Used = state.Used | finished, Pending = StrongboxCurrency.None };
            _boxes[identity] = state;
        }

        Currency? missing = null;
        NumericsVector2? playerPosition = HarvestEncounterUpgrade.ReadPlayerGridPos(gameController);
        for (int i = 0; i < Currencies.Length; i++)
        {
            Currency currency = Currencies[i];
            if ((allowed & currency.Kind) == 0)
                continue;
            if (stock[i] == 0)
            {
                if (currency.Kind != StrongboxCurrency.Regal || rarity == MonsterRarity.Magic)
                    missing ??= currency;
                if (currency.Kind != StrongboxCurrency.Exalted)
                    continue;
            }

            var result = interaction.TryClickLabelAction(label, windowTopLeft, currency.Name,
                alternateRowIndex: LabelActionButtons.CountButtons(root, 2) > 0 ? 2 : null,
                allowWhenHotkeyInactive: allowWhenHotkeyInactive,
                canStillClick: () => EntityEventHub.Instance.AreaRevision == area
                    && HarvestEncounterUpgrade.IsPlayerStillAt(HarvestEncounterUpgrade.ReadPlayerGridPos(gameController), playerPosition)
                    && (settings.GetStrongboxCurrencies(typeId) & currency.Kind) != 0 && IsUnopened(item)
                    && TryReadRarity(item, out _)
                    && interaction.IsTrackedLabelStillEligible(label, MechanicIds.Strongboxes, allLabels: null));
            if (result == ClickLabelInteractionService.LabelActionResult.Clicked)
            {
                bool exalt = currency.Kind == StrongboxCurrency.Exalted;
                _boxes[identity] = new(state.Used | (exalt ? StrongboxCurrency.None : currency.Kind),
                    currency.Kind, stock[i], modifiers, Environment.TickCount64 + 750);
                return true;
            }
            if (result == ClickLabelInteractionService.LabelActionResult.Blocked)
            {
                needsApproach = true;
                return true;
            }
            if (result == ClickLabelInteractionService.LabelActionResult.Rejected)
                return true;
        }

        if (missing is { } unavailable)
            Volatile.Write(ref _warning, new Warning(typeId, unavailable.Kind, $"Strongbox needs {unavailable.Name}", area, now + 3_000));
        // Remember the end of rolling to avoid crafting again on a reopened box.
        _boxes[identity] = state with { Used = StrongboxCurrency.All, WaitUntil = 0 };
        return false;
    }

    private void ReadCurrencyStock(GameController gameController, Span<int> stock)
    {
        if (!inventory.TryReadCurrentInventoryItems(gameController, out var items))
        {
            stock.Fill(-1);
            return;
        }

        stock.Clear();
        foreach (Entity currencyItem in items)
        {
            if (!DynamicAccess.TryReadString(currencyItem, DynamicAccessProfiles.Path, out string path))
            {
                stock.Fill(-1);
                return;
            }

            for (int i = 0; i < Currencies.Length; i++)
            {
                if (!path.EndsWith(Currencies[i].Path, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (stock[i] >= 0)
                    stock[i] = DynamicAccess.TryGetComponent(currencyItem, out StackComponent? stack)
                        && DynamicAccess.TryReadInt(stack, static component => component.Size, out int count) && count > 0 ? stock[i] + count : -1;
                break;
            }
        }
    }

    internal static bool HasModifierProgress(int? modsBefore, int? modsAfter, int stockBefore, int stockAfter)
        => modsAfter > modsBefore || (stockBefore > 0 && stockAfter >= 0 && stockAfter < stockBefore);

    internal static StrongboxCurrency EligibleCurrencies(MonsterRarity rarity, bool unidentified, bool corrupted)
    {
        if (rarity is not (MonsterRarity.White or MonsterRarity.Magic or MonsterRarity.Rare))
            return StrongboxCurrency.None;
        if (unidentified)
            return StrongboxCurrency.Wisdom;
        if (corrupted)
            return StrongboxCurrency.CrypticKey;
        // The chest can report its original rarity after upgrading. The game only offers each icon while it applies.
        return Upgrades | StrongboxCurrency.Exalted | StrongboxCurrency.Vaal | StrongboxCurrency.CrypticKey;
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

    private static bool TryReadRarity(Entity item, out MonsterRarity rarity)
    {
        rarity = MonsterRarity.Error;
        if (!DynamicAccess.TryGetDynamicValue(item, DynamicAccessProfiles.Rarity, out object? raw))
            return false;

        rarity = raw switch { MonsterRarity value => value, int value => (MonsterRarity)value, _ => MonsterRarity.Error };
        return rarity is MonsterRarity.White or MonsterRarity.Magic or MonsterRarity.Rare;
    }
}
