namespace ClickIt.Shared.Input
{
    internal readonly record struct MouseMovementPath(
        Vector2 Start, Vector2 FirstControl, Vector2 SecondControl, Vector2 Destination, int DurationMs)
    {
        internal static MouseMovementPath Create(Vector2 start, Vector2 destination, RectangleF window, int pointerSpeed, float bend, int speedPercent = 100)
        {
            Vector2 travel = destination - start;
            float distance = travel.Length();
            if (distance < 4f)
                return new(start, start, destination, destination, 0);

            Vector2 perpendicular = new(-travel.Y / distance, travel.X / distance);
            Vector2 curve = perpendicular * (MathF.Min(distance * 0.08f, 32f) * bend);
            Vector2 minimum = new(window.Left, window.Top);
            Vector2 maximum = new(window.Right - 1f, window.Bottom - 1f);
            Vector2 first = Vector2.Clamp(start + travel / 3f + curve, minimum, maximum);
            Vector2 second = Vector2.Clamp(destination - travel / 3f + curve, minimum, maximum);
            float speedScale = MathF.Sqrt(SystemMath.Clamp(pointerSpeed, 1, 20) / 10f);
            int duration = (int)SystemMath.Clamp((15f + 45f * MathF.Log2(1f + distance / 100f)) / speedScale, 12f, 220f);
            int speed = SystemMath.Clamp(speedPercent, 50, 200);
            duration = (duration * 100 + speed - 1) / speed;
            return new(start, first, second, destination, duration);
        }

        internal Vector2 PositionAt(double elapsedMs)
        {
            if (elapsedMs >= DurationMs)
                return Destination;
            if (elapsedMs <= 0)
                return Start;

            float time = (float)(elapsedMs / DurationMs);
            // Minimum-jerk timing gives the curve a smooth start and stop.
            float progress = time * time * time * (10f + time * (-15f + 6f * time));
            Vector2 first = Vector2.Lerp(Start, FirstControl, progress);
            Vector2 middle = Vector2.Lerp(FirstControl, SecondControl, progress);
            Vector2 last = Vector2.Lerp(SecondControl, Destination, progress);
            return Vector2.Lerp(Vector2.Lerp(first, middle, progress), Vector2.Lerp(middle, last, progress), progress);
        }
    }
}
