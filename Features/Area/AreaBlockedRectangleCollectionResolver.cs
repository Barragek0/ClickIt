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
                object? group = root;
                foreach (int index in AreaBlockedRectangleResolver.GetPath(AreaBlockedRectangleKind.NotificationChildrenGroup, true))
                {
                    if (!AreaUiNodeTraversal.TryGetKnownChild(group, index, out group, out bool absent))
                    {
                        complete = absent;
                        return rectangles;
                    }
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
            object? group = root;
            foreach (int index in AreaBlockedRectangleResolver.GetPath(AreaBlockedRectangleKind.ButtonGroup, HostGame.IsPoE2))
                if (!AreaUiNodeTraversal.TryGetChildNode(group, index, out group) || group == null)
                    return rectangles;

            foreach (int index in AreaBlockedRectangleResolver.GetPath(AreaBlockedRectangleKind.ButtonContainers, HostGame.IsPoE2))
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

        internal static (RectangleF Buffs, RectangleF Debuffs) ResolveBuffsAndDebuffsBlockedRectangles(GameController gameController)
            => ResolveBuffsAndDebuffsBlockedRectanglesFromRoot(AreaUiSnapshotReader.TryGetIngameUiProperty(gameController, "Root"), HostGame.IsPoE2);

        internal static (RectangleF Buffs, RectangleF Debuffs) ResolveBuffsAndDebuffsBlockedRectanglesFromRoot(object? root, bool isPoE2 = false)
        {
            RectangleF buffs = AreaBlockedRectangleResolver.ResolveBlockedRectangleFromRoot(root, AreaBlockedRectangleKind.Buffs, isPoE2);
            RectangleF debuffs = AreaBlockedRectangleResolver.ResolveBlockedRectangleFromRoot(root, AreaBlockedRectangleKind.Debuffs, isPoE2);
            return isPoE2 ? (buffs, debuffs)
                : (buffs.Width > 1f && buffs.Height > 1f ? buffs : RectangleF.Empty,
                    debuffs.Width > 1f && debuffs.Height > 1f ? debuffs : RectangleF.Empty);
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
            object? rowsRoot = root;
            foreach (int index in AreaBlockedRectangleResolver.GetPath(AreaBlockedRectangleKind.QuestRows, false))
                if (!AreaUiNodeTraversal.TryGetChildNode(rowsRoot, index, out rowsRoot) || rowsRoot == null)
                    return blocked;

            List<object?> children = AreaUiNodeTraversal.ResolveChildNodes(rowsRoot);
            complete = true;
            for (int i = 0; i < children.Count; i++)
            {
                object? row = children[i];
                object? clickableContainer = row;
                foreach (int index in AreaBlockedRectangleResolver.GetPath(AreaBlockedRectangleKind.QuestRowControl, false))
                    if (!AreaUiNodeTraversal.TryGetChildNode(clickableContainer, index, out clickableContainer) || clickableContainer == null)
                        break;
                if (clickableContainer == null)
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
            foreach (int index in AreaBlockedRectangleResolver.GetPath(AreaBlockedRectangleKind.QuestRows, true))
            {
                if (!AreaUiNodeTraversal.TryGetKnownChild(current, index, out current, out bool absent))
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
                foreach (int index in AreaBlockedRectangleResolver.GetPath(AreaBlockedRectangleKind.QuestRowControl, true))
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
    }
}
