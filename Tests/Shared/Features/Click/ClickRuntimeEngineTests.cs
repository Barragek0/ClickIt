namespace ClickIt.Tests.Features.Click
{
    [TestClass]
    public class ClickRuntimeEngineTests
    {
        [TestMethod]
        public void Run_StopsAfterTickStart_WhenUltimatumHandlerConsumesTick()
        {
            var snapshots = new List<ClickDebugSnapshot>();
            var visibleMechanics = new StubVisibleMechanicInteractionPort();
            var engine = CreateEngine(
                visibleMechanics: visibleMechanics,
                tryHandleUltimatumPanelUi: static _ => true,
                setLatestClickDebug: snapshots.Add);

            List<object?> yielded = Drain(engine.Run());

            yielded.Should().BeEmpty();
            visibleMechanics.HiddenFallbackCalls.Should().Be(0);
            visibleMechanics.SettlersClicks.Should().Be(0);
            snapshots.Select(static snapshot => snapshot.Stage).Should().Equal("TickStart");
        }

        [TestMethod]
        [TestCategory("Parity")]
        public void Run_RecordsContextOnlyBreakdown_WhenRegularContextCannotBeCreated()
        {
            ClickAllocationBreakdown? breakdown = null;
            var engine = CreateEngine(
                tryHandleUltimatumPanelUi: static _ => true,
                recordAllocationBreakdown: value => breakdown = value);

            Drain(engine.Run());

            breakdown.Should().NotBeNull();
            breakdown!.Value.ContextBytes.Should().BeGreaterThanOrEqualTo(0);
            breakdown.Value.AcquireBytes.Should().Be(0);
            breakdown.Value.RankBytes.Should().Be(0);
            breakdown.Value.ExecuteBytes.Should().Be(0);
            breakdown.Value.PostBytes.Should().Be(0);
            breakdown.Value.TotalBytes.Should().BeGreaterThanOrEqualTo(breakdown.Value.ContextBytes);
            breakdown.Value.ContextMs.Should().BeGreaterThanOrEqualTo(0);
        }

        [TestMethod]
        [TestCategory("Parity")]
        public void Run_RecordsRegularStageBreakdown_WhenHiddenLabelsHaveNoCandidates()
        {
            var harness = new ClickPipelineScenarioFactory.ScenarioHarness(
                new ClickPipelineScenarioFactory.ScenarioConfig { WalkTowardOffscreenLabels = false });
            ClickAllocationBreakdown? breakdown = null;
            var stages = new List<int>();
            var engine = CreateEngine(
                labelSelectionScan: harness.ScanEngine,
                groundItemsVisible: false,
                recordAllocationBreakdown: value => breakdown = value,
                recordBreakdownStage: (stageIndex, _, _) => stages.Add(stageIndex));

            Drain(engine.Run());

            breakdown.Should().NotBeNull();
            breakdown!.Value.ContextBytes.Should().BeGreaterThanOrEqualTo(0);
            breakdown.Value.AcquireBytes.Should().BeGreaterThanOrEqualTo(0);
            breakdown.Value.RankBytes.Should().BeGreaterThanOrEqualTo(0);
            breakdown.Value.ExecuteBytes.Should().BeGreaterThanOrEqualTo(0);
            breakdown.Value.PostBytes.Should().Be(0);
            stages.Should().ContainInOrder(PerformanceMonitor.ClickContextStageIndex, PerformanceMonitor.ClickRankStageIndex);
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(true)]
        [DataRow(false)]
        public void Run_RegularExecutionContinuesWhenExpeditionDoesNotHandleTheTick(bool expeditionHandled)
        {
            var harness = new ClickPipelineScenarioFactory.ScenarioHarness(
                new ClickPipelineScenarioFactory.ScenarioConfig { WalkTowardOffscreenLabels = false });
            var mechanics = new StubVisibleMechanicInteractionPort();
            var snapshots = new List<ClickDebugSnapshot>();
            bool called = false;
            var engine = CreateEngine(visibleMechanics: mechanics, labelSelectionScan: harness.ScanEngine,
                setLatestClickDebug: snapshots.Add,
                tryRankedExpedition: (context, candidates) =>
                {
                    called = true;
                    context.GroundItemsVisible.Should().BeFalse();
                    candidates.NextLabel.Should().BeNull();
                    mechanics.HiddenFallbackCalls.Should().Be(1);
                    return expeditionHandled;
                });

            Drain(engine.Run());

            called.Should().BeTrue();
            snapshots.Any(snapshot => snapshot.Stage == "GroundItemsHiddenExit").Should().Be(!expeditionHandled);
            mechanics.SettlersClicks.Should().Be(0);
            mechanics.LostShipmentClicks.Should().Be(0);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void MissingActiveEssenceYieldsToOtherTargets()
        {
            if (!HostGame.IsPoE2) return;
            var settings = new ClickItSettings();
            settings.UseEssenceHelperBridge.Value = true;
            var plugins = new PluginBridge();
            plugins.SaveMethod("EssenceHelper.InterfaceVersion", () => EssenceHelperBridge.InterfaceVersion);
            plugins.SaveMethod("EssenceHelper.GetAction", (long _) => ("Exalt", "", (double?)1));
            plugins.SaveMethod("EssenceHelper.OrbClicked", (long _, string _, int? _, int? _, int? _) => true);
            plugins.SaveMethod("EssenceHelper.BlockPrices", (string _, int? _) => { });
            var bridge = new EssenceHelperBridge(settings, () => plugins, () => true);
            bridge.TryHandle(42, (_, canClick, beforeDispatch) => { if (!canClick()) return false; beforeDispatch(); return true; }).Should().BeTrue();
            bridge.ActiveCraft().Id.Should().Be(42);
            var interaction = ClickTestServiceFactory.CreateLabelInteractionService(settings: settings, essenceHelper: bridge);
            var harness = new ClickPipelineScenarioFactory.ScenarioHarness(new ClickPipelineScenarioFactory.ScenarioConfig());
            int expeditionCalls = 0;
            var engine = CreateEngine(settings: settings, labelSelectionScan: harness.ScanEngine, labelInteraction: interaction,
                tryRankedExpedition: (_, _) => { expeditionCalls++; return true; });

            Drain(engine.Run());

            bridge.ActiveCraft().Id.Should().Be(0, "the target is no longer visible");
            expeditionCalls.Should().Be(1, "other targets may proceed when the active essence cannot be selected");
        }

        private static ClickRuntimeEngine CreateEngine(
            ClickItSettings? settings = null,
            StubVisibleMechanicInteractionPort? visibleMechanics = null,
            Func<Vector2, bool>? tryHandleUltimatumPanelUi = null,
            MechanicPrioritySnapshot? prioritySnapshot = null,
            Action<ClickDebugSnapshot>? setLatestClickDebug = null,
            Action<ClickAllocationBreakdown>? recordAllocationBreakdown = null,
            Action<int, long, double>? recordBreakdownStage = null,
            LabelSelectionScanEngine? labelSelectionScan = null,
            bool groundItemsVisible = false,
            Func<ClickTickContext, ClickCandidates, bool>? tryRankedExpedition = null,
            ClickLabelInteractionService? labelInteraction = null)
        {
            ClickItSettings resolvedSettings = settings ?? new ClickItSettings();
            resolvedSettings.WalkTowardOffscreenLabels.Value = false;

            var debugPublisher = ClickTestDebugPublisherFactory.Create(
                shouldCaptureClickDebug: static () => true,
                setLatestClickDebug: setLatestClickDebug ?? (static _ => { }));
            StubVisibleMechanicInteractionPort resolvedVisibleMechanics = visibleMechanics ?? new StubVisibleMechanicInteractionPort();
            var tickContextFactory = new ClickTickContextFactory(new ClickTickContextFactoryDependencies(
                getWindowRectangle: static () => new RectangleF(0f, 0f, 100f, 100f),
                getCursorAbsolutePosition: static () => Vector2.Zero,
                tryHandleUltimatumPanelUi: tryHandleUltimatumPanelUi ?? (static _ => false),
                debugLog: static _ => { },
                movementSkills: CreateMovementSkillCoordinator(),
                chestLootSettlement: CreateChestLootSettlementTracker(),
                getLabelsForRegularSelection: static () => [],
                visibleMechanics: resolvedVisibleMechanics,
                mechanicPriorityContextProvider: new MechanicPriorityContextProvider(
                    resolvedSettings,
                    new FixedMechanicPrioritySnapshotProvider(prioritySnapshot ?? new MechanicPrioritySnapshot(
                        new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
                        new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                        new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)))),
                groundItemsVisible: () => groundItemsVisible,
                clickDebugPublisher: debugPublisher));

            return new ClickRuntimeEngine(new ClickRuntimeEngineDependencies(
                Telemetry: new ClickTelemetryDependencies(
                    ClickDebugPublisher: debugPublisher,
                    ShouldCaptureClickDebug: static () => true,
                    HoldDebugTelemetryAfterSuccess: static _ => { },
                    DebugLog: static _ => { },
                    RecordAllocationBreakdown: recordAllocationBreakdown,
                    RecordBreakdownStage: recordBreakdownStage),
                Policy: new ClickPolicyDependencies(
                    Settings: resolvedSettings,
                    InputHandler: new InputHandler(resolvedSettings),
                    PointIsInClickableArea: static (_, _) => true,
                    ClickSuccessAnchor: null),
                Selection: new ClickSelectionDependencies(
                    TickContextFactory: tickContextFactory,
                    LabelInteractionPort: ClickTestServiceFactory.CreateNoOpLabelInteractionPort(),
                    VisibleMechanics: resolvedVisibleMechanics,
                    LabelSelectionScan: labelSelectionScan!,
                    SpecialLabelInteraction: null!,
                    LabelInteraction: labelInteraction ?? ClickTestServiceFactory.CreateLabelInteractionService(),
                    ChestLootSettlement: CreateChestLootSettlementTracker(),
                    TryRankedExpedition: tryRankedExpedition),
                Pathing: new ClickPathingDependencies(
                    PathfindingService: null!,
                    PathfindingLabelSuppression: null!,
                    OffscreenPathing: new OffscreenPathingCoordinator(default)),
                Mechanics: new ClickMechanicDependencies(
                    AltarAutomation: ClickTestServiceFactory.CreateAltarAutomationService(resolvedSettings),
                    TryProgressBlightBuilding: null,
                    GetBlightPathfindTarget: null,
                    IsBlightEncounterActive: null)));
        }

        private static MovementSkillCoordinator CreateMovementSkillCoordinator()
        {
            return new MovementSkillCoordinator(new MovementSkillCoordinatorDependencies(
                Settings: new ClickItSettings(),
                GameController: null!,
                RuntimeState: new ClickRuntimeState(),
                PerformanceMonitor: null!,
                GetRemainingOffscreenPathNodeCount: static () => 0,
                EnsureCursorInsideGameWindowForClick: static _ => true,
                PointIsInClickableArea: static (_, _) => true,
                DebugLog: static _ => { }));
        }

        private static ChestLootSettlementTracker CreateChestLootSettlementTracker()
        {
            return new ChestLootSettlementTracker(new ChestLootSettlementTrackerDependencies(
                Settings: new ClickItSettings(),
                State: new ChestLootSettlementState(),
                GroundLabelEntityAddresses: new GroundLabelEntityAddressProvider(static () => []),
                ClickDebugPublisher: ClickTestDebugPublisherFactory.Create(),
                LabelInteraction: ClickTestServiceFactory.CreateLabelInteractionService()));
        }

        private static List<object?> Drain(IEnumerator enumerator)
        {
            var yielded = new List<object?>();
            while (enumerator.MoveNext())
                yielded.Add(enumerator.Current);


            return yielded;
        }

        private sealed class FixedMechanicPrioritySnapshotProvider(MechanicPrioritySnapshot snapshot) : IMechanicPrioritySnapshotProvider
        {
            public MechanicPrioritySnapshot Snapshot { get; private set; } = snapshot;

            public MechanicPrioritySnapshot Refresh(
                IReadOnlyList<string> mechanicPriorities,
                IReadOnlyCollection<string> ignoreDistance,
                IReadOnlyDictionary<string, int> ignoreDistanceWithinByMechanicId)
            {
                return Snapshot;
            }
        }

        private sealed class StubVisibleMechanicInteractionPort(
            LostShipmentCandidate? hiddenLostShipment = null,
            SettlersOreCandidate? hiddenSettlers = null) : IVisibleMechanicRuntimePort
        {
            public int HiddenFallbackCalls { get; private set; }
            public int SettlersClicks { get; private set; }
            public int LostShipmentClicks { get; private set; }

            public Entity? ResolveNextShrineCandidate()
                => null;

            public bool HasClickableShrine()
                => false;

            public void ResolveVisibleMechanicCandidates(
                out LostShipmentCandidate? lostShipmentCandidate,
                out SettlersOreCandidate? settlersOreCandidate,
                IReadOnlyList<LabelOnGround>? labelsOverride = null)
            {
                lostShipmentCandidate = null;
                settlersOreCandidate = null;
            }

            public void ResolveHiddenFallbackCandidates(out LostShipmentCandidate? lostShipmentCandidate, out SettlersOreCandidate? settlersOreCandidate)
            {
                HiddenFallbackCalls++;
                lostShipmentCandidate = hiddenLostShipment;
                settlersOreCandidate = hiddenSettlers;
            }

            public bool TryClickSettlersOre(SettlersOreCandidate candidate)
            {
                SettlersClicks++;
                return true;
            }

            public bool TryClickLostShipmentInteraction(LostShipmentCandidate candidate)
            {
                LostShipmentClicks++;
                return true;
            }

            public bool TryClickShrineInteraction(Entity shrine)
                => true;

            public void HandleSuccessfulMechanicEntityClick(Entity? entity)
            {
            }

            public void HandleSuccessfulShrineClick(Entity? shrine)
            {
            }
        }
    }
}
