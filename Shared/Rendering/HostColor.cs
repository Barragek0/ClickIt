namespace ClickIt.Shared.Rendering
{
    internal static class HostColor
    {
        // ClickIt's declarations use RGBA; System.Drawing constructs ARGB.
        internal static Color Rgba(int red, int green, int blue, int alpha = 255)
        {
#if CLICKIT_POE2
            return Color.FromArgb(alpha, red, green, blue);
#else
            return new Color(red, green, blue, alpha);
#endif
        }
    }
}
