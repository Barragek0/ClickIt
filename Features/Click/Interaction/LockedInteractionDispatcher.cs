namespace ClickIt.Features.Click.Interaction
{
    internal sealed class LockedInteractionDispatcher(
        InteractionExecutor interactionExecutor,
        Func<GameController?, bool> isGameForeground,
        Func<bool>? isPortalWaiting = null,
        Func<bool>? isInputAvailable = null,
        Func<bool>? isAutomaticInputActive = null,
        Func<GameController?, bool, bool>? canDispatchAutomaticInput = null,
        Func<bool>? canDispatchManualInput = null,
        Func<GameController?, bool>? canDispatchRitualInput = null)
    {
        private readonly InteractionExecutor _interactionExecutor = interactionExecutor;

        internal object ElementLock { get; } = new();

        private bool CanDispatch(GameController? controller, bool allowWhenHotkeyInactive, bool allowWhenPaused,
            bool portalScrollClick, bool avoidCursorMove, Func<bool>? additionalCheck, bool ritualWindowClick = false)
            => isInputAvailable?.Invoke() != false && isGameForeground(controller)
                && (portalScrollClick || isPortalWaiting?.Invoke() != true)
                && (portalScrollClick || !allowWhenHotkeyInactive || !avoidCursorMove || canDispatchManualInput?.Invoke() != false)
                && (ritualWindowClick
                    ? !allowWhenHotkeyInactive && !portalScrollClick && !allowWhenPaused && canDispatchRitualInput?.Invoke(controller) == true
                    : allowWhenHotkeyInactive || portalScrollClick || canDispatchAutomaticInput?.Invoke(controller, allowWhenPaused) != false)
                && (allowWhenHotkeyInactive || isAutomaticInputActive?.Invoke() != false)
                && additionalCheck?.Invoke() != false;

        internal bool PerformGuardedClick(Vector2 point, GameController? controller, IntervalKind interval, Func<Element?, bool> validate,
            bool allowWhenHotkeyInactive, Func<bool>? canDispatchClick = null, Func<bool>? finalDispatchCheck = null)
        {
            using (LockManager.AcquireStatic(ElementLock))
                return isPortalWaiting?.Invoke() != true && _interactionExecutor.PerformClick(point, gameController: controller, allowWhenHotkeyInactive: allowWhenHotkeyInactive, interval: interval, validateSettledHover: validate,
                    canDispatchClick: () => CanDispatch(controller, allowWhenHotkeyInactive, false, false, false, canDispatchClick),
                    finalDispatchCheck: finalDispatchCheck);
        }

        internal bool PerformClick(
            Vector2 clickPos,
            Element? expectedElement,
            GameController? controller,
            bool forceUiHoverVerification = false,
            bool allowWhenHotkeyInactive = false,
            bool avoidCursorMove = false,
            IntervalKind interval = IntervalKind.Click,
            Func<Element?, bool>? validateSettledHover = null,
            bool allowWhenPaused = false,
            Func<bool>? canDispatchClick = null,
            bool portalScrollClick = false,
            Func<bool>? finalDispatchCheck = null,
            bool ritualWindowClick = false,
            bool controlLeftClick = false)
        {
            using (LockManager.AcquireStatic(ElementLock))
            {
                if (!portalScrollClick && isPortalWaiting?.Invoke() == true)
                    return false;
                return _interactionExecutor.PerformClick(clickPos, expectedElement, controller, forceUiHoverVerification, allowWhenHotkeyInactive, avoidCursorMove, interval, validateSettledHover, allowWhenPaused,
                    () => CanDispatch(controller, allowWhenHotkeyInactive, allowWhenPaused, portalScrollClick, avoidCursorMove, canDispatchClick, ritualWindowClick),
                    finalDispatchCheck, ritualWindowClick: ritualWindowClick, controlLeftClick: controlLeftClick);
            }
        }

        internal void PerformRitualHover(Vector2 point, GameController controller, Func<bool> canHover)
        {
            using (LockManager.AcquireStatic(ElementLock))
                _interactionExecutor.PerformRitualHover(point, controller,
                    () => CanDispatch(controller, false, false, false, false, canHover, ritualWindowClick: true));
        }

        internal bool PerformScroll(Vector2 position, GameController controller, int delta,
            Func<Element?, bool> validateHover, Func<bool> canDispatchScroll, Func<bool> finalDispatchCheck)
        {
            using (LockManager.AcquireStatic(ElementLock))
            {
                if (isPortalWaiting?.Invoke() == true)
                    return false;
                return _interactionExecutor.PerformScroll(position, controller, delta, validateHover,
                    () => CanDispatch(controller, false, false, false, false, canDispatchScroll), finalDispatchCheck);
            }
        }

        internal bool PerformHoldClick(
            Vector2 clickPos,
            Element? expectedElement,
            GameController? controller,
            bool forceUiHoverVerification = false,
            bool allowWhenHotkeyInactive = false,
            bool avoidCursorMove = false,
            Func<bool>? canDispatchClick = null,
            Func<bool>? finalDispatchCheck = null)
        {
            using (LockManager.AcquireStatic(ElementLock))
            {
                if (isPortalWaiting?.Invoke() == true)
                    return false;
                return _interactionExecutor.PerformClickAndHold(clickPos, expectedElement, controller, forceUiHoverVerification, allowWhenHotkeyInactive, avoidCursorMove,
                    () => CanDispatch(controller, allowWhenHotkeyInactive, false, false, avoidCursorMove, canDispatchClick), finalDispatchCheck);
            }
        }
    }
}
