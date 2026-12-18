namespace ClickIt.Features.Pathfinding.Runtime
{
    // An immutable view of the remaining nodes. A player who leaves the path needs a fresh search.
    internal sealed class GroundItemPath(PathfindingService.GridPoint[] nodes, int offset = 0) : IReadOnlyList<PathfindingService.GridPoint>
    {
        private const int ProgressLookahead = 32;

        public int Count => nodes.Length - offset;

        public PathfindingService.GridPoint this[int index]
        {
            get
            {
                ArgumentOutOfRangeException.ThrowIfNegative(index);
                ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
                return nodes[offset + index];
            }
        }

        public IEnumerator<PathfindingService.GridPoint> GetEnumerator()
        {
            for (int i = 0; i < Count; i++)
                yield return this[i];
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        internal GroundItemPath? Advance(PathfindingService.GridPoint player, bool[][] walkable)
        {
            if (Count == 0 || !IsWalkable(walkable, player.X, player.Y))
                return null;
            if (player == this[0])
                return this;

            int progressEnd = SystemMath.Min(nodes.Length, offset + ProgressLookahead);
            for (int i = offset; i < progressEnd; i++)
                if (player == nodes[i])
                    return new GroundItemPath(nodes, i);

            return null;
        }

        internal int GetVisibleStartIndex(PathfindingService.GridPoint player)
        {
            // The camera may render after a few more steps than the movement tick used to publish this view.
            int end = SystemMath.Min(Count, ProgressLookahead);
            for (int i = 0; i < end; i++)
                if (this[i] == player)
                    return i;
            return 0;
        }

        private static bool IsWalkable(bool[][] grid, int x, int y)
            => (uint)y < (uint)grid.Length && (uint)x < (uint)grid[y].Length && grid[y][x];
    }
}
