namespace ClickIt.Features.Essence
{
    public class EssenceService(ClickItSettings settings)
    {
        // The corruption-only essences: the ones a corruption can add, and the ones a second corruption can ruin.
        private static readonly string[] SpecialEssenceNames =
        [
            "Essence of Hysteria", "Essence of Insanity", "Essence of Horror",
            "Essence of Delirium", "Essence of Desolation", "Essence of Trickery"
        ];

        private readonly ClickItSettings _settings = settings;

        internal static bool HasCorruptionSelection(ClickItSettings settings)
        {
            if (settings.CorruptAllEssences.Value)
                return true;
            lock (settings.EssenceFilterSync)
            {
                if (!HostGame.IsPoE2)
                    return (settings.EssenceCorruptNames?.Count ?? 0) > 0
                        || ((settings.EssenceDontCorruptNames?.Count ?? 0) == 0 && settings.GetCorruptEssenceNames().Count > 0);
                if (settings.EssenceCorruptNames != null)
                    foreach (string name in settings.EssenceCorruptNames)
                        if (ClickItSettings.PoE2EssenceTableNames.Contains(name, StringComparer.OrdinalIgnoreCase))
                            return true;
                return (settings.EssenceCorruptNames?.Count ?? 0) == 0
                    && (settings.EssenceDontCorruptNames?.Count ?? 0) == 0
                    && settings.GetCorruptEssenceNames().Count > 0;
            }
        }

        public bool ShouldCorruptEssence(Element? label)
            => ShouldCorruptEssence(label == null ? null : new ElementAdapter(label));

        /// <summary>
        /// Whether the corruption table selects an essence, ignoring whether it already reads "Corrupted". Used by the
        /// second-corruption path, which deliberately revisits an essence it corrupted once.
        /// </summary>
        public static bool IsSelectedForCorruption(ClickItSettings settings, IElementAdapter? label)
        {
            if (label == null)
                return false;

            if (settings.CorruptAllEssences.Value)
                return true;

            (IReadOnlyList<string> selectedEssences, IReadOnlyList<string> protectedEssences) = settings.GetEssenceCorruptionSelections();
            if (selectedEssences.Count == 0)
                return false;
            if (HostGame.IsPoE2)
            {
                // A valuable essence in Don't Corrupt protects the whole encounter, not just one line.
                if (LabelElementSearch.ElementContainsAnyStringsCore(label, protectedEssences, MatchesPoE2Essence))
                    return false;
            }
            return LabelElementSearch.ElementContainsAnyStringsCore(label, selectedEssences,
                HostGame.IsPoE2 ? MatchesPoE2Essence : null);
        }

        private static bool MatchesPoE2Essence(string text, string name)
        {
            int start = 0;
            while ((start = text.IndexOf(name, start, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                int end = start + name.Length;
                bool boundaryBefore = start == 0 || !char.IsLetterOrDigit(text[start - 1]);
                bool boundaryAfter = end == text.Length || !char.IsLetterOrDigit(text[end]);
                bool prefixedTier = name.StartsWith("Essence of ", StringComparison.OrdinalIgnoreCase)
                    && (text.AsSpan(0, start).EndsWith("Lesser ", StringComparison.OrdinalIgnoreCase)
                        || text.AsSpan(0, start).EndsWith("Greater ", StringComparison.OrdinalIgnoreCase)
                        || text.AsSpan(0, start).EndsWith("Perfect ", StringComparison.OrdinalIgnoreCase));
                if (boundaryBefore && boundaryAfter && !prefixedTier)
                    return true;
                start++;
            }
            return false;
        }

        /// <summary>
        /// Whether the corruption safeguards rule an essence out. They apply to every corruption, the first as well as
        /// the second: with them on, an essence that reads Deafening, or that is one of the special essences itself, is
        /// never corrupted. Kept as one rule so the first and second corruption paths cannot disagree.
        /// </summary>
        public static bool IsBlockedBySafeguard(ClickItSettings settings, IElementAdapter? label)
        {
            // A missing label is not the safeguard's to reject: the corruption check itself declines a null label.
            if (label == null)
                return false;

            if (settings.EssenceCorruptionSkipIfDeafening.Value
                && LabelElementSearch.ElementContainsAnyStringsCore(label, ["Deafening"]))
                return true;

            return settings.EssenceCorruptionSkipIfSpecialEssence.Value
                && (LabelElementSearch.ElementContainsAnyStringsCore(label, SpecialEssenceNames)
                    || (HostGame.IsPoE2 && LabelElementSearch.ElementContainsAnyStringsCore(label, ["Essence of the Abyss", "Essence of the Breach"])));
        }

        private bool ShouldCorruptEssence(IElementAdapter? label)
        {
            if (label == null)
                return false;
            if (LabelElementSearch.ElementContainsAnyStringsCore(label, ["Corrupted"]))
                return false;
            if (IsBlockedBySafeguard(_settings, label))
                return false;

            return IsSelectedForCorruption(_settings, label);
        }
    }
}
