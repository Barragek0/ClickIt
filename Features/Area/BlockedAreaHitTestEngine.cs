namespace ClickIt.Features.Area
{
    internal static class BlockedAreaHitTestEngine
    {
        internal const float PoE2OuterTopWidthRatio = 0.6f;

        internal static bool PointInOuterRegion(Vector2 point, RectangleF rect, RectangleF fullScreenRectangle, bool isPoE2, bool clipLeft)
        {
            if (!isPoE2)
                return PointInBlockedUiRectangle(point, rect, fullScreenRectangle);
            if (PointInClippedRegion(point, rect, clipLeft))
                return true;
            Vector2 offset = new(fullScreenRectangle.X, fullScreenRectangle.Y);
            return offset != Vector2.Zero && PointInClippedRegion(point - offset, rect, clipLeft);
        }

        internal static bool RectangleOverlapsOuterRegion(RectangleF region, RectangleF rect, bool isPoE2, bool clipLeft)
        {
            if (rect.Width <= 0 || rect.Height <= 0 || region.Width <= 0 || region.Height <= 0)
                return false;
            float left = MathF.Max(region.Left, rect.Left);
            float right = MathF.Min(region.Right, rect.Right);
            float top = MathF.Max(region.Top, rect.Top);
            float bottom = MathF.Min(region.Bottom, rect.Bottom);
            if (left > right || top > bottom)
                return false;
            if (!isPoE2)
                return true;
            float edge = OuterRegionEdgeAtY(rect, bottom, clipLeft);
            return clipLeft ? right >= edge : left <= edge;
        }

        private static bool PointInClippedRegion(Vector2 point, RectangleF rect, bool clipLeft)
            => BlockedAreaGeometryEngine.PointInUiRectangle(point, rect)
                && (clipLeft ? point.X >= OuterRegionEdgeAtY(rect, point.Y, true)
                    : point.X <= OuterRegionEdgeAtY(rect, point.Y, false));

        private static float OuterRegionEdgeAtY(RectangleF rect, float y, bool clipLeft)
        {
            float progress = (y - rect.Top) / rect.Height;
            float clippedWidth = rect.Width * (1f - PoE2OuterTopWidthRatio) * (1f - progress);
            return clipLeft ? rect.Left + clippedWidth : rect.Right - clippedWidth;
        }

        internal static bool PointInAnyBlockedUiRectangle(Vector2 point, IReadOnlyList<RectangleF> rectangles, RectangleF fullScreenRectangle)
        {
            for (int i = 0; i < rectangles.Count; i++)
                if (PointInBlockedUiRectangle(point, rectangles[i], fullScreenRectangle))
                    return true;


            return false;
        }

        internal static bool PointInBlockedUiRectangle(Vector2 point, RectangleF rect, RectangleF fullScreenRectangle)
        {
            if (BlockedAreaGeometryEngine.PointInUiRectangle(point, rect))
                return true;

            Vector2 windowTopLeft = new(fullScreenRectangle.X, fullScreenRectangle.Y);
            if (windowTopLeft.X == 0f && windowTopLeft.Y == 0f)
                return false;

            Vector2 clientPoint = point - windowTopLeft;
            return BlockedAreaGeometryEngine.PointInUiRectangle(clientPoint, rect);
        }
    }
}
