namespace ClickIt.Tests.Features.Click.Interaction
{
    [TestClass]
    public class LabelClickPointResolverTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void Expedition_UsesVisibleActionChildRatherThanParentBounds()
        {
            if (!HostGame.IsPoE2)
                return;
            var action = new ExpeditionElementProbe { Rect = new RectangleF(100, 120, 40, 20) };
            var section = new ExpeditionElementProbe { Children = [action] };
            var root = new ExpeditionElementProbe { Rect = new RectangleF(0, 0, 300, 300), Children = [null, null, section] };
            var label = new LabelProbe { Label = root, ItemOnGround = EntityProbeFactory.Create(path: "Metadata/Terrain/Expedition2/Expedition2Encounter") };
            var resolver = new LabelClickPointResolver(new ClickItSettings());
            resolver.TryCalculateClickPosition(label, Vector2.Zero, [label], _ => true, out Vector2 point).Should().BeTrue();
            LabelClickPointSearch.IsPointInsideRect(point, action.Rect).Should().BeTrue();
            action.IsVisible = false;
            resolver.TryCalculateClickPosition(label, Vector2.Zero, [label], _ => true, out _).Should().BeFalse();
            root.Children = [];
            resolver.TryCalculateClickPosition(label, Vector2.Zero, [label], _ => true, out _).Should().BeFalse();
        }

        public sealed class ExpeditionElementProbe : Element
        {
            public new bool IsVisible { get; set; } = true;
            public new bool IsValid { get; set; } = true;
            public RectangleF Rect { get; set; } = new(0, 0, 40, 20);
            public new object?[] Children { get; set; } = [];
            public new object? GetChildAtIndex(int index) => index >= 0 && index < Children.Length ? Children[index] : null;
            public override RectangleF GetClientRect() => Rect;
        }

