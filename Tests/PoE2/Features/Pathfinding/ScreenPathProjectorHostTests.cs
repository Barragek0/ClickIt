namespace ClickIt.Tests.Features.Pathfinding
{
    [TestClass]
    public class ScreenPathProjectorHostTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void CameraProjection_PreservesBothGridAxesThroughATurn()
        {
            var camera = new CameraProbe();
            var start = new PathfindingService.GridPoint(4, 7);
            PathfindingService.GridPoint[] path = [start, new(5, 7), new(5, 8)];
            var world = new System.Numerics.Vector3(100f, 200f, 5f);

            List<Vector2> projected = ScreenPathProjector.BuildCameraProjectedPath(camera, path, start, world);

            projected.Should().HaveCount(3);
            projected[0].X.Should().BeApproximately(800f, 0.01f);
            projected[0].Y.Should().BeApproximately(600f, 0.01f);
            float step = 1f / PoeMapExtension.WorldToGridConversion;
            projected[1].X.Should().BeApproximately(800f + (2f * step), 0.01f);
            projected[1].Y.Should().BeApproximately(600f - (4f * step), 0.01f);
            projected[2].X.Should().BeApproximately(800f + (5f * step), 0.01f);
            projected[2].Y.Should().BeApproximately(600f + step, 0.01f);
            camera.Calls.Should().Be(3, "projection work should not grow with the path length");
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void CameraProjection_RejectsUnavailableOrInvalidProjection()
        {
            PathfindingService.GridPoint[] path = [new(0, 0), new(1, 1)];
            ScreenPathProjector.BuildCameraProjectedPath(null, path, path[0], System.Numerics.Vector3.Zero).Should().BeEmpty();
            ScreenPathProjector.BuildCameraProjectedPath(new CameraProbe(), path, path[0],
                new System.Numerics.Vector3(float.NaN, 0f, 0f)).Should().BeEmpty();
            ScreenPathProjector.BuildCameraProjectedPath(new InvalidCameraProbe(), path, path[0],
                System.Numerics.Vector3.Zero).Should().BeEmpty();
        }

        public sealed class CameraProbe
        {
            public int Calls { get; private set; }

            public System.Numerics.Vector2 WorldToScreen(System.Numerics.Vector3 point)
            {
                Calls++;
                return new((2f * point.X) + (3f * point.Y), (-4f * point.X) + (5f * point.Y));
            }
        }

        public sealed class InvalidCameraProbe
        {
            public System.Numerics.Vector2 WorldToScreen(System.Numerics.Vector3 point)
                => new(float.NaN, 0f);
        }
    }
}
