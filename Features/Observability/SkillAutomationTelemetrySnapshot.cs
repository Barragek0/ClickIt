namespace ClickIt.Features.Observability;

internal sealed record SkillAutomationTelemetrySnapshot(
    bool ServiceAvailable,
    bool CastOnMercenaries,
    bool CastOnAnimateGuardian,
    bool CastOnSpectres,
    bool AutomationAllowed,
    string Status,
    int MercenaryCount,
    int AnimateGuardianCount,
    int SpectreCount,
    int TargetsWithCastAttempts,
    long TargetEntityId,
    string TargetPath,
    LinkTargetBuffState TargetBuffState,
    int TargetCastAttempts,
    string SkillBinding,
    string SkillRuntimeState,
    string LastAction,
    string PositionCheck,
    Vector2 TargetClientPosition,
    Vector2 TargetScreenPosition,
    bool HasTargetPosition)
{
    public bool IsContingencyPlan { get; init; }
    public string MonsterConditions { get; init; } = string.Empty;
    public string BuffState { get; init; } = string.Empty;
    public string[] History { get; init; } = [];
    public CooldownSkillAutomationService.Diagnostic? CooldownSkills { get; init; }

    public static readonly SkillAutomationTelemetrySnapshot Empty = new(
        ServiceAvailable: false,
        CastOnMercenaries: false,
        CastOnAnimateGuardian: false,
        CastOnSpectres: false,
        AutomationAllowed: false,
        Status: "Service has not started",
        MercenaryCount: 0,
        AnimateGuardianCount: 0,
        SpectreCount: 0,
        TargetsWithCastAttempts: 0,
        TargetEntityId: 0,
        TargetPath: string.Empty,
        TargetBuffState: LinkTargetBuffState.Unknown,
        TargetCastAttempts: 0,
        SkillBinding: string.Empty,
        SkillRuntimeState: "unavailable",
        LastAction: string.Empty,
        PositionCheck: string.Empty,
        TargetClientPosition: default,
        TargetScreenPosition: default,
        HasTargetPosition: false);
}