        [TestMethod]
        [TestCategory("Regression")]
        [DataRow(true)]
        [DataRow(false)]
        public void RuntimeOverlap_RechecksBlockersWhenTheSameLabelListIsReused(bool hideBlocker)
        {
            var resolver = new LabelClickPointResolver(new ClickItSettings());
            var target = new LabelProbe { Label = new OverlapFrameProbe() };
            var blockerFrame = new OverlapFrameProbe();
            var blocker = new LabelProbe { Label = blockerFrame };
            LabelOnGround[] labels = [target, blocker];

            resolver.IsLabelFullyOverlapped(target, labels, captureDetails: true, out string? details).Should().BeTrue();
            details.Should().Contain("target[").And.Contain("blockers=1").And.Contain("source=live");
            resolver.TryCalculateClickPosition(target, Vector2.Zero, labels, null, out _).Should().BeFalse();

            if (hideBlocker)
                blockerFrame.IsVisible = false;
            else
                blockerFrame.Rect = new RectangleF(200, 200, 80, 20);

            resolver.IsLabelFullyOverlapped(target, labels, captureDetails: true, out details).Should().BeFalse();
            details.Should().BeNull();
            resolver.TryCalculateClickPosition(target, Vector2.Zero, labels, null, out _).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void RuntimeOverlap_IgnoresTwoWrappersForTheSameFrame()
        {
            var resolver = new LabelClickPointResolver(new ClickItSettings());
            var frame = new OverlapFrameProbe();
            var target = new LabelProbe { Label = frame };
            var alias = new LabelProbe { Label = frame };

            resolver.IsLabelFullyOverlapped(target, [target, alias]).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void RuntimeOverlap_LargeBlockerRemainsEffectiveAndRechecksVisibility()
        {
            var resolver = new LabelClickPointResolver(new ClickItSettings());
            var target = new LabelProbe { Label = new OverlapFrameProbe { Rect = new RectangleF(100, 100, 80, 20) } };
            var largeFrame = new OverlapFrameProbe { Rect = new RectangleF(-10000, -10000, 20000, 20000) };
            var blocker = new LabelProbe { Label = largeFrame, ItemOnGround = EntityProbeFactory.Create(path: "Metadata/MiscellaneousObjects/Expedition2/Expedition2Encounter") };
            LabelOnGround[] labels = [target, blocker];

            resolver.IsLabelFullyOverlapped(target, labels).Should().BeTrue();
            largeFrame.IsVisible = false;
            resolver.IsLabelFullyOverlapped(target, labels).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void RuntimeOverlap_LargeTargetStillChecksNormalBlockers()
        {
            var resolver = new LabelClickPointResolver(new ClickItSettings());
            var target = new LabelProbe { Label = new OverlapFrameProbe { Rect = new RectangleF(-10000, -10000, 20000, 20000) } };
            var blocker = new LabelProbe { Label = new OverlapFrameProbe { Rect = new RectangleF(-10000, -10000, 20000, 20000) } };

            resolver.IsLabelFullyOverlapped(target, [target, blocker]).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void RuntimeOverlap_IgnoresCompletedUltimatumRootWhilePreservingActiveOverlay()
        {
            var resolver = new LabelClickPointResolver(new ClickItSettings());
            var loot = new LabelProbe { Label = new OverlapFrameProbe { Rect = new RectangleF(854.7f, 415.25f, 210.6f, 38.48f) } };
            var overlay = new OverlapFrameProbe();
            var root = new OverlapFrameProbe { Rect = new RectangleF(792.6f, 48.22f, 334.8f, 436.73f), FirstChild = overlay };
            var challenge = new LabelProbe
            {
                Label = root,
                ItemOnGround = EntityProbeFactory.Create(path: HostGame.IsPoE2 ? "Metadata/Terrain/Objects/UltimatumSelector" : "Metadata/Terrain/Leagues/Ultimatum/Objects/UltimatumChallengeInteractable")
            };
            LabelOnGround[] labels = [loot, challenge];

            resolver.IsLabelFullyOverlapped(loot, labels).Should().BeTrue();
            resolver.TryCalculateClickPosition(loot, Vector2.Zero, labels, null, out _).Should().BeFalse();

            overlay.IsVisible = false;

            root.IsVisible.Should().BeTrue();
            resolver.IsLabelFullyOverlapped(loot, labels).Should().BeFalse();
            resolver.TryCalculateClickPosition(loot, Vector2.Zero, labels, null, out _).Should().BeTrue();
        }

        public sealed class OverlapFrameProbe : Element
        {
            public new bool IsVisible { get; set; } = true;
            public new bool IsValid => true;
            public RectangleF Rect { get; set; } = new(10, 20, 80, 20);
            public Element? FirstChild { get; set; }
            public new Element? GetChildAtIndex(int index) => index == 0 ? FirstChild : null;
            public override RectangleF GetClientRect() => Rect;
        }

        [TestMethod]
        public void IsLabelFullyOverlapped_ValueOverload_ReturnsFalse_WhenNoPotentialBlockersExist()
        {
            var resolver = new LabelClickPointResolver(new ClickItSettings());
            RectangleF rect = new(10, 20, 80, 20);

            bool overlapped = resolver.IsLabelFullyOverlapped(rect, EntityType.WorldItem, "Metadata/TestLabel", "Test Label", []);

            overlapped.Should().BeFalse();
        }

        [TestMethod]
        public void IsLabelFullyOverlapped_ValueOverload_ReturnsFalse_WhenAnyProbePointStaysVisible()
        {
            var resolver = new LabelClickPointResolver(new ClickItSettings());
            RectangleF rect = new(10, 20, 80, 20);
            RectangleF blocker = new(45, 25, 10, 10);

            bool overlapped = resolver.IsLabelFullyOverlapped(rect, EntityType.WorldItem, "Metadata/TestLabel", "Test Label", [blocker]);

            overlapped.Should().BeFalse();
        }

        [TestMethod]
        public void IsLabelFullyOverlapped_ValueOverload_ReturnsTrue_WhenBlockingAreasCoverEntireTarget()
        {
            var resolver = new LabelClickPointResolver(new ClickItSettings());
            RectangleF rect = new(10, 20, 80, 20);
            RectangleF blocker = new(10, 20, 80, 20);

            bool overlapped = resolver.IsLabelFullyOverlapped(rect, EntityType.WorldItem, "Metadata/TestLabel", "Test Label", [blocker]);

            overlapped.Should().BeTrue();
        }

        [TestMethod]
        public void CalculateClickPosition_ValueOverload_ReturnsPointInsideLabelRectOffsetByWindowTopLeft()
        {
            var resolver = new LabelClickPointResolver(new ClickItSettings());
            RectangleF rect = new(10, 20, 80, 20);
            Vector2 windowTopLeft = new(100, 200);

            bool resolved = resolver.TryCalculateClickPosition(rect, EntityType.WorldItem, "Metadata/TestLabel", "Test Label", windowTopLeft, [], isClickableArea: null, out Vector2 clickPosition, avoidOverlapsEnabled: false);

            resolved.Should().BeTrue();
            clickPosition.X.Should().BeGreaterThanOrEqualTo(rect.Left + windowTopLeft.X);
            clickPosition.X.Should().BeLessThanOrEqualTo(rect.Right + windowTopLeft.X);
            clickPosition.Y.Should().BeGreaterThanOrEqualTo(rect.Top + windowTopLeft.Y);
            clickPosition.Y.Should().BeLessThanOrEqualTo(rect.Bottom + windowTopLeft.Y);
        }

        [TestMethod]
        public void CalculateClickPosition_ValueOverload_UsesOverlapResolution_WhenBlockingAreasExist()
        {
            var resolver = new LabelClickPointResolver(new ClickItSettings());
            RectangleF rect = new(10, 20, 80, 20);
            RectangleF blocker = new(40, 20, 40, 20);

            bool resolved = resolver.TryCalculateClickPosition(rect, EntityType.WorldItem, "Metadata/TestLabel", "Test Label", windowTopLeft: Vector2.Zero, [blocker], isClickableArea: null, out Vector2 clickPosition);

            resolved.Should().BeTrue();
            clickPosition.X.Should().NotBeInRange(40f, 80f);
            clickPosition.Y.Should().BeGreaterThanOrEqualTo(rect.Top);
            clickPosition.Y.Should().BeLessThanOrEqualTo(rect.Bottom);
        }

        [TestMethod]
        public void TryCalculateClickPosition_ValueOverload_ReturnsFalse_WhenNoClickablePointExists()
        {
            var resolver = new LabelClickPointResolver(new ClickItSettings());
            RectangleF rect = new(10, 20, 80, 20);

            bool ok = resolver.TryCalculateClickPosition(
                rect,
                EntityType.WorldItem,
                "Metadata/TestLabel",
                "Test Label",
                windowTopLeft: new Vector2(100, 200),
                blockedAreas: [],
                isClickableArea: static _ => false,
                out Vector2 clickPosition,
                avoidOverlapsEnabled: false);

            ok.Should().BeFalse();
            clickPosition.Should().Be(Vector2.Zero);
        }

        [TestMethod]
        public void TryCalculateClickPosition_ValueOverload_ReturnsPointInsideLabelRectOffsetByWindowTopLeft_WhenClickablePointExists()
        {
            var resolver = new LabelClickPointResolver(new ClickItSettings());
            RectangleF rect = new(10, 20, 80, 20);
            Vector2 windowTopLeft = new(100, 200);

            bool ok = resolver.TryCalculateClickPosition(
                rect,
                EntityType.WorldItem,
                "Metadata/TestLabel",
                "Test Label",
                windowTopLeft,
                blockedAreas: [],
                isClickableArea: static point => point.X <= 60f,
                out Vector2 clickPosition,
                avoidOverlapsEnabled: false);

            ok.Should().BeTrue();
            clickPosition.X.Should().BeGreaterThanOrEqualTo(rect.Left + windowTopLeft.X);
            clickPosition.X.Should().BeLessThanOrEqualTo(rect.Right + windowTopLeft.X);
            clickPosition.Y.Should().BeGreaterThanOrEqualTo(rect.Top + windowTopLeft.Y);
            clickPosition.Y.Should().BeLessThanOrEqualTo(rect.Bottom + windowTopLeft.Y);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TryCalculateClickPosition_FallsBackWhenJitteredPointIsNotClickable()
        {
            var resolver = new LabelClickPointResolver(new ClickItSettings());
            RectangleF rect = new(10, 20, 80, 20);
            int checks = 0;
            Vector2 approved = default;
            bool IsClickable(Vector2 point)
            {
                if (++checks != 1)
                    return false;
                approved = point;
                return true;
            }

            bool success = resolver.TryCalculateClickPosition(
                rect, EntityType.WorldItem, "Metadata/TestLabel", "Test Label", Vector2.Zero,
                [], IsClickable, out Vector2 result, avoidOverlapsEnabled: false);

            success.Should().BeTrue();
            checks.Should().Be(2);
            result.Should().Be(approved);
        }

        [TestMethod]
        public void TryCalculateClickPosition_ValueOverload_UsesOverlapResolution_WhenBlockingAreasExist()
        {
            var resolver = new LabelClickPointResolver(new ClickItSettings());
            RectangleF rect = new(10, 20, 80, 20);
            Vector2 windowTopLeft = new(100, 200);
            RectangleF blocker = new(40, 20, 40, 20);

            bool ok = resolver.TryCalculateClickPosition(
                rect,
                EntityType.WorldItem,
                "Metadata/TestLabel",
                "Test Label",
                windowTopLeft,
                blockedAreas: [blocker],
                isClickableArea: static _ => true,
                out Vector2 clickPosition);

            ok.Should().BeTrue();
            clickPosition.X.Should().NotBeInRange(140f, 180f);
            clickPosition.Y.Should().BeGreaterThanOrEqualTo(rect.Top + windowTopLeft.Y);
            clickPosition.Y.Should().BeLessThanOrEqualTo(rect.Bottom + windowTopLeft.Y);
        }
    }
}
