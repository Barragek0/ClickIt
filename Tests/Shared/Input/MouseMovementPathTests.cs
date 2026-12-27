namespace ClickIt.Tests.Shared.Input
{
    [TestClass]
    public class MouseMovementPathTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void Movement_EasesIntoAnExactDestinationAlongACurvedPath()
        {
            var window = new RectangleF(0, 0, 800, 600);
            var start = new Vector2(20, 30);
            var target = new Vector2(620, 30);
            var path = MouseMovementPath.Create(start, target, window, pointerSpeed: 10, bend: 1f);

            path.PositionAt(0).Should().Be(start);
            path.PositionAt(path.DurationMs).Should().Be(target);
            Vector2 early = path.PositionAt(path.DurationMs * 0.1);
            Vector2 middle = path.PositionAt(path.DurationMs * 0.5);
            Vector2 late = path.PositionAt(path.DurationMs * 0.9);
            early.X.Should().BeLessThan(start.X + 60);
            middle.Y.Should().BeGreaterThan(start.Y);
            late.X.Should().BeGreaterThan(target.X - 60);
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void Movement_StaysInTheWindowAndUsesPointerSpeedToSetDuration()
        {
            var window = new RectangleF(-800, -600, 800, 600);
            var start = new Vector2(-760, -1);
            var target = new Vector2(-40, -1);
            var slow = MouseMovementPath.Create(start, target, window, pointerSpeed: 1, bend: 1f);
            var fast = MouseMovementPath.Create(start, target, window, pointerSpeed: 20, bend: 1f);

            slow.DurationMs.Should().BeGreaterThan(fast.DurationMs);
            for (int i = 0; i <= fast.DurationMs; i++)
            {
                Vector2 point = fast.PositionAt(i);
                window.Contains(point.X, point.Y).Should().BeTrue();
            }
            MouseMovementPath.Create(start, start, window, pointerSpeed: 10, bend: 1f).DurationMs.Should().Be(0);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void Movement_SpeedMultiplierPreservesDefaultAndHalvesDurationAtTwo()
        {
            var window = new RectangleF(0, 0, 4000, 2000);
            var start = new Vector2(10, 10);

            var normal = MouseMovementPath.Create(start, new Vector2(110, 10), window, 10, 0);
            var fast = MouseMovementPath.Create(start, new Vector2(110, 10), window, 10, 0, 200);
            normal.DurationMs.Should().Be(60);
            fast.DurationMs.Should().Be(30);
            MouseMovementPath.Create(start, new Vector2(110, 10), window, 10, 0, 150).DurationMs.Should().Be(40);
            MouseMovementPath.Create(start, new Vector2(3990, 10), window, 10, 0, 200).DurationMs.Should().Be(110);
            MouseMovementPath.Create(start, new Vector2(110, 10), window, 10, 0, 50).DurationMs.Should().Be(120);
            MouseMovementPath.Create(start, new Vector2(110, 10), window, 10, 0, 0).DurationMs.Should().Be(120);
            MouseMovementPath.Create(start, new Vector2(110, 10), window, 10, 0, 300).DurationMs.Should().Be(30);
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void Movement_TwoTimesSpeedNeverRoundsBelowHalfTheDefaultDuration()
        {
            var window = new RectangleF(0, 0, 4000, 2000);
            var start = new Vector2(10, 10);
            for (int distance = 4; distance < 1500; distance++)
            {
                var target = start + new Vector2(distance, 0);
                int normal = MouseMovementPath.Create(start, target, window, 10, 0).DurationMs;
                int fast = MouseMovementPath.Create(start, target, window, 10, 0, 200).DurationMs;
                (fast * 2).Should().BeGreaterThanOrEqualTo(normal);
            }
        }
    }
}
