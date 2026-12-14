namespace ClickIt.Features.Observability.Performance;

// Rolling allocation samples share the same retained window for averages and maxima.
internal sealed class AllocationSampleWindow
{
    private const long ExpiryMs = 10_000;
    private const int MaxWindow = 10_000;
    private const double PeakWindowMs = 200;

    private readonly Queue<(double TimestampMs, long Bytes)> _samples = new();
    private double[] _tsScratch = new double[64];
    private long[] _bytesScratch = new long[64];
    private readonly Func<double> _now;
    private long _last;

    internal AllocationSampleWindow(Func<long>? nowProvider = null)
    {
        _now = nowProvider != null ? () => nowProvider() : static () => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;
    }

    internal void Record(long bytes)
    {
        if (bytes < 0)
            bytes = 0;
        double now = _now();
        Expire(now);
        _last = bytes;
        _samples.Enqueue((now, bytes));
        if (_samples.Count > MaxWindow)
            _samples.Dequeue();
    }

    internal AllocationSampleStats Stats
    {
        get
        {
            double now = _now();
            Expire(now);
            int count = _samples.Count;
            if (count == 0)
                return default;

            EnsureScratch(count);
            int i = 0;
            foreach ((double timestampMs, long bytes) in _samples)
            {
                _tsScratch[i] = timestampMs;
                _bytesScratch[i] = bytes;
                i++;
            }

            long sum = 0;
            long max = 0;
            for (int s = 0; s < count; s++)
            {
                if (_bytesScratch[s] > max)
                    max = _bytesScratch[s];
                sum += _bytesScratch[s];
            }

            double avgBytes = sum / (double)count;
            double avgPeriodMs = count > 1 ? (_tsScratch[count - 1] - _tsScratch[0]) / (count - 1) : 0;
            double observationMs = count > 1 ? now - _tsScratch[0] : 0;
            double allocPerSecond = observationMs > 0 ? (sum - _bytesScratch[0]) * 1000.0 / observationMs : 0;
            double maxAllocPerSecond = ComputeMaxSampleRate(count);
            return new AllocationSampleStats(_last, allocPerSecond, avgBytes, max, count, avgPeriodMs, maxAllocPerSecond,
                count > 1 && _tsScratch[count - 1] - _tsScratch[0] >= PeakWindowMs);
        }
    }

    private void EnsureScratch(int count)
    {
        if (_tsScratch.Length >= count)
            return;
        int size = SystemMath.Max(count, _tsScratch.Length * 2);
        _tsScratch = new double[size];
        _bytesScratch = new long[size];
    }

    // Highest observed allocation over a complete 200 ms window, expressed per second.
    private double ComputeMaxSampleRate(int count)
    {
        double best = 0;
        long bytes = 0;
        int first = 0;
        for (int s = 0; s < count; s++)
        {
            bytes += _bytesScratch[s];
            while (first <= s && _tsScratch[first] <= _tsScratch[s] - PeakWindowMs)
                bytes -= _bytesScratch[first++];
            if (_tsScratch[s] - _tsScratch[0] >= PeakWindowMs)
                best = SystemMath.Max(best, bytes * 1000.0 / PeakWindowMs);
        }
        return best;
    }

    private void Expire(double now)
    {
        while (_samples.Count > 0 && now - _samples.Peek().TimestampMs > ExpiryMs)
            _samples.Dequeue();
    }
}

internal readonly record struct AllocationSampleStats(
    double LastBytesPerRun,
    double AllocPerSecond,
    double AvgBytesPerRun,
    double MaxBytesPerRun,
    long SampleCount,
    double AvgPeriodMs,
    double MaxAllocPerSecond,
    bool PeakAvailable);
