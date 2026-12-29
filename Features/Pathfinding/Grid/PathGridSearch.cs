

namespace ClickIt.Features.Pathfinding.Grid
{
    internal sealed class PathGridSearch
    {
        private const float StraightCost = 1f;
        private const float DiagonalCost = 1.4142135f;
        private const float DiagonalHeuristicWeight = 0.41421357f;

        private static readonly PathfindingService.GridPoint[] NeighborOffsets =
        [
            new(1, 0),
            new(-1, 0),
            new(0, 1),
            new(0, -1),
            new(1, 1),
            new(1, -1),
            new(-1, 1),
            new(-1, -1)
        ];

        private struct SearchNode
        {
            public float Cost;
            public int Parent;
            public bool Closed;
        }

        // A search can discover more nodes than it expands. Reuse storage sized by the
        // discovered frontier so neither terrain size nor an assumed budget caps the search.
        private readonly Dictionary<int, SearchNode> _nodes = [];
        private readonly PriorityQueue<int, float> _open = new();

        internal static int FindClosestPathIndex(
            IReadOnlyList<PathfindingService.GridPoint>? path,
            PathfindingService.GridPoint player)
        {
            if (path == null || path.Count == 0)
                return -1;

            int bestIndex = -1;
            int bestDistance = int.MaxValue;
            for (int i = 0; i < path.Count; i++)
            {
                int distance = SystemMath.Abs(path[i].X - player.X) + SystemMath.Abs(path[i].Y - player.Y);
                if (distance >= bestDistance)
                    continue;

                bestDistance = distance;
                bestIndex = i;
            }

            return bestIndex;
        }

        internal void ReleaseStorage()
        {
            _nodes.Clear();
            _nodes.TrimExcess();
            _open.Clear();
            _open.TrimExcess();
        }

        internal List<PathfindingService.GridPoint>? FindPathAStar(bool[][] walkable, PathfindingService.GridPoint start, PathfindingService.GridPoint goal, int maxExpandedNodes, out int expandedNodes)
        {
            int goalKey = Search(walkable, start, goal, maxExpandedNodes, float.PositiveInfinity, out expandedNodes);
            return goalKey >= 0 ? BuildPathFromParents(goalKey, walkable[0].Length) : null;
        }

        private int Search(bool[][] walkable, PathfindingService.GridPoint start, PathfindingService.GridPoint goal,
            int maxExpandedNodes, float maximumCost, out int expandedNodes)
        {
            expandedNodes = 0;

            if (!TryGetGridDimensions(walkable, out int width, out int height))
                return -1;

            PathfindingService.GridPoint dims = new(width, height);
            if (!IsInside(start, dims) || !IsInside(goal, dims))
                return -1;
            if (!walkable[start.Y][start.X] || !walkable[goal.Y][goal.X])
                return -1;

            int budget = SystemMath.Max(1, maxExpandedNodes);
            _nodes.Clear();
            _open.Clear();

            int startKey = ToKey(start.X, start.Y, width);
            int goalKey = ToKey(goal.X, goal.Y, width);

            _nodes.Add(startKey, new SearchNode { Parent = -1 });
            _open.Enqueue(startKey, EstimateCost(start, goal));

            while (expandedNodes < budget && _open.TryDequeue(out int currentKey, out float estimatedCost))
            {
                if (estimatedCost > maximumCost)
                    break;

                ref SearchNode currentNode = ref CollectionsMarshal.GetValueRefOrNullRef(_nodes, currentKey);
                if (currentNode.Closed)
                    continue;

                currentNode.Closed = true;
                float currentCost = currentNode.Cost;
                expandedNodes++;
                if (currentKey == goalKey)
                    return currentKey;

                PathfindingService.GridPoint current = FromKey(currentKey, width);

                for (int i = 0; i < NeighborOffsets.Length; i++)
                {
                    PathfindingService.GridPoint offset = NeighborOffsets[i];
                    int nx = current.X + offset.X;
                    int ny = current.Y + offset.Y;

                    if (nx < 0 || ny < 0 || nx >= width || ny >= height || !walkable[ny][nx])
                        continue;

                    int neighborKey = ToKey(nx, ny, width);
                    ref SearchNode node = ref CollectionsMarshal.GetValueRefOrAddDefault(_nodes, neighborKey, out bool seen);
                    if (seen && node.Closed)
                        continue;

                    float moveCost = offset.X != 0 && offset.Y != 0 ? DiagonalCost : StraightCost;
                    float tentative = currentCost + moveCost;
                    if (seen && tentative >= node.Cost)
                        continue;

                    node.Parent = currentKey;
                    node.Cost = tentative;
                    PathfindingService.GridPoint neighbor = new(nx, ny);
                    _open.Enqueue(neighborKey, tentative + EstimateCost(neighbor, goal));
                }
            }

            return -1;
        }

