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
            if (EssenceHelperBridge.IsEnabled(settings))
                return true;
            if (settings.CorruptAllEssences.Value)
                return true;
            lock (settings.EssenceFilterSync)
            {
                if (!HostGame.IsPoE2)
                    return (settings.EssenceCorruptNames?.Count ?? 0) > 0
                        || ((settings.EssenceDontCorruptNames?.Count ?? 0) == 0 && settings.GetCorruptEssenceNames().Count > 0);
                if (settings.EssenceCorruptNames is { } names && names.AsValueEnumerable().Any(static name =>
                    ClickItSettings.PoE2EssenceTableNames.AsValueEnumerable().Contains(name, StringComparer.OrdinalIgnoreCase)))
                    return true;
                return (settings.EssenceCorruptNames?.Count ?? 0) == 0
                    && (settings.EssenceDontCorruptNames?.Count ?? 0) == 0
                    && settings.GetCorruptEssenceNames().Count > 0;
            }
        }

        public bool ShouldCorruptEssence(Element? label)
            => MeetsCorruptionRules(_settings, label == null ? null : new ElementAdapter(label), allowAlreadyCorrupted: false);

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

            IReadOnlyList<string> selectedEssences = settings.GetCorruptEssenceNames();
            if (selectedEssences.Count == 0)
                return false;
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

        internal static bool MeetsCorruptionRules(ClickItSettings settings, IElementAdapter? label, bool allowAlreadyCorrupted)
            => MeetsCorruptionRules(settings, label, allowAlreadyCorrupted, out _);

        internal static bool MeetsCorruptionRules(ClickItSettings settings, IElementAdapter? label, bool allowAlreadyCorrupted,
            out bool priceVeto)
        {
            priceVeto = false;
            if (label == null)
                return false;
            if (!allowAlreadyCorrupted && LabelElementSearch.ElementContainsAnyStringsCore(label, ["Corrupted"]))
                return false;
            if (IsBlockedBySafeguard(settings, label))
                return false;

            if (!IsSelectedForCorruption(settings, label))
                return false;
            PricingPreferences preferences = settings.Pricing;
            if (!preferences.Essence.Enabled)
                return true;

            bool isPoE2 = HostGame.IsPoE2;
            PricingSnapshot? snapshot = settings.TransientState.PricingSnapshot?.Invoke()
                .GetSelectedSnapshot(preferences, isPoE2 ? PricingHost.PoE2 : PricingHost.PoE1);
            IReadOnlyList<string>? names = snapshot == null ? null : EssenceEncounterLabelReader.Read(label.Underlying);
            priceVeto = EssenceEncounterPricePolicy.Evaluate(preferences, isPoE2, snapshot, names, names != null)
                == PricingDecision.Rejected;
            return !priceVeto;
        }
    }
}
