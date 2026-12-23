namespace ClickIt.Features.Pricing;

// Searches a bounded beam of reward-focused blast positions. Placement and wire checks are supplied by the site snapshot.
internal static class ExpeditionValuableRoutePlanner
{
    internal readonly record struct Target(long Id, Vector2 Position, decimal Price);
    internal sealed record Plan(Vector2[] Placements, long[] Covered, decimal Value);
    private sealed record Candidate(Vector2 Point, int[] Covers, float WorstDistance);
    private sealed record State(Vector2[] Points, HashSet<int> Covered, decimal Value, float WorstDistance = 0);
    private const int CandidateLimit = 8192, BeamWidth = 12, OptionsPerState = 24, ReachLimit = 4096;

    internal static Plan? Find(Vector2 detonator, IReadOnlyList<Vector2> placed, IReadOnlyList<Target> targets,
        decimal threshold, float blast, float reach, int remaining, Func<Vector2, bool> canPlace,
        Func<Vector2, Vector2, bool> canReach, CancellationToken cancellation = default)
    {
        if (cancellation.IsCancellationRequested || !Valid(detonator) || placed == null || placed.Count > 512 || targets == null || targets.Count > 512 || threshold < 0m || !float.IsFinite(blast)
            || !float.IsFinite(reach) || blast <= 1f || reach <= 0f || remaining is < 0 or > 512
            || canPlace == null || canReach == null || placed.Any(point => !Valid(point)))
            return null;

        Target[] eligible = targets.Where(target => target.Id > 0 && Valid(target.Position) && target.Price > 0m && target.Price >= threshold)
            .OrderByDescending(target => target.Price).ToArray();
        if (eligible.Select(target => target.Id).Distinct().Count() != eligible.Length)
            return null;
        float radiusSquared = blast * blast;
        float reachSquared = reach * reach;
        if (!float.IsFinite(radiusSquared) || !float.IsFinite(reachSquared))
            return null;
        HashSet<int> already = [];
        decimal initialValue = 0m;
        for (int i = 0; i < eligible.Length; i++)
            if (placed.Any(point => Vector2.DistanceSquared(point, eligible[i].Position) <= radiusSquared))
            {
                already.Add(i);
                initialValue = Add(initialValue, eligible[i].Price);
            }
        State initial = new([], already, initialValue), best = initial;
        if (remaining == 0 || already.Count == eligible.Length)
            return MakePlan(best, eligible);

        List<Candidate> candidates = [];
        HashSet<Vector2> seen = [];
        Candidate CreateCandidate(Vector2 point)
        {
            int[] covers = Enumerable.Range(0, eligible.Length)
                .Where(i => Vector2.DistanceSquared(point, eligible[i].Position) <= radiusSquared).ToArray();
            return new(point, covers, covers.Length == 0 ? 0 : covers.Max(i => Vector2.DistanceSquared(point, eligible[i].Position)));
        }

        void Offer(Vector2 position)
        {
            if (candidates.Count >= CandidateLimit || cancellation.IsCancellationRequested || !Valid(position))
                return;
            Vector2 point = new(MathF.Round(position.X), MathF.Round(position.Y));
            if (!seen.Add(point) || !canPlace(point))
                return;
            Candidate candidate = CreateCandidate(point);
            if (candidate.Covers.Length != 0)
                candidates.Add(candidate);
        }

        foreach (Target target in eligible)
        {
            Offer(target.Position);
            for (int i = 0; i < 12; i++)
            {
                float angle = i * MathF.Tau / 12f;
                Offer(target.Position + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * blast);
            }
        }
        for (int i = 0; i < eligible.Length && candidates.Count < CandidateLimit && !cancellation.IsCancellationRequested; i++)
            for (int j = i + 1; j < eligible.Length && candidates.Count < CandidateLimit && !cancellation.IsCancellationRequested; j++)
            {
                Vector2 delta = eligible[j].Position - eligible[i].Position;
                float distance = delta.Length();
                if (distance < 0.01f || distance > 2f * blast)
                    continue;
                Vector2 middle = (eligible[i].Position + eligible[j].Position) / 2f;
                Offer(middle);
                Vector2 normal = new(-delta.Y / distance, delta.X / distance);
                Vector2 offset = normal * MathF.Sqrt(SystemMath.Max(0f, radiusSquared - distance * distance / 4f));
                Offer(middle + offset);
                Offer(middle - offset);
                float innerRadius = blast - 0.5f;
                if (distance <= 2f * innerRadius)
                {
                    offset = normal * MathF.Sqrt(SystemMath.Max(0f, innerRadius * innerRadius - distance * distance / 4f));
                    Offer(middle + offset);
                    Offer(middle - offset);
                }
            }

        List<State> beam = [initial];
        Dictionary<(Vector2, Vector2), bool> reachCache = [];
        int checks = 0;
        for (int depth = 0; depth < remaining && beam.Count != 0 && checks < ReachLimit && !cancellation.IsCancellationRequested; depth++)
        {
            bool finalThrow = depth + 1 == remaining;
            List<State> next = [];
            foreach (State state in beam)
            {
                Vector2 from = state.Points.Length > 0 ? state.Points[^1] : placed.Count > 0 ? placed[^1] : detonator;
                float maxTargetDistance = (remaining - depth) * reach + blast;
                var options = candidates.Where(candidate => Vector2.DistanceSquared(from, candidate.Point) <= reachSquared
                        && Spaced(candidate.Point, placed, state.Points))
                    .Select(candidate =>
                    {
                        var (gain, value) = Score(candidate, state, eligible, 0m);
                        return (Candidate: candidate, Gain: gain, Value: value);
                    })
                    .Where(option => option.Gain > 0)
                    .OrderByDescending(option => option.Value).ThenByDescending(option => option.Gain)
                    .ThenBy(option => option.Candidate.WorstDistance)
                    .ThenBy(option => Vector2.DistanceSquared(from, option.Candidate.Point))
                    .Take(OptionsPerState).Select(option => option.Candidate).ToList();

                // Bridge positions can have no immediate reward but open access to later remnants.
                if (!finalThrow)
                    foreach (Target target in eligible.Where((_, i) => !state.Covered.Contains(i))
                        .Where(target => Vector2.DistanceSquared(from, target.Position) <= maxTargetDistance * maxTargetDistance)
                        .OrderByDescending(target => target.Price).ThenBy(target => Vector2.DistanceSquared(from, target.Position)).Take(4))
                    {
                        Vector2 delta = target.Position - from;
                        float distance = delta.Length();
                        if (!float.IsFinite(distance) || distance < 1f)
                            continue;
                        Vector2 direction = delta / distance;
                        foreach (float fraction in new[] { 0.9f, 0.7f, 0.5f })
                        {
                            foreach (float angle in new[] { 0f, -MathF.PI / 4f, MathF.PI / 4f })
                            {
                                Vector2 turn = new(direction.X * MathF.Cos(angle) - direction.Y * MathF.Sin(angle),
                                    direction.X * MathF.Sin(angle) + direction.Y * MathF.Cos(angle));
                                Vector2 point = from + turn * MathF.Min(reach * fraction, distance);
                                point = new(MathF.Round(point.X), MathF.Round(point.Y));
                                if (Valid(point) && Spaced(point, placed, state.Points) && canPlace(point))
                                    options.Add(CreateCandidate(point));
                            }
                        }
                    }

                foreach (Candidate candidate in options.DistinctBy(candidate => candidate.Point))
                {
                    if (cancellation.IsCancellationRequested || checks >= ReachLimit)
                        break;
                    float worstDistance = SystemMath.Max(state.WorstDistance, candidate.WorstDistance);
                    if (finalThrow || best.Covered.Count == eligible.Length)
                    {
                        // These branches cannot lead to a deeper search. Skip wire routing if they cannot win.
                        var (gain, projectedValue) = Score(candidate, state, eligible, state.Value);
                        if (!Better(projectedValue, state.Covered.Count + gain, state.Points.Length + 1, worstDistance, best))
                            continue;
                    }
                    if (!reachCache.TryGetValue((from, candidate.Point), out bool reachable))
                    {
                        checks++;
                        reachable = canReach(from, candidate.Point);
                        reachCache[(from, candidate.Point)] = reachable;
                    }
                    if (!reachable)
                        continue;
                    HashSet<int> covered = new(state.Covered);
                    decimal value = state.Value;
                    foreach (int index in candidate.Covers)
                        if (covered.Add(index))
                            value = Add(value, eligible[index].Price);
                    State made = new([.. state.Points, candidate.Point], covered, value, worstDistance);
                    if (!finalThrow)
                        next.Add(made);
                    if (Better(value, covered.Count, made.Points.Length, worstDistance, best))
                        best = made;
                }
            }
            if (best.Covered.Count == eligible.Length)
                break;
            int throwsLeft = remaining - depth - 1;
            beam = next.Select(state => (State: state, Potential: Potential(state, eligible, throwsLeft, reach, blast)))
                .Where(option => option.Potential >= best.Value).OrderByDescending(option => option.Potential)
                .ThenByDescending(option => option.State.Value).ThenByDescending(option => option.State.Covered.Count)
                .ThenBy(option => option.State.WorstDistance).Take(BeamWidth).Select(option => option.State).ToList();
        }
        return cancellation.IsCancellationRequested ? null : MakePlan(best, eligible);
    }