        internal (string Summary, string Map) DescribeFailedSearch(bool[][] walkable, PathfindingService.GridPoint requestedGoal, PathfindingService.GridPoint resolvedGoal, int expandedNodes, int budget, bool terrainFromCache)
        {
            if (expandedNodes <= 0 || !TryGetGridDimensions(walkable, out int width, out int height))
                return ("Search did not expand any nodes.", string.Empty);

            const int radius = 18;
            int exploredNear = 0;
            int nearestSquared = int.MaxValue;
            PathfindingService.GridPoint nearest = default;
            StringBuilder map = new((radius * 2 + 2) * (radius * 2 + 1));
            for (int y = requestedGoal.Y - radius; y <= requestedGoal.Y + radius; y++)
            {
                for (int x = requestedGoal.X - radius; x <= requestedGoal.X + radius; x++)
                {
                    char cell = '?';
                    if (x >= 0 && x < width && y >= 0 && y < height)
                    {
                        cell = walkable[y][x] ? '.' : '#';
                        if (walkable[y][x] && _nodes.TryGetValue(ToKey(x, y, width), out SearchNode node))
                        {
                            cell = node.Closed ? 'x' : 'o';
                            if (node.Closed)
                            {
                                exploredNear++;
                                int dx = x - requestedGoal.X;
                                int dy = y - requestedGoal.Y;
                                int distanceSquared = dx * dx + dy * dy;
                                if (distanceSquared < nearestSquared)
                                {
                                    nearestSquared = distanceSquared;
                                    nearest = new(x, y);
                                }
                            }
                        }
                        if (x == resolvedGoal.X && y == resolvedGoal.Y)
                            cell = 'G';
                        if (x == requestedGoal.X && y == requestedGoal.Y)
                            cell = 'T';
                    }
                    map.Append(cell);
                }
                if (y < requestedGoal.Y + radius)
                    map.Append('\n');
            }

            string outcome = expandedNodes >= SystemMath.Max(1, budget) && _open.Count > 0 ? "budget reached" : "frontier exhausted";
            string nearestText = exploredNear > 0 ? $"({nearest.X},{nearest.Y}), distance={SystemMath.Sqrt(nearestSquared):F1}" : "none in target area";
            return ($"{outcome}; budget={budget}; queued={_open.Count}; terrain when sampled={(terrainFromCache ? "cached" : "rebuilt")}; explored within {radius} tiles={exploredNear}; nearest explored={nearestText} (sample reused for up to 1s)", map.ToString());
        }

        internal List<PathfindingService.GridPoint>? BuildExploredApproachPath(bool[][] walkable, PathfindingService.GridPoint start, PathfindingService.GridPoint target, int radius)
        {
            if (!TryGetGridDimensions(walkable, out int width, out int height) || radius <= 0)
                return null;

            long startDx = (long)start.X - target.X;
            long startDy = (long)start.Y - target.Y;
            long startDistanceSquared = startDx * startDx + startDy * startDy;
            float shortestCost = float.PositiveInfinity;
            long bestTargetDistanceSquared = long.MaxValue;
            int bestKey = -1;
            for (int y = SystemMath.Max(0, target.Y - radius); y <= SystemMath.Min(height - 1, target.Y + radius); y++)
            {
                for (int x = SystemMath.Max(0, target.X - radius); x <= SystemMath.Min(width - 1, target.X + radius); x++)
                {
                    long dx = (long)x - target.X;
                    long dy = (long)y - target.Y;
                    long distanceSquared = dx * dx + dy * dy;
                    if (distanceSquared > (long)radius * radius || distanceSquared >= startDistanceSquared || !walkable[y][x])
                        continue;

                    if (distanceSquared > bestTargetDistanceSquared)
                        continue;

                    int key = ToKey(x, y, width);
                    if (!_nodes.TryGetValue(key, out SearchNode node) || !node.Closed
                        || (distanceSquared == bestTargetDistanceSquared && node.Cost >= shortestCost))
                        continue;

                    shortestCost = node.Cost;
                    bestTargetDistanceSquared = distanceSquared;
                    bestKey = key;
                }
            }

            return bestKey >= 0 ? BuildPathFromParents(bestKey, width) : null;
        }

