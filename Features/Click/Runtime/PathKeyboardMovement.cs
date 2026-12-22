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
            if (!HostGame.IsPoE2)
                return PathMovementMode.Click;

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
        }

        internal static PathMovementMode ResolveBindings(IReadOnlyList<MovementShortcut> shortcuts, out MovementBindings bindings)
        {
            bindings = default;
            if (!shortcuts.Any(static s => s.Usage == 0))
                return PathMovementMode.Click;
            MovementShortcut[] selected = new MovementShortcut[4];
            for (int i = 0; i < selected.Length; i++)
            {
                var matches = shortcuts.Where(s => s.Usage == i).ToArray();
                if (matches.Length != 1 || !IsValid(matches[0]))
                    return PathMovementMode.Unreadable;
                selected[i] = matches[0];
            }
            if (selected.AsValueEnumerable().Select(static s => (s.Key, s.Modifier)).Distinct().Count() != 4)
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

    }

    // Owns only keys injected by pathfinding; the watchdog releases them even when host ticks stop.
    internal sealed class HeldPathKeys(Func<Keys, bool> isDown, Action<Keys> keyDown, Action<Keys> keyUp, Func<bool> mayContinue)
    {
        private readonly object _gate = new();
        private readonly List<Keys> _held = [];
        private ThreadingTimer? _watchdog;
        private long _lastUpdate;
        private long _revision;
        private Func<bool>? _movementGuard;
        private const int WatchdogIntervalMs = 50;
        private const int StalePathMs = 1500;

        internal long Revision { get { lock (_gate) return _revision; } }

        internal bool Update(MovementShortcut first, MovementShortcut? second, long? expectedRevision = null, Func<bool>? movementGuard = null)
        {
            lock (_gate)
            {
                if (expectedRevision.HasValue && expectedRevision.Value != _revision)
                    return false;
                List<Keys> desired = [];
                if (first.Modifier != Keys.None)
                    desired.Add(first.Modifier);
                desired.Add(first.Key);
                if (second.HasValue && !desired.Contains(second.Value.Key))
                    desired.Add(second.Value.Key);

                foreach (Keys key in desired)
                    if (!_held.Contains(key) && key != first.Modifier && isDown(key))
                    {
                        ReleaseCore();
                        return false;
                    }

                for (int i = _held.Count - 1; i >= 0; i--)
                    if (!desired.Contains(_held[i]))
                    {
                        keyUp(_held[i]);
                        _held.RemoveAt(i);
                    }
                try
                {
                    foreach (Keys key in desired)
                    {
                        if (_held.Contains(key) || (key == first.Modifier && isDown(key)))
                            continue;
                        _held.Add(key);
                        keyDown(key);
                    }
                }
                catch
                {
                    ReleaseCore();
                    throw;
                }
                _lastUpdate = Environment.TickCount64;
                _movementGuard = movementGuard;
                _revision++;
                _watchdog ??= new ThreadingTimer(CheckSafety, null, Timeout.Infinite, Timeout.Infinite);
                _watchdog.Change(WatchdogIntervalMs, WatchdogIntervalMs);
                return true;
            }
        }

        internal void StopIfUnchanged(long revision)
        {
            lock (_gate)
                if (_revision == revision)
                    ReleaseCore();
        }

        internal void Stop()
        {
            lock (_gate)
                ReleaseCore();
        }

        private void CheckSafety(object? state)
        {
            lock (_gate)
            {
                bool safe;
                try { safe = mayContinue() && _movementGuard?.Invoke() != false; }
                catch { safe = false; }
                if (!safe || Environment.TickCount64 - _lastUpdate >= StalePathMs)
                    ReleaseCore();
            }
        }

        private void ReleaseCore()
        {
            _revision++;
            for (int i = _held.Count - 1; i >= 0; i--)
                keyUp(_held[i]);
            _held.Clear();
            _movementGuard = null;
            _watchdog?.Change(Timeout.Infinite, Timeout.Infinite);
        }
    }
}
