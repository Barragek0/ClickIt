namespace ClickIt.Tests.UI;

[TestClass]
public class ImGuiDebugOverlayHelperTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void AllDebugSectionsIncludingNewMechanicsFitTheSectionList()
    {
        var settings = new ClickItSettings();
        settings.DebugShowStatus.Value = settings.DebugShowPerformance.Value = settings.DebugShowRecentErrors.Value = true;
        settings.DebugShowClicking.Value = settings.DebugShowCrafting.Value = settings.DebugShowLabels.Value = true;
        settings.DebugShowPathfinding.Value = settings.DebugShowSkillAutomation.Value = settings.DebugShowUltimatum.Value = true;
        settings.DebugShowAltarDetection.Value = settings.DebugShowHoveredItemMetadata.Value = settings.DebugShowInventoryPickup.Value = true;
        settings.DebugShowBlight.Value = settings.DebugShowDelve.Value = settings.DebugShowExpedition.Value = settings.DebugShowRitual.Value = true;
        var overlay = new ImGuiDebugOverlay(settings);
        int count = (int)typeof(ImGuiDebugOverlay).GetMethod("CollectEnabledSections", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(overlay, null)!;
        count.Should().Be(16);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void BenchmarkLine_ContainsAllCopySectionsOnOneLine()
    {
        var overlay = new ImGuiDebugOverlay(new ClickItSettings());
        string line = overlay.BuildBenchmarkLine();
        line.Should().NotContain("\r").And.NotContain("\n")
            .And.Contain("--- Status ---").And.Contain("--- Performance ---")
            .And.Contain("--- Click ---").And.Contain("--- Labels ---")
            .And.Contain("--- Pathfinding ---").And.Contain("--- Skill Automation ---")
            .And.Contain("--- Inventory ---").And.Contain("--- Blight ---")
            .And.Contain("--- Delve ---").And.Contain("--- Expedition ---").And.Contain("--- Ritual ---");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CopyAllIncludesMechanicEventsRegardlessOfVisibleToggles()
    {
        var settings = new ClickItSettings();
        var overlay = new ImGuiDebugOverlay(settings);
        var click = ClickTelemetrySnapshot.Empty with
        {
            ExpeditionTrail = ["placement event"],
            RitualTrail = ["ritual event"],
            RitualDecisions = ["first shop stock"],
            RitualPricing = ["Birthright Buckle: missing quote reason"]
        };
        RuntimeMemberAccessor.SetRequiredMember(overlay, "_lastSnapshot", DebugTelemetrySnapshot.Empty with { Click = click });
        string report = (string)typeof(ImGuiDebugOverlay).GetMethod("BuildReport", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(overlay, [false])!;
        settings.DebugShowExpedition.Value.Should().BeFalse();
        settings.DebugShowRitual.Value.Should().BeFalse();
        report.Should().Contain("--- Expedition ---").And.Contain("placement event")
            .And.Contain("--- Ritual ---").And.Contain("ritual event").And.Contain("first shop stock").And.Contain("Birthright Buckle: missing quote reason");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void OffscreenDiagnostics_RunOnlyForCopyReport()
    {
        int calls = 0;
        var overlay = new ImGuiDebugOverlay(new ClickItSettings(), offscreenDiagnostics: () => { calls++; return "candidate diagnostic"; });
        overlay.BuildBenchmarkLine().Should().NotContain("candidate diagnostic");
        calls.Should().Be(0);
        string report = (string)typeof(ImGuiDebugOverlay).GetMethod("BuildReport", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(overlay, [true])!;
        report.Should().Contain("candidate diagnostic");
        calls.Should().Be(1);
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(0d)]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    public void GcTotal_ReportsUnavailablePerFrameWhenFpsIsInvalid(double fps)
    {
        var perf = default(PerformanceMetricsSnapshot) with
        {
            Fps = new FpsMetricsSnapshot(fps, 0, 0),
            Memory = default(MemoryMetricsSnapshot) with { GcSectionSum = new GcSectionSnapshot(BytesAvgPerSec: 1024, BytesMaxPerSec: 2048) }
        };
        var buffer = new StringBuilder();
        typeof(ImGuiDebugOverlay).GetMethod("AppendGcTotalLine", BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, [buffer, "Total", perf]);

        buffer.ToString().Should().Contain("-/f").And.Contain("1 KB/s").And.NotContain("Infinity");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void GcTotal_ReportsPerFrameWhenFpsIsValid()
    {
        var perf = default(PerformanceMetricsSnapshot) with
        {
            Fps = new FpsMetricsSnapshot(2, 0, 0),
            Memory = default(MemoryMetricsSnapshot) with { GcSectionSum = new GcSectionSnapshot(BytesAvgPerSec: 1024) }
        };
        var buffer = new StringBuilder();
        typeof(ImGuiDebugOverlay).GetMethod("AppendGcTotalLine", BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, [buffer, "Total", perf]);

        buffer.ToString().Should().Contain("512 B/f").And.Contain("1 KB/s");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void AppendBlight_CountsOnlyRealCoverageSegments()
    {
        var settings = new ClickItSettings();
        var service = new BlightService(settings);
        object cache = RuntimeMemberAccessor.GetRequiredMemberValue(service, "_cache")!;
        LaneCoverageResult[] coverage =
        [
            new(-1, false, default),
            new(0, true, default),
            new(0, false, default, IsPumpStub: true),
            new(1, false, default)
        ];
        RuntimeMemberAccessor.SetRequiredMember(cache, "_cachedCoverage", coverage);
        var overlay = new ImGuiDebugOverlay(settings, blight: service);
        var buffer = new StringBuilder();

        typeof(ImGuiDebugOverlay).GetMethod("AppendBlight", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(overlay, [buffer]);

        buffer.ToString().Should().Contain("Coverage: 2 segments");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CopySections_DescribeUnavailableDataInsteadOfPresentingEmptyValuesAsLive()
    {
        var overlay = new ImGuiDebugOverlay(new ClickItSettings());
        RuntimeMemberAccessor.SetRequiredMember(overlay, "_lastSnapshot", DebugTelemetrySnapshot.Empty);
        var buffer = new StringBuilder();
        foreach (string method in new[] { "AppendErrors", "AppendLabels", "AppendInventory", "AppendSkillAutomation" })
            typeof(ImGuiDebugOverlay).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(overlay, [buffer]);

        buffer.ToString().Should().Contain("Error service unavailable")
            .And.Contain("Labels Available: False")
            .And.Contain("No inventory debug data yet")
            .And.Contain("Status: Service has not started");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void AppendSkillAutomation_KeepsCooldownSkillResultsSeparateFromLink()
    {
        var overlay = new ImGuiDebugOverlay(new ClickItSettings());
        var data = SkillAutomationTelemetrySnapshot.Empty with
        {
            ServiceAvailable = true,
            Status = "Waiting for game input safety gate",
            CooldownSkills = new("Input safety gate blocked (showing last input-allowed check)",
                "No ready binding (entries=8, onCooldown=1)", "Disabled")
        };
        RuntimeMemberAccessor.SetRequiredMember(overlay, "_lastSnapshot", DebugTelemetrySnapshot.Empty with { SkillAutomation = data });
        var buffer = new StringBuilder();
        typeof(ImGuiDebugOverlay).GetMethod("AppendSkillAutomation", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(overlay, [buffer]);

        buffer.ToString().Should().Contain("Order: To Me!: No ready binding (entries=8, onCooldown=1)")
            .And.Contain("Convocation: Disabled")
            .And.Contain("showing last input-allowed check")
            .And.Contain("Status: Waiting for game input safety gate");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void AppendPerformance_IndentsClickPhasesBetweenProcessingAndSleep()
    {
        var settings = new ClickItSettings();
        var monitor = new PerformanceMonitor(settings);
        monitor.RecordFpsSample(50);
        monitor.RecordProcessingTiming(ProcessingSection.Click, 12);
        monitor.RecordClickSleepTiming(20);
        monitor.RecordBreakdownStage(ProcessingSection.Click, PerformanceMonitor.ClickTraversalStageIndex, 0, 6);
        monitor.RecordBreakdownStage(ProcessingSection.Click, PerformanceMonitor.ClickActivationStageIndex, 0, 40);
        PerformanceMetricsSnapshot perf = monitor.GetDebugSnapshot();
        BreakdownStats phases = perf.Breakdowns![ProcessingSection.Click];
        BreakdownStageSnapshot[] stages = phases.Stages.ToArray();
        stages[PerformanceMonitor.ClickTraversalStageIndex] = stages[PerformanceMonitor.ClickTraversalStageIndex] with
        { Allocation = default(AllocationStageSnapshot) with { SamplePeriodMs = 200 } };
        perf = perf with
        {
            ClickCoroutine = new TimingMetricsSnapshot(32, 32, 32, 2, 100),
            Breakdowns = new Dictionary<ProcessingSection, BreakdownStats> { [ProcessingSection.Click] = phases with { Stages = stages } }
        };
        var overlay = new ImGuiDebugOverlay(settings);
        RuntimeMemberAccessor.SetRequiredMember(overlay, "_lastPerformance", perf);
        var buffer = new StringBuilder();
        typeof(ImGuiDebugOverlay).GetMethod("AppendPerformance", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(overlay, [buffer]);

        string report = buffer.ToString();
        int processing = report.LastIndexOf($"{Environment.NewLine}    Processing:", StringComparison.Ordinal);
        int traversal = report.LastIndexOf($"{Environment.NewLine}      Traversal:", StringComparison.Ordinal);
        int sleep = report.LastIndexOf($"{Environment.NewLine}    Sleep:", StringComparison.Ordinal);
        processing.Should().BeGreaterThanOrEqualTo(0);
        traversal.Should().BeGreaterThan(processing);
        sleep.Should().BeGreaterThan(traversal);
        report.Should().Contain("Traversal: 0.60/0.60/0.60 estimated ms/frame")
            .And.Contain("Activation to step: 40.0 ms").And.NotContain($"{Environment.NewLine}      Activation to step:");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void AppendPerformance_IncludesDlrTableFromTheCapturedSnapshot()
    {
        var monitor = new PerformanceMonitor(new ClickItSettings());
        monitor.RecordFpsSample(100);
        var sections = new DlrSectionSnapshot[12];
        sections[(int)ProcessingSection.Click] = new DlrSectionSnapshot(1, 1, 1, 100, 200, 300);
        PerformanceMetricsSnapshot snapshot = monitor.GetDebugSnapshot() with
        {
            Memory = new MemoryMetricsSnapshot(0, 0, 0, 0, 0, 0, 0, 0,
                DlrReadsMsLastPerSec: 100, DlrReadsMsAvgPerSec: 200, DlrReadsMsMaxPerSec: 300, DlrSections: sections),
        };
        var overlay = new ImGuiDebugOverlay(new ClickItSettings());
        RuntimeMemberAccessor.SetRequiredMember(overlay, "_lastPerformance", snapshot);
        var buffer = new StringBuilder();
        typeof(ImGuiDebugOverlay).GetMethod("AppendPerformance", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(overlay, [buffer]);

        buffer.ToString().Should().Contain("DLR (estimated ms/frame, last/avg/max):")
            .And.Contain("Click: 1.00/2.00/3.00");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void AppendReportSection_ContinuesAfterAnUnreadableSection()
    {
        var buffer = new StringBuilder();
        ImGuiDebugOverlay.AppendReportSection(buffer, "Blight", _ => throw new InvalidOperationException());
        ImGuiDebugOverlay.AppendReportSection(buffer, "Delve", sb => sb.AppendLine("Delve data"));

        buffer.ToString().Should().Contain("Blight unavailable: InvalidOperationException");
        buffer.ToString().Should().Contain("Delve data");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void AppendStatus_ReportsUnreadableBlockedUiOnPoE2()
    {
        var area = new AreaService();
        AreaBlockedSnapshotFixture.Publish(area, new AreaBlockedSnapshot { QuestRootUnavailable = true });
        var overlay = new ImGuiDebugOverlay(new ClickItSettings(), areaService: area);
        RuntimeMemberAccessor.SetRequiredMember(overlay, "_lastSnapshot", DebugTelemetrySnapshot.Empty);
        RuntimeMemberAccessor.SetRequiredMember(overlay, "_lastBlockedUiReason", area.BlockedUiReadFailure);
        var buffer = new StringBuilder();
        typeof(ImGuiDebugOverlay).GetMethod("AppendStatus", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(overlay, [buffer]);
        if (HostGame.IsPoE2)
            buffer.ToString().Should().Contain("Clicking Paused: Quest tracker unavailable");
        else
            buffer.ToString().Should().NotContain("Clicking Paused:");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CopyAllUltimatum_IncludesVisibleOptionsWithoutAClickSnapshot()
    {
        var overlay = new ImGuiDebugOverlay(new ClickItSettings());
        RuntimeMemberAccessor.SetRequiredMember(overlay, "_lastSnapshot", DebugTelemetrySnapshot.Empty with
        {
            Click = ClickTelemetrySnapshot.Empty with
            {
                UltimatumOptionPreview = [new UltimatumOptionPreviewSnapshot(new RectangleF(10, 20, 20, 10), "Ruin", 2, true)],
            },
        });
        var buffer = new StringBuilder();
        typeof(ImGuiDebugOverlay).GetMethod("AppendUltimatum", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(overlay, [buffer]);

        buffer.ToString().Should().Contain("Visible Options: 1").And.Contain("* Ruin priority=2 center=(20,25)");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CopyAllUltimatum_EnumeratesCustomReadOnlyOptions()
    {
        var options = new EnumeratorOnlyReadOnlyList<UltimatumOptionPreviewSnapshot>(
            new UltimatumOptionPreviewSnapshot(new RectangleF(0, 0, 2, 2), "First", 1, false));
        var overlay = new ImGuiDebugOverlay(new ClickItSettings());
        RuntimeMemberAccessor.SetRequiredMember(overlay, "_lastSnapshot", DebugTelemetrySnapshot.Empty with
        {
            Click = ClickTelemetrySnapshot.Empty with { UltimatumOptionPreview = options },
        });
        var buffer = new StringBuilder();

        typeof(ImGuiDebugOverlay).GetMethod("AppendUltimatum", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(overlay, [buffer]);

        buffer.ToString().Should().Contain("Visible Options: 1").And.Contain("First");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CopyAllUltimatum_ShowsOnlyFirstThreeOptionsInOrder()
    {
        var overlay = new ImGuiDebugOverlay(new ClickItSettings());
        RuntimeMemberAccessor.SetRequiredMember(overlay, "_lastSnapshot", DebugTelemetrySnapshot.Empty with
        {
            Click = ClickTelemetrySnapshot.Empty with
            {
                UltimatumOptionPreview = [
                    new UltimatumOptionPreviewSnapshot(new RectangleF(0, 0, 2, 2), "First", 1, false),
                    new UltimatumOptionPreviewSnapshot(new RectangleF(0, 0, 2, 2), "Second", 2, false),
                    new UltimatumOptionPreviewSnapshot(new RectangleF(0, 0, 2, 2), "Third", 3, false),
                    new UltimatumOptionPreviewSnapshot(new RectangleF(0, 0, 2, 2), "Fourth", 4, false)],
            },
        });
        var buffer = new StringBuilder();
        typeof(ImGuiDebugOverlay).GetMethod("AppendUltimatum", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(overlay, [buffer]);

        string text = buffer.ToString();
        text.Should().Contain("Visible Options: 4").And.Contain("First").And.Contain("Second").And.Contain("Third").And.NotContain("Fourth");
        text.IndexOf("First", StringComparison.Ordinal).Should().BeLessThan(text.IndexOf("Second", StringComparison.Ordinal));
        text.IndexOf("Second", StringComparison.Ordinal).Should().BeLessThan(text.IndexOf("Third", StringComparison.Ordinal));
    }

    [TestMethod]
    [TestCategory("Parity")]
    public void CopyAllUltimatum_PreservesExactTextAndStageOrder()
    {
        var settings = new ClickItSettings();
        var store = new ClickTelemetryStore(settings);
        store.PublishUltimatumEvent(new UltimatumDebugEvent("Check", "PanelUi", true, false));
        store.PublishUltimatumEvent(new UltimatumDebugEvent("Choose", "PanelUi", true, true)
        {
            Action = "Select",
            CandidateCount = 2,
            ClickedChoice = true,
            Notes = "Ruin II",
        });
        var overlay = new ImGuiDebugOverlay(settings);
        RuntimeMemberAccessor.SetRequiredMember(overlay, "_lastSnapshot", DebugTelemetrySnapshot.Empty with
        {
            Click = ClickTelemetrySnapshot.Empty with
            {
                Ultimatum = store.GetLatestUltimatumDebug(),
                UltimatumTrail = store.GetLatestUltimatumDebugTrail(),
            },
        });
        var buffer = new StringBuilder();
        typeof(ImGuiDebugOverlay).GetMethod("AppendUltimatum", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(overlay, [buffer]);

        string[] expectedLines =
        [
            "--- Ultimatum ---",
            "  Enabled Initial/Other: False/False",
            "  Stage: Choose Seq: 2 Source: PanelUi",
            "  Panel Visible: True GG Active: True",
            "  Saturated: False Modifier: ",
            "  TakeReward: False Action: Select",
            "  Candidates: 2 Saturated: 0",
            "  Best:  (priority=2147483647)",
            "  Clicked Choice/Confirm/Reward: True/False/False",
            "  Note: Ruin II",
            "  Recent Stages:",
            "  00001 Check [PanelUi] GG=False Action= Sat=False/ Reward=False Cands=0 Clicks C/Q/R=False/False/False | ",
            "  00002 Choose [PanelUi] GG=True Action=Select Sat=False/ Reward=False Cands=2 Clicks C/Q/R=True/False/False | Ruin II",
            "",
            "",
        ];
        buffer.ToString().Should().Be(string.Join(Environment.NewLine, expectedLines));
    }

    [TestMethod]
    [TestCategory("Parity")]
    public void CopyAllDelve_PreservesExactTextAndBranches()
    {
        AppendDelve(null).Should().Be(string.Join(Environment.NewLine, ["--- Delve ---", "  Service Available: False", "", ""]));

        DelveTelemetrySnapshot unavailable = DelveTelemetrySnapshot.Empty with { Notes = "not loaded" };
        AppendDelve(DebugTelemetrySnapshot.Empty with { Delve = unavailable }).Should()
            .Be(string.Join(Environment.NewLine, ["--- Delve ---", "  Service Available: False", "", ""]));

        DelveTelemetrySnapshot hiddenChart = DelveTelemetrySnapshot.Empty with
        {
            ServiceAvailable = true,
            Stage = "Idle",
            Notes = "chart hidden",
            ChartVisible = false,
        };
        AppendDelve(DebugTelemetrySnapshot.Empty with { Delve = hiddenChart }).Should()
            .Be(string.Join(Environment.NewLine, ["--- Delve ---", "  Service Available: True", "  Stage: Idle", "  Notes: chart hidden", "  Chart Visible: False", "", ""]));

        DelveTelemetrySnapshot populated = DelveTelemetrySnapshot.Empty with
        {
            ServiceAvailable = true,
            Stage = "Captured",
            Notes = "stable",
            ChartVisible = true,
            Targets = "Aul",
            RouteOptions = "combined",
            ChunksSeen = 2,
            CellsCaptured = 3,
            ExploredCells = 4,
            GoalCells = 5,
            TargetsFilteredByViewport = 6,
            RouteSegments = 7,
            GoalDetail = "goal",
            GoalLinks = "links",
            Starts = 8,
            RouteCount = 9,
            Reachable = 10,
            GoalEdges = 11,
            Viewport = new RectangleF(1.25f, 2.5f, 640.75f, 480.5f),
            VisibleArea = new RectangleF(3.25f, 4.5f, 320.75f, 240.5f),
            ChartScale = 1.25f,
            CapturedAtMs = 12,
            AgeMs = 13,
            Moved = true,
            CaptureDue = false,
            PannedSinceCapture = true,
        };
        string[] expectedLines =
        [
            "--- Delve ---",
            "  Service Available: True",
            "  Stage: Captured",
            "  Notes: stable",
            "  Chart Visible: True",
            "  Targets: Aul",
            "  Options: combined",
            "  Captured: chunks=2 cells=3 explored=4",
            "  Goal Cells: matched=5 viewportFiltered=6 routeSegments=7",
            "  Goals: goal",
            "  Goal Links: links",
            "  Starts: 8 RouteCount: 9",
            "  Reachable: 10 GoalEdges: 11",
            "  Route Capture Viewport: (1.2,2.5) 640.8x480.5",
            "  Visible Area: (3.2,4.5) 320.8x240.5",
            "  Chart Scale: 1.250",
            "  Capture Age: 13ms capturedAt=12",
            "  Moved: True CaptureDue: False PannedSinceCapture: True",
            "",
            "",
        ];
        AppendDelve(DebugTelemetrySnapshot.Empty with { Delve = populated })
            .Should().Be(string.Join(Environment.NewLine, expectedLines));
    }

    private static string AppendDelve(DebugTelemetrySnapshot? snapshot)
    {
        var overlay = new ImGuiDebugOverlay(new ClickItSettings());
        if (snapshot != null)
            RuntimeMemberAccessor.SetRequiredMember(overlay, "_lastSnapshot", snapshot);
        var buffer = new StringBuilder();
        typeof(ImGuiDebugOverlay).GetMethod("AppendDelve", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(overlay, [buffer]);
        return buffer.ToString();
    }

    [TestMethod]
    public void SanitizeText_ReplacesSpecialGlyphs_WithAscii()
    {
        ImGuiDebugOverlay.SanitizeText("\u2192 arrow \u2713 check").Should().Be("> arrow + check");
    }

    [TestMethod]
    public void SanitizeText_ReturnsSameReference_WhenNoSpecialGlyphs()
    {
        string input = "plain ascii";
        ImGuiDebugOverlay.SanitizeText(input).Should().BeSameAs(input);
    }

    [TestMethod]
    public void SanitizeText_HandlesLongStrings_WithHeapFallback()
    {
        string input = new('\u2192', 5000);
        ImGuiDebugOverlay.SanitizeText(input).Should().Be(new string('>', 5000));
    }

    [TestMethod]
    public void FormatMemoryMb_FormatsGbAndMb()
    {
        ImGuiDebugOverlay.FormatMemoryMb(1024).Should().Be("1.0 GB");
        ImGuiDebugOverlay.FormatMemoryMb(512).Should().Be("512 MB");
    }

    [TestMethod]
    public void FormatBytes_FormatsMbKbAndBytes()
    {
        ImGuiDebugOverlay.FormatBytes(2 * 1024 * 1024).Should().Be("2 MB");
        ImGuiDebugOverlay.FormatBytes(1024).Should().Be("1 KB");
        ImGuiDebugOverlay.FormatBytes(512).Should().Be("512 B");
    }

    [TestMethod]
    public void FormatAllocRate_AppendsPerSecond()
    {
        ImGuiDebugOverlay.FormatAllocRate(1024).Should().Be("1 KB/s");
    }

    [TestMethod]
    public void BoolStr_FormatsYesAndNo()
    {
        ImGuiDebugOverlay.BoolStr(true).Should().Be("Yes");
        ImGuiDebugOverlay.BoolStr(false).Should().Be("No");
    }

    [TestMethod]
    public void TrimPath_ReturnsNone_ForNullOrWhitespace()
    {
        ImGuiDebugOverlay.TrimPath(null).Should().Be("<none>");
        ImGuiDebugOverlay.TrimPath("  ").Should().Be("<none>");
    }

    [TestMethod]
    public void TrimPath_ReturnsShortPathUnchanged()
    {
        ImGuiDebugOverlay.TrimPath("short").Should().Be("short");
    }

    [TestMethod]
    public void TrimPath_TruncatesLongPath_WithEllipsis()
    {
        string path = new('a', 81);
        ImGuiDebugOverlay.TrimPath(path).Should().Be(new string('a', 77) + "...");
    }

    [TestMethod]
    [DataRow(1f, 0f, "E")]
    [DataRow(1f, 1f, "NE")]
    [DataRow(0f, 1f, "N")]
    [DataRow(-1f, 1f, "NW")]
    [DataRow(-1f, 0f, "W")]
    [DataRow(-1f, -1f, "SW")]
    [DataRow(0f, -1f, "S")]
    [DataRow(1f, -1f, "SE")]
    public void ToCompass_ReturnsExpectedDirection(float dx, float dy, string expected)
    {
        ImGuiDebugOverlay.ToCompass(new Vector2(dx, dy)).Should().StartWith(expected);
    }
}
