namespace ClickIt.Features.Click.Runtime
{
    internal static class UltimatumElementClickExecutor
    {
        internal static bool TryClickElement(
            RectangleF rect,
            Element element,
            Vector2 windowTopLeft,
            string outsideWindowLog,
            string rejectedClickableAreaLogPrefix,
            string clickLog,
            Func<string, bool> ensureCursorInsideGameWindowForClick,
            Func<Vector2, string, bool> isClickableInEitherSpace,
            Action<string> debugLog,
            Func<Vector2, Element, bool, bool> performLockedClick,
            Action recordClickInterval,
            bool allowWhenPaused = false)
        {
            if (!ensureCursorInsideGameWindowForClick(outsideWindowLog))
                return false;

            if (!LabelClickPointSearch.TryResolveVisibleClickablePoint(rect, rect.Center, [],
                point => isClickableInEitherSpace(point, "Ultimatum"), out Vector2 clientPoint))
            {
                debugLog($"{rejectedClickableAreaLogPrefix} center={rect.Center}");
                return false;
            }

            Vector2 clickPos = clientPoint + windowTopLeft;
            debugLog($"{clickLog} {clickPos}");

            if (!performLockedClick(clickPos, element, allowWhenPaused))
                return false;
            recordClickInterval();
            return true;
        }
    }
}
