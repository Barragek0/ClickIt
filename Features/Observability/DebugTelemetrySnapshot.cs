namespace ClickIt.Features.Observability
{
    internal sealed record DebugTelemetrySnapshot(
        ClickTelemetrySnapshot Click,
        LabelTelemetrySnapshot Label,
        PathfindingTelemetrySnapshot Pathfinding,
        RenderingTelemetrySnapshot Rendering,
        StatusTelemetrySnapshot Status,
        ErrorTelemetrySnapshot Errors,
        InventoryTelemetrySnapshot Inventory,
        AltarTelemetrySnapshot Altar,
        HoveredItemMetadataTelemetrySnapshot HoveredItem,
        SkillAutomationTelemetrySnapshot SkillAutomation)
    {
        internal IReadOnlyList<string> CraftingTrail { get; init; } = [];
        internal string FlareDebug { get; init; } = "unavailable";
        internal SkillAutomationTelemetrySnapshot? WhispersAutomation { get; init; }
        internal DelveTelemetrySnapshot Delve { get; init; } = DelveTelemetrySnapshot.Empty;

        public static readonly DebugTelemetrySnapshot Empty = new(
            Click: ClickTelemetrySnapshot.Empty,
            Label: LabelTelemetrySnapshot.Empty,
            Pathfinding: PathfindingTelemetrySnapshot.Empty,
            Rendering: RenderingTelemetrySnapshot.Empty,
            Status: StatusTelemetrySnapshot.Empty,
            Errors: ErrorTelemetrySnapshot.Empty,
            Inventory: InventoryTelemetrySnapshot.Empty,
            Altar: AltarTelemetrySnapshot.Empty,
            HoveredItem: HoveredItemMetadataTelemetrySnapshot.Empty,
            SkillAutomation: SkillAutomationTelemetrySnapshot.Empty);
    }
}