        internal static bool TryResolveWalkableGoal(bool[][] walkable, PathfindingService.GridPoint desiredGoal, int maxRadius, out PathfindingService.GridPoint resolvedGoal)
        {
            resolvedGoal = desiredGoal;

            if (!TryGetGridDimensions(walkable, out int width, out int height))
                return false;
            if (desiredGoal.X < 0 || desiredGoal.Y < 0 || desiredGoal.X >= width || desiredGoal.Y >= height)
                return false;
            if (walkable[desiredGoal.Y][desiredGoal.X])
                return true;

            int radiusLimit = SystemMath.Max(1, maxRadius);
            int bestDistanceSquared = int.MaxValue;

            for (int radius = 1; radius <= radiusLimit; radius++)
            {
                int minX = SystemMath.Max(0, desiredGoal.X - radius);
                int maxX = SystemMath.Min(width - 1, desiredGoal.X + radius);
                int minY = SystemMath.Max(0, desiredGoal.Y - radius);
                int maxY = SystemMath.Min(height - 1, desiredGoal.Y + radius);
                bool foundAnyInRing = false;

                for (int y = minY; y <= maxY; y++)
                    for (int x = minX; x <= maxX; x++)
                    {
                        if (SystemMath.Max(SystemMath.Abs(x - desiredGoal.X), SystemMath.Abs(y - desiredGoal.Y)) != radius || !walkable[y][x])
                            continue;

                        foundAnyInRing = true;
                        int dx = x - desiredGoal.X;
                        int dy = y - desiredGoal.Y;
                        int distanceSquared = (dx * dx) + (dy * dy);
                        if (distanceSquared >= bestDistanceSquared)
                            continue;

                        bestDistanceSquared = distanceSquared;
                        resolvedGoal = new PathfindingService.GridPoint(x, y);
                    }


                if (foundAnyInRing)
                    return true;
            }

            return false;
        }

        internal static bool TryResolveBestEffortGoal(
            bool[][] walkable,
            PathfindingService.GridPoint start,
            PathfindingService.GridPoint desiredGoal,
            out PathfindingService.GridPoint resolvedGoal,
            out bool usedFallback,
            out string failureReason)
        {
            resolvedGoal = default;
            usedFallback = false;
            failureReason = string.Empty;

            if (!TryGetGridDimensions(walkable, out int width, out int height))
            {
                failureReason = "Terrain/pathfinding data unavailable.";
                return false;
            }

            PathfindingService.GridPoint dims = new(width, height);
            if (!IsInside(start, dims))
            {
                failureReason = "Player grid position is outside walkable grid bounds.";
                return false;
            }

            if (IsInside(desiredGoal, dims) && TryResolveWalkableGoal(walkable, desiredGoal, 18, out PathfindingService.GridPoint directGoal))
            {
                resolvedGoal = directGoal;
                return true;
            }

            PathfindingService.GridPoint clampedGoal = ClampToGrid(desiredGoal, width, height);
            if (TryResolveWalkableGoal(walkable, clampedGoal, 24, out PathfindingService.GridPoint clampedResolvedGoal))
            {
                resolvedGoal = clampedResolvedGoal;
                usedFallback = true;
                return true;
            }

            if (TryFindFurthestReachableGoalTowardTarget(walkable, start, clampedGoal, out PathfindingService.GridPoint steppedGoal))
            {
                resolvedGoal = steppedGoal;
                usedFallback = true;
                return true;
            }

            failureReason = "No reachable walkable tile found toward target within current terrain coverage.";
            return false;
        }

        internal static bool TryGetGridPos(Entity? entity, out PathfindingService.GridPoint point)
        {
            point = default;
            if (entity == null)
                return false;

            NumericsVector2 grid = entity.GetClickItGridPosition();
            point = new PathfindingService.GridPoint((int)grid.X, (int)grid.Y);
            return true;
        }

