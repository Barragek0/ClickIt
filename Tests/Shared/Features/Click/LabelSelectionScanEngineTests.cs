namespace ClickIt.Tests.Features.Click
{
    [TestClass]
    [TestCategory("Parity")]
    public class LabelSelectionScanEngineTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        [DataRow(true, true)]
        [DataRow(false, false)]
        public void ResolveNextLabelCandidate_PrefersEligibleWaveChestWhileSelectorIsActive(bool selectorActive, bool expectChest)
        {
            LabelOnGround selector = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            LabelOnGround chest = CreateWaveLabel();
            IReadOnlyList<LabelOnGround> labels = [selector, chest];
            string GetMechanic(LabelOnGround label) => ReferenceEquals(label, chest)
                ? MechanicIds.UltimatumWaveRewardChest : MechanicIds.UltimatumInitialOverlay;
            var engine = CreateEngine(
                labelInteractionPort: new FakeLabelInteractionPort(label => label == null ? null : GetMechanic(label)),
                labelSelectionService: new FakeLabelSelectionService((allLabels, index, _) => allLabels?[index], GetMechanic),
                hasActiveUltimatumSelector: () => selectorActive);

            var result = engine.ResolveNextLabelCandidate(labels);

            result.Label.Should().BeSameAs(HostGame.IsPoE2 && expectChest ? chest : selector);
            result.MechanicId.Should().Be(HostGame.IsPoE2 && expectChest ? MechanicIds.UltimatumWaveRewardChest : MechanicIds.UltimatumInitialOverlay);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void FindEligibleWaveChest_RespectsSuppressionAndAdditionalEligibility()
        {
            LabelOnGround chest = CreateWaveLabel();
            IReadOnlyList<LabelOnGround> labels = [chest];
            var port = new FakeLabelInteractionPort(_ => MechanicIds.UltimatumWaveRewardChest);
            var selection = new FakeLabelSelectionService((allLabels, index, _) => allLabels?[index], _ => MechanicIds.UltimatumWaveRewardChest);
            var allowed = CreateEngine(labelInteractionPort: port, labelSelectionService: selection);
            var blocked = CreateEngine(labelInteractionPort: port, labelSelectionService: selection,
                shouldSuppressLeverClick: (_, _) => true);
            var outOfRange = CreateEngine(labelInteractionPort: port, labelSelectionService: selection,
                isWithinClickDistance: _ => false);

            allowed.FindEligibleUltimatumWaveRewardChest(labels).Should().BeSameAs(chest);
            allowed.FindEligibleUltimatumWaveRewardChest(labels, (_, _) => false).Should().BeNull();
            blocked.FindEligibleUltimatumWaveRewardChest(labels).Should().BeNull();
            outOfRange.FindEligibleUltimatumWaveRewardChest(labels).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ResolveNextLabelCandidate_LeavesOtherPrioritiesAloneWithoutSelector()
        {
            LabelOnGround other = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            LabelOnGround chest = CreateWaveLabel();
            IReadOnlyList<LabelOnGround> labels = [other, chest];
            string GetMechanic(LabelOnGround label) => ReferenceEquals(label, chest)
                ? MechanicIds.UltimatumWaveRewardChest : MechanicIds.Shrines;
            var engine = CreateEngine(
                labelInteractionPort: new FakeLabelInteractionPort(label => label == null ? null : GetMechanic(label)),
                labelSelectionService: new FakeLabelSelectionService((allLabels, index, _) => allLabels?[index], GetMechanic));

            engine.ResolveNextLabelCandidate(labels).Label.Should().BeSameAs(other);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ResolveNextLabelCandidate_DoesNotPreferAChestWhoseLiveMechanicWasDisabled()
        {
            LabelOnGround selector = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            LabelOnGround chest = CreateWaveLabel();
            IReadOnlyList<LabelOnGround> labels = [selector, chest];
            var engine = CreateEngine(
                labelInteractionPort: new FakeLabelInteractionPort(label => ReferenceEquals(label, chest) ? null : MechanicIds.UltimatumInitialOverlay),
                labelSelectionService: new FakeLabelSelectionService((allLabels, index, _) => allLabels?[index],
                    label => ReferenceEquals(label, chest) ? MechanicIds.UltimatumWaveRewardChest : MechanicIds.UltimatumInitialOverlay),
                hasActiveUltimatumSelector: () => true);

            engine.ResolveNextLabelCandidate(labels).Label.Should().BeSameAs(selector);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void HasVisibleWaveChest_DetectsObstructedChestButIgnoresOffscreenAndIneligibleLabels()
        {
            var label = CreateWaveLabel();
            label.Label = new WaveElementProbe { Rect = new RectangleF(10f, 20f, 30f, 40f) };
            IReadOnlyList<LabelOnGround> labels = [label];
            var selection = new FakeLabelSelectionService((allLabels, index, _) => allLabels?[index], _ => MechanicIds.UltimatumWaveRewardChest);
            var engine = CreateEngine(labelInteractionPort: new FakeLabelInteractionPort(_ => MechanicIds.UltimatumWaveRewardChest),
                labelSelectionService: selection, shouldSuppressLeverClick: (_, _) => true,
                getViewport: () => new RectangleF(0f, 0f, 800f, 600f));

            engine.HasVisibleUltimatumWaveRewardChest(labels).Should().BeTrue();
            engine.FindEligibleUltimatumWaveRewardChest(labels).Should().BeNull();
            ((WaveElementProbe)label.Label!).Rect = new RectangleF(1000f, 1000f, 30f, 40f);
            engine.HasVisibleUltimatumWaveRewardChest(labels).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void FreshWaveChestCheck_RejectsUnreadableLabelsAndViewportButAllowsOffscreenChest()
        {
            var label = CreateWaveLabel();
            label.Label = new WaveElementProbe { Rect = new RectangleF(10f, 20f, 30f, 40f) };
            var selection = new FakeLabelSelectionService((allLabels, index, _) => allLabels?[index], _ => MechanicIds.UltimatumWaveRewardChest);
            var unavailable = CreateEngine(labelInteractionPort: new FakeLabelInteractionPort(_ => MechanicIds.UltimatumWaveRewardChest),
                labelSelectionService: selection, getViewport: () => throw new InvalidOperationException("unreadable"));
            unavailable.TryGetVisibleUltimatumWaveRewardChest([label], out _).Should().BeFalse();
            unavailable.TryGetVisibleUltimatumWaveRewardChest([null!], out _).Should().BeFalse();

            var engine = CreateEngine(labelInteractionPort: new FakeLabelInteractionPort(_ => MechanicIds.UltimatumWaveRewardChest),
                labelSelectionService: selection, getViewport: () => new RectangleF(0, 0, 800, 600));
            engine.TryGetVisibleUltimatumWaveRewardChest([label], out bool found).Should().BeTrue();
            found.Should().BeTrue();
            ((WaveElementProbe)label.Label!).Rect = new RectangleF(1000, 1000, 30, 40);
            engine.TryGetVisibleUltimatumWaveRewardChest([label], out found).Should().BeTrue();
            found.Should().BeFalse();
        }

        [TestMethod]
        public void ResolveNextLabelCandidate_SkipsLockedStrongboxLabel()
        {
            LabelOnGround locked = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            LabelOnGround selected = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            IReadOnlyList<LabelOnGround> labels = [locked, selected];
            var port = new FakeLabelInteractionPort(getMechanicIdForLabel: _ => MechanicIds.Shrines);
            var engine = CreateEngine(
                labelInteractionPort: port,
                labelSelectionService: new FakeLabelSelectionService(
                    getNextLabelToClick: (allLabels, startIndex, maxCount) => allLabels?[startIndex]),
                shouldSuppressLockedStrongboxClick: (label, _, _) => ReferenceEquals(label, locked));

            engine.ResolveNextLabelCandidate(labels).Label.Should().BeSameAs(selected);
        }

        [TestMethod]
        public void ResolveNextLabelCandidate_ReturnsNull_WhenNoLabels()
        {
            var engine = CreateEngine();

            engine.ResolveNextLabelCandidate(null).Label.Should().BeNull();
        }

        [TestMethod]
        public void ResolveNextLabelCandidate_ReturnsFirstUnsuppressedLabel()
        {
            LabelOnGround suppressed = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            LabelOnGround selected = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            IReadOnlyList<LabelOnGround> labels = [suppressed, selected];
            var port = new FakeLabelInteractionPort(getMechanicIdForLabel: _ => MechanicIds.Shrines);
            var engine = CreateEngine(
                labelInteractionPort: port,
                labelSelectionService: new FakeLabelSelectionService(
                    getNextLabelToClick: (allLabels, startIndex, maxCount) => allLabels?[startIndex]),
                shouldSuppressLeverClick: (label, _) => ReferenceEquals(label, suppressed));

            engine.ResolveNextLabelCandidate(labels).Label.Should().BeSameAs(selected);
        }

        [TestMethod]
        public void ResolveNextLabelCandidate_SkipsBlightChestSuppressedLabel()
        {
            LabelOnGround suppressed = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            LabelOnGround selected = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            IReadOnlyList<LabelOnGround> labels = [suppressed, selected];
            var port = new FakeLabelInteractionPort(getMechanicIdForLabel: _ => MechanicIds.Shrines);
            var engine = CreateEngine(
                labelInteractionPort: port,
                labelSelectionService: new FakeLabelSelectionService(
                    getNextLabelToClick: (allLabels, startIndex, maxCount) => allLabels?[startIndex]),
                shouldSuppressBlightChestClick: (label, _) => ReferenceEquals(label, suppressed));

            engine.ResolveNextLabelCandidate(labels).Label.Should().BeSameAs(selected);
        }

        [TestMethod]
        public void ResolveNextLabelCandidate_PublishesFindLabelNull_WhenPortReturnsNullImmediately()
        {
            ClickDebugSnapshot? latestSnapshot = null;
            IReadOnlyList<LabelOnGround> labels =
            [
                (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround))
            ];
            var engine = CreateEngine(
                labelInteractionPort: new FakeLabelInteractionPort(),
                labelSelectionService: new FakeLabelSelectionService(getNextLabelToClick: static (_, _, _) => null),
                clickDebugPublisher: ClickTestDebugPublisherFactory.Create(
                    shouldCaptureClickDebug: static () => true,
                    setLatestClickDebug: snapshot => latestSnapshot = snapshot));

            LabelOnGround? result = engine.ResolveNextLabelCandidate(labels).Label;

            Assert.IsNull(result);

            latestSnapshot.Should().NotBeNull();
            latestSnapshot!.Stage.Should().Be("FindLabelNull");
            latestSnapshot.Notes.Should().Contain("range:0-");
        }

        [TestMethod]
        public void ResolveNextLabelCandidate_PublishesFindLabelExhausted_WhenEveryCandidateIsSuppressed()
        {
            ClickDebugSnapshot? latestSnapshot = null;
            LabelOnGround first = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            LabelOnGround second = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            IReadOnlyList<LabelOnGround> labels = [first, second];
            var engine = CreateEngine(
                labelInteractionPort: new FakeLabelInteractionPort(),
                labelSelectionService: new FakeLabelSelectionService(
                    getNextLabelToClick: (allLabels, startIndex, _) => allLabels?[startIndex]),
                shouldSuppressInactiveUltimatumLabel: static (_, _) => true,
                clickDebugPublisher: ClickTestDebugPublisherFactory.Create(
                    shouldCaptureClickDebug: static () => true,
                    setLatestClickDebug: snapshot => latestSnapshot = snapshot));

            LabelOnGround? result = engine.ResolveNextLabelCandidate(labels).Label;

            Assert.IsNull(result);

            latestSnapshot.Should().NotBeNull();
            latestSnapshot!.Stage.Should().Be("FindLabelExhausted");
            latestSnapshot.Notes.Should().Contain("examined:2");
        }

        [TestMethod]
        public void ResolveNextLabelCandidate_ReturnsNull_WhenPortReturnsLabelOutsideRequestedRange()
        {
            ClickDebugSnapshot? latestSnapshot = null;
            LabelOnGround inRange = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            LabelOnGround foreign = (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));
            IReadOnlyList<LabelOnGround> labels = [inRange];
            var engine = CreateEngine(
                labelInteractionPort: new FakeLabelInteractionPort(),
                labelSelectionService: new FakeLabelSelectionService(getNextLabelToClick: (_, _, _) => foreign),
                shouldSuppressLeverClick: static (_, _) => true,
                clickDebugPublisher: ClickTestDebugPublisherFactory.Create(
                    shouldCaptureClickDebug: static () => true,
                    setLatestClickDebug: snapshot => latestSnapshot = snapshot));

            LabelOnGround? result = engine.ResolveNextLabelCandidate(labels).Label;

            Assert.IsNull(result);

            latestSnapshot.Should().NotBeNull();
            latestSnapshot!.Stage.Should().Be("FindLabelExhausted", "a single index miss advances past it instead of aborting the whole range");
            latestSnapshot.Notes.Should().Contain("examined:1");
        }

        private static LabelSelectionScanEngine CreateEngine(
            ILabelInteractionPort? labelInteractionPort = null,
            ILabelSelectionService? labelSelectionService = null,
            Func<LabelOnGround, string?, bool>? shouldSuppressLeverClick = null,
            Func<LabelOnGround, string?, bool>? shouldSuppressInactiveUltimatumLabel = null,
            Func<LabelOnGround, string?, bool>? shouldSuppressBlightChestClick = null,
            Func<LabelOnGround, string?, bool?, bool>? shouldSuppressLockedStrongboxClick = null,
            ClickDebugPublicationService? clickDebugPublisher = null,
            Func<bool>? hasActiveUltimatumSelector = null,
            Func<Entity?, bool>? isWithinClickDistance = null,
            Func<RectangleF>? getViewport = null)
        {
            GameController gameController = (GameController)RuntimeHelpers.GetUninitializedObject(typeof(GameController));
            ILabelInteractionPort safeLabelInteractionPort = labelInteractionPort ?? new FakeLabelInteractionPort();
            ILabelSelectionService safeLabelSelectionService = labelSelectionService ?? new FakeLabelSelectionService();
            var settings = new ClickItSettings();
            settings.AvoidOverlappingLabelClickPoints.Value = false;
            var labelClickPointResolver = new LabelClickPointResolver(settings);
            var mechanicPriorityContextProvider = new MechanicPriorityContextProvider(settings, new MechanicPrioritySnapshotService());
            var labelInteraction = ClickTestServiceFactory.CreateLabelInteractionService(
                gameController: gameController,
                labelInteractionPort: safeLabelInteractionPort);

            return new LabelSelectionScanEngine(new LabelSelectionScanEngineDependencies(
                gameController,
                safeLabelInteractionPort,
                safeLabelSelectionService,
                labelClickPointResolver,
                ShouldSuppressLeverClick: shouldSuppressLeverClick ?? ((_, _) => false),
                ShouldSuppressInactiveUltimatumLabel: shouldSuppressInactiveUltimatumLabel ?? ((_, _) => false),
                ShouldSuppressBlightChestClick: shouldSuppressBlightChestClick ?? ((_, _) => false),
                labelInteraction,
                mechanicPriorityContextProvider,
                ClickDebugPublisher: clickDebugPublisher ?? ClickTestDebugPublisherFactory.Create(),
                DebugLog: static _ => { })
            {
                ShouldSuppressLockedStrongboxClick = shouldSuppressLockedStrongboxClick ?? (static (_, _, _) => false),
                CanResolveClickablePoint = static (_, _, _) => true,
                HasActiveUltimatumSelector = hasActiveUltimatumSelector ?? (static () => false),
                IsWithinClickDistance = isWithinClickDistance ?? (static _ => true),
                GetViewport = getViewport
            });
        }

        public sealed class WaveLabelProbe : LabelOnGround
        {
            public new Element? Label { get; set; }
            public new Entity? ItemOnGround { get; set; }
        }

        private static WaveLabelProbe CreateWaveLabel()
        {
            var label = (WaveLabelProbe)RuntimeHelpers.GetUninitializedObject(typeof(WaveLabelProbe));
            label.ItemOnGround = EntityProbeFactory.Create(path: "Metadata/Ultimatum/UltimatumWaveRewardChest");
            return label;
        }

        public sealed class WaveElementProbe : Element
        {
            public new bool IsValid => true;
            public RectangleF Rect { get; set; }
            public override RectangleF GetClientRect() => Rect;
        }

        private sealed class FakeLabelInteractionPort(
            Func<LabelOnGround?, string?>? getMechanicIdForLabel = null) : ILabelInteractionPort
        {
            public SelectionDebugSummary GetSelectionDebugSummary(IReadOnlyList<LabelOnGround>? allLabels, int startIndex, int maxCount)
                => new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

            public void LogSelectionDiagnostics(IReadOnlyList<LabelOnGround>? allLabels, int startIndex, int maxCount)
            {
            }

            public string? GetMechanicIdForLabel(LabelOnGround? label)
                => getMechanicIdForLabel?.Invoke(label);

            public bool ShouldCorruptEssence(LabelOnGround label)
                => false;
        }

        private sealed class FakeLabelSelectionService(
            Func<IReadOnlyList<LabelOnGround>?, int, int, LabelOnGround?>? getNextLabelToClick = null,
            Func<LabelOnGround, string?>? getMechanic = null) : ILabelSelectionService
        {
            public LabelOnGround? GetNextLabelToClick(IReadOnlyList<LabelOnGround>? allLabels, int startIndex, int maxCount)
                => getNextLabelToClick?.Invoke(allLabels, startIndex, maxCount);

            public LabelOnGround? GetNextLabelToClick(
                IReadOnlyList<LabelOnGround>? allLabels,
                int startIndex,
                int maxCount,
                Func<LabelOnGround, LabelCandidateBuildResult, bool>? isAcceptable)
            {
                if (isAcceptable == null || allLabels == null)
                    return GetNextLabelToClick(allLabels, startIndex, maxCount);
                int limit = SystemMath.Min(allLabels.Count, startIndex + SystemMath.Max(0, maxCount));
                for (int i = startIndex; i < limit; i++)
                {
                    LabelOnGround? label = getNextLabelToClick?.Invoke(allLabels, i, 1);
                    if (label != null && isAcceptable(label, new LabelCandidateBuildResult(true, null, getMechanic?.Invoke(label), null, LabelCandidateRejectReason.None)))
                        return label;
                }
                return null;
            }

        }
    }
}
