using PresentationVector2 = System.Numerics.Vector2;
using PresentationVector4 = System.Numerics.Vector4;

namespace ClickIt.Platforms.Contracts
{
    internal readonly record struct PresentationColor(byte R, byte G, byte B, byte A)
    {
        public PresentationVector4 ToVector4() => new(R / 255f, G / 255f, B / 255f, A / 255f);
    }

    /// <summary>Finite screen-space origin and non-negative extents, not corner coordinates.</summary>
    internal readonly record struct PresentationRectangle
    {
        public PresentationRectangle(float x, float y, float width, float height)
        {
            if (!float.IsFinite(x))
                throw new ArgumentOutOfRangeException(nameof(x), "Origin must be finite.");
            if (!float.IsFinite(y))
                throw new ArgumentOutOfRangeException(nameof(y), "Origin must be finite.");
            if (!float.IsFinite(width) || width < 0 || !float.IsFinite(x + width))
                throw new ArgumentOutOfRangeException(nameof(width));
            if (!float.IsFinite(height) || height < 0 || !float.IsFinite(y + height))
                throw new ArgumentOutOfRangeException(nameof(height));

            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public float X { get; }
        public float Y { get; }
        public float Width { get; }
        public float Height { get; }
        public PresentationVector2 Minimum => new(X, Y);
        public PresentationVector2 Maximum => new(X + Width, Y + Height);
        public bool IsEmpty => Width == 0 || Height == 0 || Maximum.X == X || Maximum.Y == Y;
    }

    /// <summary>
    /// Ordinary screen-space drawing in an existing host render callback. The host owns
    /// the renderer; the caller owns each temporary text-scale scope and releases it
    /// on the same callback, in reverse order of acquisition.
    /// </summary>
    internal interface IOrdinaryPresentation
    {
        PresentationVector2 MeasureText(string text);
        PresentationVector2 DrawText(string text, PresentationVector2 position, PresentationColor color);
        void DrawLine(PresentationVector2 start, PresentationVector2 end, float width, PresentationColor color);
        void FillRectangle(PresentationRectangle rectangle, PresentationColor color);
        void DrawFrame(PresentationRectangle rectangle, PresentationColor color, int thickness);
        IDisposable SetTextScale(float scale);
    }

    // Owns exactly one acquired temporary scope, never host Graphics or shared resources.
    internal sealed class PresentationScope(IDisposable resource) : IDisposable
    {
        private IDisposable? _resource = resource ?? throw new ArgumentNullException(nameof(resource));

        public void Dispose() => Interlocked.Exchange(ref _resource, null)?.Dispose();
    }

    // These are capability decisions, not host configuration writes.
    internal readonly record struct PresentationCapabilities(bool LegacyHostPerformanceRecommendations);
}