        internal static bool IsDirectApproachBlocked(bool[][] walkable, PathfindingService.GridPoint start, PathfindingService.GridPoint goal)
        {
            if (!TryGetGridDimensions(walkable, out int width, out int height)
                || (uint)start.X >= (uint)width || (uint)start.Y >= (uint)height
                || (uint)goal.X >= (uint)width || (uint)goal.Y >= (uint)height
                || !walkable[start.Y][start.X])
                return false;
            int dx = goal.X - start.X, dy = goal.Y - start.Y;
            int steps = SystemMath.Max(SystemMath.Abs(dx), SystemMath.Abs(dy));
            if (steps > 384)
                return false;
            // Ignore the destination tile, which a chest may occupy.
            for (int step = 1; step < steps; step++)
            {
                float fraction = (float)step / steps;
                int x = (int)MathF.Round(start.X + dx * fraction), y = (int)MathF.Round(start.Y + dy * fraction);
                if (!walkable[y][x])
                {
                    float length = MathF.Sqrt(dx * dx + dy * dy);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        int offsetX = (int)MathF.Round(-dy / length * 3 * side), offsetY = (int)MathF.Round(dx / length * 3 * side);
                        PathfindingService.GridPoint waypoint = new(x + offsetX, y + offsetY);
                        if ((uint)waypoint.X < (uint)width && (uint)waypoint.Y < (uint)height && walkable[waypoint.Y][waypoint.X]
                            && IsClear(walkable, start, waypoint, false) && IsClear(walkable, waypoint, goal, true)) return false;
                    }
                    return true;
                }
            }
            return false;
        }

        internal bool HasMinorApproachDetour(bool[][] walkable, PathfindingService.GridPoint start, PathfindingService.GridPoint target)
        {
            const int approachRadius = 6;
            const int searchBudget = 384;
            const float allowedExtraCost = 6f;
            if (!TryResolveWalkableGoal(walkable, target, approachRadius, out var approach))
                return false;

            // Compare the route with an unobstructed walk to the same approach tile.
            return Search(walkable, start, approach, searchBudget, EstimateCost(start, approach) + allowedExtraCost, out _) >= 0;
        }

        internal static bool HasClearChestApproach(bool[][] walkable, PathfindingService.GridPoint start, PathfindingService.GridPoint chest, bool abyssChest = false)
        {
            int maximumDistance = abyssChest ? 24 : 12;
            int footprintRadius = abyssChest ? 9 : 6;
            if (!TryGetGridDimensions(walkable, out int width, out int height)
                || !IsInside(start, new(width, height)) || !IsInside(chest, new(width, height))
                || !walkable[start.Y][start.X] || walkable[chest.Y][chest.X])
                return false;

            int dx = start.X - chest.X, dy = start.Y - chest.Y;
            if (SystemMath.Abs(dx) > maximumDistance || SystemMath.Abs(dy) > maximumDistance
                || dx * dx + dy * dy > maximumDistance * maximumDistance)
                return false;

            for (int y = SystemMath.Max(0, chest.Y - footprintRadius); y <= SystemMath.Min(height - 1, chest.Y + footprintRadius); y++)
                for (int x = SystemMath.Max(0, chest.X - footprintRadius); x <= SystemMath.Min(width - 1, chest.X + footprintRadius); x++)
                {
                    if (!walkable[y][x])
                        continue;
                    PathfindingService.GridPoint approach = new(x, y);
                    // A gap between the chest and this tile means the tile is beyond the blocked footprint.
                    if (IsClear(walkable, chest, approach, ignoreEnd: true, expectedWalkable: false)
                        && IsClear(walkable, start, approach, ignoreEnd: false))
                        return true;
                }
            return false;
        }

        private static bool IsClear(bool[][] walkable, PathfindingService.GridPoint from, PathfindingService.GridPoint to,
            bool ignoreEnd, bool expectedWalkable = true)
        {
            int dx = to.X - from.X, dy = to.Y - from.Y;
            int steps = SystemMath.Max(SystemMath.Abs(dx), SystemMath.Abs(dy));
            for (int step = 1; step <= steps - (ignoreEnd ? 1 : 0); step++)
            {
                float fraction = (float)step / steps;
                int x = (int)MathF.Round(from.X + dx * fraction), y = (int)MathF.Round(from.Y + dy * fraction);
                if (walkable[y][x] != expectedWalkable)
                    return false;
            }
            return true;
        }

