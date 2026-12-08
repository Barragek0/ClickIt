namespace ClickIt.Tests.Core
{
    [TestClass]
    [DoNotParallelize]
    public class ClickItLifecycleTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void Startup_DoesNotScheduleDelveFlareWork()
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
                global::ClickIt.Platforms.PoE2.PoE2CoroutineRuntime.ParallelRunner.Coroutines
                    .Should().NotContain(coroutine => coroutine.Name == PluginCoroutineNames.DelveFlare);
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
                try { _ = global::ClickIt.Platforms.PoE2.PoE2CoroutineRuntime.ParallelRunner; return false; }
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
            var runner = global::ClickIt.Platforms.PoE2.PoE2CoroutineRuntime.ParallelRunner;
            try
            {
                runner.Run(new global::ClickIt.Platforms.PoE2.PoE2Coroutine(Work(), plugin, "active-on-close"));
                entered.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
                plugin.OnClose();
                global::ClickIt.Platforms.PoE2.PoE2CoroutineRuntime.ParallelRunner.Should().BeSameAs(runner);
            }
            finally { release.Set(); }

            SpinWait.SpinUntil(() =>
            {
                try { _ = global::ClickIt.Platforms.PoE2.PoE2CoroutineRuntime.ParallelRunner; return false; }
                catch (InvalidOperationException) { return true; }
            }, TimeSpan.FromSeconds(10)).Should().BeTrue();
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
                var runner = global::ClickIt.Platforms.PoE2.PoE2CoroutineRuntime.ParallelRunner;
                var click = runner.Run(new global::ClickIt.Platforms.PoE2.PoE2Coroutine(Work(), newPlugin, PluginCoroutineNames.ClickLogic));
                oldPlugin.Dispose();
                SpinWait.SpinUntil(() => Volatile.Read(ref steps) > 0, TimeSpan.FromSeconds(5)).Should().BeTrue();
                int previousSteps = Volatile.Read(ref steps);
                SpinWait.SpinUntil(() => Volatile.Read(ref steps) > previousSteps, TimeSpan.FromSeconds(5)).Should().BeTrue();
                click.IsDone.Should().BeFalse();
                global::ClickIt.Platforms.PoE2.PoE2CoroutineRuntime.ParallelRunner.Should().BeSameAs(runner);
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
                var runner = global::ClickIt.Platforms.PoE2.PoE2CoroutineRuntime.ParallelRunner;
                plugin.State.Runtime.ClickLabelCoroutine = runner.Run(new global::ClickIt.Platforms.PoE2.PoE2Coroutine(Work("click"), plugin, "click-test", false));
                plugin.State.Runtime.ManualUiHoverCoroutine = runner.Run(new global::ClickIt.Platforms.PoE2.PoE2Coroutine(Work("manual"), plugin, "manual-test", false));

                PluginInputHost.HandleHotkeyPressed(plugin.State);
                SpinWait.SpinUntil(() => Volatile.Read(ref clickSteps) > 0, TimeSpan.FromSeconds(5)).Should().BeTrue();
                Volatile.Read(ref manualSteps).Should().Be(0);

                plugin.State.Runtime.WorkFinished = true;
                PluginInputHost.HandleHotkeyReleased(plugin.State, settings);
                SpinWait.SpinUntil(() => Volatile.Read(ref manualSteps) > 0, TimeSpan.FromSeconds(5)).Should().BeTrue();

                PluginInputHost.HandleHotkeyPressed(plugin.State);
                int clicks = Volatile.Read(ref clickSteps);
                SpinWait.SpinUntil(() => Volatile.Read(ref clickSteps) > clicks, TimeSpan.FromSeconds(5)).Should().BeTrue();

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
                var runner = global::ClickIt.Platforms.PoE2.PoE2CoroutineRuntime.ParallelRunner;
                runner.Run(new global::ClickIt.Platforms.PoE2.PoE2Coroutine(Work(), plugin, "lifecycle-test"));
                SpinWait.SpinUntil(() => Volatile.Read(ref steps) == 2, TimeSpan.FromSeconds(5)).Should().BeTrue();
                plugin.Tick();
                plugin.State.Runtime.LastPoE2TickAtMs.Should().BeGreaterThan(0);
            }
            finally
            {
                CloseAndWait(plugin);
            }

            FluentActions.Invoking(() => _ = global::ClickIt.Platforms.PoE2.PoE2CoroutineRuntime.ParallelRunner)
                .Should().Throw<InvalidOperationException>();
        }
    }
}
