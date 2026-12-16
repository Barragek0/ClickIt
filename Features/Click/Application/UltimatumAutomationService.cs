
namespace ClickIt.Features.Click.Application
{
    internal sealed record UltimatumAutomationServiceDependencies(
        ClickItSettings Settings,
        GameController GameController,
        TimeCache<List<LabelOnGround>> CachedLabels,
        Func<string, bool> EnsureCursorInsideGameWindowForClick,
        Func<Vector2, string, bool> IsClickableInEitherSpace,
        Action<Func<string>> DebugLog,
        Func<Vector2, Element?, bool, bool, bool> PerformClick,
        Action RecordClickInterval,
        Func<bool> ShouldCaptureUltimatumDebug,
        Action<UltimatumDebugEvent> PublishUltimatumDebug,
        object? CursorInteractionLock = null,
        Func<Action, bool>? DispatchInput = null,
        Func<bool>? HasVisibleWaveRewardChest = null);

    internal sealed class UltimatumAutomationService
    {
        private const int UltimatumChoiceToBeginDelayMs = 150;
        private const int UltimatumPostBeginDelayMs = 60;
        private const int UltimatumPostBeginAdditionalClickDelayMs = 200;
        private static readonly HashSet<string> RewardDependentWagers = new(StringComparer.OrdinalIgnoreCase)
        {
            "Wager of Rarity", "Wager of Rerolling", "Wager of the Present", "Wager of the Future"
        };

        internal static bool IsRewardDependentWager(string name) => RewardDependentWagers.Contains(name);

        private readonly UltimatumAutomationServiceDependencies _dependencies;
        private readonly UltimatumGruelingGauntletDetector _gruelingGauntletDetector = new();
        private readonly UltimatumPanelAutomationService _panelAutomationService;
        private readonly UltimatumPreviewService _previewService;

        public UltimatumAutomationService(UltimatumAutomationServiceDependencies dependencies)
        {
            _dependencies = dependencies;
            _previewService = new UltimatumPreviewService(new UltimatumPreviewServiceDependencies(
                dependencies,
                IsGruelingGauntletPassiveActive));
            _panelAutomationService = new UltimatumPanelAutomationService(new UltimatumPanelAutomationServiceDependencies(
                dependencies,
                (element, point, outside, rejected, log, paused) => TryClickElement(element, point, outside, rejected, log, paused),
                IsGruelingGauntletPassiveActive,
                GetGruelingGauntletDetectionForDebug,
                ReadProbedModifier: _previewService.ReadProbedModifier));
        }

        public bool TryGetOptionPreview(out List<UltimatumPanelOptionPreview> previews)
            => _previewService.TryGetOptionPreview(out previews);

        public void RefreshUltimatumPreview()
            => _previewService.Refresh();

        internal bool TryProbeHoverDuringClick(bool allowWhenPaused, Func<bool> canClick)
            => _previewService.TryProbeHoverDuringClick(allowWhenPaused, canClick, (panelVisible, topLeft) =>
            {
                if (panelVisible)
                    TryHandlePanelUi(topLeft);
                else if (_previewService.TryGetGroundLabel(GameWindowRectResolver.Resolve(_dependencies.GameController), out LabelOnGround? label) && label != null)
                    TryClickPreferredModifier(label, topLeft, allowWhenPaused: HostGame.IsPoE2 && allowWhenPaused);
            });

        public bool TryHandlePanelUi(Vector2 windowTopLeft)
            => !HostGame.IsPoE2 && _panelAutomationService.TryHandlePanelUi(windowTopLeft);

