namespace ClickIt.Tests.Core.Bootstrap
{
    [TestClass]
    public class PluginCompositionBootstrapperTests
    {
        [DataTestMethod]
        [DataRow(false, false)]
        [DataRow(true, false)]
        [DataRow(false, true)]
        [TestCategory("Regression")]
        public void ReleasedClickInputContinuesChestWatchExceptInLazyMode(bool toggle, bool lazy)
        {
            var settings = new ClickItSettings();
            settings.Enable.Value = true;
            settings.LazyMode.Value = lazy;
            settings.ClickHotkeyToggleMode.Value = toggle;
            settings.PauseAfterOpeningBasicChests.Value = true;
            ClickAutomationPort port = CreateClickAutomationPort(settings, CreateCoreDomainServices(settings));
            var chest = ReadPrivateField<ChestLootSettlementState>(port, "_chestLootSettlementState");
            chest.IsWatcherActive = true;
            chest.WatchAreaRevision = EntityEventHub.Instance.AreaRevision;
            chest.InitialDelayUntilTimestampMs = Environment.TickCount64 + 10000;
            chest.LastNewItemTimestampMs = chest.InitialDelayUntilTimestampMs;
            chest.PollIntervalMs = 100;
            chest.QuietWindowMs = 300;
            var context = new PluginContext();
            context.Services.ClickAutomationPort = port;

            PluginInputHost.HandleHotkeyReleased(context, settings);
            chest.IsWatcherActive.Should().Be(!lazy);
            if (!lazy)
            {
                chest.InitialDelayUntilTimestampMs = Environment.TickCount64 - 1000;
                chest.LastNewItemTimestampMs = chest.InitialDelayUntilTimestampMs;
                PluginInputHost.HandleHotkeyReleased(context, settings);
                chest.UnreadableSampleSinceTimestampMs.Should().BeGreaterThan(0, "the opaque host cannot provide live labels");
                settings.PauseAfterOpeningBasicChests.Value = false;
                PluginInputHost.HandleHotkeyReleased(context, settings);
                chest.IsWatcherActive.Should().BeFalse();
            }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SimulacrumObserver_ReadsLabelsInPoE2()
        {
            if (!HostGame.IsPoE2)
                return;

            var settings = new ClickItSettings();
            settings.ClickSimulacrum.Value = true;
            settings.WaitForSimulacrumDropsToSettle.Value = true;
            int labelReads = 0;
            CoreDomainServices core = CreateCoreDomainServices(settings) with
            {
                CachedLabels = new TimeCache<List<LabelOnGround>>(() => { labelReads++; return []; }, 50)
            };
            ClickAutomationPort port = CreateClickAutomationPort(settings, core);

            port.ObserveEncounterProgress();

            labelReads.Should().Be(1);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PluginAssembly_ContainsEmbeddedZLinqAssembly()
        {
            using Stream? resource = typeof(PluginCompositionBootstrapper).Assembly.GetManifestResourceStream("ClickIt.Dependencies.ZLinq.dll");
            resource.Should().NotBeNull();
            resource!.ReadByte().Should().Be((int)'M');
            resource.ReadByte().Should().Be((int)'Z');
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void EmbeddedDependencyLoader_LoadsZLinqIntoRequestedContext()
        {
            var context = new AssemblyLoadContext("ClickIt embedded ZLinq test", isCollectible: true);
            try
            {
                MethodInfo resolve = typeof(EmbeddedDependencyLoader)
                    .GetMethod("Resolve", BindingFlags.Static | BindingFlags.NonPublic)!;
                resolve.Invoke(null, [context, new AssemblyName("unrelated")]).Should().BeNull();

                var loaded = (Assembly)resolve.Invoke(null, [context, new AssemblyName("ZLinq")])!;
                loaded.GetName().Name.Should().Be("ZLinq");
                AssemblyLoadContext.GetLoadContext(loaded).Should().BeSameAs(context);
                loaded.GetType("ZLinq.ValueEnumerable").Should().NotBeNull();
            }
            finally
            {
                context.Unload();
            }
        }

        [TestMethod]
        [TestCategory("Regression")]
        [DoNotParallelize]
        public void EmbeddedDependencyLoader_OverlappingLifecyclesReleaseResolverAfterLastClose()
        {
            Type loader = typeof(EmbeddedDependencyLoader);
            FieldInfo registered = loader.GetField("_registered", BindingFlags.NonPublic | BindingFlags.Static)!;
            EmbeddedDependencyLoader.Acquire();
            EmbeddedDependencyLoader.Acquire();
            try
            {
                registered.GetValue(null).Should().Be(true);
                EmbeddedDependencyLoader.Release();
                registered.GetValue(null).Should().Be(true, "the next lifecycle may start before the previous one finishes");
                EmbeddedDependencyLoader.Release();
                registered.GetValue(null).Should().Be(false);
            }
            finally
            {
                EmbeddedDependencyLoader.Initialize();
            }
        }

        [TestMethod]
        public void DisposeCompositionRoot_ClearsProviders_DebugTelemetry_AndPublishedSlots()
        {
            var settings = new ClickItSettings();
            var context = new PluginContext();
            GameController gameController = ExileCoreOpaqueFactory.CreateOpaqueGameController();
            bool registryDisposed = false;
            context.FreezeDebugTelemetrySnapshot("composition-hold", 1000);
            context.SetGameControllerProvider(() => gameController);
            context.SetSettingsProvider(() => settings);
            context.ServiceRegistry.Register(() => registryDisposed = true);
            context.Services.PerformanceMonitor = new PerformanceMonitor(settings);
            context.Services.AreaService = new AreaService();
            context.Services.LabelFilterPort = CreateOpaque<LabelFilterPort>();
            context.Services.ClickAutomationPort = CreateOpaque<ClickAutomationPort>();
            context.Services.ErrorHandler = new ErrorHandler(settings, static (_, _) => { }, static (_, _) => { });
            context.Services.PathfindingService = CreateOpaque<PathfindingService>();
            context.Services.AlertService = CreateOpaque<AlertService>();
            context.Rendering.DeferredDrawQueue = new DeferredDrawQueue();
            context.Rendering.IsRendering = true;

            context.TryGetDebugTelemetryFreezeState(out _, out _).Should().BeTrue();

            PluginCompositionBootstrapper.DisposeCompositionRoot(context);

            registryDisposed.Should().BeTrue();
            context.Services.PerformanceMonitor.Should().BeNull();
            context.Services.AreaService.Should().BeNull();
            context.Services.LabelFilterPort.Should().BeNull();
            context.Services.ClickAutomationPort.Should().BeNull();
            context.Services.ErrorHandler.Should().BeNull();
            context.Services.PathfindingService.Should().BeNull();
            context.Services.AlertService.Should().BeNull();
            context.Rendering.DeferredDrawQueue.Should().BeNull();
            context.Rendering.IsRendering.Should().BeFalse();
            context.GetDebugTelemetrySnapshot().Status.GameControllerAvailable.Should().BeFalse();
            context.TryGetDebugTelemetryFreezeState(out long remainingMs, out string reason).Should().BeFalse();
            remainingMs.Should().Be(0);
            reason.Should().BeEmpty();
        }

        [TestMethod]
        public void InitializeCompositionRoot_WhenGameControllerMissing_ResetsWarmStateBeforeThrowing()
        {
            var plugin = new ClickIt();
            var settings = new ClickItSettings();
            var context = new PluginContext();
            bool disposed = false;

            context.ServiceRegistry.Register(() => disposed = true);
            context.Runtime.IsShuttingDown = true;
            context.FreezeDebugTelemetrySnapshot("startup-hold", 1000);

            Action act = () => PluginCompositionBootstrapper.InitializeCompositionRoot(context, plugin, settings);

            act.Should().Throw<InvalidOperationException>()
                .WithMessage("*GameController is null during plugin initialization.*");
            context.Runtime.IsShuttingDown.Should().BeFalse();
            context.TryGetDebugTelemetryFreezeState(out long remainingMs, out string reason).Should().BeFalse();
            remainingMs.Should().Be(0);
            reason.Should().BeEmpty();

            PluginCompositionBootstrapper.DisposeCompositionRoot(context);

            disposed.Should().BeFalse();
        }

        [TestMethod]
        public void FinalizeCompositionRootForStartup_NormalizesWeights_ReloadsAlertSound_AndStartsTimers()
        {
            var plugin = new ClickIt();
            var settings = new ClickItSettings();
            var context = new PluginContext();
            var performanceMonitor = new PerformanceMonitor(settings);
            string divineKey = ClickItSettings.BuildCompositeKey(
                ClickItSettings.AltarTypeMinion,
                "#% chance to drop an additional Divine Orb");
            string configDir = Path.Combine(Path.GetTempPath(), "clickit_bootstrap_" + Guid.NewGuid().ToString("N"));
            string alertPath = Path.Combine(configDir, "alert.wav");

            Directory.CreateDirectory(configDir);

            try
            {
                File.WriteAllText(alertPath, "empty");
                settings.ModAlerts.Remove(divineKey);
                context.Services.PerformanceMonitor = performanceMonitor;
                context.Services.AlertService = new AlertService(
                    () => settings,
                    () => settings,
                    () => configDir,
                    () => null,
                    static (_, _) => { },
                    static (_, _) => { });

                PluginCompositionBootstrapper.FinalizeCompositionRootForStartup(context, plugin, settings);
                Thread.Sleep(10);

                settings.ModAlerts.Should().ContainKey(divineKey);
                settings.ModAlerts[divineKey].Should().BeTrue();
                context.Services.AlertService!.CurrentAlertSoundPath.Should().Be(HostGame.IsPoE2 ? null : alertPath);
                context.Runtime.LastRenderTimer.IsRunning.Should().BeTrue();
                context.Runtime.LastTickTimer.IsRunning.Should().BeTrue();
                context.Runtime.Timer.IsRunning.Should().BeTrue();
                context.Runtime.SecondTimer.IsRunning.Should().BeTrue();
                performanceMonitor.ShouldTriggerMainTimerAction(0).Should().BeTrue();
            }
            finally
            {
                try
                {
                    Directory.Delete(configDir, true);
                }
                catch
                {
                }
            }
        }

        [TestMethod]
        public void FinalizeCompositionRootForStartup_StartsTimers_WhenAlertServiceAndPerformanceMonitorAreMissing()
        {
            var plugin = new ClickIt();
            var settings = new ClickItSettings();
            var context = new PluginContext();

            PluginCompositionBootstrapper.FinalizeCompositionRootForStartup(context, plugin, settings);

            context.Runtime.LastRenderTimer.IsRunning.Should().BeTrue();
            context.Runtime.LastTickTimer.IsRunning.Should().BeTrue();
            context.Runtime.Timer.IsRunning.Should().BeTrue();
            context.Runtime.SecondTimer.IsRunning.Should().BeTrue();
        }

        [TestMethod]
        public void PublishCompositionState_PublishesServicesAndBindsBothSettings()
        {
            var settings = new ClickItSettings();
            var effectiveSettings = new ClickItSettings();
            var context = new PluginContext();
            CoreDomainServices core = CreateCoreDomainServices(settings);
            RenderingDomainServices rendering = CreateRenderingDomainServices();
            ClickAutomationPort clickAutomationPort = CreateClickAutomationPort(settings, core);
            AlertService alertService = CreateAlertService(effectiveSettings);
            SettingsDomainServices settingsDomain = new(alertService, effectiveSettings);
            int runtimeOpenHandlersBefore = GetHandlerCount(settings.OpenConfigDirectory);
            int runtimeReloadHandlersBefore = GetHandlerCount(settings.ReloadAlertSound);
            int effectiveOpenHandlersBefore = GetHandlerCount(effectiveSettings.OpenConfigDirectory);
            int effectiveReloadHandlersBefore = GetHandlerCount(effectiveSettings.ReloadAlertSound);

            MethodInfo publish = typeof(PluginCompositionBootstrapper).GetMethod("PublishCompositionState", BindingFlags.NonPublic | BindingFlags.Static)!;
            publish.Invoke(null, [context, settings, core, rendering, clickAutomationPort, settingsDomain]);

            context.Services.PerformanceMonitor.Should().BeSameAs(core.PerformanceMonitor);
            context.Services.ErrorHandler.Should().BeSameAs(core.ErrorHandler);
            context.Services.AreaService.Should().BeSameAs(core.AreaService);
            context.Services.CachedLabels.Should().BeSameAs(core.CachedLabels);
            context.Services.AltarService.Should().BeSameAs(core.AltarService);
            context.Services.LabelFilterPort.Should().BeSameAs(core.LabelFilterPort);
            context.Services.LabelDebugService.Should().BeSameAs(core.LabelDebugService);
            context.Services.LazyModeBlockerService.Should().BeSameAs(core.LazyModeBlockerService);
            context.Services.InventoryProbeService.Should().BeSameAs(core.InventoryProbeService);
            context.Services.InventoryInteractionPolicy.Should().BeSameAs(core.InventoryInteractionPolicy);
            context.Services.ClickAutomationPort.Should().BeSameAs(clickAutomationPort);
            context.Services.ClickAutomationSupport.Should().BeSameAs(clickAutomationPort.ClickAutomationSupport);
            context.Services.ShrineService.Should().BeSameAs(core.ShrineService);
            context.Services.InputHandler.Should().BeSameAs(core.InputHandler);
            context.Services.PathfindingService.Should().BeSameAs(core.PathfindingService);
            context.Services.AlertService.Should().BeSameAs(alertService);
            context.Services.WeightCalculator.Should().BeSameAs(core.WeightCalculator);
            if (HostGame.IsPoE2)
            {
                clickAutomationPort.TryProgressBlightBuilding.Should().BeNull();
                clickAutomationPort.IsBlightMenuRegionClickable.Should().BeNull();
                clickAutomationPort.GetBlightPathfindTarget.Should().BeNull();
                clickAutomationPort.IsBlightEncounterActive.Should().BeNull();
            }
            else
            {
                clickAutomationPort.TryProgressBlightBuilding.Should().NotBeNull();
                clickAutomationPort.IsBlightMenuRegionClickable.Should().NotBeNull();
                clickAutomationPort.GetBlightPathfindTarget.Should().NotBeNull();
                clickAutomationPort.IsBlightEncounterActive.Should().NotBeNull();
            }
            context.Rendering.OverlayRenderHost.Should().BeSameAs(rendering.OverlayRenderHost);
            context.Rendering.DelveRevealOverlay.Should().BeSameAs(rendering.DelveRevealOverlay);
            context.Rendering.DeferredDrawQueue.Should().BeSameAs(core.DeferredDrawQueue);

            GetHandlerCount(settings.OpenConfigDirectory).Should().Be(runtimeOpenHandlersBefore + 1);
            GetHandlerCount(settings.ReloadAlertSound).Should().Be(runtimeReloadHandlersBefore + 1);
            GetHandlerCount(effectiveSettings.OpenConfigDirectory).Should().Be(effectiveOpenHandlersBefore + 1);
            GetHandlerCount(effectiveSettings.ReloadAlertSound).Should().Be(effectiveReloadHandlersBefore + 1);

            context.ServiceRegistry.DisposeAll();

            GetHandlerCount(settings.OpenConfigDirectory).Should().Be(runtimeOpenHandlersBefore);
            GetHandlerCount(settings.ReloadAlertSound).Should().Be(runtimeReloadHandlersBefore);
            GetHandlerCount(effectiveSettings.OpenConfigDirectory).Should().Be(effectiveOpenHandlersBefore);
            GetHandlerCount(effectiveSettings.ReloadAlertSound).Should().Be(effectiveReloadHandlersBefore);
        }

        [TestMethod]
        public void RegisterCompositionShutdownActions_DisposalStopsTimers_AndShutsDownRuntimeServices()
        {
            var settings = new ClickItSettings();
            var context = new PluginContext();
            var performanceMonitor = new PerformanceMonitor(settings);
            var errorHandler = new ErrorHandler(settings, static (_, _) => { }, static (_, _) => { });

            context.Services.PerformanceMonitor = performanceMonitor;
            context.Services.ErrorHandler = errorHandler;
            performanceMonitor.Start();
            performanceMonitor.StartHotkeyReleaseTimer();
            errorHandler.RegisterGlobalExceptionHandlers();
            PluginRuntimeTimerCoordinator.StartAll(
                context.Runtime.LastRenderTimer,
                context.Runtime.LastTickTimer,
                context.Runtime.Timer,
                context.Runtime.SecondTimer);

            InvokeRegisterCompositionShutdownActions(context);
            context.ServiceRegistry.DisposeAll();

            context.Runtime.LastRenderTimer.IsRunning.Should().BeFalse();
            context.Runtime.LastTickTimer.IsRunning.Should().BeFalse();
            context.Runtime.Timer.IsRunning.Should().BeFalse();
            context.Runtime.SecondTimer.IsRunning.Should().BeFalse();
            ReadPrivateStopwatch(performanceMonitor, "_mainTimer").IsRunning.Should().BeFalse();
            ReadPrivateStopwatch(performanceMonitor, "_secondTimer").IsRunning.Should().BeFalse();
            ReadPrivateStopwatch(performanceMonitor, "_lastHotkeyReleaseTimer").IsRunning.Should().BeFalse();
            ReadPrivateField<bool>(errorHandler, "_globalHandlersRegistered").Should().BeFalse();
        }

        private static void InvokeRegisterCompositionShutdownActions(PluginContext context)
        {
            MethodInfo method = typeof(PluginCompositionBootstrapper).GetMethod("RegisterCompositionShutdownActions", BindingFlags.NonPublic | BindingFlags.Static)!;
            method.Invoke(null, [context]);
        }

        private static AlertService CreateAlertService(ClickItSettings settings)
        {
            return new AlertService(
                () => settings,
                () => settings,
                () => Path.GetTempPath(),
                () => null,
                static (_, _) => { },
                static (_, _) => { });
        }

        private static int GetHandlerCount(ButtonNode buttonNode)
            => buttonNode.OnPressed?.GetInvocationList().Length ?? 0;

        private static Stopwatch ReadPrivateStopwatch(object instance, string fieldName)
            => ReadPrivateField<Stopwatch>(instance, fieldName);

        private static T ReadPrivateField<T>(object instance, string fieldName)
            => (T)(instance.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(instance)
                ?? throw new InvalidOperationException($"Field '{fieldName}' was null."));

        private static CoreDomainServices CreateCoreDomainServices(ClickItSettings settings)
        {
            var performanceMonitor = new PerformanceMonitor(settings);
            var errorHandler = new ErrorHandler(settings, static (_, _) => { }, static (_, _) => { });

            return new CoreDomainServices(
                PerformanceMonitor: performanceMonitor,
                ErrorHandler: errorHandler,
                AreaService: new AreaService(),
                LabelReadModelService: CreateOpaque<LabelReadModelService>(),
                CachedLabels: new TimeCache<List<LabelOnGround>>(() => [], 50),
                AltarService: CreateOpaque<AltarService>(),
                LabelFilterPort: CreateOpaque<LabelFilterPort>(),
                LabelDebugService: CreateOpaque<LabelDebugService>(),
                LazyModeBlockerService: CreateOpaque<LazyModeBlockerService>(),
                InventoryProbeService: CreateOpaque<InventoryProbeService>(),
                InventoryInteractionPolicy: CreateOpaque<InventoryInteractionPolicy>(),
                ShrineService: CreateOpaque<ShrineService>(),
                InputHandler: new InputHandler(settings),
                PathfindingService: CreateOpaque<PathfindingService>(),
                WeightCalculator: CreateOpaque<WeightCalculator>(),
                BlightService: new BlightService(settings),
                DeferredDrawQueue: new DeferredDrawQueue());
        }

        private static RenderingDomainServices CreateRenderingDomainServices()
        {
            return new RenderingDomainServices(
                AltarChoiceEvaluator: CreateOpaque<AltarChoiceEvaluator>(),
                ImGuiDebugOverlay: CreateOpaque<ImGuiDebugOverlay>(),
                UiRegionRectangleOverlay: CreateOpaque<UiRegionRectangleOverlay>(),
                OverlayRenderHost: new OverlayRenderHost(),
                InventoryFullWarningOverlay: new InventoryFullWarningOverlay(null, null),
                DelveRevealOverlay: new DelveRevealOverlay(() => string.Empty));
        }

        private static ClickAutomationPort CreateClickAutomationPort(ClickItSettings settings, CoreDomainServices core)
        {
            return new ClickAutomationPort(new ClickAutomationPortDependencies(
                settings,
                ExileCoreOpaqueFactory.CreateOpaqueGameController(),
                core.ErrorHandler,
                core.AltarService,
                new WeightCalculator(settings),
                CreateOpaque<AltarChoiceEvaluator>(),
                static (_, _) => true,
                static (_, _) => true,
                core.InputHandler,
                ClickTestServiceFactory.CreateNoOpLabelInteractionPort(),
                ClickTestServiceFactory.CreateNoOpLabelSelectionService(),
                CreateOpaque<ShrineService>(),
                CreateOpaque<PathfindingService>(),
                static () => false,
                core.CachedLabels,
                core.PerformanceMonitor,
                FreezeDebugTelemetrySnapshot: null));
        }

        private static T CreateOpaque<T>() where T : class
            => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
    }
}
