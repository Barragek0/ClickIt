namespace ClickIt.Core.Settings.Mechanics
{
    internal sealed record UltimatumModifierGroupEntry(string Id, string DisplayName, string[] Members);

    internal static class UltimatumModifierGroupCatalog
    {
        private static readonly string[] TierSuffixes = [" I", " II", " III", " IV"];

        public static readonly UltimatumModifierGroupEntry[] Groups = BuildGroups();
        public static readonly HashSet<string> TieredModifierNames = BuildTieredModifierNames();

        internal static bool TryGetUltimatumModifierBaseName(string modifierName, out string baseModifierName)
        {
            baseModifierName = string.Empty;
            if (string.IsNullOrWhiteSpace(modifierName))
                return false;

            string trimmed = modifierName.Trim();
            string? suffix = TierSuffixes.AsValueEnumerable().FirstOrDefault(candidate => trimmed.EndsWith(candidate, StringComparison.OrdinalIgnoreCase));
            if (suffix == null)
                return false;
            baseModifierName = trimmed[..^suffix.Length].Trim();
            return baseModifierName.Length > 0;
        }

        private static UltimatumModifierGroupEntry[] BuildGroups()
        {
            Dictionary<string, List<string>> membersByBase = new(StringComparer.OrdinalIgnoreCase);
            List<string> groupOrder = [];

            for (int i = 0; i < UltimatumModifiersConstants.AllModifierNamesWithStages.Length; i++)
            {
                string modifier = UltimatumModifiersConstants.AllModifierNamesWithStages[i];
                if (!TryGetUltimatumModifierBaseName(modifier, out string baseName))
                    continue;

                if (!membersByBase.TryGetValue(baseName, out List<string>? members))
                {
                    members = [];
                    membersByBase[baseName] = members;
                    groupOrder.Add(baseName);
                }

                members.Add(modifier);
            }

            return groupOrder.AsValueEnumerable().Where(baseName => membersByBase[baseName].Count != 0)
                .Select(baseName => new UltimatumModifierGroupEntry(baseName, baseName,
                    membersByBase[baseName].AsValueEnumerable().Distinct(StringComparer.OrdinalIgnoreCase).ToArray())).ToArray();
        }

        private static HashSet<string> BuildTieredModifierNames()
            => Groups.AsValueEnumerable()
                .SelectMany(static group => group.Members.AsValueEnumerable().Prepend(group.Id))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

    }
}