        public bool TryClickPreferredModifier(LabelOnGround label, Vector2 windowTopLeft, bool allowWhenHotkeyInactive = false, bool allowWhenPaused = false)
        {
            if (label == null)
            {
                _dependencies.DebugLog(() => "[TryClickPreferredUltimatumModifier] Label was null.");
                return PublishInitialFailure("InitialLabelNull", "Label was null");
            }

            bool clickInitialUltimatum = _dependencies.Settings.IsInitialUltimatumClickEnabled();
            bool clickOtherUltimatum = _dependencies.Settings.IsOtherUltimatumClickEnabled();

            if (!clickInitialUltimatum)
            {
                _dependencies.DebugLog(() => "[TryClickPreferredUltimatumModifier] Disabled by settings.");
                return PublishInitialFailure("InitialDisabled", "Initial ultimatum click setting disabled");
            }

            if (HostGame.IsPoE2 && _dependencies.HasVisibleWaveRewardChest?.Invoke() == true)
                return PublishInitialFailure("InitialWaveChestPending", "A visible Wave Reward Chest takes priority");

            string labelPath = UltimatumLabelMath.TryGetLabelItemPath(label, out string resolvedLabelPath)
                ? resolvedLabelPath
                : string.Empty;
            ulong labelAddress = UltimatumLabelMath.GetLabelElementAddress(label);
            _dependencies.DebugLog(() => $"[TryClickPreferredUltimatumModifier] Entered. ClickInitialUltimatum={clickInitialUltimatum}, ClickUltimatumChoices={clickOtherUltimatum}, Path='{labelPath}', LabelAddr=0x{labelAddress:X}");

            if (!UltimatumLabelMath.IsUltimatumLabel(label))
            {
                _dependencies.DebugLog(() => "[TryClickPreferredUltimatumModifier] Label is not Ultimatum interactable path.");
                return PublishInitialFailure("InitialNotUltimatum", "Label path is not ultimatum interactable");
            }

            List<string> diagnostics = new(16);
            List<(Element OptionElement, string ModifierName)> options = UltimatumUiTreeResolver.GetUltimatumOptions(label, diagnostics);
            for (int i = 0; i < options.Count; i++)
            {
                var option = options[i];
                string probed = _previewService.ReadProbedModifier(0, option.OptionElement);
                if (probed.Length > 0)
                    options[i] = (option.OptionElement, probed);
            }
            LogDiagnostics("[TryClickPreferredUltimatumModifier]", diagnostics);

            if (options.Count == 0)
            {
                _dependencies.DebugLog(() => "[TryClickPreferredUltimatumModifier] No Ultimatum options found in UI tree.");
                return PublishInitialFailure("InitialNoOptions", "No options discovered from ultimatum label tree");
            }

            if (HostGame.IsPoE2 && (options.Count != 3 || options.AsValueEnumerable().Any(static option =>
                    !DynamicAccess.TryReadBool(option.OptionElement, DynamicAccessProfiles.IsVisible, out bool visible) || !visible)))
                return PublishInitialFailure("InitialIncompleteOptions", "Expected three visible Ultimatum choices", options.Count);

            if (HostGame.IsPoE2 && _dependencies.Settings.ProtectUltimatumRewardsFromWagers?.Value != false)
            {
                string? wager = options.AsValueEnumerable().Select(static option => option.ModifierName).FirstOrDefault(IsRewardDependentWager);
                if (wager != null)
                    return PublishInitialFailure("InitialRewardWager", $"Reward-dependent wager offered: {wager}", options.Count);
            }

            IReadOnlyList<string> priorities = _dependencies.Settings.GetUltimatumModifierPriority();

            if (IsGruelingGauntletPassiveActive())
            {
                UltimatumGroundOptionCollector.TryCollectCandidates(
                    options,
                    priorities,
                    includeSaturation: true,
                    logFailures: true,
                    message => _dependencies.DebugLog(() => message),
                    out List<UltimatumGroundOptionCandidate> candidates);

                UltimatumGruelingDecision decision = UltimatumGruelingGroundDecisionEngine.Resolve(
                    candidates,
                    isGruelingGauntletActive: true,
                    _dependencies.Settings.ShouldTakeRewardForGruelingGauntletModifier,
                    _dependencies.Settings.IsUltimatumTakeRewardButtonClickEnabled());
                _dependencies.DebugLog(() => $"[TryClickPreferredUltimatumModifier] Grueling Gauntlet action={decision.Saturation.Action}, saturatedModifier='{decision.Saturation.SaturatedModifier}', shouldTakeReward={decision.Saturation.ShouldTakeReward}");

                bool clickedBegin = TryClickBeginButton(label, windowTopLeft, allowWhenHotkeyInactive);
                _dependencies.PublishUltimatumDebug(new UltimatumDebugEvent("InitialGruelingHandled", "InitialLabel", false, true)
                {
                    HasSaturatedChoice = decision.Saturation.HasSaturatedChoice,
                    SaturatedModifier = decision.Saturation.SaturatedModifier,
                    ShouldTakeReward = decision.Saturation.ShouldTakeReward,
                    Action = decision.Saturation.Action.ToString(),
                    CandidateCount = options.Count,
                    SaturatedCandidateCount = decision.Saturation.SaturatedCandidateCount,
                    ClickedChoice = false,
                    ClickedConfirm = clickedBegin,
                    ClickedTakeRewards = false,
                    Notes = clickedBegin ? "Clicked begin/confirm path on initial label" : "Begin/confirm click failed on initial label"
                });
                return clickedBegin;
            }

            if (!UltimatumGroundOptionCollector.TryCollectCandidates(
                    options,
                    priorities,
                    includeSaturation: false,
                    logFailures: true,
                    message => _dependencies.DebugLog(() => message),
                    out List<UltimatumGroundOptionCandidate> rankedCandidates))
            {
                _dependencies.DebugLog(() => "[TryClickPreferredUltimatumModifier] No valid Ultimatum options were eligible.");
                _dependencies.PublishUltimatumDebug(new UltimatumDebugEvent("InitialNoPriorityCandidate", "InitialLabel", false, false)
                {
                    CandidateCount = options.Count,
                    Notes = "No candidate matched ultimatum priority table"
                });
                return false;
            }

            if (HostGame.IsPoE2 && (rankedCandidates.Count != 3
                    || rankedCandidates.AsValueEnumerable().Any(static candidate => candidate.PriorityIndex == int.MaxValue)))
                return PublishInitialFailure("InitialIncompleteCandidates", "Not all three choices are valid and ranked", rankedCandidates.Count);

            _dependencies.DebugLog(() => $"[TryClickPreferredUltimatumModifier] Found {rankedCandidates.Count} ranked Ultimatum option(s).");

            UltimatumGruelingDecision bestDecision = UltimatumGruelingGroundDecisionEngine.Resolve(
                rankedCandidates,
                isGruelingGauntletActive: false,
                static _ => false,
                canClickTakeReward: false);

            if (rankedCandidates.AsValueEnumerable().Any(static candidate => candidate.ModifierName.StartsWith("Unknown Option ", StringComparison.Ordinal))
                || !bestDecision.HasBestChoice || bestDecision.BestChoiceElement == null)
            {
                _dependencies.DebugLog(() => "[TryClickPreferredUltimatumModifier] No candidate matched configured priorities.");
                _dependencies.PublishUltimatumDebug(new UltimatumDebugEvent("InitialNoPriorityCandidate", "InitialLabel", false, false)
                {
                    CandidateCount = options.Count,
                    Notes = "No candidate matched ultimatum priority table"
                });
                return false;
            }

            Element bestOption = bestDecision.BestChoiceElement;
            string bestModifier = bestDecision.BestModifier;
            int bestIndex = bestDecision.BestPriority;

            bool clicked = TryClickElement(
                bestOption,
                windowTopLeft,
                "[TryClickPreferredUltimatumModifier] Skipping click - cursor outside PoE window",
                $"[TryClickPreferredUltimatumModifier] Rejected by clickable-area check. best='{bestModifier}',",
                $"[TryClickPreferredUltimatumModifier] Clicking '{bestModifier}' (priority index {bestIndex}) at", allowWhenPaused: allowWhenPaused, allowWhenHotkeyInactive: allowWhenHotkeyInactive);

            if (!clicked)
            {
                _dependencies.PublishUltimatumDebug(new UltimatumDebugEvent("InitialChoiceClickFailed", "InitialLabel", false, false)
                {
                    CandidateCount = options.Count,
                    BestModifier = bestModifier,
                    BestPriority = bestIndex,
                    ClickedChoice = false,
                    Notes = "Preferred choice click failed"
                });
                return false;
            }

            ClickPipelineTiming.Sleep(UltimatumChoiceToBeginDelayMs);
            bool clickedBeginButton = TryClickBeginButton(label, windowTopLeft, allowWhenHotkeyInactive, allowWhenPaused);
            _dependencies.PublishUltimatumDebug(new UltimatumDebugEvent("InitialHandled", "InitialLabel", false, false)
            {
                CandidateCount = options.Count,
                BestModifier = bestModifier,
                BestPriority = bestIndex,
                ClickedChoice = true,
                ClickedConfirm = clickedBeginButton,
                Notes = clickedBeginButton ? "Clicked preferred choice and begin" : "Choice clicked but begin click failed"
            });
            return clickedBeginButton;
        }

