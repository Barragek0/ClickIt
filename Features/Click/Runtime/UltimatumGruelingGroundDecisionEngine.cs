namespace ClickIt.Features.Click.Runtime
{
    internal static class UltimatumGruelingGroundDecisionEngine
    {
        internal static UltimatumGruelingDecision Resolve(
            IReadOnlyList<UltimatumGroundOptionCandidate> candidates,
            bool isGruelingGauntletActive,
            Func<string, bool> shouldTakeRewardForModifier,
            bool canClickTakeReward)
        {
            UltimatumGruelingSaturationSummary saturation = UltimatumGruelingSaturationSummary.Empty;
            if (isGruelingGauntletActive)
            {
                bool hasSaturatedChoice = UltimatumChoiceSelector<UltimatumGroundOptionCandidate>.TryGetFirstSaturated(candidates, out UltimatumGroundOptionCandidate saturatedChoice);
                bool shouldTakeReward = hasSaturatedChoice
                    && shouldTakeRewardForModifier(saturatedChoice.ModifierName);

                GruelingGauntletAction action = UltimatumGruelingGauntletPolicy.DetermineAction(
                    hasSaturatedChoice,
                    shouldTakeReward,
                    canClickTakeReward);

                saturation = new UltimatumGruelingSaturationSummary(
                    hasSaturatedChoice,
                    hasSaturatedChoice ? saturatedChoice.ModifierName : string.Empty,
                    shouldTakeReward,
                    hasSaturatedChoice ? 1 : 0,
                    action);
            }

            bool hasBestChoice = UltimatumChoiceSelector<UltimatumGroundOptionCandidate>.TryGetSelected(candidates, isGruelingGauntletActive, out UltimatumGroundOptionCandidate best);
            return new UltimatumGruelingDecision(
                saturation,
                hasBestChoice,
                hasBestChoice ? best.OptionElement : null,
                hasBestChoice ? best.ModifierName : string.Empty,
                hasBestChoice ? best.PriorityIndex : int.MaxValue);
        }
    }
}
