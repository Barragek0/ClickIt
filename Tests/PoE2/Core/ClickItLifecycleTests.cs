namespace ClickIt.Tests.Core
{
    [TestClass]
    [DoNotParallelize]
    public class ClickItLifecycleTests
    {
        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        [TestCategory("Regression")]
        public void InputOwner_WaitsForExecutingStepBeforeSwitching(bool switchToManual)
        {
            using var runner = new global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRunner(TimeProvider.System);
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            using var nextEntered = new ManualResetEventSlim();
            var state = new PluginContext();
            var settings = new ClickItSettings();
            settings.ClickOnManualUiHoverOnly.Value = true;
            settings.LazyMode.Value = false;
            IEnumerator OldWork() { entered.Set(); release.Wait(TimeSpan.FromSeconds(5)); yield return null; }
            IEnumerator NewWork() { nextEntered.Set(); yield return null; }
            var old = runner.Run(new global::ClickIt.Core.Runtime.Scheduling.PoE2Coroutine(OldWork(), state, "old"));
            var next = runner.Run(new global::ClickIt.Core.Runtime.Scheduling.PoE2Coroutine(NewWork(), state, "next", false));
            state.Runtime.ClickLabelCoroutine = switchToManual ? old : next;
            state.Runtime.ManualUiHoverCoroutine = switchToManual ? next : old;
            runner.StartBackground();
            try
            {
                entered.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
                if (switchToManual)
                    PluginInputHost.HandleHotkeyReleased(state, settings);
                else
                    PluginInputHost.HandleHotkeyPressed(state);

                nextEntered.Wait(TimeSpan.FromMilliseconds(150)).Should().BeFalse();
                release.Set();
                SpinWait.SpinUntil(() => !old.IsExecuting, TimeSpan.FromSeconds(5)).Should().BeTrue();
                if (switchToManual)
                    PluginInputHost.HandleHotkeyReleased(state, settings);
                else
                    PluginInputHost.HandleHotkeyPressed(state);
                nextEntered.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
            }
            finally { release.Set(); }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void Startup_DoesNotSchedulePoE1OnlyWork()
        {
            var plugin = new global::ClickIt.ClickIt();
            var settings = new ClickItSettings();
            var controller = (GameController)RuntimeHelpers.GetUninitializedObject(typeof(GameController));
            var errors = new ErrorHandler(settings, static (_, _) => { }, static (_, _) => { });
            plugin.OnLoad();
            try
            {
                new PluginLoopHost(plugin.State, settings, controller, errors).StartCoroutines(plugin);
                plugin.State.Runtime.DelveFlareCoroutine.Should().BeNull();
                plugin.State.Runtime.AltarCoroutine.Should().BeNull();
                plugin.State.Runtime.LinkAutomationCoroutine.Should().BeNull();
                global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner.Coroutines
                    .Should().NotContain(coroutine => coroutine.Name == PluginCoroutineNames.DelveFlare);
                global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner.Coroutines
                    .Should().NotContain(coroutine => coroutine.Name == PluginCoroutineNames.AltarScan);
                global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner.Coroutines
                    .Should().NotContain(coroutine => coroutine.Name == PluginCoroutineNames.LinkAutomation);
            }
            finally { CloseAndWait(plugin); }
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void ClickSettings_DoNotEnableDelveWhilePreservingSavedChoices()
        {
            var settings = new ClickItSettings();
            settings.ClickSulphiteVeins.Value = true;
            settings.ClickAzuriteVeins.Value = true;
            settings.ClickAzuriteOnGround.Value = true;
            settings.ClickDelveSpawners.Value = true;
            settings.ClickDelveCrawler.Value = true;
            settings.ClickDelveFossil.Value = true;
            var factory = new ClickSettingsFactory(settings, new MechanicPrioritySnapshotService(), _ => false, _ => false);

            ClickSettings snapshot = factory.Create(null);

            snapshot.ClickSulphite.Should().BeFalse();
            snapshot.ClickAzurite.Should().BeFalse();
            snapshot.ClickAzuriteOnGround.Should().BeFalse();
            snapshot.ClickDelveSpawners.Should().BeFalse();
            snapshot.ClickDelveCrawler.Should().BeFalse();
            snapshot.EnabledLeagueChestSpecificIds.Should().NotContain(MechanicIds.DelveFossil);
            settings.ClickDelveFossil.Value.Should().BeTrue();
            settings.ClickDelveCrawler.Value.Should().BeTrue();
        }

        private static void CloseAndWait(global::ClickIt.ClickIt plugin)
        {
            plugin.OnClose();
            SpinWait.SpinUntil(() =>
            {
                try { _ = global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner; return false; }
                catch (InvalidOperationException) { return true; }
            }, TimeSpan.FromSeconds(10)).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ClosingWithAnActiveCoroutine_DefersCleanupUntilTheWorkerReturns()
        {
            var plugin = new global::ClickIt.ClickIt();
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            IEnumerator Work()
            {
                entered.Set();
                release.Wait(TimeSpan.FromSeconds(10));
                yield break;
            }

            plugin.OnLoad();
            var runner = global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner;
            try
            {
                runner.Run(new global::ClickIt.Core.Runtime.Scheduling.PoE2Coroutine(Work(), plugin, "active-on-close"));
                entered.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
                plugin.OnClose();
                global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner.Should().BeSameAs(runner);
            }
            finally { release.Set(); }

            SpinWait.SpinUntil(() =>
            {
                try { _ = global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner; return false; }
                catch (InvalidOperationException) { return true; }
            }, TimeSpan.FromSeconds(10)).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void LoadingTheSameActiveInstanceAgain_DoesNotLoseItsRunner()
        {
            var plugin = new global::ClickIt.ClickIt();
            plugin.OnLoad();
            try
            {
                var runner = global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner;
                FluentActions.Invoking(plugin.OnLoad).Should().Throw<InvalidOperationException>();
                global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner.Should().BeSameAs(runner);
            }
            finally { CloseAndWait(plugin); }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ReloadDuringDeferredShutdown_StartsAfterOldWorkerAndCleanupFinish()
        {
            var oldPlugin = new global::ClickIt.ClickIt();
            var replacement = new global::ClickIt.ClickIt();
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            IEnumerator OldWork()
            {
                entered.Set();
                release.Wait(TimeSpan.FromSeconds(10));
                yield break;
            }
            int steps = 0;
            IEnumerator NewWork()
            {
                Interlocked.Increment(ref steps);
                yield break;
            }

            oldPlugin.OnLoad();
            var oldRunner = global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner;
            try
            {
                oldRunner.Run(new global::ClickIt.Core.Runtime.Scheduling.PoE2Coroutine(OldWork(), oldPlugin, "old-worker"));
                entered.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
                oldPlugin.OnClose();
                replacement.OnLoad();
                replacement.Tick();
                global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner.Should().BeSameAs(oldRunner);

                release.Set();
                SpinWait.SpinUntil(() =>
                {
                    replacement.Tick();
                    try { return !ReferenceEquals(global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner, oldRunner); }
                    catch (InvalidOperationException) { return false; }
                }, TimeSpan.FromSeconds(10)).Should().BeTrue();

                var newRunner = global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner;
                newRunner.Run(new global::ClickIt.Core.Runtime.Scheduling.PoE2Coroutine(NewWork(), replacement, "replacement-worker"));
                SpinWait.SpinUntil(() => Volatile.Read(ref steps) == 1, TimeSpan.FromSeconds(5)).Should().BeTrue();
                oldPlugin.Dispose();
                global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner.Should().BeSameAs(newRunner);
            }
            finally
            {
                release.Set();
                CloseAndWait(replacement);
                oldPlugin.OnClose();
            }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ReloadingSameInstanceDuringDeferredShutdown_PreservesPendingRunner()
        {
            var plugin = new global::ClickIt.ClickIt();
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            IEnumerator OldWork()
            {
                entered.Set();
                release.Wait(TimeSpan.FromSeconds(10));
                yield break;
            }
            int steps = 0;
            IEnumerator NewWork()
            {
                Interlocked.Increment(ref steps);
                yield break;
            }

            plugin.OnLoad();
            var oldRunner = global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner;
            try
            {
                oldRunner.Run(new global::ClickIt.Core.Runtime.Scheduling.PoE2Coroutine(OldWork(), plugin, "old-worker"));
                entered.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
                plugin.OnClose();
                plugin.OnLoad();
                plugin.Tick();
                global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner.Should().BeSameAs(oldRunner);

                release.Set();
                SpinWait.SpinUntil(() =>
                {
                    plugin.Tick();
                    try { return !ReferenceEquals(global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner, oldRunner); }
                    catch (InvalidOperationException) { return false; }
                }, TimeSpan.FromSeconds(10)).Should().BeTrue();

                var newRunner = global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner;
                newRunner.Run(new global::ClickIt.Core.Runtime.Scheduling.PoE2Coroutine(NewWork(), plugin, "replacement-worker"));
                SpinWait.SpinUntil(() => Volatile.Read(ref steps) == 1, TimeSpan.FromSeconds(5)).Should().BeTrue();
            }
            finally
            {
                release.Set();
                CloseAndWait(plugin);
            }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ClosingSameInstancePendingReload_LeavesOldCleanupInControl()
        {
            var plugin = new global::ClickIt.ClickIt();
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            IEnumerator OldWork()
            {
                entered.Set();
                release.Wait(TimeSpan.FromSeconds(10));
                yield break;
            }

            plugin.OnLoad();
            var oldRunner = global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner;
            try
            {
                oldRunner.Run(new global::ClickIt.Core.Runtime.Scheduling.PoE2Coroutine(OldWork(), plugin, "old-worker"));
                entered.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
                plugin.OnClose();
                plugin.OnLoad();
                plugin.OnClose();
                global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner.Should().BeSameAs(oldRunner);
            }
            finally { release.Set(); }

            SpinWait.SpinUntil(() =>
            {
                try { _ = global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner; return false; }
                catch (InvalidOperationException) { return true; }
            }, TimeSpan.FromSeconds(10)).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SameInstancePendingInitialise_SurvivesOldCleanupAndHandlesFailure()
        {
            var plugin = new global::ClickIt.ClickIt();
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            IEnumerator OldWork()
            {
                entered.Set();
                release.Wait(TimeSpan.FromSeconds(10));
                yield break;
            }

            plugin.OnLoad();
            var oldRunner = global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner;
            try
            {
                oldRunner.Run(new global::ClickIt.Core.Runtime.Scheduling.PoE2Coroutine(OldWork(), plugin, "old-worker"));
                entered.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
                plugin.OnClose();
                plugin.OnLoad();
                RuntimeMemberAccessor.SetRequiredMember(plugin, "_Settings", new ClickItSettings());
                plugin.Initialise().Should().BeTrue();
                release.Set();

                SpinWait.SpinUntil(() =>
                {
                    plugin.Tick();
                    try
                    {
                        _ = global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner;
                        return false;
                    }
                    catch (InvalidOperationException)
                    {
                        return (bool)RuntimeMemberAccessor.GetRequiredMemberValue(plugin, "_deferredInitialiseFailed")!;
                    }
                }, TimeSpan.FromSeconds(10)).Should().BeTrue();
                plugin.State.Runtime.IsShuttingDown.Should().BeTrue();
            }
            finally
            {
                release.Set();
                RuntimeMemberAccessor.SetRequiredMember(plugin, "_Settings", null);
                plugin.OnClose();
            }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ClosingPendingReplacement_DoesNotStopOldRunnerCleanup()
        {
            var oldPlugin = new global::ClickIt.ClickIt();
            var replacement = new global::ClickIt.ClickIt();
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            IEnumerator OldWork()
            {
                entered.Set();
                release.Wait(TimeSpan.FromSeconds(10));
                yield break;
            }

            oldPlugin.OnLoad();
            var oldRunner = global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner;
            try
            {
                oldRunner.Run(new global::ClickIt.Core.Runtime.Scheduling.PoE2Coroutine(OldWork(), oldPlugin, "old-worker"));
                entered.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
                oldPlugin.OnClose();
                replacement.OnLoad();
                RuntimeMemberAccessor.SetRequiredMember(replacement, "_Settings", new ClickItSettings());
                replacement.Initialise().Should().BeTrue();
                replacement.State.Services.PerformanceMonitor.Should().BeNull("product startup must wait for the old cleanup");
                RuntimeMemberAccessor.SetRequiredMember(replacement, "_Settings", null);
                replacement.OnClose();
                global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner.Should().BeSameAs(oldRunner);
            }
            finally
            {
                RuntimeMemberAccessor.SetRequiredMember(replacement, "_Settings", null);
                replacement.OnClose();
                release.Set();
            }

            SpinWait.SpinUntil(() =>
            {
                try { _ = global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner; return false; }
                catch (InvalidOperationException) { return true; }
            }, TimeSpan.FromSeconds(10)).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void DeferredInitialiseFailure_StopsAndUnbindsReplacementRunner()
        {
            var oldPlugin = new global::ClickIt.ClickIt();
            var replacement = new global::ClickIt.ClickIt();
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            IEnumerator OldWork()
            {
                entered.Set();
                release.Wait(TimeSpan.FromSeconds(10));
                yield break;
            }

            oldPlugin.OnLoad();
            var oldRunner = global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner;
            try
            {
                oldRunner.Run(new global::ClickIt.Core.Runtime.Scheduling.PoE2Coroutine(OldWork(), oldPlugin, "old-worker"));
                entered.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
                oldPlugin.OnClose();
                replacement.OnLoad();
                RuntimeMemberAccessor.SetRequiredMember(replacement, "_Settings", new ClickItSettings());
                replacement.Initialise().Should().BeTrue();
                release.Set();

                SpinWait.SpinUntil(() =>
                {
                    replacement.Tick();
                    return replacement.State.Runtime.IsShuttingDown;
                }, TimeSpan.FromSeconds(10)).Should().BeTrue();

                SpinWait.SpinUntil(() =>
                {
                    try { _ = global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner; return false; }
                    catch (InvalidOperationException) { return true; }
                }, TimeSpan.FromSeconds(10)).Should().BeTrue();
            }
            finally
            {
                release.Set();
                RuntimeMemberAccessor.SetRequiredMember(replacement, "_Settings", null);
                replacement.OnClose();
                oldPlugin.OnClose();
            }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void DumpAll_IncludesGameControllerAndPlayer()
        {
            var plugin = new global::ClickIt.ClickIt();
            var dump = new GameStateDumpCoordinator(new DebugClipboardServiceDependencies(plugin.State, plugin, () => null));
            string? path = null;
            plugin.OnLoad();
            try
            {
                dump.QueueDumpAll();
                SpinWait.SpinUntil(() => !dump.GetProgress().InProgress, TimeSpan.FromSeconds(10)).Should().BeTrue();

                GameStateDumpSnapshot progress = dump.GetProgress();
                progress.InProgress.Should().BeFalse();
                progress.StatusText.Should().StartWith("Dump written to ");
                int suffix = progress.StatusText.LastIndexOf(" (", StringComparison.Ordinal);
                path = progress.StatusText["Dump written to ".Length..suffix];
                string report = File.ReadAllText(path);
                report.Should().Contain("=== Player ===").And.Contain("=== GameController ===");
                report.IndexOf("=== GameController ===", StringComparison.Ordinal)
                    .Should().BeLessThan(report.IndexOf("=== Player ===", StringComparison.Ordinal));
            }
            finally
            {
                CloseAndWait(plugin);
                if (path != null && File.Exists(path))
                    File.Delete(path);
            }
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void QueuedDump_ReportsSchedulerUnavailableWithoutStayingInProgress()
        {
            var plugin = new global::ClickIt.ClickIt();
            var dump = new GameStateDumpCoordinator(new DebugClipboardServiceDependencies(plugin.State, plugin, () => null));

            dump.QueueDump(GameStateDumpTarget.Player);

            GameStateDumpSnapshot progress = dump.GetProgress();
            progress.InProgress.Should().BeFalse();
            progress.StatusText.Should().Be("Game state dump failed to start");
            progress.Errors.Should().ContainSingle(error => error.Contains("Could not schedule", StringComparison.Ordinal));
        }

        [TestMethod]
        [TestCategory("Scenario")]
        public void QueuedDump_AdvancesWithoutProductTickAndWritesItsReport()
        {
            var plugin = new global::ClickIt.ClickIt();
            var dump = new GameStateDumpCoordinator(new DebugClipboardServiceDependencies(plugin.State, plugin, () => null));
            string? dumpPath = null;
            plugin.OnLoad();
            try
            {
                dump.QueueDump(GameStateDumpTarget.Player);
                SpinWait.SpinUntil(() => !dump.GetProgress().InProgress, TimeSpan.FromSeconds(10)).Should().BeTrue();

                GameStateDumpSnapshot progress = dump.GetProgress();
                progress.InProgress.Should().BeFalse();
                progress.StatusText.Should().StartWith("Dump written to ");
                int suffix = progress.StatusText.LastIndexOf(" (", StringComparison.Ordinal);
                suffix.Should().BeGreaterThan("Dump written to ".Length);
                dumpPath = progress.StatusText["Dump written to ".Length..suffix];
                dumpPath.Should().NotBeNullOrEmpty();
                File.ReadAllText(dumpPath!).Should().Contain("=== Player ===");
            }
            finally
            {
                CloseAndWait(plugin);
                if (dumpPath != null && File.Exists(dumpPath))
                    File.Delete(dumpPath);
            }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void DisposingOldInstanceAfterReload_DoesNotStopNewInstanceCoroutines()
        {
            var oldPlugin = new global::ClickIt.ClickIt();
            oldPlugin.OnLoad();
            CloseAndWait(oldPlugin);

            var newPlugin = new global::ClickIt.ClickIt();
            int steps = 0;
            IEnumerator Work()
            {
                while (true)
                {
                    Interlocked.Increment(ref steps);
                    yield return null;
                }
            }

            newPlugin.OnLoad();
            try
            {
                var runner = global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner;
                var click = runner.Run(new global::ClickIt.Core.Runtime.Scheduling.PoE2Coroutine(Work(), newPlugin, PluginCoroutineNames.ClickLogic));
                oldPlugin.Dispose();
                SpinWait.SpinUntil(() => Volatile.Read(ref steps) > 0, TimeSpan.FromSeconds(5)).Should().BeTrue();
                int previousSteps = Volatile.Read(ref steps);
                SpinWait.SpinUntil(() => Volatile.Read(ref steps) > previousSteps, TimeSpan.FromSeconds(5)).Should().BeTrue();
                click.IsDone.Should().BeFalse();
                global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner.Should().BeSameAs(runner);
            }
            finally
            {
                CloseAndWait(newPlugin);
            }
        }

        [TestMethod]
        [TestCategory("Scenario")]
        public void InputOwner_SwitchesTheProductRunnerBetweenClickAndManualHover()
        {
            var plugin = new global::ClickIt.ClickIt();
            var settings = new ClickItSettings();
            settings.ClickOnManualUiHoverOnly.Value = true;
            settings.LazyMode.Value = false;
            int clickSteps = 0;
            int manualSteps = 0;
            IEnumerator Work(string name)
            {
                while (true)
                {
                    if (name == "click") Interlocked.Increment(ref clickSteps);
                    else Interlocked.Increment(ref manualSteps);
                    yield return null;
                }
            }

            plugin.OnLoad();
            try
            {
                var runner = global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner;
                plugin.State.Runtime.ClickLabelCoroutine = runner.Run(new global::ClickIt.Core.Runtime.Scheduling.PoE2Coroutine(Work("click"), plugin, "click-test", false));
                plugin.State.Runtime.ManualUiHoverCoroutine = runner.Run(new global::ClickIt.Core.Runtime.Scheduling.PoE2Coroutine(Work("manual"), plugin, "manual-test", false));

                PluginInputHost.HandleHotkeyPressed(plugin.State);
                SpinWait.SpinUntil(() => Volatile.Read(ref clickSteps) > 0, TimeSpan.FromSeconds(5)).Should().BeTrue();
                Volatile.Read(ref manualSteps).Should().Be(0);

                plugin.State.Runtime.WorkFinished = true;
                SpinWait.SpinUntil(() =>
                {
                    PluginInputHost.HandleHotkeyReleased(plugin.State, settings);
                    return Volatile.Read(ref manualSteps) > 0;
                }, TimeSpan.FromSeconds(5)).Should().BeTrue();

                int clicks = Volatile.Read(ref clickSteps);
                SpinWait.SpinUntil(() =>
                {
                    PluginInputHost.HandleHotkeyPressed(plugin.State);
                    return Volatile.Read(ref clickSteps) > clicks;
                }, TimeSpan.FromSeconds(5)).Should().BeTrue();

                settings.LazyMode.Value = true;
                PluginInputHost.HandleHotkeyReleased(plugin.State, settings);
                clicks = Volatile.Read(ref clickSteps);
                SpinWait.SpinUntil(() => Volatile.Read(ref clickSteps) > clicks, TimeSpan.FromSeconds(5)).Should().BeTrue();
            }
            finally
            {
                CloseAndWait(plugin);
            }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void InputOwner_DoesNotOverwriteWorkThatFinishesWhileTheCoroutineResumes()
        {
            var state = new PluginContext();
            using var scheduler = new global::ClickIt.Core.Runtime.Scheduling.PoE2PluginTaskScheduler(TimeProvider.System);
            IEnumerator Work() { yield break; }
            var coroutine = new global::ClickIt.Core.Runtime.Scheduling.PoE2Coroutine(Work(), state, "resume-race", false);
            coroutine.Attach(scheduler, () => state.Runtime.WorkFinished = true);
            state.Runtime.ClickLabelCoroutine = coroutine;
            state.Runtime.WorkFinished = true;

            PluginInputHost.HandleHotkeyPressed(state);

            state.Runtime.WorkFinished.Should().BeTrue("a completion published during resume must remain visible");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ProductRunner_AdvancesWithoutTick_AndCloseUnbindsIt()
        {
            var plugin = new global::ClickIt.ClickIt();
            int steps = 0;
            IEnumerator Work()
            {
                Interlocked.Increment(ref steps);
                yield return null;
                Interlocked.Increment(ref steps);
            }

            plugin.OnLoad();
            try
            {
                var runner = global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner;
                runner.Run(new global::ClickIt.Core.Runtime.Scheduling.PoE2Coroutine(Work(), plugin, "lifecycle-test"));
                SpinWait.SpinUntil(() => Volatile.Read(ref steps) == 2, TimeSpan.FromSeconds(5)).Should().BeTrue();
                plugin.Tick();
                plugin.State.Runtime.LastPoE2TickAtMs.Should().BeGreaterThan(0);
            }
            finally
            {
                CloseAndWait(plugin);
            }

            FluentActions.Invoking(() => _ = global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRuntime.ParallelRunner)
                .Should().Throw<InvalidOperationException>();
        }
    }
}
