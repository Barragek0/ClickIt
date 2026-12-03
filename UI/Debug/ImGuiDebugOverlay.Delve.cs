using static ClickIt.Shared.Diagnostics.DebugUiPalette;

namespace ClickIt.UI.Debug;

internal sealed partial class ImGuiDebugOverlay
{
    private void RenderDelveSection()
    {
        if (!ImGui.CollapsingHeader("Delve", ImGuiTreeNodeFlags.DefaultOpen))
            return;

        DelveTelemetrySnapshot delve = (_lastSnapshot ?? DebugTelemetrySnapshot.Empty).Delve;
        if (!delve.ServiceAvailable)
        {
            DrawLiteralColored(CDim, "Delve overlay unavailable");
            return;
        }

        DrawLiteralColored(CInfo, $"Stage: {delve.Stage}");
        if (!delve.ChartVisible)
            return;

        DrawLiteralColored(delve.GoalCells > 0 ? CGreen : CWarn,
            $"Targets: matched={delve.GoalCells} viewportFiltered={delve.TargetsFilteredByViewport} routeSegments={delve.RouteSegments}");
        DrawLiteralColored(CInfo, $"Captured: chunks={delve.ChunksSeen} cells={delve.CellsCaptured} explored={delve.ExploredCells}");
        DrawLiteralColored(CDim, $"Options: {delve.RouteOptions}");
        DrawLiteralColored(CDim, $"Selected: {delve.Targets}");
        DrawLiteralColored(CDim,
            $"Route capture viewport: ({delve.Viewport.X:0},{delve.Viewport.Y:0}) {delve.Viewport.Width:0}x{delve.Viewport.Height:0}");
        DrawLiteralColored(CDim,
            $"Visible: ({delve.VisibleArea.X:0},{delve.VisibleArea.Y:0}) {delve.VisibleArea.Width:0}x{delve.VisibleArea.Height:0} scale={delve.ChartScale:0.###}");
        DrawLiteralColored(CDim,
            $"Age: {delve.AgeMs}ms moved={delve.Moved} captureDue={delve.CaptureDue} pannedSinceCapture={delve.PannedSinceCapture}");
        ImGui.PushTextWrapPos(0);
        DrawLiteralColored(CDim, $"Goals: {delve.GoalDetail}");
        DrawLiteralColored(CDim, $"Goal links: {delve.GoalLinks}");
        DrawLiteralColored(CDim, $"Starts: {delve.Starts} RouteCount: {delve.RouteCount}");
        DrawLiteralColored(CDim, $"Reachable: {delve.Reachable} GoalEdges: {delve.GoalEdges}");
        ImGui.PopTextWrapPos();
    }

    private void AppendDelve(System.Text.StringBuilder sb)
    {
        DelveTelemetrySnapshot delve = (_lastSnapshot ?? DebugTelemetrySnapshot.Empty).Delve;
        sb.AppendLine("--- Delve ---");
        sb.AppendLine($"  Service Available: {delve.ServiceAvailable}");
        if (!delve.ServiceAvailable)
        {
            sb.AppendLine();
            return;
        }

        sb.AppendLine($"  Stage: {delve.Stage}");
        sb.AppendLine($"  Notes: {delve.Notes}");
        sb.AppendLine($"  Chart Visible: {delve.ChartVisible}");
        if (!delve.ChartVisible)
        {
            sb.AppendLine();
            return;
        }

        sb.AppendLine($"  Targets: {delve.Targets}");
        sb.AppendLine($"  Options: {delve.RouteOptions}");
        sb.AppendLine($"  Captured: chunks={delve.ChunksSeen} cells={delve.CellsCaptured} explored={delve.ExploredCells}");
        sb.AppendLine($"  Goal Cells: matched={delve.GoalCells} viewportFiltered={delve.TargetsFilteredByViewport} routeSegments={delve.RouteSegments}");
        sb.AppendLine($"  Goals: {delve.GoalDetail}");
        sb.AppendLine($"  Goal Links: {delve.GoalLinks}");
        sb.AppendLine($"  Starts: {delve.Starts} RouteCount: {delve.RouteCount}");
        sb.AppendLine($"  Reachable: {delve.Reachable} GoalEdges: {delve.GoalEdges}");
        sb.AppendLine($"  Route Capture Viewport: ({delve.Viewport.X:F1},{delve.Viewport.Y:F1}) {delve.Viewport.Width:F1}x{delve.Viewport.Height:F1}");
        sb.AppendLine($"  Visible Area: ({delve.VisibleArea.X:F1},{delve.VisibleArea.Y:F1}) {delve.VisibleArea.Width:F1}x{delve.VisibleArea.Height:F1}");
        sb.AppendLine($"  Chart Scale: {delve.ChartScale:F3}");
        sb.AppendLine($"  Capture Age: {delve.AgeMs}ms capturedAt={delve.CapturedAtMs}");
        sb.AppendLine($"  Moved: {delve.Moved} CaptureDue: {delve.CaptureDue} PannedSinceCapture: {delve.PannedSinceCapture}");
        sb.AppendLine();
    }
}
