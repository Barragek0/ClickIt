using ClickIt.Platforms.PoE2;

namespace ClickIt.Tests.Platforms.Contract
{
    [TestClass]
    [DoNotParallelize]
    public class PoE2CoroutineRunnerTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void BackgroundRunner_ExecutesIndependentCoroutinesConcurrentlyWithoutReenteringOne()
        {
            using var runner = new PoE2CoroutineRunner(TimeProvider.System);
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            using var otherFinished = new ManualResetEventSlim();
            int calls = 0;
            int workerThread = 0;
            int callerThread = Environment.CurrentManagedThreadId;
            IEnumerator Blocked()
            {
                Interlocked.Increment(ref calls);
                workerThread = Environment.CurrentManagedThreadId;
                entered.Set();
                release.Wait(TimeSpan.FromSeconds(10));
                yield return null;
            }
            IEnumerator Other()
            {
                otherFinished.Set();
                yield break;
            }

            runner.StartBackground();
            try
            {
                runner.Run(new PoE2Coroutine(Blocked(), this, "blocked"));
                entered.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
                runner.Run(new PoE2Coroutine(Other(), this, "other"));
                otherFinished.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
                Volatile.Read(ref calls).Should().Be(1);
                workerThread.Should().NotBe(callerThread);
            }
            finally { release.Set(); }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void BackgroundRunner_RespectsInitialPauseAndResume()
        {
            using var runner = new PoE2CoroutineRunner(TimeProvider.System);
            using var ran = new ManualResetEventSlim();
            IEnumerator Work()
            {
                ran.Set();
                yield break;
            }

            var coroutine = runner.Run(new PoE2Coroutine(Work(), this, "paused", false));
            runner.StartBackground();
            ran.Wait(TimeSpan.FromMilliseconds(100)).Should().BeFalse();
            coroutine.Resume();
            ran.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PriorityChanges_OrderReadyTasksOnSubsequentPumps()
        {
            using var runner = new PoE2CoroutineRunner(TimeProvider.System);
            List<string> steps = [];
            IEnumerator Work(string name)
            {
                while (true)
                {
                    steps.Add(name);
                    yield return null;
                }
            }

            var normal = runner.Run(new PoE2Coroutine(Work("normal"), this, "normal"));
            var high = runner.Run(new PoE2Coroutine(Work("high"), this, "high"));
            high.Priority = PoE2CoroutinePriority.High;
            runner.Advance();
            runner.Advance();
            steps.Should().Equal("high", "normal", "high", "normal");

            steps.Clear();
            high.Priority = PoE2CoroutinePriority.Normal;
            normal.Priority = PoE2CoroutinePriority.High;
            runner.Advance();
            steps.Should().Equal("normal", "high");
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void Priority_DoesNotStarveNormalWorkWhenPumpBudgetIsLimited()
        {
            using var scheduler = new PoE2PluginTaskScheduler(TimeProvider.System, maximumCandidatesPerPump: 1);
            List<string> steps = [];
            IEnumerator<TimeSpan> Work(string name)
            {
                while (true)
                {
                    steps.Add(name);
                    yield return TimeSpan.Zero;
                }
            }

            scheduler.Schedule(() => Work("normal"));
            var high = scheduler.Schedule(() => Work("high"));
            scheduler.SetHighPriority(high, true);
            scheduler.Advance();
            scheduler.Advance();
            scheduler.Advance();
            steps.Should().Equal("high", "normal", "high");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PausedClickAndManualTasks_CanSwitchOwnershipWithoutRunningTogether()
        {
            using var runner = new PoE2CoroutineRunner(TimeProvider.System);
            List<string> steps = [];
            IEnumerator Work(string name)
            {
                while (true)
                {
                    steps.Add(name);
                    yield return null;
                }
            }

            var click = runner.Run(new PoE2Coroutine(Work("click"), this, "click", false));
            var manual = runner.Run(new PoE2Coroutine(Work("manual"), this, "manual", false));
            runner.Advance().Should().Be(0);
            click.Resume();
            runner.Advance().Should().Be(1);
            click.Pause();
            manual.Resume();
            runner.Advance().Should().Be(1);
            steps.Should().Equal("click", "manual");
            runner.Coroutines.Should().BeEquivalentTo([click, manual]);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void NestedWork_CompletesBeforeParentAndTheNameCanBeReused()
        {
            using var runner = new PoE2CoroutineRunner(TimeProvider.System);
            List<string> steps = [];
            IEnumerator Child()
            {
                steps.Add("child");
                yield return null;
                steps.Add("child end");
            }
            IEnumerator Parent()
            {
                steps.Add("parent");
                yield return Child();
                steps.Add("parent end");
            }

            var first = runner.Run(new PoE2Coroutine(Parent(), this, "dump"));
            runner.Advance().Should().Be(1);
            steps.Should().Equal("parent", "child");
            runner.Advance().Should().Be(1);
            steps.Should().Equal("parent", "child", "child end", "parent end");
            first.IsDone.Should().BeTrue();
            var second = runner.Run(new PoE2Coroutine(Parent(), this, "dump"));
            runner.Coroutines.Should().ContainSingle().Which.Should().BeSameAs(second);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void NestedStepThatPausesItsOwnCoroutine_DoesNotRepeatUntilResumed()
        {
            using var runner = new PoE2CoroutineRunner(TimeProvider.System);
            PoE2Coroutine? task = null;
            int scans = 0;
            IEnumerator Scan()
            {
                scans++;
                task!.Pause();
                yield break;
            }
            IEnumerator Loop()
            {
                while (true)
                    yield return Scan();
            }

            task = runner.Run(new PoE2Coroutine(Loop(), this, "altar"));
            runner.Advance().Should().Be(1);
            scans.Should().Be(1);
            runner.Advance().Should().Be(0);
            scans.Should().Be(1);
            task.Resume();
            runner.Advance().Should().Be(1);
            scans.Should().Be(2);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void Shutdown_DisposesActiveIteratorAndPreventsFurtherPumps()
        {
            var runner = new PoE2CoroutineRunner(TimeProvider.System);
            int disposed = 0;
            IEnumerator Work()
            {
                try { while (true) yield return null; }
                finally { disposed++; }
            }

            var task = runner.Run(new PoE2Coroutine(Work(), this, "overlay"));
            runner.Advance().Should().Be(1);
            runner.Dispose();
            runner.Dispose();
            task.IsDone.Should().BeTrue();
            disposed.Should().Be(1);
            runner.Advance().Should().Be(0);
            FluentActions.Invoking(() => runner.Run(new PoE2Coroutine(Work(), this, "later")))
                .Should().Throw<ObjectDisposedException>();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void LifecycleBinding_OnlyClearsTheBoundRunner()
        {
            using var first = new PoE2CoroutineRunner(TimeProvider.System);
            using var second = new PoE2CoroutineRunner(TimeProvider.System);
            PoE2CoroutineRuntime.Bind(first);
            try
            {
                FluentActions.Invoking(() => PoE2CoroutineRuntime.Bind(second)).Should().Throw<InvalidOperationException>();
                PoE2CoroutineRuntime.Unbind(second);
                PoE2CoroutineRuntime.ParallelRunner.Should().BeSameAs(first);
            }
            finally { PoE2CoroutineRuntime.Unbind(first); }
            FluentActions.Invoking(() => _ = PoE2CoroutineRuntime.ParallelRunner).Should().Throw<InvalidOperationException>();
        }
    }
}
