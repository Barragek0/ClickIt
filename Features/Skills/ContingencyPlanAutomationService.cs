namespace ClickIt.Features.Skills;

internal sealed class ContingencyPlanAutomationService(ClickItSettings settings, GameController gameController, InputHandler inputHandler,
    bool whispers = false)
{
    internal const string WhispersSkill = "whispers_of_the_damned";
    private const string ContingencySkill = "contingency_plan";
    private const string WhispersBuff = "shadow_dark_whispers";
    private long _lastCastAtMs;
    private double _whispersCastTimeMs;
    private const int CastRetryDelayMs = 500;
    private const int FocusDiagnosticHoldMs = 5000;
    private long _lastFocusedDebugAtMs;
    private SkillAutomationTelemetrySnapshot? _lastFocusedDebug;
    private readonly Queue<string> _history = new();
    private string _lastHistoryState = string.Empty;
    private long _lastHistoryAtMs;
    private long _lastBlockedMonsterScanMs;
    private string _blockedMonsterConditions = string.Empty;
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

    private bool IsEnabled => whispers ? settings.WhispersOfTheDamned.Enabled.Value : settings.ContingencyPlanEnabled.Value;

    internal void Update()
    {
        if (!IsEnabled)
        {
            _lastFocusedDebug = null;
            _lastFocusedDebugAtMs = 0;
            Volatile.Write(ref _debugSnapshot, DisabledSnapshot);
            return;
        }
        Func<Entity, bool>? include = GetMonsterFilter(settings, whispers);
        SkillAutomationTelemetrySnapshot debug = SkillAutomationTelemetrySnapshot.Empty with
        {
            ServiceAvailable = true,
            IsContingencyPlan = true,
            Status = "Checking",
            LastAction = GetDebugSnapshot().LastAction,
            BuffState = whispers ? include == null ? "Filter off" : "Only verified unaffected monsters" : string.Empty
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
            if (!whispers && _lastCastAtMs != 0 && Environment.TickCount64 - _lastCastAtMs < CastRetryDelayMs)
            { debug = debug with { Status = "Waiting after cast" }; return; }
            NearbyMonsterRestrictionSettings rules = BuildMonsterRules(settings, whispers);
            if (!rules.HasEnabledRestrictions)
            { debug = debug with { Status = "No monster conditions enabled" }; return; }

            object? skillBar = gameController.IngameState?.IngameUi?.SkillBar;
            if (!SkillBarBindingResolver.TryFindReadySkillBinding(skillBar, whispers ? WhispersSkill : ContingencySkill,
                out SkillBinding binding, out string diagnostic, whispers ? ResolveWhispersBinding : _skillBindings.Resolve))
            { debug = debug with { Status = "Skill binding unavailable", SkillBinding = diagnostic }; return; }
            debug = debug with { SkillBinding = diagnostic };
            if (!SkillBarBindingResolver.TryResolveSkillRuntimeState(binding.Entry, out bool isUsing, out bool? allowed, out bool? usable))
            { debug = debug with { Status = "Skill state unavailable" }; return; }
            debug = debug with { SkillRuntimeState = $"using={isUsing} allowed={allowed} usable={usable}" };
            if (whispers && DynamicAccess.TryGetDynamicValue(binding.Entry, static entry => entry.Skill, out object? skill)
                && DynamicAccess.TryReadInt(skill, static value => value.SkillUseStage, out int stage))
                debug = debug with { SkillRuntimeState = $"{debug.SkillRuntimeState} stage={stage}" };
            if (whispers && DynamicAccess.TryGetComponent(gameController.Player, out Actor? actor)
                && DynamicAccess.TryGetDynamicValue(actor, static value => value.Action, out object? action))
                debug = debug with { SkillRuntimeState = $"{debug.SkillRuntimeState} playerAction={action}" };
            double castTimeMs = 0;
            if (whispers)
            {
                if (!DynamicAccess.TryGetDynamicValue(binding.Entry, static entry => entry.Skill.CastTime, out object? rawCastTime)
                    || rawCastTime is not TimeSpan castTime || castTime.TotalMilliseconds < 0 || castTime.TotalMilliseconds > int.MaxValue)
                { debug = debug with { Status = "Skill cast time unavailable" }; return; }
                castTimeMs = castTime.TotalMilliseconds;
                if (!DynamicAccess.TryGetComponent(gameController.Player, out Actor? playerActor)
                    || !DynamicAccess.TryReadInt(playerActor, static value => value.Action, out int actionFlags))
                { debug = debug with { Status = "Player action unavailable" }; return; }
                bool usingAbility = (actionFlags & (int)ActionFlags.UsingAbility) != 0;
                string? activeSkill = null;
                if (usingAbility && DynamicAccess.TryReadString(playerActor, static value => value.CurrentAction.Skill.InternalName, out string name))
                    activeSkill = name;
                long elapsed = _lastCastAtMs == 0 ? long.MaxValue : Environment.TickCount64 - _lastCastAtMs;
                if (WhispersCastPending(usingAbility, activeSkill, elapsed, _whispersCastTimeMs))
                { debug = debug with { Status = $"Waiting for Whispers cast (current={activeSkill ?? "unavailable"}, elapsed={elapsed} ms, cast={_whispersCastTimeMs:F0} ms)" }; return; }
            }
            if (RuntimeFlagsBlockCast(whispers, isUsing, allowed, usable))
            {
                if (whispers && Environment.TickCount64 - _lastBlockedMonsterScanMs >= 1000)
                {
                    _lastBlockedMonsterScanMs = Environment.TickCount64;
                    try
                    {
                        List<Entity>? blockedMonsters = gameController.EntityListWrapper?.OnlyValidEntities;
                        if (blockedMonsters != null)
                        {
                            NearbyMonsterCounts blockedCounts = LazyModeBlockerService.CountNearbyMonsters(blockedMonsters, rules, include);
                            _blockedMonsterConditions = $"Blocked scan: Magic={blockedCounts.Magic}/{rules.MagicThreshold} within {rules.MagicDistance}, Rare={blockedCounts.Rare}/{rules.RareThreshold} within {rules.RareDistance}, Unique={blockedCounts.Unique}/{rules.UniqueThreshold} within {rules.UniqueDistance}; {blockedMonsters.Count} entities";
                        }
                        else _blockedMonsterConditions = "Blocked scan: monster list unavailable";
                    }
                    catch (Exception ex) { _blockedMonsterConditions = $"Blocked scan failed: {ex.GetType().Name}: {ex.Message}"; }
                }
                debug = debug with { Status = "Skill runtime flags block the cast", MonsterConditions = whispers ? _blockedMonsterConditions : string.Empty }; return;
            }
            if (Keyboard.IsKeyDown(binding.BoundKey & Keys.KeyCode))
            { debug = debug with { Status = $"Skill key is already held: {binding.BoundKey & Keys.KeyCode}" }; return; }

            long start = Stopwatch.GetTimestamp();
            var entityList = gameController.EntityListWrapper;
            List<Entity>? entities = whispers && entityList?.ValidEntitiesByType is { } index
                && index.TryGetValue(EntityType.Monster, out List<Entity>? monsters) && monsters is { Count: > 0 }
                ? monsters : entityList?.OnlyValidEntities;
            if (entities == null) { debug = debug with { Status = "Monster list unavailable" }; return; }
            NearbyMonsterCounts counts = LazyModeBlockerService.CountNearbyMonsters(entities, rules, include);
            debug = debug with { MonsterConditions = $"Magic={counts.Magic}/{rules.MagicThreshold} within {rules.MagicDistance}, Rare={counts.Rare}/{rules.RareThreshold} within {rules.RareDistance}, Unique={counts.Unique}/{rules.UniqueThreshold} within {rules.UniqueDistance}. Scan: {entities.Count} entries in {Stopwatch.GetElapsedTime(start).TotalMilliseconds:F2} ms." };
            if (!VaalMoltenShellPolicy.AnyMonsterConditionMet(rules, counts))
            { debug = debug with { Status = "No monster condition met" }; return; }

            if (!whispers && !IsPlayerBuffAbsent(gameController.Player))
            { debug = debug with { Status = "Buff active or unavailable", BuffState = "Active or unreadable" }; return; }
            if (!whispers)
                debug = debug with { BuffState = "Absent" };

            bool cast = false;
            if (inputHandler.TryDispatchBackgroundInput(gameController, () =>
                {
                    if (!IsEnabled || AreaClassification.IsSafeArea(gameController) != false
                        || !whispers && !IsPlayerBuffAbsent(gameController.Player))
                        return;
                    Keyboard.KeyPressSkillBinding(binding.BoundKey, SkillBarBindingResolver.KeyTapDelayMs);
                    cast = true;
                }) && cast)
            {
                _lastCastAtMs = Environment.TickCount64;
                if (whispers) _whispersCastTimeMs = castTimeMs;
                debug = debug with { Status = "Cast dispatched", LastAction = $"Pressed {binding.BoundKey} for {binding.InternalName}" };
            }
            else
                debug = debug with { Status = "Dispatch blocked" };
        }
        catch (Exception ex)
        {
            debug = debug with { Status = $"Skill, buff or monster state unreadable: {ex.GetType().Name}: {ex.Message}" };
        }
        finally
        {
            if (whispers)
            {
                long now = Environment.TickCount64;
                int scanDetails = debug.MonsterConditions.IndexOf(". Scan:", StringComparison.Ordinal);
                string conditions = scanDetails < 0 ? debug.MonsterConditions : debug.MonsterConditions[..scanDetails];
                string state = $"{debug.Status} | {debug.SkillRuntimeState} | {conditions} | {debug.BuffState}";
                if (state != _lastHistoryState || now - _lastHistoryAtMs >= 1000)
                {
                    _history.Enqueue($"{DateTime.Now:HH:mm:ss.fff} {state}");
                    if (_history.Count > 120) _history.Dequeue();
                    _lastHistoryState = state;
                    _lastHistoryAtMs = now;
                }
                debug = debug with { History = _history.ToArray() };
            }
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

    internal static bool RuntimeFlagsBlockCast(bool whispers, bool isUsing, bool? allowed, bool? usable)
        => (!whispers && isUsing) || allowed == false || usable != true;

    internal static bool WhispersCastPending(bool usingAbility, string? activeSkill, long elapsed, double castTimeMs)
        => (usingAbility && (string.IsNullOrWhiteSpace(activeSkill) || string.Equals(activeSkill, WhispersSkill, StringComparison.OrdinalIgnoreCase)))
            || elapsed < castTimeMs;

    internal static Func<Entity, bool>? GetMonsterFilter(ClickItSettings settings, bool whispers)
        => whispers && settings.WhispersOfTheDamned.OnlyUnaffectedMonsters.Value ? IsMonsterUnaffected : null;

    private (bool Success, Keys Key, string Detail) ResolveWhispersBinding(object entry, int index)
        => PoE2SkillBindingConfig.ResolveLive(gameController, entry, index, keyboardOnly: true);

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
