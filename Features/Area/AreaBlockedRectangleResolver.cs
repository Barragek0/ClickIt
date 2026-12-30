namespace ClickIt.Features.Area
{
    internal enum AreaBlockedRectangleKind
    {
        ChatPanel,
        MapPanel,
        XpBar,
        Delve,
        NotificationButtons,
        ChatInvis,
        Detonator,
        DetonatorUndo,
        Buffs,
        Debuffs,
        DeliriumBar,
        NotificationChildrenGroup,
        ButtonGroup,
        ButtonContainers,
        QuestRows,
        QuestRowControl,
    }

    internal static class AreaBlockedRectangleResolver
    {
        // Keep each host's UI child offsets here, in AreaBlockedRectangleKind order.
        private static readonly (string Label, string RootProperty, int[] Path, bool RequireVisible)[] PoE1 =
        [
            ("Chat", "ChatPanel", [1, 2, 2], false),
            ("Map", "Map", [2, 1], false),
            ("XP Bar", "GameUI", [0], false),
            ("Delve", "SkillBar.Skills", [13, 0], false),
            ("Notifications", "NotificationButtonContainer", [4], true),
            ("ChatInvis", "ChatPanel", [1, 2, 2], false),
            ("Detonator", "ExpeditionDetonatorElement", [1, 0], true),
            ("Detonator Undo", "ExpeditionDetonatorElement", [1, 0, 0], true),
            ("Buffs", "Root", [1, 24], true),
            ("Debuffs", "Root", [1, 25], true),
            ("Delirium Bar", "Root", [], true),
            ("Notification children", "NotificationButtonContainer", [], true),
            ("Button group", "GameUI", [7], true),
            // These indices are siblings inside the button group, rather than a child path.
            ("Button containers", "GameUI", [17, 18, 19], true),
            ("Quest rows", "QuestTracker", [0, 0], true),
            // Quest row controls are relative to each row rather than the tracker root.
            ("Quest row control", "QuestTracker", [1], true),
        ];

        private static readonly (string Label, string RootProperty, int[] Path, bool RequireVisible)[] PoE2 =
        [
            ("Chat", "GameUI", [11], false),
            ("Map", "Map", [2, 1], false),
            ("XP Bar", "GameUI", [0], false),
            ("Delve", "SkillBar.Skills", [13, 0], false),
            ("Notifications", "NotificationButtonContainer", [4], true),
            ("ChatInvis", "ChatPanel", [1, 2, 2], false),
            ("Detonator", "ExpeditionDetonatorElement", [1, 0], true),
            ("Detonator Undo", "ExpeditionDetonatorElement", [1, 0, 0], true),
            ("Buffs", "Root", [1, 17], true),
            ("Debuffs", "Root", [1, 18], true),
            // This child controls visibility; its parent is the actual bar rectangle.
            ("Delirium Bar", "Root", [1, 10, 0, 0], true),
            ("Notification children", "NotificationButtonContainer", [7], true),
            ("Button group", "GameUI", [7], true),
            // These indices are siblings inside the button group, rather than a child path.
            ("Button containers", "GameUI", [17, 18, 19], true),
            ("Quest rows", "QuestTracker", [0, 0, 0], true),
            // Quest row controls are relative to each row rather than the tracker root.
            ("Quest row control", "QuestTracker", [0, 1, 0], true),
        ];

        internal static RectangleF ResolveBlockedRectangle(GameController gameController, AreaBlockedRectangleKind kind)
        {
            if (kind is (AreaBlockedRectangleKind.ChatInvis or AreaBlockedRectangleKind.DeliriumBar) && !HostGame.IsPoE2)
                return RectangleF.Empty;

            (_, string rootProperty, _, _) = GetMapping(kind, HostGame.IsPoE2);
            return ResolveBlockedRectangleFromRoot(AreaUiSnapshotReader.TryGetIngameUiProperty(gameController, rootProperty), kind, HostGame.IsPoE2);
        }

        internal static RectangleF ResolveBlockedRectangleFromRoot(object? root, AreaBlockedRectangleKind kind, bool isPoE2 = false)
        {
            if (kind == AreaBlockedRectangleKind.DeliriumBar && !isPoE2)
                return RectangleF.Empty;
            if (kind == AreaBlockedRectangleKind.DeliriumBar)
                return ResolveKnownPoE2RectangleFromRoot(root, kind, out _) ?? RectangleF.Empty;
            (_, _, int[] path, bool requireVisible) = GetMapping(kind, isPoE2);
            return requireVisible
                ? AreaUiNodeTraversal.ResolveVisibleRectangleFromNodePath(root, path)
                : AreaUiNodeTraversal.ResolveRectangleFromNodePath(root, path);
        }

        internal static RectangleF? ResolveKnownNotificationRectangleFromRoot(object? root, out bool visibleWithoutRectangle)
            => AreaUiNodeTraversal.ResolveKnownVisibleRectangleFromNodePath(root,
                out visibleWithoutRectangle, GetMapping(AreaBlockedRectangleKind.NotificationButtons, HostGame.IsPoE2).Path);

        internal static RectangleF? ResolveKnownPoE2RectangleFromRoot(object? root, AreaBlockedRectangleKind kind, out bool visibleWithoutRectangle)
            => AreaUiNodeTraversal.ResolveKnownVisibleRectangleFromNodePath(root,
                out visibleWithoutRectangle, kind == AreaBlockedRectangleKind.DeliriumBar, GetMapping(kind, true).Path);

        internal static RectangleF? ResolveKnownNotificationRectangleFromRoot(object? root)
            => AreaUiNodeTraversal.ResolveKnownVisibleRectangleFromNodePath(root, GetMapping(AreaBlockedRectangleKind.NotificationButtons, HostGame.IsPoE2).Path);

        internal static (RectangleF Detonator, RectangleF Undo, bool Unreadable) ResolveExpeditionControls(object? root)
        {
            if (!AreaUiNodeTraversal.TryReadVisibility(root, out bool valid, out bool visible) || !valid || !visible)
                return default;
            RectangleF? detonator = ResolveKnownPoE2RectangleFromRoot(root, AreaBlockedRectangleKind.Detonator, out _);
            RectangleF? undo = ResolveKnownPoE2RectangleFromRoot(root, AreaBlockedRectangleKind.DetonatorUndo, out _);
            return (detonator ?? RectangleF.Empty, undo ?? RectangleF.Empty, !detonator.HasValue || !undo.HasValue);
        }

        internal static string GetLabel(AreaBlockedRectangleKind kind)
            => GetMapping(kind, HostGame.IsPoE2).Label;

        internal static int[] GetPath(AreaBlockedRectangleKind kind, bool isPoE2)
            => GetMapping(kind, isPoE2).Path;

        private static (string Label, string RootProperty, int[] Path, bool RequireVisible) GetMapping(AreaBlockedRectangleKind kind, bool isPoE2)
            => (isPoE2 ? PoE2 : PoE1)[(int)kind];
    }
}
