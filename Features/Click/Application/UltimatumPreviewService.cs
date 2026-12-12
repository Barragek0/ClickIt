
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
        private readonly UltimatumHoverPreview _hoverPreview = new(dependencies.Automation);

        private bool IsPreviewRequested()
            => _dependencies.Automation.Settings.ShowUltimatumOptionOverlay?.Value == true
                || _dependencies.Automation.Settings.IsInitialUltimatumClickEnabled()
                || _dependencies.Automation.Settings.IsOtherUltimatumClickEnabled();

        internal void Refresh(RectangleF? windowArea = null)
        {
            if (!IsPreviewRequested())
            {
                ClearPreview();
                return;
            }

            RectangleF area = windowArea ?? ResolveWindowArea();
            List<UltimatumPanelOptionPreview> computed;
            bool found;
            UltimatumPanel? panel = null;
            bool isPanel = !HostGame.IsPoE2 && UltimatumPanelUiQuery.TryGetVisiblePanel(
                    _dependencies.Automation.GameController, logFailures: false, static _ => { }, out panel)
                && panel != null;
            if (isPanel && panel != null)
                found = TryGetPanelOptionPreview(panel, out computed);
            else
                found = TryGetGroundLabelOptionPreview(area, out computed);

            computed = _hoverPreview.Resolve(computed, panel?.Address ?? 0,
                isPanel && _dependencies.IsGruelingGauntletPassiveActive());

            lock (_snapshotLock)
            {
                _snapshotFound = found;
                _snapshotPreviews = computed;
            }
        }

        private void ClearPreview()
        {
            List<UltimatumPanelOptionPreview> empty;
            lock (_snapshotLock)
            {
                if (!_snapshotFound && _snapshotPreviews.Count == 0)
                    return;

                _snapshotFound = false;
                _snapshotPreviews = empty = [];
            }

            _hoverPreview.Resolve(empty, 0, preserveSelection: false);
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
            if (!IsPreviewRequested())
            {
                ClearPreview();
                return false;
            }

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

            candidates.RemoveAll(candidate => !IsDrawableOption(candidate.ChoiceElement));
            UltimatumGruelingDecision decision = UltimatumGruelingPanelDecisionEngine.Resolve(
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
                if (!candidate.ChoiceElement.IsValid || !IsOptionVisible(candidate.ChoiceElement))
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

            candidates.RemoveAll(candidate => !IsDrawableOption(candidate.OptionElement));
            UltimatumGruelingDecision decision = UltimatumGruelingGroundDecisionEngine.Resolve(
                candidates,
                isGruelingGauntletActive: false,
                static _ => false,
                canClickTakeReward: false);

            for (int i = 0; i < candidates.Count; i++)
            {
                UltimatumGroundOptionCandidate candidate = candidates[i];
                if (!candidate.OptionElement.IsValid || !IsOptionVisible(candidate.OptionElement))
                    continue;

                RectangleF rect = candidate.OptionElement.GetClientRect();
                if (rect.Width <= 0 || rect.Height <= 0)
                    continue;

                bool isSelected = decision.HasBestChoice && ReferenceEquals(candidate.OptionElement, decision.BestChoiceElement);
                previews.Add(new UltimatumPanelOptionPreview(rect, candidate.OptionElement, candidate.ModifierName, candidate.PriorityIndex, isSelected));
            }

            return previews.Count > 0;
        }

        private static bool IsOptionVisible(Element optionElement)
            => DynamicAccess.TryReadBool(optionElement, DynamicAccessProfiles.IsVisible, out bool isVisible)
                ? isVisible
                : optionElement.IsVisible;

        private static bool IsDrawableOption(Element element)
        {
            if (!element.IsValid || !IsOptionVisible(element))
                return false;
            RectangleF rect = element.GetClientRect();
            return rect.Width > 0 && rect.Height > 0;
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
                if (!UltimatumLabelMath.IsUltimatumLabel(label))
                    continue;
                if (!LabelGeometry.TryGetLabelRectOnScreen(label, windowArea, out _))
                    continue;

                ultimatumLabel = label;
                return true;
            }

            return false;
        }
    }
}
