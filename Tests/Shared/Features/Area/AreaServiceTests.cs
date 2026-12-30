namespace ClickIt.Tests.Features.Area
{
    [TestClass]
    public class AreaServiceTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void UnreadableVisibleOverlay_BlocksPointAndRectangleUntilRecoveryOnPoE2()
        {
            var service = new AreaService();
            var full = new RectangleF(0, 0, 500, 500);
            AreaBlockedSnapshotFixture.Publish(service, new AreaBlockedSnapshot { FullScreenRectangle = full, BuffsWithoutRectangle = true });
            service.PointIsInClickableArea(new Vector2(250, 250)).Should().Be(!HostGame.IsPoE2);
            service.IsClientRectangleClickable(null, new RectangleF(200, 200, 20, 20)).Should().Be(!HostGame.IsPoE2);
            AreaBlockedSnapshotFixture.Publish(service, new AreaBlockedSnapshot { FullScreenRectangle = full, QuestWithoutRectangle = true });
            service.PointIsInClickableArea(new Vector2(250, 250)).Should().Be(!HostGame.IsPoE2);
            service.IsClientRectangleClickable(null, new RectangleF(200, 200, 20, 20)).Should().Be(!HostGame.IsPoE2);
            AreaBlockedSnapshotFixture.Publish(service, new AreaBlockedSnapshot { FullScreenRectangle = full, BuffRootUnavailable = true });
            service.PointIsInClickableArea(new Vector2(250, 250)).Should().Be(!HostGame.IsPoE2);
            service.BlockedUiReadFailure.Should().Be(HostGame.IsPoE2 ? "Buff and debuff UI unavailable" : null);
            service.IsClientRectangleClickable(null, new RectangleF(200, 200, 20, 20)).Should().Be(!HostGame.IsPoE2);
            AreaBlockedSnapshotFixture.Publish(service, new AreaBlockedSnapshot { FullScreenRectangle = full, QuestRootUnavailable = true });
            service.PointIsInClickableArea(new Vector2(250, 250)).Should().Be(!HostGame.IsPoE2);
            AreaBlockedSnapshotFixture.Publish(service, new AreaBlockedSnapshot { FullScreenRectangle = full, NotificationRootUnavailable = true });
            service.IsClientRectangleClickable(null, new RectangleF(200, 200, 20, 20)).Should().Be(!HostGame.IsPoE2);
            AreaBlockedSnapshotFixture.Publish(service, new AreaBlockedSnapshot { FullScreenRectangle = full, GameUiRootUnavailable = true });
            service.PointIsInClickableArea(new Vector2(250, 250)).Should().Be(!HostGame.IsPoE2);
            service.IsClientRectangleClickable(null, new RectangleF(200, 200, 20, 20)).Should().Be(!HostGame.IsPoE2);
            AreaBlockedSnapshotFixture.Publish(service, new AreaBlockedSnapshot { FullScreenRectangle = full, RefreshFailed = true });
            service.PointIsInClickableArea(new Vector2(250, 250)).Should().Be(!HostGame.IsPoE2);
            service.IsClientRectangleClickable(null, new RectangleF(200, 200, 20, 20)).Should().Be(!HostGame.IsPoE2);
            AreaBlockedSnapshotFixture.Publish(service, new AreaBlockedSnapshot { FullScreenRectangle = full, ChatWithoutRectangle = true });
            service.PointIsInClickableArea(new Vector2(250, 250)).Should().Be(!HostGame.IsPoE2);
            AreaBlockedSnapshotFixture.Publish(service, new AreaBlockedSnapshot { FullScreenRectangle = full, XpWithoutRectangle = true });
            service.IsClientRectangleClickable(null, new RectangleF(200, 200, 20, 20)).Should().Be(!HostGame.IsPoE2);
            AreaBlockedSnapshotFixture.Publish(service, new AreaBlockedSnapshot { FullScreenRectangle = full, MapWithoutRectangle = true });
            service.PointIsInClickableArea(new Vector2(250, 250)).Should().Be(!HostGame.IsPoE2);
            service.IsClientRectangleClickable(null, new RectangleF(200, 200, 20, 20)).Should().Be(!HostGame.IsPoE2);
            AreaBlockedSnapshotFixture.Publish(service, new AreaBlockedSnapshot { FullScreenRectangle = full });
            service.BlockedUiReadFailure.Should().BeNull();
            service.PointIsInClickableArea(new Vector2(250, 250)).Should().BeTrue();
            service.IsClientRectangleClickable(null, new RectangleF(200, 200, 20, 20)).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void OuterRegions_ClipMirroredPoE2CornersForPointsAndPopups()
        {
            var service = new AreaService();
            AreaBlockedSnapshotFixture.Publish(service, new AreaBlockedSnapshot
            {
                FullScreenRectangle = new RectangleF(0, 0, 500, 500),
                FlaskTertiaryRectangle = new RectangleF(100, 100, 100, 100),
                SkillsTertiaryRectangle = new RectangleF(300, 100, 100, 100)
            });

            service.PointIsInClickableArea(new Vector2(190, 110)).Should().Be(HostGame.IsPoE2);
            service.PointIsInClickableArea(new Vector2(150, 110)).Should().BeFalse();
            service.PointIsInClickableArea(new Vector2(160, 100)).Should().BeFalse();
            service.PointIsInClickableArea(new Vector2(195, 190)).Should().BeFalse();
            service.PointIsInClickableArea(new Vector2(390, 110)).Should().BeFalse();
            service.PointIsInClickableArea(new Vector2(310, 110)).Should().Be(HostGame.IsPoE2);
            service.PointIsInClickableArea(new Vector2(305, 190)).Should().BeFalse();
            service.PointIsInClickableArea(new Vector2(340, 100)).Should().BeFalse();
            service.IsClientRectangleClickable(null, new RectangleF(185, 105, 5, 5)).Should().Be(HostGame.IsPoE2);
            service.IsClientRectangleClickable(null, new RectangleF(170, 140, 10, 15)).Should().BeFalse();
            service.IsClientRectangleClickable(null, new RectangleF(385, 105, 5, 5)).Should().BeFalse();
            service.IsClientRectangleClickable(null, new RectangleF(305, 105, 5, 5)).Should().Be(HostGame.IsPoE2);
            service.IsClientRectangleClickable(null, new RectangleF(320, 140, 10, 15)).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ExpeditionControls_BlockGroundClicksAndPopupRegionsOnlyOnPoE2()
        {
            var service = new AreaService();
            AreaBlockedSnapshotFixture.Publish(service, new AreaBlockedSnapshot
            {
                FullScreenRectangle = new RectangleF(0, 0, 500, 500),
                ExpeditionControls = (new RectangleF(50, 60, 80, 45), new RectangleF(130, 60, 20, 20), false)
            });

            service.PointIsInClickableArea(new Vector2(70, 70)).Should().Be(!HostGame.IsPoE2);
            service.PointIsInClickableArea(new Vector2(140, 70)).Should().Be(!HostGame.IsPoE2);
            service.IsClientRectangleClickable(null, new RectangleF(135, 65, 30, 30)).Should().Be(!HostGame.IsPoE2);
            service.PointIsInClickableArea(new Vector2(160, 70)).Should().BeTrue();
        }

        [TestMethod]
        public void PopupRegionRejectsObstructionBetweenClickableCorners()
        {
            var service = new AreaService();
            AreaBlockedSnapshotFixture.Publish(service, new AreaBlockedSnapshot
            {
                FullScreenRectangle = new RectangleF(70, 90, 800, 600),
                ButtonRectangles = [new RectangleF(190, 190, 20, 20)]
            });

            service.IsClientRectangleClickable(null, new RectangleF(150, 150, 100, 100)).Should().BeFalse();
            service.IsClientRectangleClickable(null, new RectangleF(260, 150, 100, 100)).Should().BeTrue();
            service.IsClientRectangleClickable(null, new RectangleF(740, 150, 100, 100)).Should().BeFalse();
        }
        [TestMethod]
        public void PointIsInClickableArea_RespectsBlockedRegions()
        {
            var svc = new AreaService();

            // Set private rectangles via reflection to avoid depending on GameController
            var full = new RectangleF(0, 0, 200, 200);
            var health = new RectangleF(0, 160, 200, 200);
            var mana = new RectangleF(140, 160, 200, 200);
            var buffs = new RectangleF(0, 0, 100, 50);

            ApplySnapshot(svc, full, health, mana, buffs);

            var pHealth = new Vector2(10, 170);
            svc.PointIsInClickableArea(pHealth).Should().BeFalse();

            var pMain = new Vector2(50, 100);
            svc.PointIsInClickableArea(pMain).Should().BeTrue();
        }

        [TestMethod]
        public void PointIsInClickableArea_ReturnsTrue_InsideFullScreen_NotInBlockedAreas()
        {
            var svc = new AreaService();

            var full = new RectangleF(0, 0, 200, 200);
            var health = new RectangleF(0, 180, 20, 20); // bottom-left zone
            var mana = new RectangleF(180, 180, 20, 20); // bottom-right zone
            var buffs = new RectangleF(0, 0, 30, 30); // top-left zone

            ApplySnapshot(svc, full, health, mana, buffs);

            var p = new Vector2(100, 100);
            svc.PointIsInClickableArea(p).Should().BeTrue();
        }

        [TestMethod]
        public void PointIsInClickableArea_ReturnsFalse_WhenBlockedAreaCoversFullScreen()
        {
            var svc = new AreaService();
            var full = new RectangleF(0, 0, 200, 200);
            var health = new RectangleF(0, 0, 200, 200);
            var mana = new RectangleF(0, 0, 0, 0);
            var buffs = new RectangleF(0, 0, 0, 0);

            ApplySnapshot(svc, full, health, mana, buffs);

            var insideHealth = new Vector2(1, 181);
            svc.PointIsInClickableArea(insideHealth).Should().BeFalse();

            var insideMana = new Vector2(190, 190);
            svc.PointIsInClickableArea(insideMana).Should().BeFalse();
        }

        [TestMethod]
        public void IsInMap_ReturnsFalse_WhenControllerOrAreaUnavailable()
        {
            AreaService.IsInMap(null).Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow(false, false, true)]
        [DataRow(true, false, false)]
        [DataRow(false, true, false)]
        [DataRow(true, true, false)]
        public void IsInMap_ReturnsExpected_ForAreaFlags(bool isTown, bool isHideout, bool expected)
        {
            GameController gameController = CreateAreaGameController(isTown, isHideout);

            AreaService.IsInMap(gameController).Should().Be(expected);
        }

        private static GameController CreateAreaGameController(bool isTown, bool isHideout)
        {
            GameController gameController = ExileCoreVisibleObjectBuilder.CreateGameControllerWithWindow(default);
            Type areaType = RuntimeMemberAccessor.ResolveRequiredMemberType(gameController, nameof(GameController.Area));
            object area = RuntimeHelpers.GetUninitializedObject(areaType);
            Type currentAreaType = RuntimeMemberAccessor.ResolveRequiredMemberType(area, "CurrentArea");
            object currentArea = RuntimeHelpers.GetUninitializedObject(currentAreaType);
            RuntimeMemberAccessor.SetRequiredMember(currentArea, "IsTown", isTown);
            RuntimeMemberAccessor.SetRequiredMember(currentArea, "IsHideout", isHideout);
            RuntimeMemberAccessor.SetRequiredMember(area, "CurrentArea", currentArea);
            RuntimeMemberAccessor.SetRequiredMember(gameController, nameof(GameController.Area), area);
            return gameController;
        }

        [TestMethod]
        public void PointIsInClickableArea_BorderCases_BehaveConsistently()
        {
            var svc = new AreaService();
            var full = new RectangleF(0, 0, 200, 200);
            var health = new RectangleF(0, 100, 20, 20);
            var mana = new RectangleF(180, 100, 20, 20);
            var buffs = new RectangleF(0, 0, 30, 30);

            ApplySnapshot(svc, full, health, mana, buffs);

            var edge = new Vector2(200, 100);
            System.Action act = () => svc.PointIsInClickableArea(edge);
            act.Should().NotThrow();

            svc.PointIsInClickableArea(new Vector2(-1, -1)).Should().BeFalse();
        }

        [TestMethod]
        public void PointIsInClickableArea_ReturnsFalse_InQuestTrackerBlockedRectangles()
        {
            var svc = new AreaService();

            var full = new RectangleF(0, 0, 400, 300);
            var health = new RectangleF(0, 290, 400, 300);
            var mana = new RectangleF(390, 290, 400, 300);
            var buffs = new RectangleF(0, 0, 30, 30);
            var questTrackerBlocks = new List<RectangleF>
            {
                new RectangleF(300, 50, 20, 60),
                new RectangleF(330, 50, 20, 60)
            };

            ApplySnapshot(svc, full, health, mana, buffs, questTrackerBlockedRectangles: questTrackerBlocks);

            svc.PointIsInClickableArea(new Vector2(310, 80)).Should().BeFalse();
            svc.PointIsInClickableArea(new Vector2(340, 80)).Should().BeFalse();
            svc.PointIsInClickableArea(new Vector2(260, 80)).Should().BeTrue();
        }

        [TestMethod]
        public void ShouldRetainQuestTrackerRectanglesOnEmptyRead_ReturnsTrue_WithinHoldWindow()
        {
            bool retain = BlockedAreaRefreshScheduler.ShouldRetainQuestTrackerRectanglesOnEmptyRead(
                currentRectangleCount: 2,
                now: 1_100,
                lastSuccessTimestampMs: 1_000,
                holdLastGoodMs: 200);

            retain.Should().BeTrue();
        }

        [TestMethod]
        public void ShouldRetainQuestTrackerRectanglesOnEmptyRead_ReturnsFalse_AfterHoldWindow()
        {
            bool retain = BlockedAreaRefreshScheduler.ShouldRetainQuestTrackerRectanglesOnEmptyRead(
                currentRectangleCount: 2,
                now: 1_250,
                lastSuccessTimestampMs: 1_000,
                holdLastGoodMs: 200);

            retain.Should().BeFalse();
        }

        [TestMethod]
        public void ShouldRefreshBlockedUiRectangles_ReturnsFalse_InsideRefreshWindow()
        {
            bool shouldRefresh = BlockedAreaRefreshScheduler.ShouldRefresh(
                now: 10_500,
                lastRefreshTimestampMs: 10_000,
                refreshIntervalMs: 10_000);

            shouldRefresh.Should().BeFalse();
        }

        [TestMethod]
        public void ShouldRefreshBlockedUiRectangles_ReturnsTrue_WhenIntervalElapsed()
        {
            bool shouldRefresh = BlockedAreaRefreshScheduler.ShouldRefresh(
                now: 20_000,
                lastRefreshTimestampMs: 10_000,
                refreshIntervalMs: 10_000);

            shouldRefresh.Should().BeTrue();
        }

        [TestMethod]
        public void ShouldRefreshBlockedUiRectangles_ReturnsTrue_OnFirstRefresh()
        {
            bool shouldRefresh = BlockedAreaRefreshScheduler.ShouldRefresh(
                now: 10_500,
                lastRefreshTimestampMs: 0,
                refreshIntervalMs: 10_000);

            shouldRefresh.Should().BeTrue();
        }

        [TestMethod]
        public void ShouldRefreshBlockedUiRectangles_ReturnsTrue_WhenForceRefreshRequested()
        {
            bool shouldRefresh = BlockedAreaRefreshScheduler.ShouldRefresh(
                now: 10_500,
                lastRefreshTimestampMs: 10_000,
                refreshIntervalMs: 10_000,
                forceRefresh: true);

            shouldRefresh.Should().BeTrue();
        }

        [TestMethod]
        public void ShouldRefreshBlockedUiRectangles_Supports500MsWindow_ForBuffsAndDebuffsRefresh()
        {
            bool shouldRefreshTooSoon = BlockedAreaRefreshScheduler.ShouldRefresh(
                now: 10_300,
                lastRefreshTimestampMs: 10_000,
                refreshIntervalMs: 500);

            bool shouldRefreshOnTime = BlockedAreaRefreshScheduler.ShouldRefresh(
                now: 10_500,
                lastRefreshTimestampMs: 10_000,
                refreshIntervalMs: 500);

            shouldRefreshTooSoon.Should().BeFalse();
            shouldRefreshOnTime.Should().BeTrue();
        }

        [TestMethod]
        public void HasAreaHashChanged_ReturnsTrue_OnFirstKnownArea()
        {
            bool changed = AreaChangeRules.HasAreaHashChanged(
                currentAreaHash: 123,
                lastKnownAreaHash: long.MinValue);

            changed.Should().BeTrue();
        }

        [TestMethod]
        public void HasAreaHashChanged_ReturnsTrue_WhenAreaChanges()
        {
            bool changed = AreaChangeRules.HasAreaHashChanged(
                currentAreaHash: 124,
                lastKnownAreaHash: 123);

            changed.Should().BeTrue();
        }

        [TestMethod]
        public void HasAreaHashChanged_ReturnsFalse_WhenAreaStaysSame()
        {
            bool changed = AreaChangeRules.HasAreaHashChanged(
                currentAreaHash: 123,
                lastKnownAreaHash: 123);

            changed.Should().BeFalse();
        }

        [TestMethod]
        public void HasAreaHashChanged_ReturnsFalse_WhenCurrentHashUnknown()
        {
            bool changed = AreaChangeRules.HasAreaHashChanged(
                currentAreaHash: long.MinValue,
                lastKnownAreaHash: 123);

            changed.Should().BeFalse();
        }

        [TestMethod]
        public void ShouldUseVisibleUiBlockedRectangle_ReturnsTrue_OnlyWhenValidAndVisible()
        {
            AreaVisibilityRules.ShouldUseVisibleUiBlockedRectangle(elementIsValid: true, elementIsVisible: true).Should().BeTrue();
            AreaVisibilityRules.ShouldUseVisibleUiBlockedRectangle(elementIsValid: true, elementIsVisible: false).Should().BeFalse();
            AreaVisibilityRules.ShouldUseVisibleUiBlockedRectangle(elementIsValid: false, elementIsVisible: true).Should().BeFalse();
            AreaVisibilityRules.ShouldUseVisibleUiBlockedRectangle(elementIsValid: false, elementIsVisible: false).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void NotificationChildRectangles_BlockClicksAndUnreadableStateFailsClosedOnPoE2()
        {
            var service = new AreaService();
            AreaBlockedSnapshotFixture.Publish(service, new AreaBlockedSnapshot
            {
                FullScreenRectangle = new RectangleF(0, 0, 400, 300),
                NotificationChildRectangles = [new RectangleF(40, 50, 100, 40), new RectangleF(200, 60, 40, 40)]
            });
            service.PointIsInClickableArea(new Vector2(80, 60)).Should().BeFalse();
            service.PointIsInClickableArea(new Vector2(210, 70)).Should().BeFalse();
            service.PointIsInClickableArea(new Vector2(300, 60)).Should().BeTrue();
            AreaBlockedSnapshotFixture.Publish(service, new AreaBlockedSnapshot
            {
                FullScreenRectangle = new RectangleF(0, 0, 400, 300),
                NotificationChildrenWithoutRectangle = true
            });
            service.PointIsInClickableArea(new Vector2(200, 60)).Should().Be(!HostGame.IsPoE2);
        }

        [TestMethod]
        public void PointIsInClickableArea_ReturnsFalse_InChatPanelBlockedRectangle()
        {
            var svc = new AreaService();

            var full = new RectangleF(0, 0, 400, 300);
            var health = new RectangleF(0, 290, 400, 300);
            var mana = new RectangleF(390, 290, 400, 300);
            var buffs = new RectangleF(0, 0, 30, 30);
            var chatBlocked = new RectangleF(40, 220, 100, 40);

            ApplySnapshot(svc, full, health, mana, buffs, chatPanelBlockedRectangle: chatBlocked);

            svc.PointIsInClickableArea(new Vector2(80, 240)).Should().BeFalse();
            svc.PointIsInClickableArea(new Vector2(200, 240)).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ChatInvisBlocksPointAndRectangleOnlyInPoE2()
        {
            var service = new AreaService();
            AreaBlockedSnapshotFixture.Publish(service, new AreaBlockedSnapshot
            {
                FullScreenRectangle = new RectangleF(0, 0, 400, 300),
                ChatInvisBlockedRectangle = new RectangleF(40, 220, 100, 40)
            });

            service.PointIsInClickableArea(new Vector2(80, 240)).Should().Be(!HostGame.IsPoE2);
            service.IsClientRectangleClickable(null, new RectangleF(80, 240, 20, 20)).Should().Be(!HostGame.IsPoE2);
            service.PointIsInClickableArea(new Vector2(200, 240)).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void DeliriumBarBlocksPointsAndOverlapsOnlyOnPoE2()
        {
            var service = new AreaService();
            AreaBlockedSnapshotFixture.Publish(service, new AreaBlockedSnapshot
            {
                FullScreenRectangle = new RectangleF(0, 0, 400, 300),
                DeliriumBarBlockedRectangle = new RectangleF(100, 20, 200, 30)
            });

            service.PointIsInClickableArea(new Vector2(150, 30)).Should().Be(!HostGame.IsPoE2);
            service.IsClientRectangleClickable(null, new RectangleF(150, 30, 10, 10)).Should().Be(!HostGame.IsPoE2);
            service.PointIsInClickableArea(new Vector2(150, 70)).Should().BeTrue();

            AreaBlockedSnapshotFixture.Publish(service, new AreaBlockedSnapshot
            {
                FullScreenRectangle = new RectangleF(0, 0, 400, 300),
                DeliriumBarWithoutRectangle = true
            });
            service.PointIsInClickableArea(new Vector2(150, 70)).Should().Be(!HostGame.IsPoE2);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void RitualWindowIgnoresOnlyTheDeliriumBarAndRestoresItWhenClosed()
        {
            var service = new AreaService();
            var snapshot = new AreaBlockedSnapshot
            {
                FullScreenRectangle = new RectangleF(0, 0, 400, 300),
                DeliriumBarBlockedRectangle = new RectangleF(100, 20, 200, 30),
                ChatPanelBlockedRectangle = new RectangleF(180, 20, 20, 30)
            };
            var point = new Vector2(150, 30);
            var rectangle = new RectangleF(150, 30, 10, 10);
            AreaBlockedSnapshotFixture.Publish(service, snapshot);
            service.PointIsInClickableArea(point, false).Should().Be(!HostGame.IsPoE2);
            service.PointIsInClickableArea(point, true).Should().BeTrue();
            service.PointIsInClickableArea(new Vector2(190, 30), true).Should().BeFalse();
            AreaService.IsClientRectangleClickable(snapshot, rectangle, false).Should().Be(!HostGame.IsPoE2);
            AreaService.IsClientRectangleClickable(snapshot, rectangle, true).Should().BeTrue();
            AreaService.IsClientRectangleClickable(snapshot, new RectangleF(185, 30, 5, 5), true).Should().BeFalse();

            var unreadable = new AreaBlockedSnapshot { FullScreenRectangle = snapshot.FullScreenRectangle, DeliriumBarWithoutRectangle = true };
            AreaBlockedSnapshotFixture.Publish(service, unreadable);
            service.PointIsInClickableArea(point, false).Should().Be(!HostGame.IsPoE2);
            service.PointIsInClickableArea(point, true).Should().BeTrue();
            AreaService.IsClientRectangleClickable(unreadable, rectangle, true).Should().BeTrue();
            AreaBlockedSnapshotFixture.Publish(service, new AreaBlockedSnapshot { FullScreenRectangle = snapshot.FullScreenRectangle, BuffsWithoutRectangle = true });
            service.PointIsInClickableArea(point, true).Should().Be(!HostGame.IsPoE2);
            AreaBlockedSnapshotFixture.Publish(service, snapshot);
            service.PointIsInClickableArea(point, false).Should().Be(!HostGame.IsPoE2);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void RitualWindowVisibilityMustBeValidAndReadable()
        {
            dynamic window = new System.Dynamic.ExpandoObject();
            window.IsValid = true;
            window.IsVisible = true;
            dynamic ui = new System.Dynamic.ExpandoObject();
            ui.RitualWindow = window;
            dynamic state = new System.Dynamic.ExpandoObject();
            state.IngameUi = ui;
            dynamic controller = new System.Dynamic.ExpandoObject();
            controller.IngameState = state;

            AreaService.IsRitualWindowVisible((object)controller).Should().BeTrue();
            window.IsVisible = false;
            AreaService.IsRitualWindowVisible((object)controller).Should().BeFalse();
            window.IsVisible = true;
            window.IsValid = false;
            AreaService.IsRitualWindowVisible((object)controller).Should().BeFalse();
            ui.RitualWindow = null;
            AreaService.IsRitualWindowVisible((object)controller).Should().BeFalse();
        }

        [TestMethod]
        public void PointIsInClickableArea_ReturnsFalse_InMapPanelBlockedRectangle()
        {
            var svc = new AreaService();

            var full = new RectangleF(0, 0, 400, 300);
            var health = new RectangleF(0, 290, 400, 300);
            var mana = new RectangleF(390, 290, 400, 300);
            var buffs = new RectangleF(0, 0, 30, 30);
            var mapBlocked = new RectangleF(300, 0, 90, 120);

            ApplySnapshot(svc, full, health, mana, buffs, mapPanelBlockedRectangle: mapBlocked);

            svc.PointIsInClickableArea(new Vector2(340, 60)).Should().BeFalse();
            svc.PointIsInClickableArea(new Vector2(250, 60)).Should().BeTrue();
        }

        [TestMethod]
        public void PointIsInClickableArea_ReturnsFalse_InXpBarBlockedRectangle()
        {
            var svc = new AreaService();

            var full = new RectangleF(0, 0, 400, 300);
            var health = new RectangleF(0, 290, 400, 300);
            var mana = new RectangleF(390, 290, 400, 300);
            var buffs = new RectangleF(0, 0, 30, 30);
            var xpBarBlocked = new RectangleF(120, 120, 70, 80);

            ApplySnapshot(svc, full, health, mana, buffs, xpBarBlockedRectangle: xpBarBlocked);

            svc.PointIsInClickableArea(new Vector2(180, 150)).Should().BeFalse();
            svc.PointIsInClickableArea(new Vector2(230, 150)).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PointIsInClickableArea_ReturnsFalse_InDelveBlockedRectangle()
        {
            var svc = new AreaService();

            var full = new RectangleF(0, 0, 400, 300);
            var health = new RectangleF(0, 290, 400, 300);
            var mana = new RectangleF(390, 290, 400, 300);
            var buffs = new RectangleF(0, 0, 30, 30);
            var delveBlocked = new RectangleF(120, 120, 70, 80);

            ApplySnapshot(svc, full, health, mana, buffs, delveBlockedRectangle: delveBlocked);

            svc.PointIsInClickableArea(new Vector2(180, 150)).Should().BeFalse();
            svc.PointIsInClickableArea(new Vector2(230, 150)).Should().BeTrue();
        }

        [TestMethod]
        public void PointIsInClickableArea_ReturnsFalse_InButtonsBlockedRectangle()
        {
            var svc = new AreaService();

            var full = new RectangleF(0, 0, 400, 300);
            var health = new RectangleF(0, 290, 400, 300);
            var mana = new RectangleF(390, 290, 400, 300);
            var buffs = new RectangleF(0, 0, 30, 30);
            var buttonsBlocked = new RectangleF(250, 120, 60, 70);

            ApplySnapshot(svc, full, health, mana, buffs, buttonsBlockedRectangle: buttonsBlocked);

            svc.PointIsInClickableArea(new Vector2(280, 150)).Should().BeFalse();
            svc.PointIsInClickableArea(new Vector2(230, 150)).Should().BeTrue();
        }

        [TestMethod]
        public void PointIsInClickableArea_ReturnsFalse_InRitualBlockedRectangle()
        {
            var svc = new AreaService();

            var full = new RectangleF(0, 0, 400, 300);
            var health = new RectangleF(0, 290, 400, 300);
            var mana = new RectangleF(390, 290, 400, 300);
            var buffs = new RectangleF(0, 0, 30, 30);
            var ritualBlocked = new RectangleF(260, 130, 60, 80);

            ApplySnapshot(svc, full, health, mana, buffs, ritualBlockedRectangle: ritualBlocked);

            svc.PointIsInClickableArea(new Vector2(300, 170)).Should().BeFalse();
            svc.PointIsInClickableArea(new Vector2(230, 170)).Should().BeTrue();
        }

        [TestMethod]
        public void PointIsInClickableArea_ReturnsFalse_InSentinelBlockedRectangle()
        {
            var svc = new AreaService();

            var full = new RectangleF(0, 0, 400, 300);
            var health = new RectangleF(0, 290, 400, 300);
            var mana = new RectangleF(390, 290, 400, 300);
            var buffs = new RectangleF(0, 0, 30, 30);
            var sentinelBlocked = new RectangleF(200, 120, 70, 80);

            ApplySnapshot(svc, full, health, mana, buffs, sentinelBlockedRectangle: sentinelBlocked);

            svc.PointIsInClickableArea(new Vector2(230, 150)).Should().BeFalse();
            svc.PointIsInClickableArea(new Vector2(300, 150)).Should().BeTrue();
        }

        [TestMethod]
        public void PointIsInClickableArea_ReturnsFalse_InTertiaryFlaskAndSkillsRectangles()
        {
            var svc = new AreaService();

            var full = new RectangleF(0, 0, 500, 300);
            var health = new RectangleF(0, 290, 500, 300);
            var mana = new RectangleF(490, 290, 500, 300);
            var buffs = new RectangleF(0, 0, 30, 30);

            ApplySnapshot(
                svc,
                full,
                health,
                mana,
                buffs,
                flaskTertiaryRectangle: new RectangleF(120, 220, 170, 300),
                skillsTertiaryRectangle: new RectangleF(330, 220, 380, 300));

            svc.PointIsInClickableArea(new Vector2(140, 250)).Should().BeFalse();
            svc.PointIsInClickableArea(new Vector2(480, 250)).Should().BeFalse();
            svc.PointIsInClickableArea(new Vector2(250, 200)).Should().BeTrue();
        }

        [TestMethod]
        public void PointIsInClickableArea_ReturnsFalse_InBuffsAndDebuffsBlockedRectangles()
        {
            var svc = new AreaService();

            var full = new RectangleF(0, 0, 400, 300);
            var health = new RectangleF(0, 290, 400, 300);
            var mana = new RectangleF(390, 290, 400, 300);
            var buffs = RectangleF.Empty;
            var buffRects = new List<RectangleF>
            {
                new RectangleF(20, 20, 60, 60),
                new RectangleF(90, 20, 60, 60)
            };

            ApplySnapshot(svc, full, health, mana, buffs, buffsAndDebuffsRectangles: buffRects);

            svc.PointIsInClickableArea(new Vector2(50, 50)).Should().BeFalse();
            svc.PointIsInClickableArea(new Vector2(120, 50)).Should().BeFalse();
            svc.PointIsInClickableArea(new Vector2(200, 50)).Should().BeTrue();
        }

        [TestMethod]
        public void PointIsInClickableArea_ReturnsFalse_ForUiBlockedRectangles_WhenPointIsAbsoluteAndRectIsClientSpace()
        {
            var svc = new AreaService();

            // Full-screen in absolute coordinates (window offset from origin).
            var full = new RectangleF(100, 50, 900, 650);
            var health = new RectangleF(100, 600, 200, 650);
            var mana = new RectangleF(800, 600, 900, 650);
            var buffs = RectangleF.Empty;

            ApplySnapshot(
                svc,
                full,
                health,
                mana,
                buffs,
                buttonsBlockedRectangle: new RectangleF(200, 100, 120, 60));

            // Absolute point maps to client (220,120) and should be blocked.
            svc.PointIsInClickableArea(new Vector2(320, 170)).Should().BeFalse();

            // Absolute point maps to client (500,400) and should remain clickable.
            svc.PointIsInClickableArea(new Vector2(600, 450)).Should().BeTrue();
        }

        [TestMethod]
        public void ResolveRefreshAgeMs_ReturnsElapsedTime_WhenTimestampIsInThePast()
        {
            AreaService.ResolveRefreshAgeMs(now: 1_000, lastRefreshTimestampMs: 750).Should().Be(250);
        }

        [TestMethod]
        public void ResolveRefreshAgeMs_ReturnsZero_WhenTimestampIsInTheFuture()
        {
            AreaService.ResolveRefreshAgeMs(now: 1_000, lastRefreshTimestampMs: 1_100).Should().Be(0);
        }

        [TestMethod]
        public void ResolveRefreshAgeMs_ReturnsNull_WhenTimestampWasNeverSet()
        {
            AreaService.ResolveRefreshAgeMs(now: 1_000, lastRefreshTimestampMs: 0).Should().BeNull();
        }

        private static void ApplySnapshot(
            AreaService svc,
            RectangleF full,
            RectangleF health,
            RectangleF mana,
            RectangleF buffs,
            RectangleF? flaskTertiaryRectangle = null,
            RectangleF? skillsTertiaryRectangle = null,
            RectangleF? chatPanelBlockedRectangle = null,
            RectangleF? mapPanelBlockedRectangle = null,
            RectangleF? xpBarBlockedRectangle = null,
            RectangleF? delveBlockedRectangle = null,
            RectangleF? buttonsBlockedRectangle = null,
            RectangleF? ritualBlockedRectangle = null,
            RectangleF? sentinelBlockedRectangle = null,
            IReadOnlyList<RectangleF>? buffsAndDebuffsRectangles = null,
            IReadOnlyList<RectangleF>? questTrackerBlockedRectangles = null)
        {
            AreaBlockedSnapshotFixture.Publish(svc, new AreaBlockedSnapshot
            {
                FullScreenRectangle = full,
                HealthAndFlaskRectangle = health,
                ManaAndSkillsRectangle = mana,
                HealthSquareRectangle = health,
                FlaskRectangle = RectangleF.Empty,
                FlaskTertiaryRectangle = flaskTertiaryRectangle ?? RectangleF.Empty,
                SkillsRectangle = RectangleF.Empty,
                SkillsTertiaryRectangle = skillsTertiaryRectangle ?? RectangleF.Empty,
                ManaSquareRectangle = mana,
                BuffsAndDebuffsRectangle = buffs,
                ChatPanelBlockedRectangle = chatPanelBlockedRectangle ?? RectangleF.Empty,
                MapPanelBlockedRectangle = mapPanelBlockedRectangle ?? RectangleF.Empty,
                XpBarBlockedRectangle = xpBarBlockedRectangle ?? RectangleF.Empty,
                DelveBlockedRectangle = delveBlockedRectangle ?? RectangleF.Empty,
                ButtonRectangles = new[] { buttonsBlockedRectangle, ritualBlockedRectangle, sentinelBlockedRectangle }
                    .Where(rect => rect.HasValue).Select(rect => rect!.Value).ToArray(),
                BuffsAndDebuffsRectangles = buffsAndDebuffsRectangles ?? [],
                QuestTrackerBlockedRectangles = questTrackerBlockedRectangles ?? []
            });
        }
    }
}
