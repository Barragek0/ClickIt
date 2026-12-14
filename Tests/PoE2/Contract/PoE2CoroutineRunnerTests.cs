using ClickIt.Core.Runtime.Scheduling;

namespace ClickIt.Tests.Shared.Contract
{
    [TestClass]
    [DoNotParallelize]
    public class PoE2CoroutineRunnerTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void BackgroundRunner_PreservesTimedNestedCoroutineAndDelay()
        {
            using var runner = new PoE2CoroutineRunner(TimeProvider.System);
            using var completed = new ManualResetEventSlim();
            var timer = new CoroutineStepTimer();
            var order = new List<int>();
            IEnumerator Child()
            {
                order.Add(1);
                yield return new WaitTime(100);
                order.Add(2);
            }
            IEnumerator Work()
            {
                yield return timer.Measure(Child());
                order.Add(3);
                completed.Set();
            }

            runner.StartBackground();
            runner.Run(new PoE2Coroutine(Work(), this, "timed-nested"));
            completed.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
            order.Should().Equal(1, 2, 3);
            timer.ElapsedMs.Should().BeLessThan(80, "the scheduled wait is not iterator execution");
        }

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
        public void BackgroundDispatcher_WaitsForRegistrationGateBeforeStartingWork()
        {
            using var runner = new PoE2CoroutineRunner(TimeProvider.System);
            using var ran = new ManualResetEventSlim();
            object gate = RuntimeMemberAccessor.GetRequiredMemberValue(runner, "_gate")!;
            IEnumerator Work()
            {
                ran.Set();
                yield break;
            }

            lock (gate)
            {
                runner.Run(new PoE2Coroutine(Work(), this, "registration-gate"));
                runner.StartBackground();
                ran.Wait(TimeSpan.FromMilliseconds(500)).Should().BeFalse();
            }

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

        [DataTestMethod]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(2)]
        [TestCategory("Regression")]
        public void UnstartedCoroutine_DisposesItsOwnedIteratorOnce(int mode)
        {
            using var runner = new PoE2CoroutineRunner(TimeProvider.System);
            var work = new TrackingIterator();
            var coroutine = new PoE2Coroutine(work, this, "unstarted", false);
            if (mode != 0)
                runner.Run(coroutine);

            if (mode == 2)
                runner.Dispose();
            else
                coroutine.Done().Should().BeTrue();

            work.MoveNextCalls.Should().Be(0);
            work.DisposeCalls.Should().Be(1);
            runner.Dispose();
            work.DisposeCalls.Should().Be(1);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void CancelWhileIteratorIsExecuting_DefersCleanupUntilTheStepReturns()
        {
            using var runner = new PoE2CoroutineRunner(TimeProvider.System);
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            var work = new BlockingIterator(entered, release);
            PoE2Coroutine coroutine = runner.Run(new PoE2Coroutine(work, this, "executing"));
            Thread worker = new(() => runner.Advance());
            worker.Start();
            try
            {
                entered.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
                coroutine.Done().Should().BeTrue();
                work.DisposeCalls.Should().Be(0);
            }
            finally
            {
                release.Set();
                worker.Join();
            }

            work.DisposeCalls.Should().Be(1);
            coroutine.IsDone.Should().BeTrue();
        }

        private sealed class TrackingIterator : IEnumerator, IDisposable
        {
            internal int MoveNextCalls { get; private set; }
            internal int DisposeCalls { get; private set; }
            public object Current => null!;
            public bool MoveNext() { MoveNextCalls++; return false; }
            public void Reset() => throw new NotSupportedException();
            public void Dispose() => DisposeCalls++;
        }

        private sealed class BlockingIterator(ManualResetEventSlim entered, ManualResetEventSlim release) : IEnumerator, IDisposable
        {
            internal int DisposeCalls { get; private set; }
            public object Current => null!;
            public bool MoveNext()
            {
                entered.Set();
                release.Wait(TimeSpan.FromSeconds(5));
                return true;
            }
            public void Reset() => throw new NotSupportedException();
            public void Dispose() => DisposeCalls++;
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        [TestCategory("Regression")]
        public void Dispose_ReleasesDispatcherWaitHandle_WithOrWithoutBackgroundLoop(bool startBackground)
        {
            var runner = new PoE2CoroutineRunner(TimeProvider.System);
            var wake = (AutoResetEvent)RuntimeMemberAccessor.GetRequiredMemberValue(runner, "_wake")!;
            if (startBackground)
                runner.StartBackground();

            runner.Dispose();
            runner.Dispose();

            FluentActions.Invoking(() => wake.WaitOne(0)).Should().Throw<ObjectDisposedException>();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void CoroutineThreadContext_FollowsTheIteratorAcrossWorkers_WithoutLeakingIntoEitherWorker()
        {
            using var runner = new PoE2CoroutineRunner(TimeProvider.System);
            int observedSection = -1;
            long observedSleepTicks = -1;
            IEnumerator Work()
            {
                using (new DlrReadScope(ProcessingSection.Click))
                {
                    ClickPipelineTiming.CurrentSleepTicks = 1234;
                    yield return null;
                    observedSection = DynamicAccess.CurrentDlrSection;
                    observedSleepTicks = ClickPipelineTiming.CurrentSleepTicks;
                }
            }

            runner.Run(new PoE2Coroutine(Work(), this, "context"));
            int firstAfter = -1, secondAfter = -1;
            long firstSleepAfter = -1, secondSleepAfter = -1;
            Thread first = new(() =>
            {
                DynamicAccess.CurrentDlrSection = 1;
                ClickPipelineTiming.CurrentSleepTicks = 11;
                runner.Advance();
                firstAfter = DynamicAccess.CurrentDlrSection;
                firstSleepAfter = ClickPipelineTiming.CurrentSleepTicks;
            });
            Thread second = new(() =>
            {
                DynamicAccess.CurrentDlrSection = 2;
                ClickPipelineTiming.CurrentSleepTicks = 22;
                runner.Advance();
                secondAfter = DynamicAccess.CurrentDlrSection;
                secondSleepAfter = ClickPipelineTiming.CurrentSleepTicks;
            });
            first.Start();
            first.Join();
            second.Start();
            second.Join();

            observedSection.Should().Be((int)ProcessingSection.Click);
            observedSleepTicks.Should().Be(1234);
            firstAfter.Should().Be(1);
            firstSleepAfter.Should().Be(11);
            secondAfter.Should().Be(2);
            secondSleepAfter.Should().Be(22);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void Cancel_RestoresCoroutineContextForIteratorCleanup_WithoutChangingCallerContext()
        {
            using var runner = new PoE2CoroutineRunner(TimeProvider.System);
            int cleanupSection = -1;
            long cleanupSleep = -1;
            IEnumerator Work()
            {
                using (new DlrReadScope(ProcessingSection.Click))
                {
                    ClickPipelineTiming.CurrentSleepTicks = 1234;
                    try { yield return null; }
                    finally
                    {
                        cleanupSection = DynamicAccess.CurrentDlrSection;
                        cleanupSleep = ClickPipelineTiming.CurrentSleepTicks;
                    }
                }
            }

            PoE2Coroutine coroutine = runner.Run(new PoE2Coroutine(Work(), this, "cancel-context"));
            runner.Advance();
            int previousSection = DynamicAccess.CurrentDlrSection;
            long previousSleep = ClickPipelineTiming.CurrentSleepTicks;
            try
            {
                DynamicAccess.CurrentDlrSection = 2;
                ClickPipelineTiming.CurrentSleepTicks = 22;
                coroutine.Done().Should().BeTrue();
                DynamicAccess.CurrentDlrSection.Should().Be(2);
                ClickPipelineTiming.CurrentSleepTicks.Should().Be(22);
            }
            finally
            {
                DynamicAccess.CurrentDlrSection = previousSection;
                ClickPipelineTiming.CurrentSleepTicks = previousSleep;
            }

            cleanupSection.Should().Be((int)ProcessingSection.Click);
            cleanupSleep.Should().Be(1234);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void LifecycleBinding_OnlyClearsTheBoundRunner()
        {
            using var first = new PoE2CoroutineRunner(TimeProvider.System);
            using var second = new PoE2CoroutineRunner(TimeProvider.System);
            PoE2CoroutineRuntime.TryBindAfterShutdown(first).Should().BeTrue();
            try
            {
                FluentActions.Invoking(() => PoE2CoroutineRuntime.TryBindAfterShutdown(second)).Should().Throw<InvalidOperationException>();
                PoE2CoroutineRuntime.Unbind(second);
                PoE2CoroutineRuntime.ParallelRunner.Should().BeSameAs(first);
            }
            finally { PoE2CoroutineRuntime.Unbind(first); }
            FluentActions.Invoking(() => _ = PoE2CoroutineRuntime.ParallelRunner).Should().Throw<InvalidOperationException>();
        }
    }
}
