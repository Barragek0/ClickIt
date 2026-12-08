namespace ClickIt.Tests.Shared.Math
{
    [TestClass]
    public class GeometryHelpersTests
    {
        [TestMethod]
        public void RectanglesOverlapExclusive_ReturnsTrue_ForIntersectingRects()
        {
            var a = new RectangleF(0, 0, 10, 10);
            var b = new RectangleF(5, 5, 20, 20);

            GeometryHelpers.RectanglesOverlapExclusive(a, b).Should().BeTrue();
        }

        [TestMethod]
        public void RectanglesOverlapExclusive_ReturnsFalse_ForAdjacentNonOverlappingRects()
        {
            var a = new RectangleF(0, 0, 10, 10);
            var b = new RectangleF(10, 0, 20, 10);

            GeometryHelpers.RectanglesOverlapExclusive(a, b).Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow(-5f, -3f, true)]
        [DataRow(0f, -3f, false)]
        [DataRow(-5f, 0f, false)]
        [DataRow(0f, 0f, false)]
        public void RectanglesOverlapExclusive_NegativeOriginAndTouchingEdges_AreSymmetric(float x, float y, bool expected)
        {
            var a = new RectangleF(-10, -10, 10, 10);
            var b = new RectangleF(x, y, 7, 7);

            GeometryHelpers.RectanglesOverlapExclusive(a, b).Should().Be(expected);
            GeometryHelpers.RectanglesOverlapExclusive(b, a).Should().Be(expected);
        }
    }
}