        private bool TryClickElement(Element element, Vector2 windowTopLeft, string outsideWindowLog, string rejectedClickableAreaLogPrefix, string clickLog, bool allowWhenPaused = false, bool allowWhenHotkeyInactive = false)
        {
            if (allowWhenPaused && !HostGame.IsPoE2 ? !_dependencies.Settings.IsOtherUltimatumClickEnabled() : !_dependencies.Settings.IsInitialUltimatumClickEnabled())
                return false;
            if (HostGame.IsPoE2 && _dependencies.HasVisibleWaveRewardChest?.Invoke() == true)
                return false;
            RectangleF rect = element.GetClientRect();

            return UltimatumElementClickExecutor.TryClickElement(
                rect,
                element,
                windowTopLeft,
                outsideWindowLog,
                rejectedClickableAreaLogPrefix,
                clickLog,
                _dependencies.EnsureCursorInsideGameWindowForClick,
                _dependencies.IsClickableInEitherSpace,
                message => _dependencies.DebugLog(() => message),
                (clickPos, clickElement, allowPaused) => _dependencies.PerformClick(clickPos, clickElement, allowPaused, allowWhenHotkeyInactive),
                _dependencies.RecordClickInterval,
                allowWhenPaused);
        }

        private bool PublishInitialFailure(string stage, string notes, int candidateCount = 0)
        {
            _dependencies.PublishUltimatumDebug(new UltimatumDebugEvent(
                stage,
                "InitialLabel",
                false,
                _dependencies.ShouldCaptureUltimatumDebug() && IsGruelingGauntletPassiveActive())
            {
                CandidateCount = candidateCount,
                Notes = notes
            });
            return false;
        }

