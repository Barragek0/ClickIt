namespace ClickIt.Features.Click.Selection
{
    internal readonly record struct ManualCursorLabelInteractionHandlerDependencies(
        ClickItSettings Settings,
        AltarAutomationService? AltarAutomation,
        ClickLabelInteractionService LabelInteraction,
        ChestLootSettlementTracker ChestLootSettlement,
        PathfindingLabelSuppressionEvaluator PathfindingLabelSuppression,
        PathfindingService PathfindingService,
        UltimatumAutomationService? UltimatumAutomation,
        Func<bool>? HasOffscreenLoot = null);

    internal sealed class ManualCursorLabelInteractionHandler(ManualCursorLabelInteractionHandlerDependencies dependencies)
    {
        private readonly ManualCursorLabelInteractionHandlerDependencies _dependencies = dependencies;

        internal bool TryClickCandidate(
            LabelOnGround hoveredLabel,
            string? mechanicId,
            Vector2 cursorAbsolute,
            Vector2 windowTopLeft,
            IReadOnlyList<LabelOnGround>? allLabels)
        {
            if (hoveredLabel == null)
                return false;

            DynamicAccess.TryGetLabelItemOnGround(hoveredLabel, out Entity? hoveredItem);
            if (!ClickSafetyPolicy.IsWithinSearchRadius(_dependencies.Settings, hoveredItem))
                return false;

            if (hoveredItem != null && _dependencies.LabelInteraction.IsLockedDelveChest(hoveredItem)
                && !MechanicClassifier.HasVisibleDelveCompletionLabel(allLabels))
                return false;

            if (mechanicId == MechanicIds.Simulacrum
                && (_dependencies.LabelInteraction.HasClickableGroundLoot(allLabels, windowTopLeft)
                    || _dependencies.HasOffscreenLoot?.Invoke() == true))
                return false;

            // Altars are only ever clicked via the altar automation (which evaluates the top/bottom options). A hovered altar label must never fall through to the generic click - a blind click lands on a fixed label point (an arbitrary altar option), not the evaluated best choice.
            if (ClickLabelSelectionMath.IsAltarLabel(hoveredLabel))
            {
                return _dependencies.AltarAutomation?.TryClickManualCursorPreferredAltarOption(cursorAbsolute, windowTopLeft) == true;
            }

            if (_dependencies.LabelInteraction.TryHandleHarvestUpgrade(hoveredLabel, mechanicId, windowTopLeft,
                out bool readyToOpenUpgradedTree, out _, allowWhenHotkeyInactive: true)
                || _dependencies.LabelInteraction.TryCorruptEssence(hoveredLabel, mechanicId, windowTopLeft, allowWhenHotkeyInactive: true))
                return true;

            if (_dependencies.LabelInteraction.IsEssenceOpeningBlocked(hoveredLabel, mechanicId))
                return false;

            if (!HostGame.IsPoE2 && _dependencies.Settings.IsInitialUltimatumClickEnabled() && UltimatumLabelMath.IsUltimatumLabel(hoveredLabel))
                return _dependencies.UltimatumAutomation?.TryClickPreferredModifier(hoveredLabel, windowTopLeft, allowWhenHotkeyInactive: true) == true;

            (bool resolved, Vector2 clickPos) = _dependencies.LabelInteraction.TryResolveLabelClickPositionResult(hoveredLabel, mechanicId, windowTopLeft, allLabels);
            if (!resolved)
                return false;

            bool clicked = readyToOpenUpgradedTree
                ? _dependencies.LabelInteraction.PerformResolvedLabelInteraction(clickPos, hoveredLabel, mechanicId,
                    allowWhenHotkeyInactive: true, clientClickPosition: clickPos - windowTopLeft, allLabels: allLabels)
                : _dependencies.LabelInteraction.PerformManualCursorInteraction(cursorAbsolute,
                    SettlersMechanicPolicy.RequiresHoldClick(mechanicId), clientClickPosition: cursorAbsolute - windowTopLeft,
                    label: hoveredLabel, mechanicId: mechanicId, allLabels: allLabels);
            if (!clicked)
                return false;

            SuccessfulInteractionAftermathApplier.Apply(
                new SuccessfulInteractionAftermath(
                    Reason: "Successful manual cursor interaction",
                    ShouldClearPath: _dependencies.Settings.WalkTowardOffscreenLabels.Value,
                    PendingChestMechanicId: mechanicId,
                    PendingChestLabel: hoveredLabel,
                    ShouldRecordLeverClick: true),
                static _ => { },
                clearPath: _dependencies.PathfindingService.ClearLatestPath,
                markPendingChestOpenConfirmation: _dependencies.ChestLootSettlement.MarkPendingChestOpenConfirmation,
                recordLeverClick: _dependencies.PathfindingLabelSuppression.RecordLeverClick);

            return true;
        }
    }
}