        private static PathfindingService.GridPoint ClampToGrid(PathfindingService.GridPoint point, int width, int height)
            => new(SystemMath.Clamp(point.X, 0, width - 1), SystemMath.Clamp(point.Y, 0, height - 1));

        private static bool TryFindFurthestReachableGoalTowardTarget(bool[][] walkable, PathfindingService.GridPoint start, PathfindingService.GridPoint clampedGoal, out PathfindingService.GridPoint resolvedGoal)
        {
            resolvedGoal = start;
            bool hasBest = false;
            int bestProgress = 0;

            foreach (PathfindingService.GridPoint sample in EnumerateLinePoints(start, clampedGoal))
            {
                if (!TryResolveWalkableSample(walkable, sample, out PathfindingService.GridPoint candidate))
                    continue;

                int progress = SystemMath.Abs(candidate.X - start.X) + SystemMath.Abs(candidate.Y - start.Y);
                if (progress <= bestProgress)
                    continue;

                bestProgress = progress;
                resolvedGoal = candidate;
                hasBest = true;
            }

            return hasBest;
        }

        private static bool TryResolveWalkableSample(bool[][] walkable, PathfindingService.GridPoint sample, out PathfindingService.GridPoint resolved)
        {
            resolved = sample;
            if (!TryGetGridDimensions(walkable, out int width, out int height))
                return false;
            if (sample.X < 0 || sample.Y < 0 || sample.X >= width || sample.Y >= height)
                return false;
            if (walkable[sample.Y][sample.X])
                return true;

            return TryResolveWalkableGoal(walkable, sample, 6, out resolved);
        }

        private static IEnumerable<PathfindingService.GridPoint> EnumerateLinePoints(PathfindingService.GridPoint start, PathfindingService.GridPoint goal)
        {
            int dx = goal.X - start.X;
            int dy = goal.Y - start.Y;
            int steps = SystemMath.Max(SystemMath.Abs(dx), SystemMath.Abs(dy));

            if (steps <= 0)
            {
                yield return start;
                yield break;
            }

            int previousX = int.MinValue;
            int previousY = int.MinValue;

            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int x = (int)MathF.Round(start.X + (dx * t));
                int y = (int)MathF.Round(start.Y + (dy * t));
                if (x == previousX && y == previousY)
                    continue;

                previousX = x;
                previousY = y;
                yield return new PathfindingService.GridPoint(x, y);
            }
        }

        private static bool TryGetGridDimensions(bool[][]? walkable, out int width, out int height)
        {
            width = 0;
            height = 0;

            if (walkable == null || walkable.Length == 0 || walkable[0] == null || walkable[0].Length == 0)
                return false;

            height = walkable.Length;
            width = walkable[0].Length;
            return true;
        }

        private static bool IsInside(PathfindingService.GridPoint point, PathfindingService.GridPoint dims)
            => point.X >= 0 && point.Y >= 0 && point.X < dims.X && point.Y < dims.Y;

        private static int ToKey(int x, int y, int width) => (y * width) + x;

        private static PathfindingService.GridPoint FromKey(int key, int width)
            => new(key % width, key / width);

        private static float EstimateCost(PathfindingService.GridPoint a, PathfindingService.GridPoint b)
        {
            int dx = SystemMath.Abs(a.X - b.X);
            int dy = SystemMath.Abs(a.Y - b.Y);
            int diagonal = SystemMath.Min(dx, dy);
            int straight = SystemMath.Max(dx, dy) - diagonal;
            return (diagonal * (StraightCost + DiagonalHeuristicWeight)) + (straight * StraightCost);
        }

        private List<PathfindingService.GridPoint> BuildPathFromParents(int goalKey, int width)
        {
            List<PathfindingService.GridPoint> result = new(128);
            for (int trace = goalKey; trace >= 0; trace = _nodes[trace].Parent)
                result.Add(FromKey(trace, width));

            result.Reverse();
            return result;
        }
    }
}
