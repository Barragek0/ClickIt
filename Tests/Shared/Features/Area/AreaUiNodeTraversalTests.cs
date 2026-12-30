namespace ClickIt.Tests.Features.Area
{
    [TestClass]
    public class AreaUiNodeTraversalTests
    {
        private sealed class UnreadableVisibleNode
        {
            public bool IsValid => true;
            public bool IsVisible => true;
            public RectangleF ClientRect => throw new InvalidOperationException("Unavailable rectangle");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void KnownVisibleRectangle_ReportsUnreadableVisibleBoundary()
        {
            object root = new List<object> { new UnreadableVisibleNode() };
            AreaUiNodeTraversal.ResolveKnownVisibleRectangleFromNodePath(root, out bool missing, 0).Should().BeNull();
            missing.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TryResolveChildNodes_DistinguishesEmptyFromIncompleteCollection()
        {
            var root = new FakeNode();
            AreaUiNodeTraversal.TryResolveChildNodes(root, out List<object?> empty).Should().BeTrue();
            empty.Should().BeEmpty();
            root.Children.Add(new FakeNode());
            root.Children.Add(null!);
            AreaUiNodeTraversal.TryResolveChildNodes(root, out List<object?> partial).Should().BeFalse();
            partial.Should().ContainSingle();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void KnownVisibleRectangle_DistinguishesHiddenFromUnavailable()
        {
            var root = new FakeNode();
            var leaf = new FakeNode { ClientRect = new RectangleF(10, 20, 40, 50) };
            root.Children.Add(leaf);

            AreaUiNodeTraversal.ResolveKnownVisibleRectangleFromNodePath(root, 0).Should().Be(leaf.ClientRect);
            leaf.IsVisible = false;
            AreaUiNodeTraversal.ResolveKnownVisibleRectangleFromNodePath(root, 0).Should().Be(RectangleF.Empty);
            leaf.IsValid = false;
            AreaUiNodeTraversal.ResolveKnownVisibleRectangleFromNodePath(root, 0).Should().BeNull();
            AreaUiNodeTraversal.ResolveKnownVisibleRectangleFromNodePath(root, out bool missing, 1).Should().Be(RectangleF.Empty);
            missing.Should().BeFalse();
            object unreadableRoot = new List<object?> { null };
            AreaUiNodeTraversal.ResolveKnownVisibleRectangleFromNodePath(unreadableRoot, out missing, 0).Should().BeNull();
            missing.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void DeliriumBarPath_TracksVisibleHiddenAndUnreadableNode()
        {
            var root = new FakeNode();
            root.Children.Add(new FakeNode());
            var branch = new FakeNode();
            root.Children.Add(branch);
            for (int i = 0; i < 10; i++) branch.Children.Add(new FakeNode());
            var bar = new FakeNode { ClientRect = new RectangleF(110, 22, 20, 10) };
            var container = new FakeNode { ClientRect = new RectangleF(80, 10, 300, 50) };
            var inner = new FakeNode { ClientRect = new RectangleF(100, 20, 250, 30) };
            inner.Children.Add(bar);
            container.Children.Add(inner);
            branch.Children.Add(container);

            AreaBlockedRectangleResolver.ResolveKnownPoE2RectangleFromRoot(root, AreaBlockedRectangleKind.DeliriumBar, out bool missing).Should().Be(inner.ClientRect);
            missing.Should().BeFalse();
            AreaBlockedRectangleResolver.ResolveBlockedRectangleFromRoot(root, AreaBlockedRectangleKind.DeliriumBar, true).Should().Be(inner.ClientRect);
            AreaBlockedRectangleResolver.ResolveBlockedRectangleFromRoot(root, AreaBlockedRectangleKind.DeliriumBar, false).Should().Be(RectangleF.Empty);
            inner.IsVisible = false;
            AreaBlockedRectangleResolver.ResolveKnownPoE2RectangleFromRoot(root, AreaBlockedRectangleKind.DeliriumBar, out missing).Should().Be(inner.ClientRect);
            inner.IsVisible = true;
            bar.IsVisible = false;
            container.IsVisible.Should().BeTrue("the container can remain visible when the bar is hidden");
            AreaBlockedRectangleResolver.ResolveKnownPoE2RectangleFromRoot(root, AreaBlockedRectangleKind.DeliriumBar, out missing).Should().Be(RectangleF.Empty);
            missing.Should().BeFalse();
            bar.IsValid = false;
            AreaBlockedRectangleResolver.ResolveKnownPoE2RectangleFromRoot(root, AreaBlockedRectangleKind.DeliriumBar, out missing).Should().BeNull();
            missing.Should().BeTrue();
            bar.IsValid = true;
            bar.IsVisible = true;
            inner.ClientRect = RectangleF.Empty;
            AreaBlockedRectangleResolver.ResolveKnownPoE2RectangleFromRoot(root, AreaBlockedRectangleKind.DeliriumBar, out missing).Should().BeNull();
            missing.Should().BeTrue();
            inner.ClientRect = new RectangleF(100, 20, 250, 30);
            inner.IsValid = false;
            AreaBlockedRectangleResolver.ResolveKnownPoE2RectangleFromRoot(root, AreaBlockedRectangleKind.DeliriumBar, out missing).Should().BeNull();
            missing.Should().BeTrue();
        }

        [TestMethod]
        public void TryResolveRectangleFromNodePath_ReturnsFalse_WhenPathOrRectangleIsInvalid()
        {
            var root = new FakeNode();
            root.Children.Add(new FakeNode { ClientRect = new RectangleF(0, 0, 1, 10) });

            AreaUiNodeTraversal.TryResolveRectangleFromNodePath(root, requireVisibleElement: false, childPath: [1], out RectangleF missingRect).Should().BeFalse();
            missingRect.Should().Be(RectangleF.Empty);

            AreaUiNodeTraversal.TryResolveRectangleFromNodePath(root, requireVisibleElement: false, childPath: [0], out RectangleF tinyRect).Should().BeFalse();
            tinyRect.Should().Be(RectangleF.Empty);
        }

        [TestMethod]
        public void TryResolveRectangleFromNodePath_ReturnsRectangle_ForVisibleAndNonVisiblePaths()
        {
            var rect = new RectangleF(10, 20, 40, 50);
            var root = new FakeNode();
            var branch = new FakeNode();
            var leaf = new FakeNode { ClientRect = rect, IsValid = true, IsVisible = true };
            branch.Children.Add(leaf);
            root.Children.Add(branch);

            AreaUiNodeTraversal.TryResolveRectangleFromNodePath(root, requireVisibleElement: false, childPath: [0, 0], out RectangleF resolved).Should().BeTrue();
            resolved.Should().Be(rect);

            AreaUiNodeTraversal.TryResolveRectangleFromNodePath(root, requireVisibleElement: true, childPath: [0, 0], out RectangleF visibleResolved).Should().BeTrue();
            visibleResolved.Should().Be(rect);
        }

        [TestMethod]
        public void TryResolveRectangleFromNodePath_RequiresValidVisibleNode_WhenRequested()
        {
            var root = new FakeNode
            {
                Children =
                {
                    new FakeNode
                    {
                        Children =
                        {
                            new FakeNode { ClientRect = new RectangleF(1, 2, 10, 10), IsValid = true, IsVisible = false }
                        }
                    }
                }
            };

            AreaUiNodeTraversal.TryResolveRectangleFromNodePath(root, requireVisibleElement: true, childPath: [0, 0], out RectangleF rect).Should().BeFalse();
            rect.Should().Be(RectangleF.Empty);
        }

        [TestMethod]
        public void ResolveChildNodes_StopsAtFirstMissingChild()
        {
            var root = new FakeNode();
            root.Children.Add(new FakeNode());
            root.Children.Add(new FakeNode());

            List<object?> children = AreaUiNodeTraversal.ResolveChildNodes(root);

            children.Should().HaveCount(2);
        }

        [TestMethod]
        public void TryGetChildNode_And_TryGetClientRect_UseObjectFallbackMembers()
        {
            var child = new FakeNode { ClientRect = new RectangleF(3, 4, 5, 6) };
            var root = new FakeNode();
            root.Children.Add(child);

            AreaUiNodeTraversal.TryGetChildNode(root, 0, out object? resolvedChild).Should().BeTrue();
            resolvedChild.Should().BeSameAs(child);

            AreaUiNodeTraversal.TryGetClientRect(child, out RectangleF rect).Should().BeTrue();
            rect.Should().Be(child.ClientRect);
        }

        [TestMethod]
        public void TryReadVisibility_UsesObjectFallbackMembers()
        {
            AreaUiNodeTraversal.TryReadVisibility(new FakeNode { IsValid = true, IsVisible = false }, out bool isValid, out bool isVisible).Should().BeTrue();

            isValid.Should().BeTrue();
            isVisible.Should().BeFalse();
        }

        public sealed class FakeNode
        {
            public List<FakeNode> Children { get; } = [];

            public RectangleF ClientRect { get; set; }

            public bool IsValid { get; set; } = true;

            public bool IsVisible { get; set; } = true;
        }
    }
}
