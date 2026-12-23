namespace ClickIt.Features.Area.Runtime
{
    internal sealed class AreaBlockedState
    {
        internal bool BuffsWithoutRectangle { get; set; }
        internal bool DebuffsWithoutRectangle { get; set; }
        internal bool NotificationsWithoutRectangle { get; set; }
        internal bool QuestWithoutRectangle { get; set; }
        internal bool QuestRootUnavailable { get; set; }
        internal bool BuffRootUnavailable { get; set; }
        internal bool NotificationRootUnavailable { get; set; }
        internal bool GameUiRootUnavailable { get; set; }
        internal bool NotificationChildrenWithoutRectangle { get; set; }
        internal bool ChatWithoutRectangle { get; set; }
        internal bool XpWithoutRectangle { get; set; }
        internal bool MapWithoutRectangle { get; set; }
        internal bool RefreshFailed { get; set; }
        internal (RectangleF Detonator, RectangleF Undo, bool Unreadable) ExpeditionControls { get; set; }
        public RectangleF FullScreenRectangle { get; set; }
        public RectangleF HealthAndFlaskRectangle { get; set; }
        public RectangleF ManaAndSkillsRectangle { get; set; }
        public RectangleF HealthSquareRectangle { get; set; }
        public RectangleF FlaskRectangle { get; set; }
        public RectangleF FlaskTertiaryRectangle { get; set; }
        public RectangleF SkillsRectangle { get; set; }
        public RectangleF SkillsTertiaryRectangle { get; set; }
        public RectangleF ManaSquareRectangle { get; set; }
        public RectangleF BuffsRectangle { get; set; }
        public RectangleF DebuffsRectangle { get; set; }
        public RectangleF BuffsAndDebuffsRectangle { get; set; }
        public List<RectangleF> BuffsAndDebuffsRectangles { get; } = [];
        public List<RectangleF> NotificationChildRectangles { get; } = [];
        public RectangleF ChatPanelBlockedRectangle { get; set; }
        internal RectangleF ChatInvisBlockedRectangle { get; set; }
        public RectangleF NotificationButtonsBlockedRectangle { get; set; }
        public RectangleF MapPanelBlockedRectangle { get; set; }
        public RectangleF XpBarBlockedRectangle { get; set; }
        public RectangleF DelveBlockedRectangle { get; set; }
        public List<RectangleF> QuestTrackerBlockedRectangles { get; } = [];
        public List<RectangleF> ButtonRectangles { get; } = [];
        public long LastQuestTrackerRectanglesSuccessTimestampMs { get; set; }
        public long LastBlockedUiRectanglesRefreshTimestampMs { get; set; }
        public long LastBuffsAndDebuffsRectanglesRefreshTimestampMs { get; set; }
        public long LastKnownAreaHash { get; set; } = long.MinValue;

        internal AreaBlockedSnapshot CreateSnapshot()
        {
            return new AreaBlockedSnapshot
            {
                BuffsWithoutRectangle = BuffsWithoutRectangle,
                DebuffsWithoutRectangle = DebuffsWithoutRectangle,
                NotificationsWithoutRectangle = NotificationsWithoutRectangle,
                QuestWithoutRectangle = QuestWithoutRectangle,
                QuestRootUnavailable = QuestRootUnavailable,
                BuffRootUnavailable = BuffRootUnavailable,
                NotificationRootUnavailable = NotificationRootUnavailable,
                GameUiRootUnavailable = GameUiRootUnavailable,
                NotificationChildrenWithoutRectangle = NotificationChildrenWithoutRectangle,
                ChatWithoutRectangle = ChatWithoutRectangle,
                XpWithoutRectangle = XpWithoutRectangle,
                MapWithoutRectangle = MapWithoutRectangle,
                RefreshFailed = RefreshFailed,
                ExpeditionControls = ExpeditionControls,
                LastBlockedUiRectanglesRefreshTimestampMs = LastBlockedUiRectanglesRefreshTimestampMs,
                LastBuffsAndDebuffsRectanglesRefreshTimestampMs = LastBuffsAndDebuffsRectanglesRefreshTimestampMs,
                FullScreenRectangle = FullScreenRectangle,
                HealthAndFlaskRectangle = HealthAndFlaskRectangle,
                ManaAndSkillsRectangle = ManaAndSkillsRectangle,
                HealthSquareRectangle = HealthSquareRectangle,
                FlaskRectangle = FlaskRectangle,
                FlaskTertiaryRectangle = FlaskTertiaryRectangle,
                SkillsRectangle = SkillsRectangle,
                SkillsTertiaryRectangle = SkillsTertiaryRectangle,
                ManaSquareRectangle = ManaSquareRectangle,
                BuffsRectangle = BuffsRectangle,
                DebuffsRectangle = DebuffsRectangle,
                BuffsAndDebuffsRectangle = BuffsAndDebuffsRectangle,
                NotificationChildRectangles = [.. NotificationChildRectangles],
                ChatPanelBlockedRectangle = ChatPanelBlockedRectangle,
                ChatInvisBlockedRectangle = ChatInvisBlockedRectangle,
                NotificationButtonsBlockedRectangle = NotificationButtonsBlockedRectangle,
                MapPanelBlockedRectangle = MapPanelBlockedRectangle,
                XpBarBlockedRectangle = XpBarBlockedRectangle,
                DelveBlockedRectangle = DelveBlockedRectangle,
                BuffsAndDebuffsRectangles = [.. BuffsAndDebuffsRectangles],
                QuestTrackerBlockedRectangles = [.. QuestTrackerBlockedRectangles],
                ButtonRectangles = [.. ButtonRectangles]
            };
        }

        internal void ApplySnapshot(AreaBlockedSnapshot snapshot)
        {
            BuffsWithoutRectangle = snapshot.BuffsWithoutRectangle;
            DebuffsWithoutRectangle = snapshot.DebuffsWithoutRectangle;
            NotificationsWithoutRectangle = snapshot.NotificationsWithoutRectangle;
            QuestWithoutRectangle = snapshot.QuestWithoutRectangle;
            QuestRootUnavailable = snapshot.QuestRootUnavailable;
            BuffRootUnavailable = snapshot.BuffRootUnavailable;
            NotificationRootUnavailable = snapshot.NotificationRootUnavailable;
            GameUiRootUnavailable = snapshot.GameUiRootUnavailable;
            NotificationChildrenWithoutRectangle = snapshot.NotificationChildrenWithoutRectangle;
            ChatWithoutRectangle = snapshot.ChatWithoutRectangle;
            XpWithoutRectangle = snapshot.XpWithoutRectangle;
            MapWithoutRectangle = snapshot.MapWithoutRectangle;
            RefreshFailed = snapshot.RefreshFailed;
            ExpeditionControls = snapshot.ExpeditionControls;
            LastBlockedUiRectanglesRefreshTimestampMs = snapshot.LastBlockedUiRectanglesRefreshTimestampMs;
            LastBuffsAndDebuffsRectanglesRefreshTimestampMs = snapshot.LastBuffsAndDebuffsRectanglesRefreshTimestampMs;
            FullScreenRectangle = snapshot.FullScreenRectangle;
            HealthAndFlaskRectangle = snapshot.HealthAndFlaskRectangle;
            ManaAndSkillsRectangle = snapshot.ManaAndSkillsRectangle;
            HealthSquareRectangle = snapshot.HealthSquareRectangle;
            FlaskRectangle = snapshot.FlaskRectangle;
            FlaskTertiaryRectangle = snapshot.FlaskTertiaryRectangle;
            SkillsRectangle = snapshot.SkillsRectangle;
            SkillsTertiaryRectangle = snapshot.SkillsTertiaryRectangle;
            ManaSquareRectangle = snapshot.ManaSquareRectangle;
            BuffsRectangle = snapshot.BuffsRectangle;
            DebuffsRectangle = snapshot.DebuffsRectangle;
            BuffsAndDebuffsRectangle = snapshot.BuffsAndDebuffsRectangle;
            NotificationChildRectangles.Clear();
            NotificationChildRectangles.AddRange(snapshot.NotificationChildRectangles);
            ChatPanelBlockedRectangle = snapshot.ChatPanelBlockedRectangle;
            ChatInvisBlockedRectangle = snapshot.ChatInvisBlockedRectangle;
            NotificationButtonsBlockedRectangle = snapshot.NotificationButtonsBlockedRectangle;
            MapPanelBlockedRectangle = snapshot.MapPanelBlockedRectangle;
            XpBarBlockedRectangle = snapshot.XpBarBlockedRectangle;
            DelveBlockedRectangle = snapshot.DelveBlockedRectangle;

            BuffsAndDebuffsRectangles.Clear();
            BuffsAndDebuffsRectangles.AddRange(snapshot.BuffsAndDebuffsRectangles);

            QuestTrackerBlockedRectangles.Clear();
            QuestTrackerBlockedRectangles.AddRange(snapshot.QuestTrackerBlockedRectangles);
            ButtonRectangles.Clear();
            ButtonRectangles.AddRange(snapshot.ButtonRectangles);
        }
    }
}
