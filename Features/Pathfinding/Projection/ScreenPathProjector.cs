namespace ClickIt.Features.Pathfinding.Projection
{
    internal static class ScreenPathProjector
    {
        internal static List<Vector2> BuildScreenPathApproximation(
            GameController gameController,
            List<PathfindingService.GridPoint> gridPath,
            PathfindingService.GridPoint start,
            PathfindingService.GridPoint goal,
            Entity target)
        {
            if (gridPath.Count == 0)
                return [];

            if (HostGame.IsPoE2)
            {
                try
                {
                    Entity? player = gameController.Player;
                    if (player == null
                        || !DynamicAccess.TryGetDynamicValue(gameController, DynamicAccessProfiles.IngameState, out object? state)
                        || !DynamicAccess.TryGetDynamicValue(state, DynamicAccessProfiles.Camera, out object? camera)
                        || !DynamicAccess.TryGetDynamicValue(player, DynamicAccessProfiles.PosNum, out object? position)
                        || position is not System.Numerics.Vector3 playerWorld)
                        return [];

                    return BuildCameraProjectedPath(camera, gridPath, start, playerWorld);
                }
                catch
                {
                    return [];
                }
            }
            if (!TryGetScreenPointForEntity(gameController, gameController.Player, out Vector2 startScreen)
                || !TryGetScreenPointForEntity(gameController, target, out Vector2 goalScreen))
                return [];


            float scaleX = ResolveScale(goalScreen.X - startScreen.X, goal.X - start.X);
            float scaleY = ResolveScale(goalScreen.Y - startScreen.Y, goal.Y - start.Y);

            List<Vector2> points = new(gridPath.Count);
            for (int i = 0; i < gridPath.Count; i++)
            {
                PathfindingService.GridPoint node = gridPath[i];
                float x = startScreen.X + ((node.X - start.X) * scaleX);
                float y = startScreen.Y + ((node.Y - start.Y) * scaleY);
                if (IsFinitePoint(x, y))
                    points.Add(new Vector2(x, y));
            }

            return points;
        }

        // A local camera basis preserves both screen components of each grid axis
        // without projecting every path node through the host camera.
        internal static List<Vector2> BuildCameraProjectedPath(object? camera,
            IReadOnlyList<PathfindingService.GridPoint> gridPath, PathfindingService.GridPoint start,
            System.Numerics.Vector3 playerWorld)
        {
            if (!float.IsFinite(playerWorld.X) || !float.IsFinite(playerWorld.Y) || !float.IsFinite(playerWorld.Z))
                return [];

            float gridStep = 1f / PoeMapExtension.WorldToGridConversion;
            if (!TryProjectCameraPoint(camera, playerWorld, out Vector2 origin)
                || !TryProjectCameraPoint(camera, playerWorld + new System.Numerics.Vector3(gridStep, 0f, 0f), out Vector2 xPoint)
                || !TryProjectCameraPoint(camera, playerWorld + new System.Numerics.Vector3(0f, gridStep, 0f), out Vector2 yPoint))
                return [];

            Vector2 xAxis = xPoint - origin;
            Vector2 yAxis = yPoint - origin;
            List<Vector2> points = new(gridPath.Count);
            foreach (PathfindingService.GridPoint node in gridPath)
            {
                float dx = (float)node.X - start.X;
                float dy = (float)node.Y - start.Y;
                Vector2 point = origin + (xAxis * dx) + (yAxis * dy);
                if (!IsFinitePoint(point.X, point.Y))
                    return [];
                points.Add(point);
            }
            return points;
        }

        private static bool TryProjectCameraPoint(object? camera, System.Numerics.Vector3 world, out Vector2 point)
        {
            point = default;
            if (!DynamicAccess.TryProjectWorldToScreen(camera, world, out object? projected)
                || !DynamicAccess.TryReadFloat(projected, DynamicAccessProfiles.X, out float x)
                || !DynamicAccess.TryReadFloat(projected, DynamicAccessProfiles.Y, out float y)
                || !IsFinitePoint(x, y))
                return false;
            point = new Vector2(x, y);
            return true;
        }

        internal static float ResolveScale(float deltaScreen, float deltaGrid)
        {
            float scale = SystemMath.Abs(deltaGrid) >= 0.001f
                ? deltaScreen / deltaGrid
                : SystemMath.Sign(deltaScreen) * 2.5f;

            return SystemMath.Abs(scale) < 0.01f ? 2.5f : scale;
        }

        internal static bool IsFinitePoint(float x, float y)
            => !float.IsNaN(x) && !float.IsInfinity(x) && !float.IsNaN(y) && !float.IsInfinity(y);

        private static bool TryGetScreenPointForEntity(GameController gameController, Entity? entity, out Vector2 screen)
        {
            screen = default;
            if (entity == null)
                return false;

            object? rawCamera;
            if (!DynamicAccess.TryGetDynamicValue(gameController, DynamicAccessProfiles.IngameState, out object? rawIngameState)
                || !DynamicAccess.TryGetDynamicValue(rawIngameState, DynamicAccessProfiles.Camera, out rawCamera))
            {
                if (!DynamicAccess.TryGetDynamicValue(gameController, DynamicAccessProfiles.Game, out object? rawGame)
                    || !DynamicAccess.TryGetDynamicValue(rawGame, DynamicAccessProfiles.IngameState, out rawIngameState)
                    || !DynamicAccess.TryGetDynamicValue(rawIngameState, DynamicAccessProfiles.Camera, out rawCamera))
                {
                    return false;
                }
            }

            if (!DynamicAccess.TryGetDynamicValue(entity, DynamicAccessProfiles.PosNum, out object? rawPosition)
                || rawPosition is not System.Numerics.Vector3 position
                || !DynamicAccess.TryProjectWorldToScreen(rawCamera, position, out object? rawProjected)
                || !DynamicAccess.TryReadFloat(rawProjected, DynamicAccessProfiles.X, out float projectedX)
                || !DynamicAccess.TryReadFloat(rawProjected, DynamicAccessProfiles.Y, out float projectedY))
            {
                return false;
            }

            if (!IsFinitePoint(projectedX, projectedY))
                return false;

            screen = new Vector2(projectedX, projectedY);
            return true;
        }
    }
}
