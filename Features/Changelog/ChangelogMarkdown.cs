namespace ClickIt.Features.Changelog
{
    internal enum ChangelogLineKind { Heading, Bullet, Paragraph, Blank }
    internal enum ChangelogSpanKind { Text, Strong, Code, Link }

    internal readonly record struct ChangelogSpan(string Text, ChangelogSpanKind Kind, string? Url = null)
    {
        internal string[] Tokens { get; } = Regex.Split(Text, @"(?<=\s)(?=\S)|(?<=\S)(?=\s)");
    }
    internal readonly record struct ChangelogLine(ChangelogLineKind Kind, string Text, int Indent, int HeadingLevel, IReadOnlyList<ChangelogSpan> Spans);

    internal static class ChangelogMarkdown
    {
        private static readonly Regex Inline = new(@"\[([^\]]+)\]\((https?://[^)]+)\)|\*\*(.+?)\*\*|`([^`]+)`|(?<![\w(/])(https?://[^\s<>()]*[^\s<>().,;:!?])", RegexOptions.Compiled);

        internal static IReadOnlyList<ChangelogLine> Parse(string markdown)
        {
            var lines = new List<ChangelogLine>();
            foreach (string raw in markdown.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
            {
                string line = raw.TrimStart();
                int indent = SystemMath.Min((raw.Length - line.Length) / 2, 4);
                if (line.Length == 0)
                {
                    lines.Add(new ChangelogLine(ChangelogLineKind.Blank, string.Empty, 0, 0, []));
                    continue;
                }

                ChangelogLineKind kind = ChangelogLineKind.Paragraph;
                int marker = 0;
                while (marker < line.Length && line[marker] == '#') marker++;
                int headingLevel = 0;
                if (marker > 0 && marker <= 6 && marker < line.Length && line[marker] == ' ')
                {
                    kind = ChangelogLineKind.Heading;
                    headingLevel = marker;
                    line = line[(marker + 1)..];
                }
                else if (line.Length > 2 && (line[0] == '-' || line[0] == '*' || line[0] == '+') && line[1] == ' ')
                {
                    kind = ChangelogLineKind.Bullet;
                    line = line[2..];
                }

                var spans = new List<ChangelogSpan>();
                int previous = 0;
                foreach (Match match in Inline.Matches(line))
                {
                    if (match.Index > previous)
                        spans.Add(new ChangelogSpan(line[previous..match.Index], ChangelogSpanKind.Text));
                    if (match.Groups[1].Success)
                        spans.Add(new ChangelogSpan(match.Groups[1].Value, ChangelogSpanKind.Link, match.Groups[2].Value));
                    else if (match.Groups[3].Success)
                        spans.Add(new ChangelogSpan(match.Groups[3].Value, ChangelogSpanKind.Strong));
                    else if (match.Groups[4].Success)
                        spans.Add(new ChangelogSpan(match.Groups[4].Value, ChangelogSpanKind.Code));
                    else
                        spans.Add(new ChangelogSpan(match.Groups[5].Value, ChangelogSpanKind.Link, match.Groups[5].Value));
                    previous = match.Index + match.Length;
                }
                if (previous < line.Length)
                    spans.Add(new ChangelogSpan(line[previous..], ChangelogSpanKind.Text));
                lines.Add(new ChangelogLine(kind, string.Concat(spans.Select(static span => span.Text)), indent, headingLevel, spans));
            }
            return lines;
        }
    }
}
