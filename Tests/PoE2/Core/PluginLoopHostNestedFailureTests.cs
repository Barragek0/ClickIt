using ClickIt.Core.Runtime.Scheduling;

namespace ClickIt.Tests.Core.Runtime
{
    [TestClass]
    public class PluginLoopHostNestedFailureTests
    {
        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        [TestCategory("Regression")]
        public void StepFactoryOrDisposeFailure_RetriesTheLoop(bool failDuringDispose)
        {
            var settings = new ClickItSettings();
            var errors = new ErrorHandler(settings, (_, _) => { }, (_, _) => { });
            var controller = (GameController)RuntimeHelpers.GetUninitializedObject(typeof(GameController));
            var host = new PluginLoopHost(new PluginContext(), settings, controller, errors);
            var clock = new ManualClock();
            using var runner = new PoE2CoroutineRunner(clock);
            int attempts = 0;
            int successfulSteps = 0;

            IEnumerator Healthy()
            {
                successfulSteps++;
                yield return null;
            }

            IEnumerator CreateStep()
            {
                if (++attempts == 1)
                {
                    if (failDuringDispose)
                        return new ThrowingDisposeIterator();
                    throw new InvalidOperationException("factory failure");
                }
                return Healthy();
            }

            MethodInfo guarded = typeof(PluginLoopHost).GetMethod("Guarded", BindingFlags.Instance | BindingFlags.NonPublic)!;
            IEnumerator Loop()
            {
                while (true)
                    yield return (IEnumerator)guarded.Invoke(host, [new Func<IEnumerator>(CreateStep), "ClickLabel"])!;
            }

            var task = runner.Run(new PoE2Coroutine(Loop(), host, "click"));
            runner.Advance();
            task.IsDone.Should().BeFalse();
            errors.RecentErrors.Should().ContainSingle(message => message.Contains("failure", StringComparison.Ordinal));
            clock.Advance(TimeSpan.FromMilliseconds(500));
            runner.Advance();
            attempts.Should().Be(2);
            successfulSteps.Should().Be(1);
            task.IsDone.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void NestedClickStepFailure_UnwindsAndRetriesWithoutTerminatingTheLoop()
        {
            var settings = new ClickItSettings();
            var errors = new ErrorHandler(settings, (_, _) => { }, (_, _) => { });
            var controller = (GameController)RuntimeHelpers.GetUninitializedObject(typeof(GameController));
            var host = new PluginLoopHost(new PluginContext(), settings, controller, errors);
            var clock = new ManualClock();
            using var runner = new PoE2CoroutineRunner(clock);
            int attempts = 0;
            int parentCompletions = 0;
            int disposed = 0;

            IEnumerator Child()
            {
                try
                {
                    if (++attempts == 1)
                        throw new InvalidOperationException("nested failure");
                    yield return null;
                }
                finally { disposed++; }
            }

            IEnumerator Step()
            {
                yield return Child();
                parentCompletions++;
            }

            MethodInfo guarded = typeof(PluginLoopHost).GetMethod("Guarded", BindingFlags.Instance | BindingFlags.NonPublic)!;
            IEnumerator Loop()
            {
                while (true)
                    yield return (IEnumerator)guarded.Invoke(host, [new Func<IEnumerator>(Step), "ClickLabel"])!;
            }

            var task = runner.Run(new PoE2Coroutine(Loop(), host, "click"));
            runner.Advance();
            attempts.Should().Be(1);
            disposed.Should().Be(1);
            parentCompletions.Should().Be(0);
            task.IsDone.Should().BeFalse();
            errors.RecentErrors.Should().ContainSingle(message => message.Contains("nested failure", StringComparison.Ordinal));

            clock.Advance(TimeSpan.FromMilliseconds(499));
            runner.Advance().Should().Be(0);
            clock.Advance(TimeSpan.FromMilliseconds(1));
            runner.Advance();
            attempts.Should().Be(2);
            runner.Advance();
            parentCompletions.Should().Be(1);
            task.IsDone.Should().BeFalse();
        }

        private sealed class ManualClock : TimeProvider
        {
            private long _ticks;
            public override long TimestampFrequency => TimeSpan.TicksPerSecond;
            public override long GetTimestamp() => _ticks;
            internal void Advance(TimeSpan duration) => _ticks += duration.Ticks;
        }

        private sealed class ThrowingDisposeIterator : IEnumerator, IDisposable
        {
            public object Current => null!;
            public bool MoveNext() => false;
            public void Reset() => throw new NotSupportedException();
            public void Dispose() => throw new InvalidOperationException("dispose failure");
        }
    }
}
