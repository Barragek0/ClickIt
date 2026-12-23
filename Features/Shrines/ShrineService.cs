namespace ClickIt.Features.Shrines
{
    public class ShrineService
    {
        private readonly Camera _camera;
        private readonly GameController _gameController;

        public ShrineService(GameController gameController, Camera camera)
        {
            ArgumentNullException.ThrowIfNull(gameController);
            ArgumentNullException.ThrowIfNull(camera);
            _camera = camera;
            _gameController = gameController;
        }

        private const int SHRINE_CACHE_DURATION_MS = 200;
        private const int ShrineCacheKey = 0;
        private readonly Stopwatch _shrineCacheTimer = new();
        private readonly TimedValueCache<int, List<Entity>> _shrineCache = new(SHRINE_CACHE_DURATION_MS);

        public static bool IsShrine(Entity item)
        {
            if (item == null)
                return false;

            if (DynamicAccess.TryHasComponent<Shrine>(item, out bool hasShrineComponent) && hasShrineComponent)
                return true;

            string path = DynamicAccess.TryReadString(item, DynamicAccessProfiles.Path, out string resolvedPath)
                ? resolvedPath
                : string.Empty;
            return path.Contains("DarkShrine", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsClickableShrineCandidate(Entity? item)
        {
            if (item == null)
                return false;

            if (!DynamicAccess.TryReadBool(item, DynamicAccessProfiles.IsOpened, out bool isOpened)
                || !DynamicAccess.TryReadBool(item, DynamicAccessProfiles.IsTargetable, out bool isTargetable)
                || !DynamicAccess.TryReadBool(item, DynamicAccessProfiles.IsHidden, out bool isHidden)
                || !DynamicAccess.TryReadBool(item, DynamicAccessProfiles.IsValid, out bool isValid))
            {
                return false;
            }

            return IsShrine(item)
                && !isOpened
                && isTargetable
                && !isHidden
                && isValid
                && DynamicAccess.TryHasComponent<TriggerableBlockage>(item, out bool hasBlockage)
                && (!hasBlockage || (DynamicAccess.TryGetComponent<TriggerableBlockage>(item, out object? blockage)
                    && DynamicAccess.TryReadBool(blockage, DynamicAccessProfiles.IsOpened, out bool blockageOpened) && blockageOpened));
        }

        /// <summary>
        /// Get cached list of shrine entities, updating cache if expired
        /// </summary>
        private List<Entity> GetCachedShrineEntities()
        {
            if (!_shrineCacheTimer.IsRunning)
                _shrineCacheTimer.Start();

            long currentTime = _shrineCacheTimer.ElapsedMilliseconds;

            if (_shrineCache.TryGetValue(ShrineCacheKey, currentTime, out List<Entity> cachedShrines))
                return cachedShrines;

            return RefreshShrineCache(currentTime);
        }

        private List<Entity> RefreshShrineCache(long currentTime)
        {
            List<Entity> shrines = GetShrineEntitiesUncached();
            _shrineCache.SetValue(ShrineCacheKey, currentTime, shrines);
            return shrines;
        }

        /// <summary>
        /// Get all shrine entities without caching (expensive operation)
        /// </summary>
        private List<Entity> GetShrineEntitiesUncached()
        {
            EntityEventHub.Instance.EnsureSubscribed(_gameController);
            return EntityEventHub.Instance.Shrines.Snapshot();
        }

        public Entity? GetNearestClickableShrine(
            Func<Vector2, bool>? isInClickableArea = null,
            Func<Entity, float>? cursorDistanceResolver = null,
            Func<float, bool>? isDistanceEligible = null,
            bool prioritizeCursor = false)
        {
            Entity? nearestShrine = null;
            float minDistance = float.MaxValue;
            float minCursorDistance = float.MaxValue;

            List<Entity> shrines = GetCachedShrineEntities();

            foreach (Entity shrine in shrines)
            {
                if (shrine == null)
                    continue;

                if (!DynamicAccess.TryReadFloat(shrine, DynamicAccessProfiles.DistancePlayer, out float distance))
                    continue;

                if (isDistanceEligible != null && !isDistanceEligible(distance))
                    continue;

                if (!IsClickableShrineCandidate(shrine))
                    continue;

                if (isInClickableArea != null)
                {
                    if (!TryProjectShrineScreenPosition(shrine, out Vector2 screenPos))
                        continue;

                    if (!isInClickableArea(screenPos))
                        continue;
                }

                float cursorDistance = cursorDistanceResolver?.Invoke(shrine) ?? float.MaxValue;
                if (prioritizeCursor)
                {
                    if (!float.IsFinite(cursorDistance) || cursorDistance >= minCursorDistance)
                        continue;
                    minCursorDistance = cursorDistance;
                    nearestShrine = shrine;
                    continue;
                }
                bool isCloserByDistance = distance < minDistance;
                bool isDistanceTieButCursorCloser = SystemMath.Abs(distance - minDistance) <= 0.001f
                    && cursorDistance < minCursorDistance;
                if (!isCloserByDistance && !isDistanceTieButCursorCloser)
                    continue;

                minDistance = distance;
                minCursorDistance = cursorDistance;
                nearestShrine = shrine;
            }

            return nearestShrine;
        }

        /// <summary>
        /// Invalidate the shrine cache (call when area changes or shrines are clicked)
        /// </summary>
        public void InvalidateCache()
        {
            _shrineCache.Invalidate();
        }


        private bool TryProjectShrineScreenPosition(Entity shrine, out Vector2 screenPos)
        {
            screenPos = default;

            if (!DynamicAccess.TryGetDynamicValue(shrine, DynamicAccessProfiles.PosNum, out object? rawPosition)
                || rawPosition is not NumericsVector3 position)
            {
                return false;
            }

            NumericsVector2 screenPosRaw = _camera.WorldToScreen(position);
            screenPos = new(screenPosRaw.X, screenPosRaw.Y);
            return true;
        }
    }
}
