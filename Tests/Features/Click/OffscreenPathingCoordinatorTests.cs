namespace ClickIt.Tests.Features.Click
{
    [TestClass]
    public class OffscreenPathingCoordinatorTests
    {
        [TestMethod]
        public void TryWalkTowardOffscreenTarget_ReturnsFalse_WhenOffscreenTraversalIsDisabled()
        {
            var settings = new ClickItSettings();
            settings.WalkTowardOffscreenLabels.Value = false;
            var pathfindingService = new PathfindingService();
            pathfindingService.RuntimeState.SetLatestPathState(
            [
                new PathfindingService.GridPoint(0, 0),
                new PathfindingService.GridPoint(1, 0)
            ],
                screenPath: null,
                targetPath: "Metadata/TestTarget");
            var runtimeState = new ClickRuntimeState
            {
                StickyOffscreenTargetAddress = 42
            };

            var coordinator = CreateCoordinator(runtimeState, settings: settings, pathfindingService: pathfindingService);

            bool walked = coordinator.TryWalkTowardOffscreenTarget();

            walked.Should().BeFalse();
            runtimeState.StickyOffscreenTargetAddress.Should().Be(42);
            pathfindingService.GetLatestGridPath().Should().HaveCount(2);
        }

        [TestMethod]
        public void TryWalkTowardGridPosition_ReturnsFalse_WhenNoCameraAvailable()
        {
            // Blight foundations whose entity streamed out are walked toward by grid position. With no camera the position cannot be projected, so the walk must fail closed instead of clicking somewhere arbitrary.
            var coordinator = CreateCoordinator(new ClickRuntimeState());

            bool walked = coordinator.TryWalkTowardGridPosition(new NumVector2(1653f, 800f));

            walked.Should().BeFalse();
        }

        [TestMethod]
        public void TryWalkTowardOffscreenTarget_ReturnsFalse_WhenOnscreenMechanicBlockerWins()
        {
            var settings = new ClickItSettings
            {
                WalkTowardOffscreenLabels = new ToggleNode(true),
                PrioritizeOnscreenClickableMechanicsOverPathfinding = new ToggleNode(true),
                ClickShrines = new ToggleNode(true),
                ClickLostShipmentCrates = new ToggleNode(true),
                ClickSettlersOre = new ToggleNode(false),
                ClickEaterAltars = new ToggleNode(false),
                ClickExarchAltars = new ToggleNode(false)
            };
            var pathfindingService = new PathfindingService();
            pathfindingService.RuntimeState.SetLatestPathState(
            [
                new PathfindingService.GridPoint(0, 0),
                new PathfindingService.GridPoint(1, 0)
            ],
                screenPath: null,
                targetPath: "Metadata/TestTarget");

            ClickDebugSnapshot? published = null;
            var blocker = new OnscreenMechanicPathingBlocker(new OnscreenMechanicPathingBlockerDependencies(
                Settings: settings,
                AltarAutomation: ClickTestServiceFactory.CreateAltarAutomationService(settings),
                VisibleMechanics: new StubVisibleMechanicSelectionSource(hasClickableShrine: false, hasLostShipment: true, hasSettlers: false),
                ClickDebugPublisher: ClickTestDebugPublisherFactory.Create(() => true, snapshot => published = snapshot)));
            var runtimeState = new ClickRuntimeState
            {
                StickyOffscreenTargetAddress = 42
            };
            var pathfindingLabelSuppression = new PathfindingLabelSuppressionEvaluator(new PathfindingLabelSuppressionEvaluatorDependencies(settings, runtimeState));
            var stickyHandler = new OffscreenStickyTargetHandler(new OffscreenStickyTargetHandlerDependencies(
                GameController: null!,
                ShrineService: null!,
                RuntimeState: runtimeState,
                LabelInteraction: null!,
                ChestLootSettlement: null!,
                IsClickableInEitherSpace: static (_, _) => false,
                PathfindingLabelSuppression: pathfindingLabelSuppression,
                LabelInteractionPort: null!,
                HoldDebugTelemetryAfterSuccess: static _ => { }));

            var coordinator = new OffscreenPathingCoordinator(new OffscreenPathingCoordinatorDependencies(
                Settings: settings,
                GameController: null!,
                PathfindingService: pathfindingService,
                OnscreenMechanicPathingBlocker: blocker,
                TraversalTargetResolver: null!,
                StickyTargetHandler: stickyHandler,
                MovementSkills: null!,
                LabelInteraction: null!,
                DebugLog: static _ => { },
                HoldDebugTelemetryAfterSuccess: static _ => { },
                ClickDebugPublisher: ClickTestDebugPublisherFactory.Create(() => true, _ => { }),
                PointIsInClickableArea: static (_, _) => false));

            bool walked = coordinator.TryWalkTowardOffscreenTarget();

            walked.Should().BeFalse();
            runtimeState.StickyOffscreenTargetAddress.Should().Be(0);
            pathfindingService.GetLatestGridPath().Should().BeEmpty();
            published.Should().NotBeNull();
            published!.Stage.Should().Be("OffscreenPathingBlocked");
        }

        [TestMethod]
        public void TryHandleStickyOffscreenTarget_ReturnsFalse_WhenStickyTargetCannotBeResolved()
        {
            var runtimeState = new ClickRuntimeState();
            var coordinator = CreateCoordinator(
                runtimeState,
                settings: new ClickItSettings { WalkTowardOffscreenLabels = new ToggleNode(false) },
                gameController: ExileCoreVisibleObjectBuilder.CreateGameControllerWithWindow(new RectangleF(100f, 200f, 1280f, 720f)));

            bool handled = coordinator.TryHandleStickyOffscreenTarget(new Vector2(100f, 200f), allLabels: null);

            handled.Should().BeFalse();
        }

        [TestMethod]
        public void TryHandleStickyOffscreenTarget_ReturnsFalse_WhenStickyTargetStateCannotBeRead()
        {
            var runtimeState = new ClickRuntimeState
            {
                StickyOffscreenTargetAddress = 77
            };
            Entity stickyTarget = CreateEntityWithAddress(77);
            var coordinator = CreateCoordinator(
                runtimeState,
                settings: new ClickItSettings { WalkTowardOffscreenLabels = new ToggleNode(true) },
                gameController: ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(stickyTarget));

            bool handled = coordinator.TryHandleStickyOffscreenTarget(new Vector2(100f, 200f), allLabels: null);

            handled.Should().BeFalse();
            runtimeState.StickyOffscreenTargetAddress.Should().Be(0);
        }

        [TestMethod]
        public void TryHandleStickyOffscreenTarget_ReturnsTrue_AndClearsStickyTarget_WhenDirectClickFails()
        {
            var runtimeState = new ClickRuntimeState
            {
                StickyOffscreenTargetAddress = 42
            };
            Entity stickyTarget = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(address: 42);
            var coordinator = CreateCoordinator(
                runtimeState,
                settings: new ClickItSettings { WalkTowardOffscreenLabels = new ToggleNode(false) },
                gameController: ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(stickyTarget));

            bool handled = coordinator.TryHandleStickyOffscreenTarget(new Vector2(100f, 200f), allLabels: null);

            handled.Should().BeTrue();
            runtimeState.StickyOffscreenTargetAddress.Should().Be(0);
        }

        [TestMethod]
        public void TryWalkTowardOffscreenTarget_ReturnsFalse_WhenRitualBlockerIsActive()
        {
            var settings = new ClickItSettings
            {
                WalkTowardOffscreenLabels = new ToggleNode(true)
            };
            var runtimeState = new ClickRuntimeState
            {
                StickyOffscreenTargetAddress = 42
            };
            Entity ritualBlocker = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(
                address: 700,
                path: "Metadata/Terrain/Ritual/RitualBlocker");
            var pathfindingService = new PathfindingService();
            pathfindingService.RuntimeState.SetLatestPathState(
            [
                new PathfindingService.GridPoint(0, 0),
                new PathfindingService.GridPoint(1, 0)
            ],
                screenPath: null,
                targetPath: "Metadata/TestTarget");
            ClickDebugSnapshot? published = null;
            var coordinator = CreateCoordinator(
                runtimeState,
                settings: settings,
                gameController: ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(ritualBlocker),
                pathfindingService: pathfindingService,
                clickDebugPublisher: ClickTestDebugPublisherFactory.Create(() => true, snapshot => published = snapshot));

            bool walked = coordinator.TryWalkTowardOffscreenTarget();

            walked.Should().BeFalse();
            pathfindingService.GetLatestGridPath().Should().BeEmpty();
            published.Should().NotBeNull();
            published!.Stage.Should().Be("OffscreenPathingBlockedByRitual");
        }

        [TestMethod]
        public void TryWalkTowardOffscreenTarget_ReturnsFalse_WhenResolverFindsNoOffscreenTarget()
        {
            var settings = new ClickItSettings
            {
                WalkTowardOffscreenLabels = new ToggleNode(true)
            };
            var runtimeState = new ClickRuntimeState
            {
                StickyOffscreenTargetAddress = 42
            };
            var pathfindingService = new PathfindingService();
            pathfindingService.RuntimeState.SetLatestPathState(
            [
                new PathfindingService.GridPoint(0, 0),
                new PathfindingService.GridPoint(1, 0)
            ],
                screenPath: null,
                targetPath: "Metadata/TestTarget");
            var coordinator = CreateCoordinator(runtimeState, settings: settings, pathfindingService: pathfindingService);

            bool walked = coordinator.TryWalkTowardOffscreenTarget();

            walked.Should().BeFalse();
            runtimeState.StickyOffscreenTargetAddress.Should().Be(42);
            pathfindingService.GetLatestGridPath().Should().BeEmpty();
        }

        [TestMethod]
        public void CancelTraversalState_ClearsStickyTargetAndLatestPath()
        {
            var settings = new ClickItSettings
            {
                WalkTowardOffscreenLabels = new ToggleNode(true)
            };
            var runtimeState = new ClickRuntimeState
            {
                StickyOffscreenTargetAddress = 42
            };
            var pathfindingService = new PathfindingService();
            pathfindingService.RuntimeState.SetLatestPathState(
            [
                new PathfindingService.GridPoint(0, 0),
                new PathfindingService.GridPoint(1, 0)
            ],
                screenPath: null,
                targetPath: "Metadata/TestTarget");
            var coordinator = CreateCoordinator(runtimeState, settings: settings, pathfindingService: pathfindingService);

            coordinator.CancelTraversalState();

            runtimeState.StickyOffscreenTargetAddress.Should().Be(0);
            pathfindingService.GetLatestGridPath().Should().BeEmpty();
        }

        [TestMethod]
        public void TryWalkTowardOffscreenTarget_ReturnsFalse_WhenPreferredTargetStateCannotBeRead()
        {
            var settings = new ClickItSettings
            {
                WalkTowardOffscreenLabels = new ToggleNode(true)
            };
            var runtimeState = new ClickRuntimeState
            {
                StickyOffscreenTargetAddress = 42
            };
            var pathfindingService = new PathfindingService();
            pathfindingService.RuntimeState.SetLatestPathState(
            [
                new PathfindingService.GridPoint(0, 0),
                new PathfindingService.GridPoint(1, 0)
            ],
                screenPath: null,
                targetPath: "Metadata/TestTarget");
            var coordinator = CreateCoordinator(runtimeState, settings: settings, pathfindingService: pathfindingService);
            Entity preferredTarget = CreateEntityWithAddress(42);

            bool walked = coordinator.TryWalkTowardOffscreenTarget(preferredTarget);

            walked.Should().BeFalse();
            runtimeState.StickyOffscreenTargetAddress.Should().Be(0);
            pathfindingService.GetLatestGridPath().Should().BeEmpty();
        }

        [TestMethod]
        public void TryWalkTowardOffscreenTarget_ReturnsFalse_WhenPreferredTargetIsHidden()
        {
            var settings = new ClickItSettings
            {
                WalkTowardOffscreenLabels = new ToggleNode(true)
            };
            var runtimeState = new ClickRuntimeState();
            var pathfindingService = new PathfindingService();
            Entity preferredTarget = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(address: 2, isHidden: true);
            var coordinator = CreateCoordinator(runtimeState, settings: settings, pathfindingService: pathfindingService);

            bool walked = coordinator.TryWalkTowardOffscreenTarget(preferredTarget);

            walked.Should().BeFalse();
            runtimeState.StickyOffscreenTargetAddress.Should().Be(0);
            pathfindingService.GetLatestGridPath().Should().BeEmpty();
        }

        [TestMethod]
        public void TryStartTraversal_ReturnsTrue_AndSetsStickyTarget_WhenPreferredTargetIsValid()
        {
            var settings = new ClickItSettings
            {
                WalkTowardOffscreenLabels = new ToggleNode(true)
            };
            var runtimeState = new ClickRuntimeState();
            var pathfindingService = new PathfindingService();
            Entity preferredTarget = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(address: 12, path: "Metadata/Monsters/TestValid");
            var coordinator = CreateCoordinator(runtimeState, settings: settings, pathfindingService: pathfindingService);

            bool started = InvokeTryStartTraversal(coordinator, preferredTarget, out object? context);

            started.Should().BeTrue();
            context.Should().NotBeNull();
            runtimeState.StickyOffscreenTargetAddress.Should().Be(12);
            ReadTraversalContextPath(context!).Should().Be("Metadata/Monsters/TestValid");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TryStartTraversal_ConfirmsPreferredCursedCurrencyBeforeWalking()
        {
            var settings = new ClickItSettings();
            settings.ClickUltimatumCursedCurrency.Value = true;
            var runtimeState = new ClickRuntimeState();
            var coordinator = CreateCoordinator(runtimeState, settings: settings);
            Entity currency = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(
                address: 12, path: "Metadata/MiscellaneousObjects/Ultimatum/UltimatumCursedCurrency/UltiimatumCursedCurrencyChaos", distancePlayer: 20f);

            InvokeTryStartTraversal(coordinator, currency, out _).Should().BeFalse();
            runtimeState.StickyOffscreenTargetAddress.Should().Be(0);
            if (HostGame.IsPoE2)
                return;
            Thread.Sleep(70);
            InvokeTryStartTraversal(coordinator, currency, out _).Should().BeTrue();
            runtimeState.StickyOffscreenTargetAddress.Should().Be(12);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void CursedCurrencyConfirmedNoRoute_IsExcludedUntilTraversalStateIsCleared()
        {
            var settings = new ClickItSettings();
            settings.ClickUltimatumCursedCurrency.Value = true;
            settings.WalkTowardOffscreenLabels.Value = true;
            var runtimeState = new ClickRuntimeState();
            var coordinator = CreateCoordinator(runtimeState, settings: settings);
            Entity currency = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(
                address: 12, path: "Metadata/MiscellaneousObjects/Ultimatum/UltimatumCursedCurrency/UltiimatumCursedCurrencyChaos", distancePlayer: 20f);

            InvokeTryStartTraversal(coordinator, currency, out _).Should().BeFalse();
            if (HostGame.IsPoE2)
                return;
            Thread.Sleep(70);
            RuntimeMemberAccessor.SetRequiredMember(coordinator, "_blockedTargetAddress", 12L);
            RuntimeMemberAccessor.SetRequiredMember(coordinator, "_blockedAtMs", Environment.TickCount64);
            RuntimeMemberAccessor.SetRequiredMember(coordinator, "_blockedNoRouteWasConfirmed", true);

            coordinator.TryWalkTowardOffscreenTarget(currency).Should().BeFalse();

            var rejected = (Dictionary<long, long>)RuntimeMemberAccessor.GetRequiredMemberValue(coordinator, "_unreachableCurrency")!;
            rejected.Should().ContainKey(12);
            runtimeState.StickyOffscreenTargetAddress.Should().Be(0);
            coordinator.CancelTraversalState();
            rejected.Should().BeEmpty();
        }

        [TestMethod]
        public void TryBuildTraversalPath_ReturnsTrue_WhenPathfindingFailsWithoutNoRouteBlock()
        {
            var settings = new ClickItSettings
            {
                WalkTowardOffscreenLabels = new ToggleNode(true)
            };
            var runtimeState = new ClickRuntimeState();
            var pathfindingService = new PathfindingService();
            Entity preferredTarget = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(address: 22, path: "Metadata/Monsters/TestPath");
            var coordinator = new OffscreenPathingCoordinator(new OffscreenPathingCoordinatorDependencies(
                Settings: settings,
                GameController: null!,
                PathfindingService: pathfindingService,
                OnscreenMechanicPathingBlocker: null!,
                TraversalTargetResolver: null!,
                StickyTargetHandler: new OffscreenStickyTargetHandler(new OffscreenStickyTargetHandlerDependencies(
                    GameController: null!,
                    ShrineService: null!,
                    RuntimeState: runtimeState,
                    LabelInteraction: ClickTestServiceFactory.CreateLabelInteractionService(),
                    ChestLootSettlement: null!,
                    IsClickableInEitherSpace: static (_, _) => false,
                    PathfindingLabelSuppression: new PathfindingLabelSuppressionEvaluator(new PathfindingLabelSuppressionEvaluatorDependencies(settings, runtimeState)),
                    LabelInteractionPort: ClickTestServiceFactory.CreateNoOpLabelInteractionPort(),
                    HoldDebugTelemetryAfterSuccess: static _ => { })),
                MovementSkills: null!,
                LabelInteraction: ClickTestServiceFactory.CreateLabelInteractionService(),
                DebugLog: static _ => { },
                HoldDebugTelemetryAfterSuccess: static _ => { },
                ClickDebugPublisher: ClickTestDebugPublisherFactory.Create(() => true, _ => { }),
                PointIsInClickableArea: static (_, _) => false));
            bool started = InvokeTryStartTraversal(coordinator, preferredTarget, out object? context);

            started.Should().BeTrue();
            bool result = InvokeTryBuildTraversalPath(coordinator, context!, out bool builtPath);

            result.Should().BeTrue();
            builtPath.Should().BeFalse();
            pathfindingService.GetDebugSnapshot().LastFailureReason.Should().Be("GameController/target unavailable.");
        }

        [TestMethod]
        public void IsStickyTarget_ReturnsTrue_WhenEntityMatchesStickyAddress()
        {
            var runtimeState = new ClickRuntimeState
            {
                StickyOffscreenTargetAddress = 42
            };
            var coordinator = CreateCoordinator(runtimeState);
            Entity entity = CreateEntityWithAddress(42);

            coordinator.IsStickyTarget(entity).Should().BeTrue();
        }

        [TestMethod]
        public void TryHandleStickyOffscreenTarget_ReturnsTrue_WhenStickyTargetDirectClickSucceeds()
        {
            var runtimeState = new ClickRuntimeState();
            runtimeState.StickyOffscreenTargetAddress = 42;
            Entity stickyTarget = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(address: 42);
            LabelOnGround label = OffscreenStickyTargetGraphShaper.CreateVisibleLabel(stickyTarget);
            var coordinator = CreateCoordinator(
                runtimeState,
                gameController: ExileCoreVisibleObjectBuilder.CreateGameControllerWithEntities(stickyTarget),
                tryResolveClickPosition: static (_, _, _, _) => (true, new Vector2(25f, 40f)),
                executeInteraction: static _ => true,
                labelInteractionPort: new StubLabelInteractionPort(MechanicIds.BasicChests));

            bool handled = coordinator.TryHandleStickyOffscreenTarget(new Vector2(100f, 200f), [label]);

            handled.Should().BeTrue();
            runtimeState.StickyOffscreenTargetAddress.Should().Be(0);
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void HostPathingReads_RejectUnavailableEntityOrCamera()
        {
            OffscreenRuntimeSeam.Instance.GetPlayer(null!).Should().BeNull();
            OffscreenRuntimeSeam.Instance.GetWindowRectangle(null!).Should().Be(RectangleF.Empty);
            OffscreenRuntimeSeam.Instance.TryGetGridPosition(null!, out Vector2 grid).Should().BeFalse();
            grid.Should().Be(Vector2.Zero);
            OffscreenRuntimeSeam.Instance.TryProjectWorldToScreen(null!, null!, out Vector2 screen).Should().BeFalse();
            screen.Should().Be(Vector2.Zero);
        }

        [TestMethod]
        public void TryResolveTraversalClick_ReturnsFalse_WhenDirectionalWalkClickCannotBeResolved_WithRuntimeSeam()
        {
            ClickItSettings settings = new()
            {
                WalkTowardOffscreenLabels = new ToggleNode(true)
            };
            ClickRuntimeState runtimeState = new();
            Entity preferredTarget = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(address: 51, path: "Metadata/Monsters/TestProjected");
            OffscreenPathingCoordinator coordinator = CreateCoordinator(
                runtimeState,
                settings: settings,
                pointIsInClickableArea: static (_, _) => false,
                runtimeSeam: new StubOffscreenRuntimeSeam
                {
                    Player = EntityProbeFactory.Create(address: 1, gridX: 0, gridY: 0, type: EntityType.Monster),
                    PlayerGrid = Vector2.Zero,
                    TargetGrid = new Vector2(4f, 1f),
                    Window = new RectangleF(100f, 200f, 1280f, 720f),
                    ProjectedPoint = new Vector2(980f, 480f),
                    ProjectWorldToScreen = true
                });

            InvokeTryStartTraversal(coordinator, preferredTarget, out object? context).Should().BeTrue();
            bool walked = InvokeTryResolveTraversalClick(coordinator, context!, builtPath: false, out bool resolvedFromPath, out Vector2 targetScreen, out Vector2 walkClick);

            walked.Should().BeFalse();
            resolvedFromPath.Should().BeFalse();
            // Projected point is not clickable, so the resolver falls back to a fixed-radius grid-direction point toward the target.
            OffscreenPathingMath.TryComputeGridDirectionPoint(
                new Vector2(640f, 360f),
                deltaGridX: 4f,
                deltaGridY: 1f,
                radius: MathF.Min(1280f, 720f) * 0.30f,
                out Vector2 expectedTargetScreen).Should().BeTrue();
            targetScreen.Should().Be(expectedTargetScreen);
            walkClick.Should().Be(Vector2.Zero);
            runtimeState.StickyOffscreenTargetAddress.Should().Be(51);
        }

        [TestMethod]
        public void TryResolveTraversalClick_ReturnsTrue_WhenProjectedPointResolves_WithRuntimeSeam()
        {
            ClickItSettings settings = new()
            {
                WalkTowardOffscreenLabels = new ToggleNode(true)
            };
            ClickRuntimeState runtimeState = new();
            Entity preferredTarget = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(address: 52, path: "Metadata/Monsters/TestProjected");
            List<InteractionExecutionRequest> requests = [];
            OffscreenPathingCoordinator coordinator = CreateCoordinator(
                runtimeState,
                settings: settings,
                executeInteraction: request =>
                {
                    requests.Add(request);
                    return true;
                },
                pointIsInClickableArea: static (_, _) => true,
                runtimeSeam: new StubOffscreenRuntimeSeam
                {
                    Player = EntityProbeFactory.Create(address: 1, gridX: 0, gridY: 0, type: EntityType.Monster),
                    PlayerGrid = Vector2.Zero,
                    TargetGrid = new Vector2(4f, 1f),
                    Window = new RectangleF(100f, 200f, 1280f, 720f),
                    ProjectedPoint = new Vector2(980f, 480f),
                    ProjectWorldToScreen = true
                });

            InvokeTryStartTraversal(coordinator, preferredTarget, out object? context).Should().BeTrue();
            bool walked = InvokeTryResolveTraversalClick(coordinator, context!, builtPath: false, out bool resolvedFromPath, out Vector2 targetScreen, out Vector2 walkClick);

            walked.Should().BeTrue();
            resolvedFromPath.Should().BeFalse();
            targetScreen.Should().Be(new Vector2(980f, 480f));
            walkClick.Should().NotBe(default);
            runtimeState.StickyOffscreenTargetAddress.Should().Be(52);
        }

        [TestMethod]
        public void GetRemainingOffscreenPathNodeCount_ReturnsRemainingCount_WhenRuntimeSeamProvidesPlayer()
        {
            PathfindingService pathfindingService = new();
            pathfindingService.RuntimeState.SetLatestPathState(
            [
                new PathfindingService.GridPoint(0, 0),
                new PathfindingService.GridPoint(1, 0),
                new PathfindingService.GridPoint(2, 0),
                new PathfindingService.GridPoint(3, 0)
            ],
                screenPath: null,
                targetPath: "Metadata/TestTarget");
            Entity player = EntityProbeFactory.Create(address: 1, gridX: 1, gridY: 0, type: EntityType.Monster);
            OffscreenPathingCoordinator coordinator = CreateCoordinator(
                new ClickRuntimeState(),
                pathfindingService: pathfindingService,
                runtimeSeam: new StubOffscreenRuntimeSeam
                {
                    Player = player,
                    PlayerGrid = new Vector2(1f, 0f)
                });

            int remaining = coordinator.GetRemainingOffscreenPathNodeCount();

            remaining.Should().Be(2);
        }

        [TestMethod]
        public void GetRemainingOffscreenPathNodeCount_ReturnsZero_WhenRuntimeSeamProvidesNoPlayer()
        {
            PathfindingService pathfindingService = new();
            pathfindingService.RuntimeState.SetLatestPathState(
            [
                new PathfindingService.GridPoint(0, 0),
                new PathfindingService.GridPoint(1, 0)
            ],
                screenPath: null,
                targetPath: "Metadata/TestTarget");
            OffscreenPathingCoordinator coordinator = CreateCoordinator(
                new ClickRuntimeState(),
                pathfindingService: pathfindingService,
                runtimeSeam: new StubOffscreenRuntimeSeam());

            int remaining = coordinator.GetRemainingOffscreenPathNodeCount();

            remaining.Should().Be(0);
        }

        [TestMethod]
        public void GetRemainingOffscreenPathNodeCount_ReturnsZero_WhenRuntimeSeamCannotResolvePlayerGrid()
        {
            PathfindingService pathfindingService = new();
            pathfindingService.RuntimeState.SetLatestPathState(
            [
                new PathfindingService.GridPoint(0, 0),
                new PathfindingService.GridPoint(1, 0)
            ],
                screenPath: null,
                targetPath: "Metadata/TestTarget");
            Entity player = EntityProbeFactory.Create(address: 1, gridX: 0, gridY: 0, type: EntityType.Monster);
            OffscreenPathingCoordinator coordinator = CreateCoordinator(
                new ClickRuntimeState(),
                pathfindingService: pathfindingService,
                runtimeSeam: new StubOffscreenRuntimeSeam
                {
                    Player = player,
                    PlayerGrid = Vector2.Zero,
                    CanResolvePlayerGrid = false
                });

            int remaining = coordinator.GetRemainingOffscreenPathNodeCount();

            remaining.Should().Be(0);
        }

        [TestMethod]
        public void TryResolveOffscreenTargetScreenPointFromPath_ReturnsTrue_WhenRuntimeSeamProvidesPlayerAndWindow()
        {
            PathfindingService pathfindingService = new();
            pathfindingService.RuntimeState.SetLatestPathState(
            [
                new PathfindingService.GridPoint(0, 0),
                new PathfindingService.GridPoint(2, 0),
                new PathfindingService.GridPoint(4, 0)
            ],
                screenPath: null,
                targetPath: "Metadata/TestTarget");
            Entity player = EntityProbeFactory.Create(address: 1, gridX: 0, gridY: 0, type: EntityType.Monster);
            RectangleF window = new(100f, 200f, 1280f, 720f);
            OffscreenPathingCoordinator coordinator = CreateCoordinator(
                new ClickRuntimeState(),
                pathfindingService: pathfindingService,
                runtimeSeam: new StubOffscreenRuntimeSeam
                {
                    Player = player,
                    PlayerGrid = Vector2.Zero,
                    Window = window
                });

            bool resolved = InvokeTryResolveOffscreenTargetScreenPointFromPath(coordinator, out Vector2 targetScreen);

            resolved.Should().BeTrue();
            OffscreenPathingMath.IsInsideWindow(new RectangleF(0, 0, window.Width, window.Height), targetScreen).Should().BeTrue();
        }

        [TestMethod]
        public void TryResolveOffscreenTargetScreenPointFromPath_ReturnsFalse_WhenPathIsTooShort()
        {
            PathfindingService pathfindingService = new();
            pathfindingService.RuntimeState.SetLatestPathState(
            [
                new PathfindingService.GridPoint(0, 0)
            ],
                screenPath: null,
                targetPath: "Metadata/TestTarget");
            Entity player = EntityProbeFactory.Create(address: 1, gridX: 0, gridY: 0, type: EntityType.Monster);
            OffscreenPathingCoordinator coordinator = CreateCoordinator(
                new ClickRuntimeState(),
                pathfindingService: pathfindingService,
                runtimeSeam: new StubOffscreenRuntimeSeam
                {
                    Player = player,
                    PlayerGrid = Vector2.Zero
                });

            bool resolved = InvokeTryResolveOffscreenTargetScreenPointFromPath(coordinator, out Vector2 targetScreen);

            resolved.Should().BeFalse();
            targetScreen.Should().Be(Vector2.Zero);
        }

        [TestMethod]
        public void TryResolveOffscreenTargetScreenPoint_ReturnsProjectedPoint_WhenRuntimeSeamProvidesFiniteProjection()
        {
            RectangleF window = new(100f, 200f, 1280f, 720f);
            Entity player = EntityProbeFactory.Create(address: 1, gridX: 0, gridY: 0, type: EntityType.Monster);
            Entity target = EntityProbeFactory.Create(address: 2, gridX: 3, gridY: 2, type: EntityType.Monster);
            OffscreenPathingCoordinator coordinator = CreateCoordinator(
                new ClickRuntimeState(),
                runtimeSeam: new StubOffscreenRuntimeSeam
                {
                    Player = player,
                    PlayerGrid = Vector2.Zero,
                    TargetGrid = new Vector2(3f, 2f),
                    Window = window,
                    ProjectedPoint = new Vector2(900f, 500f),
                    ProjectWorldToScreen = true
                });

            bool resolved = InvokeTryResolveOffscreenTargetScreenPoint(coordinator, target, out Vector2 targetScreen);

            resolved.Should().BeTrue();
            targetScreen.Should().Be(new Vector2(900f, 500f));
        }

        [TestMethod]
        public void TryResolveOffscreenTargetScreenPoint_FallsBackToGridDirection_WhenProjectedPointIsNearCorner()
        {
            RectangleF window = new(100f, 200f, 1280f, 720f);
            Entity player = EntityProbeFactory.Create(address: 1, gridX: 0, gridY: 0, type: EntityType.Monster);
            Entity target = EntityProbeFactory.Create(address: 2, gridX: 5, gridY: 1, type: EntityType.Monster);
            OffscreenPathingCoordinator coordinator = CreateCoordinator(
                new ClickRuntimeState(),
                runtimeSeam: new StubOffscreenRuntimeSeam
                {
                    Player = player,
                    PlayerGrid = Vector2.Zero,
                    TargetGrid = new Vector2(5f, 1f),
                    Window = window,
                    ProjectedPoint = new Vector2(5f, 5f),
                    ProjectWorldToScreen = true
                });

            bool resolved = InvokeTryResolveOffscreenTargetScreenPoint(coordinator, target, out Vector2 targetScreen);

            resolved.Should().BeTrue();
            targetScreen.Should().NotBe(new Vector2(5f, 5f));
            OffscreenPathingMath.IsInsideWindow(new RectangleF(0, 0, window.Width, window.Height), targetScreen).Should().BeTrue();
        }

        [TestMethod]
        public void TryResolveOffscreenTargetScreenPoint_ReturnsFalse_WhenProjectionAndGridFallbackBothFail()
        {
            RectangleF window = new(100f, 200f, 1280f, 720f);
            Entity player = EntityProbeFactory.Create(address: 1, gridX: 0, gridY: 0, type: EntityType.Monster);
            Entity target = EntityProbeFactory.Create(address: 2, gridX: 5, gridY: 1, type: EntityType.Monster);
            OffscreenPathingCoordinator coordinator = CreateCoordinator(
                new ClickRuntimeState(),
                runtimeSeam: new StubOffscreenRuntimeSeam
                {
                    Player = player,
                    PlayerGrid = Vector2.Zero,
                    TargetGrid = Vector2.Zero,
                    Window = window,
                    ProjectWorldToScreen = false
                });

            bool resolved = InvokeTryResolveOffscreenTargetScreenPoint(coordinator, target, out Vector2 targetScreen);

            resolved.Should().BeFalse();
            targetScreen.Should().Be(Vector2.Zero);
        }

        [TestMethod]
        public void TryResolveOnScreenTargetScreenPoint_ReturnsProjection_WhenOnScreenAndClickable()
        {
            RectangleF window = new(100f, 200f, 1280f, 720f);
            Entity target = EntityProbeFactory.Create(address: 2, gridX: 3, gridY: 2, type: EntityType.Monster);
            OffscreenPathingCoordinator coordinator = CreateCoordinator(
                new ClickRuntimeState(),
                runtimeSeam: new StubOffscreenRuntimeSeam
                {
                    Window = window,
                    ProjectedPoint = new Vector2(900f, 500f),
                    ProjectWorldToScreen = true
                });

            bool resolved = InvokeTryResolveOnScreenTargetScreenPoint(coordinator, target, out Vector2 targetScreen);

            resolved.Should().BeTrue();
            targetScreen.Should().Be(new Vector2(900f, 500f));
        }

        [TestMethod]
        public void TryResolveOnScreenTargetScreenPoint_ReturnsFalse_WhenProjectionIsOutsideWindow()
        {
            RectangleF window = new(100f, 200f, 1280f, 720f);
            Entity target = EntityProbeFactory.Create(address: 2, gridX: 3, gridY: 2, type: EntityType.Monster);
            OffscreenPathingCoordinator coordinator = CreateCoordinator(
                new ClickRuntimeState(),
                runtimeSeam: new StubOffscreenRuntimeSeam
                {
                    Window = window,
                    ProjectedPoint = new Vector2(-50f, 400f),
                    ProjectWorldToScreen = true
                });

            bool resolved = InvokeTryResolveOnScreenTargetScreenPoint(coordinator, target, out Vector2 targetScreen);

            resolved.Should().BeFalse();
            targetScreen.Should().Be(Vector2.Zero);
        }

        [TestMethod]
        public void TryResolveOnScreenTargetScreenPoint_ReturnsFalse_WhenProjectionIsNearCorner()
        {
            RectangleF window = new(100f, 200f, 1280f, 720f);
            Entity target = EntityProbeFactory.Create(address: 2, gridX: 3, gridY: 2, type: EntityType.Monster);
            OffscreenPathingCoordinator coordinator = CreateCoordinator(
                new ClickRuntimeState(),
                runtimeSeam: new StubOffscreenRuntimeSeam
                {
                    Window = window,
                    ProjectedPoint = new Vector2(20f, 20f),
                    ProjectWorldToScreen = true
                });

            bool resolved = InvokeTryResolveOnScreenTargetScreenPoint(coordinator, target, out Vector2 targetScreen);

            resolved.Should().BeFalse();
            targetScreen.Should().Be(Vector2.Zero);
        }

        [TestMethod]
        public void TryResolveOnScreenTargetScreenPoint_ReturnsFalse_WhenProjectionIsNotClickable()
        {
            RectangleF window = new(100f, 200f, 1280f, 720f);
            Entity target = EntityProbeFactory.Create(address: 2, gridX: 3, gridY: 2, type: EntityType.Monster);
            OffscreenPathingCoordinator coordinator = CreateCoordinator(
                new ClickRuntimeState(),
                pointIsInClickableArea: static (_, _) => false,
                runtimeSeam: new StubOffscreenRuntimeSeam
                {
                    Window = window,
                    ProjectedPoint = new Vector2(900f, 500f),
                    ProjectWorldToScreen = true
                });

            bool resolved = InvokeTryResolveOnScreenTargetScreenPoint(coordinator, target, out Vector2 targetScreen);

            resolved.Should().BeFalse();
            targetScreen.Should().Be(Vector2.Zero);
        }

        [TestMethod]
        public void TryResolveOnScreenTargetScreenPoint_ReturnsFalse_WhenProjectionFails()
        {
            RectangleF window = new(100f, 200f, 1280f, 720f);
            Entity target = EntityProbeFactory.Create(address: 2, gridX: 3, gridY: 2, type: EntityType.Monster);
            OffscreenPathingCoordinator coordinator = CreateCoordinator(
                new ClickRuntimeState(),
                runtimeSeam: new StubOffscreenRuntimeSeam
                {
                    Window = window,
                    ProjectWorldToScreen = false
                });

            bool resolved = InvokeTryResolveOnScreenTargetScreenPoint(coordinator, target, out Vector2 targetScreen);

            resolved.Should().BeFalse();
            targetScreen.Should().Be(Vector2.Zero);
        }

        [TestMethod]
        public void HandleSuccessfulTraversalMovementSkill_ReturnsTrue_AndPublishesSuccessTelemetry()
        {
            ClickItSettings settings = new()
            {
                WalkTowardOffscreenLabels = new ToggleNode(true),
                DebugMode = new ToggleNode(true)
            };
            ClickRuntimeState runtimeState = new();
            Entity preferredTarget = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(address: 61, path: "Metadata/Monsters/MovementSkillSuccess");
            List<string> debugLogs = [];
            List<string> heldTelemetry = [];
            PathfindingService pathfindingService = new();
            OffscreenPathingCoordinator coordinator = CreateCoordinator(
                runtimeState,
                settings: settings,
                pathfindingService: pathfindingService,
                debugLog: debugLogs.Add,
                holdDebugTelemetryAfterSuccess: heldTelemetry.Add,
                runtimeSeam: new StubOffscreenRuntimeSeam
                {
                    Player = EntityProbeFactory.Create(address: 1, gridX: 0, gridY: 0, type: EntityType.Monster),
                    PlayerGrid = Vector2.Zero,
                    TargetGrid = new Vector2(7f, 3f),
                    Window = new RectangleF(100f, 200f, 1280f, 720f)
                });

            InvokeTryStartTraversal(coordinator, preferredTarget, out object? context).Should().BeTrue();

            bool result = InvokeHandleSuccessfulTraversalMovementSkill(
                coordinator,
                context!,
                builtPath: true,
                resolvedFromPath: false,
                targetScreen: new Vector2(820f, 460f),
                movementSkillCastPoint: new Vector2(700f, 420f),
                movementSkillDebug: "Used Shield Charge");

            result.Should().BeTrue();
            heldTelemetry.Should().ContainSingle().Which.Should().Contain("Offscreen traversal movement skill used: Metadata/Monsters/MovementSkillSuccess");
            debugLogs.Should().ContainSingle(log => log.Contains("Used movement skill toward offscreen target: Metadata/Monsters/MovementSkillSuccess", StringComparison.Ordinal));
            OffscreenMovementDebugSnapshot snapshot = pathfindingService.GetLatestOffscreenMovementDebug();
            snapshot.Stage.Should().Be("MovementSkillUsed");
            snapshot.TargetPath.Should().Be("Metadata/Monsters/MovementSkillSuccess");
            snapshot.ClickScreen.Should().Be(new Vector2(700f, 420f));
            snapshot.MovementSkillDebug.Should().Be("Used Shield Charge");
        }

        [TestMethod]
        public void HandleTraversalClickResult_ReturnsFalse_WhenClickIsRejected()
        {
            ClickItSettings settings = new()
            {
                WalkTowardOffscreenLabels = new ToggleNode(true),
                DebugMode = new ToggleNode(true)
            };
            ClickRuntimeState runtimeState = new();
            Entity preferredTarget = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(address: 62, path: "Metadata/Monsters/ClickRejected");
            List<string> debugLogs = [];
            List<string> heldTelemetry = [];
            PathfindingService pathfindingService = new();
            OffscreenPathingCoordinator coordinator = CreateCoordinator(
                runtimeState,
                settings: settings,
                pathfindingService: pathfindingService,
                debugLog: debugLogs.Add,
                holdDebugTelemetryAfterSuccess: heldTelemetry.Add,
                runtimeSeam: new StubOffscreenRuntimeSeam
                {
                    Player = EntityProbeFactory.Create(address: 1, gridX: 0, gridY: 0, type: EntityType.Monster),
                    PlayerGrid = Vector2.Zero,
                    TargetGrid = new Vector2(8f, 2f),
                    Window = new RectangleF(100f, 200f, 1280f, 720f)
                });

            InvokeTryStartTraversal(coordinator, preferredTarget, out object? context).Should().BeTrue();

            bool result = InvokeHandleTraversalClickResult(
                coordinator,
                context!,
                builtPath: false,
                resolvedFromPath: false,
                targetScreen: new Vector2(830f, 470f),
                walkClick: new Vector2(760f, 440f),
                movementSkillDebug: "No movement skill",
                clicked: false);

            result.Should().BeFalse();
            heldTelemetry.Should().BeEmpty();
            debugLogs.Where(l => !l.Contains("[TryWalkTowardOffscreenTarget] ResolveTraversalTarget: found target")).Should().BeEmpty();
            OffscreenMovementDebugSnapshot snapshot = pathfindingService.GetLatestOffscreenMovementDebug();
            snapshot.Stage.Should().Be("ClickRejected");
            snapshot.TargetPath.Should().Be("Metadata/Monsters/ClickRejected");
            snapshot.ClickScreen.Should().Be(new Vector2(760f, 440f));
            pathfindingService.GetLatestGridPath().Should().BeEmpty();
        }

        [TestMethod]
        public void HandleTraversalClickResult_ReturnsTrue_WhenClickSucceeds()
        {
            ClickItSettings settings = new()
            {
                WalkTowardOffscreenLabels = new ToggleNode(true),
                DebugMode = new ToggleNode(true)
            };
            ClickRuntimeState runtimeState = new();
            Entity preferredTarget = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(address: 63, path: "Metadata/Monsters/ClickSucceeded");
            List<string> debugLogs = [];
            List<string> heldTelemetry = [];
            PathfindingService pathfindingService = new();
            OffscreenStickyTargetHandler stickyHandler = new(new OffscreenStickyTargetHandlerDependencies(
                GameController: null!,
                ShrineService: null!,
                RuntimeState: runtimeState,
                LabelInteraction: null!,
                ChestLootSettlement: null!,
                IsClickableInEitherSpace: static (_, _) => true,
                PathfindingLabelSuppression: new PathfindingLabelSuppressionEvaluator(new PathfindingLabelSuppressionEvaluatorDependencies(settings, runtimeState)),
                LabelInteractionPort: ClickTestServiceFactory.CreateNoOpLabelInteractionPort(),
                HoldDebugTelemetryAfterSuccess: heldTelemetry.Add));
            OffscreenPathingCoordinator coordinator = new(new OffscreenPathingCoordinatorDependencies(
                Settings: settings,
                GameController: null!,
                PathfindingService: pathfindingService,
                OnscreenMechanicPathingBlocker: null!,
                TraversalTargetResolver: null!,
                StickyTargetHandler: stickyHandler,
                MovementSkills: null!,
                LabelInteraction: null!,
                DebugLog: debugLogs.Add,
                HoldDebugTelemetryAfterSuccess: heldTelemetry.Add,
                ClickDebugPublisher: ClickTestDebugPublisherFactory.Create(() => true, _ => { }),
                PointIsInClickableArea: static (_, _) => true,
                RuntimeSeam: new StubOffscreenRuntimeSeam
                {
                    Player = EntityProbeFactory.Create(address: 1, gridX: 0, gridY: 0, type: EntityType.Monster),
                    PlayerGrid = Vector2.Zero,
                    TargetGrid = new Vector2(9f, 5f),
                    Window = new RectangleF(100f, 200f, 1280f, 720f)
                }));

            InvokeTryStartTraversal(coordinator, preferredTarget, out object? context).Should().BeTrue();

            bool result = InvokeHandleTraversalClickResult(
                coordinator,
                context!,
                builtPath: true,
                resolvedFromPath: true,
                targetScreen: new Vector2(840f, 480f),
                walkClick: new Vector2(770f, 450f),
                movementSkillDebug: string.Empty,
                clicked: true);

            result.Should().BeTrue();
            heldTelemetry.Should().ContainSingle().Which.Should().Contain("Offscreen traversal click succeeded: Metadata/Monsters/ClickSucceeded");
            debugLogs.Should().ContainSingle(log => log.Contains("Walking toward offscreen target: Metadata/Monsters/ClickSucceeded", StringComparison.Ordinal));
            OffscreenMovementDebugSnapshot snapshot = pathfindingService.GetLatestOffscreenMovementDebug();
            snapshot.Stage.Should().Be("Clicked");
            snapshot.TargetPath.Should().Be("Metadata/Monsters/ClickSucceeded");
            snapshot.ClickScreen.Should().Be(new Vector2(770f, 450f));
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(false)]
        [DataRow(true)]
        public void OffscreenWalk_SendsDesktopInputAndClientSafetyPoint(bool stickyOutsideRadius)
        {
            ClickItSettings settings = new()
            {
                WalkTowardOffscreenLabels = new ToggleNode(true),
                ClickDistanceEnabled = new ToggleNode(stickyOutsideRadius),
                UseMovementSkillsForOffscreenPathfinding = new ToggleNode(true),
                DebugMode = new ToggleNode(true)
            };
            ClickRuntimeState runtimeState = new();
            Entity preferredTarget = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(
                address: 64, path: "Metadata/Monsters/PublicTraversalSuccess", distancePlayer: 150);
            List<string> debugLogs = [];
            List<string> heldTelemetry = [];
            PathfindingService pathfindingService = new();
            GameController interactionController = ExileCoreVisibleObjectBuilder.CreateGameControllerWithWindow(new RectangleF(100f, 200f, 1280f, 720f));
            if (HostGame.IsPoE2)
                interactionController = UnpausedInputController.Create(interactionController)!;
            ClickDebugPublicationService clickDebugPublisher = ClickTestDebugPublisherFactory.Create(() => true, _ => { });
            Func<Vector2, string, bool> pointIsInClickableArea = static (_, _) => true;
            ILabelInteractionPort labelInteractionPort = ClickTestServiceFactory.CreateNoOpLabelInteractionPort();
            InteractionExecutionRequest? walkRequest = null;
            ClickLabelInteractionService labelInteraction = ClickTestServiceFactory.CreateLabelInteractionService(
                gameController: interactionController,
                labelInteractionPort: labelInteractionPort,
                executeInteraction: request =>
                {
                    walkRequest = request;
                    return true;
                },
                isClickableInEitherSpace: pointIsInClickableArea,
                isInsideWindowInEitherSpace: static _ => true);
            MovementSkillCoordinator movementSkills = new(new MovementSkillCoordinatorDependencies(
                Settings: settings,
                GameController: interactionController,
                RuntimeState: runtimeState,
                PerformanceMonitor: new PerformanceMonitor(settings),
                GetRemainingOffscreenPathNodeCount: () => 0,
                EnsureCursorInsideGameWindowForClick: static _ => true,
                PointIsInClickableArea: pointIsInClickableArea,
                DebugLog: debugLogs.Add));
            OffscreenStickyTargetHandler stickyHandler = new(new OffscreenStickyTargetHandlerDependencies(
                GameController: interactionController,
                ShrineService: new ShrineService(interactionController, (Camera)RuntimeHelpers.GetUninitializedObject(typeof(Camera))),
                RuntimeState: runtimeState,
                LabelInteraction: labelInteraction,
                ChestLootSettlement: CreateChestLootSettlementTracker(settings, clickDebugPublisher, labelInteraction),
                IsClickableInEitherSpace: pointIsInClickableArea,
                PathfindingLabelSuppression: new PathfindingLabelSuppressionEvaluator(new PathfindingLabelSuppressionEvaluatorDependencies(settings, runtimeState)),
                LabelInteractionPort: labelInteractionPort,
                HoldDebugTelemetryAfterSuccess: heldTelemetry.Add));
            OffscreenPathingCoordinator coordinator = new(new OffscreenPathingCoordinatorDependencies(
                Settings: settings,
                GameController: null!,
                PathfindingService: pathfindingService,
                OnscreenMechanicPathingBlocker: new OnscreenMechanicPathingBlocker(new OnscreenMechanicPathingBlockerDependencies(
                    Settings: settings,
                    AltarAutomation: ClickTestServiceFactory.CreateAltarAutomationService(settings),
                    VisibleMechanics: new StubVisibleMechanicSelectionSource(hasClickableShrine: false, hasLostShipment: false, hasSettlers: false),
                    ClickDebugPublisher: clickDebugPublisher)),
                TraversalTargetResolver: null!,
                StickyTargetHandler: stickyHandler,
                MovementSkills: movementSkills,
                LabelInteraction: labelInteraction,
                DebugLog: debugLogs.Add,
                HoldDebugTelemetryAfterSuccess: heldTelemetry.Add,
                ClickDebugPublisher: clickDebugPublisher,
                PointIsInClickableArea: pointIsInClickableArea,
                RuntimeSeam: new StubOffscreenRuntimeSeam
                {
                    Player = EntityProbeFactory.Create(address: 1, gridX: 0, gridY: 0, type: EntityType.Monster),
                    PlayerGrid = Vector2.Zero,
                    TargetGrid = new Vector2(6f, 1f),
                    Window = new RectangleF(100f, 200f, 1280f, 720f),
                    ProjectedPoint = new Vector2(980f, 480f),
                    ProjectWorldToScreen = true
                }));

            bool walked;
            if (stickyOutsideRadius)
            {
                stickyHandler.SetStickyOffscreenTarget(preferredTarget);
                walked = coordinator.TryHandleStickyOffscreenTarget(new Vector2(100f, 200f),
                    [OffscreenStickyTargetGraphShaper.CreateVisibleLabel(preferredTarget)]);
            }
            else
                walked = coordinator.TryWalkTowardOffscreenTarget(preferredTarget);

            walked.Should().BeTrue();
            heldTelemetry.Should().ContainSingle().Which.Should().Contain("Offscreen traversal click succeeded: Metadata/Monsters/PublicTraversalSuccess");
            debugLogs.Should().Contain(log => log.Contains("Movement skill not used: Skipped: no fresh path available", StringComparison.Ordinal));
            debugLogs.Should().Contain(log => log.Contains("Walking toward offscreen target: Metadata/Monsters/PublicTraversalSuccess", StringComparison.Ordinal));
            OffscreenMovementDebugSnapshot snapshot = pathfindingService.GetLatestOffscreenMovementDebug();
            snapshot.Stage.Should().Be("Clicked");
            snapshot.TargetPath.Should().Be("Metadata/Monsters/PublicTraversalSuccess");
            snapshot.MovementSkillDebug.Should().Contain("no fresh path available");
            runtimeState.StickyOffscreenTargetAddress.Should().Be(64);
            walkRequest.Should().NotBeNull();
            walkRequest!.Value.Interval.Should().Be(IntervalKind.Walk);
            walkRequest!.Value.ClientClickPosition.Should().NotBeNull();
            walkRequest.Value.ClickPosition.Should().Be(walkRequest.Value.ClientClickPosition!.Value + new Vector2(100f, 200f));
        }




        [TestMethod]
        public void OffsetAwayFromScreenCenter_MovesPointTowardCenter_AndStaysInsideWindow()
        {
            OffscreenPathingCoordinator.OffsetAwayFromScreenCenter(new Vector2(100f, 100f), new Size2F(1920f, 1080f), 90f)
                .Should().Be(new Vector2(190f, 190f));

            OffscreenPathingCoordinator.OffsetAwayFromScreenCenter(new Vector2(1800f, 900f), new Size2F(1920f, 1080f), 90f)
                .Should().Be(new Vector2(1710f, 810f));

            // Points near the edges are offset inward and stay inside the window.
            OffscreenPathingCoordinator.OffsetAwayFromScreenCenter(new Vector2(10f, 10f), new Size2F(1920f, 1080f), 90f)
                .Should().Be(new Vector2(100f, 100f));
            OffscreenPathingCoordinator.OffsetAwayFromScreenCenter(new Vector2(1910f, 1070f), new Size2F(1920f, 1080f), 90f)
                .Should().Be(new Vector2(1820f, 980f));
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void BlightWalkRejectsAuguryHoverAndTriesOtherRecentlyUnblockedPoints()
        {
            OffscreenPathingCoordinator.IsAuguryCardHoverPath("Metadata/Terrain/Leagues/Augury/Objects/AuguryCardObject").Should().BeTrue();
            OffscreenPathingCoordinator.IsAuguryCardHoverPath("metadata/terrain/leagues/augury/object/augurycardobject").Should().BeTrue();
            OffscreenPathingCoordinator.IsAuguryCardHoverPath(null).Should().BeFalse();
            OffscreenPathingCoordinator.IsAuguryCardHoverPath("Metadata/Terrain/Leagues/Augury/Objects/AnotherObject").Should().BeFalse();

            (Vector2 Point, long Time)[] rejected = [(new(620, 300), 1000), (new(604, 218), 1100)];
            bool found = OffscreenPathingCoordinator.TryResolveBlightWalkPoint(new(400, 300), new(800, 300),
                null, 1000, 800, point => !OffscreenPathingCoordinator.IsRecentlyRejectedBlightPoint(point, rejected, 1200), null, out Vector2 click);
            found.Should().BeTrue();
            click.Y.Should().BeGreaterThan(300);
            OffscreenPathingCoordinator.IsRecentlyRejectedBlightPoint(new(620, 300), rejected, 3201).Should().BeFalse();
        }

        [TestMethod]
        public void BlightWalkUsesShortApproachForClippedPopupAndAvoidsTheStraightClickWhenBlocked()
        {
            Vector2 player = new(400, 300);
            RectangleF popup = new(655, 200, 160, 160);
            bool found = OffscreenPathingCoordinator.TryResolveBlightWalkPoint(player, new Vector2(730, 280),
                popup, 800, 600, point => point.Y != 300f,
                projected => projected.Right <= 800 && projected.Left >= 0, out Vector2 click);

            found.Should().BeTrue();
            click.X.Should().BeGreaterThan(player.X);
            click.Y.Should().NotBe(player.Y);
            Vector2.Distance(player, click).Should().BeApproximately(80f, 0.01f);
        }

        [TestMethod]
        public void BlightWalkDoesNotReturnAnUncheckedFallbackWhenEveryCandidateIsBlocked()
        {
            OffscreenPathingCoordinator.TryResolveBlightWalkPoint(new Vector2(400, 300),
                new Vector2(900, 300), null, 800, 600, static _ => false, null, out _)
                .Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void BlightRepositionFindsSafePointFurtherToSideOfTowerIcon()
        {
            Vector2 player = new(400, 300);
            bool found = OffscreenPathingCoordinator.TryResolveBlightWalkPoint(player, new Vector2(800, 300),
                null, 1000, 800, candidate => candidate.Y > 480, null, out Vector2 click);

            found.Should().BeTrue();
            click.X.Should().BeGreaterThan(player.X);
            click.Y.Should().BeGreaterThan(480);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void BlightRepositionFallbackRequiresTheEntireControlToFit()
        {
            RectangleF halfVisibleIcon = new(750, 200, 100, 100);
            Vector2 player = new(400, 300);
            Vector2 tower = new(800, 300);

            OffscreenPathingCoordinator.TryResolveBlightWalkPoint(player, tower, halfVisibleIcon, 800, 600,
                static _ => true, static predicted => predicted.Right <= 800, out Vector2 click,
                requirePopupFit: true).Should().BeTrue();
            click.X.Should().BeGreaterThanOrEqualTo(450);

            OffscreenPathingCoordinator.TryResolveBlightWalkPoint(player, tower, halfVisibleIcon, 800, 600,
                static _ => true, static _ => false, out _, requirePopupFit: true).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void BlightRouteFollowsBendsWithinWalkingBudgetAndBacktracksFromBlockedWaypoint()
        {
            Vector2 player = new(400, 300);
            Vector2[] route = [new(460, 300), new(460, 370), new(520, 370), new(520, 410)];

            OffscreenPathingCoordinator.TryResolveBlightRoutePoint(player, route, null, 800, 600,
                static _ => true, null, out Vector2 clear).Should().BeTrue();
            clear.Should().Be(route[2], "the last waypoint is nearby in a straight line but too far along the corridor");

            OffscreenPathingCoordinator.TryResolveBlightRoutePoint(player, route, null, 800, 600,
                candidate => candidate == route[1], null, out Vector2 blocked).Should().BeTrue();
            blocked.Should().Be(route[1]);

            OffscreenPathingCoordinator.TryResolveBlightRoutePoint(player, route, null, 800, 600,
                static _ => false, null, out _).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void BlightRoutePrefersWaypointThatRevealsPopupAndDoesNotOvershootRouteEnd()
        {
            Vector2[] route = [new(450, 300), new(450, 340)];
            RectangleF popup = new(765, 200, 80, 140);

            OffscreenPathingCoordinator.TryResolveBlightRoutePoint(new(400, 300), route, popup, 800, 600,
                static _ => true, predicted => predicted.Right <= 800 && predicted.Top >= 180,
                out Vector2 reveal).Should().BeTrue();
            reveal.Should().Be(route[0]);

            OffscreenPathingCoordinator.TryResolveBlightRoutePoint(new(400, 300), route, null, 800, 600,
                static _ => true, null, out Vector2 end).Should().BeTrue();
            end.Should().Be(route[^1]);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void BlightRouteStopsAtFirstSafeWaypointThatMakesControlClickable()
        {
            Vector2 player = new(400, 300);
            Vector2[] route = [new(420, 300), new(450, 300), new(500, 300)];
            RectangleF popup = new(770, 200, 80, 100);

            OffscreenPathingCoordinator.TryResolveBlightRoutePoint(player, route, popup, 800, 600,
                static _ => true, predicted => predicted.Right <= 800, out Vector2 click).Should().BeTrue();
            click.Should().Be(route[1]);

            OffscreenPathingCoordinator.TryResolveBlightRoutePoint(player, route, popup, 800, 600,
                candidate => candidate != route[1], predicted => predicted.Right <= 800, out click).Should().BeTrue();
            click.Should().Be(route[2], "a visible control does not make an unsafe walking point clickable");
        }

        [TestMethod]
        public void ResolveSafeClickAlongPath_ReturnsClickablePointTowardPlayer_WhenAllPointsClickable()
        {
            Vector2 target = new(1303f, 199f);

            Vector2 result = OffscreenPathingCoordinator.ResolveSafeClickAlongPath(
                target,
                new Size2F(1920f, 1080f),
                static _ => true);

            result.X.Should().BeLessThan(target.X);
            result.Y.Should().BeGreaterThan(target.Y);
            (result - target).Length().Should().BeApproximately(90f, 1f);
        }

        [TestMethod]
        public void ResolveSafeClickAlongPath_StepsFurtherUntilPointIsClickable()
        {
            Vector2 target = new(1303f, 199f);

            // The first ~150px toward the player are blocked (e.g. buff bar); the walk must keep stepping back along the path until it finds a clickable point.
            Vector2 result = OffscreenPathingCoordinator.ResolveSafeClickAlongPath(
                target,
                new Size2F(1920f, 1080f),
                point => (point - target).Length() >= 200f);

            result.X.Should().BeLessThan(target.X);
            result.Y.Should().BeGreaterThan(target.Y);
            (result - target).Length().Should().BeGreaterThanOrEqualTo(200f);
        }

        [TestMethod]
        public void ResolveSafeClickAlongPath_ReturnsTarget_WhenTargetIsAtWindowCenter()
        {
            Vector2 target = new(960f, 540f);

            Vector2 result = OffscreenPathingCoordinator.ResolveSafeClickAlongPath(
                target,
                new Size2F(1920f, 1080f),
                static _ => false);

            result.Should().Be(target);
        }

        private static OffscreenPathingCoordinator CreateCoordinator(
            ClickRuntimeState runtimeState,
            ClickItSettings? settings = null,
            GameController? gameController = null,
            PathfindingService? pathfindingService = null,
            ClickDebugPublicationService? clickDebugPublisher = null,
            Func<Vector2, bool>? isBlightIconAt = null,
            Func<LabelOnGround, Vector2, IReadOnlyList<LabelOnGround>?, Func<Vector2, bool>?, (bool Success, Vector2 ClickPos)>? tryResolveClickPosition = null,
            Func<InteractionExecutionRequest, bool>? executeInteraction = null,
            ILabelInteractionPort? labelInteractionPort = null,
            Func<Vector2, string, bool>? pointIsInClickableArea = null,
            IOffscreenRuntimeSeam? runtimeSeam = null,
            Action<string>? debugLog = null,
            Action<string>? holdDebugTelemetryAfterSuccess = null,
            Func<IReadOnlyList<LabelOnGround>?>? getDelveLabels = null,
            bool hasPathfindingController = true)
        {
            settings ??= new ClickItSettings();
            gameController ??= ExileCoreVisibleObjectBuilder.CreateGameControllerWithWindow(new RectangleF(100f, 200f, 1280f, 720f));
            pathfindingService ??= new PathfindingService();
            clickDebugPublisher ??= ClickTestDebugPublisherFactory.Create(() => true, _ => { });
            pointIsInClickableArea ??= static (_, _) => true;
            debugLog ??= static _ => { };
            holdDebugTelemetryAfterSuccess ??= static _ => { };

            labelInteractionPort ??= ClickTestServiceFactory.CreateNoOpLabelInteractionPort();
            var labelInteraction = ClickTestServiceFactory.CreateLabelInteractionService(
                gameController: gameController,
                labelInteractionPort: labelInteractionPort,
                tryResolveClickPosition: tryResolveClickPosition,
                executeInteraction: executeInteraction ?? (static _ => false),
                isClickableInEitherSpace: pointIsInClickableArea,
                isInsideWindowInEitherSpace: static _ => true);
            var chestLootSettlement = CreateChestLootSettlementTracker(settings, clickDebugPublisher, labelInteraction);
            var movementSkills = new MovementSkillCoordinator(new MovementSkillCoordinatorDependencies(
                Settings: settings,
                GameController: gameController,
                RuntimeState: runtimeState,
                PerformanceMonitor: new PerformanceMonitor(settings),
                GetRemainingOffscreenPathNodeCount: () => 0,
                EnsureCursorInsideGameWindowForClick: static _ => true,
                PointIsInClickableArea: pointIsInClickableArea,
                DebugLog: debugLog));

            var pathfindingLabelSuppression = new PathfindingLabelSuppressionEvaluator(new PathfindingLabelSuppressionEvaluatorDependencies(settings, runtimeState));
            var stickyHandler = new OffscreenStickyTargetHandler(new OffscreenStickyTargetHandlerDependencies(
                GameController: gameController,
                ShrineService: new ShrineService(gameController, (Camera)RuntimeHelpers.GetUninitializedObject(typeof(Camera))),
                RuntimeState: runtimeState,
                LabelInteraction: labelInteraction,
                ChestLootSettlement: chestLootSettlement,
                IsClickableInEitherSpace: pointIsInClickableArea,
                PathfindingLabelSuppression: pathfindingLabelSuppression,
                LabelInteractionPort: labelInteractionPort,
                HoldDebugTelemetryAfterSuccess: holdDebugTelemetryAfterSuccess));
            var traversalTargetResolver = new OffscreenTraversalTargetResolver(new OffscreenTraversalTargetResolverDependencies(
                Settings: settings,
                GameController: gameController,
                MechanicPriorityContextProvider: new MechanicPriorityContextProvider(settings, new MechanicPrioritySnapshotService()),
                LabelInteraction: labelInteraction,
                LabelInteractionPort: labelInteractionPort,
                VisibleLabelSnapshots: new VisibleLabelSnapshotProvider(new TimeCache<List<LabelOnGround>>(() => [], 50)),
                IsClickableInEitherSpace: pointIsInClickableArea,
                PathfindingLabelSuppression: pathfindingLabelSuppression));

            return new OffscreenPathingCoordinator(new OffscreenPathingCoordinatorDependencies(
                Settings: settings,
                GameController: hasPathfindingController ? gameController : null!,
                PathfindingService: pathfindingService,
                OnscreenMechanicPathingBlocker: new OnscreenMechanicPathingBlocker(new OnscreenMechanicPathingBlockerDependencies(
                    Settings: settings,
                    AltarAutomation: ClickTestServiceFactory.CreateAltarAutomationService(settings),
                    VisibleMechanics: new StubVisibleMechanicSelectionSource(hasClickableShrine: false, hasLostShipment: false, hasSettlers: false),
                    ClickDebugPublisher: clickDebugPublisher)),
                TraversalTargetResolver: traversalTargetResolver,
                StickyTargetHandler: stickyHandler,
                MovementSkills: movementSkills,
                LabelInteraction: labelInteraction,
                DebugLog: debugLog,
                HoldDebugTelemetryAfterSuccess: holdDebugTelemetryAfterSuccess,
                ClickDebugPublisher: clickDebugPublisher,
                PointIsInClickableArea: pointIsInClickableArea,
                IsBlightBuildOrUpgradeIconAt: isBlightIconAt,
                RuntimeSeam: runtimeSeam,
                GetDelveLabels: getDelveLabels));
        }

        [TestMethod]
        [TestCategory("Regression")]
        [DataRow(false)]
        [DataRow(true)]
        public void TryWalkTowardLoot_AvoidsCrawlerAndRechecksAfterCursorSettle(bool crawlerMoves)
        {
            var settings = new ClickItSettings();
            settings.WalkTowardOffscreenLabels.Value = true;
            var crawlerEntity = EntityProbeFactory.Create(path: "Metadata/Terrain/Leagues/Delve/Objects/DelveNode", address: 0x81);
            var crawlerRect = new RectangleF(910, 870, 100, 80);
            var crawler = new LabelProbe { ItemOnGround = crawlerEntity, Label = new CrawlerProbeElement(crawlerRect) };
            var loot = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(0x84, "Metadata/MiscellaneousObjects/WorldItem");
            InteractionExecutionRequest? captured = null;
            List<string> logs = [];
            var coordinator = CreateCoordinator(new ClickRuntimeState(),
                settings: settings,
                runtimeSeam: new StubOffscreenRuntimeSeam
                {
                    Window = new RectangleF(100, 200, 1920, 1080),
                    ProjectWorldToScreen = true,
                    ProjectedPoint = new Vector2(960, 880)
                },
                getDelveLabels: () => [crawler],
                hasPathfindingController: false,
                debugLog: logs.Add,
                executeInteraction: request =>
                {
                    captured = request;
                    if (!crawlerMoves)
                        return true;

                    Vector2 point = request.ClientClickPosition!.Value;
                    crawler.Label = new CrawlerProbeElement(new RectangleF(point.X - 10, point.Y - 10, 20, 20));
                    return request.ValidateSettledHover?.Invoke(null) ?? true;
                });

            coordinator.TryWalkTowardOffscreenTarget(loot).Should().Be(!crawlerMoves, string.Join(" | ", logs));
            captured.Should().NotBeNull(string.Join(" | ", logs));
            captured!.Value.Interval.Should().Be(IntervalKind.Walk);
            captured.Value.ValidateSettledHover.Should().NotBeNull();
            if (HostGame.IsPoE2)
                captured.Value.CanDispatchClick.Should().NotBeNull("protected walking rechecks its settings at dispatch");
            else
                captured.Value.CanDispatchClick.Should().BeNull();
            LabelClickPointSearch.IsPointInsideRect(captured.Value.ClientClickPosition!.Value, crawlerRect).Should().BeFalse();
        }

        public sealed class CrawlerProbeElement(RectangleF clientRect) : Element
        {
            public new bool IsVisible => true;
            public new bool IsValid => true;

            public override RectangleF GetClientRect() => clientRect;
        }

        [TestMethod]
        public void TryWalkTowardOffscreenTarget_OffsetsWalkClickAwayFromBlightIcon()
        {
            // Spec 12: walk clicks must never land on a blight build/upgrade icon box. The raw directional walk click lands in the icon region here; the coordinator must offset it so the executed click is outside every icon box, and publish the avoidance stage.
            var settings = new ClickItSettings
            {
                WalkTowardOffscreenLabels = new ToggleNode(true)
            };
            var runtimeState = new ClickRuntimeState();
            Entity preferredTarget = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(address: 70, path: "Metadata/Monsters/BlightIconTarget");
            List<Vector2> executedClicks = [];
            List<ClickDebugSnapshot> published = [];
            List<string> logs = [];
            Func<Vector2, bool> isBlightIconAt = point => point.X < 1000f && point.Y < 500f;
            PathfindingService pathfindingService = new();
            GameController interactionController = ExileCoreVisibleObjectBuilder.CreateGameControllerWithWindow(new RectangleF(100f, 200f, 1280f, 720f));
            ClickDebugPublicationService clickDebugPublisher = ClickTestDebugPublisherFactory.Create(() => true, snapshot => published.Add(snapshot));
            Func<Vector2, string, bool> pointIsInClickableArea = static (_, _) => true;
            ILabelInteractionPort labelInteractionPort = ClickTestServiceFactory.CreateNoOpLabelInteractionPort();
            ClickLabelInteractionService labelInteraction = ClickTestServiceFactory.CreateLabelInteractionService(
                gameController: interactionController,
                labelInteractionPort: labelInteractionPort,
                executeInteraction: request =>
                {
                    executedClicks.Add(request.ClickPosition);
                    return true;
                },
                isClickableInEitherSpace: pointIsInClickableArea,
                isInsideWindowInEitherSpace: static _ => true);
            MovementSkillCoordinator movementSkills = new(new MovementSkillCoordinatorDependencies(
                Settings: settings,
                GameController: interactionController,
                RuntimeState: runtimeState,
                PerformanceMonitor: new PerformanceMonitor(settings),
                GetRemainingOffscreenPathNodeCount: () => 0,
                EnsureCursorInsideGameWindowForClick: static _ => true,
                PointIsInClickableArea: pointIsInClickableArea,
                DebugLog: logs.Add));
            OffscreenStickyTargetHandler stickyHandler = new(new OffscreenStickyTargetHandlerDependencies(
                GameController: interactionController,
                ShrineService: new ShrineService(interactionController, (Camera)RuntimeHelpers.GetUninitializedObject(typeof(Camera))),
                RuntimeState: runtimeState,
                LabelInteraction: labelInteraction,
                ChestLootSettlement: CreateChestLootSettlementTracker(settings, clickDebugPublisher, labelInteraction),
                IsClickableInEitherSpace: pointIsInClickableArea,
                PathfindingLabelSuppression: new PathfindingLabelSuppressionEvaluator(new PathfindingLabelSuppressionEvaluatorDependencies(settings, runtimeState)),
                LabelInteractionPort: labelInteractionPort,
                HoldDebugTelemetryAfterSuccess: static _ => { }));
            OffscreenPathingCoordinator coordinator = new(new OffscreenPathingCoordinatorDependencies(
                Settings: settings,
                GameController: null!,
                PathfindingService: pathfindingService,
                OnscreenMechanicPathingBlocker: new OnscreenMechanicPathingBlocker(new OnscreenMechanicPathingBlockerDependencies(
                    Settings: settings,
                    AltarAutomation: ClickTestServiceFactory.CreateAltarAutomationService(settings),
                    VisibleMechanics: new StubVisibleMechanicSelectionSource(hasClickableShrine: false, hasLostShipment: false, hasSettlers: false),
                    ClickDebugPublisher: clickDebugPublisher)),
                TraversalTargetResolver: null!,
                StickyTargetHandler: stickyHandler,
                MovementSkills: movementSkills,
                LabelInteraction: labelInteraction,
                DebugLog: logs.Add,
                HoldDebugTelemetryAfterSuccess: static _ => { },
                ClickDebugPublisher: clickDebugPublisher,
                PointIsInClickableArea: pointIsInClickableArea,
                IsBlightBuildOrUpgradeIconAt: isBlightIconAt,
                RuntimeSeam: new StubOffscreenRuntimeSeam
                {
                    Player = EntityProbeFactory.Create(address: 1, gridX: 0, gridY: 0, type: EntityType.Monster),
                    PlayerGrid = Vector2.Zero,
                    TargetGrid = new Vector2(6f, 1f),
                    Window = new RectangleF(100f, 200f, 1280f, 720f),
                    ProjectedPoint = new Vector2(980f, 480f),
                    ProjectWorldToScreen = true
                }));

            bool walked = coordinator.TryWalkTowardOffscreenTarget(preferredTarget);

            walked.Should().BeTrue($"walk should complete; logs: [{string.Join(" | ", logs)}]");
            executedClicks.Should().NotBeEmpty();
            foreach (Vector2 click in executedClicks)
                isBlightIconAt(click).Should().BeFalse("a walk click must never land on a blight build/upgrade icon");
            published.Should().Contain(snapshot => snapshot.Stage == "BlightIconAvoided");
        }

        private static ChestLootSettlementTracker CreateChestLootSettlementTracker(
            ClickItSettings settings,
            ClickDebugPublicationService clickDebugPublisher,
            ClickLabelInteractionService labelInteraction)
        {
            return new ChestLootSettlementTracker(new ChestLootSettlementTrackerDependencies(
                Settings: settings,
                State: new ChestLootSettlementState(),
                GroundLabelEntityAddresses: (GroundLabelEntityAddressProvider)RuntimeHelpers.GetUninitializedObject(typeof(GroundLabelEntityAddressProvider)),
                ClickDebugPublisher: clickDebugPublisher,
                LabelInteraction: labelInteraction));
        }

        private sealed class StubVisibleMechanicSelectionSource(bool hasClickableShrine, bool hasLostShipment, bool hasSettlers) : IVisibleMechanicQueryPort
        {
            public Entity? ResolveNextShrineCandidate()
                => null;

            public bool HasClickableShrine()
                => hasClickableShrine;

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
                lostShipmentCandidate = null;
                settlersOreCandidate = null;
            }

            public VisibleMechanicAvailabilitySnapshot GetVisibleMechanicAvailabilitySnapshot()
                => new(hasLostShipment, hasSettlers);
        }

        private sealed class StubLabelInteractionPort(string mechanicId) : ILabelInteractionPort
        {
            public SelectionDebugSummary GetSelectionDebugSummary(IReadOnlyList<LabelOnGround>? allLabels, int startIndex, int maxCount)
                => default;

            public void LogSelectionDiagnostics(IReadOnlyList<LabelOnGround>? allLabels, int startIndex, int maxCount)
            {
            }

            public string? GetMechanicIdForLabel(LabelOnGround? label)
                => mechanicId;

            public bool ShouldCorruptEssence(LabelOnGround label)
                => false;
        }

        private static Entity CreateEntityWithAddress(long address)
        {
            Entity entity = ExileCoreOpaqueFactory.CreateOpaqueEntity();
            SetMember(entity, "Address", address);
            return entity;
        }

        private static void SetMember(object instance, string memberName, object value)
        {
            Type? currentType = instance.GetType();
            while (currentType != null)
            {
                FieldInfo? backingField = currentType.GetField($"<{memberName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                    ?? currentType.GetField(memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                    ?? currentType.GetField($"_{char.ToLowerInvariant(memberName[0])}{memberName[1..]}", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (backingField != null)
                {
                    backingField.SetValue(instance, value);
                    return;
                }

                PropertyInfo? property = currentType.GetProperty(memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                MethodInfo? setMethod = property?.GetSetMethod(nonPublic: true);
                if (setMethod != null)
                {
                    setMethod.Invoke(instance, [value]);
                    return;
                }

                currentType = currentType.BaseType;
            }

            throw new InvalidOperationException($"Unable to set member '{memberName}' on {instance.GetType().FullName}.");
        }

        private static bool InvokeTryStartTraversal(OffscreenPathingCoordinator coordinator, Entity preferredTarget, out object? context)
        {
            object?[] args = [preferredTarget, null];
            MethodInfo method = typeof(OffscreenPathingCoordinator).GetMethod("TryStartTraversal", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("TryStartTraversal method was not found.");

            bool result = (bool)method.Invoke(coordinator, args)!;
            context = args[1];
            return result;
        }

        private static bool InvokeTryBuildTraversalPath(OffscreenPathingCoordinator coordinator, object context, out bool builtPath)
        {
            object?[] args = [context, null];
            MethodInfo method = typeof(OffscreenPathingCoordinator).GetMethod("TryBuildTraversalPath", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("TryBuildTraversalPath method was not found.");

            bool result = (bool)method.Invoke(coordinator, args)!;
            builtPath = (bool)args[1]!;
            return result;
        }

        private static bool InvokeTryResolveTraversalClick(
            OffscreenPathingCoordinator coordinator,
            object context,
            bool builtPath,
            out bool resolvedFromPath,
            out Vector2 targetScreen,
            out Vector2 walkClick)
        {
            object?[] args = [context, builtPath, default(RectangleF), null, null, null];
            MethodInfo method = typeof(OffscreenPathingCoordinator).GetMethod("TryResolveTraversalClick", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("TryResolveTraversalClick method was not found.");

            bool result = (bool)method.Invoke(coordinator, args)!;
            resolvedFromPath = (bool)args[3]!;
            targetScreen = (Vector2)args[4]!;
            walkClick = (Vector2)args[5]!;
            return result;
        }

        private static bool InvokeTryResolveOffscreenTargetScreenPointFromPath(OffscreenPathingCoordinator coordinator, out Vector2 targetScreen)
        {
            object?[] args = [null];
            MethodInfo method = typeof(OffscreenPathingCoordinator).GetMethod("TryResolveOffscreenTargetScreenPointFromPath", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("TryResolveOffscreenTargetScreenPointFromPath method was not found.");

            bool result = (bool)method.Invoke(coordinator, args)!;
            targetScreen = (Vector2)args[0]!;
            return result;
        }

        private static bool InvokeTryResolveOffscreenTargetScreenPoint(OffscreenPathingCoordinator coordinator, Entity target, out Vector2 targetScreen)
        {
            object?[] args = [target, null];
            MethodInfo method = typeof(OffscreenPathingCoordinator).GetMethod("TryResolveOffscreenTargetScreenPoint", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("TryResolveOffscreenTargetScreenPoint method was not found.");

            bool result = (bool)method.Invoke(coordinator, args)!;
            targetScreen = (Vector2)args[1]!;
            return result;
        }

        private static bool InvokeTryResolveOnScreenTargetScreenPoint(OffscreenPathingCoordinator coordinator, Entity target, out Vector2 targetScreen)
        {
            object?[] args = [target, null];
            MethodInfo method = typeof(OffscreenPathingCoordinator).GetMethod("TryResolveOnScreenTargetScreenPoint", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("TryResolveOnScreenTargetScreenPoint method was not found.");

            bool result = (bool)method.Invoke(coordinator, args)!;
            targetScreen = (Vector2)args[1]!;
            return result;
        }

        private static bool InvokeHandleSuccessfulTraversalMovementSkill(
            OffscreenPathingCoordinator coordinator,
            object context,
            bool builtPath,
            bool resolvedFromPath,
            Vector2 targetScreen,
            Vector2 movementSkillCastPoint,
            string movementSkillDebug)
        {
            object?[] args = [context, builtPath, resolvedFromPath, targetScreen, movementSkillCastPoint, movementSkillDebug];
            MethodInfo method = typeof(OffscreenPathingCoordinator).GetMethod("HandleSuccessfulTraversalMovementSkill", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("HandleSuccessfulTraversalMovementSkill method was not found.");

            return (bool)method.Invoke(coordinator, args)!;
        }

        private static bool InvokeHandleTraversalClickResult(
            OffscreenPathingCoordinator coordinator,
            object context,
            bool builtPath,
            bool resolvedFromPath,
            Vector2 targetScreen,
            Vector2 walkClick,
            string movementSkillDebug,
            bool clicked)
        {
            object?[] args = [context, builtPath, resolvedFromPath, targetScreen, walkClick, movementSkillDebug, clicked];
            MethodInfo method = typeof(OffscreenPathingCoordinator).GetMethod("HandleTraversalClickResult", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("HandleTraversalClickResult method was not found.");

            return (bool)method.Invoke(coordinator, args)!;
        }

        private static string ReadTraversalContextPath(object context)
            => (string?)context.GetType().GetProperty("TargetPath", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(context)
               ?? string.Empty;

        private sealed class StubOffscreenRuntimeSeam : IOffscreenRuntimeSeam
        {
            public PathMovementMode ReadMovementBindings(GameController gameController, out MovementBindings bindings)
            {
                bindings = default;
                return PathMovementMode.Click;
            }

            public Entity? Player { get; init; }

            public Vector2 PlayerGrid { get; init; }

            public bool CanResolvePlayerGrid { get; init; } = true;

            public Vector2 TargetGrid { get; init; }

            public RectangleF Window { get; init; } = new(100f, 200f, 1280f, 720f);

            public Vector2 ProjectedPoint { get; init; }

            public bool ProjectWorldToScreen { get; init; }

            public Entity? GetPlayer(GameController gameController)
                => Player;

            public bool TryGetGridPosition(Entity entity, out Vector2 gridPosition)
            {
                if (ReferenceEquals(entity, Player))
                {
                    gridPosition = PlayerGrid;
                    return CanResolvePlayerGrid;
                }

                gridPosition = TargetGrid;
                return TargetGrid != default;
            }

            public RectangleF GetWindowRectangle(GameController gameController)
                => Window;

            public bool TryProjectWorldToScreen(GameController gameController, Entity target, out Vector2 targetScreen)
            {
                targetScreen = ProjectedPoint;
                return ProjectWorldToScreen;
            }
        }

    }
}
