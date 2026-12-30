namespace ClickIt.Features.Area
{
    internal sealed class AreaBlockedSnapshotProvider
    {
        internal const int DefaultBlockedUiRectanglesRefreshIntervalMs = 250;
        private const int QuestTrackerRectanglesHoldLastGoodMs = 1_000;
        private const float SideCompanionHeightRatio = 0.625f;
        private const float SideCompanionWidthRatio = 0.555f;
        private const float SideTertiaryCompanionHeightRatio = 0.85f;
        private const float SideTertiaryCompanionWidthRatio = 0.79f;

        private readonly AreaBlockedState _blockedState = new();
        private readonly object _syncLock = new();
        private AreaBlockedSnapshot _currentSnapshot = new();

        internal AreaBlockedSnapshot CurrentSnapshot => Volatile.Read(ref _currentSnapshot);

        internal void UpdateScreenAreas(GameController gameController, int blockedUiRefreshIntervalMs, bool forceBlockedUiRefresh = false)
        {
            using (LockManager.AcquireStatic(_syncLock))
            {
                try { UpdateScreenAreasCore(gameController, blockedUiRefreshIntervalMs, forceBlockedUiRefresh); }
                catch when (HostGame.IsPoE2)
                {
                    _blockedState.RefreshFailed = true;
                    long now = Environment.TickCount64;
                    _blockedState.LastBlockedUiRectanglesRefreshTimestampMs = now;
                    _blockedState.LastBuffsAndDebuffsRectanglesRefreshTimestampMs = now;
                    PublishCurrentSnapshot();
                }
            }
        }

        private void UpdateScreenAreasCore(GameController gameController, int blockedUiRefreshIntervalMs, bool forceBlockedUiRefresh)
        {
            long now = Environment.TickCount64;
            bool areaChanged = HasAreaChanged(gameController);
            bool snapshotChanged = false;

            if (HostGame.IsPoE2 && areaChanged)
            {
                ApplyBuffAndDebuffRectangles(_blockedState, RectangleF.Empty, RectangleF.Empty);
                _blockedState.DeliriumBarBlockedRectangle = RectangleF.Empty;
                _blockedState.DeliriumBarWithoutRectangle = false;
                _blockedState.NotificationButtonsBlockedRectangle = RectangleF.Empty;
                _blockedState.NotificationChildRectangles.Clear();
                _blockedState.ChatPanelBlockedRectangle = RectangleF.Empty;
                _blockedState.ChatInvisBlockedRectangle = RectangleF.Empty;
                _blockedState.XpBarBlockedRectangle = RectangleF.Empty;
                _blockedState.MapPanelBlockedRectangle = RectangleF.Empty;
                _blockedState.BuffsWithoutRectangle = false;
                _blockedState.DebuffsWithoutRectangle = false;
                _blockedState.NotificationsWithoutRectangle = false;
                _blockedState.QuestWithoutRectangle = false;
                _blockedState.NotificationChildrenWithoutRectangle = false;
                _blockedState.ChatWithoutRectangle = false;
                _blockedState.XpWithoutRectangle = false;
                _blockedState.MapWithoutRectangle = false;
                _blockedState.QuestTrackerBlockedRectangles.Clear();
                _blockedState.LastQuestTrackerRectanglesSuccessTimestampMs = 0;
                _blockedState.LastBuffsAndDebuffsRectanglesRefreshTimestampMs = 0;
            }

            if (BlockedAreaRefreshScheduler.ShouldRefresh(
                now,
                _blockedState.LastBlockedUiRectanglesRefreshTimestampMs,
                blockedUiRefreshIntervalMs,
                forceRefresh: areaChanged || forceBlockedUiRefresh))
            {
                RefreshMainBlockedAreas(gameController, now);
                _blockedState.LastBlockedUiRectanglesRefreshTimestampMs = now;
                snapshotChanged = true;
            }

            if (BlockedAreaRefreshScheduler.ShouldRefresh(
                now,
                _blockedState.LastBuffsAndDebuffsRectanglesRefreshTimestampMs,
                blockedUiRefreshIntervalMs,
                forceRefresh: forceBlockedUiRefresh))
            {
                RefreshBuffAndDebuffAreas(gameController);
                _blockedState.LastBuffsAndDebuffsRectanglesRefreshTimestampMs = now;
                snapshotChanged = true;
            }

            if (snapshotChanged)
            {
                _blockedState.RefreshFailed = false;
                PublishCurrentSnapshot();
            }
        }

        internal static bool ShouldUpdateMapPanelBlockedRectangle(bool isInTownOrHideout) => !isInTownOrHideout;

        internal static (RectangleF primarySquare, RectangleF secondaryCompanion) SplitBottomAnchoredRectangleFromLeft(
            RectangleF source,
            float secondaryHeightRatio)
        {
            return SplitBottomAnchoredRectangle(source, secondaryHeightRatio, anchorLeft: true);
        }

        internal static (RectangleF primarySquare, RectangleF secondaryCompanion, RectangleF tertiaryCompanion) SplitBottomAnchoredThreeRectanglesFromLeft(
            RectangleF source,
            float secondaryHeightRatio,
            float tertiaryHeightRatio,
            float tertiaryWidthRatio)
        {
            (RectangleF primary, RectangleF secondary) = SplitBottomAnchoredRectangle(source, secondaryHeightRatio, anchorLeft: true);
            RectangleF tertiary = BuildLinkedBottomRectangle(secondary, tertiaryHeightRatio, tertiaryWidthRatio, anchorLeft: true);
            return (primary, secondary, tertiary);
        }

        internal static (RectangleF primarySquare, RectangleF secondaryCompanion) SplitBottomAnchoredRectangleFromRight(
            RectangleF source,
            float secondaryHeightRatio)
        {
            return SplitBottomAnchoredRectangle(source, secondaryHeightRatio, anchorLeft: false);
        }

        internal static (RectangleF primarySquare, RectangleF secondaryCompanion, RectangleF tertiaryCompanion) SplitBottomAnchoredThreeRectanglesFromRight(
            RectangleF source,
            float secondaryHeightRatio,
            float tertiaryHeightRatio,
            float tertiaryWidthRatio)
        {
            (RectangleF primary, RectangleF secondary) = SplitBottomAnchoredRectangle(source, secondaryHeightRatio, anchorLeft: false);
            RectangleF tertiary = BuildLinkedBottomRectangle(secondary, tertiaryHeightRatio, tertiaryWidthRatio, anchorLeft: false);
            return (primary, secondary, tertiary);
        }

        private void PublishCurrentSnapshot()
        {
            Volatile.Write(ref _currentSnapshot, _blockedState.CreateSnapshot());
        }

        private bool HasAreaChanged(GameController gameController)
        {
            long currentAreaHash = ResolveCurrentAreaHash(gameController);
            bool changed = AreaChangeRules.HasAreaHashChanged(currentAreaHash, _blockedState.LastKnownAreaHash);
            if (changed)
                _blockedState.LastKnownAreaHash = currentAreaHash;

            return changed;
        }

        private void RefreshMainBlockedAreas(GameController gameController, long now)
        {
            RectangleF winRect = GameWindowRectResolver.Resolve(gameController);
            (RectangleF fullScreen, RectangleF leftCombined, RectangleF rightCombined) = ResolveMainUiRegions(winRect);

            if (HostGame.IsPoE2 && _blockedState.FullScreenRectangle != ToStandard(fullScreen))
            {
                ApplyBuffAndDebuffRectangles(_blockedState, RectangleF.Empty, RectangleF.Empty);
                _blockedState.DeliriumBarBlockedRectangle = RectangleF.Empty;
                _blockedState.DeliriumBarWithoutRectangle = false;
                _blockedState.NotificationButtonsBlockedRectangle = RectangleF.Empty;
                _blockedState.NotificationChildRectangles.Clear();
                _blockedState.ChatPanelBlockedRectangle = RectangleF.Empty;
                _blockedState.ChatInvisBlockedRectangle = RectangleF.Empty;
                _blockedState.XpBarBlockedRectangle = RectangleF.Empty;
                _blockedState.MapPanelBlockedRectangle = RectangleF.Empty;
                _blockedState.BuffsWithoutRectangle = false;
                _blockedState.DebuffsWithoutRectangle = false;
                _blockedState.NotificationsWithoutRectangle = false;
                _blockedState.QuestWithoutRectangle = false;
                _blockedState.NotificationChildrenWithoutRectangle = false;
                _blockedState.ChatWithoutRectangle = false;
                _blockedState.XpWithoutRectangle = false;
                _blockedState.MapWithoutRectangle = false;
                _blockedState.QuestTrackerBlockedRectangles.Clear();
                _blockedState.LastQuestTrackerRectanglesSuccessTimestampMs = 0;
                _blockedState.LastBuffsAndDebuffsRectanglesRefreshTimestampMs = 0;
            }
            _blockedState.FullScreenRectangle = ToStandard(fullScreen);
            _blockedState.HealthAndFlaskRectangle = ToStandard(leftCombined);
            _blockedState.ManaAndSkillsRectangle = ToStandard(rightCombined);

            (RectangleF healthSquare, RectangleF flask, RectangleF flaskTertiary) = SplitBottomAnchoredThreeRectanglesFromLeft(
                leftCombined,
                SideCompanionHeightRatio,
                HostGame.IsPoE2 ? 1f : SideTertiaryCompanionHeightRatio,
                SideTertiaryCompanionWidthRatio);
            _blockedState.HealthSquareRectangle = ToStandard(healthSquare);
            _blockedState.FlaskRectangle = ToStandard(flask);
            _blockedState.FlaskTertiaryRectangle = ToStandard(flaskTertiary);

            (RectangleF manaSquare, RectangleF skills, RectangleF skillsTertiary) = SplitBottomAnchoredThreeRectanglesFromRight(
                rightCombined,
                SideCompanionHeightRatio,
                HostGame.IsPoE2 ? 1f : SideTertiaryCompanionHeightRatio,
                SideTertiaryCompanionWidthRatio);
            _blockedState.ManaSquareRectangle = ToStandard(manaSquare);
            _blockedState.SkillsRectangle = ToStandard(skills);
            _blockedState.SkillsTertiaryRectangle = ToStandard(skillsTertiary);

            RefreshQuestTrackerAreas(gameController, now);

            object? gameUi = HostGame.IsPoE2 ? AreaUiSnapshotReader.TryGetIngameUiPropertySafely(gameController, "GameUI") : null;
            if (HostGame.IsPoE2)
            {
                _blockedState.GameUiRootUnavailable = gameUi == null;
                _blockedState.ExpeditionControls = AreaBlockedRectangleResolver.ResolveExpeditionControls(
                    AreaUiSnapshotReader.TryGetIngameUiPropertySafely(gameController, "ExpeditionDetonatorElement"));
                List<RectangleF> notifications = AreaBlockedRectangleCollectionResolver.ResolvePoE2NotificationChildRectangles(gameUi, out bool notificationsComplete);
                _blockedState.NotificationChildrenWithoutRectangle = !notificationsComplete;
                if (notificationsComplete || _blockedState.NotificationChildRectangles.Count == 0)
                {
                    _blockedState.NotificationChildRectangles.Clear();
                    _blockedState.NotificationChildRectangles.AddRange(notifications);
                }
                RectangleF? chat = AreaBlockedRectangleResolver.ResolveKnownPoE2RectangleFromRoot(gameUi, AreaBlockedRectangleKind.ChatPanel, out bool missingChat);
                RectangleF? xp = AreaBlockedRectangleResolver.ResolveKnownPoE2RectangleFromRoot(gameUi, AreaBlockedRectangleKind.XpBar, out bool missingXp);
                _blockedState.ChatWithoutRectangle = chat.HasValue ? false : missingChat || _blockedState.ChatWithoutRectangle;
                _blockedState.XpWithoutRectangle = xp.HasValue ? false : missingXp || _blockedState.XpWithoutRectangle;
                _blockedState.ChatPanelBlockedRectangle = chat ?? _blockedState.ChatPanelBlockedRectangle;
                _blockedState.ChatInvisBlockedRectangle = AreaBlockedRectangleResolver.ResolveBlockedRectangle(gameController, AreaBlockedRectangleKind.ChatInvis);
                _blockedState.XpBarBlockedRectangle = xp ?? _blockedState.XpBarBlockedRectangle;
            }
            else
            {
                _blockedState.ChatPanelBlockedRectangle = AreaBlockedRectangleResolver.ResolveBlockedRectangle(gameController, AreaBlockedRectangleKind.ChatPanel);
            }
            if (HostGame.IsPoE2)
            {
                object? notificationRoot = AreaUiSnapshotReader.TryGetIngameUiPropertySafely(gameController, "NotificationButtonContainer");
                _blockedState.NotificationRootUnavailable = notificationRoot == null;
                RectangleF? notification = AreaBlockedRectangleResolver.ResolveKnownNotificationRectangleFromRoot(notificationRoot, out bool missingNotification);
                _blockedState.NotificationsWithoutRectangle = notification.HasValue ? false : missingNotification || _blockedState.NotificationsWithoutRectangle;
                _blockedState.NotificationButtonsBlockedRectangle = notification ?? _blockedState.NotificationButtonsBlockedRectangle;
            }
            else
                _blockedState.NotificationButtonsBlockedRectangle = RectangleF.Empty;
            bool updateMap = ShouldUpdateMapPanelBlockedRectangle(IsInTownOrHideout(gameController));
            if (HostGame.IsPoE2 && updateMap)
            {
                object? mapRoot = AreaUiSnapshotReader.TryGetIngameUiPropertySafely(gameController, "Map");
                bool missingMap = false;
                RectangleF? map = mapRoot == null ? null
                    : AreaBlockedRectangleResolver.ResolveKnownPoE2RectangleFromRoot(mapRoot, AreaBlockedRectangleKind.MapPanel, out missingMap);
                _blockedState.MapWithoutRectangle = map.HasValue ? false : missingMap || _blockedState.MapWithoutRectangle;
                _blockedState.MapPanelBlockedRectangle = map ?? _blockedState.MapPanelBlockedRectangle;
            }
            else
            {
                _blockedState.MapPanelBlockedRectangle = updateMap
                    ? AreaBlockedRectangleResolver.ResolveBlockedRectangle(gameController, AreaBlockedRectangleKind.MapPanel)
                    : RectangleF.Empty;
                if (HostGame.IsPoE2)
                    _blockedState.MapWithoutRectangle = false;
            }
            if (!HostGame.IsPoE2)
                _blockedState.XpBarBlockedRectangle = AreaBlockedRectangleResolver.ResolveBlockedRectangle(gameController, AreaBlockedRectangleKind.XpBar);
            _blockedState.DelveBlockedRectangle = AreaBlockedRectangleResolver.ResolveBlockedRectangle(gameController, AreaBlockedRectangleKind.Delve);
            _blockedState.ButtonRectangles.Clear();
            if (!HostGame.IsPoE2 || !_blockedState.GameUiRootUnavailable)
                _blockedState.ButtonRectangles.AddRange(AreaBlockedRectangleCollectionResolver.ResolveButtonRectangles(gameController));
        }

        internal static (RectangleF fullScreen, RectangleF leftCombined, RectangleF rightCombined) ResolveMainUiRegions(RectangleF winRect)
        {
            // Keep blocked regions in client-space to match other UI snapshots and frame rendering.
            RectangleF fullScreen = new(0f, 0f, winRect.Width, winRect.Height);
            RectangleF leftCombined = new(
                0f,
                winRect.Height / 5f * 3.92f,
                winRect.Width / 3.4f,
                winRect.Height);
            RectangleF rightCombined = new(
                winRect.Width / 3f * 2.12f,
                winRect.Height / 5f * 3.92f,
                winRect.Width,
                winRect.Height);

            return (fullScreen, leftCombined, rightCombined);
        }

        private static RectangleF ToStandard(RectangleF ltrb)
            => new(ltrb.X, ltrb.Y, ltrb.Width - ltrb.X, ltrb.Height - ltrb.Y);

        private void RefreshQuestTrackerAreas(GameController gameController, long now)
        {
            if (HostGame.IsPoE2)
            {
                object? root = AreaUiSnapshotReader.TryGetIngameUiPropertySafely(gameController, "QuestTracker");
                _blockedState.QuestRootUnavailable = root == null;
                List<RectangleF> rectangles = AreaBlockedRectangleCollectionResolver.ResolveQuestTrackerBlockedRectanglesFromRoot(root, true, out bool complete, out bool missingVisible);
                _blockedState.QuestWithoutRectangle = missingVisible || (_blockedState.QuestWithoutRectangle && !complete);
                ApplyPoE2QuestTrackerRectangles(_blockedState, rectangles, complete, now);
                return;
            }
            List<RectangleF> current = AreaBlockedRectangleCollectionResolver.ResolveQuestTrackerBlockedRectangles(gameController);
            ApplyQuestTrackerRectangles(_blockedState, current, now);
        }

        internal static void ApplyPoE2QuestTrackerRectangles(AreaBlockedState state, IReadOnlyList<RectangleF> current, bool complete, long now)
        {
            if (complete)
            {
                state.QuestTrackerBlockedRectangles.Clear();
                state.QuestTrackerBlockedRectangles.AddRange(current);
                state.LastQuestTrackerRectanglesSuccessTimestampMs = now;
                return;
            }
            if (now - state.LastQuestTrackerRectanglesSuccessTimestampMs > QuestTrackerRectanglesHoldLastGoodMs)
                state.QuestTrackerBlockedRectangles.Clear();
            foreach (RectangleF rectangle in current)
                if (!state.QuestTrackerBlockedRectangles.Contains(rectangle))
                    state.QuestTrackerBlockedRectangles.Add(rectangle);
        }

        private void RefreshBuffAndDebuffAreas(GameController gameController)
        {
            if (HostGame.IsPoE2)
            {
                object? root = AreaUiSnapshotReader.TryGetIngameUiPropertySafely(gameController, "Root");
                _blockedState.BuffRootUnavailable = root == null;
                RectangleF? knownBuffs = AreaUiNodeTraversal.ResolveKnownVisibleRectangleFromNodePath(root, out bool missingBuffs, AreaBlockedRectangleCollectionResolver.PoE2BuffsPath);
                RectangleF? knownDebuffs = AreaUiNodeTraversal.ResolveKnownVisibleRectangleFromNodePath(root, out bool missingDebuffs, AreaBlockedRectangleCollectionResolver.PoE2DebuffsPath);
                RectangleF? deliriumBar = AreaUiNodeTraversal.ResolveKnownVisibleRectangleFromNodePath(root, out bool missingDeliriumBar, AreaBlockedRectangleCollectionResolver.PoE2DeliriumBarPath);
                _blockedState.BuffsWithoutRectangle = knownBuffs.HasValue ? false : missingBuffs || _blockedState.BuffsWithoutRectangle;
                _blockedState.DebuffsWithoutRectangle = knownDebuffs.HasValue ? false : missingDebuffs || _blockedState.DebuffsWithoutRectangle;
                _blockedState.DeliriumBarWithoutRectangle = deliriumBar.HasValue ? false : missingDeliriumBar || _blockedState.DeliriumBarWithoutRectangle;
                _blockedState.DeliriumBarBlockedRectangle = deliriumBar ?? _blockedState.DeliriumBarBlockedRectangle;
                ApplyKnownBuffAndDebuffRectangles(_blockedState, knownBuffs, knownDebuffs);
                return;
            }
            (RectangleF buffs, RectangleF debuffs) = AreaBlockedRectangleCollectionResolver.ResolveBuffsAndDebuffsBlockedRectangles(gameController);
            ApplyBuffAndDebuffRectangles(_blockedState, buffs, debuffs);
        }

        internal static void ApplyQuestTrackerRectangles(AreaBlockedState blockedState, IReadOnlyList<RectangleF> current, long now)
        {
            if (current.Count > 0)
            {
                blockedState.QuestTrackerBlockedRectangles.Clear();
                blockedState.QuestTrackerBlockedRectangles.AddRange(current);
                blockedState.LastQuestTrackerRectanglesSuccessTimestampMs = now;
                return;
            }

            if (!BlockedAreaRefreshScheduler.ShouldRetainQuestTrackerRectanglesOnEmptyRead(
                blockedState.QuestTrackerBlockedRectangles.Count,
                now,
                blockedState.LastQuestTrackerRectanglesSuccessTimestampMs,
                QuestTrackerRectanglesHoldLastGoodMs))
            {
                blockedState.QuestTrackerBlockedRectangles.Clear();
            }
        }

        internal static void ApplyBuffAndDebuffRectangles(AreaBlockedState blockedState, RectangleF buffs, RectangleF debuffs)
        {
            blockedState.BuffsRectangle = buffs;
            blockedState.DebuffsRectangle = debuffs;
            blockedState.BuffsAndDebuffsRectangles.Clear();
            if (buffs.Width > 1f && buffs.Height > 1f)
                blockedState.BuffsAndDebuffsRectangles.Add(buffs);
            if (debuffs.Width > 1f && debuffs.Height > 1f)
                blockedState.BuffsAndDebuffsRectangles.Add(debuffs);
            blockedState.BuffsAndDebuffsRectangle = blockedState.BuffsAndDebuffsRectangles.Count > 0
                ? blockedState.BuffsAndDebuffsRectangles[0]
                : RectangleF.Empty;
        }

        internal static void ApplyKnownBuffAndDebuffRectangles(AreaBlockedState state, RectangleF? buffs, RectangleF? debuffs)
            => ApplyBuffAndDebuffRectangles(state, buffs ?? state.BuffsRectangle, debuffs ?? state.DebuffsRectangle);

        private static RectangleF BuildLinkedBottomRectangle(
            RectangleF source,
            float heightRatio,
            float widthRatio,
            bool anchorLeft)
            => BlockedAreaGeometryEngine.BuildLinkedBottomRectangle(source, heightRatio, widthRatio, anchorLeft);

        private static (RectangleF primarySquare, RectangleF secondaryCompanion) SplitBottomAnchoredRectangle(
            RectangleF source,
            float secondaryHeightRatio,
            bool anchorLeft)
            => BlockedAreaGeometryEngine.SplitBottomAnchoredRectangle(source, secondaryHeightRatio, anchorLeft, SideCompanionWidthRatio);

        private static bool IsInTownOrHideout(GameController? gameController)
        {
            return AreaClassification.IsSafeArea(gameController) == true;
        }

        private static long ResolveCurrentAreaHash(GameController? gameController)
        {
            return AreaUiSnapshotReader.TryReadCurrentAreaHash(gameController, out long areaHash)
                ? areaHash
                : long.MinValue;
        }
    }
}
