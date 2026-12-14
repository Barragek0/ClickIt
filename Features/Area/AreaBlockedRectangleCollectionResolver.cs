namespace ClickIt.Features.Area
{
    internal static class AreaBlockedRectangleCollectionResolver
    {
        internal static List<RectangleF> ResolvePoE2NotificationChildRectangles(object? root, out bool complete)
        {
            List<RectangleF> rectangles = [];
            complete = false;
            try
            {
                if (!AreaUiNodeTraversal.TryGetKnownChild(root, 7, out object? group, out bool absent))
                {
                    complete = absent;
                    return rectangles;
                }

                complete = AreaUiNodeTraversal.TryResolveChildNodes(group!, out List<object?> children);
                foreach (object? child in children)
                {
                    if (!AreaUiNodeTraversal.TryReadVisibility(child, out bool valid, out bool visible) || !valid)
                    {
                        complete = false;
                        continue;
                    }
                    if (!visible)
                        continue;
                    if (!AreaUiNodeTraversal.TryGetClientRect(child!, out RectangleF rect)
                        || !float.IsFinite(rect.X) || !float.IsFinite(rect.Y)
                        || !float.IsFinite(rect.Width) || !float.IsFinite(rect.Height))
                    {
                        complete = false;
                        continue;
                    }
                    if (rect.Width > 1f && rect.Height > 1f)
                        rectangles.Add(rect);
                }
            }
            catch
            {
                complete = false;
            }
            return rectangles;
        }

        internal static List<RectangleF> ResolveButtonRectangles(GameController controller)
            => ResolveButtonRectanglesFromRoot(AreaUiSnapshotReader.TryGetIngameUiProperty(controller, "GameUI"));

        internal static List<RectangleF> ResolveButtonRectanglesFromRoot(object? root)
        {
            List<RectangleF> rectangles = [];
            if (!AreaUiNodeTraversal.TryGetChildNode(root, 7, out object? group) || group == null)
                return rectangles;

            for (int index = 17; index <= 19; index++)
            {
                if (!AreaUiNodeTraversal.TryGetChildNode(group, index, out object? container) || container == null
                    || !AreaUiNodeTraversal.TryReadVisibility(container, out bool valid, out bool visible) || !valid || !visible)
                    continue;
                foreach (object? child in AreaUiNodeTraversal.ResolveChildNodes(container))
                {
                    if (child != null && AreaUiNodeTraversal.TryReadVisibility(child, out bool childValid, out bool childVisible)
                        && childValid && childVisible && AreaUiNodeTraversal.TryGetClientRect(child, out RectangleF rect)
                        && rect.Width > 1f && rect.Height > 1f && !rectangles.Contains(rect))
                        rectangles.Add(rect);
                }
            }
            return rectangles;
        }

        internal static readonly int[] PoE2BuffsPath = [1, 17, 6, 0];
        internal static readonly int[] PoE2Buffs2Path = [1, 17, 2, 0];
        internal static readonly int[] PoE2DebuffsPath = [1, 18, 1, 0];

        internal static (RectangleF Buffs, RectangleF Debuffs) ResolveBuffsAndDebuffsBlockedRectangles(GameController gameController)
            => ResolveBuffsAndDebuffsBlockedRectanglesFromRoot(AreaUiSnapshotReader.TryGetIngameUiProperty(gameController, "Root"), HostGame.IsPoE2);

        internal static (RectangleF Buffs, RectangleF Debuffs) ResolveBuffsAndDebuffsBlockedRectanglesFromRoot(object? root, bool isPoE2 = false)
        {
            if (isPoE2)
                return (AreaUiNodeTraversal.ResolveVisibleRectangleFromNodePath(root, PoE2BuffsPath),
                    AreaUiNodeTraversal.ResolveVisibleRectangleFromNodePath(root, PoE2DebuffsPath));

            if (!AreaUiNodeTraversal.TryGetChildNode(root, 1, out object? child1) || child1 == null)
                return (RectangleF.Empty, RectangleF.Empty);

            return (ResolveVisibleRectFromChild(child1, 24), ResolveVisibleRectFromChild(child1, 25));
        }

        internal static List<RectangleF> ResolveQuestTrackerBlockedRectangles(GameController gameController)
            => ResolveQuestTrackerBlockedRectanglesFromRoot(AreaUiSnapshotReader.TryGetIngameUiProperty(gameController, "QuestTracker"), HostGame.IsPoE2);

        internal static List<RectangleF> ResolveQuestTrackerBlockedRectanglesFromRoot(object? root, bool isPoE2 = false)
            => ResolveQuestTrackerBlockedRectanglesFromRoot(root, isPoE2, out _);

        internal static List<RectangleF> ResolveQuestTrackerBlockedRectanglesFromRoot(object? root, bool isPoE2, out bool complete)
            => ResolveQuestTrackerBlockedRectanglesFromRoot(root, isPoE2, out complete, out _);

        internal static List<RectangleF> ResolveQuestTrackerBlockedRectanglesFromRoot(object? root, bool isPoE2, out bool complete, out bool visibleWithoutRectangle)
        {
            visibleWithoutRectangle = false;
            if (!isPoE2)
                return ResolveQuestTrackerBlockedRectanglesCore(root, false, out complete, ref visibleWithoutRectangle);
            try
            {
                List<RectangleF> rectangles = ResolveQuestTrackerBlockedRectanglesCore(root, true, out complete, ref visibleWithoutRectangle);
                visibleWithoutRectangle |= !complete;
                return rectangles;
            }
            catch
            {
                complete = false;
                visibleWithoutRectangle = true;
                return [];
            }
        }

        private static List<RectangleF> ResolveQuestTrackerBlockedRectanglesCore(object? root, bool isPoE2, out bool complete, ref bool visibleWithoutRectangle)
        {
            List<RectangleF> blocked = [];
            complete = false;
            if (isPoE2)
                return ResolvePoE2QuestTrackerRectangles(root, out complete, ref visibleWithoutRectangle);
            if (!AreaUiNodeTraversal.TryGetChildNode(root, 0, out object? child0) || child0 == null)
                return blocked;
            if (!AreaUiNodeTraversal.TryGetChildNode(child0, 0, out object? rowsRoot) || rowsRoot == null)
                return blocked;

            List<object?> children = AreaUiNodeTraversal.ResolveChildNodes(rowsRoot);
            complete = true;
            for (int i = 0; i < children.Count; i++)
            {
                object? row = children[i];
                if (!AreaUiNodeTraversal.TryGetChildNode(row, 1, out object? clickableContainer) || clickableContainer == null)
                {
                    complete = false;
                    continue;
                }
                if (!AreaUiNodeTraversal.TryGetClientRect(clickableContainer, out RectangleF clickableRect))
                {
                    complete = false;
                    continue;
                }

                if (clickableRect.Width > 1f && clickableRect.Height > 1f)
                    blocked.Add(clickableRect);
            }

            return blocked;
        }

        private static List<RectangleF> ResolvePoE2QuestTrackerRectangles(object? root, out bool complete, ref bool visibleWithoutRectangle)
        {
            List<RectangleF> blocked = [];
            complete = false;
            object? current = root;
            for (int i = 0; i < 3; i++)
            {
                if (!AreaUiNodeTraversal.TryGetKnownChild(current, 0, out current, out bool absent))
                {
                    complete = absent;
                    return blocked;
                }
            }

            complete = AreaUiNodeTraversal.TryResolveChildNodes(current!, out List<object?> rows);
            foreach (object? row in rows)
            {
                object? node = row;
                bool pathAvailable = true;
                foreach (int index in new[] { 0, 1, 0 })
                {
                    if (AreaUiNodeTraversal.TryGetKnownChild(node, index, out node, out bool absent))
                        continue;
                    if (!absent)
                        complete = false;
                    pathAvailable = false;
                    break;
                }
                if (!pathAvailable)
                    continue;
                if (!AreaUiNodeTraversal.TryGetClientRect(node!, out RectangleF rect)
                    || !float.IsFinite(rect.X) || !float.IsFinite(rect.Y)
                    || !float.IsFinite(rect.Width) || !float.IsFinite(rect.Height))
                {
                    complete = false;
                    visibleWithoutRectangle = true;
                    continue;
                }
                if (rect.Width > 1f && rect.Height > 1f)
                    blocked.Add(rect);
            }
            return blocked;
        }

        private static RectangleF ResolveVisibleRectFromChild(object source, int childIndex)
        {
            if (!AreaUiNodeTraversal.TryGetChildNode(source, childIndex, out object? node) || node == null)
                return RectangleF.Empty;

            if (!AreaUiNodeTraversal.TryReadVisibility(node, out bool isValid, out bool isVisible)
                || !AreaVisibilityRules.ShouldUseVisibleUiBlockedRectangle(isValid, isVisible))
                return RectangleF.Empty;

            return AreaUiNodeTraversal.TryGetClientRect(node, out RectangleF rect) && rect.Width > 1f && rect.Height > 1f
                ? rect
                : RectangleF.Empty;
        }
    }
}
