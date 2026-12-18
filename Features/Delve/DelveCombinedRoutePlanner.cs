namespace ClickIt.Features.Delve;

internal static class DelveCombinedRoutePlanner
{
    // Limit backtracking outside continuous visited routes that connect to explored encounters.
    internal const int MaxVisitedTilesPerLeg = 5;

    internal readonly record struct StopKey(NumericsVector2 Position, DelveRouteTarget Target)
    {
        internal static StopKey FromCell(DelveRevealOverlay.ChartCell cell)
            => new(new NumericsVector2(cell.Rect.X, cell.Rect.Y), cell.Target);
    }

    internal readonly record struct RememberedStop(StopKey Key, int Number);

    internal static RememberedStop[] RememberStops(IReadOnlyDictionary<long, DelveRevealOverlay.ChartCell> cells,
        IReadOnlyDictionary<long, DelveTargetRoutes.Detour>? stops, IReadOnlyList<RememberedStop>? previous,
        RectangleF viewport, IReadOnlySet<NumericsVector2>? excluded)
    {
        RememberedStop[] current = stops == null ? [] : stops.OrderBy(static entry => entry.Value.Stop)
            .Select(entry => new RememberedStop(StopKey.FromCell(cells[entry.Key]), entry.Value.Stop)).ToArray();
        if (previous is not { Count: > 0 })
            return current;

        var currentKeys = current.AsValueEnumerable().Select(static stop => stop.Key).ToHashSet();
        if (current.Length > 0 && !previous.Any(stop => currentKeys.Contains(stop.Key)))
            return current; // The viewport now shows a different trip.

        var positions = previous.Select(static stop => stop.Key.Position).ToHashSet();
        Dictionary<NumericsVector2, DelveRevealOverlay.ChartCell> captured = [];
        foreach (var cell in cells.Values)
        {
            var position = new NumericsVector2(cell.Rect.X, cell.Rect.Y);
            if (positions.Contains(position))
                captured.TryAdd(position, cell);
        }

        List<RememberedStop> retained = [.. current];
        foreach (RememberedStop stop in previous)
        {
            if (currentKeys.Contains(stop.Key) || excluded?.Contains(stop.Key.Position) == true)
                continue;
            if (!captured.TryGetValue(stop.Key.Position, out var cell)
                || (!cell.Visited && !cell.Explored && (!cell.HasEncounter || cell.Target == stop.Key.Target)
                    && (current.Length == 0 || !cell.HasEncounter || !viewport.Intersects(cell.Rect))))
                retained.Add(stop);
        }
        return [.. retained];
    }

    private sealed record Leg(Leg? Previous, List<long> Path, long Target, int Encounters);
    private sealed record Tour(Leg? Last, HashSet<long> Cleared, HashSet<long> Targets, int Tiles, int Discount, int Avoid,
        int MatchingNumbers, int Order)
    {
        internal (int Cost, int Tiles, int Discount) Rank => (Score(Cleared.Count, Discount, Avoid), Tiles, -Discount);
        internal ((int Cost, int Tiles, int Discount) Rank, int NegatedMatches, int Order) SearchRank
            => (Rank, -MatchingNumbers, Order);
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
        DelveRouteOptions options,
        IReadOnlyList<RememberedStop>? rememberedStops = null)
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
            if (best is { Targets.Count: > 1 } && rememberedStops is { Count: > 0 })
            {
                var preferred = MatchRememberedStops(cells, group, rememberedStops, best.Targets.Count);
                int freshMatches = CountMatchingNumbers(best, preferred);
                if (freshMatches < preferred.Count)
                {
                    Tour? stable = FindTour(cells, neighbors, group, origins, options, preferred, best);
                    if (stable?.Last != null && stable.Targets.Count == best.Targets.Count)
                    {
                        int rank = stable.Rank.CompareTo(best.Rank);
                        if (rank < 0 || (rank == 0 && stable.Cleared.Count == best.Cleared.Count
                            && stable.MatchingNumbers > freshMatches))
                            best = stable;
                    }
                }
            }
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
                counts?.Add(leg.Target, leg.Encounters.ToString(CultureInfo.InvariantCulture));
            }
        }
    }

    private static Dictionary<long, int> MatchRememberedStops(IReadOnlyDictionary<long, DelveRevealOverlay.ChartCell> cells,
        HashSet<long> goals, IReadOnlyList<RememberedStop> rememberedStops, int stopCount)
    {
        Dictionary<StopKey, long> addresses = [];
        foreach (long goal in goals)
            addresses.TryAdd(StopKey.FromCell(cells[goal]), goal);

        Dictionary<long, int> preferred = [];
        foreach (RememberedStop stop in rememberedStops)
            if (stop.Number <= stopCount && addresses.Remove(stop.Key, out long address))
                preferred.Add(address, stop.Number);
        return preferred;
    }

    private static int CountMatchingNumbers(Tour tour, Dictionary<long, int> preferred)
    {
        int matches = 0;
        int number = tour.Targets.Count;
        for (Leg? leg = tour.Last; leg != null; leg = leg.Previous, number--)
            if (preferred.GetValueOrDefault(leg.Target) == number)
                matches++;
        return matches;
    }

    private static Tour? FindTour(
        IReadOnlyDictionary<long, DelveRevealOverlay.ChartCell> cells,
        Dictionary<long, List<long>> neighbors,
        HashSet<long> goals,
        List<long> origins,
        DelveRouteOptions options,
        Dictionary<long, int>? preferred = null,
        Tour? freshTour = null)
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
        List<Tour> tours = [new(null, [], [], 0, 0, 0, 0, 0)];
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
                    // The continuity pass may only match or improve the fresh trip cost.
                    if (freshTour != null
                        && (tour.Rank.Cost + step.Rank.Item1, tour.Tiles + step.Tiles)
                            .CompareTo((freshTour.Rank.Cost, freshTour.Tiles)) > 0)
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
                        int matches = tour.MatchingNumbers + (preferred?.GetValueOrDefault(cell) == stop + 1 ? 1 : 0);
                        if (freshTour?.Targets.Count == stop + 1 && encounters != freshTour.Cleared.Count)
                            matches = 0;
                        if (nextTours.Count < width
                            || ((Score(encounters, discount, avoid), tiles, -discount), -matches, order).CompareTo(nextTours[^1].SearchRank) < 0)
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
                            nextTours.Add(new Tour(new Leg(tour.Last, path, cell, encounters), cleared, visited, tiles, discount, avoid, matches, order++));
                            nextTours.Sort(static (left, right) => left.SearchRank.CompareTo(right.SearchRank));
                            if (nextTours.Count > width)
                                nextTours.RemoveAt(width);
                        }
                        if (found.Count >= (preferred == null ? width : goals.Count - stop))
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
                        int avoid = step.Avoid + ((options.AvoidTimeLostCavern && cells[next].TimeLostCavern)
                            || (options.AvoidStonewoodHollow && cells[next].StonewoodHollow)
                            || (options.AvoidAzurite3 && cells[next].AvoidAzurite3) ? 1 : 0);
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
