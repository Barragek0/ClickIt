namespace ClickIt.Features.Delve;

internal static class DelveCombinedRoutePlanner
{
    // Limit backtracking outside continuous visited routes that connect to explored encounters.
    internal const int MaxVisitedTilesPerLeg = 5;

    private sealed record Leg(Leg? Previous, List<long> Path, long Target, int Encounters);
    private sealed record Tour(Leg? Last, HashSet<long> Cleared, HashSet<long> Targets, int Tiles, int Discount, int Avoid, int Order)
    {
        internal (int, int, int, int) Rank => (Score(Cleared.Count, Discount, Avoid), Tiles, -Discount, Order);
    }

    private readonly record struct Step((long Cell, int Visited) Parent, int Encounters, int Visited, int Tiles, int Discount, int Avoid)
    {
        internal (int, int, int, int) Rank => (Score(Encounters, Discount, Avoid), Visited, Tiles, -Discount);
    }

    private static int Score(int encounters, int discount, int avoided)
        => encounters * DelveRouteOptions.EncounterCost - discount + avoided * DelveRouteOptions.AvoidPenalty;

    internal static void Plan(
        IReadOnlyDictionary<long, DelveRevealOverlay.ChartCell> cells,
        Dictionary<long, List<long>> neighbors,
        List<long> goals,
        long[] explored,
        HashSet<(long, long)> routes,
        Dictionary<(long, long), int> routeLegs,
        Dictionary<long, DelveTargetRoutes.Detour> stops,
        Dictionary<long, string>? counts,
        DelveRouteOptions options)
    {
        HashSet<long> seen = [];
        Queue<long> pending = new();
        HashSet<long> selected = new(goals);
        HashSet<long> group = [];
        HashSet<long> component = [];
        var origins = new List<long>();
        foreach (long goal in goals)
        {
            if (!seen.Add(goal))
                continue;
            group.Clear();
            component.Clear();
            origins.Clear();
            pending.Enqueue(goal);
            while (pending.TryDequeue(out long cell))
            {
                component.Add(cell);
                if (selected.Contains(cell))
                    group.Add(cell);
                if (neighbors.TryGetValue(cell, out var adjacent))
                    foreach (long next in adjacent)
                        if (seen.Add(next))
                            pending.Enqueue(next);
            }

            if (group.Count < 2)
                continue;
            foreach (long origin in explored)
                if (component.Contains(origin))
                    origins.Add(origin);

            Tour? best = FindTour(cells, neighbors, group, origins, options);
            if (best?.Last == null)
                continue;

            List<Leg> legs = [];
            for (Leg? leg = best.Last; leg != null; leg = leg.Previous)
                legs.Add(leg);
            legs.Reverse();
            if (legs.Count < 2)
                continue; // A lone stop adds nothing its direct route does not already show.
            for (int i = 0; i < legs.Count; i++)
            {
                Leg leg = legs[i];
                for (int j = 1; j < leg.Path.Count; j++)
                {
                    var edge = DelveTargetRoutes.LinkKey(leg.Path[j - 1], leg.Path[j]);
                    routes.Add(edge);
                    // A retraced edge retains the colour of the first leg that uses it.
                    routeLegs.TryAdd(edge, i);
                }
                stops.Add(leg.Target, new DelveTargetRoutes.Detour(i + 1, leg.Path));
                counts?.Add(leg.Target, leg.Encounters.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
        }
    }

    private static Tour? FindTour(
        IReadOnlyDictionary<long, DelveRevealOverlay.ChartCell> cells,
        Dictionary<long, List<long>> neighbors,
        HashSet<long> goals,
        List<long> origins,
        DelveRouteOptions options)
    {
        // Once a leg reaches the explored network, it can use its other exits without
        // spending backtrack budget on each tile. The path still follows confirmed links.
        HashSet<long> exploredNetwork = new(origins);
        Queue<long> networkPending = new(origins);
        while (networkPending.TryDequeue(out long explored))
        {
            if (!neighbors.TryGetValue(explored, out var connected))
                continue;
            foreach (long next in connected)
                if (cells[next].Visited && exploredNetwork.Add(next))
                    networkPending.Enqueue(next);
        }

        // The cost of a leg depends on every encounter cleared by the earlier legs.
        // Compare more stop orders for small groups and bound the work on large charts.
        int width = goals.Count <= 4 ? 24 : goals.Count <= 8 ? 6 : goals.Count <= 16 ? 2 : 1;
        List<Tour> tours = [new(null, [], [], 0, 0, 0, 0)];
        List<Tour> nextTours = [];
        Dictionary<(long Cell, int Visited), Step> previous = [];
        PriorityQueue<(long Cell, int Visited), ((int, int, int, int) Cost, int Order)> pending = new();
        HashSet<long> found = [];
        int order = 0;
        Tour? best = null;
        for (int stop = 0; stop < goals.Count; stop++)
        {
            nextTours.Clear();
            foreach (Tour tour in tours)
            {
                previous.Clear();
                pending.Clear();
                found.Clear();
                int sequence = 0;
                if (tour.Last != null)
                    AddStart(tour.Last.Target);
                else
                    foreach (long origin in origins)
                        AddStart(origin);

                while (pending.TryDequeue(out var state, out var rank))
                {
                    Step step = previous[state];
                    if (rank.Cost != step.Rank)
                        continue;
                    long cell = state.Cell;
                    if (goals.Contains(cell) && !tour.Targets.Contains(cell))
                    {
                        if (!found.Add(cell))
                            continue;
                        int encounters = tour.Cleared.Count + step.Encounters;
                        int tiles = tour.Tiles + step.Tiles;
                        int discount = tour.Discount + step.Discount;
                        int avoid = tour.Avoid + step.Avoid;
                        if (nextTours.Count < width || (Score(encounters, discount, avoid), tiles, -discount, order).CompareTo(nextTours[^1].Rank) < 0)
                        {
                            List<long> path = [];
                            HashSet<long> cleared = new(tour.Cleared);
                            for (var node = state; ; node = previous[node].Parent)
                            {
                                path.Add(node.Cell);
                                if (DelveTargetRoutes.IsUnfinished(cells[node.Cell]))
                                    cleared.Add(node.Cell);
                                if (node == previous[node].Parent)
                                    break;
                            }
                            path.Reverse();
                            HashSet<long> visited = new(tour.Targets) { cell };
                            nextTours.Add(new Tour(new Leg(tour.Last, path, cell, encounters), cleared, visited, tiles, discount, avoid, order++));
                            nextTours.Sort(static (left, right) => left.Rank.CompareTo(right.Rank));
                            if (nextTours.Count > width)
                                nextTours.RemoveAt(width);
                        }
                        if (found.Count >= width)
                            break;
                        continue; // Passing an unfinished target makes it the next stop.
                    }

                    if (!neighbors.TryGetValue(cell, out var adjacent))
                        continue;
                    foreach (long next in adjacent)
                    {
                        bool usesExploredNetwork = exploredNetwork.Contains(cell) && exploredNetwork.Contains(next);
                        int backtrack = step.Visited + (cells[next].Visited && !usesExploredNetwork ? 1 : 0);
                        if (backtrack > MaxVisitedTilesPerLeg)
                            continue;
                        bool unfinished = DelveTargetRoutes.IsUnfinished(cells[next]) && !tour.Cleared.Contains(next);
                        int avoid = step.Avoid + (options.AvoidTimeLostCavern && cells[next].TimeLostCavern ? 1 : 0);
                        Step candidate = new(state, step.Encounters + (unfinished ? 1 : 0), backtrack, step.Tiles + 1,
                            step.Discount + (unfinished ? options.Discount(cells[next].EncounterKind) : 0), avoid);
                        // A cheaper arrival can spend more of the backtrack budget and leave a later edge unreachable.
                        bool dominated = false;
                        for (int visited = 0; visited <= backtrack; visited++)
                        {
                            if (!previous.TryGetValue((next, visited), out Step existing) || existing.Rank.CompareTo(candidate.Rank) > 0)
                                continue;
                            dominated = true;
                            break;
                        }
                        if (dominated)
                            continue;
                        var nextState = (next, backtrack);
                        previous[nextState] = candidate;
                        pending.Enqueue(nextState, (candidate.Rank, sequence++));
                    }
                }

                void AddStart(long origin)
                {
                    var state = (origin, 0);
                    Step start = new(state, 0, 0, 0, 0, 0);
                    previous.Add(state, start);
                    pending.Enqueue(state, (start.Rank, sequence++));
                }
            }

            if (nextTours.Count == 0)
                break; // No remaining goal is reachable within the backtrack budget.
            best = nextTours[0];
            (tours, nextTours) = (nextTours, tours);
        }
        return best;
    }
}
