namespace ClickIt.Features.Pricing;

// Routes on the game's directed coarse grid, then pulls the path against a stable raw-terrain snapshot.
internal sealed class ExpeditionWireRouter(ExpeditionPriceOverlay.WireGrid grid, ExpeditionWireRouter.Terrain terrain)
{
    internal sealed class Terrain
    {
        private const int MaximumCells = 1 << 26;
        private readonly byte[] _cells;
        private readonly int _width;
        private readonly int _height;

        private Terrain(int width, int height, byte[] cells) => (_width, _height, _cells) = (width, height, cells);

        internal static Terrain? Create(int[][]? rows)
        {
            if (rows == null || rows.Length == 0 || rows[0] == null || rows[0].Length == 0
                || (long)rows.Length * rows[0].Length > MaximumCells)
                return null;
            int width = rows[0].Length;
            byte[] cells = new byte[width * rows.Length];
            for (int y = 0; y < rows.Length; y++)
            {
                int[]? row = rows[y];
                if (row == null || row.Length != width)
                    return null;
                for (int x = 0; x < width; x++)
                    cells[y * width + x] = row[x] > 0 ? (byte)1 : (byte)0;
            }
            return new(width, rows.Length, cells);
        }

        internal bool Contains(int x, int y) => x >= 0 && y >= 0 && x < _width && y < _height;
        internal bool Clear(int x, int y) => Contains(x, y) && _cells[y * _width + x] != 0;
    }

    private static readonly (int X, int Y, float Cost)[] Steps =
    [
        (0, -1, 1f), (1, 0, 1f), (0, 1, 1f), (-1, 0, 1f),
        (1, -1, 1.41420996f), (1, 1, 1.41420996f), (-1, 1, 1.41420996f), (-1, -1, 1.41420996f)
    ];
    private readonly PriorityQueue<int, float> _open = new();
    private readonly Dictionary<int, float> _cost = [];
    private readonly Dictionary<int, int> _parent = [];

    internal bool CanReach(Vector2 from, Vector2 to, float reach)
    {
        if (!TryRoute(from, to, out Vector2[] route))
            return false;
        float length = 0f;
        for (int i = 1; i < route.Length; i++)
            length += Vector2.Distance(route[i - 1], route[i]);
        return length <= reach;
    }

    internal bool TryRoute(Vector2 from, Vector2 to, out Vector2[] route)
    {
        route = [];
        if (!TryPoint(from, out int ax, out int ay) || !TryPoint(to, out int bx, out int by)
            || !grid.TryCell(ax, ay, out int start) || !grid.TryCell(bx, by, out int goal)
            || grid.Cells[start] == 0 || grid.Cells[goal] == 0 || !terrain.Contains(ax, ay) || !terrain.Contains(bx, by))
            return false;

        Vector2 first = new(ax, ay), last = new(bx, by);
        if (start == goal)
        {
            if (!LineClear(first, last))
                return false;
            route = [first, last];
            return true;
        }

        _open.Clear();
        _cost.Clear();
        _parent.Clear();
        _cost[goal] = 0f;
        _open.Enqueue(goal, Distance(goal, start));
        int visited = 0;
        while (_open.TryDequeue(out int current, out _) && visited++ < 20000)
        {
            if (current == start)
            {
                List<int> cells = [start];
                while (_parent.TryGetValue(cells[^1], out int next))
                    cells.Add(next);
                List<Vector2> points = [first];
                for (int i = 0; i < cells.Count - 1; i++)
                    if (!LineClear(points[^1], Ground(cells[i + 1])))
                        points.Add(Ground(cells[i]));
                if (!LineClear(points[^1], last))
                    points.Add(Ground(cells[^1]));
                points.Add(last);
                for (int i = 1; i < points.Count; i++)
                    if (!LineClear(points[i - 1], points[i]))
                        return false;
                route = points.ToArray();
                return true;
            }
            int x = current % grid.Width, y = current / grid.Width;
            byte mask = grid.Cells[current];
            for (int i = 0; i < Steps.Length; i++)
            {
                if ((mask & (1 << i)) == 0)
                    continue;
                int nx = x + Steps[i].X, ny = y + Steps[i].Y;
                if (nx < 0 || ny < 0 || nx >= grid.Width || ny >= grid.Height)
                    continue;
                int next = ny * grid.Width + nx;
                if (grid.Cells[next] == 0)
                    continue;
                float cost = _cost[current] + Steps[i].Cost;
                if (_cost.TryGetValue(next, out float prior) && prior <= cost)
                    continue;
                _cost[next] = cost;
                _parent[next] = current;
                _open.Enqueue(next, cost + Distance(next, start));
            }
        }
        return false;
    }

    private float Distance(int a, int b)
    {
        int x = a % grid.Width - b % grid.Width, y = a / grid.Width - b / grid.Width;
        return MathF.Sqrt((float)x * x + (float)y * y);
    }

    private Vector2 Ground(int cell) => new((cell % grid.Width) * 23 / 2 + grid.OriginX * 23,
        (cell / grid.Width) * 23 / 2 + grid.OriginY * 23);

    private bool LineClear(Vector2 from, Vector2 to)
    {
        int ax = (int)from.X, ay = (int)from.Y, bx = (int)to.X, by = (int)to.Y;
        bool vertical = SystemMath.Abs(by - ay) > SystemMath.Abs(bx - ax);
        int major = vertical ? ay : ax, end = vertical ? by : bx;
        int minor = vertical ? ax : ay, minorEnd = vertical ? bx : by;
        int run = SystemMath.Abs(end - major), rise = SystemMath.Abs(minorEnd - minor);
        int along = major <= end ? 1 : -1, step = minor.CompareTo(minorEnd) * -1, slip = -(run / 2);
        for (int i = 0; i <= run; i++, major += along)
        {
            int x = vertical ? minor : major, y = vertical ? major : minor;
            if (!terrain.Clear(x, y))
                return false;
            slip += rise;
            if (slip > 0) { minor += step; slip -= run; }
        }
        return true;
    }

    private static bool TryPoint(Vector2 point, out int x, out int y)
    {
        x = y = 0;
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) || point.X < 0 || point.Y < 0
            || point.X >= int.MaxValue || point.Y >= int.MaxValue)
            return false;
        x = (int)MathF.Round(point.X);
        y = (int)MathF.Round(point.Y);
        return true;
    }
}
