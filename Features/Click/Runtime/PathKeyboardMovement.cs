namespace ClickIt.Features.Click.Runtime
{
    internal enum PathMovementMode { Unreadable, Click, Keyboard }

    internal readonly record struct MovementShortcut(int Usage, Keys Key, Keys Modifier);
    internal readonly record struct MovementBindings(MovementShortcut Up, MovementShortcut Left, MovementShortcut Down, MovementShortcut Right);

    internal static class PathKeyboardMovement
    {
        internal static PathMovementMode ReadBindings(GameController controller, out MovementBindings bindings)
        {
            bindings = default;
#if CLICKIT_POE2
            try
            {
                var shortcuts = controller.IngameState?.ShortcutSettings?.Shortcuts;
                if (shortcuts == null || shortcuts.Count > 512)
                    return PathMovementMode.Unreadable;
                var movements = new List<MovementShortcut>(4);
                foreach (var shortcut in shortcuts)
                {
                    int usage = (int)shortcut.Usage;
                    if (usage is >= 0 and <= 3)
                        movements.Add(new MovementShortcut(usage, (Keys)(int)shortcut.MainKey, (Keys)(int)shortcut.Modifier));
                }
                return ResolveBindings(movements, out bindings);
            }
            catch
            {
                return PathMovementMode.Unreadable;
            }
#else
            return PathMovementMode.Click;
#endif
        }

        internal static PathMovementMode ResolveBindings(IReadOnlyList<MovementShortcut> shortcuts, out MovementBindings bindings)
        {
            bindings = default;
            if (!shortcuts.Any(s => s.Usage == 0))
                return PathMovementMode.Click;
            MovementShortcut[] selected = new MovementShortcut[4];
            for (int i = 0; i < selected.Length; i++)
            {
                var matches = shortcuts.Where(s => s.Usage == i).ToArray();
                if (matches.Length != 1 || !IsValid(matches[0]))
                    return PathMovementMode.Unreadable;
                selected[i] = matches[0];
            }
            if (selected.Select(s => (s.Key, s.Modifier)).Distinct().Count() != 4)
                return PathMovementMode.Unreadable;
            bindings = new(selected[0], selected[1], selected[2], selected[3]);
            return PathMovementMode.Keyboard;
        }

        private static bool IsValid(MovementShortcut shortcut)
            => (int)shortcut.Key >= 8 && (int)shortcut.Key <= 255
                && shortcut.Key is not Keys.ShiftKey and not Keys.ControlKey and not Keys.Menu
                && shortcut.Modifier is Keys.None or Keys.ShiftKey or Keys.ControlKey or Keys.Menu;

        internal static bool TrySelectKeys(IReadOnlyList<Vector2> path, MovementBindings bindings, out MovementShortcut first, out MovementShortcut? second)
        {
            first = default;
            second = null;
            if (path.Count < 2)
                return false;
            Vector2 origin = path[0];
            Vector2 delta = default;
            for (int i = 1; i < path.Count && i <= 12; i++)
            {
                delta = path[i] - origin;
                if (!float.IsFinite(delta.X) || !float.IsFinite(delta.Y))
                    return false;
                // Follow the leading segment rather than cutting across a later turn.
                if (MathF.Abs(delta.X) >= 0.01f || MathF.Abs(delta.Y) >= 0.01f)
                    break;
            }
            float x = MathF.Abs(delta.X), y = MathF.Abs(delta.Y);
            if (x < 0.01f && y < 0.01f)
                return false;
            MovementShortcut horizontal = delta.X < 0 ? bindings.Left : bindings.Right;
            MovementShortcut vertical = delta.Y < 0 ? bindings.Up : bindings.Down;
            if (x > y)
            {
                first = horizontal;
                if (y >= x * 0.41421356f && horizontal.Modifier == vertical.Modifier)
                    second = vertical;
            }
            else
            {
                first = vertical;
                if (x >= y * 0.41421356f && horizontal.Modifier == vertical.Modifier)
                    second = horizontal;
            }
            return true;
        }

        internal static bool TryPulse(InputHandler input, GameController controller, MovementShortcut first, MovementShortcut? second, Func<bool>? isAutomaticInputActive = null, Func<bool>? canContinueMovement = null)
        {
            bool sent = false;
            input.TryDispatchInput(() =>
            {
                if (isAutomaticInputActive?.Invoke() == false
                    || canContinueMovement?.Invoke() == false
                    || !input.CanClick(controller, isRitualActive: EntityHelpers.IsRitualActive(controller))
                    || Keyboard.IsHostKeyDown(first.Key)
                    || (second.HasValue && Keyboard.IsHostKeyDown(second.Value.Key)))
                    return;
                bool modifierPressed = first.Modifier != Keys.None && !Keyboard.IsHostKeyDown(first.Modifier);
                bool firstPressed = false, secondPressed = false;
                try
                {
                    if (modifierPressed) Keyboard.KeyDown(first.Modifier);
                    Keyboard.KeyDown(first.Key);
                    firstPressed = true;
                    if (second.HasValue)
                    {
                        Keyboard.KeyDown(second.Value.Key);
                        secondPressed = true;
                    }
                    Thread.Sleep(35);
                    sent = true;
                }
                finally
                {
                    if (secondPressed) Keyboard.KeyUp(second!.Value.Key);
                    if (firstPressed) Keyboard.KeyUp(first.Key);
                    if (modifierPressed) Keyboard.KeyUp(first.Modifier);
                }
            });
            return sent;
        }
    }
}
