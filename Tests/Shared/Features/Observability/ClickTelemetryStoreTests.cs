namespace ClickIt.Tests.Features.Observability
{
    [TestClass]
    public class ClickTelemetryStoreTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void CraftingTrailIncludesTimestampsAndPreservesRepeatedActions()
        {
            var store = new ClickTelemetryStore(new ClickItSettings());
            store.PublishCraftingLog("[Strongbox] Waiting");
            store.PublishCraftingLog("[Strongbox] Waiting");

            store.GetCraftingTrail().Should().HaveCount(2);
            store.GetCraftingTrail()[0].Should().MatchRegex(@"^00001 \[\d+ ms\] \[Strongbox\] Waiting$");
            store.GetCraftingTrail()[1].Should().MatchRegex(@"^00002 \[\d+ ms\] \[Strongbox\] Waiting$");
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void CraftingTrailRemainsBoundedWhenActionsRepeat()
        {
            var store = new ClickTelemetryStore(new ClickItSettings());
            for (int i = 0; i < 121; i++) store.PublishCraftingLog("[Strongbox] Waiting");
            var trail = store.GetCraftingTrail();
            trail.Should().HaveCount(120);
            trail[0].Should().StartWith("00002 ");
            trail[^1].Should().StartWith("00121 ");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void MechanicTrailsRemainSeparateAndSurviveGeneralLogEviction()
        {
            var store = new ClickTelemetryStore(new ClickItSettings());
            store.PublishRuntimeLog("[Ritual] Waiting for the offer");
            store.PublishRuntimeLog("[ExpeditionPlacement] No safe aim");
            store.PublishRuntimeLog("[ExpeditionDetonation] Approaching");
            for (int i = 0; i < 100; i++) store.PublishRuntimeLog($"Unrelated {i}");

            store.GetRitualTrail().Should().ContainSingle().Which.Should().Contain("Waiting for the offer");
            store.GetExpeditionTrail().Should().HaveCount(2).And.Contain(line => line.Contains("No safe aim"))
                .And.Contain(line => line.Contains("Approaching"));
            store.GetLatestRuntimeDebugLogTrail().Should().NotContain(line => line.Contains("Waiting for the offer"));
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void RitualDecisionsKeepRepeatedActionsInOrderAfterPollingFillsTheRecentTrail()
        {
            var store = new ClickTelemetryStore(new ClickItSettings());
            store.PublishRuntimeLog("[Ritual decision] First shop stock");
            store.PublishRuntimeLog("[Ritual decision] Select offer 1");
            store.PublishRuntimeLog("[Ritual decision] Select offer 1");
            for (int i = 0; i < 200; i++) store.PublishRuntimeLog($"[Ritual] Poll {i}");
            store.PublishRuntimeLog("[Ritual decision] Offer Tribute confirmed");

            store.GetRitualDecisions().Select(line => line[line.IndexOf("[Ritual decision]", StringComparison.Ordinal)..])
                .Should().Equal("[Ritual decision] First shop stock", "[Ritual decision] Select offer 1",
                    "[Ritual decision] Select offer 1", "[Ritual decision] Offer Tribute confirmed");
            store.GetRitualTrail().Should().HaveCount(80);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void RitualDecisionHistoryKeepsAThousandOrderedReadsAndRemainsBounded()
        {
            var store = new ClickTelemetryStore(new ClickItSettings());
            for (int i = 0; i < 1100; i++) store.PublishRuntimeLog($"[Ritual decision] Stock read {i}");

            var trail = store.GetRitualDecisions();
            trail.Should().HaveCount(1024);
            trail[0].Should().EndWith("Stock read 76");
            trail[^1].Should().EndWith("Stock read 1099");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ClickTrail_FullActivationStillPreservesDispatchAndStart()
        {
            var store = new ClickTelemetryStore(new ClickItSettings());
            long start = Stopwatch.GetTimestamp();
            store.PublishClickSnapshot(ClickDebugSnapshot.Empty with { Stage = "ClickInputActive", MonotonicTimestamp = start });
            for (int i = 0; i < 100; i++)
                store.PublishClickSnapshot(ClickDebugSnapshot.Empty with { Stage = "Scan", Notes = i.ToString(), MonotonicTimestamp = start });
            store.PublishClickSnapshot(ClickDebugSnapshot.Empty with { Stage = "InputSent", MonotonicTimestamp = start + Stopwatch.Frequency });

            var trail = store.GetLatestClickDebugTrail();
            trail.Should().Contain(entry => entry.Contains("+0.000 ms ClickInputActive"));
            trail.Should().Contain(entry => entry.Contains("+1000.000 ms InputSent"));
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ClickTrail_IncludesMonotonicTimestampAndLatestDuplicate()
        {
            var store = new ClickTelemetryStore(new ClickItSettings());
            store.PublishClickSnapshot(ClickDebugSnapshot.Empty with { HasData = true, Stage = "ClickInputActive", Notes = "observed", TimestampMs = 100 });
            store.PublishClickSnapshot(ClickDebugSnapshot.Empty with { HasData = true, Stage = "ClickInputActive", Notes = "observed", TimestampMs = 150 });
            store.GetLatestClickDebugTrail().Should().Contain(entry => entry.Contains("[150 ms]") && entry.Contains("(x2)"));
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ClickTrail_PreservesCompletedActivationAfterOrdinaryTrailWraps()
        {
            var store = new ClickTelemetryStore(new ClickItSettings());
            long start = Stopwatch.GetTimestamp();
            store.PublishClickSnapshot(ClickDebugSnapshot.Empty with { Stage = "ClickInputActive", MonotonicTimestamp = start });
            store.PublishClickSnapshot(ClickDebugSnapshot.Empty with { Stage = "TickStart", MonotonicTimestamp = start + Stopwatch.Frequency / 100 });
            store.PublishClickSnapshot(ClickDebugSnapshot.Empty with { Stage = "InputSent", MonotonicTimestamp = start + Stopwatch.Frequency / 20 });
            for (int i = 0; i < 150; i++)
                store.PublishClickSnapshot(ClickDebugSnapshot.Empty with { Stage = "Other", Notes = i.ToString() });

            IReadOnlyList<string> trail = store.GetLatestClickDebugTrail();
            trail.Should().Contain(entry => entry.Contains("+10.000 ms TickStart"));
            trail.Should().Contain(entry => entry.Contains("+50.000 ms InputSent"));
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ClickTrail_PreservesSuccessiveDispatchesAndChestRetryAfterOrdinaryTrailWraps()
        {
            var store = new ClickTelemetryStore(new ClickItSettings());
            store.PublishClickSnapshot(ClickDebugSnapshot.Empty with { Stage = "ClickInputActive", TimestampMs = 100 });
            store.PublishClickSnapshot(ClickDebugSnapshot.Empty with { Stage = "InputSent", Notes = "first click", TimestampMs = 150 });
            store.PublishClickSnapshot(ClickDebugSnapshot.Empty with { Stage = "InputSent", Notes = "second click", TimestampMs = 250 });
            store.PublishClickSnapshot(ClickDebugSnapshot.Empty with { Stage = "PostChestReclick", Notes = "chest retry", TimestampMs = 260 });
            for (int i = 0; i < 150; i++)
                store.PublishClickSnapshot(ClickDebugSnapshot.Empty with { Stage = "Other", Notes = i.ToString() });

            store.GetLatestClickDebugTrail().Should().ContainInOrder(
                "Recent click dispatches:",
                "  [150 ms] InputSent | first click",
                "  [250 ms] InputSent | second click",
                "  [260 ms] PostChestReclick | chest retry");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ClickTrail_KeepsExpeditionConfirmationAndLatestDecisionsAfterOrdinaryTrailWraps()
        {
            var store = new ClickTelemetryStore(new ClickItSettings());
            store.PublishClickSnapshot(ClickDebugSnapshot.Empty with
            {
                Stage = "ExpeditionPlacementConfirmation",
                Notes = "Confirmation timed out",
                TimestampMs = 100
            });
            store.PublishClickSnapshot(ClickDebugSnapshot.Empty with
            {
                Stage = "ExpeditionPlacement",
                Notes = "Placement paused for this hold",
                TimestampMs = 150
            });
            store.PublishClickSnapshot(ClickDebugSnapshot.Empty with
            {
                Stage = "ExpeditionDetonation",
                Notes = "Approaching detonator grid until its entity is available",
                TimestampMs = 175
            });
            for (int i = 0; i < 150; i++)
                store.PublishClickSnapshot(ClickDebugSnapshot.Empty with { Stage = "Other", Notes = i.ToString() });

            store.GetLatestClickDebugTrail().Should().ContainInOrder(
                "  [100 ms] ExpeditionPlacementConfirmation | Confirmation timed out",
                "Last Expedition placement decision [150 ms] Placement paused for this hold",
                "Last Expedition detonation decision [175 ms] Approaching detonator grid until its entity is available");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ClickTrail_PreservesDistinctTimedTickAndDispatchStages()
        {
            var store = new ClickTelemetryStore(new ClickItSettings());
            store.PublishClickSnapshot(ClickDebugSnapshot.Empty with { HasData = true, Stage = "TickStart", Notes = "ProcessRegularClick entered", TimestampMs = 100 });
            store.PublishClickSnapshot(ClickDebugSnapshot.Empty with { HasData = true, Stage = "TickStart", Notes = "ProcessRegularClick entered", TimestampMs = 150 });
            store.PublishClickSnapshot(ClickDebugSnapshot.Empty with { HasData = true, Stage = "ClickExecuted", Notes = "Input click executed", TimestampMs = 175 });
            store.PublishClickSnapshot(ClickDebugSnapshot.Empty with { HasData = true, Stage = "ClickExecuted", Notes = "Input click executed", TimestampMs = 200 });
            store.GetLatestClickDebugTrail().Should().HaveCount(4);
        }

        [TestMethod]
        public void PublishUltimatumEvent_ProjectsSettingsAndEventFields_IntoLatestSnapshot()
        {
            var settings = new ClickItSettings();
            settings.ClickInitialUltimatum.Value = false;
            settings.ClickUltimatumChoices.Value = true;

            var store = new ClickTelemetryStore(settings);

            store.PublishUltimatumEvent(new UltimatumDebugEvent(
                Stage: "PanelSkip",
                Source: "PanelUi",
                IsPanelVisible: false,
                IsGruelingGauntletActive: true)
            {
                HasSaturatedChoice = true,
                SaturatedModifier = "Ruin",
                ShouldTakeReward = true,
                Action = "Skip",
                CandidateCount = 4,
                SaturatedCandidateCount = 2,
                BestModifier = "Ruin IV",
                BestPriority = 7,
                ClickedChoice = false,
                ClickedConfirm = true,
                ClickedTakeRewards = false,
                Notes = "store projection"
            });

            UltimatumDebugSnapshot snapshot = store.GetLatestUltimatumDebug();

            snapshot.HasData.Should().BeTrue();
            snapshot.Stage.Should().Be("PanelSkip");
            snapshot.Source.Should().Be("PanelUi");
            snapshot.IsInitialUltimatumEnabled.Should().BeFalse();
            snapshot.IsOtherUltimatumEnabled.Should().BeTrue();
            snapshot.IsPanelVisible.Should().BeFalse();
            snapshot.IsGruelingGauntletActive.Should().BeTrue();
            snapshot.HasSaturatedChoice.Should().BeTrue();
            snapshot.SaturatedModifier.Should().Be("Ruin");
            snapshot.ShouldTakeReward.Should().BeTrue();
            snapshot.Action.Should().Be("Skip");
            snapshot.CandidateCount.Should().Be(4);
            snapshot.SaturatedCandidateCount.Should().Be(2);
            snapshot.BestModifier.Should().Be("Ruin IV");
            snapshot.BestPriority.Should().Be(7);
            snapshot.ClickedConfirm.Should().BeTrue();
            snapshot.Notes.Should().Be("store projection");
            snapshot.Sequence.Should().BeGreaterThan(0);
            snapshot.TimestampMs.Should().BeGreaterThan(0);
        }

        [TestMethod]
        public void PublishUltimatumSnapshot_StoresProvidedSnapshot_AndAddsTrailEntry()
        {
            var store = new ClickTelemetryStore(new ClickItSettings());
            var snapshot = new UltimatumDebugSnapshot(
                HasData: true,
                Stage: "PanelHandled",
                Source: "PanelUi",
                IsInitialUltimatumEnabled: true,
                IsOtherUltimatumEnabled: true,
                IsPanelVisible: true,
                IsGruelingGauntletActive: false,
                HasSaturatedChoice: false,
                SaturatedModifier: string.Empty,
                ShouldTakeReward: false,
                Action: "Confirm",
                CandidateCount: 3,
                SaturatedCandidateCount: 0,
                BestModifier: "Ruin II",
                BestPriority: 5,
                ClickedChoice: true,
                ClickedConfirm: true,
                ClickedTakeRewards: false,
                Notes: "snapshot path",
                Sequence: 0,
                TimestampMs: 123);

            store.PublishUltimatumSnapshot(snapshot);

            UltimatumDebugSnapshot latest = store.GetLatestUltimatumDebug();
            IReadOnlyList<string> trail = store.GetLatestUltimatumDebugTrail();

            latest.Stage.Should().Be("PanelHandled");
            latest.Action.Should().Be("Confirm");
            latest.BestModifier.Should().Be("Ruin II");
            latest.Sequence.Should().BeGreaterThan(0);
            trail.Should().ContainSingle();
            trail[0].Should().Contain("PanelHandled");
            trail[0].Should().Contain("snapshot path");
        }
    }
}
