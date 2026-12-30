namespace ClickIt.Features.Essence;

internal static class EssenceEncounterLabelReader
{
    private const int MaximumElements = 96;
    private const int MaximumText = 2048;

    internal readonly record struct Row(string Name, Element? Element, int Line, int LineCount)
    {
        internal RectangleF GetLineRect(RectangleF bounds)
        {
            float height = bounds.Height / LineCount;
            return new(bounds.X, bounds.Y + Line * height, bounds.Width, height);
        }
    }

    public static IReadOnlyList<string>? Read(Element? root)
        => ReadRows(root)?.Select(row => row.Name).ToArray();

    internal static Element? ReadOverflowLine(Element root, int count)
    {
        string text = $"...and {count} other Essence{(count == 1 ? "" : "s")}";
        try
        {
            if (DynamicAccess.TryGetChildAtIndex(root, 1, out object? child) && child is Element container
                && container.Children is { } entries && entries.Count <= MaximumElements)
                for (int i = 0; i < entries.Count; i++)
                    if (entries[i] is { Address: not 0 } entry
                        && string.Equals(entry.TextNoTags?.Trim(), text, StringComparison.OrdinalIgnoreCase))
                        return entry;
            return LabelElementSearch.GetElementByString(root, text);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentOutOfRangeException or IndexOutOfRangeException
            or NullReferenceException or AccessViolationException)
        {
            return null;
        }
    }

    public static IReadOnlyList<Row>? ReadRows(Element? root)
    {
        if (root == null)
            return null;

        try
        {
            if (!DynamicAccess.TryGetChildAtIndex(root, 1, out object? child) || child is not Element container
                || container.Children is not { } entries)
                return null;

            int count = entries.Count;
            if (count > MaximumElements)
                return null;

            List<Row> rows = [];
            HashSet<long> visited = [];
            for (int i = 0; i < count; i++)
            {
                if (entries[i] is not { Address: not 0 } entry)
                    return null;
                if (!visited.Add(entry.Address))
                    continue;
                if (ReadTextRows(entry.TextNoTags ?? string.Empty, entry) is not { } entryRows
                    || rows.Count + entryRows.Count > MaximumElements)
                    return null;
                rows.AddRange(entryRows);
            }
            return rows.Count > 0 ? rows : null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentOutOfRangeException or IndexOutOfRangeException
            or NullReferenceException or AccessViolationException)
        {
            return null;
        }
    }

    internal static List<string>? ReadText(string text)
        => ReadTextRows(text, null)?.Select(row => row.Name).ToList();

    internal static List<Row>? ReadTextRows(string text, Element? element)
    {
        if (text.Length >= MaximumText)
            return null;
        if (!text.Contains("Essence of ", StringComparison.OrdinalIgnoreCase))
            return [];

        List<Row> names = [];
        string[] lines = text.Trim('\r', '\n').Split('\n', StringSplitOptions.TrimEntries);
        for (int i = 0; i < lines.Length; i++)
            if (lines[i].Contains("Essence of ", StringComparison.OrdinalIgnoreCase))
                names.Add(new(lines[i], element, i, lines.Length));
        return names;
    }
}
