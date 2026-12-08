namespace ClickIt.Features.Click.Runtime
{
    internal static class UltimatumPanelButtonResolver
    {
        internal static bool TryResolveTakeRewardsButton(
            Element? takeRewardsElement,
            Action<string> debugLog,
            out Element resolved)
        {
            if (takeRewardsElement == null)
            {
                debugLog("[TryClickUltimatumPanelTakeRewards] Take Rewards button missing at UltimatumPanel.Child(1).Child(4).Child(0).");
                resolved = null!;
                return false;
            }

            if (!IsActionable(takeRewardsElement, out bool valid, out bool visible))
            {
                debugLog($"[TryClickUltimatumPanelTakeRewards] Take Rewards button ignored - valid={valid}, visible={visible}");
                resolved = null!;
                return false;
            }

            resolved = takeRewardsElement;
            return true;
        }

        internal static bool TryResolveConfirmButton(
            object? confirmObj,
            Action<string> debugLog,
            out Element resolved)
        {
            if (confirmObj == null)
            {
                debugLog("[TryClickUltimatumPanelConfirm] ConfirmButton missing.");
                resolved = null!;
                return false;
            }

            if (!UltimatumUiTreeResolver.TryExtractElement(confirmObj, out Element? confirmElement) || confirmElement == null)
            {
                debugLog("[TryClickUltimatumPanelConfirm] ConfirmButton is not an Element.");
                resolved = null!;
                return false;
            }

            if (!IsActionable(confirmElement, out bool valid, out bool visible))
            {
                debugLog($"[TryClickUltimatumPanelConfirm] ConfirmButton ignored - valid={valid}, visible={visible}");
                resolved = null!;
                return false;
            }

            resolved = confirmElement;
            return true;
        }

        private static bool IsActionable(Element element, out bool valid, out bool visible)
        {
            valid = false;
            visible = false;
            try
            {
                valid = element.IsValid;
                visible = valid && element.IsVisible;
                return valid && visible;
            }
            catch
            {
                return false;
            }
        }
    }
}
