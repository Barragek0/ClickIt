using System.Numerics;
using ClickIt.Platforms.Contracts;
using HostColor = System.Drawing.Color;
using HostGraphics = ExileCore2.Graphics;

namespace ClickIt.Platforms.PoE2
{
    internal sealed class PoE2OrdinaryPresentation(HostGraphics graphics) : IOrdinaryPresentation
    {
        internal static PresentationCapabilities Capabilities => new(false);

        internal static HostColor ToHostColor(PresentationColor color) => HostColor.FromArgb(color.A, color.R, color.G, color.B);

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
