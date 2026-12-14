namespace ClickIt.Features.Skills;

internal sealed class ContingencyPlanAutomationService(ClickItSettings settings, GameController gameController, InputHandler inputHandler)
{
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
        if (!settings.ContingencyPlanEnabled.Value)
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
            NearbyMonsterRestrictionSettings rules = BuildMonsterRules(settings);
            if (!rules.HasEnabledRestrictions)
            { debug = debug with { Status = "No monster conditions enabled" }; return; }

            object? skillBar = gameController.IngameState?.IngameUi?.SkillBar;
            if (!SkillBarBindingResolver.TryFindReadySkillBinding(skillBar, "contingency_plan", out SkillBinding binding, out string diagnostic, _skillBindings.Resolve))
            { debug = debug with { Status = "Skill binding unavailable", SkillBinding = diagnostic }; return; }
            debug = debug with { SkillBinding = diagnostic };
            if (!SkillBarBindingResolver.TryResolveSkillRuntimeState(binding.Entry, out bool isUsing, out bool? allowed, out bool? usable))
            { debug = debug with { Status = "Skill state unavailable" }; return; }
            debug = debug with { SkillRuntimeState = $"using={isUsing} allowed={allowed} usable={usable}" };
            if (isUsing || allowed == false || usable != true || Keyboard.IsKeyDown(binding.BoundKey & Keys.KeyCode))
            { debug = debug with { Status = "Skill is not ready or its key is held" }; return; }

            List<Entity>? entities = gameController.EntityListWrapper?.OnlyValidEntities;
            if (entities == null) { debug = debug with { Status = "Monster list unavailable" }; return; }
            NearbyMonsterCounts counts = LazyModeBlockerService.CountNearbyMonsters(entities, rules);
            debug = debug with { MonsterConditions = $"Magic={counts.Magic}/{rules.MagicThreshold} within {rules.MagicDistance}, Rare={counts.Rare}/{rules.RareThreshold} within {rules.RareDistance}, Unique={counts.Unique}/{rules.UniqueThreshold} within {rules.UniqueDistance}" };
            if (!VaalMoltenShellPolicy.AnyMonsterConditionMet(rules, counts))
            { debug = debug with { Status = "No monster condition met" }; return; }

            if (!IsPlayerBuffAbsent(gameController.Player))
            { debug = debug with { Status = "Buff active or unavailable", BuffState = "Active or unreadable" }; return; }
            debug = debug with { BuffState = "Absent" };

            bool cast = false;
            if (inputHandler.TryDispatchBackgroundInput(gameController, () =>
                {
                    if (AreaClassification.IsSafeArea(gameController) != false || !IsPlayerBuffAbsent(gameController.Player))
                        return;
                    Keyboard.KeyPressSkillBinding(binding.BoundKey, SkillBarBindingResolver.KeyTapDelayMs);
                    cast = true;
                }) && cast)
            {
                _lastCastAtMs = Environment.TickCount64;
                debug = debug with { Status = "Cast dispatched", LastAction = "Pressed Contingency Plan" };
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
        if (player == null || !player.IsValid || !DynamicAccess.TryGetComponent<Buffs>(player, out Buffs? buffs) || buffs == null)
            return false;
        List<Buff>? activeBuffs = buffs.BuffsList;
        return activeBuffs != null && IsBuffAbsent(activeBuffs.Select(static buff => buff?.Name));
    }

    internal static bool IsBuffAbsent(IEnumerable<string?> names)
    {
        foreach (string? name in names)
            if (string.IsNullOrWhiteSpace(name) || string.Equals(name, "contingency_plan", StringComparison.OrdinalIgnoreCase))
                return false;
        return true;
    }

    internal static NearbyMonsterRestrictionSettings BuildMonsterRules(ClickItSettings settings)
        => LazyModeBlockerService.BuildNearbyMonsterRestrictionSettings(
            0, 1,
            settings.ContingencyPlanMagicEnabled.Value ? SystemMath.Clamp(settings.ContingencyPlanMagicCount.Value, 1, 9) : 0, SystemMath.Clamp(settings.ContingencyPlanMagicDistance.Value, 1, 99),
            settings.ContingencyPlanRareEnabled.Value ? SystemMath.Clamp(settings.ContingencyPlanRareCount.Value, 1, 9) : 0, SystemMath.Clamp(settings.ContingencyPlanRareDistance.Value, 1, 99),
            settings.ContingencyPlanUniqueEnabled.Value ? SystemMath.Clamp(settings.ContingencyPlanUniqueCount.Value, 1, 9) : 0, SystemMath.Clamp(settings.ContingencyPlanUniqueDistance.Value, 1, 99));
}
