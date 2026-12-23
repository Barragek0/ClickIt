namespace ClickIt.Features.Skills;

internal sealed class ContingencyPlanAutomationService(ClickItSettings settings, GameController gameController, InputHandler inputHandler,
    bool whispers = false)
{
    internal const string WhispersSkill = "whispers_of_the_damned";
    private const string ContingencySkill = "contingency_plan";
    private const string WhispersBuff = "shadow_dark_whispers";
    private long _lastCastAtMs;
    private const int CastRetryDelayMs = 500;
    private const int FocusDiagnosticHoldMs = 5000;
    private long _lastFocusedDebugAtMs;
    private SkillAutomationTelemetrySnapshot? _lastFocusedDebug;
    private readonly PoE2SkillBindingConfig _skillBindings = new(gameController);
    private static readonly SkillAutomationTelemetrySnapshot DisabledSnapshot = SkillAutomationTelemetrySnapshot.Empty with
    {
        ServiceAvailable = true,
        IsContingencyPlan = true,
        Status = "Disabled"
    };
    private SkillAutomationTelemetrySnapshot _debugSnapshot = SkillAutomationTelemetrySnapshot.Empty with
    {
        ServiceAvailable = true,
        IsContingencyPlan = true,
        Status = "Waiting for first check"
    };

    internal SkillAutomationTelemetrySnapshot GetDebugSnapshot() => Volatile.Read(ref _debugSnapshot);

    internal void Update()
    {
        if (!(whispers ? settings.WhispersOfTheDamned.Enabled.Value : settings.ContingencyPlanEnabled.Value))
        {
            _lastFocusedDebug = null;
            _lastFocusedDebugAtMs = 0;
            Volatile.Write(ref _debugSnapshot, DisabledSnapshot);
            return;
        }
        SkillAutomationTelemetrySnapshot debug = SkillAutomationTelemetrySnapshot.Empty with
        {
            ServiceAvailable = true,
            IsContingencyPlan = true,
            Status = "Checking"
        };
        try
        {
            bool? safe = AreaClassification.IsSafeArea(gameController);
            if (safe != false) { debug = debug with { Status = safe == true ? "Paused in safe area" : "Area unavailable" }; return; }
            if (!inputHandler.CanPerformBackgroundAutomation(gameController) || Mouse.DisableNativeInput)
            {
                long now = Environment.TickCount64;
                if (!Mouse.DisableNativeInput && _lastFocusedDebug != null
                    && ShouldRetainFocusedDiagnostic(InputHandler.IsPOEActive(gameController), _lastFocusedDebugAtMs, now))
                    debug = _lastFocusedDebug with { AutomationAllowed = false, Status = $"Before focus loss: {_lastFocusedDebug.Status}" };
                else
                    debug = debug with { Status = "Input safety gate blocked" };
                return;
            }
            debug = debug with { AutomationAllowed = true };
            if (_lastCastAtMs != 0 && Environment.TickCount64 - _lastCastAtMs < CastRetryDelayMs)
            { debug = debug with { Status = "Waiting after cast" }; return; }
            NearbyMonsterRestrictionSettings rules = BuildMonsterRules(settings, whispers);
            if (!rules.HasEnabledRestrictions)
            { debug = debug with { Status = "No monster conditions enabled" }; return; }

            object? skillBar = gameController.IngameState?.IngameUi?.SkillBar;
            if (!SkillBarBindingResolver.TryFindReadySkillBinding(skillBar, whispers ? WhispersSkill : ContingencySkill,
                out SkillBinding binding, out string diagnostic, _skillBindings.Resolve))
            { debug = debug with { Status = "Skill binding unavailable", SkillBinding = diagnostic }; return; }
            debug = debug with { SkillBinding = diagnostic };
            if (!SkillBarBindingResolver.TryResolveSkillRuntimeState(binding.Entry, out bool isUsing, out bool? allowed, out bool? usable))
            { debug = debug with { Status = "Skill state unavailable" }; return; }
            debug = debug with { SkillRuntimeState = $"using={isUsing} allowed={allowed} usable={usable}" };
            if (isUsing || allowed == false || usable != true || Keyboard.IsKeyDown(binding.BoundKey & Keys.KeyCode))
            { debug = debug with { Status = "Skill is not ready or its key is held" }; return; }

            List<Entity>? entities = gameController.EntityListWrapper?.OnlyValidEntities;
            if (entities == null) { debug = debug with { Status = "Monster list unavailable" }; return; }
            NearbyMonsterCounts counts = LazyModeBlockerService.CountNearbyMonsters(entities, rules,
                whispers && settings.WhispersOfTheDamned.OnlyUnaffectedMonsters.Value ? IsMonsterUnaffected : null);
            debug = debug with { MonsterConditions = $"Magic={counts.Magic}/{rules.MagicThreshold} within {rules.MagicDistance}, Rare={counts.Rare}/{rules.RareThreshold} within {rules.RareDistance}, Unique={counts.Unique}/{rules.UniqueThreshold} within {rules.UniqueDistance}" };
            if (!VaalMoltenShellPolicy.AnyMonsterConditionMet(rules, counts))
            { debug = debug with { Status = "No monster condition met" }; return; }

            if (!whispers && !IsPlayerBuffAbsent(gameController.Player))
            { debug = debug with { Status = "Buff active or unavailable", BuffState = "Active or unreadable" }; return; }
            if (!whispers)
                debug = debug with { BuffState = "Absent" };

            bool cast = false;
            if (inputHandler.TryDispatchBackgroundInput(gameController, () =>
                {
                    if (AreaClassification.IsSafeArea(gameController) != false || !whispers && !IsPlayerBuffAbsent(gameController.Player))
                        return;
                    Keyboard.KeyPressSkillBinding(binding.BoundKey, SkillBarBindingResolver.KeyTapDelayMs);
                    cast = true;
                }) && cast)
            {
                _lastCastAtMs = Environment.TickCount64;
                debug = debug with { Status = "Cast dispatched", LastAction = whispers ? "Pressed Whispers of the Damned" : "Pressed Contingency Plan" };
            }
            else
                debug = debug with { Status = "Dispatch blocked" };
        }
        catch
        {
            debug = debug with { Status = "Skill, buff or monster state unreadable" };
        }
        finally
        {
            if (debug.AutomationAllowed)
            {
                _lastFocusedDebug = debug;
                _lastFocusedDebugAtMs = Environment.TickCount64;
            }
            Volatile.Write(ref _debugSnapshot, debug);
        }
    }

    internal static bool ShouldRetainFocusedDiagnostic(bool gameFocused, long lastFocusedAtMs, long nowMs)
        => !gameFocused && lastFocusedAtMs > 0 && nowMs >= lastFocusedAtMs && nowMs - lastFocusedAtMs <= FocusDiagnosticHoldMs;

    private static bool IsPlayerBuffAbsent(Entity? player)
    {
        if (player == null || !player.IsValid || !DynamicAccess.TryGetComponent(player, out Buffs? buffs) || buffs == null)
            return false;
        List<Buff>? activeBuffs = buffs.BuffsList;
        return activeBuffs != null && IsBuffAbsent(activeBuffs.Select(static buff => buff?.Name));
    }

    private static bool IsMonsterUnaffected(Entity monster)
    {
        try
        {
            if (DynamicAccess.TryGetComponent(monster, out Buffs? buffs))
                return buffs.BuffsList is { } activeBuffs && activeBuffs.AsValueEnumerable().All(static buff => IsOtherBuff(buff?.Name, WhispersBuff));
            return DynamicAccess.TryHasComponent<Buffs>(monster, out bool hasBuffs) && !hasBuffs;
        }
        catch { return false; }
    }

    internal static bool IsBuffAbsent(IEnumerable<string?> names, bool whispers = false)
    {
        string skillBuff = whispers ? WhispersBuff : ContingencySkill;
        foreach (string? name in names)
            if (!IsOtherBuff(name, skillBuff))
                return false;
        return true;
    }

    private static bool IsOtherBuff(string? name, string skillBuff)
        => !string.IsNullOrWhiteSpace(name) && !string.Equals(name, skillBuff, StringComparison.OrdinalIgnoreCase);

    internal static NearbyMonsterRestrictionSettings BuildMonsterRules(ClickItSettings settings, bool whispers = false)
    {
        var (magic, rare, unique) = settings.GetMonsterSkillRules(whispers);
        static int Count(MonsterSkillRule rule) => rule.Enabled.Value ? SystemMath.Clamp(rule.Count.Value, 1, 9) : 0;
        return LazyModeBlockerService.BuildNearbyMonsterRestrictionSettings(0, 1,
            Count(magic), SystemMath.Clamp(magic.Distance.Value, 1, 99),
            Count(rare), SystemMath.Clamp(rare.Distance.Value, 1, 99),
            Count(unique), SystemMath.Clamp(unique.Distance.Value, 1, 99));
    }
}
