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
    }

    internal static class AreaBlockedRectangleResolver
    {
        // Labels, API root properties, and child paths stay together so each mapping remains identifiable.
        private static readonly (string Label, string RootProperty, int[] Path, bool RequireVisible)[] ByKind =
        [
            ("Chat", "ChatPanel", [1, 2, 2], false),
            ("Map", "Map", [2, 1], false),
            ("XP Bar", "GameUI", [0], false),
            ("Delve", "SkillBar.Skills", [13, 0], false),
            ("Notifications", "NotificationButtonContainer", [4], true),
            ("ChatInvis", "ChatPanel", [1, 2, 2], false),
            ("Detonator", "ExpeditionDetonatorElement", [1, 0], true),
            ("Detonator Undo", "ExpeditionDetonatorElement", [1, 0, 0], true),
        ];

        private static readonly (string Label, string RootProperty, int[] Path, bool RequireVisible) PoE2Chat = ("Chat", "GameUI", [11], false);

        internal static RectangleF ResolveBlockedRectangle(GameController gameController, AreaBlockedRectangleKind kind)
        {
            if (kind == AreaBlockedRectangleKind.ChatInvis && !HostGame.IsPoE2)
                return RectangleF.Empty;

            (_, string rootProperty, _, _) = GetMapping(kind, HostGame.IsPoE2);
            return ResolveBlockedRectangleFromRoot(AreaUiSnapshotReader.TryGetIngameUiProperty(gameController, rootProperty), kind, HostGame.IsPoE2);
        }

        internal static RectangleF ResolveBlockedRectangleFromRoot(object? root, AreaBlockedRectangleKind kind, bool isPoE2 = false)
        {
            (_, _, int[] path, bool requireVisible) = GetMapping(kind, isPoE2);
            return requireVisible
                ? AreaUiNodeTraversal.ResolveVisibleRectangleFromNodePath(root, path)
                : AreaUiNodeTraversal.ResolveRectangleFromNodePath(root, path);
        }

        internal static RectangleF? ResolveKnownNotificationRectangleFromRoot(object? root, out bool visibleWithoutRectangle)
            => AreaUiNodeTraversal.ResolveKnownVisibleRectangleFromNodePath(root,
                out visibleWithoutRectangle, ByKind[(int)AreaBlockedRectangleKind.NotificationButtons].Path);

        internal static RectangleF? ResolveKnownPoE2RectangleFromRoot(object? root, AreaBlockedRectangleKind kind, out bool visibleWithoutRectangle)
            => AreaUiNodeTraversal.ResolveKnownVisibleRectangleFromNodePath(root,
                out visibleWithoutRectangle, GetMapping(kind, true).Path);

        internal static RectangleF? ResolveKnownNotificationRectangleFromRoot(object? root)
            => AreaUiNodeTraversal.ResolveKnownVisibleRectangleFromNodePath(root, ByKind[(int)AreaBlockedRectangleKind.NotificationButtons].Path);

        internal static (RectangleF Detonator, RectangleF Undo, bool Unreadable) ResolveExpeditionControls(object? root)
        {
            if (!AreaUiNodeTraversal.TryReadVisibility(root, out bool valid, out bool visible) || !valid || !visible)
                return default;
            RectangleF? detonator = ResolveKnownPoE2RectangleFromRoot(root, AreaBlockedRectangleKind.Detonator, out _);
            RectangleF? undo = ResolveKnownPoE2RectangleFromRoot(root, AreaBlockedRectangleKind.DetonatorUndo, out _);
            return (detonator ?? RectangleF.Empty, undo ?? RectangleF.Empty, !detonator.HasValue || !undo.HasValue);
        }

        internal static string GetLabel(AreaBlockedRectangleKind kind)
            => ByKind[(int)kind].Label;

        private static (string Label, string RootProperty, int[] Path, bool RequireVisible) GetMapping(AreaBlockedRectangleKind kind, bool isPoE2)
            => isPoE2 && kind == AreaBlockedRectangleKind.ChatPanel
                ? PoE2Chat
                : ByKind[(int)kind];
    }
}
