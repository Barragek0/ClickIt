namespace ClickIt.Features.Click.Selection
{
    internal readonly record struct OnscreenMechanicPathingBlockerDependencies(
        ClickItSettings Settings,
        AltarAutomationService? AltarAutomation,
        IVisibleMechanicQueryPort VisibleMechanics,
        ClickDebugPublicationService ClickDebugPublisher);

    internal sealed class OnscreenMechanicPathingBlocker(OnscreenMechanicPathingBlockerDependencies dependencies)
    {
        private readonly OnscreenMechanicPathingBlockerDependencies _dependencies = dependencies;

        internal bool ShouldAvoidOffscreenPathfindingBecauseOnscreenMechanicIsClickable()
        {
            bool prioritizeOnscreen = _dependencies.Settings.PrioritizeOnscreenClickableMechanicsOverPathfinding?.Value == true;
            bool shouldEvaluateOnscreenMechanicChecks = OffscreenPathingMath.ShouldEvaluateOnscreenMechanicChecks(
                prioritizeOnscreen,
                _dependencies.Settings.ClickShrines.Value,
                _dependencies.Settings.ClickLostShipmentCrates.Value,
                SettlersClickFlags.From(_dependencies.Settings).AnyEnabled,
                _dependencies.Settings.ClickEaterAltars.Value,
                _dependencies.Settings.ClickExarchAltars.Value,
                _dependencies.Settings.ClickUltimatumCursedCurrency.Value);
            if (!shouldEvaluateOnscreenMechanicChecks)
                return false;

            bool hasClickableAltars = _dependencies.AltarAutomation?.HasClickableAltars() == true;
            bool hasClickableShrine = _dependencies.VisibleMechanics.HasClickableShrine();
            VisibleMechanicAvailabilitySnapshot visibleMechanicAvailability = _dependencies.VisibleMechanics.GetVisibleMechanicAvailabilitySnapshot();

            bool shouldAvoid = OffscreenPathingMath.ShouldPrioritizeOnscreenMechanicsOverOffscreenPathing(
                prioritizeOnscreen,
                hasClickableAltars,
                hasClickableShrine,
                visibleMechanicAvailability.HasLostShipment,
                visibleMechanicAvailability.HasSettlers,
                visibleMechanicAvailability.HasCursedCurrency);

            if (shouldAvoid)
                _dependencies.ClickDebugPublisher.PublishClickFlowDebugStage(
        "OffscreenPathingBlocked",
        $"onscreen clickable mechanic detected (altar={hasClickableAltars}, shrine={hasClickableShrine}, lost={visibleMechanicAvailability.HasLostShipment}, settlers={visibleMechanicAvailability.HasSettlers}, cursedCurrency={visibleMechanicAvailability.HasCursedCurrency})");


            return shouldAvoid;
        }
    }
}
