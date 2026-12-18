namespace ClickIt.Features.Delve;

internal static class DelveRouteLineMerger
{
    internal static ScreenLine[][] MergeLegs(ScreenLine[][] legs)
        => legs.AsValueEnumerable().Select(static lines => MergeStraightRuns(lines)).ToArray();

    // Combine collinear segments once per capture so panning and drawing process one line per straight run.
    internal static ScreenLine[] MergeStraightRuns(ScreenLine[] lines)
    {
        if (lines.Length < 2)
            return lines;

        for (int i = 0; i < lines.Length; i++)
        {
            ScreenLine line = lines[i];
            lines[i] = new ScreenLine(NumericsVector2.Min(line.Start, line.End), NumericsVector2.Max(line.Start, line.End));
        }

        Array.Sort(lines, static (a, b) =>
        {
            bool horizontal = a.Start.Y == a.End.Y;
            int order = horizontal.CompareTo(b.Start.Y == b.End.Y);
            if (order != 0) return order;

            return horizontal
                ? CompareCoordinates(a.Start.Y, b.Start.Y, a.Start.X, b.Start.X)
                : CompareCoordinates(a.Start.X, b.Start.X, a.Start.Y, b.Start.Y);
        });

        int count = 1;
        for (int i = 1; i < lines.Length; i++)
        {
            ScreenLine prior = lines[count - 1];
            ScreenLine next = lines[i];
            bool joins = prior.Start.Y == prior.End.Y
                ? next.Start.Y == prior.Start.Y && next.End.Y == prior.Start.Y && next.Start.X <= prior.End.X
                : next.Start.X == prior.Start.X && next.End.X == prior.Start.X && next.Start.Y <= prior.End.Y;
            if (joins)
                lines[count - 1] = new ScreenLine(prior.Start, NumericsVector2.Max(prior.End, next.End));
            else
                lines[count++] = next;
        }

        return count == lines.Length ? lines : lines[..count];

        static int CompareCoordinates(float aFixed, float bFixed, float aAlong, float bAlong)
        {
            int order = aFixed.CompareTo(bFixed);
            return order != 0 ? order : aAlong.CompareTo(bAlong);
        }
    }
}
