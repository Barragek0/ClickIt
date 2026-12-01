
namespace ClickIt.Features.Click.Application
{
    internal sealed record UltimatumPreviewServiceDependencies(
        UltimatumAutomationServiceDependencies Automation,
        Func<bool> IsGruelingGauntletPassiveActive);

    internal sealed class UltimatumPreviewService(UltimatumPreviewServiceDependencies dependencies)
    {
        private readonly UltimatumPreviewServiceDependencies _dependencies = dependencies;
        private readonly Lock _snapshotLock = new();
        private List<UltimatumPanelOptionPreview> _snapshotPreviews = [];
        private bool _snapshotFound;

        // The panel walk and ground-label scan run on the background UltimatumPreviewRefresh coroutine (fixed cadence), never the render thread; the renderer only reads the snapshot.
        private IReadOnlyList<LabelOnGround>? _groundPreviewLabelsSource;
        private List<UltimatumPanelOptionPreview>? _cachedGroundPreviews;
        private bool _cachedGroundPreviewFound;
        private readonly UltimatumHoverPreview _hoverPreview = new(dependencies.Automation);

        internal void Refresh()
            => Refresh(ResolveWindowArea());

        internal void Refresh(RectangleF windowArea)
        {
            List<UltimatumPanelOptionPreview> computed;
            bool found;
            bool isPanel = UltimatumPanelUiQuery.TryGetVisiblePanel(
                    _dependencies.Automation.GameController, logFailures: false, static _ => { }, out UltimatumPanel? panel)
                && panel != null;
            if (isPanel && panel != null)
                found = TryGetPanelOptionPreview(panel, out computed);
            else
                found = TryGetGroundLabelOptionPreviewCached(windowArea, out computed);

            computed = _hoverPreview.Resolve(computed, panel?.Address ?? 0,
                isPanel && _dependencies.IsGruelingGauntletPassiveActive());

            lock (_snapshotLock)
            {
                _snapshotFound = found;
                _snapshotPreviews = computed;
            }
        }

        internal bool TryGetOptionPreview(out List<UltimatumPanelOptionPreview> previews)
        {
            lock (_snapshotLock)
            {
                previews = _snapshotPreviews;
                return _snapshotFound;
            }
        }

        internal bool TryProbeHoverDuringClick(bool allowWhenPaused, Func<bool> canClick, Action<bool, Vector2> handleChoices)
        {
            if (_dependencies.Automation.Settings.ShowUltimatumOptionOverlay?.Value != true)
                Refresh();
            return _hoverPreview.TryProbeDuringClick(allowWhenPaused, canClick, handleChoices, previews =>
            {
                lock (_snapshotLock)
                {
                    _snapshotFound = previews.Count > 0;
                    _snapshotPreviews = previews;
                }
            });
        }

        internal bool TryGetGroundLabel(RectangleF window, out LabelOnGround? label)
            => TryGetActiveGroundLabel(window, out label);

        internal string ReadProbedModifier(long panelAddress, Element element)
            => _hoverPreview.ReadProbedModifier(panelAddress, element);

        private bool TryGetGroundLabelOptionPreviewCached(RectangleF windowArea, out List<UltimatumPanelOptionPreview> previews)
        {
            // The 50ms label cache returns a fresh List reference when its window expires, so re-scanning only on a reference change keeps the ground-label scan from running on every refresh tick when the labels are unchanged.
            IReadOnlyList<LabelOnGround>? labels = _dependencies.Automation.CachedLabels?.Value;
            if (!ReferenceEquals(labels, _groundPreviewLabelsSource))
            {
                _groundPreviewLabelsSource = labels;
                _cachedGroundPreviewFound = TryGetGroundLabelOptionPreview(windowArea, out List<UltimatumPanelOptionPreview> freshPreviews);
                _cachedGroundPreviews = freshPreviews;
            }

            if (!_cachedGroundPreviewFound)
            {
                previews = [];
                return false;
            }

            previews = _cachedGroundPreviews!;
            return true;
        }

        private RectangleF ResolveWindowArea()
            => GameWindowRectResolver.Resolve(_dependencies.Automation.GameController);

