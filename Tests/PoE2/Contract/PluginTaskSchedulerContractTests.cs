using ClickIt.Core.Runtime.Scheduling;

namespace ClickIt.Tests.PoE2.Contract
{
    [TestClass]
    public class PluginTaskSchedulerContractTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void CancelQueuedWorker_CleansAbandonedWorkWithoutCallingItsFactory()
        {
            using var scheduler = new PluginTaskScheduler(TimeProvider.System);
            object gate = RuntimeMemberAccessor.GetRequiredMemberValue(scheduler, "_gate")!;
            int factoryCalls = 0;
            int abandoned = 0;
            lock (gate)
            {
                IPluginTaskHandle handle = scheduler.Schedule(() =>
                {
                    factoryCalls++;
                    return Enumerable.Empty<TimeSpan>().GetEnumerator();
                }, () => Interlocked.Increment(ref abandoned));
                scheduler.AdvanceConcurrent(maximumWorkers: 1).Should().Be(1);
                handle.Cancel().Should().BeTrue();
                abandoned.Should().Be(0);
            }

            scheduler.WaitForBackgroundWorkers(TimeSpan.FromSeconds(5)).Should().BeTrue();
            factoryCalls.Should().Be(0);
            abandoned.Should().Be(1);
        }

        [TestMethod]
        public void Schedule_ZeroDelay_AdvancesOnlyOnSubsequentPumpsAndCompletes()
        {
            var time = new ManualTimeProvider();
            using var scheduler = new PoE2PluginTaskScheduler(time);
            List<int> steps = [];
            int factoryCalls = 0;
            IEnumerable<TimeSpan> Work()
            {
                steps.Add(1);
                yield return TimeSpan.Zero;
                steps.Add(2);
            }

            IPluginTaskHandle handle = scheduler.Schedule(() =>
            {
                factoryCalls++;
                return Work().GetEnumerator();
            });
            factoryCalls.Should().Be(0);
            steps.Should().BeEmpty();

            scheduler.Advance().Should().Be(1);
            factoryCalls.Should().Be(1);
            steps.Should().Equal(1);
            handle.State.Should().Be(PluginTaskState.Scheduled);

            scheduler.Advance().Should().Be(1);
            steps.Should().Equal(1, 2);
            handle.State.Should().Be(PluginTaskState.Completed);
            scheduler.Advance().Should().Be(0);
            handle.Cancel().Should().BeFalse();
        }

        [TestMethod]
        public void Delay_UsesMonotonicTimeAndDoesNotAdvanceEarly()
        {
            var time = new ManualTimeProvider();
            using var scheduler = new PoE2PluginTaskScheduler(time);
            int steps = 0;
            IEnumerable<TimeSpan> Work()
            {
                steps++;
                yield return TimeSpan.FromMilliseconds(50);
                steps++;
            }

            IPluginTaskHandle handle = scheduler.Schedule(() => Work().GetEnumerator());
            scheduler.Advance().Should().Be(1);
            time.Advance(TimeSpan.FromMilliseconds(49));
            scheduler.Advance().Should().Be(0);
            steps.Should().Be(1);
            time.Advance(TimeSpan.FromMilliseconds(1));
            scheduler.Advance().Should().Be(1);
            steps.Should().Be(2);
            handle.State.Should().Be(PluginTaskState.Completed);
        }

        [TestMethod]
        public void PauseBeforeFirstPump_DoesNotCreateEnumeratorUntilResumed()
        {
            using var scheduler = new PoE2PluginTaskScheduler(new ManualTimeProvider());
            int factoryCalls = 0;
            IPluginTaskHandle handle = scheduler.Schedule(() =>
            {
                factoryCalls++;
                return Enumerable.Empty<TimeSpan>().GetEnumerator();
            });

            handle.Pause().Should().BeTrue();
            handle.Pause().Should().BeFalse();
            handle.State.Should().Be(PluginTaskState.Paused);
            scheduler.Advance().Should().Be(0);
            factoryCalls.Should().Be(0);

            handle.Resume().Should().BeTrue();
            handle.Resume().Should().BeFalse();
            scheduler.Advance().Should().Be(1);
            factoryCalls.Should().Be(1);
            handle.State.Should().Be(PluginTaskState.Completed);
        }

