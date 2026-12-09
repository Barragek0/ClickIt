namespace ClickIt.Features.Click.Runtime
{
    // Accumulates intentional safety sleeps so click processing time excludes deliberate waits.
    // PoE2 restores this thread-local value around each coroutine step, including after a worker change.
    internal static class ClickPipelineTiming
    {
        [ThreadStatic]
        private static long s_sleepTicks;

        // PoE2's scheduler restores this ambient value when a coroutine changes workers.
        internal static long CurrentSleepTicks
        {
            get => s_sleepTicks;
            set => s_sleepTicks = value;
        }

        internal static void Sleep(int milliseconds)
        {
            if (milliseconds <= 0)
                return;
            s_sleepTicks += milliseconds * TimeSpan.TicksPerMillisecond;
            Thread.Sleep(milliseconds);
        }

        internal static void ResetSleepTime()
            => s_sleepTicks = 0;

        // Read-only probe: the accumulated safety-sleep time WITHOUT resetting, so per-stage performance measurements can subtract the deliberate waits that happened inside them while the host's ConsumeSleepTimeMs() still accounts for the full total once per tick.
        internal static double ReadSleepTimeMs()
            => s_sleepTicks / (double)TimeSpan.TicksPerMillisecond;

        internal static double ConsumeSleepTimeMs()
        {
            double ms = s_sleepTicks / (double)TimeSpan.TicksPerMillisecond;
            s_sleepTicks = 0;
            return ms;
        }
    }
}
