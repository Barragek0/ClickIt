namespace ClickIt.Features.Delve;

[Flags]
internal enum DelveRouteTarget
{
    None = 0,
    Aul = 1,
    Lich = 2,
    Architect = 4,
    CrystalSpire = 8,
    MoltenCavity = 16,
    HumidFissure = 32,
    MinionAuraItems = 64,
    TimeLostCavern = 128,
    StonewoodHollow = 256,
    HauntedTomb = 512,
    SmugglersStash = 1024,
    Azurite1 = 2048,
    Azurite2 = 4096,
    Azurite3 = 8192
}

internal readonly record struct DelveRouteOptions(int Discounts, bool CombineTargets = false, bool AvoidTimeLostCavern = false,
    bool AvoidStonewoodHollow = false, bool AvoidAzurite3 = false)
{

    internal const string InstantEncounters = "Instant Encounters";
    // Saved orders from before the rename still use the old key.
    private const string LegacyInstantEncounters = "City Encounters";
    // Instant encounters finish as soon as you arrive, so they are worth more than the node
    // they sit on. Add chart names or icon asset names here to include another encounter.
    private static readonly string[] InstantEncounterNames =
    [
        "Primeval Chamber",
        "Primeval Ruins",
        "Abyssal Chamber",
        "Abyssal City",
        "Ruined Chamber",
        "Vaal Outpost",
        "Inhospitable Camp",
        "Lifeless Camp",
        "Ravaged Camp",
        "Mouldy Camp",
        "Singed Camp",
        "Wretched Camp"
    ];
    private static readonly string[] InstantEncounterAssets = ["ProtoVaalCity", "AbyssalCity", "VaalCity"];
    // Store costs in quarter encounters so score comparisons stay exact.
    internal const int EncounterCost = 4;
    // Large enough to route around an avoided node, but finite so a blocked chart still reaches its targets.
    internal const int AvoidPenalty = 4 * EncounterCost;
    private const int DiscountBits = 3;
    private const int CityKind = 1;
    private const int CavityKind = 2;
    private const int VaultKind = 3;
    private const string Cavity = "Azurite Cavity";
    private const string Vault = "Azurite Vault";

    internal static string[] GetPriorityOrder(ClickItSettings settings)
    {
        int order = GetPackedOrder(settings);
        return [PriorityKey((order >> 4) & 3), PriorityKey((order >> 2) & 3), PriorityKey(order & 3)];
    }

    private static string PriorityKey(int kind) => kind switch
    {
        CityKind => InstantEncounters,
        CavityKind => Cavity,
        _ => Vault
    };

    private static int GetPackedOrder(ClickItSettings settings)
    {
        int order = 0;
        int seen = 0;
        List<string>? saved = settings.DelveEncounterPriorityOrder;
        // Older orders predate the movable instant row.
        if (saved?.Contains(InstantEncounters) != true && saved?.Contains(LegacyInstantEncounters) != true)
            Append(CityKind);
        if (saved != null)
        {
            foreach (string name in saved)
                Append(Classify(name));
        }
        for (int kind = CityKind; kind <= VaultKind; kind++)
            Append(kind);
        return order;

        void Append(int kind)
        {
            if (kind == 0 || (seen & (1 << kind)) != 0)
                return;
            seen |= 1 << kind;
            order = (order << 2) | kind;
        }
    }

    internal static bool IsPriorityEnabled(ClickItSettings settings, string key)
    {
        int kind = Classify(key);
        if (kind != 0 && settings.EnabledDelveEncounterPriorities is { } enabled)
            foreach (string name in enabled)
                if (Classify(name) == kind)
                    return true;
        return false;
    }

    internal static int DiscountAtRow(int row) => EncounterCost - row;

    internal static DelveRouteOptions FromSettings(ClickItSettings settings)
    {
        int discounts = 0;
        if (settings.EnabledDelveEncounterPriorities is { Count: > 0 })
        {
            int order = GetPackedOrder(settings);
            for (int row = 0; row < 3; row++)
            {
                int kind = (order >> ((2 - row) * 2)) & 3;
                if (IsPriorityEnabled(settings, PriorityKey(kind)))
                    discounts |= DiscountAtRow(row) << (kind * DiscountBits);
            }
        }

        return new(discounts, settings.CombineDelveTargetRoutes.Value,
            settings.AvoidDelveTimeLostCavern.Value && !settings.TargetDelveTimeLostCavern.Value,
            settings.AvoidDelveStonewoodHollow.Value && !settings.TargetDelveStonewoodHollow.Value,
            settings.AvoidDelveAzurite3.Value && !settings.TargetDelveAzurite3.Value);
    }

    internal static string PriorityDisplayName(string key) => key switch
    {
        Cavity => "Azurite I",
        Vault => "Azurite II",
        _ => key
    };

    internal static int Classify(string name, string? asset = null)
    {
        if (asset != null)
        {
            if (InstantEncounterAssets.Contains(asset))
                return CityKind;
            if (asset == "AzuriteVein")
                return CavityKind;
            if (asset == "AzuriteVeinII")
                return VaultKind;
            if (asset is "BossProtoVaal" or "BossAbyss" or "BossVaalCity" or "AzuriteVeinIII")
                return 0;
        }

        if (name is InstantEncounters or LegacyInstantEncounters || InstantEncounterNames.Contains(name))
            return CityKind;
        return name switch
        {
            Cavity => CavityKind,
            Vault => VaultKind,
            _ => 0
        };
    }

    internal int Discount(int kind) => (Discounts >> (kind * DiscountBits)) & ((1 << DiscountBits) - 1);
}
internal static class DelveTargetRoutes
{
    private readonly record struct RouteStep(long Parent, int Tiles, int RemainingNodes, int WeightedCost);
    internal readonly record struct Detour(int Stop, IReadOnlyList<long>? Path = null);

