namespace ClickIt.Tests.Behavior.Click
{
    public partial class ClickPipelineExecutionScenarioTests
    {
        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(true, 1)]
        [DataRow(false, 0)]
        public void ScheduledItemDispatch_UsesCurrentSettingsAfterSuspension(bool enabledAtDispatch, int expectedInteractions)
        {
            var config = BaseConfig();
            var harness = new ClickPipelineScenarioFactory.ScenarioHarness(config);
            LabelOnGround item = WorldItem(10f, 0x21, new RectangleF(500f, 300f, 160f, 40f));
            var labels = new List<LabelOnGround> { item };
            harness.CurrentLabels = labels;

            IEnumerator Dispatch()
            {
                var selected = harness.ScanEngine.ResolveNextLabelCandidate(labels);
                selected.Label.Should().BeSameAs(item);
                yield return null;
                harness.ExecutionEngine.Execute(
                    harness.CreateContext(true, labels),
                    harness.CreateCandidates(selected.Label, selected.MechanicId),
                    GroundItemsDecision());
            }

            using var runner = new global::ClickIt.Core.Runtime.Scheduling.PoE2CoroutineRunner(TimeProvider.System);
            var task = runner.Run(new global::ClickIt.Core.Runtime.Scheduling.PoE2Coroutine(Dispatch(), this, "item dispatch"));
            runner.Advance();
            harness.InteractionsExecuted.Should().Be(0);
            config.ClickItems = enabledAtDispatch;
            runner.Advance();

            task.IsDone.Should().BeTrue();
            harness.InteractionsExecuted.Should().Be(expectedInteractions);
        }
    }
}
