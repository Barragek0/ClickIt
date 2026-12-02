namespace ClickIt.Features.Click.Runtime
{
    internal static class AltarClickPolicy
    {
        internal static bool ShouldEvaluateAltarScan(bool clickEaterEnabled, bool clickExarchEnabled)
            => clickEaterEnabled || clickExarchEnabled;

        internal static bool IsEnabledForType(AltarType type, bool clickEaterEnabled, bool clickExarchEnabled)
            => type switch
            {
                AltarType.EaterOfWorlds => clickEaterEnabled,
                AltarType.SearingExarch => clickExarchEnabled,
                _ => false
            };

        internal static bool AreBothAltarOptionsActionable(bool topVisibleAndClickable, bool bottomVisibleAndClickable)
            => topVisibleAndClickable && bottomVisibleAndClickable;
    }
}
