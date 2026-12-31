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
        Func<GameController?, (bool Allowed, string? Reason)>? canDispatchRitualInput = null)
    {
        private readonly InteractionExecutor _interactionExecutor = interactionExecutor;

        internal object ElementLock { get; } = new();

        private bool CanDispatch(GameController? controller, bool allowWhenHotkeyInactive, bool allowWhenPaused,
            bool portalScrollClick, bool avoidCursorMove, Func<bool>? additionalCheck, bool ritualWindowClick = false, Action<string>? reportFailure = null)
        {
            bool Require(bool condition, string reason)
            {
                if (!condition) reportFailure?.Invoke(reason);
                return condition;
            }
            if (!Require(isInputAvailable?.Invoke() != false, "plugin input unavailable or disabled")
                || !Require(isGameForeground(controller), "game is not in the foreground")
                || !Require(portalScrollClick || isPortalWaiting?.Invoke() != true, "portal input is pending")
                || !Require(portalScrollClick || !allowWhenHotkeyInactive || !avoidCursorMove || canDispatchManualInput?.Invoke() != false, "manual input authority rejected dispatch")) return false;
            if (ritualWindowClick)
            {
                if (!Require(!allowWhenHotkeyInactive && !portalScrollClick && !allowWhenPaused, "invalid Ritual input flags")) return false;
                var ritual = canDispatchRitualInput?.Invoke(controller);
                if (!Require(ritual?.Allowed == true, ritual?.Reason ?? "Ritual input authority unavailable")) return false;
            }
            else if (!Require(allowWhenHotkeyInactive || portalScrollClick || canDispatchAutomaticInput?.Invoke(controller, allowWhenPaused) != false, "automatic input authority rejected dispatch")) return false;
            return Require(allowWhenHotkeyInactive || isAutomaticInputActive?.Invoke() != false, "automatic click key state is inactive")
                && additionalCheck?.Invoke() != false;
        }

        internal bool PerformGuardedClick(Vector2 point, GameController? controller, IntervalKind interval, Func<Element?, bool> validate,
            bool allowWhenHotkeyInactive, Func<bool>? canDispatchClick = null, Func<bool>? finalDispatchCheck = null, bool pollHoverImmediately = false)
        {
            using (LockManager.AcquireStatic(ElementLock))
                return isPortalWaiting?.Invoke() != true && _interactionExecutor.PerformClick(point, gameController: controller, allowWhenHotkeyInactive: allowWhenHotkeyInactive, interval: interval, validateSettledHover: validate,
                    canDispatchClick: () => CanDispatch(controller, allowWhenHotkeyInactive, false, false, false, canDispatchClick),
                    finalDispatchCheck: finalDispatchCheck, pollHoverImmediately: pollHoverImmediately);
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
            bool controlLeftClick = false, Action<string>? reportFailure = null)
        {
            using (LockManager.AcquireStatic(ElementLock))
            {
                if (!portalScrollClick && isPortalWaiting?.Invoke() == true)
                { reportFailure?.Invoke("portal input is pending"); return false; }
                bool Check()
                {
                    return CanDispatch(controller, allowWhenHotkeyInactive, allowWhenPaused, portalScrollClick, avoidCursorMove,
                        canDispatchClick, ritualWindowClick, reportFailure);
                }
                return _interactionExecutor.PerformClick(clickPos, expectedElement, controller, forceUiHoverVerification, allowWhenHotkeyInactive, avoidCursorMove, interval, validateSettledHover, allowWhenPaused,
                    Check, finalDispatchCheck, ritualWindowClick: ritualWindowClick, controlLeftClick: controlLeftClick, reportFailure: reportFailure);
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