        private bool TryGetPanelOptionPreview(UltimatumPanel panelObj, out List<UltimatumPanelOptionPreview> previews)
        {
            previews = [];
            UltimatumAutomationServiceDependencies automation = _dependencies.Automation;

            bool isGruelingGauntletActive = _dependencies.IsGruelingGauntletPassiveActive();
            if (!UltimatumPanelChoiceCollector.TryCollectCandidates(
                    panelObj,
                    automation.Settings.GetUltimatumModifierPriority(),
                    isGruelingGauntletActive,
                    logFailures: false,
                    message => automation.DebugLog(() => message),
                    out List<UltimatumPanelChoiceCandidate> candidates)
                || candidates.Count == 0)
                return false;

            UltimatumGruelingPanelDecision decision = UltimatumGruelingPanelDecisionEngine.Resolve(
                candidates,
                isGruelingGauntletActive,
                automation.Settings.ShouldTakeRewardForGruelingGauntletModifier,
                automation.Settings.IsUltimatumTakeRewardButtonClickEnabled());

            if (automation.ShouldCaptureUltimatumDebug())
            {
                automation.PublishUltimatumDebug(new UltimatumDebugEvent("OverlayPreview", "PanelPreview", true, isGruelingGauntletActive)
                {
                    HasSaturatedChoice = decision.Saturation.HasSaturatedChoice,
                    SaturatedModifier = decision.Saturation.SaturatedModifier,
                    ShouldTakeReward = decision.Saturation.ShouldTakeReward,
                    Action = decision.Saturation.Action.ToString(),
                    CandidateCount = candidates.Count,
                    SaturatedCandidateCount = decision.Saturation.SaturatedCandidateCount,
                    BestModifier = decision.BestModifier,
                    BestPriority = decision.BestPriority,
                    Notes = "Snapshot published from overlay preview polling"
                });
            }

            foreach (UltimatumPanelChoiceCandidate candidate in candidates)
            {
                if (!candidate.ChoiceElement.IsValid)
                    continue;

                RectangleF rect = candidate.ChoiceElement.GetClientRect();
                if (rect.Width <= 0 || rect.Height <= 0)
                    continue;

                bool isSelected = decision.HasBestChoice && ReferenceEquals(candidate.ChoiceElement, decision.BestChoiceElement);
                previews.Add(new UltimatumPanelOptionPreview(rect, candidate.ChoiceElement, candidate.ModifierName, candidate.PriorityIndex, isSelected));
            }

            return previews.Count > 0;
        }

        private bool TryGetGroundLabelOptionPreview(RectangleF windowArea, out List<UltimatumPanelOptionPreview> previews)
        {
            previews = [];
            if (!TryGetActiveGroundLabel(windowArea, out LabelOnGround? ultimatumLabel) || ultimatumLabel == null)
                return false;

            List<(Element OptionElement, string ModifierName)> options = UltimatumUiTreeResolver.GetUltimatumOptions(ultimatumLabel);
            if (options.Count == 0)
                return false;

            IReadOnlyList<string> priorities = _dependencies.Automation.Settings.GetUltimatumModifierPriority();
            if (!UltimatumGroundOptionCollector.TryCollectCandidates(
                    options,
                    priorities,
                    includeSaturation: false,
                    logFailures: false,
                    _ => { },
                    out List<UltimatumGroundOptionCandidate> candidates))
            {
                return false;
            }

            UltimatumGruelingGroundDecision decision = UltimatumGruelingGroundDecisionEngine.Resolve(
                candidates,
                isGruelingGauntletActive: false,
                static _ => false,
                canClickTakeReward: false);

            for (int i = 0; i < candidates.Count; i++)
            {
                UltimatumGroundOptionCandidate candidate = candidates[i];

                RectangleF rect = candidate.OptionElement.GetClientRect();
                if (rect.Width <= 0 || rect.Height <= 0)
                    continue;

                bool isSelected = decision.HasBestChoice && ReferenceEquals(candidate.OptionElement, decision.BestChoiceElement);
                previews.Add(new UltimatumPanelOptionPreview(rect, candidate.OptionElement, candidate.ModifierName, candidate.PriorityIndex, isSelected));
            }

            return previews.Count > 0;
        }

        private bool TryGetActiveGroundLabel(RectangleF windowArea, out LabelOnGround? ultimatumLabel)
        {
            ultimatumLabel = null;

            List<LabelOnGround>? labels = _dependencies.Automation.CachedLabels?.Value;
            if (labels == null || labels.Count == 0)
                return false;

            for (int i = 0; i < labels.Count; i++)
            {
                LabelOnGround? label = labels[i];
                if (label == null)
                    continue;
                if (!LabelGeometry.TryGetLabelRectOnScreen(label, windowArea, out _))
                    continue;
                if (!UltimatumLabelMath.IsUltimatumLabel(label))
                    continue;

                ultimatumLabel = label;
                return true;
            }

            return false;
        }
    }
}
