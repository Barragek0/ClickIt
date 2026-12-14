namespace ClickIt.Core.Runtime
{
    // Measures only iterator execution, preserving every scheduler yield and excluding suspended time.
    internal sealed class CoroutineStepTimer
    {
        private long _elapsedTicks;
        private long _sleepTicks;

        internal CoroutineStepTimer()
            => _sleepTicks = ClickPipelineTiming.CurrentSleepTicks;

        internal double ElapsedMs => _elapsedTicks * 1000.0 / Stopwatch.Frequency;
        internal double SleepMs => _sleepTicks / (double)TimeSpan.TicksPerMillisecond;

        internal IEnumerator Measure(IEnumerator iterator)
        {
            try
            {
                while (true)
                {
                    bool hasNext;
                    object? current = null;
                    long start = Stopwatch.GetTimestamp();
                    long previousSleepTicks = ClickPipelineTiming.CurrentSleepTicks;
                    try
                    {
                        ClickPipelineTiming.CurrentSleepTicks = _sleepTicks;
                        using (new DlrReadScope(ProcessingSection.Click))
                        {
                            hasNext = iterator.MoveNext();
                            if (hasNext)
                                current = iterator.Current;
                        }
                    }
                    finally
                    {
                        _sleepTicks = ClickPipelineTiming.CurrentSleepTicks;
                        ClickPipelineTiming.CurrentSleepTicks = previousSleepTicks;
                        _elapsedTicks += Stopwatch.GetTimestamp() - start;
                    }

                    if (!hasNext)
                        yield break;
                    yield return current is IEnumerator nested ? Measure(nested) : current;
                }
            }
            finally
            {
                (iterator as IDisposable)?.Dispose();
            }
        }
    }
}
