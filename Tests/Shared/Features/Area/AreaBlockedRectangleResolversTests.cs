namespace ClickIt.Tests.Features.Area
{
    [TestClass]
    public class AreaBlockedRectangleResolversTests
    {
        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow("Buffs", false, "1,24")]
        [DataRow("Debuffs", false, "1,25")]
        [DataRow("Buffs", true, "1,17")]
        [DataRow("Debuffs", true, "1,18")]
        [DataRow("DeliriumBar", true, "1,10,0,0")]
        [DataRow("NotificationChildrenGroup", true, "7")]
        [DataRow("ButtonGroup", false, "7")]
        [DataRow("ButtonContainers", true, "17,18,19")]
        [DataRow("QuestRows", false, "0,0")]
        [DataRow("QuestRows", true, "0,0,0")]
        [DataRow("QuestRowControl", false, "1")]
        [DataRow("QuestRowControl", true, "0,1,0")]
        public void NamedOffsetsUseTheSelectedHost(string name, bool poe2, string expected)
        {
            var kind = Enum.Parse<AreaBlockedRectangleKind>(name);
            string.Join(",", AreaBlockedRectangleResolver.GetPath(kind, poe2)).Should().Be(expected);
        }

        private sealed class UnreadableQuestNode
        {
            public List<object> Children => throw new InvalidOperationException("Unavailable UI");
        }

        private sealed class UnreadableVisibleQuestRectangle
        {
            public bool IsValid => true;
            public bool IsVisible => true;
            public RectangleF ClientRect => throw new InvalidOperationException("Unavailable rectangle");
        }

        private sealed class QuestRows
        {
            public List<object> Children { get; } = [];
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PoE2QuestTracker_ReportsVisibleRowWithUnreadableRectangle()
        {
            object row = new List<object> { new List<object> { new object(), new List<object> { new UnreadableVisibleQuestRectangle() } } };
            var rows = new QuestRows();
            rows.Children.Add(row);
            object root = new List<object> { new List<object> { new List<object> { rows } } };
            AreaBlockedRectangleCollectionResolver.ResolveQuestTrackerBlockedRectanglesFromRoot(root, true, out bool complete, out bool missing)
                .Should().BeEmpty();
            complete.Should().BeFalse();
            missing.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PoE2QuestTracker_ReportsThrowingChildReadAsIncomplete()
        {
            List<RectangleF> result = AreaBlockedRectangleCollectionResolver.ResolveQuestTrackerBlockedRectanglesFromRoot(
                new UnreadableQuestNode(), true, out bool complete, out bool missing);
            result.Should().BeEmpty();
            complete.Should().BeFalse();
            missing.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PoE2QuestTracker_ConfirmedAbsentRootChildDoesNotPauseInput()
        {
            AreaBlockedRectangleCollectionResolver.ResolveQuestTrackerBlockedRectanglesFromRoot(
                new List<object>(), true, out bool complete, out bool missing).Should().BeEmpty();
            complete.Should().BeTrue();
            missing.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PoE2NotificationRectangle_DistinguishesHiddenAndUnavailable()
        {
            var root = new AreaUiNodeTraversalTests.FakeNode();
            var button = EnsurePath(root, [4]);
            button.ClientRect = new RectangleF(10, 20, 30, 40);
            AreaBlockedRectangleResolver.ResolveKnownNotificationRectangleFromRoot(root).Should().Be(button.ClientRect);
            button.IsVisible = false;
            AreaBlockedRectangleResolver.ResolveKnownNotificationRectangleFromRoot(root).Should().Be(RectangleF.Empty);
            button.IsValid = false;
            AreaBlockedRectangleResolver.ResolveKnownNotificationRectangleFromRoot(root).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ExpeditionControls_ResolveOnlyTheVisibleDetonatorAndUndoChildren()
        {
            var root = new AreaUiNodeTraversalTests.FakeNode();
            var detonator = EnsurePath(root, [1, 0]);
            detonator.ClientRect = new RectangleF(50, 60, 80, 45);
            var undo = EnsurePath(root, [1, 0, 0]);
            undo.ClientRect = new RectangleF(130, 60, 20, 20);
            EnsurePath(root, [1, 1]).ClientRect = new RectangleF(200, 60, 45, 45);

            AreaBlockedRectangleResolver.GetLabel(AreaBlockedRectangleKind.Detonator).Should().Be("Detonator");
            AreaBlockedRectangleResolver.GetLabel(AreaBlockedRectangleKind.DetonatorUndo).Should().Be("Detonator Undo");
            AreaBlockedRectangleResolver.ResolveExpeditionControls(root).Should().Be((detonator.ClientRect, undo.ClientRect, false));
            undo.IsVisible = false;
            AreaBlockedRectangleResolver.ResolveExpeditionControls(root).Should().Be((detonator.ClientRect, RectangleF.Empty, false));
            undo.IsVisible = true;
            undo.ClientRect = new RectangleF(float.NaN, 60, 20, 20);
            AreaBlockedRectangleResolver.ResolveExpeditionControls(root).Should().Be((detonator.ClientRect, RectangleF.Empty, true));
            root.IsVisible = false;
            AreaBlockedRectangleResolver.ResolveExpeditionControls(root).Should().Be((RectangleF.Empty, RectangleF.Empty, false));
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ButtonRectangles_CollectVisibleChildrenAcrossAllThreeContainers()
        {
            var root = new AreaUiNodeTraversalTests.FakeNode();
            var first = EnsurePath(root, [7, 17, 0]);
            first.ClientRect = new RectangleF(10, 20, 30, 40);
            var second = EnsurePath(root, [7, 18, 0]);
            second.ClientRect = new RectangleF(50, 20, 30, 40);
            var hidden = EnsurePath(root, [7, 18, 1]);
            hidden.ClientRect = new RectangleF(90, 20, 30, 40);
            hidden.IsVisible = false;
            var third = EnsurePath(root, [7, 19, 0]);
            third.ClientRect = new RectangleF(130, 20, 30, 40);

            AreaBlockedRectangleCollectionResolver.ResolveButtonRectanglesFromRoot(root)
                .Should().Equal(first.ClientRect, second.ClientRect, third.ClientRect);
            EnsurePath(root, [7, 19]).IsVisible = false;
            AreaBlockedRectangleCollectionResolver.ResolveButtonRectanglesFromRoot(root)
                .Should().Equal(first.ClientRect, second.ClientRect);
        }

        [TestMethod]
        public void RectangleResolvers_ReturnExpectedRectangles_FromObjectRoots()
        {
            RectangleF chatRect = new(10, 20, 30, 40);
            RectangleF mapRect = new(11, 21, 31, 41);
            RectangleF xpRect = new(12, 22, 32, 42);
            RectangleF delveRect = new(13, 23, 33, 43);

            AreaBlockedRectangleResolver.ResolveBlockedRectangleFromRoot(CreatePathRoot(chatRect, 1, 2, 2), AreaBlockedRectangleKind.ChatPanel).Should().Be(chatRect);
            AreaBlockedRectangleResolver.ResolveBlockedRectangleFromRoot(CreatePathRoot(mapRect, 2, 1), AreaBlockedRectangleKind.MapPanel).Should().Be(mapRect);
            AreaBlockedRectangleResolver.ResolveBlockedRectangleFromRoot(CreatePathRoot(xpRect, 0), AreaBlockedRectangleKind.XpBar).Should().Be(xpRect);
            List<object?> skills = Enumerable.Range(0, 14).Select(_ => (object?)new AreaUiNodeTraversalTests.FakeNode()).ToList();
            ((AreaUiNodeTraversalTests.FakeNode)skills[13]!).Children.Add(new AreaUiNodeTraversalTests.FakeNode { ClientRect = delveRect });
            AreaBlockedRectangleResolver.ResolveBlockedRectangleFromRoot(skills, AreaBlockedRectangleKind.Delve).Should().Be(delveRect);

            AreaBlockedRectangleResolver.GetLabel(AreaBlockedRectangleKind.ChatPanel).Should().Be("Chat");
            AreaBlockedRectangleResolver.GetLabel(AreaBlockedRectangleKind.MapPanel).Should().Be("Map");
            AreaBlockedRectangleResolver.GetLabel(AreaBlockedRectangleKind.XpBar).Should().Be("XP Bar");
            AreaBlockedRectangleResolver.GetLabel(AreaBlockedRectangleKind.Delve).Should().Be("Delve");
        }

        [TestMethod]
        public void ResolveBuffsAndDebuffsBlockedRectanglesFromRoot_MapsVisibleRectanglesByChildIndex()
        {
            var root = new AreaUiNodeTraversalTests.FakeNode();
            var child1 = EnsurePath(root, [1]);
            EnsureIndexedChild(child1, 23).ClientRect = new RectangleF(1, 2, 10, 10);
            EnsureIndexedChild(child1, 24).ClientRect = new RectangleF(3, 4, 10, 10);
            EnsureIndexedChild(child1, 25).ClientRect = new RectangleF(5, 6, 10, 10);

            (RectangleF buffs, RectangleF debuffs) = AreaBlockedRectangleCollectionResolver.ResolveBuffsAndDebuffsBlockedRectanglesFromRoot(root);

            buffs.Should().Be(new RectangleF(3, 4, 10, 10));
            debuffs.Should().Be(new RectangleF(5, 6, 10, 10));
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PoE2BuffsAndDebuffs_UseSuppliedPathsAndIndependentVisibility()
        {
            var root = new AreaUiNodeTraversalTests.FakeNode();
            var buff = EnsurePath(root, [1, 17]);
            buff.ClientRect = new RectangleF(3, 4, 100, 20);
            EnsurePath(root, [1, 17, 6, 0]).ClientRect = new RectangleF(4, 5, 10, 10);
            EnsurePath(root, [1, 17, 2, 0]).ClientRect = new RectangleF(5, 8, 10, 10);
            var debuff = EnsurePath(root, [1, 18]);
            debuff.ClientRect = new RectangleF(10, 30, 90, 20);
            EnsurePath(root, [1, 18, 1, 0]).ClientRect = new RectangleF(11, 31, 10, 10);
            var poe1Buff = EnsurePath(root, [1, 24]);
            var poe1Debuff = EnsurePath(root, [1, 25]);
            poe1Buff.ClientRect = new RectangleF(20, 30, 50, 50);
            poe1Debuff.ClientRect = new RectangleF(50, 30, 50, 50);

            AreaBlockedRectangleCollectionResolver.ResolveBuffsAndDebuffsBlockedRectanglesFromRoot(root, isPoE2: false)
                .Should().Be((poe1Buff.ClientRect, poe1Debuff.ClientRect));
            AreaBlockedRectangleCollectionResolver.ResolveBuffsAndDebuffsBlockedRectanglesFromRoot(root, isPoE2: true)
                .Should().Be((buff.ClientRect, debuff.ClientRect));
            buff.IsVisible = false;
            AreaBlockedRectangleCollectionResolver.ResolveBuffsAndDebuffsBlockedRectanglesFromRoot(root, isPoE2: true)
                .Should().Be((RectangleF.Empty, debuff.ClientRect));
            debuff.IsVisible = false;
            AreaBlockedRectangleCollectionResolver.ResolveBuffsAndDebuffsBlockedRectanglesFromRoot(root, isPoE2: true)
                .Should().Be((RectangleF.Empty, RectangleF.Empty));
        }

        [TestMethod]
        public void ResolveBuffsAndDebuffsBlockedRectanglesFromRoot_ExcludesHiddenRectangles()
        {
            var root = new AreaUiNodeTraversalTests.FakeNode();
            var child1 = EnsurePath(root, [1]);
            EnsureIndexedChild(child1, 24).ClientRect = new RectangleF(3, 4, 10, 10);
            EnsureIndexedChild(child1, 25).ClientRect = new RectangleF(5, 6, 10, 10);
            EnsureIndexedChild(child1, 25).IsVisible = false;

            (RectangleF buffs, RectangleF debuffs) = AreaBlockedRectangleCollectionResolver.ResolveBuffsAndDebuffsBlockedRectanglesFromRoot(root);

            buffs.Should().Be(new RectangleF(3, 4, 10, 10));
            debuffs.Should().Be(RectangleF.Empty);
        }

        [TestMethod]
        public void ResolveBuffsAndDebuffsBlockedRectanglesFromRoot_PreservesDebuffSlotWhenBuffsAreHidden()
        {
            var root = new AreaUiNodeTraversalTests.FakeNode();
            var child1 = EnsurePath(root, [1]);
            EnsureIndexedChild(child1, 24).ClientRect = new RectangleF(3, 4, 10, 10);
            EnsureIndexedChild(child1, 24).IsVisible = false;
            EnsureIndexedChild(child1, 25).ClientRect = new RectangleF(5, 6, 10, 10);

            (RectangleF buffs, RectangleF debuffs) = AreaBlockedRectangleCollectionResolver.ResolveBuffsAndDebuffsBlockedRectanglesFromRoot(root);

            buffs.Should().Be(RectangleF.Empty);
            debuffs.Should().Be(new RectangleF(5, 6, 10, 10));
        }

        [TestMethod]
        public void ResolveQuestTrackerBlockedRectanglesFromRoot_CollectsOnlyValidClickableChildren()
        {
            var root = new AreaUiNodeTraversalTests.FakeNode();
            var rowsRoot = EnsurePath(root, [0, 0]);

            var validRow = new AreaUiNodeTraversalTests.FakeNode();
            EnsureIndexedChild(validRow, 1).ClientRect = new RectangleF(10, 20, 30, 40);
            rowsRoot.Children.Add(validRow);

            var tinyRow = new AreaUiNodeTraversalTests.FakeNode();
            EnsureIndexedChild(tinyRow, 1).ClientRect = new RectangleF(0, 0, 1, 40);
            rowsRoot.Children.Add(tinyRow);

            var missingClickableRow = new AreaUiNodeTraversalTests.FakeNode();
            rowsRoot.Children.Add(missingClickableRow);

            List<RectangleF> rectangles = AreaBlockedRectangleCollectionResolver.ResolveQuestTrackerBlockedRectanglesFromRoot(root);

            rectangles.Should().Equal([new RectangleF(10, 20, 30, 40)]);
        }

        [TestMethod]
        public void ResolveQuestTrackerBlockedRectanglesFromRoot_ReturnsEmpty_WhenRootPathMissing()
        {
            AreaBlockedRectangleCollectionResolver.ResolveQuestTrackerBlockedRectanglesFromRoot(new AreaUiNodeTraversalTests.FakeNode())
                .Should().BeEmpty();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PoE2QuestTracker_UsesEachTextChildRatherThanTheRowOrParent()
        {
            var root = new AreaUiNodeTraversalTests.FakeNode();
            EnsurePath(root, [0, 0, 0]).ClientRect = new RectangleF(1, 2, 500, 500);
            EnsurePath(root, [0, 0, 0, 0]).ClientRect = new RectangleF(3, 4, 400, 40);
            RectangleF first = new(20, 30, 100, 20);
            RectangleF second = new(20, 60, 120, 20);
            EnsurePath(root, [0, 0, 0, 0, 0, 1, 0]).ClientRect = first;
            EnsurePath(root, [0, 0, 0, 1, 0, 1, 0]).ClientRect = second;
            EnsurePath(root, [0, 0, 0, 2]);

            AreaBlockedRectangleCollectionResolver.ResolveQuestTrackerBlockedRectanglesFromRoot(root, isPoE2: true)
                .Should().Equal(first, second);
            AreaBlockedRectangleCollectionResolver.ResolveQuestTrackerBlockedRectanglesFromRoot(root, true, out bool complete)
                .Should().Equal(first, second);
            complete.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PoE2ChatInvis_UsesChatPanelChildEvenWhenHidden()
        {
            RectangleF chatInvis = new(10, 200, 100, 20);
            var root = CreatePathRoot(chatInvis, 1, 2, 2);
            EnsurePath(root, [1, 2, 2]).IsVisible = false;
            EnsurePath(root, [1, 2, 1]).ClientRect = new RectangleF(10, 230, 100, 20);

            AreaBlockedRectangleResolver.ResolveBlockedRectangleFromRoot(root, AreaBlockedRectangleKind.ChatInvis, isPoE2: true)
                .Should().Be(chatInvis);
            AreaBlockedRectangleResolver.GetLabel(AreaBlockedRectangleKind.ChatInvis).Should().Be("ChatInvis");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PoE2ChatAndNotifications_UseTheirRespectiveChildren()
        {
            RectangleF chat = new(10, 20, 100, 40);
            RectangleF notification = new(30, 40, 50, 20);
            var chatRoot = CreateVisiblePathRoot(chat, 11);
            var previousChat = EnsurePath(chatRoot, [10]);
            previousChat.ClientRect = new RectangleF(200, 210, 80, 30);
            previousChat.IsVisible = true;
            AreaBlockedRectangleResolver.ResolveBlockedRectangleFromRoot(chatRoot, AreaBlockedRectangleKind.ChatPanel, isPoE2: true)
                .Should().Be(chat);
            AreaBlockedRectangleResolver.ResolveKnownPoE2RectangleFromRoot(chatRoot, AreaBlockedRectangleKind.ChatPanel, out bool missingChat)
                .Should().Be(chat);
            missingChat.Should().BeFalse();
            EnsurePath(chatRoot, [11]).IsVisible = false;
            AreaBlockedRectangleResolver.ResolveKnownPoE2RectangleFromRoot(chatRoot, AreaBlockedRectangleKind.ChatPanel, out missingChat)
                .Should().Be(RectangleF.Empty);
            missingChat.Should().BeFalse();
            var notificationRoot = CreateVisiblePathRoot(notification, 4);
            AreaBlockedRectangleResolver.ResolveBlockedRectangleFromRoot(notificationRoot, AreaBlockedRectangleKind.NotificationButtons, isPoE2: true)
                .Should().Be(notification);
            EnsurePath(notificationRoot, [4]).IsVisible = false;
            AreaBlockedRectangleResolver.ResolveBlockedRectangleFromRoot(notificationRoot, AreaBlockedRectangleKind.NotificationButtons, isPoE2: true)
                .Should().Be(RectangleF.Empty);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PoE2NotificationChildren_UseEachVisibleChildAndReportUnreadableRectangle()
        {
            RectangleF first = new(10, 20, 100, 80);
            RectangleF second = new(130, 20, 40, 30);
            var root = CreateVisiblePathRoot(first, 7, 0);
            EnsurePath(root, [7, 1]).ClientRect = second;
            AreaBlockedRectangleCollectionResolver.ResolvePoE2NotificationChildRectangles(root, out bool complete)
                .Should().Equal(first, second);
            complete.Should().BeTrue();
            EnsurePath(root, [7, 0]).IsVisible = false;
            AreaBlockedRectangleCollectionResolver.ResolvePoE2NotificationChildRectangles(root, out complete)
                .Should().Equal(second);
            complete.Should().BeTrue();
            EnsurePath(root, [7, 0]).IsVisible = true;
            EnsurePath(root, [7, 0]).ClientRect = new RectangleF(float.NaN, 0, 10, 10);
            AreaBlockedRectangleCollectionResolver.ResolvePoE2NotificationChildRectangles(root, out complete)
                .Should().Equal(second);
            complete.Should().BeFalse();
            AreaBlockedRectangleCollectionResolver.ResolvePoE2NotificationChildRectangles(new AreaUiNodeTraversalTests.FakeNode(), out complete)
                .Should().BeEmpty();
            complete.Should().BeTrue();
            AreaBlockedRectangleCollectionResolver.ResolvePoE2NotificationChildRectangles(null, out complete).Should().BeEmpty();
            complete.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PoE2MapRectangle_DistinguishesVisibleHiddenAndUnavailable()
        {
            RectangleF rect = new(10, 20, 100, 80);
            var root = CreateVisiblePathRoot(rect, 2, 1);
            AreaBlockedRectangleResolver.ResolveKnownPoE2RectangleFromRoot(root, AreaBlockedRectangleKind.MapPanel, out bool missing)
                .Should().Be(rect);
            missing.Should().BeFalse();
            EnsurePath(root, [2, 1]).IsVisible = false;
            AreaBlockedRectangleResolver.ResolveKnownPoE2RectangleFromRoot(root, AreaBlockedRectangleKind.MapPanel, out missing)
                .Should().Be(RectangleF.Empty);
            missing.Should().BeFalse();
            AreaBlockedRectangleResolver.ResolveKnownPoE2RectangleFromRoot(null, AreaBlockedRectangleKind.MapPanel, out missing)
                .Should().BeNull();
        }

        private static AreaUiNodeTraversalTests.FakeNode CreatePathRoot(RectangleF rect, params int[] path)
        {
            var root = new AreaUiNodeTraversalTests.FakeNode();
            EnsurePath(root, path).ClientRect = rect;
            return root;
        }

        private static AreaUiNodeTraversalTests.FakeNode CreateVisiblePathRoot(RectangleF rect, params int[] path)
        {
            var root = CreatePathRoot(rect, path);
            AreaUiNodeTraversalTests.FakeNode leaf = EnsurePath(root, path);
            leaf.IsValid = true;
            leaf.IsVisible = true;
            return root;
        }

        private static AreaUiNodeTraversalTests.FakeNode EnsurePath(AreaUiNodeTraversalTests.FakeNode root, int[] path)
        {
            AreaUiNodeTraversalTests.FakeNode current = root;
            for (int i = 0; i < path.Length; i++)
                current = EnsureIndexedChild(current, path[i]);


            return current;
        }

        private static AreaUiNodeTraversalTests.FakeNode EnsureIndexedChild(AreaUiNodeTraversalTests.FakeNode parent, int index)
        {
            while (parent.Children.Count <= index)
                parent.Children.Add(new AreaUiNodeTraversalTests.FakeNode());


            return parent.Children[index];
        }
    }
}