    // Explains why a route search produced no line: whether any target cells were captured at
    // all, whether the viewport gate removed them, and whether any explored start existed.
    internal sealed class DelveRouteDiagnostics
    {
        internal int MatchedTargets { get; private set; }
        internal int ExcludedByViewport { get; private set; }
        internal string Goals { get; private set; } = string.Empty;
        internal string GoalLinks { get; private set; } = string.Empty;
        internal int Starts { get; private set; }
        internal int RouteCount { get; private set; }
        internal int Reachable { get; private set; }
        internal int GoalEdges { get; private set; }

        internal void Capture(int matchedTargets, int excludedByViewport, List<string> goals)
        {
            MatchedTargets = matchedTargets;
            ExcludedByViewport = excludedByViewport;
            Goals = goals.Count == 0 ? "none" : string.Join(", ", goals);
        }

        internal void CaptureLinks(string goalLinks, int starts)
        {
            GoalLinks = goalLinks;
            Starts = starts;
        }

        internal void CaptureRoutes(int routeCount) => RouteCount = routeCount;

        // Reachable counts cells joined to the explored starts by validated shared-edge links;
        // GoalEdges counts the validated links touching a goal. A goal can record a neighbour yet
        // keep zero edges once the geometry test rejects the pair, which strands it silently.
        internal void CaptureGraph(int reachable, int goalEdges)
        {
            Reachable = reachable;
            GoalEdges = goalEdges;
        }
    }

    // How many cells the validated edges actually join to the explored starts. If this stays small
    // while Starts is large, the captured links failed the shared-edge test and the graph is split.
    private static int CountReachable(Dictionary<long, List<long>> neighbors, List<(long Address, float Y, float X)> starts)
    {
        HashSet<long> seen = new(starts.Count);
        Queue<long> pending = new(starts.Count);
        foreach ((long address, _, _) in starts)
            if (seen.Add(address))
                pending.Enqueue(address);

        while (pending.TryDequeue(out long cell))
        {
            if (!neighbors.TryGetValue(cell, out List<long>? adjacent))
                continue;
            foreach (long next in adjacent)
                if (seen.Add(next))
                    pending.Enqueue(next);
        }

        return seen.Count;
    }

