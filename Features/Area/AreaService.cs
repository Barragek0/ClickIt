namespace ClickIt.Features.Area
{
    public class AreaService(ClickItSettings? settings = null)
    {
        private readonly ClickItSettings? _settings = settings;
        private readonly AreaBlockedSnapshotProvider _blockedSnapshotProvider = new();

        private static readonly Func<AreaBlockedSnapshot, RectangleF>[] s_blockedRectangles =
        [
            snapshot => snapshot.HealthSquareRectangle,
            snapshot => snapshot.FlaskRectangle,
            snapshot => snapshot.SkillsRectangle,
            snapshot => snapshot.ManaSquareRectangle,
            snapshot => snapshot.BuffsAndDebuffsRectangle,
            snapshot => snapshot.ChatPanelBlockedRectangle,
            snapshot => HostGame.IsPoE2 ? snapshot.ChatInvisBlockedRectangle : RectangleF.Empty,
            snapshot => snapshot.NotificationButtonsBlockedRectangle,
            snapshot => snapshot.MapPanelBlockedRectangle,
            snapshot => snapshot.XpBarBlockedRectangle,
            snapshot => snapshot.DelveBlockedRectangle,
            snapshot => HostGame.IsPoE2 ? snapshot.ExpeditionControls.Detonator : RectangleF.Empty,
            snapshot => HostGame.IsPoE2 ? snapshot.ExpeditionControls.Undo : RectangleF.Empty,
        ];

        private static readonly Func<AreaBlockedSnapshot, IReadOnlyList<RectangleF>>[] s_blockedCollections =
        [
            snapshot => snapshot.BuffsAndDebuffsRectangles,
            snapshot => snapshot.QuestTrackerBlockedRectangles,
            snapshot => snapshot.NotificationChildRectangles,
            snapshot => snapshot.ButtonRectangles,
        ];

        public RectangleF FullScreenRectangle => _blockedSnapshotProvider.CurrentSnapshot.FullScreenRectangle;
        public RectangleF HealthAndFlaskRectangle => _blockedSnapshotProvider.CurrentSnapshot.HealthAndFlaskRectangle;
        public RectangleF ManaAndSkillsRectangle => _blockedSnapshotProvider.CurrentSnapshot.ManaAndSkillsRectangle;
        public RectangleF HealthSquareRectangle => _blockedSnapshotProvider.CurrentSnapshot.HealthSquareRectangle;
        public RectangleF FlaskRectangle => _blockedSnapshotProvider.CurrentSnapshot.FlaskRectangle;
        public RectangleF FlaskTertiaryRectangle => _blockedSnapshotProvider.CurrentSnapshot.FlaskTertiaryRectangle;
        public RectangleF SkillsRectangle => _blockedSnapshotProvider.CurrentSnapshot.SkillsRectangle;
        public RectangleF SkillsTertiaryRectangle => _blockedSnapshotProvider.CurrentSnapshot.SkillsTertiaryRectangle;
        public RectangleF ManaSquareRectangle => _blockedSnapshotProvider.CurrentSnapshot.ManaSquareRectangle;
        public RectangleF BuffsRectangle => _blockedSnapshotProvider.CurrentSnapshot.BuffsRectangle;
        public RectangleF DebuffsRectangle => _blockedSnapshotProvider.CurrentSnapshot.DebuffsRectangle;
        public RectangleF BuffsAndDebuffsRectangle => _blockedSnapshotProvider.CurrentSnapshot.BuffsAndDebuffsRectangle;
        public IReadOnlyList<RectangleF> BuffsAndDebuffsRectangles => _blockedSnapshotProvider.CurrentSnapshot.BuffsAndDebuffsRectangles;
        public IReadOnlyList<RectangleF> NotificationChildRectangles => _blockedSnapshotProvider.CurrentSnapshot.NotificationChildRectangles;
        public RectangleF ChatPanelBlockedRectangle => _blockedSnapshotProvider.CurrentSnapshot.ChatPanelBlockedRectangle;
        internal RectangleF ChatInvisBlockedRectangle => _blockedSnapshotProvider.CurrentSnapshot.ChatInvisBlockedRectangle;
        public RectangleF NotificationButtonsBlockedRectangle => _blockedSnapshotProvider.CurrentSnapshot.NotificationButtonsBlockedRectangle;
        public RectangleF MapPanelBlockedRectangle => _blockedSnapshotProvider.CurrentSnapshot.MapPanelBlockedRectangle;
        public RectangleF XpBarBlockedRectangle => _blockedSnapshotProvider.CurrentSnapshot.XpBarBlockedRectangle;
        public RectangleF DelveBlockedRectangle => _blockedSnapshotProvider.CurrentSnapshot.DelveBlockedRectangle;
        internal RectangleF DeliriumBarBlockedRectangle => _blockedSnapshotProvider.CurrentSnapshot.DeliriumBarBlockedRectangle;
        public IReadOnlyList<RectangleF> QuestTrackerBlockedRectangles => _blockedSnapshotProvider.CurrentSnapshot.QuestTrackerBlockedRectangles;
        internal (RectangleF Detonator, RectangleF Undo, bool Unreadable) ExpeditionControls => _blockedSnapshotProvider.CurrentSnapshot.ExpeditionControls;
        public IReadOnlyList<RectangleF> ButtonRectangles => _blockedSnapshotProvider.CurrentSnapshot.ButtonRectangles;
        public long? BlockedUiRefreshAgeMs => ResolveRefreshAgeMs(Environment.TickCount64, _blockedSnapshotProvider.CurrentSnapshot.LastBlockedUiRectanglesRefreshTimestampMs);
        public long? BuffsAndDebuffsRefreshAgeMs => ResolveRefreshAgeMs(Environment.TickCount64, _blockedSnapshotProvider.CurrentSnapshot.LastBuffsAndDebuffsRectanglesRefreshTimestampMs);
        public int ConfiguredBlockedUiRefreshIntervalMs => ResolveBlockedUiRefreshIntervalMs();

        internal string? BlockedUiReadFailure
        {
            get
            {
                if (!HostGame.IsPoE2)
                    return null;
                AreaBlockedSnapshot snapshot = _blockedSnapshotProvider.CurrentSnapshot;
                if (snapshot.RefreshFailed) return "UI refresh failed";
                if (snapshot.GameUiRootUnavailable) return "Game UI unavailable";
                if (snapshot.QuestRootUnavailable) return "Quest tracker unavailable";
                if (snapshot.BuffRootUnavailable) return "Buff and debuff UI unavailable";
                if (snapshot.NotificationRootUnavailable) return "Notification UI unavailable";
                if (snapshot.QuestWithoutRectangle) return "Quest tracker rectangle unavailable";
                if (snapshot.BuffsWithoutRectangle) return "Buff rectangle unavailable";
                if (snapshot.DebuffsWithoutRectangle) return "Debuff rectangle unavailable";
                if (snapshot.DeliriumBarWithoutRectangle) return "Delirium Bar rectangle unavailable";
                if (snapshot.NotificationsWithoutRectangle) return "Notification rectangle unavailable";
                if (snapshot.NotificationChildrenWithoutRectangle) return "Notification rectangle unavailable";
                if (snapshot.ChatWithoutRectangle) return "Chat rectangle unavailable";
                if (snapshot.XpWithoutRectangle) return "XP bar rectangle unavailable";
                if (snapshot.MapWithoutRectangle) return "Map rectangle unavailable";
                if (snapshot.ExpeditionControls.Unreadable) return "Expedition detonator rectangle unavailable";
                return null;
            }
        }

        public void UpdateScreenAreas(GameController gameController, bool forceBlockedUiRefresh = false)
            => _blockedSnapshotProvider.UpdateScreenAreas(gameController, ResolveBlockedUiRefreshIntervalMs(), forceBlockedUiRefresh);

        internal static bool IsInMap(GameController? gameController)
        {
            return AreaClassification.IsSafeArea(gameController) == false;
        }

        public bool PointIsInClickableArea(Vector2 point) => PointIsInClickableArea(point, false);

        internal bool PointIsInClickableArea(Vector2 point, bool ritualWindowVisible)
        {
            AreaBlockedSnapshot snapshot = _blockedSnapshotProvider.CurrentSnapshot;
            bool ignoreDelirium = HostGame.IsPoE2 && ritualWindowVisible;
            if (HostGame.IsPoE2 && snapshot.HasUnreadableVisibleOverlay(ignoreDelirium))
                return false;
            if (!BlockedAreaGeometryEngine.PointInUiRectangle(point, snapshot.FullScreenRectangle))
                return false;

            return (ignoreDelirium || !HostGame.IsPoE2 || !BlockedAreaHitTestEngine.PointInBlockedUiRectangle(point, snapshot.DeliriumBarBlockedRectangle, snapshot.FullScreenRectangle))
                && !IsBlockedByAreaEvaluatorPipeline(snapshot, point);
        }

        private bool IsBlockedByAreaEvaluatorPipeline(AreaBlockedSnapshot snapshot, Vector2 point)
        {
            if (BlockedAreaHitTestEngine.PointInOuterRegion(point, snapshot.FlaskTertiaryRectangle, snapshot.FullScreenRectangle, HostGame.IsPoE2, clipLeft: false)
                || BlockedAreaHitTestEngine.PointInOuterRegion(point, snapshot.SkillsTertiaryRectangle, snapshot.FullScreenRectangle, HostGame.IsPoE2, clipLeft: true))
                return true;
            foreach (var select in s_blockedRectangles)
                if (BlockedAreaHitTestEngine.PointInBlockedUiRectangle(point, select(snapshot), snapshot.FullScreenRectangle))
                    return true;
            foreach (var select in s_blockedCollections)
                if (BlockedAreaHitTestEngine.PointInAnyBlockedUiRectangle(point, select(snapshot), snapshot.FullScreenRectangle))
                    return true;
            return false;
        }

        internal bool IsClientRectangleClickable(GameController? controller, RectangleF region)
        {
            if (controller != null && IsBlockedUiSnapshotStale())
                UpdateScreenAreas(controller);

            AreaBlockedSnapshot snapshot = _blockedSnapshotProvider.CurrentSnapshot;
            bool ignoreDelirium = HostGame.IsPoE2 && (snapshot.DeliriumBarWithoutRectangle || Overlaps(region, snapshot.DeliriumBarBlockedRectangle))
                && IsRitualWindowVisible(controller);
            return IsClientRectangleClickable(snapshot, region, ignoreDelirium);
        }

        internal static bool IsClientRectangleClickable(AreaBlockedSnapshot snapshot, RectangleF region, bool ignoreDelirium)
        {
            if (HostGame.IsPoE2 && snapshot.HasUnreadableVisibleOverlay(ignoreDelirium))
                return false;
            RectangleF window = snapshot.FullScreenRectangle;
            if (!(region.Width > 0 && region.Height > 0 && region.Left >= 0 && region.Top >= 0
                && region.Right <= window.Width && region.Bottom <= window.Height))
                return false;

            if (HostGame.IsPoE2 && !ignoreDelirium && Overlaps(region, snapshot.DeliriumBarBlockedRectangle)
                || BlockedAreaHitTestEngine.RectangleOverlapsOuterRegion(region, snapshot.FlaskTertiaryRectangle, HostGame.IsPoE2, clipLeft: false)
                || BlockedAreaHitTestEngine.RectangleOverlapsOuterRegion(region, snapshot.SkillsTertiaryRectangle, HostGame.IsPoE2, clipLeft: true))
                return false;
            foreach (var select in s_blockedRectangles)
                if (Overlaps(region, select(snapshot)))
                    return false;
            foreach (var select in s_blockedCollections)
                foreach (RectangleF rectangle in select(snapshot))
                    if (Overlaps(region, rectangle))
                        return false;
            return true;
        }

        private static bool Overlaps(RectangleF first, RectangleF second)
            => second.Width > 0 && second.Height > 0
                && first.Left <= second.Right && first.Right >= second.Left
                && first.Top <= second.Bottom && first.Bottom >= second.Top;

        public bool PointIsInClickableArea(GameController? gameController, Vector2 point, bool forceBlockedUiRefresh = false)
        {
            // The blocked-rect snapshot is rebuilt on its own 250ms cadence; when it is still fresh the update is a pure lock + area-hash read that cannot change the result, so skip it. The click-point resolution probes the grid many times per resolution.
            if (gameController != null && (forceBlockedUiRefresh || IsBlockedUiSnapshotStale()))
                UpdateScreenAreas(gameController, forceBlockedUiRefresh);
            AreaBlockedSnapshot snapshot = _blockedSnapshotProvider.CurrentSnapshot;
            bool checkRitual = HostGame.IsPoE2 && (snapshot.DeliriumBarWithoutRectangle
                || BlockedAreaHitTestEngine.PointInBlockedUiRectangle(point, snapshot.DeliriumBarBlockedRectangle, snapshot.FullScreenRectangle));
            return PointIsInClickableArea(point, checkRitual && IsRitualWindowVisible(gameController));
        }

        internal static bool IsRitualWindowVisible(object? controller)
            => DynamicAccess.TryGetDynamicValue(controller, static gc => gc.IngameState.IngameUi.RitualWindow, out object? window)
                && DynamicAccess.TryReadBool(window, DynamicAccessProfiles.IsValid, out bool valid) && valid
                && DynamicAccess.TryReadBool(window, DynamicAccessProfiles.IsVisible, out bool visible) && visible;

        private bool IsBlockedUiSnapshotStale()
        {
            AreaBlockedSnapshot snapshot = _blockedSnapshotProvider.CurrentSnapshot;
            long now = Environment.TickCount64;
            int interval = ResolveBlockedUiRefreshIntervalMs();
            return snapshot.LastBlockedUiRectanglesRefreshTimestampMs <= 0
                || now - snapshot.LastBlockedUiRectanglesRefreshTimestampMs >= interval
                || snapshot.LastBuffsAndDebuffsRectanglesRefreshTimestampMs <= 0
                || now - snapshot.LastBuffsAndDebuffsRectanglesRefreshTimestampMs >= interval;
        }

        internal static long? ResolveRefreshAgeMs(long now, long lastRefreshTimestampMs)
        {
            if (lastRefreshTimestampMs <= 0)
                return null;

            long elapsed = now - lastRefreshTimestampMs;
            return elapsed < 0 ? 0 : elapsed;
        }

        private int ResolveBlockedUiRefreshIntervalMs()
            => SystemMath.Max(50, _settings?.BlockedUiRefreshIntervalMs?.Value ?? AreaBlockedSnapshotProvider.DefaultBlockedUiRectanglesRefreshIntervalMs);
    }
}
