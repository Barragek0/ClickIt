namespace ClickIt.Core.Lifecycle
{
    internal static class PluginLifecycleCoordinator
    {
        public static bool Initialise(ClickIt owner, ClickItSettings settings)
        {
            ArgumentNullException.ThrowIfNull(owner);
            ArgumentNullException.ThrowIfNull(settings);

            owner.State.Runtime.IsShuttingDown = false;
            PluginCompositionBootstrapper.InitializeCompositionRoot(owner.State, owner, settings);

            ErrorHandler errorHandler = owner.State.Services.ErrorHandler
                ?? throw new InvalidOperationException("ErrorHandler was not initialized by composition root.");
            GameController gameController = owner.GameController
                ?? throw new InvalidOperationException("GameController is null during coroutine manager initialization.");

            errorHandler.RegisterGlobalExceptionHandlers();

            PluginLoopHost coroutineManager = new(
                owner.State,
                settings,
                gameController,
                errorHandler);
            coroutineManager.StartCoroutines(owner);

            PluginCompositionBootstrapper.FinalizeCompositionRootForStartup(owner.State, owner, settings);
            owner.LifecycleButtonBindings.Subscribe(settings);
            return true;
        }

        public static void Shutdown(ClickIt owner, ClickItSettings runtimeSettings)
        {
            ArgumentNullException.ThrowIfNull(owner);
            ArgumentNullException.ThrowIfNull(runtimeSettings);

            owner.State.Runtime.IsShuttingDown = true;
            if (HostGame.IsPoE2)
                owner.State.Services.ClickAutomationPort?.CancelOffscreenPathingState();
            owner.LifecycleButtonBindings.Unsubscribe();

            StopTrackedCoroutines(owner.State);
            StopNamedClickItCoroutines();
#if CLICKIT_POE2
            if (owner.DeferShutdownIfWorkersRunning(() => CompleteShutdown(owner)))
                return;
#endif
            CompleteShutdown(owner);
        }

        private static void CompleteShutdown(ClickIt owner)
        {
            WaitForTrackedCoroutines(owner.State);
            WaitForNamedClickItCoroutinesShutdown();
            ClearTrackedCoroutineReferences(owner.State);

            LockManager.Instance = null;

            LabelElementSearch.ClearThreadLocalStorage();
            SkillBarBindingResolver.ClearThreadSkillBarEntriesBuffer();
            ClickAutomationPort.ClearThreadLocalStorageForCurrentThread();
            EntityEventHub.Instance.Dispose();
            owner.State.Services.InventoryInteractionPolicy?.ClearForShutdown();
            owner.State.Services.AltarService?.ClearRuntimeCaches();

            PluginCompositionBootstrapper.DisposeCompositionRoot(owner.State);

            DrainFinalizers();
        }

        private static Coroutine?[] TrackedCoroutines(PluginContext state)
            => [state.Runtime.AltarCoroutine, state.Runtime.ClickLabelCoroutine, state.Runtime.ManualUiHoverCoroutine, state.Runtime.DelveFlareCoroutine, state.Runtime.LinkAutomationCoroutine, state.Runtime.GameStateDumpCoroutine, state.Runtime.AreaBlockedUiRefreshCoroutine];

        private static void StopTrackedCoroutines(PluginContext state)
        {
            foreach (Coroutine? coroutine in TrackedCoroutines(state))
                coroutine?.Done();

            // Overlay API: the host owns the per-overlay refresh coroutines.
            state.Rendering.OverlayRenderHost?.StopAll();
        }

        private static void WaitForTrackedCoroutines(PluginContext state)
        {
            foreach (Coroutine? coroutine in TrackedCoroutines(state))
                WaitForCoroutineShutdown(coroutine);
        }

        private static void ClearTrackedCoroutineReferences(PluginContext state)
        {
            PluginRuntimeState runtime = state.Runtime;
            runtime.AltarCoroutine = null;
            runtime.ClickLabelCoroutine = null;
            runtime.ManualUiHoverCoroutine = null;
            runtime.DelveFlareCoroutine = null;
            runtime.LinkAutomationCoroutine = null;
            runtime.GameStateDumpCoroutine = null;
            runtime.AreaBlockedUiRefreshCoroutine = null;
        }

        private static void WaitForCoroutineShutdown(Coroutine? coroutine, int timeoutMs = 750)
        {
            if (coroutine == null)
                return;

            Stopwatch stopwatch = Stopwatch.StartNew();
            while (!coroutine.IsDone && stopwatch.ElapsedMilliseconds < timeoutMs)
                Thread.Sleep(10);

        }

        private static void StopNamedClickItCoroutines()
        {
            try
            {
                Coroutine[] coroutines = [.. CoroutineRuntime.ParallelRunner.Coroutines.Where(c => c != null && PluginCoroutineNames.IsTrackedName(c.Name))];

                foreach (Coroutine? coroutine in coroutines)
                    coroutine.Done();

            }
            catch
            {
                // Best effort cleanup during shutdown.
            }
        }

        private static void WaitForNamedClickItCoroutinesShutdown(int timeoutMs = 2000)
        {
            try
            {
                Stopwatch stopwatch = Stopwatch.StartNew();
                while (stopwatch.ElapsedMilliseconds < timeoutMs)
                {
                    bool anyActive = CoroutineRuntime.ParallelRunner.Coroutines
                        .Any(c => c != null
                            && PluginCoroutineNames.IsTrackedName(c.Name)
                            && !c.IsDone);

                    if (!anyActive)
                        break;

                    Thread.Sleep(10);
                }
            }
            catch
            {
                // Best effort cleanup during shutdown.
            }
        }

        private static void DrainFinalizers()
        {
            try
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                Thread.Sleep(50);
            }
            catch
            {
                // Best effort only.
            }
        }
    }
}
