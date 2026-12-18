namespace ClickIt.Features.Click.Runtime.TestSeams
{
    // Isolates offscreen owners from host getters; unavailable or invalid values fail closed.
    internal interface IOffscreenRuntimeSeam
    {
        Entity? GetPlayer(GameController gameController);

        bool TryGetGridPosition(Entity entity, out Vector2 gridPosition);

        RectangleF GetWindowRectangle(GameController gameController);

        bool TryProjectWorldToScreen(GameController gameController, Entity target, out Vector2 targetScreen);

        PathMovementMode ReadMovementBindings(GameController gameController, out MovementBindings bindings);
    }

    internal sealed class OffscreenRuntimeSeam : IOffscreenRuntimeSeam
    {
        internal static IOffscreenRuntimeSeam Instance { get; } = new OffscreenRuntimeSeam();

        private OffscreenRuntimeSeam()
        {
        }

        public PathMovementMode ReadMovementBindings(GameController gameController, out MovementBindings bindings)
            => PathKeyboardMovement.ReadBindings(gameController, out bindings);

        public Entity? GetPlayer(GameController gameController)
        {
            try { return gameController.Player; }
            catch { return null; }
        }

        public bool TryGetGridPosition(Entity entity, out Vector2 gridPosition)
        {
            gridPosition = default;
            try
            {
                NumericsVector2 position = entity.GetClickItGridPosition();
                if (!float.IsFinite(position.X) || !float.IsFinite(position.Y))
                    return false;
                gridPosition = new Vector2(position.X, position.Y);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public RectangleF GetWindowRectangle(GameController gameController)
        {
            try { return GameWindowRectResolver.Resolve(gameController); }
            catch { return RectangleF.Empty; }
        }

        public bool TryProjectWorldToScreen(GameController gameController, Entity target, out Vector2 targetScreen)
        {
            targetScreen = default;
            try
            {
                NumericsVector2 raw = gameController.Game.IngameState.Camera.WorldToScreen(target.GetClickItWorldPosition());
                if (!float.IsFinite(raw.X) || !float.IsFinite(raw.Y))
                    return false;
                targetScreen = new Vector2(raw.X, raw.Y);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
