using static ClickIt.Shared.Diagnostics.DebugUiPalette;

namespace ClickIt.UI.Debug;

internal sealed partial class ImGuiDebugOverlay(
    ClickItSettings settings,
    PerformanceMonitor? performanceMonitor = null,
    BlightService? blight = null,
    IDebugTelemetrySource? telemetrySource = null,
    AreaService? areaService = null,
    Func<bool>? isInMapProvider = null,
    Func<string>? offscreenDiagnostics = null)
{
    private const string WindowTitle = "ClickIt Debug Info";
    private const float WindowMinWidth = 1240f;
    private const float WindowMinHeight = 400f;

    private static readonly Vector4 CLime = Vec4(Color.Lime);
    private static readonly Vector4 CGold = Vec4(Color.Gold);
    private static readonly Vector4 CLightBlue = Vec4(Color.LightBlue);
    private static readonly Vector4 CBuildAction = Vec4(HostColor.Rgba(0, 190, 0));     // deep green â€” plan BUILD
    private static readonly Vector4 CUpgradeAction = Vec4(HostColor.Rgba(255, 80, 80)); // red â€” plan UPGRADE
    private static readonly Vector4 CSpecialAction = Vec4(HostColor.Rgba(0, 200, 200)); // cyan â€” plan 3->4 SPECIALIZATION

    private readonly ClickItSettings _settings = settings;
    private readonly PerformanceMonitor? _performanceMonitor = performanceMonitor;
    private readonly BlightService? _blight = blight;
    private readonly IDebugTelemetrySource? _telemetrySource = telemetrySource;
    private readonly AreaService? _areaService = areaService;
    private readonly Func<bool>? _isInMapProvider = isInMapProvider;
    private readonly Func<string>? _offscreenDiagnostics = offscreenDiagnostics;
    private string? _lastBlockedUiReason;
    private DebugTelemetrySnapshot? _lastSnapshot;
    private PerformanceMetricsSnapshot _lastPerformance;
    private long _lastPerformanceSnapshotMs;
    private const long DebugSnapshotIntervalMs = 200;
    private float _leftColWidth;
    private int _blightChestDebugSelectedIndex;

    private enum DebugSection
    {
        Status,
        Performance,
        Errors,
        Clicking,
        Crafting,
        Labels,
        Pathfinding,
        SkillAutomation,
        Ultimatum,
        Altar,
        HoveredItem,
        Inventory,
        Blight,
        Delve,
        Expedition,
        Ritual
    }

    private readonly DebugSection[] _sectionOrder = new DebugSection[16];

    private int CollectEnabledSections()
    {
        int count = 0;
        if (_settings.DebugShowStatus.Value) _sectionOrder[count++] = DebugSection.Status;
        if (_settings.DebugShowPerformance.Value) _sectionOrder[count++] = DebugSection.Performance;
        if (_settings.DebugShowRecentErrors.Value) _sectionOrder[count++] = DebugSection.Errors;
        if (_settings.DebugShowClicking.Value) _sectionOrder[count++] = DebugSection.Clicking;
        if (_settings.DebugShowCrafting.Value) _sectionOrder[count++] = DebugSection.Crafting;
        if (_settings.DebugShowLabels.Value) _sectionOrder[count++] = DebugSection.Labels;
        if (_settings.DebugShowPathfinding.Value) _sectionOrder[count++] = DebugSection.Pathfinding;
        if (_settings.DebugShowSkillAutomation.Value) _sectionOrder[count++] = DebugSection.SkillAutomation;
        if (_settings.DebugShowUltimatum.Value) _sectionOrder[count++] = DebugSection.Ultimatum;
        if (_settings.DebugShowAltarDetection.Value || _settings.DebugShowAltarService.Value)
            _sectionOrder[count++] = DebugSection.Altar;
        if (_settings.DebugShowHoveredItemMetadata.Value) _sectionOrder[count++] = DebugSection.HoveredItem;
        if (_settings.DebugShowInventoryPickup.Value) _sectionOrder[count++] = DebugSection.Inventory;
        if (_settings.DebugShowBlight.Value) _sectionOrder[count++] = DebugSection.Blight;
        if (_settings.DebugShowDelve.Value) _sectionOrder[count++] = DebugSection.Delve;
        if (_settings.DebugShowExpedition.Value) _sectionOrder[count++] = DebugSection.Expedition;
        if (_settings.DebugShowRitual.Value) _sectionOrder[count++] = DebugSection.Ritual;
        return count;
    }

    private void RenderDebugSection(DebugSection section)
    {
        switch (section)
        {
            case DebugSection.Status: RenderStatusSection(); break;
            case DebugSection.Performance: RenderPerformanceSection(); break;
            case DebugSection.Errors: RenderErrorsSection(); break;
            case DebugSection.Clicking: RenderClickSection(); break;
            case DebugSection.Crafting: RenderCraftingSection(); break;
            case DebugSection.Labels: RenderLabelsSection(); break;
            case DebugSection.Pathfinding: RenderPathfindingSection(); break;
            case DebugSection.SkillAutomation: RenderSkillAutomationSection(); break;
            case DebugSection.Ultimatum: RenderUltimatumSection(); break;
            case DebugSection.Altar: RenderAltarSection(); break;
            case DebugSection.HoveredItem: RenderHoveredItemSection(); break;
            case DebugSection.Inventory: RenderInventorySection(); break;
            case DebugSection.Blight: RenderBlightSection(); break;
            case DebugSection.Delve: RenderDelveSection(); break;
            case DebugSection.Expedition: RenderMechanicSection("Expedition", _lastSnapshot?.Click.ExpeditionTrail); break;
            case DebugSection.Ritual: RenderMechanicSection("Ritual", _lastSnapshot?.Click.RitualTrail, _lastSnapshot?.Click.RitualPricing, _lastSnapshot?.Click.RitualDecisions); break;
        }
    }

    internal void Draw()
    {
        if (!_settings.DebugWindowVisible.Value)
            return;

        // The debug window must not stay open when debug mode is disabled; close it so toggling DebugMode off hides the overlay (re-enabling requires the explicit Show checkbox).
        if (!_settings.DebugMode.Value)
        {
            _settings.DebugWindowVisible.Value = false;
            _settings.TransientState.UiPersistence.MarkOverlayChange();
            return;
        }

        if (_telemetrySource != null)
            _lastSnapshot = _telemetrySource.GetSnapshot();
        if (_lastSnapshot == null)
            _lastSnapshot = DebugTelemetrySnapshot.Empty;
        _lastBlockedUiReason = _areaService?.BlockedUiReadFailure;

        // The performance snapshot recomputes every section's stats and allocates snapshot arrays/dictionaries on each call; rebuild it on a cadence instead of every frame (the underlying buffers change at 200ms anyway).
        long now = Environment.TickCount64;
        if (_settings.DebugShowPerformance.Value && _performanceMonitor != null && now - _lastPerformanceSnapshotMs >= DebugSnapshotIntervalMs)
        {
            _lastPerformance = _performanceMonitor.GetDebugSnapshot();
            _lastPerformanceSnapshotMs = now;
        }

        ImGui.SetNextWindowSizeConstraints(
            new NumericsVector2(WindowMinWidth, WindowMinHeight),
            new NumericsVector2(2000f, 2000f));

        bool visible = _settings.DebugWindowVisible.Value;
        bool drawContents = ImGui.Begin(WindowTitle, ref visible, ImGuiWindowFlags.NoCollapse);
        if (_settings.DebugWindowVisible.Value != visible)
        {
            _settings.DebugWindowVisible.Value = visible;
            _settings.TransientState.UiPersistence.MarkOverlayChange();
        }
        if (!drawContents)
        {
            ImGui.End();
            return;
        }
        float sidebarWidth = MathF.Max(140f, ImGui.CalcTextSize("Performance").X + ImGui.GetFrameHeight() + ImGui.GetStyle().ScrollbarSize + 20f);
        ImGui.BeginChild("DebugSidebar", new NumericsVector2(sidebarWidth, 0));
        DrawToolbar();
        ImGui.EndChild();
        ImGui.SameLine();
        ImGui.BeginChild("DebugColumns", new NumericsVector2(0, 0));

        int sectionCount = CollectEnabledSections();
        if (sectionCount == 0) { ImGui.EndChild(); ImGui.End(); return; }

        int split = Math.Min(4, sectionCount);
        bool hasRight = split < sectionCount;
        void DrawSections(int start, int end)
        {
            for (int i = start; i < end; i++)
            {
                if (i > start) SectionAccent();
                RenderDebugSection(_sectionOrder[i]);
            }
        }

        float availW = ImGui.GetContentRegionAvail().X;
        float spacing = ImGui.GetStyle().ItemSpacing.X;
        float colStartY = ImGui.GetCursorPosY();
        float availH = ImGui.GetContentRegionAvail().Y;

        if (!hasRight)
        {
            ImGui.BeginChild("LeftCol", new NumericsVector2(availW, 0));
            DrawSections(0, sectionCount);
            ImGui.EndChild();
            ImGui.EndChild();
            ImGui.End();
            return;
        }

        const float splitterW = 6f;
        const float minColW = 280f;
        if (_leftColWidth <= 0f)
            _leftColWidth = TryLoadSplitterWidth(out float savedWidth)
                ? savedWidth
                : (availW - spacing) * 0.6f;
        float leftW = Math.Clamp(_leftColWidth, minColW, availW - minColW - spacing * 2);

        ImGui.BeginChild("LeftCol", new NumericsVector2(leftW, 0));
        DrawSections(0, split);
        ImGui.EndChild();

        ImGui.SetCursorPos(new NumericsVector2(leftW + spacing, colStartY));
        NumericsVector2 splitterOrigin = ImGui.GetWindowPos() + ImGui.GetCursorPos();
        ImGui.InvisibleButton("##colSplitter", new NumericsVector2(splitterW, availH));
        if (ImGui.IsItemHovered())
            ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeEw);
        if (ImGui.IsItemActive())
        {
            float newLeftW = Math.Clamp(_leftColWidth + ImGui.GetIO().MouseDelta.X, minColW, availW - minColW - spacing * 2);
            if (SystemMath.Abs(newLeftW - _leftColWidth) >= 1f)
            {
                _leftColWidth = newLeftW;
                _settings.DebugWindowSplitterWidth.Value = _leftColWidth.ToString("F0");
                _settings.TransientState.UiPersistence.MarkOverlayChange(ImGuiP.GetActiveID());
            }
        }

        float splitterLineX = splitterOrigin.X + splitterW * 0.5f;
        ImGui.GetWindowDrawList().AddLine(
            new NumericsVector2(splitterLineX, splitterOrigin.Y),
            new NumericsVector2(splitterLineX, splitterOrigin.Y + availH),
            ImGui.GetColorU32(ImGuiCol.Separator));

        float rightX = leftW + spacing + splitterW + spacing;
        float rightW = availW - rightX;
        ImGui.SetCursorPos(new NumericsVector2(rightX, colStartY));
        ImGui.BeginChild("RightCol", new NumericsVector2(rightW, 0));
        DrawSections(split, sectionCount);
        ImGui.EndChild();

        ImGui.EndChild();
        ImGui.End();
    }

    private void DrawToolbar()
    {
        if (ImGui.Button("Copy All"))
            CopyAllToClipboard();
        ToolbarToggle("Status", _settings.DebugShowStatus);
        ToolbarToggle("Performance", _settings.DebugShowPerformance);
        ToolbarToggle("Errors", _settings.DebugShowRecentErrors);
        ToolbarToggle("Click", _settings.DebugShowClicking);
        ToolbarToggle("Crafting", _settings.DebugShowCrafting);
        ToolbarToggle("Labels", _settings.DebugShowLabels);
        ToolbarToggle("Pathfinding", _settings.DebugShowPathfinding);
        ToolbarToggle("Automation", _settings.DebugShowSkillAutomation);
        ToolbarToggle("Ultimatum", _settings.DebugShowUltimatum);
        ToolbarToggle("Hovered", _settings.DebugShowHoveredItemMetadata);
        ToolbarToggle("Inventory", _settings.DebugShowInventoryPickup);
        ToolbarToggle("Blight", _settings.DebugShowBlight);
        ToolbarToggle("Delve", _settings.DebugShowDelve);

        bool v = _settings.DebugShowAltarDetection.Value || _settings.DebugShowAltarService.Value;
        if (ImGui.Checkbox("Altar", ref v))
        {
            _settings.DebugShowAltarDetection.Value = v;
            _settings.DebugShowAltarService.Value = v;
            _settings.TransientState.UiPersistence.MarkOverlayChange();
        }
        ToolbarToggle("Expedition", _settings.DebugShowExpedition);
        ToolbarToggle("Ritual", _settings.DebugShowRitual);
    }

    private void ToolbarToggle(string label, ToggleNode node)
    {
        bool v = node.Value;
        if (ImGui.Checkbox(label, ref v))
        {
            node.Value = v;
            _settings.TransientState.UiPersistence.MarkOverlayChange();
        }
    }

    private static void RenderMechanicSection(string title, IReadOnlyList<string>? trail, IReadOnlyList<string>? pricing = null, IReadOnlyList<string>? decisions = null)
    {
        if (!ImGui.CollapsingHeader(title, ImGuiTreeNodeFlags.DefaultOpen)) return;
        if (pricing is { Count: > 0 })
        {
            DrawLiteralColored(CHeader, "Pricing:");
            foreach (string line in pricing) DrawLiteralWrapped(line);
        }
        if (decisions is { Count: > 0 }) RenderTrail("Decisions", decisions);
        if (trail is not { Count: > 0 } && decisions is not { Count: > 0 }) DrawLiteralColored(CMuted, "No diagnostic events yet");
        else if (trail != null) RenderTrail("Recent events", trail);
    }

    private static void DataRows(ReadOnlySpan<(string Label, string Value, Vector4 Color)> items)
    {
        for (int i = 0; i < items.Length; i++)
        {
            (string Label, string Value, Vector4 Color) it = items[i];
            DrawLiteralColored(it.Color, $"{it.Label}: {it.Value}");
        }
    }

    private static void InlineRow(params (string Label, string Value, Vector4 Color)[] items)
    {
        if (items.Length == 0) return;
        for (int i = 0; i < items.Length; i++)
        {
            if (i > 0)
            {
                ImGui.SameLine();
                DrawLiteralColored(CDim, " | ");
                ImGui.SameLine();
            }
            DrawLiteralColored(items[i].Color, $"{items[i].Label}: {items[i].Value}");
        }
    }

    private static void DrawLiteralColored(Vector4 color, string text)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, color);
        ImGui.TextUnformatted(text);
        ImGui.PopStyleColor();
    }

    private static void DrawLiteralWrapped(string text)
    {
        ImGui.PushTextWrapPos(0);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
    }

    private static readonly char[] SanitizeNeedles = ['\u2190', '\u2191', '\u2192', '\u2193', '\u2713', '\u2717', '\u25CF', '\u25B6', '\u25C0', '\u2665', '\u2605'];

    private static void RenderTrail(string label, IReadOnlyList<string> trail, int maxRows = 20)
    {
        if (trail.Count == 0) return;

        ImGui.Spacing();
        DrawLiteralColored(CHeader, $"{label} ({trail.Count}):");
        int start = Math.Max(0, trail.Count - maxRows);

        for (int i = start; i < trail.Count; i++)
        {
            string s = trail[i];
            ImGui.PushTextWrapPos(0);
            ImGui.TextUnformatted(s.AsSpan().IndexOfAny(SanitizeNeedles) < 0 ? s : SanitizeText(s));
            ImGui.PopTextWrapPos();
        }
    }

    internal static string SanitizeText(string text)
    {
        // Bound the stackalloc buffer and fall back to the heap for very long strings.
        const int MaxStackChars = 4096;
        char[]? heap = null;
        Span<char> buffer = text.Length <= MaxStackChars
            ? stackalloc char[text.Length]
            : (heap = new char[text.Length]);
        int written = 0;
        bool changed = false;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            char replacement = c switch
            {
                '\u2190' => '<',
                '\u2191' => '^',
                '\u2192' => '>',
                '\u2193' => 'v',
                '\u2713' => '+',
                '\u2717' => 'x',
                '\u25CF' => '*',
                '\u25B6' => '>',
                '\u25C0' => '<',
                '\u2665' => 'H',
                '\u2605' => '*',
                _ => c
            };
            buffer[written++] = replacement;
            if (replacement != c)
                changed = true;
        }

        return changed ? new string(buffer[..written]) : text;
    }

    private void RenderStatusSection()
    {
        if (!ImGui.CollapsingHeader("Status", ImGuiTreeNodeFlags.DefaultOpen))
            return;

        DebugTelemetrySnapshot snap = _lastSnapshot ?? DebugTelemetrySnapshot.Empty;
        StatusTelemetrySnapshot s = snap.Status;

        ImGui.Spacing();
        InlineRow(
            ("Game Controller", BoolStr(s.GameControllerAvailable), BoolColor(s.GameControllerAvailable)),
            ("In Game", BoolStr(s.InGame), BoolColor(s.InGame)),
            ("Entity List", BoolStr(s.EntityListValid), BoolColor(s.EntityListValid))
        );
        InlineRow(
            ("Player Valid", BoolStr(s.PlayerValid), BoolColor(s.PlayerValid)),
            ("Area", !string.IsNullOrEmpty(s.CurrentAreaName) && s.CurrentAreaName != "Unknown" ? s.CurrentAreaName : "--", CInfo),
            ("Visible Labels", s.VisibleItemsAvailable ? s.VisibleItemCount.ToString() : "N/A", CWhite)
        );
        if (s.PlayerPositionAvailable)
            InlineRow(
                ("Cached Labels", s.CachedLabelsAvailable ? s.CachedLabelCount.ToString() : "N/A", s.CachedLabelsAvailable ? CWhite : CMuted),
                ("Player Pos", $"({s.PlayerPositionX:F1}, {s.PlayerPositionY:F1})", CWhite)
            );
        else
            DrawLiteralColored(s.CachedLabelsAvailable ? CWhite : CMuted,
                $"Cached Labels: {(s.CachedLabelsAvailable ? s.CachedLabelCount.ToString() : "N/A")}");
        if (_lastBlockedUiReason is string blockedUiReason)
            DrawLiteralColored(CGold, $"Clicking paused: {blockedUiReason}");
    }

    private void RenderPerformanceSection()
    {
        if (!ImGui.CollapsingHeader("Performance", ImGuiTreeNodeFlags.DefaultOpen))
            return;

        PerformanceMetricsSnapshot perf = _lastPerformance;

        // Two independent columns: summary lines pinned to a fixed X, fixed-fit tables adjacent (Col1 = render/coroutine/DLR, Col2 = process/GC).
        const float summaryColX = 370f;

        ImGui.Spacing();
        if (perf.Fps.Max > 0)
        {
            double fps = perf.Fps.Current;
            Vector4 fpsCol = fps >= 144f ? CGreen : fps >= 60f ? CWarn : CError;
            DrawLiteralColored(fpsCol, $"FPS: {fps:F1} (avg: {perf.Fps.Average:F1}, max: {perf.Fps.Max:F1})");
        }
        else
        {
            DrawLiteralColored(CMuted, "FPS: --");
        }
        ImGui.SameLine(summaryColX);
        MemoryMetricsSnapshot mem = perf.Memory;
        DrawLiteralColored(SizeColor(mem.ProcessWorkingSetMb), $"Memory: {FormatMemoryMb(mem.ProcessWorkingSetMb)}");
        ImGui.SameLine();
        DrawLiteralColored(SizeColor(mem.ManagedHeapMb), $"  Managed: {FormatMemoryMb(mem.ManagedHeapMb)}");
        ImGui.SameLine();
        DrawLiteralColored(FragmentationColor(mem.FragmentedMb), $"  Frag: {FormatMemoryMb(mem.FragmentedMb)}");

        ImGui.Spacing();
        bool renderInGame = _settings.RenderPerformanceInGame.Value;
        if (ImGui.Checkbox("Render In-Game", ref renderInGame))
        {
            _settings.RenderPerformanceInGame.Value = renderInGame;
            _settings.TransientState.UiPersistence.MarkOverlayChange();
        }
        ImGui.SameLine();
        bool onlyInMap = _settings.OnlyShowPerformanceInGameWhileInMap.Value;
        if (ImGui.Checkbox("Only in Map", ref onlyInMap))
        {
            _settings.OnlyShowPerformanceInGameWhileInMap.Value = onlyInMap;
            _settings.TransientState.UiPersistence.MarkOverlayChange();
        }
        ImGui.SameLine();
        ImGui.SameLine(summaryColX);
        if (ImGui.Button("Reset Setup Flag"))
        {
            if (_settings.ShownPerformanceConfirmation.Value || !_settings.ForcePerformanceSetupOnNextLoad)
                _settings.TransientState.UiPersistence.MarkOverlayChange();
            _settings.ShownPerformanceConfirmation.Value = false;
            _settings.ForcePerformanceSetupOnNextLoad = true;
            ExileCorePerformanceApplier.SetSuppressSetupUntilReload(true);
        }
        ImGui.SameLine();
        DrawLiteralColored(GcPauseColor(mem.GcPauseMaxMs), $"  GC Pause: {mem.GcPauseLastMs:F0}/{mem.GcPauseAvgMs:F0}/{mem.GcPauseMaxMs:F0} ms");

        // When the in-game overlay is already rendering the same tables, they are redundant here - skip them to keep the debug box cheap while "Render In-Game" is on.
        if (renderInGame && (!onlyInMap || (_isInMapProvider?.Invoke() ?? false)))
            return;

        bool showTableControls = !renderInGame;
        float tablesTop = ImGui.GetCursorPosY();
        RenderRenderTable(perf, showTableControls);
        RenderCoroutineTable(perf, showTableControls);
        RenderDlrTable(perf, showTableControls);
        RenderIntervalTable(perf, showTableControls);
        float leftBottom = ImGui.GetCursorPosY();

        ImGui.SetCursorPosY(tablesTop);
        ImGui.SetCursorPosX(summaryColX);
        RenderProcessingTable(perf, showTableControls);
        ImGui.SetCursorPosX(summaryColX);
        RenderGcTable(perf, showTableControls);
        float rightBottom = ImGui.GetCursorPosY();

        ImGui.SetCursorPosY(Math.Max(leftBottom, rightBottom));
        ImGui.SetCursorPosX(0);
    }

    private void RenderCoroutineTable(PerformanceMetricsSnapshot perf, bool showControls)
    {
        if (!BeginFixedTable(PerformanceTableVisibility.Coroutine, showControls, "CoroutinesPerFrame", PerformanceTableRows.CoroutineTitle, 175f, 38f))
            return;
        double coroutineFps = perf.Fps.Current;
        RenderTimingTotalRow("Sum (est.)", perf.CoroutinesTotalPerFrameSnapshot, FrameColor, "F2", "F2", "F2");
        double clickScale = perf.ClickCoroutine.PerFrameScale(coroutineFps);
        foreach ((string label, Func<PerformanceMetricsSnapshot, TimingMetricsSnapshot> get, bool isSub) in PerformanceTableRows.Coroutine)
        {
            TimingMetricsSnapshot s = get(perf);
            if (isSub) RenderScaledSubTimingRow($"  {label}", s, clickScale);
            else RenderScaledTimingRow(label, s, coroutineFps);
            if (label == PerformanceTableRows.ClickProcessingLabel)
            {
                IReadOnlyList<BreakdownStageSnapshot> phases = PerformanceTableRows.GetClickPhases(perf);
                for (int i = 0; i < phases.Count; i++)
                    if (PerformanceTableRows.TryGetClickPhaseTiming(i, phases[i], out TimingMetricsSnapshot phase))
                        RenderScaledTimingRow($"    {phases[i].Name}", phase, coroutineFps);
            }
        }
        ImGui.EndTable();
    }

    private bool BeginFixedTable(PerformanceTableVisibility table, bool showControls, string id, string title, float labelWidth, float valueWidth)
    {
        bool visible = (_settings.VisiblePerformanceTables & table) != 0;
        if ((!visible && !showControls) || !ImGui.BeginTable(id, showControls ? 5 : 4, ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.NoHostExtendX))
            return false;

        ImGui.TableSetupColumn(title, ImGuiTableColumnFlags.WidthFixed, labelWidth);
        ImGui.TableSetupColumn("Last", ImGuiTableColumnFlags.WidthFixed, valueWidth);
        ImGui.TableSetupColumn("Avg", ImGuiTableColumnFlags.WidthFixed, valueWidth);
        ImGui.TableSetupColumn("Max", ImGuiTableColumnFlags.WidthFixed, valueWidth);
        if (!showControls)
        {
            ImGui.TableHeadersRow();
            return true;
        }

        ImGui.TableSetupColumn("##Visible", ImGuiTableColumnFlags.WidthFixed, ImGui.GetFrameHeight());
        ImGui.TableNextRow(ImGuiTableRowFlags.Headers);
        if (ImGui.TableSetColumnIndex(0)) ImGui.TableHeader(title);
        if (ImGui.TableSetColumnIndex(1)) ImGui.TableHeader("Last");
        if (ImGui.TableSetColumnIndex(2)) ImGui.TableHeader("Avg");
        if (ImGui.TableSetColumnIndex(3)) ImGui.TableHeader("Max");
        if (ImGui.TableSetColumnIndex(4))
        {
            if (ImGui.Checkbox($"##Visible_{id}", ref visible))
            {
                _settings.VisiblePerformanceTables = visible
                    ? _settings.VisiblePerformanceTables | table
                    : _settings.VisiblePerformanceTables & ~table;
                _settings.TransientState.UiPersistence.MarkOverlayChange();
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip($"Show {title} in the panel and in-game.");
        }
        if (!visible)
            ImGui.EndTable();
        return visible;
    }

    private void RenderRenderTable(PerformanceMetricsSnapshot perf, bool showControls)
    {
        if (!BeginFixedTable(PerformanceTableVisibility.Render, showControls, "RenderBreakdown", "Render ms/f", 175f, 38f))
            return;

        RenderTimingTotalRow("Total", perf.RenderTableTotal, FrameColor, "F1", "F2", "F1");
        foreach ((string label, Func<PerformanceMetricsSnapshot, TimingMetricsSnapshot> get) in PerformanceTableRows.Render)
            RenderTimingRow(label, get(perf));
        ImGui.EndTable();
    }

    private void RenderIntervalTable(PerformanceMetricsSnapshot perf, bool showControls)
    {
        if (!BeginFixedTable(PerformanceTableVisibility.Interval, showControls, "IntervalBreakdown", "Interval ms", 130f, 58f))
            return;
        foreach ((string label, IntervalKind kind, Func<PerformanceMetricsSnapshot, double> expected) in PerformanceTableRows.Interval)
            RenderIntervalRow(label, perf, kind, expected(perf));
        ImGui.EndTable();
    }

    private static void RenderIntervalRow(string label, PerformanceMetricsSnapshot perf, IntervalKind kind, double expectedMs)
    {
        IntervalTimingSnapshot s = default;
        bool hasData = perf.Intervals != null && perf.Intervals.TryGetValue(kind, out s) && s.SampleCount > 0;
        RenderValueRow(label, hasData, s.LastMs, s.AvgMs, s.MaxMs, v => IntervalColor(v, expectedMs), FormatF0);
    }

    // Cadence-relative coloring: up to 25% over expected is on-cadence (green, 200->250), 25-49% is delayed (yellow, 251->299), 50%+ is red (300+).
    private static Vector4 IntervalColor(double ms, double expectedMs)
        => expectedMs <= 0 || ms <= expectedMs * 1.25 ? CGreen
        : ms < expectedMs * 1.50 ? CWarn
        : CError;

    private void RenderProcessingTable(PerformanceMetricsSnapshot perf, bool showControls)
    {
        double targetMs = perf.ClickTargetIntervalMs;
        if (!BeginFixedTable(PerformanceTableVisibility.Processing, showControls, "ProcessingBreakdown", "Process ms/run", 130f, 58f))
            return;

        RenderTimingTotalRow("Sum / worst", perf.ProcessingTotal, ms => ClickTargetColor(ms, targetMs), "F1", "F1", "F1");
        foreach ((string label, ProcessingSection section, PerfBreakdownKind breakdown) in PerformanceTableRows.Processing)
        {
            if (breakdown == PerfBreakdownKind.Click)
            {
                RenderClickProcessingRows(perf);
                continue;
            }
            RenderRunTimingRow(label, perf.GetProcessingSection(section), targetMs);
            if (breakdown == PerfBreakdownKind.Generic)
                RenderBreakdownTiming(perf, section, targetMs);
        }
        ImGui.EndTable();
    }

    private static void RenderRunTimingRow(string label, TimingMetricsSnapshot s, double targetMs)
        => RenderClickTargetValueRow(label, s.LastMs, s.AverageMs, s.MaxMs, targetMs);

    // Per-section sub-stage TIME rows for the process ms/click table, per-run like the parent rows.
    private static void RenderBreakdownTiming(PerformanceMetricsSnapshot perf, ProcessingSection section, double targetMs)
    {
        if (perf.Breakdowns == null || !perf.Breakdowns.TryGetValue(section, out BreakdownStats stats) || stats.SampleCount == 0)
            return;
        foreach (BreakdownStageSnapshot stage in stats.Stages)
            RenderRunStageTimingRow($"  {stage.Name}", stage.Time, targetMs);
    }

    private static void RenderRunStageTimingRow(string label, TimingStageSnapshot s, double targetMs)
        => RenderClickTargetValueRow(label, s.LastMs, s.AvgMs, s.MaxMs, targetMs);

    // One process-table row: label + three ms/click values colored against the click frequency target.
    private static void RenderClickTargetValueRow(string label, double last, double avg, double max, double targetMs)
    {
        ImGui.TableNextRow();
        _ = ImGui.TableNextColumn(); ImGui.TextUnformatted(label);
        _ = ImGui.TableNextColumn(); DrawLiteralColored(ClickTargetColor(last, targetMs), $"{last:F1}");
        _ = ImGui.TableNextColumn(); DrawLiteralColored(ClickTargetColor(avg, targetMs), $"{avg:F1}");
        _ = ImGui.TableNextColumn(); DrawLiteralColored(ClickTargetColor(max, targetMs), $"{max:F1}");
    }

    private static void RenderClickProcessingRows(PerformanceMetricsSnapshot perf)
    {
        double targetMs = perf.ClickTargetIntervalMs;
        TimingMetricsSnapshot click = perf.GetProcessingSection(ProcessingSection.Click);
        RenderRunTimingRow("Click", click, targetMs);

        ClickAllocationStats alloc = perf.ClickAllocation;
        if (alloc.SampleCount > 0)
        {
            RenderRunStageTimingRow("  Context", alloc.ContextTime, targetMs);
            RenderRunStageTimingRow("  Acquire", alloc.AcquireTime, targetMs);
            RenderClickFineStagesTiming(perf, targetMs, PerformanceMonitor.ClickMechanicScanStageIndex, PerformanceMonitor.ClickLabelScanStageIndex);
            RenderRunStageTimingRow("  Rank", alloc.RankTime, targetMs);
            RenderRunStageTimingRow("  Execute", alloc.ExecuteTime, targetMs);
            RenderClickFineStagesTiming(perf, targetMs, PerformanceMonitor.ClickResolveStageIndex, PerformanceMonitor.ClickInputStageIndex,
                PerformanceMonitor.ClickCursorMoveStageIndex, PerformanceMonitor.ClickHoverStageIndex, PerformanceMonitor.ClickDispatchStageIndex,
                PerformanceMonitor.ClickTraversalStageIndex, PerformanceMonitor.ClickMechanicActionStageIndex,
                PerformanceMonitor.ClickBlightActionStageIndex, PerformanceMonitor.ClickSpecialLabelStageIndex,
                PerformanceMonitor.ClickAftermathStageIndex, PerformanceMonitor.ClickDebugStageIndex);
            RenderRunStageTimingRow("  Post", alloc.PostTime, targetMs);
            RenderRunStageTimingRow("  Altar", alloc.AltarTime, targetMs);
            RenderRunStageTimingRow("  Other", alloc.OtherTime, targetMs);
        }

        RenderClickFineStagesTiming(perf, targetMs, PerformanceMonitor.ClickReadinessStageIndex, PerformanceMonitor.ClickActivationStageIndex);
        RenderClickFrequencyTargetRows(perf);
    }

    // Fine-grained click sub-stages from the Click breakdown store (the stages inside Acquire/Execute), rendered only when the store has samples.
    private static void RenderClickFineStagesTiming(PerformanceMetricsSnapshot perf, double targetMs, params int[] stageIndexes)
    {
        if (perf.Breakdowns == null || !perf.Breakdowns.TryGetValue(ProcessingSection.Click, out BreakdownStats stats) || stats.SampleCount == 0)
            return;
        foreach (int index in stageIndexes)
        {
            if (index < 0 || index >= stats.Stages.Count)
                continue;
            BreakdownStageSnapshot stage = stats.Stages[index];
            if (stage.Time.MaxMs > 0)
                RenderRunStageTimingRow($"  {stage.Name}", stage.Time, targetMs);
        }
    }

    private static void RenderClickFrequencyTargetRows(PerformanceMetricsSnapshot perf)
    {
        double targetMs = perf.ClickTargetIntervalMs;
        if (targetMs <= 0)
            return;
        FreqTargetRow("Click Frequency", $"{targetMs:F0}", CWarn);
        RenderRunTimingRow("  Processing", perf.GetProcessingSection(ProcessingSection.Click), targetMs);
        RenderRunTimingRow("  Sleep", perf.ClickSleepTiming, targetMs);
        RenderRunTimingRow("  Total", perf.ClickCoroutine, targetMs);
    }

    // ms/click coloring relative to the click frequency target: green within the target, yellow up to +25% over it, red beyond that.
    private static Vector4 ClickTargetColor(double msPerClick, double targetMs)
        => targetMs <= 0 ? FrameColor(msPerClick)
            : msPerClick <= targetMs ? CGreen
            : msPerClick <= targetMs * 1.25 ? CWarn
            : CError;

    private void RenderGcTable(PerformanceMetricsSnapshot perf, bool showControls)
    {
        MemoryMetricsSnapshot m = perf.Memory;
        if (!BeginFixedTable(PerformanceTableVisibility.Allocations, showControls, "GcBreakdown", "GC byte/s*", 130f, 58f))
            return;
        if (m.GcSections == null)
        {
            ImGui.EndTable();
            return;
        }
        RenderGcTotalRow(m);
        foreach ((string label, ProcessingSection section, PerfBreakdownKind breakdown) in PerformanceTableRows.Gc)
        {
            RenderGcRow(label, m.GcSections[(int)section]);
            switch (breakdown)
            {
                case PerfBreakdownKind.Generic: RenderBreakdown(perf, section); break;
                case PerfBreakdownKind.Click: RenderClickBreakdown(perf); break;
                case PerfBreakdownKind.LabelScan: RenderLabelScanBreakdown(perf); break;
            }
        }
        ImGui.EndTable();
        DrawLiteralColored(CMuted, "* Stage last rates are estimates; allocation scopes may overlap.");
    }

    // Per-feature DLR ms/f table; row order mirrors the GC table.
    private void RenderDlrTable(PerformanceMetricsSnapshot perf, bool showControls)
    {
        double fps = perf.Fps.Current;
        MemoryMetricsSnapshot mem = perf.Memory;
        if (!BeginFixedTable(PerformanceTableVisibility.Dlr, showControls, "DlrBreakdown", "DLR est. ms/f", 175f, 38f))
            return;
        if (fps <= 0 || mem.DlrSections == null)
        {
            ImGui.EndTable();
            return;
        }
        RenderDlrTotalRow(mem, fps);
        foreach ((string label, ProcessingSection section) in PerformanceTableRows.Dlr)
            RenderDlrRow(label, mem.DlrSections[(int)section], fps);
        ImGui.EndTable();
    }

    private static void RenderDlrTotalRow(MemoryMetricsSnapshot mem, double fps)
    {
        ImGui.TableNextRow();
        _ = ImGui.TableNextColumn(); DrawLiteralColored(CHeader, "Total");
        _ = ImGui.TableNextColumn(); DrawLiteralColored(FrameColor(mem.DlrReadsMsLastPerSec / fps), $"{mem.DlrReadsMsLastPerSec / fps:F2}");
        _ = ImGui.TableNextColumn(); DrawLiteralColored(FrameColor(mem.DlrReadsMsAvgPerSec / fps), $"{mem.DlrReadsMsAvgPerSec / fps:F2}");
        _ = ImGui.TableNextColumn(); DrawLiteralColored(FrameColor(mem.DlrReadsMsMaxPerSec / fps), $"{mem.DlrReadsMsMaxPerSec / fps:F2}");
    }

    private static void RenderDlrRow(string label, DlrSectionSnapshot s, double fps)
        => RenderValueRow(label, s.ReadsMaxPerSec > 0 || s.ReadsAvgPerSec > 0,
            s.MsLastPerSec / fps, s.MsAvgPerSec / fps, s.MsMaxPerSec / fps, FrameColor, FormatF2);

    // Generic per-section sub-stage ALLOCATION rows for the GC table (time rows live in the process table).
    private static void RenderBreakdown(PerformanceMetricsSnapshot perf, ProcessingSection section)
    {
        if (perf.Breakdowns == null || !perf.Breakdowns.TryGetValue(section, out BreakdownStats stats) || stats.SampleCount == 0)
            return;
        double periodMs = perf.GetAllocationSection(section).AvgPeriodMs;
        foreach (BreakdownStageSnapshot stage in stats.Stages)
            RenderGcStageRow($"  {stage.Name}", stage.Allocation, periodMs);
    }

    private static void RenderLabelScanBreakdown(PerformanceMetricsSnapshot perf)
    {
        LabelScanAllocationStats s = perf.LabelScanAllocation;
        if (s.SampleCount == 0)
            return;
        double periodMs = perf.GetAllocationSection(ProcessingSection.Label).AvgPeriodMs;
        RenderGcStageRow("  ListRead", s.ListRead, periodMs);
        RenderGcStageRow("  ListAlloc", s.ListAlloc, periodMs);
        RenderGcStageRow("  Validity", s.Validity, periodMs);
        RenderGcStageRow("  Sort", s.Sort, periodMs);
    }

    private static void RenderClickBreakdown(PerformanceMetricsSnapshot perf)
    {
        ClickAllocationStats s = perf.ClickAllocation;
        if (s.SampleCount == 0)
            return;
        double periodMs = perf.GetAllocationSection(ProcessingSection.Click).AvgPeriodMs;
        RenderGcStageRow("  Context", s.Context, periodMs);
        RenderGcStageRow("  Acquire", s.Acquire, periodMs);
        RenderClickFineStagesGc(perf, periodMs, PerformanceMonitor.ClickMechanicScanStageIndex, PerformanceMonitor.ClickLabelScanStageIndex);
        RenderGcStageRow("  Rank", s.Rank, periodMs);
        RenderGcStageRow("  Execute", s.Execute, periodMs);
        RenderClickFineStagesGc(perf, periodMs, PerformanceMonitor.ClickResolveStageIndex, PerformanceMonitor.ClickInputStageIndex);
        RenderGcStageRow("  Post", s.Post, periodMs);
        RenderGcStageRow("  Altar", s.Altar, periodMs);
        RenderGcStageRow("  Other", s.Other, periodMs);
    }

    // Fine-grained click sub-stage ALLOCATION rows from the Click breakdown store.
    private static void RenderClickFineStagesGc(PerformanceMetricsSnapshot perf, double periodMs, params int[] stageIndexes)
    {
        if (perf.Breakdowns == null || !perf.Breakdowns.TryGetValue(ProcessingSection.Click, out BreakdownStats stats) || stats.SampleCount == 0)
            return;
        foreach (int index in stageIndexes)
        {
            if (index < 0 || index >= stats.Stages.Count)
                continue;
            BreakdownStageSnapshot stage = stats.Stages[index];
            RenderGcStageRow($"  {stage.Name}", stage.Allocation, periodMs);
        }
    }

    // One breakdown stage as byte/s Last/Avg/Max; stages that never allocated are skipped.
    private static void RenderGcStageRow(string label, AllocationStageSnapshot s, double periodMs)
    {
        if (s.MaxBytesPerRun <= 0)
            return;
        periodMs = s.SamplePeriodMs ?? periodMs;
        double lastPerSecond = periodMs > 0 ? s.LastBytesPerRun * 1000.0 / periodMs : 0;
        double avgPerSecond = s.AllocPerSecond ?? (periodMs > 0 ? s.AvgBytesPerRun * 1000.0 / periodMs : 0);
        ImGui.TableNextRow();
        _ = ImGui.TableNextColumn(); ImGui.TextUnformatted(label);
        _ = ImGui.TableNextColumn(); DrawLiteralColored(GcColor(lastPerSecond), s.RateAvailable == false ? "-" : FormatBytes(lastPerSecond));
        _ = ImGui.TableNextColumn(); DrawLiteralColored(GcColor(avgPerSecond), s.RateAvailable == false ? "-" : FormatBytes(avgPerSecond));
        _ = ImGui.TableNextColumn();
        if (s.PeakAvailable == false)
            ImGui.TextUnformatted("-");
        else
            DrawLiteralColored(GcColor(s.MaxAllocPerSecond), FormatBytes(s.MaxAllocPerSecond));
    }

    private static void RenderGcRow(string label, GcSectionSnapshot s)
        => RenderValueRow(label, s.BytesMaxPerSec > 0 || s.BytesAvgPerSec > 0,
            s.BytesLastPerSec, s.BytesAvgPerSec, s.BytesMaxPerSec, GcColor, FormatBytes);

    // Per-value ms/f coloring: each Last/Avg/Max column is colored by its own value (<=3 green, <=6 yellow, >6 red).
    private static Vector4 FrameColor(double ms)
        => ms <= 3.0 ? CGreen : ms <= 6.0 ? CWarn : CError;

    // Per-feature allocation rate: <=10MB/s healthy, <=25MB/s tolerable, above that eats the whole budget.
    private static Vector4 GcColor(double allocPerSecond)
    {
        double mb = 1024.0 * 1024.0;
        return allocPerSecond > 25 * mb ? CError : allocPerSecond > 10 * mb ? CWarn : CGreen;
    }

    // Table-wide timing totals: last/avg/max summed across every row beneath.
    private static void RenderTimingTotalRow(string label, TimingMetricsSnapshot total, Func<double, Vector4> color, string fLast, string fAvg, string fMax)
    {
        bool hasData = total.SampleCount > 0;
        ImGui.TableNextRow();
        _ = ImGui.TableNextColumn(); DrawLiteralColored(CHeader, label);
        _ = ImGui.TableNextColumn(); DrawLiteralColored(color(hasData ? total.LastMs : 0), hasData ? total.LastMs.ToString(fLast) : "-");
        _ = ImGui.TableNextColumn(); DrawLiteralColored(color(hasData ? total.AverageMs : 0), hasData ? total.AverageMs.ToString(fAvg) : "-");
        _ = ImGui.TableNextColumn(); DrawLiteralColored(color(hasData ? total.MaxMs : 0), hasData ? total.MaxMs.ToString(fMax) : "-");
    }

    // Table-wide GC totals as the first data row: byte/s Last/Avg/Max summed across every row beneath.
    private static void RenderGcTotalRow(MemoryMetricsSnapshot m)
    {
        double totalLast = m.GcSectionSum.BytesLastPerSec;
        double totalAvg = m.GcSectionSum.BytesAvgPerSec;
        double totalMax = m.GcSectionSum.BytesMaxPerSec;
        ImGui.TableNextRow();
        _ = ImGui.TableNextColumn(); DrawLiteralColored(CHeader, "Section sum*");
        _ = ImGui.TableNextColumn(); DrawLiteralColored(GcTotalColor(totalLast), FormatBytes(totalLast));
        _ = ImGui.TableNextColumn(); DrawLiteralColored(GcTotalColor(totalAvg), FormatBytes(totalAvg));
        _ = ImGui.TableNextColumn(); DrawLiteralColored(GcTotalColor(totalMax), FormatBytes(totalMax));
    }

    // Whole-plugin allocation rate: <=25MB/s healthy, <=50MB/s tolerable, above that too much.
    private static Vector4 GcTotalColor(double allocPerSecond)
    {
        double mb = 1024.0 * 1024.0;
        return allocPerSecond > 50 * mb ? CError : allocPerSecond > 25 * mb ? CWarn : CGreen;
    }

    internal static string FormatMemoryMb(double mb)
        => mb >= 1024.0 ? $"{mb / 1024.0:F1} GB" : $"{mb:F0} MB";

    private static Vector4 SizeColor(double mb)
        => mb > 2048 ? CError : mb > 1228.8 ? CWarn : CGreen;

    private static Vector4 FragmentationColor(double mb)
        => mb > 400 ? CError : mb > 100 ? CWarn : CGreen;

    // Blocking GC pause coloring: >100ms pauses hitch all threads; above ~16ms (a frame) is a warning.
    private static Vector4 GcPauseColor(double maxPauseMs)
        => maxPauseMs > 100 ? CError : maxPauseMs > 16 ? CWarn : CGreen;

    internal static string FormatBytes(double bytes)
    {
        if (bytes >= 1024.0 * 1024.0)
            return $"{bytes / (1024.0 * 1024.0):F0} MB";
        if (bytes >= 1024.0)
            return $"{bytes / 1024.0:F0} KB";
        return $"{bytes:F0} B";
    }

    internal static string FormatAllocRate(double bytesPerSecond)
        => $"{FormatBytes(bytesPerSecond)}/s";

    private static void RenderScaledTimingRow(string label, TimingMetricsSnapshot stats, double fps)
        => RenderScaledSubTimingRow(label, stats, stats.PerFrameScale(fps));

    private static void RenderScaledSubTimingRow(string label, TimingMetricsSnapshot stats, double scale)
    {
        ImGui.TableNextRow();
        _ = ImGui.TableNextColumn(); ImGui.TextUnformatted(label);
        _ = ImGui.TableNextColumn(); DrawLiteralColored(scale > 0 ? FrameColor(stats.LastMs * scale) : CGreen, scale > 0 ? $"{stats.LastMs * scale:F2}" : "-");
        _ = ImGui.TableNextColumn(); DrawLiteralColored(scale > 0 ? FrameColor(stats.AverageMs * scale) : CGreen, scale > 0 ? $"{stats.AverageMs * scale:F2}" : "-");
        _ = ImGui.TableNextColumn(); DrawLiteralColored(scale > 0 ? FrameColor(stats.MaxMs * scale) : CGreen, scale > 0 ? $"{stats.MaxMs * scale:F2}" : "-");
    }

    private static void RenderTimingRow(string label, TimingMetricsSnapshot stats)
        => RenderValueRow(label, true, stats.LastMs, stats.AverageMs, stats.MaxMs, FrameColor, FormatF2);

    private static void FreqTargetRow(string label, string value, Vector4 color)
    {
        ImGui.TableNextRow();
        _ = ImGui.TableNextColumn(); ImGui.TextUnformatted(label);
        _ = ImGui.TableNextColumn(); DrawLiteralColored(color, value);
    }

    // One 4-column table row: label + three colored values; a row with no data renders a plain dash in each value column.
    private static void RenderValueRow(string label, bool hasData, double last, double avg, double max,
        Func<double, Vector4> color, Func<double, string> format)
    {
        ImGui.TableNextRow();
        _ = ImGui.TableNextColumn(); ImGui.TextUnformatted(label);
        if (!hasData)
        {
            _ = ImGui.TableNextColumn(); ImGui.TextUnformatted("-");
            _ = ImGui.TableNextColumn(); ImGui.TextUnformatted("-");
            _ = ImGui.TableNextColumn(); ImGui.TextUnformatted("-");
            return;
        }
        _ = ImGui.TableNextColumn(); DrawLiteralColored(color(last), format(last));
        _ = ImGui.TableNextColumn(); DrawLiteralColored(color(avg), format(avg));
        _ = ImGui.TableNextColumn(); DrawLiteralColored(color(max), format(max));
    }

    private static string FormatF2(double v) => v.ToString("F2");

    private static string FormatF0(double v) => v.ToString("F0");

    private void RenderErrorsSection()
    {
        if (!ImGui.CollapsingHeader("Recent Errors", ImGuiTreeNodeFlags.DefaultOpen))
            return;

        DebugTelemetrySnapshot snap = _lastSnapshot ?? DebugTelemetrySnapshot.Empty;
        IReadOnlyList<string> errors = snap.Errors.RecentErrors;
        if (errors.Count == 0)
        {
            DrawLiteralColored(snap.Errors.ServiceAvailable ? CGreen : CMuted,
                snap.Errors.ServiceAvailable ? "No recent errors" : "Error service unavailable");
            return;
        }

        DrawLiteralColored(CWarn, $"Error Count: {errors.Count}");
        int start = Math.Max(0, errors.Count - 3);
        for (int i = start; i < errors.Count; i++)
            DrawLiteralColored(CError, errors[i]);
    }

    private void RenderClickSection()
    {
        if (!ImGui.CollapsingHeader("Click", ImGuiTreeNodeFlags.DefaultOpen))
            return;

        DebugTelemetrySnapshot snap = _lastSnapshot ?? DebugTelemetrySnapshot.Empty;
        ClickTelemetrySnapshot click = snap.Click;

        if (!click.ServiceAvailable)
        {
            DrawLiteralColored(CMuted, "Click service unavailable");
            return;
        }

        if (_telemetrySource != null
            && _telemetrySource.TryGetFreezeState(out long freezeMs, out string freezeReason))
        {
            string freezeText = string.IsNullOrWhiteSpace(freezeReason)
                ? $"Telemetry Hold Active: {freezeMs}ms remaining"
                : $"Telemetry Hold Active: {freezeMs}ms remaining | {freezeReason}";
            DrawLiteralColored(COrange, freezeText);
            ImGui.Spacing();
        }

        RenderClickSettingsFull(click.Settings);

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        ClickDebugSnapshot cd = click.Click;
        if (cd.HasData)
        {
            Vector4 stageColor = cd.Resolved && cd.ResolvedClickable ? CGreen : CWarn;
            DrawLiteralColored(stageColor, $"Stage: {cd.Stage}  Seq: {cd.Sequence}");

            InlineRow(
                ("Mechanic", cd.MechanicId, CWhite),
                ("Distance", $"{cd.Distance:F1}", CWhite)
            );

            DrawLiteralWrapped($"Entity: {cd.EntityPath}");

            if (!string.IsNullOrEmpty(cd.Notes))
                DrawLiteralColored(CMuted, $"Note: {cd.Notes}");

            ImGui.Spacing();
            InlineRow(
                ("World Raw", $"({cd.WorldScreenRaw.X:F1},{cd.WorldScreenRaw.Y:F1})", CLightBlue),
                ("World Abs", $"({cd.WorldScreenAbsolute.X:F1},{cd.WorldScreenAbsolute.Y:F1})", CLightBlue)
            );
            InlineRow(
                ("Click Pos", $"({cd.ResolvedClickPoint.X:F1},{cd.ResolvedClickPoint.Y:F1})", CLime),
                ("Center", $"InWnd={cd.CenterInWindow} Clk={cd.CenterClickable}", cd.CenterClickable ? CGreen : CWarn)
            );
            InlineRow(
                ("Resolved", $"InWnd={cd.ResolvedInWindow} Clk={cd.ResolvedClickable}", cd.ResolvedClickable ? CGreen : CWarn)
            );
        }
        else
        {
            DrawLiteralColored(CMuted, "No click data yet");
        }

        RenderTrail("Runtime Log", click.RuntimeLogTrail, 8);

        RenderTrail("Recent Stages", click.ClickTrail, 10);
    }

    private static void RenderClickSettingsFull(ClickSettingsTelemetrySnapshot settings)
    {
        DrawLiteralColored(CHeader, "Settings:");
        foreach (string line in settings.SummaryLines)
            DrawLiteralColored(CWhite, line);
    }

    private void RenderLabelsSection()
    {
        if (!ImGui.CollapsingHeader("Labels", ImGuiTreeNodeFlags.DefaultOpen))
            return;

        DebugTelemetrySnapshot snap = _lastSnapshot ?? DebugTelemetrySnapshot.Empty;
        LabelTelemetrySnapshot label = snap.Label;

        if (!label.ServiceAvailable)
        {
            DrawLiteralColored(CMuted, "Label filter service unavailable");
            return;
        }

        ImGui.Spacing();
        if (label.LabelsAvailable)
            InlineRow(
                ("Total Visible", label.TotalVisibleLabels.ToString(), CWhite),
                ("With Entity Path", label.ValidVisibleLabels.ToString(), label.ValidVisibleLabels > 0 ? CGreen : CMuted)
            );
        else
            DrawLiteralColored(CMuted, "Visible labels unavailable");

        LabelDebugSnapshot ld = label.Label;
        if (ld.HasData)
        {
            Vector4 stageColor = ld.Stage is "SelectionReturned" or "SelectionScanSelected" ? CGreen : CWarn;
            InlineRow(
                ("Stage", ld.Stage, stageColor),
                ("Seq", ld.Sequence.ToString(), CWhite)
            );
            InlineRow(
                ("Range", $"{ld.StartIndex}-{ld.EndExclusive}", CWhite),
                ("Total Labels", ld.TotalLabels.ToString(), CWhite)
            );
            InlineRow(
                ("Considered", ld.ConsideredCandidates.ToString(), CWhite),
                ("Selected", ld.SelectedMechanicId, CInfo)
            );
        }

        if (ld.HasData && !string.IsNullOrEmpty(ld.Notes))
            DrawLiteralColored(CMuted, $"Note: {ld.Notes}");

        RenderTrail("Recent Stages", label.LabelTrail, 10);
    }

    private void RenderPathfindingSection()
    {
        if (!ImGui.CollapsingHeader("Pathfinding", ImGuiTreeNodeFlags.DefaultOpen))
            return;

        DebugTelemetrySnapshot snap = _lastSnapshot ?? DebugTelemetrySnapshot.Empty;
        PathfindingTelemetrySnapshot pf = snap.Pathfinding;

        if (!pf.ServiceAvailable)
        {
            DrawLiteralColored(CMuted, "Pathfinding service unavailable");
            return;
        }

        PathfindingDebugSnapshot data = pf.Pathfinding;

        DrawLiteralColored(CMuted, $"Last attempt: {(data.LastAttemptAgeMs.HasValue ? $"{data.LastAttemptAgeMs.Value} ms ago" : "none")} | Active path: {data.HasActivePath}");

        ImGui.Spacing();
        InlineRow(
            ("Terrain", BoolStr(data.TerrainLoaded), BoolColor(data.TerrainLoaded)),
            ("Grid", $"{data.AreaWidth}x{data.AreaHeight}", CWhite),
            ("Nodes", data.LastExpandedNodes.ToString(), CWhite),
            ("Length", data.LastPathLength.ToString(), CWhite)
        );
        InlineRow(
            ("Compute", $"{data.LastComputeMs} ms", CWhite),
            ("Goal", data.LastGoalResolutionUsedFallback ? "Fallback" : "Direct",
                data.LastGoalResolutionUsedFallback ? CWarn : CGreen),
            ("Start", $"({data.LastStart.X},{data.LastStart.Y})", CWhite),
            ("Req", $"({data.LastRequestedGoal.X},{data.LastRequestedGoal.Y})", CWhite),
            ("Res", $"({data.LastResolvedGoal.X},{data.LastResolvedGoal.Y})", CInfo)
        );

        if (!string.IsNullOrWhiteSpace(data.LastGoalResolutionNote))
            DrawLiteralColored(CWarn, $"Goal Note: {data.LastGoalResolutionNote}");

        if (!string.IsNullOrWhiteSpace(data.LastFailureReason))
            DrawLiteralColored(CError, $"Failure: {data.LastFailureReason}");

        if (!string.IsNullOrWhiteSpace(data.SearchSummary))
            DrawLiteralWrapped($"Search: {data.SearchSummary}");
        if (!string.IsNullOrWhiteSpace(data.GoalAreaMap) && ImGui.TreeNode("Goal area terrain and search"))
        {
            DrawLiteralWrapped("T target, G selected goal, # blocked, . unvisited, x explored, o discovered, ? outside grid. Map centered on target; grid Y increases downward.");
            ImGui.TextUnformatted(data.GoalAreaMap);
            ImGui.TreePop();
        }

        DrawLiteralWrapped($"Target Path: {data.LastTargetPath ?? "<none>"}");

        ImGui.Spacing();
        OffscreenMovementDebugSnapshot offscreen = pf.OffscreenMovement;
        if (offscreen.HasData)
        {
            DrawLiteralColored(CInfo, "Offscreen Movement:");

            DataRows(
            [
                ("Stage", offscreen.Stage, CWhite),
                ("Built Path", BoolStr(offscreen.BuiltPath), BoolColor(offscreen.BuiltPath)),
                ("From Path", BoolStr(offscreen.ResolvedFromPath), BoolColor(offscreen.ResolvedFromPath)),
                ("Click Point", BoolStr(offscreen.ResolvedClickPoint), BoolColor(offscreen.ResolvedClickPoint)),
            ]);

            if (!string.IsNullOrWhiteSpace(offscreen.MovementSkillDebug))
                DrawLiteralColored(CWarn, $"Skill: {offscreen.MovementSkillDebug}");

            DrawLiteralWrapped($"Target: {TrimPath(offscreen.TargetPath)}");

            DataRows(
            [
                ("Grid P", $"({offscreen.PlayerGrid.X:F0},{offscreen.PlayerGrid.Y:F0})", COrange),
                ("Grid T", $"({offscreen.TargetGrid.X:F0},{offscreen.TargetGrid.Y:F0})", COrange),
                ("Delta", $"({(offscreen.TargetGrid - offscreen.PlayerGrid).X:F0},{(offscreen.TargetGrid - offscreen.PlayerGrid).Y:F0})", COrange),
            ]);

            DataRows(
            [
                ("Center", $"({offscreen.WindowCenter.X:F1},{offscreen.WindowCenter.Y:F1})", CMuted),
                ("Target", $"({offscreen.TargetScreen.X:F1},{offscreen.TargetScreen.Y:F1})", CInfo),
                ("Click", $"({offscreen.ClickScreen.X:F1},{offscreen.ClickScreen.Y:F1})", CLime),
            ]);

            DataRows(
            [
                ("Target Dir", ToCompass(offscreen.TargetScreen - offscreen.WindowCenter), CInfo),
                ("Click Dir", ToCompass(offscreen.ClickScreen - offscreen.WindowCenter), CLime),
            ]);
        }
        else
        {
            DrawLiteralColored(CMuted, "Offscreen Movement: no data");
        }

        RenderTrail("Recent Stages", pf.OffscreenMovementTrail, 15);
        RenderTrail("Recent Events", pf.RecentEvents, 20);
    }

    private void RenderSkillAutomationSection()
    {
        if (!ImGui.CollapsingHeader("Skill Automation", ImGuiTreeNodeFlags.DefaultOpen))
            return;

        SkillAutomationTelemetrySnapshot data = (_lastSnapshot ?? DebugTelemetrySnapshot.Empty).SkillAutomation;
        if (_lastSnapshot?.WhispersAutomation is { } whispers)
            RenderMonsterSkill("Whispers of the Damned", whispers);
        if (data.CooldownSkills is { } cooldown)
        {
            DrawLiteralWrapped($"Cooldown Skills: {cooldown.Status}");
            DrawLiteralWrapped($"Order: To Me!: {cooldown.OrderToMe}");
            DrawLiteralWrapped($"Convocation: {cooldown.Convocation}");
        }
        if (!data.ServiceAvailable)
        {
            DrawLiteralColored(CMuted, data.Status);
            return;
        }

        if (data.IsContingencyPlan)
        {
            RenderMonsterSkill("Contingency Plan", data);
            return;
        }

        DrawLiteralWrapped($"Settings: Mercenaries={BoolStr(data.CastOnMercenaries)} Animate Guardian={BoolStr(data.CastOnAnimateGuardian)} Spectres={BoolStr(data.CastOnSpectres)}");
        DrawLiteralColored(data.AutomationAllowed ? CGreen : CMuted, $"State: {data.Status}");
        DataRows(
        [
            ("Input Safety", data.AutomationAllowed ? "Allowed" : "Waiting", data.AutomationAllowed ? CGreen : CWarn),
            ("Tracked Mercenaries", data.MercenaryCount.ToString(), CWhite),
            ("Tracked Animate Guardians", data.AnimateGuardianCount.ToString(), CWhite),
            ("Tracked Spectres", data.SpectreCount.ToString(), CWhite),
            ("Targets With Cast Attempts", data.TargetsWithCastAttempts.ToString(), CWhite),
            ("Target ID", data.TargetEntityId > 0 ? data.TargetEntityId.ToString() : "<none>", CInfo),
            ("Target Buff", data.TargetBuffState.ToString(), data.TargetBuffState == LinkTargetBuffState.Missing ? CWarn : CWhite),
            ("Cast Attempts", data.TargetCastAttempts.ToString(), CWhite),
            ("Skill Binding", string.IsNullOrWhiteSpace(data.SkillBinding) ? "<unresolved>" : data.SkillBinding, CWhite),
            ("Skill Runtime Flags", data.SkillRuntimeState, CWhite),
            ("Position Check", string.IsNullOrWhiteSpace(data.PositionCheck) ? "<not checked>" : data.PositionCheck, CWhite),
            ("Last Action", string.IsNullOrWhiteSpace(data.LastAction) ? "<none>" : data.LastAction, CWhite),
        ]);

        if (!string.IsNullOrWhiteSpace(data.TargetPath))
            DrawLiteralWrapped($"Target Path: {data.TargetPath}");
        if (data.HasTargetPosition)
        {
            DrawLiteralWrapped($"Target Position: client=({data.TargetClientPosition.X:F1},{data.TargetClientPosition.Y:F1}) screen=({data.TargetScreenPosition.X:F1},{data.TargetScreenPosition.Y:F1})");
        }
    }

    private void RenderMonsterSkill(string name, SkillAutomationTelemetrySnapshot data)
    {
        DrawLiteralColored(data.AutomationAllowed ? CGreen : CMuted, $"{name}: {data.Status}");
        DataRows(
        [
            ("Input Safety", data.AutomationAllowed ? "Allowed" : "Waiting", data.AutomationAllowed ? CGreen : CWarn),
            ("Skill Binding", string.IsNullOrWhiteSpace(data.SkillBinding) ? "<unresolved>" : data.SkillBinding, CWhite),
            ("Skill Runtime Flags", data.SkillRuntimeState, CWhite),
            ("Monster Conditions", string.IsNullOrWhiteSpace(data.MonsterConditions) ? "<not checked>" : data.MonsterConditions, CWhite),
            ("Buff", string.IsNullOrWhiteSpace(data.BuffState) ? "<not checked>" : data.BuffState, CWhite),
            ("Last Action", string.IsNullOrWhiteSpace(data.LastAction) ? "<none>" : data.LastAction, CWhite),
        ]);
    }

    private void RenderUltimatumSection()
    {
        if (!ImGui.CollapsingHeader("Ultimatum", ImGuiTreeNodeFlags.DefaultOpen))
            return;

        DebugTelemetrySnapshot snap = _lastSnapshot ?? DebugTelemetrySnapshot.Empty;
        ClickTelemetrySnapshot click = snap.Click;

        if (!click.ServiceAvailable)
        {
            DrawLiteralColored(CMuted, "Click service unavailable");
            return;
        }

        ImGui.Spacing();
        InlineRow(
            ("Initial", BoolStr(click.Settings.InitialUltimatumClickEnabled), BoolColor(click.Settings.InitialUltimatumClickEnabled)),
            ("Other", BoolStr(click.Settings.OtherUltimatumClickEnabled), BoolColor(click.Settings.OtherUltimatumClickEnabled))
        );

        UltimatumDebugSnapshot u = click.Ultimatum;
        if (!u.HasData)
        {
            IReadOnlyList<UltimatumOptionPreviewSnapshot> previews = click.UltimatumOptionPreview;
            if (previews.Count > 0)
                DrawLiteralColored(CWarn, "No click-flow snapshot yet; showing live panel preview.");
            else
                DrawLiteralColored(CMuted, "No ultimatum debug data yet");

            if (previews.Count > 0) RenderUltimatumPreviews(previews);
            RenderTrail("Recent Stages", click.UltimatumTrail, 10);
            return;
        }

        Vector4 stageColor = u.ClickedTakeRewards
            ? CGold
            : (u.ClickedConfirm || u.ClickedChoice) ? CGreen : CWarn;
        DrawLiteralColored(stageColor, $"Stage: {u.Stage}  Seq: {u.Sequence}  Source: {u.Source}");

        ImGui.Spacing();
        InlineRow(
            ("Panel Visible", BoolStr(u.IsPanelVisible), BoolColor(u.IsPanelVisible)),
            ("GG Active", BoolStr(u.IsGruelingGauntletActive), u.IsGruelingGauntletActive ? CWarn : CMuted),
            ("Saturated", BoolStr(u.HasSaturatedChoice), u.HasSaturatedChoice ? CInfo : CMuted),
            ("TakeReward", BoolStr(u.ShouldTakeReward), u.ShouldTakeReward ? CGold : CMuted)
        );

        if (!string.IsNullOrEmpty(u.SaturatedModifier))
            DrawLiteralColored(CInfo, $"Saturated Modifier: {u.SaturatedModifier}");

        DrawLiteralColored(CWhite, $"Action: {u.Action}");
        DrawLiteralColored(CWhite, $"Candidates: {u.CandidateCount}  Saturated: {u.SaturatedCandidateCount}");
        DrawLiteralColored(CInfo, $"Best: {u.BestModifier} (priority={u.BestPriority})");

        InlineRow(
            ("Choice", BoolStr(u.ClickedChoice), BoolColor(u.ClickedChoice)),
            ("Confirm", BoolStr(u.ClickedConfirm), BoolColor(u.ClickedConfirm)),
            ("Take Rewards", BoolStr(u.ClickedTakeRewards), u.ClickedTakeRewards ? CGold : CMuted)
        );

        if (!string.IsNullOrEmpty(u.Notes))
            DrawLiteralColored(CMuted, $"Note: {u.Notes}");

        RenderUltimatumPreviews(click.UltimatumOptionPreview);
        RenderTrail("Recent Stages", click.UltimatumTrail, 10);
    }

    private static void RenderUltimatumPreviews(IReadOnlyList<UltimatumOptionPreviewSnapshot> previews)
    {
        if (previews.Count == 0) return;
        ImGui.Spacing();
        DrawLiteralColored(CHeader, $"Visible Options: {previews.Count}");

        int maxShow = Math.Min(3, previews.Count);
        if (ImGui.BeginTable("UltimatumPreviews", 4, ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.NoHostExtendX))
        {
            ImGui.TableSetupColumn("", ImGuiTableColumnFlags.WidthFixed, 15f);
            ImGui.TableSetupColumn("Modifier", ImGuiTableColumnFlags.WidthFixed, 180f);
            ImGui.TableSetupColumn("Priority", ImGuiTableColumnFlags.WidthFixed, 50f);
            ImGui.TableSetupColumn("Center", ImGuiTableColumnFlags.WidthStretch);
            ImGui.TableHeadersRow();

            for (int i = 0; i < maxShow; i++)
            {
                UltimatumOptionPreviewSnapshot opt = previews[i];
                ImGui.TableNextRow();
                _ = ImGui.TableNextColumn();
                ImGui.TextUnformatted(opt.IsSelected ? "*" : "-");
                _ = ImGui.TableNextColumn();
                DrawLiteralColored(opt.IsSelected ? CGreen : CMuted, opt.ModifierName);
                _ = ImGui.TableNextColumn();
                ImGui.TextUnformatted(opt.PriorityIndex.ToString());
                _ = ImGui.TableNextColumn();
                ImGui.TextUnformatted($"({opt.Rect.Center.X:F0},{opt.Rect.Center.Y:F0})");
            }
            ImGui.EndTable();
        }
    }

    private void RenderAltarSection()
    {
        if (!ImGui.CollapsingHeader("Altar", ImGuiTreeNodeFlags.DefaultOpen))
            return;

        DebugTelemetrySnapshot snap = _lastSnapshot ?? DebugTelemetrySnapshot.Empty;
        AltarTelemetrySnapshot altar = snap.Altar;
        DrawLiteralWrapped($"Altar Settings: {altar.SettingsSummary}");

        if (_settings.DebugShowAltarDetection.Value)
        {
            DrawLiteralColored(altar.ComponentCount > 0 ? CGreen : CMuted,
                $"Altar Components: {altar.ComponentCount}");

            if (altar.Components.Count > 0)
            {
                ImGui.Spacing();
                for (int i = 0; i < altar.Components.Count; i++)
                {
                    AltarComponentTelemetrySnapshot comp = altar.Components[i];
                    DrawLiteralColored(CInfo, $"Altar #{i + 1}:");
                    DrawLiteralWrapped($"Runtime: {comp.RuntimeState}");
                    RenderAltarSectionTable("Top", comp.Top);
                    RenderAltarSectionTable("Bottom", comp.Bottom);
                }
            }
        }

        if (_settings.DebugShowAltarService.Value && altar.ServiceAvailable)
        {
            ImGui.Spacing();
            if (_settings.DebugShowAltarDetection.Value)
                ImGui.Separator();

            AltarServiceDebugTelemetrySnapshot d = altar.ServiceDebug;
            DrawLiteralColored(CHeader, "Altar Service:");

            ImGui.Spacing();
            InlineRow(
                ("Scan Exarch", d.LastScanExarchLabels.ToString(), CWhite),
                ("Scan Eater", d.LastScanEaterLabels.ToString(), CWhite),
                ("Elements Found", d.ElementsFound.ToString(), CWhite)
            );
            InlineRow(
                ("Processed", d.ComponentsProcessed.ToString(), CWhite),
                ("Added", d.ComponentsAdded.ToString(), CWhite),
                ("Duplicated", d.ComponentsDuplicated.ToString(), CWhite)
            );
            InlineRow(
                ("Matched", d.ModsMatched.ToString(), CGreen),
                ("Unmatched", d.ModsUnmatched.ToString(), d.ModsUnmatched > 0 ? CWarn : CMuted)
            );

            InlineRow(
                ("Altar Type", d.LastProcessedAltarType, CWhite),
                ("Last Scan", d.LastScanTime != DateTime.MinValue ? d.LastScanTime.ToString("HH:mm:ss") : "never", CMuted)
            );

            if (!string.IsNullOrEmpty(d.LastError))
                DrawLiteralColored(CError, $"Last Error: {d.LastError}");

            RenderTrail("Recent Stages", d.RecentStages, 15);
        }
        else if (_settings.DebugShowAltarService.Value)
        {
            DrawLiteralColored(CError, "Altar Service: NULL");
        }
    }

    private static void RenderAltarSectionTable(string label, AltarModSectionTelemetrySnapshot section)
    {
        if (section.Upsides.Count == 0 && section.Downsides.Count == 0 && section.MatchTrace.Count == 0) return;
        DrawLiteralColored(CInfo, $"  {label} ({section.SectionName}):");
        if (ImGui.BeginTable($"Altar{label}Mods", 2, ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.NoHostExtendX))
        {
            ImGui.TableSetupColumn("Type", ImGuiTableColumnFlags.WidthFixed, 130f);
            ImGui.TableSetupColumn("Mods", ImGuiTableColumnFlags.WidthStretch);
            ImGui.TableHeadersRow();

            if (section.Upsides.Count > 0)
            {
                ImGui.TableNextRow();
                string rawUpsides = JoinMatchedRawText(section.MatchTrace, "Upside");
                _ = ImGui.TableNextColumn(); ImGui.TextUnformatted(rawUpsides.Length > 0 ? "Upsides (raw)" : "Upsides (catalog IDs)");
                _ = ImGui.TableNextColumn(); RenderUnformattedWrapped(rawUpsides.Length > 0 ? rawUpsides : JoinModTexts(section.Upsides));
            }
            if (section.Downsides.Count > 0)
            {
                ImGui.TableNextRow();
                string rawDownsides = JoinMatchedRawText(section.MatchTrace, "Downside");
                _ = ImGui.TableNextColumn(); ImGui.TextUnformatted(rawDownsides.Length > 0 ? "Downsides (raw)" : "Downsides (catalog IDs)");
                _ = ImGui.TableNextColumn(); RenderUnformattedWrapped(rawDownsides.Length > 0 ? rawDownsides : JoinModTexts(section.Downsides));
            }
            if (section.MatchTrace.Count > 0)
            {
                ImGui.TableNextRow();
                _ = ImGui.TableNextColumn(); ImGui.TextUnformatted("Catalog matches");
                _ = ImGui.TableNextColumn(); RenderUnformattedWrapped(string.Join(Environment.NewLine, section.MatchTrace));
            }
            ImGui.EndTable();
        }
    }

    private static void RenderUnformattedWrapped(string text)
    {
        ImGui.PushTextWrapPos();
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
    }

    private static string JoinMatchedRawText(IReadOnlyList<string> matchTrace, string classification)
    {
        string prefix = $"{classification}: ";
        List<string> rawMods = [];
        foreach (string trace in matchTrace)
        {
            if (!trace.StartsWith(prefix, StringComparison.Ordinal))
                continue;

            int matchSeparator = trace.IndexOf(" => ", prefix.Length, StringComparison.Ordinal);
            if (matchSeparator > prefix.Length)
                rawMods.Add(trace[prefix.Length..matchSeparator]);
        }

        return string.Join(Environment.NewLine, rawMods);
    }

    private static string JoinModTexts(IReadOnlyList<AltarWeightedModTelemetrySnapshot> mods)
    {
        if (mods.Count == 0) return string.Empty;
        if (mods.Count == 1) return mods[0].Text;
        StringBuilder sb = new();
        for (int i = 0; i < mods.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append(mods[i].Text);
        }
        return sb.ToString();
    }

    private void RenderHoveredItemSection()
    {
        if (!ImGui.CollapsingHeader("Hovered Item", ImGuiTreeNodeFlags.DefaultOpen))
            return;

        DebugTelemetrySnapshot snap = _lastSnapshot ?? DebugTelemetrySnapshot.Empty;
        HoveredItemMetadataTelemetrySnapshot h = snap.HoveredItem;

        ImGui.Spacing();
        InlineRow(
            ("Labels Available", BoolStr(h.LabelsAvailable), BoolColor(h.LabelsAvailable)),
            ("Cursor In Window", BoolStr(h.CursorInsideWindow), BoolColor(h.CursorInsideWindow)),
            ("Has Item", BoolStr(h.HasHoveredItem), BoolColor(h.HasHoveredItem))
        );

        if (h.HasHoveredItem)
        {
            ImGui.Spacing();
            DrawLiteralWrapped($"Item: {h.GroundItemName}");
            DrawLiteralWrapped($"Entity: {h.EntityPath}");
            DrawLiteralWrapped($"Metadata: {h.MetadataPath}");
        }
    }

    private void RenderInventorySection()
    {
        if (!ImGui.CollapsingHeader("Inventory", ImGuiTreeNodeFlags.DefaultOpen))
            return;

        DebugTelemetrySnapshot snap = _lastSnapshot ?? DebugTelemetrySnapshot.Empty;
        InventoryTelemetrySnapshot inv = snap.Inventory;

        InventoryDebugSnapshot id = inv.Inventory;
        if (!id.HasData)
        {
            DrawLiteralColored(CMuted, "No inventory debug data yet");
            return;
        }

        DrawLiteralColored(CInfo, $"Stage: {id.Stage}  Seq: {id.Sequence}");

        ImGui.Spacing();
        InlineRow(
            ("Full", BoolStr(id.InventoryFull), id.InventoryFull ? CWarn : CGreen),
            ("Slots", $"{id.OccupiedCells}/{id.CapacityCells}", CWhite),
            ("Allow Pickup", BoolStr(id.DecisionAllowPickup), BoolColor(id.DecisionAllowPickup))
        );

        if (!string.IsNullOrEmpty(id.GroundItemName))
            DrawLiteralWrapped($"Ground: {id.GroundItemName}");

        DrawLiteralWrapped($"Fit: {id.Fit.Status} | Item: {id.Fit.ItemWidth}x{id.Fit.ItemHeight} | Grid: {id.Fit.InventoryWidth}x{id.Fit.InventoryHeight} | Warning trigger: {InventoryFullWarningOverlay.ShouldShowInventoryPickupBlockedWarning(id)}");

        if (!string.IsNullOrEmpty(id.Notes))
            DrawLiteralColored(CMuted, $"Note: {id.Notes}");

        RenderTrail("Recent Stages", inv.InventoryTrail, 10);
    }

    private void RenderBlightSection()
    {
        if (!ImGui.CollapsingHeader("Blight", ImGuiTreeNodeFlags.DefaultOpen))
            return;

        if (_blight == null)
        {
            DrawLiteralColored(CMuted, "Blight service unavailable");
            return;
        }

        IReadOnlyList<string> stages = _blight.DebugStages;

        BlightPlan? plan = _blight.CurrentPlan;
        if (plan != null)
        {
            string summary = plan.DebugSummary;
            int bracketIdx = summary.IndexOf(" [", StringComparison.Ordinal);
            if (bracketIdx > 0)
            {
                DrawLiteralColored(CInfo, $"Plan v{plan.Version} ({summary[..bracketIdx]})");
                ImGui.PushTextWrapPos(0);
                DrawLiteralColored(CDim, $"{summary[bracketIdx..]}");
                ImGui.PopTextWrapPos();
            }
            else
            {
                DrawLiteralColored(CInfo, $"Plan v{plan.Version} ({summary})");
            }

            DrawLiteralColored(plan.IsComplete ? CGreen : CWarn, plan.IsComplete ? " Plan complete" : " Plan in progress");

            if (ImGui.BeginTable("PlanSteps", 5, ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.NoHostExtendX | ImGuiTableFlags.Borders))
            {
                ImGui.TableSetupColumn("#", ImGuiTableColumnFlags.WidthFixed, 28f);
                ImGui.TableSetupColumn("Action", ImGuiTableColumnFlags.WidthFixed, 52f);
                ImGui.TableSetupColumn("Type", ImGuiTableColumnFlags.WidthFixed, 75f);
                ImGui.TableSetupColumn("Level", ImGuiTableColumnFlags.WidthFixed, 40f);
                ImGui.TableSetupColumn("Position", ImGuiTableColumnFlags.WidthFixed, 130f);
                ImGui.TableHeadersRow();

                int maxShow = Math.Min(plan.Steps.Count, 10);
                for (int i = 0; i < maxShow; i++)
                {
                    BlightPlanStep s = plan.Steps[i];
                    ImGui.TableNextRow();
                    _ = ImGui.TableNextColumn();
                    if (i == plan.CurrentStepIndex) DrawLiteralColored(CInfo, $"> {i + 1}");
                    else ImGui.TextUnformatted($"  {i + 1}");
                    _ = ImGui.TableNextColumn();
                    DrawLiteralColored(s.IsSpecializationStep ? CSpecialAction : s.Action == BlightPlanAction.Build ? CBuildAction : CUpgradeAction,
                        s.ActionLabel);
                    _ = ImGui.TableNextColumn();
                    string targetName = _blight.GetStepTargetName(s);
                    DrawLiteralColored(BlightTowerColors.AsVector4(s.TowerType), targetName);
                    _ = ImGui.TableNextColumn();
                    DrawLiteralColored(CGreen, $"{s.TargetLevel}");
                    _ = ImGui.TableNextColumn();
                    ImGui.TextUnformatted($"({s.FoundationPosition.X:F0},{s.FoundationPosition.Y:F0})");
                }
                if (plan.Steps.Count > maxShow)
                {
                    ImGui.TableNextRow();
                    _ = ImGui.TableNextColumn();
                    DrawLiteralColored(CDim, $"... {plan.Steps.Count - maxShow} more");
                }
                ImGui.EndTable();
            }
        }
        else
        {
            DrawLiteralColored(CMuted, "Plan not yet computed");
        }

        IReadOnlyList<(Entity Entity, string TowerId)> towerEntities = _blight.TowerEntities;
        if (towerEntities.Count > 0)
        {
            ImGui.Spacing();
            DrawLiteralColored(CHeader, "Towers:");
            if (ImGui.BeginTable("TowerEntities", 4, ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.NoHostExtendX))
            {
                ImGui.TableSetupColumn("#", ImGuiTableColumnFlags.WidthFixed, 24f);
                ImGui.TableSetupColumn("Pos", ImGuiTableColumnFlags.WidthFixed, 125f);
                ImGui.TableSetupColumn("Type", ImGuiTableColumnFlags.WidthFixed, 100f);
                ImGui.TableSetupColumn("Level", ImGuiTableColumnFlags.WidthFixed, 55f);
                ImGui.TableHeadersRow();

                for (int t = 0; t < towerEntities.Count; t++)
                {
                    (Entity e, string tid) = towerEntities[t];
                    BlightTowerType? mapped = BlightService.MapTowerIdToType(tid);
                    if (mapped == null) continue;
                    int level = BlightHelpers.DetectUpgradeRankFromEntityPath(e);

                    BlightTowerInfo? towerInfo = BlightTowerData.FindByDatId(tid);
                    string typeLabel = towerInfo is { Specialization: not TowerSpecialization.None } && level >= BlightTowerData.MaxUpgradeLevel && level >= 2
                        ? BlightTowerData.SpecDisplayName(towerInfo.Value)
                        : BlightTowerData.DisplayName(mapped.Value);

                    ImGui.TableNextRow();
                    _ = ImGui.TableNextColumn();
                    ImGui.TextUnformatted(t.ToString());
                    _ = ImGui.TableNextColumn();
                    ImGui.TextUnformatted($"({e.GetClickItGridPosition().X:F0},{e.GetClickItGridPosition().Y:F0})");
                    _ = ImGui.TableNextColumn();
                    DrawLiteralColored(BlightTowerColors.AsVector4(mapped.Value), typeLabel);
                    _ = ImGui.TableNextColumn();
                    DrawLiteralColored(level >= 3 ? CGreen : CWhite, $"{level}");
                }
                ImGui.EndTable();
            }
        }

        IReadOnlyList<BlightCachedTower> knownTowers = _blight.KnownTowers;
        int foundationCount = 0;
        for (int i = 0; i < knownTowers.Count; i++)
            if (knownTowers[i].UpgradeLevel == 0)
                foundationCount++;
        if (foundationCount > 0)
        {
            ImGui.Spacing();
            DrawLiteralColored(CHeader, $"Foundations: {foundationCount}");
            if (ImGui.BeginTable("BlightFoundations", 3, ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.NoHostExtendX))
            {
                ImGui.TableSetupColumn("#", ImGuiTableColumnFlags.WidthFixed, 24f);
                ImGui.TableSetupColumn("Pos", ImGuiTableColumnFlags.WidthFixed, 125f);
                ImGui.TableSetupColumn("Planned", ImGuiTableColumnFlags.WidthFixed, 100f);
                ImGui.TableHeadersRow();

                int idx = 0;
                for (int i = 0; i < knownTowers.Count; i++)
                {
                    BlightCachedTower t = knownTowers[i];
                    if (t.UpgradeLevel > 0)
                        continue;
                    ImGui.TableNextRow();
                    _ = ImGui.TableNextColumn();
                    ImGui.TextUnformatted(idx.ToString());
                    _ = ImGui.TableNextColumn();
                    ImGui.TextUnformatted($"({t.WorldPosition.X:F0},{t.WorldPosition.Y:F0})");
                    _ = ImGui.TableNextColumn();
                    bool planned = t.PlannedTowerType != t.TowerType;
                    if (planned)
                        DrawLiteralColored(BlightTowerColors.AsVector4(t.PlannedTowerType), t.PlannedTowerType.ToString());
                    else
                        DrawLiteralColored(CDim, "-");
                    idx++;
                }
                ImGui.EndTable();
            }
        }

        try
        {
            LaneCoverageResult[]? coverage = _blight.TryGetCachedCoverage();
            if (coverage is { Length: > 0 })
            {
                ImGui.Spacing();
                int segTotal = 0, segCovered = 0, segUncovered = 0;
                foreach (LaneCoverageResult r in coverage)
                {
                    if (!BlightLaneTopology.IsRealLaneSegment(r))
                        continue;
                    segTotal++;
                    if (r.IsFullyCovered) segCovered++;
                    else segUncovered++;
                }
                DrawLiteralColored(CHeader, $"Coverage: {segCovered}/{segTotal} covered, {segUncovered} uncovered");
                ImGui.SameLine();
                if (ImGui.Button(_settings.BlightDebugShowLaneLabels.Value ? "Lane labels: ON" : "Lane labels: OFF"))
                {
                    _settings.BlightDebugShowLaneLabels.Value = !_settings.BlightDebugShowLaneLabels.Value;
                    _settings.TransientState.UiPersistence.MarkOverlayChange();
                }

                if (!ReferenceEquals(coverage, _covTreeCoverage))
                {
                    _covTreeCoverage = coverage;
                    _covTreePositions.Clear();
                    _covTreeBranchData.Clear();
                    _covTreeForests.Clear();
                    _covTreeUnassigned.Clear();

                    (List<NumericsVector2> positions, List<(PumpBranch Branch, List<int> Segments)> branchData, List<int> unassignedSegments, List<List<int>>? children, List<List<BlightLaneNode>>? forests) = _blight.GetBranchDebug();
                    _covTreePositions.AddRange(positions);
                    _covTreeBranchData.AddRange(branchData);
                    _covTreeUnassigned.AddRange(unassignedSegments);
                    if (children != null && forests != null)
                        _covTreeForests.AddRange(forests);
                }
                RenderCoverageTree(coverage, _covTreePositions, _covTreeBranchData, _covTreeForests, _covTreeUnassigned);
            }
        }
        catch (Exception ex)
        {
            DrawLiteralColored(CWarn, $"Coverage unavailable: {ex.GetType().Name}");
        }

        ImGui.Spacing();
        if (ImGui.CollapsingHeader("Tower Dat (radius table)"))
        {
            long now = Environment.TickCount64;
            if (now - _lastTowerDatDumpMs > 1000)
            {
                _lastTowerDatDump = _blight.DumpBlightTowerDat();
                _lastTowerDatDumpMs = now;
            }
            ImGui.PushTextWrapPos(0);
            DrawLiteralColored(CDim, _lastTowerDatDump ?? "(Blight dat not loaded)");
            ImGui.PopTextWrapPos();
        }

        RenderTrail("Recent Stages", stages, 12);

        RenderTrail("Executor Events", _blight.ExecutorEvents, 30);

        RenderBlightChestDebug();
    }

    private void RenderBlightChestDebug()
    {
        ElementTreeInspector? inspector = _blight?.BlightChestDebug;
        if (inspector == null)
            return;

        ElementTreeDebugUi.DrawSection(inspector, "Blight Chest Debug", ref _blightChestDebugSelectedIndex);
    }

    private void RenderCoverageTree(
        LaneCoverageResult[] coverage,
        List<NumericsVector2> positions,
        List<(PumpBranch Branch, List<int> Segments)> branchData,
        List<List<BlightLaneNode>> forests,
        List<int> unassigned)
    {
        BlightService? blight = _blight;
        if (blight == null || (branchData.Count == 0 && unassigned.Count == 0))
            return;

        bool havePositions = positions.Count == coverage.Length;
        IBlightTowerStrategy strategy = blight.CurrentStrategy;
        IReadOnlySet<BlightTowerType> coverageTypes = BlightCoverageFlags.ForStrategy(strategy);
        string Pt(NumericsVector2 p) => havePositions ? $"({p.X:F0},{p.Y:F0})" : "";
        string Flags(LaneCoverageResult r) => BlightCoverageFlags.Format(r, coverageTypes);
        Vector4 SegTextColor(LaneCoverageResult seg)
        {
            if (seg.IsPhantom) return CWhite;
            Color c = BlightCoverageFlags.GetLaneColor(seg, strategy);
            return Vec4(HostColor.Rgba(c.R, c.G, c.B, (byte)255));
        }

        // Only the top-most branch headers are collapsed by default; their sub-lanes stay open.
        void RenderLane(BlightLaneNode lane)
        {
            if (lane.Segments.Count == 0)
            {
                for (int c = 0; c < lane.Children.Count; c++)
                    RenderLane(lane.Children[c]);
                return;
            }

            LaneCoverageResult first = coverage[lane.Segments[0]];
            LaneCoverageResult last = coverage[lane.Segments[lane.Segments.Count - 1]];
            LaneCoverageResult aggregate = BlightLaneTopology.AggregateLane(lane, coverage);
            ImGui.PushStyleColor(ImGuiCol.Text, SegTextColor(aggregate));
            string label = $"{lane.Name} {Pt(first.Midpoint)}->{Pt(last.Midpoint)} {Flags(aggregate)}";
            if (ImGui.TreeNodeEx($"{label}##covrow{lane.Name}", ImGuiTreeNodeFlags.DefaultOpen))
            {
                for (int s = 0; s < lane.Segments.Count; s++)
                {
                    LaneCoverageResult seg = coverage[lane.Segments[s]];
                    ImGui.PushStyleColor(ImGuiCol.Text, SegTextColor(seg));
                    ImGui.TreeNodeEx(
                        $"{lane.Name}.{s + 1} {Pt(seg.Midpoint)} {Flags(seg)}##covseg{lane.Name}.{s}",
                        ImGuiTreeNodeFlags.Leaf | ImGuiTreeNodeFlags.NoTreePushOnOpen);
                    ImGui.PopStyleColor();
                }
                for (int c = 0; c < lane.Children.Count; c++)
                    RenderLane(lane.Children[c]);
                ImGui.TreePop();
            }
            ImGui.PopStyleColor();
        }

        for (int b = 0; b < branchData.Count; b++)
        {
            (PumpBranch branch, List<int> segments) = branchData[b];
            char branchLetter = (char)('A' + (b % 26));
            if (branch.CoverageSegment < 0)
            {
                ImGui.TreeNodeEx(
                    $"Branch {branchLetter} (cached) ({branch.Anchor.X:F0},{branch.Anchor.Y:F0})",
                    ImGuiTreeNodeFlags.Leaf | ImGuiTreeNodeFlags.NoTreePushOnOpen);
                continue;
            }

            if (ImGui.TreeNodeEx($"Branch {branchLetter} ({segments.Count} segs)##covbranch{branchLetter}"))
            {
                List<BlightLaneNode> forest = forests[b];
                for (int l = 0; l < forest.Count; l++)
                    RenderLane(forest[l]);
                ImGui.TreePop();
            }
        }

        // Lane segments no branch claims (incl. unattached chain heads) stay visible for diagnosis.
        if (unassigned.Count > 0)
        {
            if (ImGui.TreeNodeEx($"Unassigned ({unassigned.Count})##covunassigned"))
            {
                for (int u = 0; u < unassigned.Count; u++)
                {
                    int segment = unassigned[u];
                    LaneCoverageResult seg = coverage[segment];
                    NumericsVector2 pos = havePositions ? positions[segment] : seg.Midpoint;
                    ImGui.PushStyleColor(ImGuiCol.Text, SegTextColor(seg));
                    ImGui.TreeNodeEx(
                        $"U{u + 1} {Pt(pos)} {Flags(seg)}##covsegU{u}",
                        ImGuiTreeNodeFlags.Leaf | ImGuiTreeNodeFlags.NoTreePushOnOpen);
                    ImGui.PopStyleColor();
                }
                ImGui.TreePop();
            }
        }
    }

    internal void CopyAllToClipboard()
    {
        var report = CaptureReport();
        _ = Task.Run(report.CopyAllToClipboardCore);
    }

    private ImGuiDebugOverlay CaptureReport()
    {
        // Give each background report its own captured snapshots so later draws or copy requests cannot replace them mid-report.
        return new ImGuiDebugOverlay(_settings, _performanceMonitor, _blight, _telemetrySource, _areaService, _isInMapProvider, _offscreenDiagnostics)
        {
            _lastSnapshot = _telemetrySource?.GetSnapshot() ?? _lastSnapshot,
            _lastPerformance = _performanceMonitor?.GetDebugSnapshot() ?? _lastPerformance,
            _lastBlockedUiReason = _areaService?.BlockedUiReadFailure,
        };
    }

    internal string BuildBenchmarkLine()
        => string.Join(" | ", CaptureReport().BuildReport().Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Replace("\u2028", " ").Replace("\u2029", " ");

    private void CopyAllToClipboardCore()
    {
        long start = Stopwatch.GetTimestamp();
        long allocStart = GC.GetAllocatedBytesForCurrentThread();
        try
        {
            _ = ClipboardText.TryCopy(BuildReport(includeOffscreenDiagnostics: true));
        }
        finally
        {
            PerformanceMonitor? perf = _performanceMonitor;
            if (perf != null)
            {
                perf.RecordProcessingTiming(ProcessingSection.GameStateDump,
                    (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency);
                perf.RecordAllocation(ProcessingSection.GameStateDump,
                    GC.GetAllocatedBytesForCurrentThread() - allocStart);
            }
        }
    }

    private string BuildReport(bool includeOffscreenDiagnostics = false)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"ClickIt Debug Information");
        sb.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine();

        // Copy All includes every section regardless of the visible toggles.
        AppendReportSection(sb, "Status", AppendStatus);
        AppendReportSection(sb, "Performance", AppendPerformance);
        AppendReportSection(sb, "Recent Errors", AppendErrors);
        AppendReportSection(sb, "Click", AppendClick);
        AppendReportSection(sb, "Crafting", AppendCrafting);
        AppendReportSection(sb, "Labels", AppendLabels);
        if (includeOffscreenDiagnostics && _offscreenDiagnostics != null)
            AppendReportSection(sb, "Offscreen candidates", output => output.AppendLine(_offscreenDiagnostics()));
        AppendReportSection(sb, "Pathfinding", AppendPathfinding);
        AppendReportSection(sb, "Skill Automation", AppendSkillAutomation);
        sb.AppendLine("--- Delve Flare ---");
        sb.AppendLine($"  {_lastSnapshot?.FlareDebug ?? "unavailable"}");
        sb.AppendLine();
        AppendReportSection(sb, "Ultimatum", AppendUltimatum);
        AppendReportSection(sb, "Altar", AppendAltar);
        AppendReportSection(sb, "Hovered Item", AppendHoveredItem);
        AppendReportSection(sb, "Inventory", AppendInventory);
        AppendReportSection(sb, "Blight", AppendBlight);
        AppendReportSection(sb, "Delve", AppendDelve);
        AppendReportSection(sb, "Expedition", output => AppendMechanic(output, "Expedition", _lastSnapshot?.Click.ExpeditionTrail));
        AppendReportSection(sb, "Ritual", output => AppendMechanic(output, "Ritual", _lastSnapshot?.Click.RitualTrail,
            _lastSnapshot?.Click.RitualPricing, _lastSnapshot?.Click.RitualDecisions));

        return sb.ToString();
    }

    private static void AppendMechanic(StringBuilder sb, string title, IReadOnlyList<string>? trail, IReadOnlyList<string>? pricing = null,
        IReadOnlyList<string>? decisions = null)
    {
        sb.AppendLine($"--- {title} ---");
        if (pricing is { Count: > 0 }) foreach (string line in pricing) sb.AppendLine($"  {line}");
        if (decisions is { Count: > 0 })
        {
            sb.AppendLine("  Decisions");
            foreach (string line in decisions) sb.AppendLine($"  {line}");
        }
        if (trail is { Count: > 0 }) foreach (string line in trail) sb.AppendLine($"  {line}");
        else if (decisions is not { Count: > 0 }) sb.AppendLine("  No diagnostic events yet");
        sb.AppendLine();
    }

    internal static void AppendReportSection(StringBuilder sb, string name, Action<StringBuilder> append)
    {
        try
        {
            append(sb);
        }
        catch (Exception ex)
        {
            sb.AppendLine($"  {name} unavailable: {ex.GetType().Name}");
            sb.AppendLine();
        }
    }

    private void AppendStatus(StringBuilder sb)
    {
        sb.AppendLine("--- Status ---");
        StatusTelemetrySnapshot? s = _lastSnapshot?.Status;
        if (s == null) { sb.AppendLine("  (no data)"); sb.AppendLine(); return; }
        sb.AppendLine($"  Game Controller: {s.GameControllerAvailable}");
        sb.AppendLine($"  In Game: {s.InGame}");
        sb.AppendLine($"  Entity List Valid: {s.EntityListValid}");
        sb.AppendLine($"  Player Valid: {s.PlayerValid}");
        sb.AppendLine($"  Area: {s.CurrentAreaName}");
        sb.AppendLine($"  Visible Labels: {(s.VisibleItemsAvailable ? s.VisibleItemCount.ToString() : "N/A")}");
        sb.AppendLine($"  Cached Labels: {(s.CachedLabelsAvailable ? s.CachedLabelCount.ToString() : "N/A")}");
        if (_lastBlockedUiReason is string blockedUiReason)
            sb.AppendLine($"  Clicking Paused: {blockedUiReason}");
        if (s.PlayerPositionAvailable)
            sb.AppendLine($"  Player Pos: ({s.PlayerPositionX:F1}, {s.PlayerPositionY:F1})");
        sb.AppendLine();
    }

    private void AppendPerformance(StringBuilder sb)
    {
        sb.AppendLine("--- Performance ---");
        PerformanceMetricsSnapshot perf = _lastPerformance;
        double fps = perf.Fps.Current;
        if (perf.Fps.Max > 0)
            sb.AppendLine($"  FPS: {perf.Fps.Current:F1} (avg: {perf.Fps.Average:F1}, max: {perf.Fps.Max:F1})");
        sb.AppendLine($"  Memory: {FormatMemoryMb(perf.Memory.ProcessWorkingSetMb)} (managed {FormatMemoryMb(perf.Memory.ManagedHeapMb)}, gen2 {FormatMemoryMb(perf.Memory.Gen2Mb)}, loh {FormatMemoryMb(perf.Memory.LohMb)}, frag {FormatMemoryMb(perf.Memory.FragmentedMb)}, load {perf.Memory.MemoryLoadPercent:F0}%)");
        sb.AppendLine($"  GC Pause: last={perf.Memory.GcPauseLastMs:F0}ms avg={perf.Memory.GcPauseAvgMs:F0}ms max={perf.Memory.GcPauseMaxMs:F0}ms time%={perf.Memory.GcPauseTimePercent:F1}");
        if (perf.Render.SampleCount > 0)
        {
            sb.AppendLine($"  Render: {perf.Render.LastMs:F0} ms (avg: {perf.Render.AverageMs:F2}, max: {perf.Render.MaxMs:F0})");
            AppendTimingTotalLine(sb, "  Render Total", perf.RenderTableTotal);
            foreach ((string label, Func<PerformanceMetricsSnapshot, TimingMetricsSnapshot> get) in PerformanceTableRows.Render)
                AppendTimingLine(sb, $"    {label}", get(perf));
        }
        RenderingTelemetrySnapshot? r = _lastSnapshot?.Rendering;
        if (r != null)
            sb.AppendLine($"  Queue: text={r.PendingTextCount}, frames={r.PendingFrameCount}");
        if (fps > 0 && perf.Memory.DlrSections is { } dlrSections)
        {
            sb.AppendLine("  DLR (estimated ms/frame, last/avg/max):");
            sb.AppendLine($"    Total: {perf.Memory.DlrReadsMsLastPerSec / fps:F2}/{perf.Memory.DlrReadsMsAvgPerSec / fps:F2}/{perf.Memory.DlrReadsMsMaxPerSec / fps:F2}");
            foreach ((string label, ProcessingSection section) in PerformanceTableRows.Dlr)
            {
                int index = (int)section;
                if (index < 0 || index >= dlrSections.Count)
                    continue;
                DlrSectionSnapshot dlr = dlrSections[index];
                if (dlr.ReadsMaxPerSec > 0 || dlr.ReadsAvgPerSec > 0)
                    sb.AppendLine($"    {label}: {dlr.MsLastPerSec / fps:F2}/{dlr.MsAvgPerSec / fps:F2}/{dlr.MsMaxPerSec / fps:F2}");
            }
        }
        if (perf.ProcessingTotal.SampleCount > 0)
        {
            AppendTimingTotalLine(sb, "  Processing Sections (sum last/avg; worst max, ms/run)", perf.ProcessingTotal);
            foreach ((string label, ProcessingSection section, PerfBreakdownKind breakdown) in PerformanceTableRows.Processing)
            {
                if (breakdown == PerfBreakdownKind.Click)
                {
                    AppendRunTimingLine(sb, "    Click", perf.GetProcessingSection(ProcessingSection.Click));
                    AppendClickBreakdownTimingLines(sb, perf);
                    AppendClickFrequencyTargetLines(sb, perf);
                    continue;
                }
                AppendRunTimingLine(sb, $"    {label}", perf.GetProcessingSection(section));
                if (breakdown == PerfBreakdownKind.Generic)
                    AppendBreakdownTimingLines(sb, perf, section);
            }
        }
        else if (PerformanceTableRows.GetClickPhases(perf).Count > 0)
        {
            sb.AppendLine("  Click phases (ms/run):");
            AppendClickFineStageTimingLines(sb, perf, PerformanceMonitor.ClickReadinessStageIndex, PerformanceMonitor.ClickActivationStageIndex);
        }
        if (perf.Allocations != null && perf.Allocations.Count > 0)
        {
            sb.AppendLine("  GC Allocations:");
            AppendGcTotalLine(sb, "    Total", perf);
            foreach (ProcessingSection section in Enum.GetValues<ProcessingSection>())
            {
                if (section == ProcessingSection.Unknown)
                    continue;
                GcAllocationSnapshot stats = perf.GetAllocationSection(section);
                if (stats.SampleCount > 0)
                {
                    GcSectionSnapshot rate = perf.Memory.GcSections is { } sections && (int)section < sections.Count
                        ? sections[(int)section] : default;
                    AppendGcLine(sb, $"    {section}", stats, rate, fps);
                    AppendBreakdownLines(sb, perf, section);
                }
            }
            LabelScanAllocationStats labelScan = perf.LabelScanAllocation;
            if (labelScan.SampleCount > 0)
            {
                double labelPeriodMs = perf.GetAllocationSection(ProcessingSection.Label).AvgPeriodMs;
                sb.AppendLine("    Label Scan breakdown:");
                AppendGcStageLine(sb, "      ListRead", labelScan.ListRead, labelPeriodMs);
                AppendGcStageLine(sb, "      ListAlloc", labelScan.ListAlloc, labelPeriodMs);
                AppendGcStageLine(sb, "      Validity", labelScan.Validity, labelPeriodMs);
                AppendGcStageLine(sb, "      Sort", labelScan.Sort, labelPeriodMs);
            }
            ClickAllocationStats click = perf.ClickAllocation;
            if (click.SampleCount > 0)
            {
                double clickPeriodMs = perf.GetAllocationSection(ProcessingSection.Click).AvgPeriodMs;
                sb.AppendLine("    Click breakdown:");
                AppendGcStageLine(sb, "      Context", click.Context, clickPeriodMs);
                AppendGcStageLine(sb, "      Acquire", click.Acquire, clickPeriodMs);
                AppendClickFineStageGcLines(sb, perf, clickPeriodMs, PerformanceMonitor.ClickMechanicScanStageIndex, PerformanceMonitor.ClickLabelScanStageIndex);
                AppendGcStageLine(sb, "      Rank", click.Rank, clickPeriodMs);
                AppendGcStageLine(sb, "      Execute", click.Execute, clickPeriodMs);
                AppendClickFineStageGcLines(sb, perf, clickPeriodMs, PerformanceMonitor.ClickResolveStageIndex, PerformanceMonitor.ClickInputStageIndex);
                AppendGcStageLine(sb, "      Post", click.Post, clickPeriodMs);
                AppendGcStageLine(sb, "      Altar", click.Altar, clickPeriodMs);
                AppendGcStageLine(sb, "      Other", click.Other, clickPeriodMs);
            }
        }
        if (perf.CoroutinesTotal.SampleCount > 0)
        {
            TimingMetricsSnapshot frameTotal = perf.CoroutinesTotalPerFrameSnapshot;
            TimingMetricsSnapshot runTotal = perf.CoroutinesTotal;
            sb.AppendLine($"  Coroutine section estimates: {frameTotal.LastMs:F2} ms/frame (avg sum: {frameTotal.AverageMs:F2}, sum of scaled run peaks: {frameTotal.MaxMs:F2}; not a measured frame peak) | ms/run: {runTotal.LastMs:F0} (avg sum: {runTotal.AverageMs:F1}, worst max: {runTotal.MaxMs:F0})");
        }
        double clickScale = perf.ClickCoroutine.PerFrameScale(perf.Fps.Current);
        foreach ((string label, Func<PerformanceMetricsSnapshot, TimingMetricsSnapshot> get, bool isSub) in PerformanceTableRows.Coroutine)
        {
            TimingMetricsSnapshot s = get(perf);
            if (isSub) AppendCoroSubLine(sb, $"    {label}", s, clickScale);
            else AppendCoroLine(sb, $"  {label} Coroutine", s, perf.Fps.Current);
            if (label == PerformanceTableRows.ClickProcessingLabel)
            {
                IReadOnlyList<BreakdownStageSnapshot> phases = PerformanceTableRows.GetClickPhases(perf);
                for (int i = 0; i < phases.Count; i++)
                    if (PerformanceTableRows.TryGetClickPhaseTiming(i, phases[i], out TimingMetricsSnapshot phase))
                        AppendCoroSubLine(sb, $"      {phases[i].Name}", phase, phase.PerFrameScale(perf.Fps.Current));
            }
        }

        if (perf.PluginUptimeSeconds is double uptime)
            sb.AppendLine($"  Plugin uptime: {uptime:F1} s");
        if (perf.ClickStartupPreparationMs is double preparation)
            sb.AppendLine($"  Click startup preparation: {preparation:F1} ms");
        if (perf.SlowClickRuns is { Count: > 0 } slowRuns)
        {
            sb.AppendLine("  Recent slow click runs:");
            foreach (string run in slowRuns)
                sb.AppendLine($"    {run}");
        }
        AppendIntervalLines(sb, perf);

        sb.AppendLine();
    }

    private static void AppendRunTimingLine(StringBuilder sb, string label, TimingMetricsSnapshot stats)
    {
        if (stats.SampleCount <= 0)
            return;
        sb.AppendLine($"{label}: {stats.LastMs:F1}/{stats.AverageMs:F1}/{stats.MaxMs:F1} ms/run");
    }

    private static void AppendClickFrequencyTargetLines(StringBuilder sb, PerformanceMetricsSnapshot perf)
    {
        if (perf.ClickTargetIntervalMs <= 0)
            return;
        sb.AppendLine($"    Click Frequency: {perf.ClickTargetIntervalMs:F0}");
        AppendRunTimingLine(sb, "      Processing", perf.GetProcessingSection(ProcessingSection.Click));
        AppendRunTimingLine(sb, "      Sleep", perf.ClickSleepTiming);
        AppendRunTimingLine(sb, "      Total", perf.ClickCoroutine);
    }

    private static void AppendClickTimingLine(StringBuilder sb, string label, TimingStageSnapshot s)
    {
        if (s.AvgMs <= 0 && s.MaxMs <= 0)
            return;
        sb.AppendLine($"{label}: {s.LastMs:F1} ms (avg {s.AvgMs:F1}, max {s.MaxMs:F1})");
    }

    // Per-section sub-stage ALLOCATION breakdown for the heavier areas (rendered under GC Allocations).
    private static void AppendBreakdownLines(StringBuilder sb, PerformanceMetricsSnapshot perf, ProcessingSection section)
    {
        if (perf.Breakdowns == null || !perf.Breakdowns.TryGetValue(section, out BreakdownStats stats) || stats.SampleCount == 0)
            return;
        double periodMs = perf.GetAllocationSection(section).AvgPeriodMs;
        sb.AppendLine($"    {section} breakdown:");
        foreach (BreakdownStageSnapshot stage in stats.Stages)
        {
            if (stage.Allocation.AvgBytesPerRun <= 0 && stage.Allocation.MaxBytesPerRun <= 0)
                continue;
            AppendGcStageLine(sb, $"      {stage.Name}", stage.Allocation, periodMs);
        }
    }

    // Per-section sub-stage TIME breakdown for the heavier areas (rendered under Processing Total).
    private static void AppendBreakdownTimingLines(StringBuilder sb, PerformanceMetricsSnapshot perf, ProcessingSection section)
    {
        if (perf.Breakdowns == null || !perf.Breakdowns.TryGetValue(section, out BreakdownStats stats) || stats.SampleCount == 0)
            return;
        foreach (BreakdownStageSnapshot stage in stats.Stages)
        {
            if (stage.Time.AvgMs <= 0 && stage.Time.MaxMs <= 0)
                continue;
            AppendClickTimingLine(sb, $"      {stage.Name}", stage.Time);
        }
    }

    private static void AppendClickBreakdownTimingLines(StringBuilder sb, PerformanceMetricsSnapshot perf)
    {
        AppendClickFineStageTimingLines(sb, perf, PerformanceMonitor.ClickReadinessStageIndex, PerformanceMonitor.ClickActivationStageIndex);
        ClickAllocationStats click = perf.ClickAllocation;
        if (click.SampleCount == 0)
            return;
        AppendClickTimingLine(sb, "      Context", click.ContextTime);
        AppendClickTimingLine(sb, "      Acquire", click.AcquireTime);
        AppendClickFineStageTimingLines(sb, perf, PerformanceMonitor.ClickMechanicScanStageIndex, PerformanceMonitor.ClickLabelScanStageIndex);
        AppendClickTimingLine(sb, "      Rank", click.RankTime);
        AppendClickTimingLine(sb, "      Execute", click.ExecuteTime);
        AppendClickFineStageTimingLines(sb, perf, PerformanceMonitor.ClickResolveStageIndex, PerformanceMonitor.ClickInputStageIndex,
            PerformanceMonitor.ClickCursorMoveStageIndex, PerformanceMonitor.ClickHoverStageIndex, PerformanceMonitor.ClickDispatchStageIndex,
            PerformanceMonitor.ClickTraversalStageIndex, PerformanceMonitor.ClickMechanicActionStageIndex,
            PerformanceMonitor.ClickBlightActionStageIndex, PerformanceMonitor.ClickSpecialLabelStageIndex,
            PerformanceMonitor.ClickAftermathStageIndex, PerformanceMonitor.ClickDebugStageIndex);
        AppendClickTimingLine(sb, "      Post", click.PostTime);
        AppendClickTimingLine(sb, "      Altar", click.AltarTime);
        AppendClickTimingLine(sb, "      Other", click.OtherTime);
    }

    // Fine-grained click sub-stage TIME lines for the dump (the stages inside Acquire/Execute).
    private static void AppendClickFineStageTimingLines(StringBuilder sb, PerformanceMetricsSnapshot perf, params int[] stageIndexes)
    {
        if (perf.Breakdowns == null || !perf.Breakdowns.TryGetValue(ProcessingSection.Click, out BreakdownStats stats) || stats.SampleCount == 0)
            return;
        foreach (int index in stageIndexes)
        {
            if (index < 0 || index >= stats.Stages.Count)
                continue;
            BreakdownStageSnapshot stage = stats.Stages[index];
            AppendClickTimingLine(sb, $"        {stage.Name}", stage.Time);
        }
    }

    // Fine-grained click sub-stage ALLOCATION lines for the dump.
    private static void AppendClickFineStageGcLines(StringBuilder sb, PerformanceMetricsSnapshot perf, double periodMs, params int[] stageIndexes)
    {
        if (perf.Breakdowns == null || !perf.Breakdowns.TryGetValue(ProcessingSection.Click, out BreakdownStats stats) || stats.SampleCount == 0)
            return;
        foreach (int index in stageIndexes)
        {
            if (index < 0 || index >= stats.Stages.Count)
                continue;
            BreakdownStageSnapshot stage = stats.Stages[index];
            if (stage.Allocation.AvgBytesPerRun <= 0 && stage.Allocation.MaxBytesPerRun <= 0)
                continue;
            AppendGcStageLine(sb, $"        {stage.Name}", stage.Allocation, periodMs);
        }
    }

    private static void AppendTimingLine(StringBuilder sb, string label, TimingMetricsSnapshot stats)
    {
        sb.AppendLine($"{label}: last={stats.LastMs:F2} avg={stats.AverageMs:F2} max={stats.MaxMs:F2}");
    }

    private static void AppendTimingTotalLine(StringBuilder sb, string label, TimingMetricsSnapshot stats)
    {
        if (stats.SampleCount <= 0)
            return;
        sb.AppendLine($"{label}: last={stats.LastMs:F2} avg={stats.AverageMs:F2} max={stats.MaxMs:F2} ms");
    }

    // Processing rows: per-frame cost (scaled by FPS) followed by the raw per-run cost.
    private static void AppendGcStageLine(StringBuilder sb, string label, AllocationStageSnapshot stats, double periodMs)
    {
        periodMs = stats.SamplePeriodMs ?? periodMs;
        double allocPerSecond = stats.AllocPerSecond ?? (periodMs > 0 ? stats.AvgBytesPerRun * 1000.0 / periodMs : 0);
        string peak = stats.PeakAvailable == false ? "unavailable" : FormatAllocRate(stats.MaxAllocPerSecond);
        string averageRate = stats.RateAvailable == false ? "unavailable" : FormatAllocRate(allocPerSecond);
        sb.AppendLine($"{label}: {averageRate} (avg {FormatBytes(stats.AvgBytesPerRun)}/run, last {FormatBytes(stats.LastBytesPerRun)}/run, max {peak}, max run {FormatBytes(stats.MaxBytesPerRun)})");
    }

    private static void AppendGcTotalLine(StringBuilder sb, string label, PerformanceMetricsSnapshot perf)
    {
        double totalPerSecond = perf.Memory.GcSectionSum.BytesAvgPerSec;
        if (totalPerSecond <= 0)
            return;
        double fps = perf.Fps.Current;
        string perFrame = fps > 0 && double.IsFinite(fps) ? FormatBytes(totalPerSecond / fps) : "-";
        sb.AppendLine($"{label}: {perFrame}/f | {FormatAllocRate(totalPerSecond)} | max {FormatAllocRate(perf.Memory.GcSectionSum.BytesMaxPerSec)} (section sum; scopes may overlap)");
    }

    private static void AppendGcLine(StringBuilder sb, string label, GcAllocationSnapshot stats, GcSectionSnapshot rate, double fps)
    {
        if (stats.SampleCount <= 0)
            return;
        string perFrame = fps > 0 && double.IsFinite(fps) ? FormatBytes(rate.BytesAvgPerSec / fps) : "-";
        sb.AppendLine($"{label}: {perFrame}/f | {FormatAllocRate(rate.BytesAvgPerSec)} | avg {FormatBytes(stats.AvgBytesPerRun)}/run | max {FormatAllocRate(rate.BytesMaxPerSec)} | max run {FormatBytes(stats.MaxBytesPerRun)}");
    }

    private static void AppendCoroLine(StringBuilder sb, string label, TimingMetricsSnapshot stats, double fps)
    {
        double scale = stats.PerFrameScale(fps);
        if (scale > 0)
            sb.AppendLine($"{label}: {stats.LastMs * scale:F2}/{stats.AverageMs * scale:F2}/{stats.MaxMs * scale:F2} estimated ms/frame (last/avg/scaled run peak) | {stats.LastMs:F1}/{stats.AverageMs:F1}/{stats.MaxMs:F1} ms/run ({stats.DutyCyclePercent:F1}%)");
        else
            sb.AppendLine($"{label}: {stats.LastMs:F0}/{stats.AverageMs:F1}/{stats.MaxMs:F0} ms/run");
    }

    private static void AppendCoroSubLine(StringBuilder sb, string label, TimingMetricsSnapshot stats, double scale)
    {
        if (stats.SampleCount <= 0)
            return;
        if (scale > 0)
            sb.AppendLine($"{label}: {stats.LastMs * scale:F2}/{stats.AverageMs * scale:F2}/{stats.MaxMs * scale:F2} estimated ms/frame (last/avg/scaled run peak) | {stats.LastMs:F1}/{stats.AverageMs:F1}/{stats.MaxMs:F1} ms/run");
        else
            sb.AppendLine($"{label}: {stats.LastMs:F0}/{stats.AverageMs:F1}/{stats.MaxMs:F0} ms/run");
    }

    private static void AppendIntervalLines(StringBuilder sb, PerformanceMetricsSnapshot perf)
    {
        if (perf.Intervals == null || perf.Intervals.Count == 0)
            return;
        sb.AppendLine("  Interval ms:");
        foreach ((string label, IntervalKind kind, _) in PerformanceTableRows.Interval)
            AppendIntervalLine(sb, $"    {label}", perf, kind);
    }

    private static void AppendIntervalLine(StringBuilder sb, string label, PerformanceMetricsSnapshot perf, IntervalKind kind)
    {
        if (perf.Intervals == null || !perf.Intervals.TryGetValue(kind, out IntervalTimingSnapshot s) || s.SampleCount <= 0)
            return;
        sb.AppendLine($"{label}: {s.LastMs:F0}/{s.AvgMs:F0}/{s.MaxMs:F0} ms");
    }

    private void AppendErrors(StringBuilder sb)
    {
        sb.AppendLine("--- Recent Errors ---");
        IReadOnlyList<string>? errors = _lastSnapshot?.Errors.RecentErrors;
        if (errors == null || errors.Count == 0)
        {
            sb.AppendLine(_lastSnapshot?.Errors.ServiceAvailable == true ? "  No recent errors" : "  Error service unavailable");
        }
        else
        {
            sb.AppendLine($"  Error Count: {errors.Count}");
            int start = Math.Max(0, errors.Count - 3);
            for (int i = start; i < errors.Count; i++)
                sb.AppendLine($"  {errors[i]}");
        }
        sb.AppendLine();
    }

    private void RenderCraftingSection()
    {
        if (!ImGui.CollapsingHeader("Crafting", ImGuiTreeNodeFlags.DefaultOpen))
            return;

        DrawLiteralWrapped(GetCraftingSettingsText());
        IReadOnlyList<string> trail = _lastSnapshot?.CraftingTrail ?? [];
        if (trail.Count == 0)
            ImGui.TextDisabled("No crafting attempts recorded");
        else
            RenderTrail("Recent actions", trail, 20);
    }

    private void AppendCrafting(StringBuilder sb)
    {
        sb.AppendLine("--- Crafting ---");
        sb.AppendLine($"  {GetCraftingSettingsText()}");
        IReadOnlyList<string> trail = _lastSnapshot?.CraftingTrail ?? [];
        if (trail.Count == 0)
            sb.AppendLine("  No crafting attempts recorded");
        else
            AppendTrailSb(sb, "  Recent actions", trail, 40);
        sb.AppendLine();
    }

    private string GetCraftingSettingsText()
        => $"Harvest: {_settings.ClickHarvest.Value} | Upgrade Magic: {_settings.HarvestIdentifyScourAlchMagic.Value} | Alch Normal: {_settings.HarvestAlchNormal.Value} | Essences: {_settings.ClickEssences.Value}";

    private void AppendClick(StringBuilder sb)
    {
        sb.AppendLine("--- Click ---");
        if (_lastSnapshot != null)
        {
            ClickTelemetrySnapshot click = _lastSnapshot.Click;
            sb.AppendLine($"  Service Available: {click.ServiceAvailable}");
            sb.AppendLine("  Settings:");
            foreach (string line in click.Settings.SummaryLines)
                sb.AppendLine($"    {line}");

            ClickDebugSnapshot c = click.Click;
            if (c.HasData)
            {
                sb.AppendLine($"  Stage: {c.Stage} Seq: {c.Sequence}");
                sb.AppendLine($"  Mechanic: {c.MechanicId}");
                sb.AppendLine($"  Distance: {c.Distance:F1}");
                sb.AppendLine($"  Entity: {c.EntityPath}");
                sb.AppendLine($"  World Raw: ({c.WorldScreenRaw.X:F1},{c.WorldScreenRaw.Y:F1})");
                sb.AppendLine($"  World Abs: ({c.WorldScreenAbsolute.X:F1},{c.WorldScreenAbsolute.Y:F1})");
                sb.AppendLine($"  Click Pos: ({c.ResolvedClickPoint.X:F1},{c.ResolvedClickPoint.Y:F1})");
                sb.AppendLine($"  Center InWnd/Clickable: {c.CenterInWindow}/{c.CenterClickable}");
                sb.AppendLine($"  Resolved InWnd/Clickable: {c.ResolvedInWindow}/{c.ResolvedClickable}");
                sb.AppendLine($"  Resolved: {c.Resolved} Note: {c.Notes}");
            }
            AppendTrailSb(sb, "  Runtime Log", click.RuntimeLogTrail, 30);
            AppendTrailSb(sb, "  Recent Stages", click.ClickTrail, 100);
        }
        sb.AppendLine();
    }

    private void AppendLabels(StringBuilder sb)
    {
        sb.AppendLine("--- Labels ---");
        if (_lastSnapshot != null)
        {
            LabelTelemetrySnapshot label = _lastSnapshot.Label;
            sb.AppendLine($"  Service Available: {label.ServiceAvailable}");
            sb.AppendLine($"  Labels Available: {label.LabelsAvailable}");
            if (label.LabelsAvailable)
            {
                sb.AppendLine($"  Total Visible: {label.TotalVisibleLabels}");
                sb.AppendLine($"  With Entity Path: {label.ValidVisibleLabels}");
            }
            LabelDebugSnapshot ld = label.Label;
            if (ld.HasData)
            {
                sb.AppendLine($"  Stage: {ld.Stage} Seq: {ld.Sequence}");
                sb.AppendLine($"  Range: {ld.StartIndex}-{ld.EndExclusive} Total: {ld.TotalLabels}");
                sb.AppendLine($"  Considered: {ld.ConsideredCandidates}");
                sb.AppendLine($"  Selected: {ld.SelectedMechanicId}");
                if (!string.IsNullOrEmpty(ld.Notes))
                    sb.AppendLine($"  Note: {ld.Notes}");
            }
            AppendTrailSb(sb, "  Recent Stages", label.LabelTrail, 100);
        }
        sb.AppendLine();
    }

    private void AppendPathfinding(StringBuilder sb)
    {
        sb.AppendLine("--- Pathfinding ---");
        if (_lastSnapshot != null)
        {
            PathfindingTelemetrySnapshot pf = _lastSnapshot.Pathfinding;
            sb.AppendLine($"  Service Available: {pf.ServiceAvailable}");
            if (pf.ServiceAvailable)
            {
                PathfindingDebugSnapshot data = pf.Pathfinding;
                sb.AppendLine($"  Terrain Loaded: {data.TerrainLoaded}");
                sb.AppendLine($"  Last Attempt Age: {(data.LastAttemptAgeMs.HasValue ? $"{data.LastAttemptAgeMs.Value} ms" : "none")}");
                sb.AppendLine($"  Active Path: {data.HasActivePath}");
                sb.AppendLine($"  Grid: {data.AreaWidth} x {data.AreaHeight}");
                sb.AppendLine($"  Expanded Nodes: {data.LastExpandedNodes}");
                sb.AppendLine($"  Path Length: {data.LastPathLength}");
                sb.AppendLine($"  Compute: {data.LastComputeMs} ms");
                sb.AppendLine($"  Goal Mode: {(data.LastGoalResolutionUsedFallback ? "Fallback" : "Direct")}");
                sb.AppendLine($"  Start=({data.LastStart.X},{data.LastStart.Y}) Req=({data.LastRequestedGoal.X},{data.LastRequestedGoal.Y}) Res=({data.LastResolvedGoal.X},{data.LastResolvedGoal.Y})");
                if (!string.IsNullOrWhiteSpace(data.SearchSummary))
                    sb.AppendLine($"  Search: {data.SearchSummary}");
                if (!string.IsNullOrWhiteSpace(data.GoalAreaMap))
                {
                    sb.AppendLine("  Goal area (target at center; Y increases downward): T target, G selected goal, # blocked, . unvisited, x explored, o discovered, ? outside grid");
                    foreach (string row in data.GoalAreaMap.Split('\n'))
                        sb.AppendLine($"    {row}");
                }
                if (!string.IsNullOrWhiteSpace(data.LastGoalResolutionNote))
                    sb.AppendLine($"  Goal Note: {data.LastGoalResolutionNote}");
                if (!string.IsNullOrWhiteSpace(data.LastFailureReason))
                    sb.AppendLine($"  Failure: {data.LastFailureReason}");
                sb.AppendLine($"  Target Path: {data.LastTargetPath ?? "<none>"}");
            }

            OffscreenMovementDebugSnapshot offscreen = pf.OffscreenMovement;
            if (offscreen.HasData)
            {
                sb.AppendLine("  Offscreen Movement:");
                sb.AppendLine($"    Stage: {offscreen.Stage} built={offscreen.BuiltPath} fromPath={offscreen.ResolvedFromPath} clickPoint={offscreen.ResolvedClickPoint}");
                if (!string.IsNullOrWhiteSpace(offscreen.MovementSkillDebug))
                    sb.AppendLine($"    Skill: {offscreen.MovementSkillDebug}");
                sb.AppendLine($"    Target: {offscreen.TargetPath}");
                Vector2 td = offscreen.TargetScreen - offscreen.WindowCenter;
                Vector2 cd = offscreen.ClickScreen - offscreen.WindowCenter;
                sb.AppendLine($"    Grid P=({offscreen.PlayerGrid.X:F0},{offscreen.PlayerGrid.Y:F0}) T=({offscreen.TargetGrid.X:F0},{offscreen.TargetGrid.Y:F0})");
                sb.AppendLine($"    Target Delta=({td.X:F1},{td.Y:F1}) dir={ToCompass(td)}");
                sb.AppendLine($"    Click Delta=({cd.X:F1},{cd.Y:F1}) dir={ToCompass(cd)}");
                sb.AppendLine($"    Center=({offscreen.WindowCenter.X:F1},{offscreen.WindowCenter.Y:F1}) Target=({offscreen.TargetScreen.X:F1},{offscreen.TargetScreen.Y:F1}) Click=({offscreen.ClickScreen.X:F1},{offscreen.ClickScreen.Y:F1})");
            }
            AppendTrailSb(sb, "  Recent Stages", pf.OffscreenMovementTrail, 40);
            AppendTrailSb(sb, "  Recent Events", pf.RecentEvents, 40);
        }
        sb.AppendLine();
    }

    private void AppendSkillAutomation(StringBuilder sb)
    {
        sb.AppendLine("--- Skill Automation ---");
        SkillAutomationTelemetrySnapshot data = (_lastSnapshot ?? DebugTelemetrySnapshot.Empty).SkillAutomation;
        if (_lastSnapshot?.WhispersAutomation is { } whispers)
            AppendMonsterSkill(sb, "Whispers of the Damned", whispers);
        if (data.CooldownSkills is { } cooldown)
        {
            sb.AppendLine($"  Cooldown Skills: {cooldown.Status}");
            sb.AppendLine($"  Order: To Me!: {cooldown.OrderToMe}");
            sb.AppendLine($"  Convocation: {cooldown.Convocation}");
        }
        sb.AppendLine($"  Service Available: {data.ServiceAvailable}");
        if (!data.ServiceAvailable)
        {
            sb.AppendLine($"  Status: {data.Status}");
            sb.AppendLine();
            return;
        }
        if (data.IsContingencyPlan)
        {
            AppendMonsterSkill(sb, "Contingency Plan", data);
            return;
        }
        sb.AppendLine($"  Settings: castOnMercenaries={data.CastOnMercenaries} castOnAnimateGuardian={data.CastOnAnimateGuardian} castOnSpectres={data.CastOnSpectres}");
        sb.AppendLine($"  Automation Allowed: {data.AutomationAllowed}");
        sb.AppendLine($"  Status: {data.Status}");
        sb.AppendLine($"  Tracked Targets: mercenaries={data.MercenaryCount} animateGuardians={data.AnimateGuardianCount} spectres={data.SpectreCount}");
        sb.AppendLine($"  Cast Tracking: targetsWithAttemptHistory={data.TargetsWithCastAttempts}");
        sb.AppendLine($"  Target: id={(data.TargetEntityId > 0 ? data.TargetEntityId.ToString() : "<none>")} path={(string.IsNullOrWhiteSpace(data.TargetPath) ? "<none>" : data.TargetPath)} buff={data.TargetBuffState} attempts={data.TargetCastAttempts}");
        sb.AppendLine($"  Skill Binding: {(string.IsNullOrWhiteSpace(data.SkillBinding) ? "<unresolved>" : data.SkillBinding)}");
        sb.AppendLine($"  Skill Runtime Flags: {data.SkillRuntimeState}");
        sb.AppendLine($"  Position Check: {(string.IsNullOrWhiteSpace(data.PositionCheck) ? "<not checked>" : data.PositionCheck)}");
        sb.AppendLine($"  Last Action: {(string.IsNullOrWhiteSpace(data.LastAction) ? "<none>" : data.LastAction)}");
        if (data.HasTargetPosition)
            sb.AppendLine($"  Position: client=({data.TargetClientPosition.X:F1},{data.TargetClientPosition.Y:F1}) screen=({data.TargetScreenPosition.X:F1},{data.TargetScreenPosition.Y:F1})");
        sb.AppendLine();
    }

    private static void AppendMonsterSkill(StringBuilder sb, string name, SkillAutomationTelemetrySnapshot data)
    {
        sb.AppendLine($"  {name}: {data.Status}");
        sb.AppendLine($"  Automation Allowed: {data.AutomationAllowed}");
        sb.AppendLine($"  Skill Binding: {data.SkillBinding}");
        sb.AppendLine($"  Skill Runtime Flags: {data.SkillRuntimeState}");
        sb.AppendLine($"  Monster Conditions: {data.MonsterConditions}");
        sb.AppendLine($"  Buff: {data.BuffState}");
        sb.AppendLine($"  Last Action: {data.LastAction}");
        foreach (string entry in data.History)
            sb.AppendLine($"    {entry}");
        sb.AppendLine();
    }

    private void AppendUltimatum(StringBuilder sb)
    {
        sb.AppendLine("--- Ultimatum ---");
        if (_lastSnapshot != null)
        {
            ClickTelemetrySnapshot click = _lastSnapshot.Click;
            sb.AppendLine($"  Enabled Initial/Other: {click.Settings.InitialUltimatumClickEnabled}/{click.Settings.OtherUltimatumClickEnabled}");
            UltimatumDebugSnapshot u = click.Ultimatum;
            if (u.HasData)
            {
                sb.AppendLine($"  Stage: {u.Stage} Seq: {u.Sequence} Source: {u.Source}");
                sb.AppendLine($"  Panel Visible: {u.IsPanelVisible} GG Active: {u.IsGruelingGauntletActive}");
                sb.AppendLine($"  Saturated: {u.HasSaturatedChoice} Modifier: {u.SaturatedModifier}");
                sb.AppendLine($"  TakeReward: {u.ShouldTakeReward} Action: {u.Action}");
                sb.AppendLine($"  Candidates: {u.CandidateCount} Saturated: {u.SaturatedCandidateCount}");
                sb.AppendLine($"  Best: {u.BestModifier} (priority={u.BestPriority})");
                sb.AppendLine($"  Clicked Choice/Confirm/Reward: {u.ClickedChoice}/{u.ClickedConfirm}/{u.ClickedTakeRewards}");
                if (!string.IsNullOrEmpty(u.Notes))
                    sb.AppendLine($"  Note: {u.Notes}");
            }
            else
                sb.AppendLine(click.UltimatumOptionPreview.Count > 0
                    ? "  No click-flow snapshot yet; showing live panel preview."
                    : "  No ultimatum debug data yet");
            if (click.UltimatumOptionPreview.Count > 0)
            {
                sb.AppendLine($"  Visible Options: {click.UltimatumOptionPreview.Count}");
                foreach (UltimatumOptionPreviewSnapshot option in click.UltimatumOptionPreview.Take(3))
                    sb.AppendLine($"    {(option.IsSelected ? "*" : "-")} {option.ModifierName} priority={option.PriorityIndex} center=({option.Rect.Center.X:F0},{option.Rect.Center.Y:F0})");
            }
            AppendTrailSb(sb, "  Recent Stages", click.UltimatumTrail, 40);
        }
        sb.AppendLine();
    }

    private void AppendAltar(StringBuilder sb)
    {
        sb.AppendLine("--- Altar ---");
        if (_lastSnapshot != null)
        {
            AltarTelemetrySnapshot altar = _lastSnapshot.Altar;
            sb.AppendLine($"  Settings: {altar.SettingsSummary}");
            sb.AppendLine($"  Components: {altar.ComponentCount}");
            for (int i = 0; i < altar.Components.Count; i++)
            {
                AltarComponentTelemetrySnapshot comp = altar.Components[i];
                sb.AppendLine($"  Altar #{i + 1}:");
                sb.AppendLine($"    Runtime: {comp.RuntimeState}");
                sb.AppendLine($"    Top ({comp.Top.SectionName}):");
                sb.AppendLine($"      Raw UI Text: {FormatAltarDebugText(comp.TopRawText)}");
                sb.AppendLine($"      Cleaned UI Text: {FormatAltarDebugText(comp.TopCleanedText)}");
                if (comp.Top.Upsides.Count > 0) AppendAltarMods(sb, "Upsides", comp.Top.Upsides, comp.Top.MatchTrace, "Upside");
                if (comp.Top.Downsides.Count > 0) AppendAltarMods(sb, "Downsides", comp.Top.Downsides, comp.Top.MatchTrace, "Downside");
                foreach (string trace in comp.Top.MatchTrace)
                    sb.AppendLine($"      Catalog Match: {FormatAltarDebugText(trace)}");
                sb.AppendLine($"    Bottom ({comp.Bottom.SectionName}):");
                sb.AppendLine($"      Raw UI Text: {FormatAltarDebugText(comp.BottomRawText)}");
                sb.AppendLine($"      Cleaned UI Text: {FormatAltarDebugText(comp.BottomCleanedText)}");
                if (comp.Bottom.Upsides.Count > 0) AppendAltarMods(sb, "Upsides", comp.Bottom.Upsides, comp.Bottom.MatchTrace, "Upside");
                if (comp.Bottom.Downsides.Count > 0) AppendAltarMods(sb, "Downsides", comp.Bottom.Downsides, comp.Bottom.MatchTrace, "Downside");
                foreach (string trace in comp.Bottom.MatchTrace)
                    sb.AppendLine($"      Catalog Match: {FormatAltarDebugText(trace)}");
            }
            if (altar.ServiceAvailable)
            {
                AltarServiceDebugTelemetrySnapshot d = altar.ServiceDebug;
                sb.AppendLine($"  Last Scan Exarch/Eater: {d.LastScanExarchLabels}/{d.LastScanEaterLabels}");
                sb.AppendLine($"  Elements: {d.ElementsFound}");
                sb.AppendLine($"  Components: {d.ComponentsProcessed}+{d.ComponentsAdded}+{d.ComponentsDuplicated}");
                sb.AppendLine($"  Mods Matched/Unmatched: {d.ModsMatched}/{d.ModsUnmatched}");
                sb.AppendLine($"  Last Altar Type: {d.LastProcessedAltarType}");
                if (!string.IsNullOrEmpty(d.LastError))
                    sb.AppendLine($"  Last Error: {d.LastError}");
                AppendTrailSb(sb, "  Recent Stages", d.RecentStages, 40);
                if (altar.RecentUnmatchedMods is { Count: > 0 } unmatchedMods)
                {
                    sb.AppendLine("  Unmatched Raw Mods:");
                    foreach (string mod in unmatchedMods)
                        sb.AppendLine($"    {FormatAltarDebugText(mod)}");
                }
            }
        }
        sb.AppendLine();
    }

    private static void AppendAltarMods(
        StringBuilder sb,
        string label,
        IReadOnlyList<AltarWeightedModTelemetrySnapshot> catalogMods,
        IReadOnlyList<string> matchTrace,
        string classification)
    {
        string rawMods = JoinMatchedRawText(matchTrace, classification);
        if (rawMods.Length > 0)
        {
            foreach (string rawMod in rawMods.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries))
                sb.AppendLine($"      {label}: {FormatAltarDebugText(rawMod)}");
            return;
        }

        sb.AppendLine($"      {label} (catalog IDs; raw text unavailable): {JoinModTexts(catalogMods)}");
    }

    private static string FormatAltarDebugText(string? text)
        => string.IsNullOrEmpty(text)
            ? "(empty)"
            : text.Replace("\r", " ").Replace("\n", " | ").Trim();

    private void AppendHoveredItem(StringBuilder sb)
    {
        sb.AppendLine("--- Hovered Item ---");
        if (_lastSnapshot != null)
        {
            HoveredItemMetadataTelemetrySnapshot h = _lastSnapshot.HoveredItem;
            sb.AppendLine($"  Labels Available: {h.LabelsAvailable}");
            sb.AppendLine($"  Cursor Inside Window: {h.CursorInsideWindow}");
            sb.AppendLine($"  Has Hovered Item: {h.HasHoveredItem}");
            if (h.HasHoveredItem)
            {
                sb.AppendLine($"  Item: {h.GroundItemName}");
                sb.AppendLine($"  Entity: {h.EntityPath}");
                sb.AppendLine($"  Metadata: {h.MetadataPath}");
            }
        }
        sb.AppendLine();
    }

    private void AppendInventory(StringBuilder sb)
    {
        sb.AppendLine("--- Inventory ---");
        if (_lastSnapshot != null)
        {
            InventoryTelemetrySnapshot inv = _lastSnapshot.Inventory;
            InventoryDebugSnapshot id = inv.Inventory;
            if (id.HasData)
            {
                sb.AppendLine($"  Stage: {id.Stage} Seq: {id.Sequence}");
                sb.AppendLine($"  Full: {id.InventoryFull} Slots: {id.OccupiedCells}/{id.CapacityCells}");
                sb.AppendLine($"  Ground: {id.GroundItemName}");
                sb.AppendLine($"  Decision Allow Pickup: {id.DecisionAllowPickup}");
                sb.AppendLine($"  Fit: {id.Fit.Status} Item: {id.Fit.ItemWidth}x{id.Fit.ItemHeight} Grid: {id.Fit.InventoryWidth}x{id.Fit.InventoryHeight}");
                sb.AppendLine($"  Warning Trigger Eligible: {InventoryFullWarningOverlay.ShouldShowInventoryPickupBlockedWarning(id)}");
                if (!string.IsNullOrEmpty(id.Notes))
                    sb.AppendLine($"  Note: {id.Notes}");
            }
            else
                sb.AppendLine("  No inventory debug data yet");
            AppendTrailSb(sb, "  Recent Stages", inv.InventoryTrail, 50);
        }
        sb.AppendLine();
    }

    private void AppendBlight(StringBuilder sb)
    {
        sb.AppendLine("--- Blight ---");
        if (_blight == null) { sb.AppendLine("(unavailable)"); sb.AppendLine(); return; }

        BlightPlan? plan = _blight.CurrentPlan;
        if (plan != null)
        {
            sb.AppendLine($"Plan v{plan.Version} ({plan.Steps.Count} steps, {(plan.IsComplete ? "complete" : "in progress")})");
            for (int i = 0; i < plan.Steps.Count; i++)
            {
                BlightPlanStep s = plan.Steps[i];
                string marker = i == plan.CurrentStepIndex ? ">" : " ";
                string action = s.ActionLabel;
                sb.AppendLine($"  {marker}[{i + 1}] {action} {_blight.GetStepTargetName(s)} lvl{s.TargetLevel} ({s.FoundationPosition.X:F0},{s.FoundationPosition.Y:F0})");
            }
        }

        Entity? pumpEntity = _blight.PumpEntity;
        if (pumpEntity != null)
        {
            sb.AppendLine($"Pump: grid=({pumpEntity.GetClickItGridPosition().X:F0},{pumpEntity.GetClickItGridPosition().Y:F0}) world=({pumpEntity.GetClickItWorldPosition().X:F0},{pumpEntity.GetClickItWorldPosition().Y:F0})");
        }
        sb.AppendLine(_blight.DumpPumpStateMachine());
        sb.Append(_blight.DumpPathwayDebug());
        sb.Append(_blight.DumpPathwayIconDebug());
        sb.Append(_blight.DumpBranchRootDebug());
        sb.Append(_blight.DumpBlightServerLanes());

        IReadOnlyList<BlightCachedTower> knownTowers = _blight.KnownTowers;
        bool hasFoundation = false;
        for (int i = 0; i < knownTowers.Count; i++)
            if (knownTowers[i].UpgradeLevel == 0) { hasFoundation = true; break; }
        if (hasFoundation)
        {
            sb.AppendLine("Foundations:");
            for (int i = 0; i < knownTowers.Count; i++)
            {
                BlightCachedTower t = knownTowers[i];
                if (t.UpgradeLevel > 0)
                    continue;
                string planned = t.PlannedTowerType != t.TowerType ? $" -> {t.PlannedTowerType}" : "";
                sb.AppendLine($"  ({t.WorldPosition.X:F0},{t.WorldPosition.Y:F0}){planned}");
            }
        }

        try
        {
            LaneCoverageResult[]? coverage = _blight.TryGetCachedCoverage();
            if (coverage is { Length: > 0 })
            {
                int realSegments = coverage.AsValueEnumerable().Count(BlightLaneTopology.IsRealLaneSegment);
                sb.AppendLine($"Coverage: {realSegments} segments");

                (List<NumericsVector2>? positions, List<(PumpBranch Branch, List<int> Segments)>? branchData, List<int>? unassignedSegments, List<List<int>>? _, List<List<BlightLaneNode>>? forests) = _blight.GetBranchDebug();
                if (branchData != null && branchData.Count > 0 && forests != null)
                {
                    bool havePositions = positions != null && positions.Count == coverage.Length;
                    IReadOnlySet<BlightTowerType> coverageTypes = BlightCoverageFlags.ForStrategy(_blight.CurrentStrategy);
                    string Pt(NumericsVector2 p) => havePositions ? $"({p.X:F0},{p.Y:F0})" : "";

                    void AppendLane(BlightLaneNode lane, int depth)
                    {
                        string indent = new(' ', depth * 2);
                        if (lane.Segments.Count > 0)
                        {
                            LaneCoverageResult first = coverage[lane.Segments[0]];
                            LaneCoverageResult last = coverage[lane.Segments[lane.Segments.Count - 1]];
                            LaneCoverageResult aggregate = BlightLaneTopology.AggregateLane(lane, coverage);
                            sb.AppendLine($"{indent}{lane.Name} {Pt(first.Midpoint)}->{Pt(last.Midpoint)} {BlightCoverageFlags.Format(aggregate, coverageTypes)}");
                            for (int s = 0; s < lane.Segments.Count; s++)
                            {
                                LaneCoverageResult seg = coverage[lane.Segments[s]];
                                sb.AppendLine($"{indent}  {lane.Name}.{s + 1} {Pt(seg.Midpoint)} {BlightCoverageFlags.Format(seg, coverageTypes)}");
                            }
                        }
                        for (int c = 0; c < lane.Children.Count; c++)
                            AppendLane(lane.Children[c], depth + 1);
                    }

                    for (int b = 0; b < branchData.Count; b++)
                    {
                        (PumpBranch branch, List<int> segments) = branchData[b];
                        char branchLetter = (char)('A' + (b % 26));
                        sb.AppendLine(branch.CoverageSegment >= 0
                            ? $"Branch {branchLetter} ({segments.Count} segs)"
                            : $"Branch {branchLetter} (cached) ({branch.Anchor.X:F0},{branch.Anchor.Y:F0})");
                        if (branch.CoverageSegment >= 0)
                        {
                            List<BlightLaneNode> forest = forests[b];
                            for (int l = 0; l < forest.Count; l++)
                                AppendLane(forest[l], 1);

                            HashSet<int> rendered = BlightLaneTopology.CollectLaneSegments(forest);
                            bool firstUnmapped = true;
                            for (int s = 0; s < segments.Count; s++)
                            {
                                if (rendered.Contains(segments[s]))
                                    continue;
                                if (BlightLaneTopology.IsStackedOnRenderedLane(segments[s], coverage, rendered))
                                    continue; // stacked duplicate merged into a rendered lane
                                if (firstUnmapped)
                                {
                                    sb.AppendLine("  UNMAPPED segments (topology anomaly):");
                                    firstUnmapped = false;
                                }
                                LaneCoverageResult seg = coverage[segments[s]];
                                sb.AppendLine($"    seg {segments[s]} {Pt(seg.Midpoint)} par={seg.ParentIndex} {BlightCoverageFlags.Format(seg, coverageTypes)}");
                            }
                        }
                    }

                    if (unassignedSegments is { Count: > 0 })
                    {
                        sb.AppendLine($"  Unassigned ({unassignedSegments.Count} segs):");
                        for (int u = 0; u < unassignedSegments.Count; u++)
                        {
                            int segment = unassignedSegments[u];
                            LaneCoverageResult seg = coverage[segment];
                            NumericsVector2 pos = havePositions ? positions![segment] : seg.Midpoint;
                            sb.AppendLine($"    U{u + 1} {Pt(pos)} {BlightCoverageFlags.Format(seg, coverageTypes)}");
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            sb.AppendLine($"Coverage unavailable: {ex.GetType().Name}");
        }

        sb.Append(_blight.DumpBlightTowerDat());
        sb.AppendLine();

        IReadOnlyList<string> stages = _blight.DebugStages;
        if (stages.Count > 0)
        {
            sb.AppendLine("Recent Stages:");
            int stageStart = Math.Max(0, stages.Count - 60);
            for (int i = stageStart; i < stages.Count; i++)
                sb.AppendLine($"  {stages[i]}");
        }

        IReadOnlyList<string> executorEvents = _blight.ExecutorEvents;
        if (executorEvents.Count > 0)
        {
            sb.AppendLine("Executor Events (phase/menu trail):");
            int eventStart = Math.Max(0, executorEvents.Count - 100);
            for (int i = eventStart; i < executorEvents.Count; i++)
                sb.AppendLine($"  {executorEvents[i]}");
        }

        sb.AppendLine("Blight Chest Debug (latest):");
        ElementTreeDebugUi.AppendToDump(sb, _blight.BlightChestDebug);

        sb.AppendLine();
    }

    private static void SectionAccent()
    {
        ImGui.Spacing();
        ImGui.Separator();
    }

    internal static string BoolStr(bool v) => v ? "Yes" : "No";

    private static Vector4 BoolColor(bool v) => v ? CGreen : CError;

    private bool TryLoadSplitterWidth(out float width)
    {
        width = 0f;
        string raw = _settings.DebugWindowSplitterWidth.Value;
        return !string.IsNullOrWhiteSpace(raw)
            && float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out width)
            && width > 0f;
    }

    private static void AppendTrailSb(StringBuilder sb, string header, IReadOnlyList<string> trail, int maxRows)
    {
        if (trail.Count == 0) return;
        sb.AppendLine($"{header}:");
        int start = Math.Max(0, trail.Count - maxRows);
        for (int i = start; i < trail.Count; i++)
            sb.AppendLine($"  {trail[i]}");
    }

    private string? _lastTowerDatDump;
    private long _lastTowerDatDumpMs;

    // Coverage-tree render cache rebuilt only when the underlying coverage reference changes.
    private LaneCoverageResult[]? _covTreeCoverage;
    private readonly List<NumericsVector2> _covTreePositions = [];
    private readonly List<(PumpBranch Branch, List<int> Segments)> _covTreeBranchData = [];
    private readonly List<List<BlightLaneNode>> _covTreeForests = [];
    private readonly List<int> _covTreeUnassigned = [];

    internal static string TrimPath(string? path)
        => string.IsNullOrWhiteSpace(path) ? "<none>" : path.Length <= 80 ? path : path[..77] + "...";

    internal static string ToCompass(Vector2 delta)
    {
        float angle = (float)(Math.Atan2(delta.Y, delta.X) * 180.0 / Math.PI);
        angle = (angle + 360f) % 360f;
        string dir = angle switch
        {
            < 22.5f or >= 337.5f => "E",
            < 67.5f => "NE",
            < 112.5f => "N",
            < 157.5f => "NW",
            < 202.5f => "W",
            < 247.5f => "SW",
            < 292.5f => "S",
            _ => "SE"
        };
        return $"{dir} ({angle:F0})";
    }
}
