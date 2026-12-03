namespace ClickIt.Features.Click.Runtime
{
    internal readonly record struct UltimatumGruelingDecision(
        UltimatumGruelingSaturationSummary Saturation,
        bool HasBestChoice,
        Element? BestChoiceElement,
        string BestModifier,
        int BestPriority)
    {
        internal static UltimatumGruelingDecision Empty
            => new(UltimatumGruelingSaturationSummary.Empty, false, null, string.Empty, int.MaxValue);
    }
}