    private static bool Valid(Vector2 point) => float.IsFinite(point.X) && float.IsFinite(point.Y) && point.X >= 0f && point.Y >= 0f;
    private static decimal Add(decimal left, decimal right) => right > decimal.MaxValue - left ? decimal.MaxValue : left + right;
    private static (int Gain, decimal Value) Score(Candidate candidate, State state, IReadOnlyList<Target> targets, decimal value)
    {
        int gain = 0;
        foreach (int index in candidate.Covers)
            if (!state.Covered.Contains(index))
            {
                gain++;
                value = Add(value, targets[index].Price);
            }
        return (gain, value);
    }

    private static decimal Potential(State state, IReadOnlyList<Target> targets, int throwsLeft, float reach, float blast)
    {
        float maxDistance = throwsLeft * reach + blast;
        float maxDistanceSquared = maxDistance * maxDistance;
        Vector2 from = state.Points[^1];
        decimal potential = state.Value;
        for (int i = 0; i < targets.Count; i++)
            if (!state.Covered.Contains(i) && Vector2.DistanceSquared(from, targets[i].Position) <= maxDistanceSquared)
                potential = Add(potential, targets[i].Price);
        return potential;
    }
    internal static bool Spaced(Vector2 point, IReadOnlyList<Vector2> explosives)
        => explosives.All(other => Vector2.DistanceSquared(point, other) > 400f);
    private static bool Spaced(Vector2 point, IReadOnlyList<Vector2> placed, IReadOnlyList<Vector2> planned)
        => Spaced(point, placed) && Spaced(point, planned);
    private static bool Better(decimal value, int coverage, int length, float worstDistance, State best)
        => value > best.Value || value == best.Value && (coverage > best.Covered.Count
            || coverage == best.Covered.Count && (length < best.Points.Length || length == best.Points.Length && worstDistance < best.WorstDistance));
    private static Plan MakePlan(State state, IReadOnlyList<Target> targets)
        => new(state.Points, state.Covered.OrderBy(index => index).Select(index => targets[index].Id).ToArray(), state.Value);
}