        [TestMethod]
        public void PauseDuringDelay_FreezesRemainingDelayUntilResume()
        {
            var time = new ManualTimeProvider();
            using var scheduler = new PoE2PluginTaskScheduler(time);
            int steps = 0;
            IEnumerable<TimeSpan> Work()
            {
                steps++;
                yield return TimeSpan.FromMilliseconds(100);
                steps++;
            }

            IPluginTaskHandle handle = scheduler.Schedule(() => Work().GetEnumerator());
            scheduler.Advance();
            time.Advance(TimeSpan.FromMilliseconds(30));
            handle.Pause().Should().BeTrue();
            time.Advance(TimeSpan.FromSeconds(10));
            scheduler.Advance().Should().Be(0);
            handle.Resume().Should().BeTrue();
            time.Advance(TimeSpan.FromMilliseconds(69));
            scheduler.Advance().Should().Be(0);
            steps.Should().Be(1);
            time.Advance(TimeSpan.FromMilliseconds(1));
            scheduler.Advance().Should().Be(1);
            steps.Should().Be(2);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ClickHotkeyResume_DiscardsWaitFromCompletedStep()
        {
            var time = new ManualTimeProvider();
            using var scheduler = new PoE2PluginTaskScheduler(time);
            var state = new PluginContext();
            int steps = 0;
            IEnumerator Work()
            {
                steps++;
                state.Runtime.WorkFinished = true;
                yield return new PoE2WaitTime(50);
                steps++;
            }

            var coroutine = new PoE2Coroutine(Work(), state, "click-boundary", true);
            coroutine.Attach(scheduler);
            state.Runtime.ClickLabelCoroutine = coroutine;
            scheduler.Advance().Should().Be(1);
            time.Advance(TimeSpan.FromMilliseconds(5));
            PluginInputHost.HandleHotkeyReleased(state, new ClickItSettings());
            time.Advance(TimeSpan.FromSeconds(2));

            PluginInputHost.HandleHotkeyPressed(state);
            scheduler.Advance().Should().Be(1);
            steps.Should().Be(2);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ClickHotkeyResume_DiscardsCompletedWaitWhenReleaseRacedWithStepCompletion()
        {
            var time = new ManualTimeProvider();
            using var scheduler = new PoE2PluginTaskScheduler(time);
            var state = new PluginContext();
            int steps = 0;
            IEnumerator Work()
            {
                steps++;
                state.Runtime.WorkFinished = true;
                yield return new PoE2WaitTime(50);
                steps++;
            }

            var coroutine = new PoE2Coroutine(Work(), state, "click-release-race", true);
            coroutine.Attach(scheduler);
            state.Runtime.ClickLabelCoroutine = coroutine;
            state.Runtime.WorkFinished = false;
            PluginInputHost.HandleHotkeyReleased(state, new ClickItSettings());
            scheduler.Advance().Should().Be(1);
            PluginInputHost.HandleHotkeyPressed(state, freshActivation: true);
            scheduler.Advance().Should().Be(1);
            steps.Should().Be(2);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ImmediateResume_DoesNotShortenAnActiveWait()
        {
            var time = new ManualTimeProvider();
            using var scheduler = new PoE2PluginTaskScheduler(time);
            int steps = 0;
            IEnumerable<TimeSpan> Work()
            {
                steps++;
                yield return TimeSpan.FromMilliseconds(50);
                steps++;
            }

            IPluginTaskHandle handle = scheduler.Schedule(() => Work().GetEnumerator());
            scheduler.Advance().Should().Be(1);
            scheduler.ResumeImmediately(handle).Should().BeFalse();
            time.Advance(TimeSpan.FromMilliseconds(49));
            scheduler.Advance().Should().Be(0);
            time.Advance(TimeSpan.FromMilliseconds(1));
            scheduler.Advance().Should().Be(1);
            steps.Should().Be(2);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ClickHotkeyResume_PreservesAnUnfinishedStepWait()
        {
            var time = new ManualTimeProvider();
            using var scheduler = new PoE2PluginTaskScheduler(time);
            var state = new PluginContext();
            int steps = 0;
            IEnumerator Work()
            {
                steps++;
                yield return new PoE2WaitTime(50);
                steps++;
            }

            var coroutine = new PoE2Coroutine(Work(), state, "click-unfinished", true);
            coroutine.Attach(scheduler);
            state.Runtime.ClickLabelCoroutine = coroutine;
            scheduler.Advance().Should().Be(1);
            coroutine.Pause();
            state.Runtime.WorkFinished = false;

            PluginInputHost.HandleHotkeyPressed(state);
            scheduler.Advance().Should().Be(0);
            time.Advance(TimeSpan.FromMilliseconds(50));
            scheduler.Advance().Should().Be(1);
            steps.Should().Be(2);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ImmediateResume_DuringRunningStepPreservesItsNextYield()
        {
            var time = new ManualTimeProvider();
            using var scheduler = new PoE2PluginTaskScheduler(time);
            using var started = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            int steps = 0;
            IEnumerable<TimeSpan> Work()
            {
                Interlocked.Increment(ref steps);
                started.Set();
                release.Wait();
                yield return TimeSpan.FromMilliseconds(50);
                Interlocked.Increment(ref steps);
            }

            IPluginTaskHandle handle = scheduler.Schedule(() => Work().GetEnumerator());
            scheduler.AdvanceConcurrent(1).Should().Be(1);
            try
            {
                started.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
                handle.Pause().Should().BeTrue();
                scheduler.ResumeImmediately(handle).Should().BeTrue();
            }
            finally
            {
                release.Set();
            }
            scheduler.WaitForBackgroundWorkers(TimeSpan.FromSeconds(5)).Should().BeTrue();
            scheduler.Advance().Should().Be(0);
            time.Advance(TimeSpan.FromMilliseconds(50));
            scheduler.Advance().Should().Be(1);
            steps.Should().Be(2);
        }

        [TestMethod]
        public void Cancellation_BeforeStartAndDuringWait_ReleasesOnlyStartedWork()
        {
            using var scheduler = new PoE2PluginTaskScheduler(new ManualTimeProvider());
            int factoryCalls = 0;
            int released = 0;
            int steps = 0;
            IEnumerable<TimeSpan> Work()
            {
                try
                {
                    steps++;
                    yield return TimeSpan.FromDays(1);
                    steps++;
                }
                finally { released++; }
            }

            IPluginTaskHandle neverStarted = scheduler.Schedule(() =>
            {
                factoryCalls++;
                return Work().GetEnumerator();
            });
            neverStarted.Cancel().Should().BeTrue();
            neverStarted.Cancel().Should().BeFalse();
            scheduler.Advance().Should().Be(0);
            factoryCalls.Should().Be(0);

            IPluginTaskHandle waiting = scheduler.Schedule(() => Work().GetEnumerator());
            scheduler.Advance().Should().Be(1);
            waiting.Pause().Should().BeTrue();
            waiting.Cancel().Should().BeTrue();
            waiting.Resume().Should().BeFalse();
            waiting.State.Should().Be(PluginTaskState.Cancelled);
            released.Should().Be(1);
            scheduler.Advance().Should().Be(0);
            steps.Should().Be(1);
        }

        [TestMethod]
        public void FailureInTaskOrDiagnosticSink_DoesNotPreventOtherTasksFromAdvancing()
        {
            List<Exception> errors = [];
            using var scheduler = new PoE2PluginTaskScheduler(new ManualTimeProvider(), error =>
            {
                errors.Add(error);
                throw new InvalidOperationException("diagnostic sink failure");
            });
            int successful = 0;
            int released = 0;
            IEnumerable<TimeSpan> FailingWork()
            {
                try
                {
                    yield return TimeSpan.Zero;
                    throw new InvalidOperationException("task failure");
                }
                finally { released++; }
            }
            IEnumerable<TimeSpan> SuccessfulWork()
            {
                successful++;
                yield return TimeSpan.Zero;
                successful++;
            }

            IPluginTaskHandle factoryFailure = scheduler.Schedule(() => throw new ArgumentException("factory failure"));
            IPluginTaskHandle taskFailure = scheduler.Schedule(() => FailingWork().GetEnumerator());
            IPluginTaskHandle success = scheduler.Schedule(() => SuccessfulWork().GetEnumerator());

            scheduler.Advance().Should().Be(3);
            scheduler.Advance().Should().Be(2);
            factoryFailure.State.Should().Be(PluginTaskState.Faulted);
            taskFailure.State.Should().Be(PluginTaskState.Faulted);
            success.State.Should().Be(PluginTaskState.Completed);
            successful.Should().Be(2);
            released.Should().Be(1);
            errors.Select(error => error.Message).Should().Equal("factory failure", "task failure");
        }

        [TestMethod]
        public void NegativeDelay_FaultsOrdinaryTaskAndDisposesEnumerator()
        {
            List<Exception> errors = [];
            using var scheduler = new PoE2PluginTaskScheduler(new ManualTimeProvider(), errors.Add);
            int released = 0;
            IEnumerable<TimeSpan> Work()
            {
                try { yield return TimeSpan.FromMilliseconds(-1); }
                finally { released++; }
            }

            IPluginTaskHandle handle = scheduler.Schedule(() => Work().GetEnumerator());
            scheduler.Advance().Should().Be(1);
            handle.State.Should().Be(PluginTaskState.Faulted);
            released.Should().Be(1);
            errors.Should().ContainSingle().Which.Should().BeOfType<InvalidOperationException>();
            scheduler.Advance().Should().Be(0);
        }

        [TestMethod]
        public void DisposeDuringStep_CancelsRemainingWorkAndDisposesAfterStepReturns()
        {
            var scheduler = new PoE2PluginTaskScheduler(new ManualTimeProvider());
            int released = 0;
            int otherCalls = 0;
            int releaseCountDuringStep = -1;
            IEnumerable<TimeSpan> Work()
            {
                try
                {
                    scheduler.Dispose();
                    releaseCountDuringStep = released;
                    yield return TimeSpan.Zero;
                }
                finally { released++; }
            }

            IPluginTaskHandle current = scheduler.Schedule(() => Work().GetEnumerator());
            IPluginTaskHandle other = scheduler.Schedule(() =>
            {
                otherCalls++;
                return Enumerable.Empty<TimeSpan>().GetEnumerator();
            });

            scheduler.Advance().Should().Be(1);
            current.State.Should().Be(PluginTaskState.Cancelled);
            other.State.Should().Be(PluginTaskState.Cancelled);
            otherCalls.Should().Be(0);
            releaseCountDuringStep.Should().Be(0);
            released.Should().Be(1);
            scheduler.Dispose();
            scheduler.Advance().Should().Be(0);
            Action schedule = () => scheduler.Schedule(() => Enumerable.Empty<TimeSpan>().GetEnumerator());
            schedule.Should().Throw<ObjectDisposedException>();
        }

        [TestMethod]
        public void Pump_RejectsReentrantAdvancementAndDefersNewTasksUntilNextPump()
        {
            using var scheduler = new PoE2PluginTaskScheduler(new ManualTimeProvider());
            int childCalls = 0;
            int reentrantCount = -1;
            IEnumerable<TimeSpan> Work()
            {
                scheduler.Schedule(() =>
                {
                    childCalls++;
                    return Enumerable.Empty<TimeSpan>().GetEnumerator();
                });
                reentrantCount = scheduler.Advance();
                yield return TimeSpan.Zero;
            }

            scheduler.Schedule(() => Work().GetEnumerator());
            scheduler.Advance().Should().Be(1);
            reentrantCount.Should().Be(0);
            childCalls.Should().Be(0);
            scheduler.Advance().Should().Be(2);
            childCalls.Should().Be(1);
        }

        [TestMethod]
        public void BoundedPump_RotatesOrdinaryTasksEvenWhenEarlierTasksArePaused()
        {
            using var scheduler = new PoE2PluginTaskScheduler(new ManualTimeProvider(), maximumCandidatesPerPump: 2);
            List<int> completed = [];
            IEnumerable<TimeSpan> Work(int id)
            {
                completed.Add(id);
                yield break;
            }

            IPluginTaskHandle paused = scheduler.Schedule(() => Work(0).GetEnumerator());
            paused.Pause();
            for (int i = 1; i <= 5; i++)
            {
                int id = i;
                scheduler.Schedule(() => Work(id).GetEnumerator());
            }

            scheduler.Advance().Should().Be(1);
            scheduler.Advance().Should().Be(2);
            scheduler.Advance().Should().Be(2);
            completed.Should().Equal(1, 2, 3, 4, 5);
            paused.Resume();
            scheduler.Advance().Should().Be(1);
            completed.Should().Equal(1, 2, 3, 4, 5, 0);
        }

        [TestMethod]
        public void ComposedOrdinarySequence_CancellationDisposesNestedIterator()
        {
            using var scheduler = new PoE2PluginTaskScheduler(new ManualTimeProvider());
            int childReleased = 0;
            int parentReleased = 0;
            IEnumerable<TimeSpan> Child()
            {
                try { yield return TimeSpan.FromDays(1); }
                finally { childReleased++; }
            }
            IEnumerable<TimeSpan> Parent()
            {
                try
                {
                    foreach (TimeSpan delay in Child())
                        yield return delay;
                }
                finally { parentReleased++; }
            }

            IPluginTaskHandle handle = scheduler.Schedule(() => Parent().GetEnumerator());
            scheduler.Advance().Should().Be(1);
            handle.Cancel().Should().BeTrue();
            childReleased.Should().Be(1);
            parentReleased.Should().Be(1);
            scheduler.Advance().Should().Be(0);
        }

        [TestMethod]
        public void NestedTask_ExecutesChildBeforeParentAndRespectsDelay()
        {
            var time = new ManualTimeProvider();
            using var scheduler = new PoE2PluginTaskScheduler(time);
            List<string> events = [];
            IEnumerator Child()
            {
                events.Add("child");
                yield return TimeSpan.FromMilliseconds(20);
                events.Add("child end");
            }
            IEnumerator Parent()
            {
                events.Add("parent");
                yield return Child();
                events.Add("parent end");
            }
            IPluginTaskHandle handle = scheduler.ScheduleNested(Parent);
            scheduler.Advance();
            events.Should().Equal("parent", "child");
            time.Advance(TimeSpan.FromMilliseconds(19));
            scheduler.Advance();
            events.Should().HaveCount(2);
            time.Advance(TimeSpan.FromMilliseconds(1));
            scheduler.Advance();
            events.Should().Equal("parent", "child", "child end", "parent end");
            handle.State.Should().Be(PluginTaskState.Completed);
        }

        [TestMethod]
        public void NestedTask_CancelDuringChildDisposesBothInReverseOrder()
        {
            using var scheduler = new PoE2PluginTaskScheduler(new ManualTimeProvider());
            List<string> released = [];
            IEnumerator Child()
            {
                try { yield return TimeSpan.FromDays(1); }
                finally { released.Add("child"); }
            }
            IEnumerator Parent()
            {
                try { yield return Child(); }
                finally { released.Add("parent"); }
            }
            var handle = scheduler.ScheduleNested(Parent);
            scheduler.Advance();
            handle.Cancel().Should().BeTrue();
            released.Should().Equal("child", "parent");
        }

        [TestMethod]
        public void NestedTask_UnknownYieldFaultsAndReleasesParent()
        {
            List<Exception> errors = [];
            using var scheduler = new PoE2PluginTaskScheduler(new ManualTimeProvider(), errors.Add);
            bool released = false;
            IEnumerator Parent()
            {
                try { yield return new object(); }
                finally { released = true; }
            }
            var handle = scheduler.ScheduleNested(Parent);
            scheduler.Advance();
            handle.State.Should().Be(PluginTaskState.Faulted);
            released.Should().BeTrue();
            errors.Should().ContainSingle();
        }

        [TestMethod]
        public void NestedTask_RepeatedEmptyChildrenYieldToOtherTasks()
        {
            using var scheduler = new PoE2PluginTaskScheduler(new ManualTimeProvider());
            int started = 0;
            IEnumerator Empty() { yield break; }
            IEnumerator Endless()
            {
                while (true)
                {
                    started++;
                    yield return Empty();
                }
            }
            var handle = scheduler.ScheduleNested(Endless);
            bool otherRan = false;
            scheduler.Schedule(() => Other().GetEnumerator());
            IEnumerable<TimeSpan> Other() { otherRan = true; yield break; }
            scheduler.Advance();
            otherRan.Should().BeTrue();
            started.Should().BeGreaterThan(0).And.BeLessThanOrEqualTo(64);
            handle.Cancel().Should().BeTrue();
        }

        [TestMethod]
        public void ScheduleNested_CancelBeforeFirstPumpDoesNotCreateIterator()
        {
            using var scheduler = new PoE2PluginTaskScheduler(new ManualTimeProvider());
            int factories = 0;
            IEnumerator Create()
            {
                factories++;
                return Enumerable.Empty<object>().GetEnumerator();
            }

            var handle = scheduler.ScheduleNested(Create);
            handle.Cancel().Should().BeTrue();
            scheduler.Advance().Should().Be(0);
            factories.Should().Be(0);
        }

        [TestMethod]
        public void ScheduleNested_NullYieldResumesOnlyOnNextPump()
        {
            using var scheduler = new PoE2PluginTaskScheduler(new ManualTimeProvider());
            List<int> steps = [];
            IEnumerator Work()
            {
                steps.Add(1);
                yield return null;
                steps.Add(2);
            }

            var handle = scheduler.ScheduleNested(Work);
            scheduler.Advance();
            steps.Should().Equal(1);
            scheduler.Advance();
            steps.Should().Equal(1, 2);
            handle.State.Should().Be(PluginTaskState.Completed);
        }

        [TestMethod]
        public void ScheduleNested_PluginWaitPreservesMillisecondsAndCanBeCancelled()
        {
            var time = new ManualTimeProvider();
            using var scheduler = new PoE2PluginTaskScheduler(time);
            int completed = 0;
            int released = 0;
            IEnumerator Work()
            {
                try
                {
                    yield return new PoE2WaitTime(70);
                    completed++;
                }
                finally { released++; }
            }

            var first = scheduler.ScheduleNested(Work);
            scheduler.Advance();
            time.Advance(TimeSpan.FromMilliseconds(69));
            scheduler.Advance().Should().Be(0);
            completed.Should().Be(0);
            time.Advance(TimeSpan.FromMilliseconds(1));
            scheduler.Advance();
            completed.Should().Be(1);
            first.State.Should().Be(PluginTaskState.Completed);
            var second = scheduler.ScheduleNested(Work);
            scheduler.Advance();
            second.Cancel().Should().BeTrue();
            released.Should().Be(2);
            completed.Should().Be(1);
        }

        [TestMethod]
        public void PluginWait_ZeroDefersAndNegativeIsRejected()
        {
            using var scheduler = new PoE2PluginTaskScheduler(new ManualTimeProvider());
            int steps = 0;
            IEnumerator Work()
            {
                steps++;
                yield return new PoE2WaitTime(0);
                steps++;
            }
            scheduler.ScheduleNested(Work);
            scheduler.Advance();
            steps.Should().Be(1);
            scheduler.Advance();
            steps.Should().Be(2);
            Action invalid = () => _ = new PoE2WaitTime(-1);
            invalid.Should().Throw<ArgumentOutOfRangeException>();
        }

        [TestMethod]
        public void NamedTask_LookupIncludesPausedAndRejectsDuplicateUntilFinished()
        {
            using var scheduler = new PoE2PluginTaskScheduler(new ManualTimeProvider());
            IEnumerator Work() { yield return null; }
            var first = scheduler.ScheduleNamed("ordinary", Work);
            scheduler.FindActive("ordinary").Should().BeSameAs(first);
            first.Pause().Should().BeTrue();
            scheduler.FindActive("ordinary").Should().BeSameAs(first);
            Action duplicate = () => scheduler.ScheduleNamed("ordinary", Work);
            duplicate.Should().Throw<InvalidOperationException>();
            first.Resume().Should().BeTrue();
            scheduler.Advance();
            scheduler.Advance();
            scheduler.FindActive("ordinary").Should().BeNull();
            scheduler.ScheduleNamed("ordinary", Work).Should().NotBeSameAs(first);
        }

        [TestMethod]
        public void NamedTask_CancellationAndDisposalReleaseNamesAndIterators()
        {
            var scheduler = new PoE2PluginTaskScheduler(new ManualTimeProvider());
            int released = 0;
            IEnumerator Work()
            {
                try { yield return TimeSpan.FromDays(1); }
                finally { released++; }
            }
            var first = scheduler.ScheduleNamed("task", Work);
            scheduler.Advance();
            first.Cancel().Should().BeTrue();
            scheduler.FindActive("task").Should().BeNull();
            scheduler.ScheduleNamed("task", Work);
            scheduler.Advance();
            scheduler.Dispose();
            scheduler.Dispose();
            released.Should().Be(2);
            scheduler.FindActive("task").Should().BeNull();
            Action later = () => scheduler.ScheduleNamed("task", Work);
            later.Should().Throw<ObjectDisposedException>();
        }

        [TestMethod]
        public void NamedTask_BoundedNamesReclaimCompletedEntries()
        {
            using var scheduler = new PoE2PluginTaskScheduler(new ManualTimeProvider());
            IEnumerator Wait() { yield return TimeSpan.FromDays(1); }
            for (int i = 0; i < 64; i++)
                scheduler.ScheduleNamed("task-" + i, Wait);
            Action overflow = () => scheduler.ScheduleNamed("overflow", Wait);
            overflow.Should().Throw<InvalidOperationException>();
            scheduler.FindActive("task-0")!.Cancel().Should().BeTrue();
            scheduler.ScheduleNamed("replacement", Wait).Should().NotBeNull();
        }

        [TestMethod]
        public void CancelNamed_ReentrantReplacementIsNotRemoved()
        {
            using var scheduler = new PoE2PluginTaskScheduler(new ManualTimeProvider());
            IPluginTaskHandle? replacement = null;
            IEnumerator Wait() { yield return TimeSpan.FromDays(1); }
            IEnumerator Original()
            {
                try { yield return TimeSpan.FromDays(1); }
                finally { replacement = scheduler.ScheduleNamed("same", Wait); }
            }

            scheduler.ScheduleNamed("same", Original);
            scheduler.Advance();
            scheduler.CancelNamed("same").Should().BeTrue();
            replacement.Should().NotBeNull();
            scheduler.FindActive("same").Should().BeSameAs(replacement);
            scheduler.CancelNamed("same").Should().BeTrue();
            scheduler.CancelNamed("same").Should().BeFalse();
        }

        [TestMethod]
        public void CancelNamed_DoesNotCancelUnrelatedNamedTask()
        {
            using var scheduler = new PoE2PluginTaskScheduler(new ManualTimeProvider());
            IEnumerator Wait() { yield return TimeSpan.FromDays(1); }
            var first = scheduler.ScheduleNamed("first", Wait);
            var second = scheduler.ScheduleNamed("second", Wait);
            scheduler.CancelNamed("first").Should().BeTrue();
            first.State.Should().Be(PluginTaskState.Cancelled);
            scheduler.FindActive("second").Should().BeSameAs(second);
        }

        [TestMethod]
        public void ConcurrentPumpAndCancel_AllowOnlyInFlightStepToFinishThenDispose()
        {
            using var scheduler = new PoE2PluginTaskScheduler(new ManualTimeProvider());
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            int released = 0;
            int steps = 0;
            IEnumerable<TimeSpan> Work()
            {
                try
                {
                    steps++;
                    entered.Set();
                    if (!release.Wait(TimeSpan.FromSeconds(5)))
                        throw new TimeoutException("Synthetic callback was not released.");
                    yield return TimeSpan.Zero;
                    steps++;
                }
                finally { released++; }
            }

            IPluginTaskHandle handle = scheduler.Schedule(() => Work().GetEnumerator());
            Task<int> pump = Task.Run(scheduler.Advance);
            try
            {
                entered.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
                scheduler.Advance().Should().Be(0);
                handle.Cancel().Should().BeTrue();
                handle.State.Should().Be(PluginTaskState.Cancelled);
                released.Should().Be(0);
            }
            finally
            {
                release.Set();
                pump.Wait(TimeSpan.FromSeconds(5));
            }

            pump.IsCompletedSuccessfully.Should().BeTrue();
            pump.Result.Should().Be(1);
            released.Should().Be(1);
            scheduler.Advance().Should().Be(0);
            steps.Should().Be(1);
        }

        [TestMethod]
        public void DisposalFailure_IsReportedAndDoesNotBlockOtherOrdinaryWork()
        {
            List<Exception> errors = [];
            using var scheduler = new PoE2PluginTaskScheduler(new ManualTimeProvider(), errors.Add);
            IPluginTaskHandle failing = scheduler.Schedule(() => new ThrowingDisposeEnumerator());
            scheduler.Advance().Should().Be(1);
            failing.Cancel().Should().BeTrue();
            errors.Should().ContainSingle().Which.Message.Should().Be("dispose failure");
            var successful = scheduler.Schedule(() => Enumerable.Empty<TimeSpan>().GetEnumerator());
            scheduler.Advance().Should().Be(1);
            successful.State.Should().Be(PluginTaskState.Completed);
        }

        [TestMethod]
        public void Completion_DisposesEnumeratorExactlyOnce()
        {
            var scheduler = new PoE2PluginTaskScheduler(new ManualTimeProvider());
            int disposals = 0;
            IPluginTaskHandle handle = scheduler.Schedule(() => new EmptyDisposableEnumerator(() => disposals++));
            scheduler.Advance().Should().Be(1);
            handle.State.Should().Be(PluginTaskState.Completed);
            disposals.Should().Be(1);

            handle.Cancel().Should().BeFalse();
            scheduler.Dispose();
            scheduler.Dispose();
            disposals.Should().Be(1);
        }

        private sealed class EmptyDisposableEnumerator(Action onDispose) : IEnumerator<TimeSpan>
        {
            public TimeSpan Current => TimeSpan.Zero;
            object IEnumerator.Current => Current;
            public bool MoveNext() => false;
            public void Reset() => throw new NotSupportedException();
            public void Dispose() => onDispose();
        }

        private sealed class ThrowingDisposeEnumerator : IEnumerator<TimeSpan>
        {
            public TimeSpan Current => TimeSpan.FromDays(1);
            object IEnumerator.Current => Current;
            public bool MoveNext() => true;
            public void Reset() => throw new NotSupportedException();
            public void Dispose() => throw new InvalidOperationException("dispose failure");
        }

        private sealed class ManualTimeProvider : TimeProvider
        {
            private long _timestamp;

            public override long TimestampFrequency => TimeSpan.TicksPerSecond;
            public override long GetTimestamp() => _timestamp;
            public void Advance(TimeSpan elapsed) => _timestamp += elapsed.Ticks;
        }
    }
}
