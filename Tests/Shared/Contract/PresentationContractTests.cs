using ClickIt.Platforms.Contracts;
using PresentationVector2 = System.Numerics.Vector2;

namespace ClickIt.Tests.Platforms.Contract
{
    [TestClass]
    public class PresentationContractTests
    {
        [TestMethod]
        public void Color_AsymmetricChannels_PreservesNormalizedRgba()
        {
            var color = new PresentationColor(17, 61, 139, 203);
            var vector = color.ToVector4();

            vector.X.Should().BeApproximately(17f / 255f, 0.000001f);
            vector.Y.Should().BeApproximately(61f / 255f, 0.000001f);
            vector.Z.Should().BeApproximately(139f / 255f, 0.000001f);
            vector.W.Should().BeApproximately(203f / 255f, 0.000001f);
        }

        [TestMethod]
        public void Color_ZeroAndFullChannels_AreNotPremultiplied()
        {
            var vector = new PresentationColor(255, 0, 255, 0).ToVector4();
            vector.X.Should().Be(1);
            vector.Y.Should().Be(0);
            vector.Z.Should().Be(1);
            vector.W.Should().Be(0);
        }

        [TestMethod]
        public void Rectangle_NegativeOrigin_UsesExtentsNotSecondCorner()
        {
            var rectangle = new PresentationRectangle(11, -7, 23, 9);
            rectangle.Minimum.Should().Be(new PresentationVector2(11, -7));
            rectangle.Maximum.Should().Be(new PresentationVector2(34, 2));
            rectangle.IsEmpty.Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow(0f, 9f)]
        [DataRow(23f, 0f)]
        [DataRow(0f, 0f)]
        public void Rectangle_ZeroExtent_IsEmpty(float width, float height)
        {
            new PresentationRectangle(11, -7, width, height).IsEmpty.Should().BeTrue();
            default(PresentationRectangle).IsEmpty.Should().BeTrue();
        }

        [DataTestMethod]
        [DataRow(float.NaN, 0f, 1f, 1f)]
        [DataRow(0f, float.NegativeInfinity, 1f, 1f)]
        [DataRow(0f, 0f, -1f, 1f)]
        [DataRow(0f, 0f, 1f, -1f)]
        [DataRow(0f, 0f, float.PositiveInfinity, 1f)]
        [DataRow(float.MaxValue, 0f, float.MaxValue, 1f)]
        public void Rectangle_InvalidOrOverflowingExtent_IsRejected(float x, float y, float width, float height)
        {
            Action attempt = () => _ = new PresentationRectangle(x, y, width, height);
            attempt.Should().Throw<ArgumentOutOfRangeException>();
        }

        [TestMethod]
        public void Rectangle_ExtentLostToFloatPrecision_IsEmpty()
        {
            new PresentationRectangle(float.MaxValue, 0, 1, 1).IsEmpty.Should().BeTrue();
        }

        [TestMethod]
        public void Scope_NestedUsingAndRepeatedDispose_ReleasesInReverseOrderExactlyOnce()
        {
            List<string> calls = [];
            var outer = new PresentationScope(new ProbeResource(() => calls.Add("outer")));
            using (outer)
            {
                var inner = new PresentationScope(new ProbeResource(() => calls.Add("inner")));
                using (inner)
                    calls.Should().BeEmpty();

                inner.Dispose();
                calls.Should().Equal("inner");
            }

            outer.Dispose();
            calls.Should().Equal("inner", "outer");
        }

        [TestMethod]
        public void Scope_ReleaseThrows_DoesNotRetryAndOuterStillReleases()
        {
            int calls = 0;
            bool outerReleased = false;
            var inner = new PresentationScope(new ProbeResource(() =>
            {
                calls++;
                throw new InvalidOperationException();
            }));
            Action attempt = () =>
            {
                using var outer = new PresentationScope(new ProbeResource(() => outerReleased = true));
                using (inner)
                {
                }
            };
            attempt.Should().Throw<InvalidOperationException>();
            inner.Dispose();
            calls.Should().Be(1);
            outerReleased.Should().BeTrue();
        }

        private sealed class ProbeResource(Action release) : IDisposable
        {
            public void Dispose() => release();
        }
    }
}