    // These are the goal's outgoing links. A neighbor may also report a one-sided incoming link.
    private static string DescribeGoalLinks(IReadOnlyDictionary<long, DelveRevealOverlay.ChartCell> cells, List<long> goals)
    {
        List<string> parts = new(goals.Count);
        foreach (long goal in goals)
        {
            long[] links = cells[goal].Links;
            int present = 0;
            foreach (long neighbor in links)
                if (cells.ContainsKey(neighbor))
                    present++;
            parts.Add($"{goal}:links={links.Length} present={present}");
        }

        return string.Join(", ", parts);
    }

    internal static DelveRouteTarget GetSelectedTargets(ClickItSettings settings)
        => settings.ShowDelveTargetRoutes.Value
            ? (settings.TargetDelveAul.Value ? DelveRouteTarget.Aul : DelveRouteTarget.None)
                | (settings.TargetDelveLich.Value ? DelveRouteTarget.Lich : DelveRouteTarget.None)
                | (settings.TargetDelveArchitect.Value ? DelveRouteTarget.Architect : DelveRouteTarget.None)
                | (settings.TargetDelveCrystalSpire.Value ? DelveRouteTarget.CrystalSpire : DelveRouteTarget.None)
                | (settings.TargetDelveMoltenCavity.Value ? DelveRouteTarget.MoltenCavity : DelveRouteTarget.None)
                | (settings.TargetDelveHumidFissure.Value ? DelveRouteTarget.HumidFissure : DelveRouteTarget.None)
                | (settings.TargetDelveMinionAuraItems.Value ? DelveRouteTarget.MinionAuraItems : DelveRouteTarget.None)
                | (settings.TargetDelveTimeLostCavern.Value ? DelveRouteTarget.TimeLostCavern : DelveRouteTarget.None)
                | (settings.TargetDelveStonewoodHollow.Value ? DelveRouteTarget.StonewoodHollow : DelveRouteTarget.None)
                | (settings.TargetDelveHauntedTomb.Value ? DelveRouteTarget.HauntedTomb : DelveRouteTarget.None)
                | (settings.TargetDelveSmugglersStash.Value ? DelveRouteTarget.SmugglersStash : DelveRouteTarget.None)
                | (settings.TargetDelveAzurite1.Value ? DelveRouteTarget.Azurite1 : DelveRouteTarget.None)
                | (settings.TargetDelveAzurite2.Value ? DelveRouteTarget.Azurite2 : DelveRouteTarget.None)
                | (settings.TargetDelveAzurite3.Value ? DelveRouteTarget.Azurite3 : DelveRouteTarget.None)
            : DelveRouteTarget.None;

    internal static DelveRouteTarget Classify(string name, string? asset)
        => (asset, name) switch
        {
            ("BossProtoVaal", _) => DelveRouteTarget.Aul,
            ("BossAbyss", _) => DelveRouteTarget.Lich,
            ("BossVaalCity", _) => DelveRouteTarget.Architect,
            ("Minion", _) => DelveRouteTarget.MinionAuraItems,
            ("AzuriteVein", _) => DelveRouteTarget.Azurite1,
            ("AzuriteVeinII", _) => DelveRouteTarget.Azurite2,
            ("AzuriteVeinIII", _) => DelveRouteTarget.Azurite3,
            (_, "Crystal Spire") => DelveRouteTarget.CrystalSpire,
            (_, "Molten Cavity") => DelveRouteTarget.MoltenCavity,
            (_, "Humid Fissure") => DelveRouteTarget.HumidFissure,
            (_, "Time-Lost Cavern") => DelveRouteTarget.TimeLostCavern,
            (_, "Stonewood Hollow") => DelveRouteTarget.StonewoodHollow,
            (_, "Haunted Tomb") => DelveRouteTarget.HauntedTomb,
            ("Fossil", "Smuggler's Stash") => DelveRouteTarget.SmugglersStash,
            _ => DelveRouteTarget.None
        };

