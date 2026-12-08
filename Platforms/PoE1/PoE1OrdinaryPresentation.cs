using System.Numerics;
using ClickIt.Platforms.Contracts;
using HostColor = SharpDX.Color;
using HostGraphics = ExileCore.Graphics;

namespace ClickIt.Platforms.PoE1
{
    internal sealed class PoE1OrdinaryPresentation(HostGraphics graphics) : IOrdinaryPresentation
    {
        internal static PresentationCapabilities Capabilities => new(true);

        internal static HostColor ToHostColor(PresentationColor color) => new(color.R, color.G, color.B, color.A);

        public Vector2 MeasureText(string text) => graphics.MeasureText(text);

        public Vector2 DrawText(string text, Vector2 position, PresentationColor color) =>
            graphics.DrawText(text, position, ToHostColor(color));

        public void DrawLine(Vector2 start, Vector2 end, float width, PresentationColor color) =>
            graphics.DrawLine(start, end, width, ToHostColor(color));

        public void FillRectangle(PresentationRectangle rectangle, PresentationColor color)
        {
            if (!rectangle.IsEmpty)
                graphics.DrawBox(rectangle.Minimum, rectangle.Maximum, ToHostColor(color));
        }

        public void DrawFrame(PresentationRectangle rectangle, PresentationColor color, int thickness)
        {
            if (!rectangle.IsEmpty)
                graphics.DrawFrame(rectangle.Minimum, rectangle.Maximum, ToHostColor(color), thickness);
        }

        public IDisposable SetTextScale(float scale)
        {
            if (!float.IsFinite(scale) || scale <= 0)
                throw new ArgumentOutOfRangeException(nameof(scale));

            return new PresentationScope(graphics.SetTextScale(scale));
        }
    }
}
