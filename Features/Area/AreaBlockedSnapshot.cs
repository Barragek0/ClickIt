namespace ClickIt.Features.Area
{
    internal sealed class AreaBlockedSnapshot
    {
        internal bool BuffsWithoutRectangle { get; init; }
        internal bool DebuffsWithoutRectangle { get; init; }
        internal bool DeliriumBarWithoutRectangle { get; init; }
        internal bool NotificationsWithoutRectangle { get; init; }
        internal bool QuestWithoutRectangle { get; init; }
        internal bool QuestRootUnavailable { get; init; }
        internal bool BuffRootUnavailable { get; init; }
        internal bool NotificationRootUnavailable { get; init; }
        internal bool GameUiRootUnavailable { get; init; }
        internal bool NotificationChildrenWithoutRectangle { get; init; }
        internal bool ChatWithoutRectangle { get; init; }
        internal bool XpWithoutRectangle { get; init; }
        internal bool MapWithoutRectangle { get; init; }
        internal bool RefreshFailed { get; init; }
        internal bool HasUnreadableVisibleOverlay(bool ignoreDeliriumBar = false) => BuffsWithoutRectangle || DebuffsWithoutRectangle || NotificationsWithoutRectangle || QuestWithoutRectangle
            || QuestRootUnavailable || BuffRootUnavailable || NotificationRootUnavailable || GameUiRootUnavailable || RefreshFailed
            || NotificationChildrenWithoutRectangle || ChatWithoutRectangle || XpWithoutRectangle || MapWithoutRectangle || DeliriumBarWithoutRectangle && !ignoreDeliriumBar || ExpeditionControls.Unreadable;
        internal (RectangleF Detonator, RectangleF Undo, bool Unreadable) ExpeditionControls { get; init; }
        internal long LastBlockedUiRectanglesRefreshTimestampMs { get; init; }
        internal long LastBuffsAndDebuffsRectanglesRefreshTimestampMs { get; init; }
        internal RectangleF FullScreenRectangle { get; init; } = RectangleF.Empty;
        internal RectangleF HealthAndFlaskRectangle { get; init; } = RectangleF.Empty;
        internal RectangleF ManaAndSkillsRectangle { get; init; } = RectangleF.Empty;
        internal RectangleF HealthSquareRectangle { get; init; } = RectangleF.Empty;
        internal RectangleF FlaskRectangle { get; init; } = RectangleF.Empty;
        internal RectangleF FlaskTertiaryRectangle { get; init; } = RectangleF.Empty;
        internal RectangleF SkillsRectangle { get; init; } = RectangleF.Empty;
        internal RectangleF SkillsTertiaryRectangle { get; init; } = RectangleF.Empty;
        internal RectangleF ManaSquareRectangle { get; init; } = RectangleF.Empty;
        internal RectangleF BuffsRectangle { get; init; } = RectangleF.Empty;
        internal RectangleF DebuffsRectangle { get; init; } = RectangleF.Empty;
        internal RectangleF BuffsAndDebuffsRectangle { get; init; } = RectangleF.Empty;
        internal IReadOnlyList<RectangleF> NotificationChildRectangles { get; init; } = [];
        internal RectangleF ChatPanelBlockedRectangle { get; init; } = RectangleF.Empty;
        internal RectangleF ChatInvisBlockedRectangle { get; init; } = RectangleF.Empty;
        internal RectangleF NotificationButtonsBlockedRectangle { get; init; } = RectangleF.Empty;
        internal RectangleF MapPanelBlockedRectangle { get; init; } = RectangleF.Empty;
        internal RectangleF XpBarBlockedRectangle { get; init; } = RectangleF.Empty;
        internal RectangleF DelveBlockedRectangle { get; init; } = RectangleF.Empty;
        internal RectangleF DeliriumBarBlockedRectangle { get; init; } = RectangleF.Empty;
        internal IReadOnlyList<RectangleF> BuffsAndDebuffsRectangles { get; init; } = [];
        internal IReadOnlyList<RectangleF> QuestTrackerBlockedRectangles { get; init; } = [];
        internal IReadOnlyList<RectangleF> ButtonRectangles { get; init; } = [];
    }
}
