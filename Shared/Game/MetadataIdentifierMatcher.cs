namespace ClickIt.Shared.Game
{
    internal static class MetadataIdentifierMatcher
    {
        private static bool IsPathBoundary(char c)
        {
            return !char.IsLetterOrDigit(c);
        }

        private static bool ContainsWithPathBoundaries(string source, string fragment)
        {
            if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(fragment))
                return false;

            int searchStart = 0;
            while (searchStart < source.Length)
            {
                int index = source.IndexOf(fragment, searchStart, StringComparison.OrdinalIgnoreCase);
                if (index < 0)
                    return false;

                bool hasStartBoundary = index == 0 || IsPathBoundary(source[index - 1]);
                int endIndex = index + fragment.Length;
                bool hasEndBoundary = endIndex == source.Length || IsPathBoundary(source[endIndex]);

                if (hasStartBoundary && hasEndBoundary)
                    return true;

                searchStart = index + 1;
            }

            return false;
        }

        internal static bool ContainsSingle(string metadataPath, string itemName, string identifier)
        {
            metadataPath ??= string.Empty;
            itemName ??= string.Empty;
            identifier ??= string.Empty;

            if (identifier.Length == 0)
                return false;

            if (identifier.StartsWith("all:", StringComparison.OrdinalIgnoreCase))
            {
                ReadOnlySpan<char> remaining = identifier.AsSpan(4);
                int count = 0;
                while (!remaining.IsEmpty)
                {
                    int separator = remaining.IndexOf('|');
                    ReadOnlySpan<char> term = (separator < 0 ? remaining : remaining[..separator]).Trim();
                    if (term.IsEmpty || (term.Equals("StrongBoxes", StringComparison.OrdinalIgnoreCase)
                        ? !ContainsWithPathBoundaries(metadataPath, "StrongBoxes")
                        : !metadataPath.AsSpan().Contains(term, StringComparison.OrdinalIgnoreCase)))
                        return false;
                    count++;
                    if (separator < 0)
                        return count > 1;
                    remaining = remaining[(separator + 1)..];
                }
                return false;
            }

            if (identifier.StartsWith("name:", StringComparison.OrdinalIgnoreCase))
            {
                ReadOnlySpan<char> nameFragment = identifier.AsSpan("name:".Length..).Trim();
                return !nameFragment.IsEmpty
                    && itemName.AsSpan().Contains(nameFragment, StringComparison.OrdinalIgnoreCase);
            }

            if (HostGame.IsPoE2 && identifier.StartsWith("Items/", StringComparison.OrdinalIgnoreCase))
            {
                int searchStart = 0;
                while (searchStart < metadataPath.Length)
                {
                    int index = metadataPath.IndexOf(identifier, searchStart, StringComparison.OrdinalIgnoreCase);
                    if (index < 0)
                        return false;
                    if (index == 0 || metadataPath[index - 1] == '/')
                        return true;
                    searchStart = index + 1;
                }
                return false;
            }

            bool strongboxIdentifier = identifier.Contains("StrongBoxes/", StringComparison.OrdinalIgnoreCase);

            if (strongboxIdentifier && ContainsWithPathBoundaries(metadataPath, identifier))
                return true;

            if (!strongboxIdentifier && metadataPath.Contains(identifier, StringComparison.OrdinalIgnoreCase))
                return true;

            return identifier.StartsWith("Items/", StringComparison.OrdinalIgnoreCase)
                && metadataPath.Contains("Metadata/" + identifier, StringComparison.OrdinalIgnoreCase);
        }

        internal static bool ContainsAny(string metadataPath, string itemName, IReadOnlyList<string> identifiers)
        {
            if (identifiers == null || identifiers.Count == 0)
                return false;

            for (int i = 0; i < identifiers.Count; i++)
                if (ContainsSingle(metadataPath, itemName, identifiers[i] ?? string.Empty))
                    return true;


            return false;
        }
    }
}
