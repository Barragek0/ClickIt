namespace ClickIt.Features.Click.Core
{
    internal static class CandidateRankingEngine
    {
        internal static bool ShouldPreferLostShipmentOverCandidates(
            in MechanicCandidateSignal lostShipment,
            in MechanicCandidateSignal label,
            in MechanicCandidateSignal shrine,
            in MechanicPriorityContext context)
            => ShouldPreferCandidate(lostShipment, context, [label, shrine]);

        private static bool ShouldPreferLostShipmentOverCandidates(
            in MechanicCandidateSignal lostShipment,
            in MechanicCandidateSignal label,
            in MechanicCandidateSignal shrine,
            in MechanicCandidateSignal cursedCurrency,
            in MechanicPriorityContext context)
            => ShouldPreferCandidate(lostShipment, context, [label, shrine, cursedCurrency]);

        internal static bool ShouldPreferSettlersOreOverCandidates(
            in MechanicCandidateSignal settlers,
            in MechanicCandidateSignal label,
            in MechanicCandidateSignal shrine,
            in MechanicCandidateSignal lostShipment,
            in MechanicPriorityContext context)
            => ShouldPreferCandidate(settlers, context, [label, shrine, lostShipment]);

        private static bool ShouldPreferSettlersOreOverCandidates(
            in MechanicCandidateSignal settlers,
            in MechanicCandidateSignal label,
            in MechanicCandidateSignal shrine,
            in MechanicCandidateSignal lostShipment,
            in MechanicCandidateSignal cursedCurrency,
            in MechanicPriorityContext context)
            => ShouldPreferCandidate(settlers, context, [label, shrine, lostShipment, cursedCurrency]);

        internal static bool ShouldPreferShrineOverLabel(
            in MechanicCandidateSignal shrine,
            in MechanicCandidateSignal label,
            in MechanicPriorityContext context)
            => ShouldPreferCandidate(shrine, context, [label]);

        private static bool ShouldPreferShrineOverCandidates(
            in MechanicCandidateSignal shrine,
            in MechanicCandidateSignal label,
            in MechanicCandidateSignal cursedCurrency,
            in MechanicPriorityContext context)
            => ShouldPreferCandidate(shrine, context, [label, cursedCurrency]);

        internal static MechanicRank BuildRank(float distance, string? mechanicId, in MechanicPriorityContext context)
            => BuildRank(new MechanicCandidateSignal(mechanicId, distance, null), context);

        internal static int CompareRanks(MechanicRank left, MechanicRank right)
            => MechanicCandidateRanker.Compare(left, right);

        internal static DecisionResult Rank(
            LabelSelectionScanEngine labelSelectionScan,
            ClickLabelInteractionService labelInteraction,
            ClickTickContext context,
            ClickCandidates candidates)
        {
            MechanicCandidateSignal cursedCurrency = ReadCursedCurrencyRankSignal(context, candidates.CursedCurrency);
            MechanicCandidateSignal label = ReadLabelRankSignal(context, candidates);
            MechanicCandidateSignal shrine = ReadShrineRankSignal(labelInteraction, context);
            MechanicCandidateSignal shipment = ReadShipmentRankSignal(context, candidates.LostShipment);

            return new DecisionResult(
                TrySettlers: candidates.SettlersOre is { } settlers && ShouldPreferSettlersOreOverCandidates(
                    new MechanicCandidateSignal(settlers.MechanicId, settlers.Distance,
                        ManualCursorSelectionMath.GetCursorDistanceSquaredToPoint(settlers.ClickPosition, context.CursorAbsolute, context.WindowTopLeft)),
                    label,
                    shrine,
                    shipment,
                    cursedCurrency,
                    context.MechanicPriorityContext),
                TryLostShipment: candidates.LostShipment.HasValue && ShouldPreferLostShipmentOverCandidates(
                    shipment,
                    label,
                    shrine,
                    cursedCurrency,
                    context.MechanicPriorityContext),
                TryShrine: context.NextShrine != null && (context.GroundItemsVisible
                    ? ShouldPreferShrineOverCandidates(shrine, label, cursedCurrency, context.MechanicPriorityContext)
                    : ShouldPreferCandidate(shrine, context.MechanicPriorityContext, [cursedCurrency])),
                GroundItemsVisible: context.GroundItemsVisible,
                TryCursedCurrency: candidates.CursedCurrency is { } cursed && ShouldPreferCandidate(
                    cursedCurrency,
                    context.MechanicPriorityContext,
                    [label, shrine, shipment, candidates.SettlersOre is { } settlersCandidate
                        ? new MechanicCandidateSignal(settlersCandidate.MechanicId, settlersCandidate.Distance,
                            ManualCursorSelectionMath.GetCursorDistanceSquaredToPoint(settlersCandidate.ClickPosition, context.CursorAbsolute, context.WindowTopLeft))
                        : MechanicCandidateSignal.None]));
        }

        internal static bool ShouldPreferWalkTarget(string mechanicId, float distance, ClickTickContext context,
            ClickCandidates candidates, ClickLabelInteractionService labelInteraction, bool yieldToCloser = false)
        {
            var walk = new MechanicCandidateSignal(mechanicId, distance, null);
            MechanicCandidateSignal label = ReadLabelRankSignal(context, candidates);
            MechanicCandidateSignal shrine = ReadShrineRankSignal(labelInteraction, context);
            MechanicCandidateSignal shipment = ReadShipmentRankSignal(context, candidates.LostShipment);
            MechanicCandidateSignal settlers = candidates.SettlersOre is { } ore
                ? new MechanicCandidateSignal(ore.MechanicId, ore.Distance,
                    ManualCursorSelectionMath.GetCursorDistanceSquaredToPoint(ore.ClickPosition, context.CursorAbsolute, context.WindowTopLeft))
                : MechanicCandidateSignal.None;
            MechanicCandidateSignal currency = ReadCursedCurrencyRankSignal(context, candidates.CursedCurrency);
            ReadOnlySpan<MechanicCandidateSignal> others = [label, shrine, shipment, settlers, currency];
            if (yieldToCloser)
                foreach (var other in others)
                    if (other.Exists && other.Distance <= distance)
                        return false;
            return ShouldPreferCandidate(walk, context.MechanicPriorityContext, others);
        }

        private static MechanicCandidateSignal ReadLabelRankSignal(in ClickTickContext context, in ClickCandidates candidates)
            => context.GroundItemsVisible
                ? new MechanicCandidateSignal(
                    candidates.NextLabelMechanicId,
                    candidates.NextLabel?.ItemOnGround?.DistancePlayer,
                    ManualCursorSelectionMath.TryGetCursorDistanceSquaredToLabel(candidates.NextLabel, context.CursorAbsolute, context.WindowTopLeft))
                : MechanicCandidateSignal.None;

        private static MechanicCandidateSignal ReadShrineRankSignal(ClickLabelInteractionService labelInteraction, in ClickTickContext context)
            => new(MechanicIds.Shrines, context.NextShrine?.DistancePlayer,
                labelInteraction.TryGetCursorDistanceSquaredToEntity(context.NextShrine, context.CursorAbsolute, context.WindowTopLeft));

        private static MechanicCandidateSignal ReadShipmentRankSignal(in ClickTickContext context, LostShipmentCandidate? shipment)
            => new(MechanicIds.LostShipment, shipment?.Distance, shipment is { } candidate
                ? ManualCursorSelectionMath.GetCursorDistanceSquaredToPoint(candidate.ClickPosition, context.CursorAbsolute, context.WindowTopLeft)
                : null);

        private static MechanicCandidateSignal ReadCursedCurrencyRankSignal(in ClickTickContext context, CursedCurrencyCandidate? cursedCurrency)
            => new(MechanicIds.UltimatumCursedCurrency, cursedCurrency?.Distance, cursedCurrency is { } candidate
                ? ManualCursorSelectionMath.GetCursorDistanceSquaredToPoint(candidate.ClickPosition, context.CursorAbsolute, context.WindowTopLeft)
                : null);

        private static bool ShouldPreferCandidate(
            in MechanicCandidateSignal candidate,
            in MechanicPriorityContext context,
            ReadOnlySpan<MechanicCandidateSignal> others)
        {
            if (!candidate.Exists)
                return false;

            // Currency is encounter-bound; do not let global distance ranking send the player to an unrelated target.
            if (candidate.MechanicId == MechanicIds.UltimatumCursedCurrency)
                return true;

            MechanicRank candidateRank = BuildRank(candidate, context);
            int tier = MechanicIds.GetFallbackTier(candidate.MechanicId);
            for (int i = 0; i < others.Length; i++)
            {
                MechanicCandidateSignal other = others[i];
                if (!other.Exists)
                    continue;
                // Keep every other candidate behind Cursed Currency while the entity remains eligible.
                if (other.MechanicId == MechanicIds.UltimatumCursedCurrency)
                    return false;

                int otherTier = MechanicIds.GetFallbackTier(other.MechanicId);
                if (tier < otherTier)
                    continue;
                if (tier > otherTier)
                    return false;

                MechanicRank otherRank = BuildRank(other, context);
                if (CompareRanks(candidateRank, otherRank) >= 0)
                    return false;
            }

            return true;
        }

        private static MechanicRank BuildRank(in MechanicCandidateSignal candidate, in MechanicPriorityContext context)
        {
            float distance = candidate.Distance ?? float.MaxValue;
            float cursorDistance = candidate.CursorDistance ?? float.MaxValue;

            MechanicCandidateRanker.RankContext scoreContext = new(
                context.PriorityIndexMap,
                context.IgnoreDistanceSet,
                context.IgnoreDistanceWithinByMechanicId,
                context.PriorityDistancePenalty);

            return MechanicCandidateRanker.Build(distance, candidate.MechanicId, cursorDistance, scoreContext);
        }
    }
}