    internal static HashSet<(long, long)> FindShortestRoutes(
        IReadOnlyDictionary<long, DelveRevealOverlay.ChartCell> cells,
        List<DelveRevealOverlay.CellLink> links,
        DelveRouteTarget targets,
        Dictionary<long, string>? counts,
        DelveRouteOptions options = default,
        Dictionary<long, Detour>? detours = null,
        Dictionary<(long, long), int>? routeLegs = null,
        RectangleF? goalViewport = null,
        DelveRouteDiagnostics? diagnostics = null,
        IReadOnlySet<NumVector2>? excludedTargets = null,
        IReadOnlyList<DelveCombinedRoutePlanner.RememberedStop>? rememberedStops = null)
    {
        HashSet<(long, long)> routes = [];
        List<long> goals = [];
        List<(long Address, float Y, float X)> starts = [];
        // Only a combined trip is limited to the viewport; individual routes keep covering
        // the whole captured chart.
        RectangleF? viewport = options.CombineTargets ? goalViewport : null;
        int matchedTargets = 0;
        int excludedByViewport = 0;
        List<string>? goalNames = diagnostics != null ? [] : null;
        foreach ((long address, var cell) in cells)
        {
            if (cell.Explored)
            {
                starts.Add((address, cell.Rect.Y, cell.Rect.X));
                continue;
            }

            if ((cell.Target & targets) == 0
                || (options.CombineTargets && excludedTargets?.Contains(new NumVector2(cell.Rect.X, cell.Rect.Y)) == true))
                continue;

            matchedTargets++;
            if (!WithinGoalViewport(cell.Rect, viewport))
            {
                excludedByViewport++;
                continue;
            }

            goals.Add(address);
            goalNames?.Add($"{cell.Target}@({cell.Rect.X:0},{cell.Rect.Y:0})");
        }

        if (diagnostics != null)
        {
            diagnostics.Capture(matchedTargets, excludedByViewport, goalNames!);
            diagnostics.CaptureLinks(DescribeGoalLinks(cells, goals), starts.Count);
        }
        if (goals.Count == 0 || (starts.Count == 0 && diagnostics == null))
            return routes;

        starts.Sort(static (a, b) =>
        {
            int order = a.Y.CompareTo(b.Y);
            if (order == 0) order = a.X.CompareTo(b.X);
            return order == 0 ? a.Address.CompareTo(b.Address) : order;
        });
        Dictionary<long, RouteStep> previous = [];
        // Avoiding a node also needs the weighted search, even with every priority row off.
        bool weightedSearch = options.Discounts != 0 || options.AvoidTimeLostCavern
            || options.AvoidStonewoodHollow || options.AvoidAzurite3;
        Queue<long>? pending = weightedSearch ? null : new(starts.Count);
        PriorityQueue<long, (int Cost, int Tiles, int Sequence)>? weighted = weightedSearch ? new(starts.Count) : null;
        int sequence = 0;
        for (int i = 0; i < starts.Count; i++)
        {
            long address = starts[i].Address;
            previous.Add(address, new RouteStep(address, 0, 0, 0));
            Enqueue(address, previous[address]);
        }

        Dictionary<long, List<long>> neighbors = [];
        for (int i = 0; i < links.Count; i++)
        {
            var link = links[i];
            AddNeighbor(link.Start, link.End);
            AddNeighbor(link.End, link.Start);
        }

        // Chunk traversal order and addresses can change when the chart streams new cells.
        // Use chart positions so equal-length paths keep the same preference.
        Comparison<long> comparePosition = (left, right) =>
        {
            RectangleF a = cells[left].Rect;
            RectangleF b = cells[right].Rect;
            int rows = a.Y.CompareTo(b.Y);
            return rows != 0 ? rows : a.X.CompareTo(b.X);
        };
        foreach (List<long> adjacent in neighbors.Values)
            adjacent.Sort(comparePosition);

        if (diagnostics != null)
        {
            int goalEdges = 0;
            foreach (long goal in goals)
                if (neighbors.TryGetValue(goal, out List<long>? goalNeighbors))
                    goalEdges += goalNeighbors.Count;
            diagnostics.CaptureGraph(CountReachable(neighbors, starts), goalEdges);
        }

        if (starts.Count == 0)
            return routes;

        if (options.CombineTargets && detours != null && routeLegs != null && goals.Count > 1)
            DelveCombinedRoutePlanner.Plan(cells, neighbors, goals, starts.Select(start => start.Address).ToArray(),
                routes, routeLegs, detours, counts, options, rememberedStops);

        // Offscreen targets can be traversed, but only the selected goals can finish the search.
        HashSet<long> unresolvedGoals = new(goals);
        if (detours != null)
            unresolvedGoals.ExceptWith(detours.Keys);
        if (unresolvedGoals.Count == 0)
        {
            diagnostics?.CaptureRoutes(routes.Count);
            return routes;
        }
        bool countEncounters = counts != null || weightedSearch || detours != null;
        while (TryTakeNext(out long address))
        {
            RouteStep parent = previous[address];
            if (weightedSearch && unresolvedGoals.Remove(address) && unresolvedGoals.Count == 0)
                break;
            if (!neighbors.TryGetValue(address, out var adjacent))
                continue;

            for (int i = 0; i < adjacent.Count; i++)
            {
                long next = adjacent[i];
                bool discovered = previous.TryGetValue(next, out RouteStep existing);
                if (discovered && !weightedSearch)
                    continue;

                var cell = cells[next];
                bool unfinished = countEncounters && IsUnfinished(cell);
                int cost = parent.WeightedCost;
                if (unfinished && weightedSearch)
                    cost += DelveRouteOptions.EncounterCost - options.Discount(cell.EncounterKind);
                if ((options.AvoidTimeLostCavern && cell.TimeLostCavern)
                    || (options.AvoidStonewoodHollow && cell.StonewoodHollow)
                    || (options.AvoidAzurite3 && cell.AvoidAzurite3))
                    cost += DelveRouteOptions.AvoidPenalty;
                RouteStep candidate = new(address, parent.Tiles + 1, parent.RemainingNodes + (unfinished ? 1 : 0), cost);
                if (discovered && (candidate.WeightedCost, candidate.Tiles).CompareTo((existing.WeightedCost, existing.Tiles)) >= 0)
                    continue;

                previous[next] = candidate;
                if (!weightedSearch && unresolvedGoals.Remove(next) && unresolvedGoals.Count == 0)
                    break;
                Enqueue(next, candidate);
            }
            if (!weightedSearch && unresolvedGoals.Count == 0)
                break;
        }

        HashSet<(long, long)> directEdges = detours is { Count: > 0 } ? [] : routes;
        for (int i = 0; i < goals.Count; i++)
        {
            long goal = goals[i];
            if (!previous.TryGetValue(goal, out var step))
                continue;

            if (detours?.ContainsKey(goal) == true)
                continue; // The combined route supplies this stop's path and count.

            WriteCount(goal, step.RemainingNodes);
            long address = goal;
            while (step.Parent != address)
            {
                var link = LinkKey(step.Parent, address);
                if (!directEdges.Add(link))
                    break;
                if (!ReferenceEquals(directEdges, routes))
                    routes.Add(link);
                address = step.Parent;
                step = previous[address];
            }
        }

        diagnostics?.CaptureRoutes(routes.Count);
        return routes;

        void Enqueue(long address, RouteStep step)
        {
            if (weighted != null)
                weighted.Enqueue(address, (step.WeightedCost, step.Tiles, sequence++));
            else
                pending!.Enqueue(address);
        }

        bool TryTakeNext(out long address)
        {
            if (weighted == null)
                return pending!.TryDequeue(out address);

            while (weighted.TryDequeue(out address, out var rank))
            {
                RouteStep step = previous[address];
                if (rank.Cost == step.WeightedCost && rank.Tiles == step.Tiles)
                    return true;
            }

            return false;
        }

        void WriteCount(long goal, int count)
            => counts?.Add(goal, count.ToString(System.Globalization.CultureInfo.InvariantCulture));

        void AddNeighbor(long first, long second)
        {
            if (!neighbors.TryGetValue(first, out var adjacent))
                neighbors.Add(first, adjacent = new List<long>(4));
            adjacent.Add(second);
        }
    }

    internal static bool IsUnfinished(DelveRevealOverlay.ChartCell cell)
        => cell is { HasEncounter: true, Visited: false, Explored: false };

    // A null viewport means the caller does not restrict goals at all.
    internal static bool WithinGoalViewport(RectangleF rect, RectangleF? goalViewport)
        => goalViewport is not { } bounds || bounds.Intersects(rect);

    internal static (long, long) LinkKey(long first, long second)
        => first < second ? (first, second) : (second, first);
}
