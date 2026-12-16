namespace ClickIt.Tests.Features.Labels.Application
{
    [TestClass]
    [TestCategory("Parity")]
    public class LabelSelectionServiceTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void WarmCandidateReads_IsBoundedAndDoesNotReuseStartupEligibility()
        {
            LabelOnGround first = CreateOpaqueLabel(address: 0x1000);
            LabelOnGround[] labels = [first, CreateOpaqueLabel(0x2000), CreateOpaqueLabel(0x3000), CreateOpaqueLabel(0x4000)];
            List<LabelOnGround> reads = [];
            bool eligible = false;
            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: static _ => TestClickSettings(),
                ShouldCaptureLabelDebug: static () => false,
                PublishLabelDebugStage: static _ => { },
                TryBuildLabelCandidate: (LabelOnGround label, ClickSettings _, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason reason) =>
                {
                    reads.Add(label);
                    item = EntityProbeFactory.Create();
                    mechanicId = eligible ? MechanicIds.Items : null;
                    reason = eligible ? LabelCandidateRejectReason.None : LabelCandidateRejectReason.NoMechanic;
                    return eligible;
                },
                GetMechanicIdForLabelCore: static _ => null));

            service.WarmCandidateReads([]);
            reads.Should().BeEmpty();
            service.WarmCandidateReads(labels);
            reads.Should().Equal(labels.Take(3));

            eligible = true;
            reads.Clear();
            service.GetNextLabelToClick(labels, 0, 1, null).Should().BeSameAs(first);
            reads.Should().ContainSingle().Which.Should().BeSameAs(first);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SlowSelection_ReportsSpecificRejectionAndCandidateTiming()
        {
            LabelOnGround label = CreateOpaqueLabel(address: 0x1234);
            var itemProbe = (PathReadProbe)RuntimeHelpers.GetUninitializedObject(typeof(PathReadProbe));
            List<LabelDebugEvent> events = [];
            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: static _ => TestClickSettings(),
                ShouldCaptureLabelDebug: static () => true,
                PublishLabelDebugStage: events.Add,
                TryBuildLabelCandidate: (LabelOnGround _, ClickSettings _, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason rejectReason) =>
                {
                    Thread.Sleep(15);
                    item = itemProbe;
                    mechanicId = null;
                    rejectReason = LabelCandidateRejectReason.LockedChest;
                    return false;
                },
                GetMechanicIdForLabelCore: static _ => null));

            service.GetNextLabelToClick([label], 0, 1, null).Should().BeNull();

            LabelDebugEvent timing = events.Single(entry => entry.Stage == "SelectionTiming");
            timing.Notes.Should().Contain("result=LockedChest").And.Contain("path=Metadata/Test/Target")
                .And.Contain("rect=").And.Contain("build=").And.Contain("acceptable=");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void GetNextLabelToClick_DoesNotReadPathOrDistanceForRejectedCandidate()
        {
            LabelOnGround rejected = CreateOpaqueLabel(address: 0x1000);
            LabelOnGround selected = CreateOpaqueLabel(address: 0x2000);
            var rejectedItem = (PathReadProbe)RuntimeHelpers.GetUninitializedObject(typeof(PathReadProbe));
            var selectedItem = (PathReadProbe)RuntimeHelpers.GetUninitializedObject(typeof(PathReadProbe));
            int rejectedCalls = 0;
            string? selectedPath = null;
            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: static _ => TestClickSettings(),
                ShouldCaptureLabelDebug: static () => false,
                PublishLabelDebugStage: static _ => { },
                TryBuildLabelCandidate: (LabelOnGround label, ClickSettings _, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason rejectReason) =>
                {
                    bool accepted = ReferenceEquals(label, selected);
                    if (!accepted) rejectedCalls++;
                    item = accepted ? selectedItem : rejectedItem;
                    mechanicId = accepted ? MechanicIds.Items : null;
                    rejectReason = accepted ? LabelCandidateRejectReason.None : LabelCandidateRejectReason.Untargetable;
                    return accepted;
                },
                GetMechanicIdForLabelCore: static _ => null));

            service.GetNextLabelToClick([rejected, selected], 0, 2, (_, candidate) =>
            {
                selectedPath = candidate.EntityPath;
                return true;
            }).Should().BeSameAs(selected);

            rejectedCalls.Should().Be(2, "transient rejection retries must be preserved");
            rejectedItem.PathReads.Should().Be(0);
            rejectedItem.DistanceReads.Should().Be(0);
            selectedItem.PathReads.Should().BeGreaterThan(0);
            selectedItem.DistanceReads.Should().BeGreaterThan(0);
            selectedPath.Should().Be("Metadata/Test/Target");
        }

        public sealed class PathReadProbe : Entity
        {
            public int PathReads { get; private set; }
            public int DistanceReads { get; private set; }
            public new string Path { get { PathReads++; return "Metadata/Test/Target"; } }
            public new float DistancePlayer { get { DistanceReads++; return 1f; } }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SelectionDebug_ReportsSelectedCandidateWithoutResolvingItAgain()
        {
            LabelOnGround label = CreateOpaqueLabel(address: 0x1234);
            Entity item = EntityProbeFactory.Create();
            List<LabelDebugEvent> events = [];
            int extraResolutions = 0;
            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: static _ => TestClickSettings(),
                ShouldCaptureLabelDebug: static () => true,
                PublishLabelDebugStage: events.Add,
                TryBuildLabelCandidate: (LabelOnGround _, ClickSettings _, out Entity? candidate, out string? mechanicId, out LabelCandidateRejectReason reason) =>
                {
                    candidate = item;
                    mechanicId = MechanicIds.Items;
                    reason = LabelCandidateRejectReason.None;
                    return true;
                },
                GetMechanicIdForLabelCore: _ => { extraResolutions++; return MechanicIds.Items; }));

            service.GetNextLabelToClick([label], 0, 1, null).Should().BeSameAs(label);
            extraResolutions.Should().Be(0);
            events.Should().Contain(e => e.Stage == "SelectionReturned" && e.SelectedMechanicId == MechanicIds.Items);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void UncachedFilteredSelection_PreservesFullContextAndDoesNotCacheItsEmptyResult()
        {
            LabelOnGround label = CreateOpaqueLabel(address: 0x1234);
            IReadOnlyList<LabelOnGround> labels = [label];
            Entity itemProbe = EntityProbeFactory.Create();
            List<IReadOnlyList<LabelOnGround>?> contexts = [];
            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: context => { contexts.Add(context); return TestClickSettings(); },
                ShouldCaptureLabelDebug: static () => false,
                PublishLabelDebugStage: static _ => { },
                TryBuildLabelCandidate: (LabelOnGround _, ClickSettings _, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason rejectReason) =>
                {
                    item = itemProbe;
                    mechanicId = MechanicIds.Items;
                    rejectReason = LabelCandidateRejectReason.None;
                    return true;
                },
                GetMechanicIdForLabelCore: static _ => MechanicIds.Items));

            service.GetNextLabelToClickUncached(labels, static (_, _) => false).Should().BeNull();
            service.GetNextLabelToClick(labels, 0, labels.Count, null).Should().BeSameAs(label);
            contexts.Should().OnlyContain(context => ReferenceEquals(context, labels));
        }

        [DataTestMethod]
        [DataRow("success", "", "", 1, true)]
        [DataRow("null", "success", "", 2, true)]
        [DataRow("null", "locked", "success", 3, true)]
        [DataRow("locked", "success", "", 2, true)]
        [DataRow("locked", "locked", "", 2, false)]
        public void GetNextLabelToClick_PreservesCandidateRetrySequence(
            string first, string second, string third, int expectedCalls, bool expectedSelected)
        {
            LabelOnGround label = CreateOpaqueLabel(address: 0x1000);
            Entity itemProbe = EntityProbeFactory.Create();
            string[] outcomes = [first, second, third];
            var observed = new List<string>();
            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: static _ => TestClickSettings(),
                ShouldCaptureLabelDebug: static () => false,
                PublishLabelDebugStage: static _ => { },
                TryBuildLabelCandidate: (LabelOnGround candidate, ClickSettings _, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason rejectReason) =>
                {
                    candidate.Should().BeSameAs(label);
                    string outcome = outcomes[observed.Count];
                    observed.Add(outcome);
                    item = outcome == "success" ? itemProbe : null;
                    mechanicId = outcome == "success" ? MechanicIds.Items : null;
                    rejectReason = outcome switch
                    {
                        "null" => LabelCandidateRejectReason.NullItem,
                        "locked" => LabelCandidateRejectReason.LockedChest,
                        _ => LabelCandidateRejectReason.None,
                    };
                    return outcome == "success";
                },
                GetMechanicIdForLabelCore: static _ => null));

            LabelOnGround? selected = service.GetNextLabelToClick([label], 0, 1, null);

            (selected == label).Should().Be(expectedSelected);
            observed.Should().Equal(outcomes.Take(expectedCalls));
        }

        [TestMethod]
        public void GetNextLabelToClick_PublishesNoLabelsDebugEvent_WhenInputIsNull()
        {
            LabelDebugEvent? publishedEvent = null;
            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: static _ => new ClickSettings(),
                ShouldCaptureLabelDebug: static () => true,
                PublishLabelDebugStage: debugEvent => publishedEvent = debugEvent,
                TryBuildLabelCandidate: static (LabelOnGround _, ClickSettings _, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason rejectReason) =>
                {
                    item = null;
                    mechanicId = null;
                    rejectReason = LabelCandidateRejectReason.None;
                    return false;
                },
                GetMechanicIdForLabelCore: static _ => null));

            var selected = service.GetNextLabelToClick(null, 0, 10, isAcceptable: null);

            selected.Should().BeNull();
            publishedEvent.Should().NotBeNull();
            publishedEvent!.Stage.Should().Be("NoLabels");
            publishedEvent.TotalLabels.Should().Be(0);
        }

        [TestMethod]
        public void GetNextLabelToClick_PublishesSelectionLifecycle_WhenNoCandidateIsSelected()
        {
            List<LabelDebugEvent> events = [];
            LabelOnGround nullItemLabel = CreateOpaqueLabel();
            LabelOnGround noMechanicLabel = CreateOpaqueLabel();

            var rejections = new Dictionary<LabelOnGround, LabelCandidateRejectReason>
            {
                [nullItemLabel] = LabelCandidateRejectReason.NoMechanic,
                [noMechanicLabel] = LabelCandidateRejectReason.NoMechanic,
            };

            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: static _ => new ClickSettings(),
                ShouldCaptureLabelDebug: static () => true,
                PublishLabelDebugStage: events.Add,
                TryBuildLabelCandidate: (LabelOnGround label, ClickSettings _, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason rejectReason) =>
                {
                    item = null;
                    mechanicId = null;
                    rejectReason = rejections[label];
                    return false;
                },
                GetMechanicIdForLabelCore: static _ => null));

            LabelOnGround? selected = service.GetNextLabelToClick([nullItemLabel, noMechanicLabel], 0, 5, isAcceptable: null);

            selected.Should().BeNull();
            events.Select(debugEvent => debugEvent.Stage).Should().ContainInOrder("SelectionRequested", "SelectionScanNone", "SelectionReturnedNone");

            LabelDebugEvent scanEvent = events.Single(debugEvent => debugEvent.Stage == "SelectionScanNone");
            scanEvent.ConsideredCandidates.Should().Be(2);
            scanEvent.NoMechanicRejected.Should().Be(2);
            scanEvent.TotalLabels.Should().Be(2);
        }

        [TestMethod]
        public void GetNextLabelToClick_PublishesEmptyScan_WhenRequestedRangeExcludesAllLabels()
        {
            List<LabelDebugEvent> events = [];
            LabelOnGround label = CreateOpaqueLabel();
            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: static _ => new ClickSettings(),
                ShouldCaptureLabelDebug: static () => true,
                PublishLabelDebugStage: events.Add,
                TryBuildLabelCandidate: static (LabelOnGround _, ClickSettings _, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason rejectReason) =>
                {
                    item = null;
                    mechanicId = null;
                    rejectReason = LabelCandidateRejectReason.None;
                    return false;
                },
                GetMechanicIdForLabelCore: static _ => null));

            LabelOnGround? selected = service.GetNextLabelToClick([label], startIndex: 5, maxCount: 1, isAcceptable: null);

            selected.Should().BeNull();
            events.Select(debugEvent => debugEvent.Stage).Should().ContainInOrder("SelectionRequested", "SelectionScanNone", "SelectionReturnedNone");

            LabelDebugEvent scanEvent = events.Single(debugEvent => debugEvent.Stage == "SelectionScanNone");
            scanEvent.ConsideredCandidates.Should().Be(0);
            scanEvent.TotalLabels.Should().Be(1);
        }

        private static ClickSettings TestClickSettings()
            => new()
            {
                MechanicPriorityIndexMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
                IgnoreDistanceMechanicIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                IgnoreDistanceWithinByMechanicId = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
                MechanicPriorityDistancePenalty = 0,
            };

        private static LabelOnGround CreateOpaqueLabel(long address = 0)
        {
            LabelOnGround label = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            if (address != 0)
                SetLabelAddress(label, address);
            return label;
        }

        private static void SetLabelAddress(LabelOnGround label, long address)
        {
            System.Reflection.PropertyInfo addressProperty = typeof(RemoteMemoryObject).GetProperty(
                nameof(RemoteMemoryObject.Address),
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)!;
            addressProperty!.SetValue(label, address);
        }

        [TestMethod]
        public void GetNextLabelToClick_ReusesCache_WhenLabelsReferenceUnchanged()
        {
            LabelOnGround label = CreateOpaqueLabel(address: 0x1000);
            int scanCount = 0;
            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: static _ => TestClickSettings(),
                ShouldCaptureLabelDebug: static () => false,
                PublishLabelDebugStage: static _ => { },
                TryBuildLabelCandidate: (LabelOnGround candidate, ClickSettings _, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason rejectReason) =>
                {
                    scanCount++;
                    item = candidate == label ? EntityProbeFactory.Create() : null;
                    mechanicId = candidate == label ? MechanicIds.Items : null;
                    rejectReason = LabelCandidateRejectReason.None;
                    return candidate == label;
                },
                GetMechanicIdForLabelCore: static _ => null));

            IReadOnlyList<LabelOnGround> labels = [label];

            LabelOnGround? first = service.GetNextLabelToClick(labels, 0, 10, isAcceptable: null);
            LabelOnGround? second = service.GetNextLabelToClick(labels, 0, 10, isAcceptable: null);
            LabelOnGround? third = service.GetNextLabelToClick(labels, 0, 10, isAcceptable: null);

            first.Should().BeSameAs(label);
            second.Should().BeSameAs(label);
            third.Should().BeSameAs(label);
            scanCount.Should().Be(3, "the cached target must be revalidated before reuse");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void GetNextLabelToClick_RejectsCachedTargetWhenItsSettingIsDisabled()
        {
            LabelOnGround label = CreateOpaqueLabel(address: 0x1000);
            bool enabled = true;
            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: _ => TestClickSettings(),
                ShouldCaptureLabelDebug: static () => false,
                PublishLabelDebugStage: static _ => { },
                TryBuildLabelCandidate: (LabelOnGround _, ClickSettings _, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason rejectReason) =>
                {
                    item = EntityProbeFactory.Create();
                    mechanicId = enabled ? MechanicIds.Items : null;
                    rejectReason = enabled ? LabelCandidateRejectReason.None : LabelCandidateRejectReason.NoMechanic;
                    return enabled;
                },
                GetMechanicIdForLabelCore: static _ => null));
            IReadOnlyList<LabelOnGround> labels = [label];

            service.GetNextLabelToClick(labels, 0, 10, null).Should().BeSameAs(label);
            enabled = false;
            service.GetNextLabelToClick(labels, 0, 10, null).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void GetNextLabelToClick_RechecksEmptySelectionWhenLabelBecomesClickable()
        {
            LabelOnGround label = CreateOpaqueLabel(address: 0x1000);
            bool clickable = false;
            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: static _ => TestClickSettings(),
                ShouldCaptureLabelDebug: static () => false,
                PublishLabelDebugStage: static _ => { },
                TryBuildLabelCandidate: static (LabelOnGround _, ClickSettings _, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason rejectReason) =>
                {
                    item = EntityProbeFactory.Create();
                    mechanicId = MechanicIds.Items;
                    rejectReason = LabelCandidateRejectReason.None;
                    return true;
                },
                GetMechanicIdForLabelCore: static _ => null));
            IReadOnlyList<LabelOnGround> labels = [label];
            bool Accept(LabelOnGround _, LabelCandidateBuildResult __) => clickable;

            service.GetNextLabelToClick(labels, 0, 10, Accept).Should().BeNull();
            clickable = true;
            System.Threading.Thread.Sleep(80);
            service.GetNextLabelToClick(labels, 0, 10, Accept).Should().BeSameAs(label);
        }
        [TestMethod]
        public void GetNextLabelToClick_Invalidates_WhenLabelsReferenceChanges()
        {
            LabelOnGround firstLabel = CreateOpaqueLabel(address: 0x1000);
            LabelOnGround secondLabel = CreateOpaqueLabel(address: 0x2000);
            int scanCount = 0;
            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: static _ => TestClickSettings(),
                ShouldCaptureLabelDebug: static () => false,
                PublishLabelDebugStage: static _ => { },
                TryBuildLabelCandidate: (LabelOnGround candidate, ClickSettings _, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason rejectReason) =>
                {
                    scanCount++;
                    item = EntityProbeFactory.Create();
                    mechanicId = MechanicIds.Items;
                    rejectReason = LabelCandidateRejectReason.None;
                    return true;
                },
                GetMechanicIdForLabelCore: static _ => null));

            IReadOnlyList<LabelOnGround> firstList = [firstLabel];
            IReadOnlyList<LabelOnGround> secondList = [secondLabel];

            LabelOnGround? a = service.GetNextLabelToClick(firstList, 0, 10, isAcceptable: null);
            LabelOnGround? b = service.GetNextLabelToClick(secondList, 0, 10, isAcceptable: null);

            a.Should().BeSameAs(firstLabel);
            b.Should().BeSameAs(secondLabel);
            scanCount.Should().Be(2, "a new labels reference must invalidate the cache and re-scan");
        }

        [TestMethod]
        public void GetNextLabelToClick_GatedSelection_RerunsWhenCachedResultBecomesSuppressed()
        {
            LabelOnGround first = CreateOpaqueLabel(address: 0x1000);
            LabelOnGround second = CreateOpaqueLabel(address: 0x2000);
            bool firstSuppressed = false;
            int scanCount = 0;
            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: _ =>
                {
                    scanCount++;
                    return TestClickSettings();
                },
                ShouldCaptureLabelDebug: static () => false,
                PublishLabelDebugStage: static _ => { },
                TryBuildLabelCandidate: static (LabelOnGround candidate, ClickSettings _, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason rejectReason) =>
                {
                    item = EntityProbeFactory.Create();
                    mechanicId = MechanicIds.Items;
                    rejectReason = LabelCandidateRejectReason.None;
                    return true;
                },
                GetMechanicIdForLabelCore: static _ => null));

            IReadOnlyList<LabelOnGround> labels = [first, second];
            bool Accept(LabelOnGround label, LabelCandidateBuildResult _) => !(ReferenceEquals(label, first) && firstSuppressed);

            service.GetNextLabelToClick(labels, 0, 10, Accept).Should().BeSameAs(first, "first is acceptable initially");
            int scansAfterFirst = scanCount;

            firstSuppressed = true;

            LabelOnGround? next = service.GetNextLabelToClick(labels, 0, 10, Accept);
            next.Should().BeSameAs(second, "the cached first label is now suppressed, so the gated scan must re-run and return the next acceptable");
            scanCount.Should().BeGreaterThan(scansAfterFirst, "the suppression-state change must invalidate the cached gated result");
        }

        [TestMethod]
        public void GetNextLabelToClick_DifferentRange_RerunsSelectionScan()
        {
            LabelOnGround label = CreateOpaqueLabel();
            int scanCount = 0;
            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: _ =>
                {
                    scanCount++;
                    return TestClickSettings();
                },
                ShouldCaptureLabelDebug: static () => false,
                PublishLabelDebugStage: static _ => { },
                TryBuildLabelCandidate: static (LabelOnGround candidate, ClickSettings _, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason rejectReason) =>
                {
                    item = EntityProbeFactory.Create();
                    mechanicId = MechanicIds.Items;
                    rejectReason = LabelCandidateRejectReason.None;
                    return true;
                },
                GetMechanicIdForLabelCore: static _ => null));

            IReadOnlyList<LabelOnGround> labels = [label];

            service.GetNextLabelToClick(labels, 0, 10, isAcceptable: null);
            service.GetNextLabelToClick(labels, 0, 5, isAcceptable: null);

            scanCount.Should().Be(2, "a different query range must re-run the selection scan");
        }

        [TestMethod]
        public void GetNextLabelToClick_ReusesPerLabelBuild_AcrossRanges_ButRereadsLiveDistance()
        {
            LabelOnGround nearLabel = CreateOpaqueLabel(address: 0x1000);
            LabelOnGround farLabel = CreateOpaqueLabel(address: 0x2000);
            EntityProbe nearProbe = (EntityProbe)EntityProbeFactory.Create(distancePlayer: 100f);
            EntityProbe farProbe = (EntityProbe)EntityProbeFactory.Create(distancePlayer: 50f);

            int buildCount = 0;
            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: static _ => TestClickSettings(),
                ShouldCaptureLabelDebug: static () => false,
                PublishLabelDebugStage: static _ => { },
                TryBuildLabelCandidate: (LabelOnGround candidate, ClickSettings _, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason rejectReason) =>
                {
                    buildCount++;
                    item = ReferenceEquals(candidate, nearLabel) ? nearProbe : farProbe;
                    mechanicId = MechanicIds.Items;
                    rejectReason = LabelCandidateRejectReason.None;
                    return true;
                },
                GetMechanicIdForLabelCore: static _ => null));

            IReadOnlyList<LabelOnGround> labels = [nearLabel, farLabel];

            // Both in range; farLabel is nearer (50 < 100) so it ranks first.
            LabelOnGround? first = service.GetNextLabelToClick(labels, 0, 10, isAcceptable: null);
            first.Should().BeSameAs(farLabel);

            // The player closes in on nearLabel. The expensive per-label build must NOT re-run (same addresses), but the live distance must be re-read so the ranking flips to nearLabel.
            nearProbe.DistancePlayer = 10f;
            farProbe.DistancePlayer = 200f;

            LabelOnGround? second = service.GetNextLabelToClick(labels, 0, 5, isAcceptable: null);
            second.Should().BeSameAs(nearLabel, "the selection must re-read the live distance instead of reusing the cached build");
            buildCount.Should().Be(2, "each label builds once; a different query range re-scans but the per-label build cache must be reused");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void GetNextLabelToClick_RechecksUngatedCachedTargetWhenRadiusIsEnabled()
        {
            LabelOnGround label = CreateOpaqueLabel(address: 0x1000);
            EntityProbe probe = (EntityProbe)EntityProbeFactory.Create(distancePlayer: 80f);
            bool enabled = false;
            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: _ => TestClickSettings() with { ClickDistanceEnabled = enabled, ClickDistance = 100 },
                ShouldCaptureLabelDebug: static () => false,
                PublishLabelDebugStage: static _ => { },
                TryBuildLabelCandidate: (LabelOnGround _, ClickSettings _, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason rejectReason) =>
                {
                    item = probe;
                    mechanicId = MechanicIds.Items;
                    rejectReason = LabelCandidateRejectReason.None;
                    return true;
                },
                GetMechanicIdForLabelCore: static _ => null));
            IReadOnlyList<LabelOnGround> labels = [label];

            service.GetNextLabelToClick(labels, 0, 1, null).Should().BeSameAs(label);
            probe.DistancePlayer = 101f;
            enabled = true;

            service.GetNextLabelToClick(labels, 0, 1, null).Should().BeNull();
        }

        [TestMethod]
        public void GetNextLabelToClick_DoesNotApplyWorldDistanceLimit()
        {
            LabelOnGround label = CreateOpaqueLabel(address: 0x1000);
            EntityProbe probe = (EntityProbe)EntityProbeFactory.Create(distancePlayer: 200f);

            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: static _ => TestClickSettings(),
                ShouldCaptureLabelDebug: static () => false,
                PublishLabelDebugStage: static _ => { },
                TryBuildLabelCandidate: (LabelOnGround candidate, ClickSettings _, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason rejectReason) =>
                {
                    item = probe;
                    mechanicId = MechanicIds.Items;
                    rejectReason = LabelCandidateRejectReason.None;
                    return true;
                },
                GetMechanicIdForLabelCore: static _ => null));

            service.GetNextLabelToClick([label], 0, 10, isAcceptable: null).Should().BeSameAs(label,
                "screen bounds and the clickable point, not world distance, determine direct-click eligibility");
        }

        [TestMethod]
        public void GetNextLabelToClick_ReevaluatesLockedChestRejection_WhenStrongboxUnlocks()
        {
            // Mutable per-tick state (strongbox lock) must NOT be pinned by the 1s build cache: an unlock must advance the scan immediately instead of serving the stale LockedChest rejection for the rest of the window.
            LabelOnGround label = CreateOpaqueLabel(address: 0x1000);
            bool locked = true;
            int buildCount = 0;
            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: static _ => TestClickSettings(),
                ShouldCaptureLabelDebug: static () => false,
                PublishLabelDebugStage: static _ => { },
                TryBuildLabelCandidate: (LabelOnGround _, ClickSettings _, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason rejectReason) =>
                {
                    buildCount++;
                    if (locked)
                    {
                        item = null;
                        mechanicId = null;
                        rejectReason = LabelCandidateRejectReason.LockedChest;
                        return false;
                    }

                    item = EntityProbeFactory.Create();
                    mechanicId = MechanicIds.Items;
                    rejectReason = LabelCandidateRejectReason.None;
                    return true;
                },
                GetMechanicIdForLabelCore: static _ => null));

            // Locked: rejected, nothing selected.
            service.GetNextLabelToClick([label], 0, 10, isAcceptable: null).Should().BeNull("the locked strongbox is not a candidate");
            int buildsWhileLocked = buildCount;

            // The strongbox unlocks; the cached LockedChest rejection must be re-evaluated (re-read fresh) so the label is picked up within the same cache window.
            locked = false;
            service.GetNextLabelToClick([label], 0, 10, isAcceptable: null).Should().BeSameAs(label,
                "a LockedChest rejection must be re-checked against the live lock state when the strongbox unlocks");
            buildCount.Should().BeGreaterThan(buildsWhileLocked,
                "the mutable-state rejection must be re-read fresh, not served from the build cache");
        }

        [TestMethod]
        public void GetNextLabelToClick_ReevaluatesNullSelection_AfterCacheWindow()
        {
            LabelOnGround label = CreateOpaqueLabel(address: 0x1000);
            bool shouldSelect = false;
            int buildCount = 0;
            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: static _ => TestClickSettings(),
                ShouldCaptureLabelDebug: static () => false,
                PublishLabelDebugStage: static _ => { },
                TryBuildLabelCandidate: (LabelOnGround _, ClickSettings _, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason rejectReason) =>
                {
                    buildCount++;
                    if (!shouldSelect)
                    {
                        item = null;
                        mechanicId = null;
                        rejectReason = LabelCandidateRejectReason.NullItem;
                        return false;
                    }

                    item = EntityProbeFactory.Create();
                    mechanicId = MechanicIds.Items;
                    rejectReason = LabelCandidateRejectReason.None;
                    return true;
                },
                GetMechanicIdForLabelCore: static _ => null));

            IReadOnlyList<LabelOnGround> labels = [label];

            // Initial scan rejects everything and caches the null result for this stable reference.
            service.GetNextLabelToClick(labels, 0, 10, isAcceptable: null).Should().BeNull();
            int buildsAfterFirstScan = buildCount;

            // Within the cache window the null is served from cache (no re-scan).
            service.GetNextLabelToClick(labels, 0, 10, isAcceptable: null).Should().BeNull();
            buildCount.Should().Be(buildsAfterFirstScan, "the cached null must be served within the window");

            // The label becomes selectable; after the window the selection must re-evaluate and pick it up instead of being pinned to the stale null result.
            shouldSelect = true;
            Thread.Sleep(300);

            service.GetNextLabelToClick(labels, 0, 10, isAcceptable: null).Should().BeSameAs(label,
                "a stale null selection must be re-evaluated after the cache window");
            buildCount.Should().BeGreaterThan(buildsAfterFirstScan,
                "the re-scan must rebuild the previously NullItem-rejected label");
        }

        [TestMethod]
        [TestCategory("Regression")]
        [DataRow(400, true)]
        [DataRow(1, false)]
        public void GetNextLabelToClick_PrunesExpiredBuildCacheEntries_WithoutChangingSelection(int expiredCount, bool hasLiveLabel)
        {
            // The per-label build cache is keyed by label address and must not grow for the whole session. Expired entries are dropped, but a live label must still be selected exactly as before.
            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: static _ => TestClickSettings(),
                ShouldCaptureLabelDebug: static () => false,
                PublishLabelDebugStage: static _ => { },
                TryBuildLabelCandidate: static (LabelOnGround candidate, ClickSettings _, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason rejectReason) =>
                {
                    item = EntityProbeFactory.Create();
                    mechanicId = MechanicIds.Items;
                    rejectReason = LabelCandidateRejectReason.None;
                    return true;
                },
                GetMechanicIdForLabelCore: static _ => null));

            // Seed the cache the way a long session would leave it: many addresses, all past the 1s build window.
            var buildCache = (Dictionary<long, (LabelCandidateBuildResult Result, long AtMs)>)RuntimeMemberAccessor
                .GetRequiredMemberValue(service, "_buildCache")!;
            long staleAt = Environment.TickCount64 - 60_000;
            LabelCandidateBuildResult stale = new(false, null, null, null, LabelCandidateRejectReason.NoMechanic);
            for (int i = 0; i < expiredCount; i++)
                buildCache[0x10000 + i] = (stale, staleAt);

            LabelOnGround? live = hasLiveLabel ? CreateOpaqueLabel(address: 0x9000) : null;
            service.GetNextLabelToClick(live == null ? [] : [live], 0, 10, isAcceptable: null).Should().BeSameAs(live,
                "pruning expired entries must not change which label is selected");

            buildCache.Keys.Should().Equal(hasLiveLabel ? [0x9000L] : []);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void GetNextLabelToClick_DoesNotPruneEntriesInsideTheBuildWindow()
        {
            // Pruning must never drop a live entry: within the 1s window the cached build is authoritative.
            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: static _ => TestClickSettings(),
                ShouldCaptureLabelDebug: static () => false,
                PublishLabelDebugStage: static _ => { },
                TryBuildLabelCandidate: static (LabelOnGround candidate, ClickSettings _, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason rejectReason) =>
                {
                    item = EntityProbeFactory.Create();
                    mechanicId = MechanicIds.Items;
                    rejectReason = LabelCandidateRejectReason.None;
                    return true;
                },
                GetMechanicIdForLabelCore: static _ => null));

            var buildCache = (Dictionary<long, (LabelCandidateBuildResult Result, long AtMs)>)RuntimeMemberAccessor
                .GetRequiredMemberValue(service, "_buildCache")!;
            long freshAt = Environment.TickCount64;
            LabelCandidateBuildResult cachedResult = new(true, EntityProbeFactory.Create(), MechanicIds.Items, null, LabelCandidateRejectReason.None);
            for (int i = 0; i < 400; i++)
                buildCache[0x20000 + i] = (cachedResult, freshAt);

            LabelOnGround live = CreateOpaqueLabel(address: 0x9100);
            service.GetNextLabelToClick([live], 0, 10, isAcceptable: null).Should().BeSameAs(live);

            buildCache.Count.Should().Be(401, "entries still inside the build window must be kept");
        }

        [TestMethod]
        public void GetNextLabelToClick_CacheDisabled_DoesNotRetargetAcrossTicks()
        {
            // With the setting disabled, the scan-once-click-many cache is bypassed. Swapping the label between ticks must surface the new label, not a stale cached one.
            LabelOnGround labelV1 = CreateOpaqueLabel(address: 0x3000);
            LabelOnGround labelV2 = CreateOpaqueLabel(address: 0x3100);
            int buildCount = 0;
            var service = new LabelSelectionService(new LabelSelectionServiceDependencies(
                GameController: null,
                CreateClickSettings: static _ => TestClickSettings(),
                ShouldCaptureLabelDebug: static () => false,
                PublishLabelDebugStage: static _ => { },
                TryBuildLabelCandidate: (LabelOnGround _, ClickSettings _, out Entity? item, out string? mechanicId, out LabelCandidateRejectReason rejectReason) =>
                {
                    buildCount++;
                    item = EntityProbeFactory.Create();
                    mechanicId = MechanicIds.Items;
                    rejectReason = LabelCandidateRejectReason.None;
                    return true;
                },
                GetMechanicIdForLabelCore: static _ => MechanicIds.Items));

            IReadOnlyList<LabelOnGround> labelsV1 = [labelV1];
            IReadOnlyList<LabelOnGround> labelsV2 = [labelV2];

            service.GetNextLabelToClick(labelsV1, 0, 10, isAcceptable: null).Should().BeSameAs(labelV1);

            // New label-list reference forces a re-scan; the new label must be selected (no stale click-target cache).
            service.GetNextLabelToClick(labelsV2, 0, 10, isAcceptable: null).Should().BeSameAs(labelV2);
        }
    }
}