        private bool TryClickBeginButton(LabelOnGround label, Vector2 windowTopLeft, bool allowWhenHotkeyInactive, bool allowWhenPaused = false)
        {
            List<string> diagnostics = new(8);
            Element? beginButton = UltimatumUiTreeResolver.GetUltimatumBeginButton(label, diagnostics);
            LogDiagnostics("[TryClickUltimatumBeginButton]", diagnostics);

            if (beginButton == null)
            {
                _dependencies.DebugLog(() => "[TryClickUltimatumBeginButton] Begin button not found.");
                return false;
            }

            if (!TryClickElement(beginButton, windowTopLeft, "[TryClickUltimatumBeginButton] Skipping click - cursor outside PoE window", "[TryClickUltimatumBeginButton] Rejected by clickable-area check.", "[TryClickUltimatumBeginButton] Clicking Begin at", allowWhenPaused: allowWhenPaused, allowWhenHotkeyInactive: allowWhenHotkeyInactive))
                return false;

            ClickPipelineTiming.Sleep(UltimatumPostBeginDelayMs + UltimatumPostBeginAdditionalClickDelayMs);
            return true;
        }

        private void LogDiagnostics(string prefix, List<string> diagnostics)
        {
            for (int i = 0; i < diagnostics.Count; i++)
            {
                string msg = diagnostics[i];
                _dependencies.DebugLog(() => $"{prefix} {msg}");
            }
        }

        private bool IsGruelingGauntletPassiveActive()
        {
            bool isActive = !HostGame.IsPoE2 && _gruelingGauntletDetector.IsActive(TryGetIngameData(_dependencies.GameController));
            UltimatumGruelingGauntletDetectionStore.Publish(isActive);
            return isActive;
        }

        private static object? TryGetIngameData(GameController? gameController)
        {
            if (!DynamicAccess.TryGetDynamicValue(gameController, DynamicAccessProfiles.IngameState, out object? ingameState)
                || ingameState == null)
                return null;

            return DynamicAccess.TryGetDynamicValue(ingameState, DynamicAccessProfiles.Data, out object? ingameData)
                ? ingameData
                : null;
        }

        private bool GetGruelingGauntletDetectionForDebug()
            => _dependencies.ShouldCaptureUltimatumDebug() && IsGruelingGauntletPassiveActive();

    }
}
