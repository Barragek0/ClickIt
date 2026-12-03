namespace ClickIt.Features.Click.Runtime
{
    internal static class UltimatumGruelingPanelDecisionEngine
    {
        internal static UltimatumGruelingDecision Resolve(
            IReadOnlyList<UltimatumPanelChoiceCandidate> candidates,
            bool isGruelingGauntletActive,
            Func<string, bool> shouldTakeRewardForModifier,
            bool canClickTakeReward)
        {
            UltimatumGruelingSaturationSummary saturation = UltimatumGruelingGauntletPolicy.ResolvePanelSaturationSummary(
                candidates,
                shouldTakeRewardForModifier,
                canClickTakeReward);

            bool hasBestChoice = UltimatumChoiceSelector<UltimatumPanelChoiceCandidate>.TryGetSelected(candidates, isGruelingGauntletActive, out UltimatumPanelChoiceCandidate best);
            return new UltimatumGruelingDecision(
                saturation,
                hasBestChoice,
                hasBestChoice ? best.ChoiceElement : null,
                hasBestChoice ? best.ModifierName : string.Empty,
                hasBestChoice ? best.PriorityIndex : int.MaxValue);
        }
    }
}
