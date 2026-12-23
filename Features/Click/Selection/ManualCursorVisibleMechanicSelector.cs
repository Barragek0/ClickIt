namespace ClickIt.Features.Click.Selection
{
    internal readonly record struct ManualCursorVisibleMechanicSelection(
        Entity? Entity,
        string? SettlersMechanicId,
        bool IsShrine,
        bool IsCursedCurrency = false);

    internal readonly record struct ManualCursorVisibleMechanicSelectorDependencies(
        GameController GameController,
        IVisibleMechanicRuntimePort VisibleMechanics,
        ClickLabelInteractionService LabelInteraction);

    internal sealed class ManualCursorVisibleMechanicSelector(ManualCursorVisibleMechanicSelectorDependencies dependencies)
    {
        private readonly ManualCursorVisibleMechanicSelectorDependencies _dependencies = dependencies;

        internal bool TryClick(Vector2 cursorAbsolute, Vector2 windowTopLeft, Func<string?, Entity?, bool>? allowCandidate = null)
        {
            float bestDistanceSq = float.MaxValue;
            ManualCursorVisibleMechanicSelection? selected = null;

            Entity? shrine = _dependencies.VisibleMechanics.ResolveShrineNearCursor(cursorAbsolute, windowTopLeft);
            if (shrine != null && TryProjectEntityScreenPosition(_dependencies.GameController, shrine, out Vector2 shrineClickPos))
            {
                TrySelectCandidate(
                    cursorAbsolute,
                    shrineClickPos + windowTopLeft,
                    shrine,
                    settlersMechanicId: null,
                    isShrine: true,
                    isCursedCurrency: false,
                    ref bestDistanceSq,
                    ref selected);
            }

            VisibleMechanicSelectionSnapshot visibleMechanicSelection = _dependencies.VisibleMechanics.GetVisibleMechanicSelectionSnapshot();
            if (visibleMechanicSelection.LostShipment.HasValue)
            {
                LostShipmentCandidate candidate = visibleMechanicSelection.LostShipment.Value;
                TrySelectCandidate(
                    cursorAbsolute,
                    candidate.ClickPosition,
                    candidate.Entity,
                    settlersMechanicId: null,
                    isShrine: false,
                    isCursedCurrency: false,
                    ref bestDistanceSq,
                    ref selected);
            }

            if (visibleMechanicSelection.Settlers.HasValue)
            {
                SettlersOreCandidate candidate = visibleMechanicSelection.Settlers.Value;
                TrySelectCandidate(
                    cursorAbsolute,
                    candidate.ClickPosition,
                    candidate.Entity,
                    candidate.MechanicId,
                    isShrine: false,
                    isCursedCurrency: false,
                    ref bestDistanceSq,
                    ref selected);
            }

            if (visibleMechanicSelection.CursedCurrency.HasValue)
            {
                CursedCurrencyCandidate candidate = visibleMechanicSelection.CursedCurrency.Value;
                TrySelectCandidate(
                    cursorAbsolute,
                    candidate.ClickPosition,
                    candidate.Entity,
                    settlersMechanicId: null,
                    isShrine: false,
                    isCursedCurrency: true,
                    ref bestDistanceSq,
                    ref selected);
            }

            if (!selected.HasValue)
                return false;

            ManualCursorVisibleMechanicSelection resolvedSelection = selected.Value;
            string? selectedMechanic = resolvedSelection.IsShrine ? MechanicIds.Shrines
                : resolvedSelection.IsCursedCurrency ? MechanicIds.UltimatumCursedCurrency
                : resolvedSelection.SettlersMechanicId ?? MechanicIds.LostShipment;
            if (allowCandidate?.Invoke(selectedMechanic, resolvedSelection.Entity) == false)
                return false;
            bool clicked = _dependencies.LabelInteraction.PerformManualCursorInteraction(
                cursorAbsolute,
                !resolvedSelection.IsShrine && SettlersMechanicPolicy.RequiresHoldClick(resolvedSelection.SettlersMechanicId),
                clientClickPosition: cursorAbsolute - windowTopLeft,
                canDispatchClick: resolvedSelection.IsShrine
                    ? () => ShrineService.IsClickableShrineCandidate(resolvedSelection.Entity)
                    : resolvedSelection.IsCursedCurrency
                    ? () => _dependencies.VisibleMechanics.CanClickCursedCurrency(
                        resolvedSelection.Entity,
                        ManualCursorSelectionMath.GetCursorAbsolutePosition(),
                        ManualCursorSelectionMath.TargetSnapDistancePx)
                    : null);

            if (!clicked)
                return false;

            if (resolvedSelection.IsShrine)
            {
                _dependencies.VisibleMechanics.HandleSuccessfulShrineClick(resolvedSelection.Entity);
                return true;
            }

            if (resolvedSelection.IsCursedCurrency)
            {
                _dependencies.VisibleMechanics.HandleSuccessfulMechanicEntityClick(resolvedSelection.Entity);
                return true;
            }

            _dependencies.VisibleMechanics.HandleSuccessfulMechanicEntityClick(resolvedSelection.Entity);
            return true;
        }

        private static void TrySelectCandidate(
            Vector2 cursorAbsolute,
            Vector2 clickPosition,
            Entity? entity,
            string? settlersMechanicId,
            bool isShrine,
            bool isCursedCurrency,
            ref float bestDistanceSq,
            ref ManualCursorVisibleMechanicSelection? selected)
        {
            const float snapDistance = ManualCursorSelectionMath.TargetSnapDistancePx;
            float distanceSquared = Vector2.DistanceSquared(cursorAbsolute, clickPosition);
            if (!(distanceSquared <= snapDistance * snapDistance) || distanceSquared >= bestDistanceSq)
                return;

            bestDistanceSq = distanceSquared;
            selected = new ManualCursorVisibleMechanicSelection(entity, settlersMechanicId, isShrine, isCursedCurrency);
        }

        private static bool TryProjectEntityScreenPosition(GameController gameController, Entity entity, out Vector2 clickPosition)
            => EntityScreenProjection.TryProjectEntityScreen(gameController, entity, out clickPosition);
    }
}
