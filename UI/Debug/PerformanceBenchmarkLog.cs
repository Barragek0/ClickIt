namespace ClickIt.UI.Debug;

internal sealed class PerformanceBenchmarkLog(Func<string> capture, PerformanceMonitor? monitor = null) : IDisposable
{
    private readonly Lock _gate = new();
    private System.Threading.Timer? _timer;
    private StreamWriter? _writer;
    private int _sampling;
    private long _generation;
    private string? _error;

    internal bool IsRunning { get { lock (_gate) return _timer != null; } }
    internal string? Error => Volatile.Read(ref _error);

    internal void Toggle()
    {
        lock (_gate)
        {
            if (_timer != null)
            {
                Stop();
                return;
            }

            try
            {
                string directory = Path.GetDirectoryName(typeof(PerformanceBenchmarkLog).Assembly.Location) ?? ".";
                string path = Path.Combine(directory, $"ClickIt-benchmark-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.log");
                _writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
                monitor?.StartSlowClickCapture();
                Volatile.Write(ref _error, null);
                _timer = new System.Threading.Timer(Sample, ++_generation, 1000, 1000);
            }
            catch (Exception ex)
            {
                monitor?.DrainSlowClickCapture(stop: true);
                _writer?.Dispose();
                _writer = null;
                Volatile.Write(ref _error, $"Benchmark: {ex.Message}");
            }
        }
    }

    private void Sample(object? state)
    {
        if (Interlocked.Exchange(ref _sampling, 1) != 0)
            return;
        try
        {
            string line = capture();
            lock (_gate)
                if (state is long generation && generation == _generation)
                {
                    string[] slowRuns = monitor?.DrainSlowClickCapture() ?? [];
                    _writer?.WriteLine(slowRuns.Length == 0 ? line : $"{line} | NEW SLOW RUNS: {string.Join(" || ", slowRuns)}");
                }
        }
        catch (Exception ex)
        {
            lock (_gate)
            {
                if (state is long generation && generation == _generation)
                {
                    Volatile.Write(ref _error, $"Benchmark: {ex.Message}");
                    Stop(flush: false);
                }
            }
        }
        finally
        {
            Volatile.Write(ref _sampling, 0);
        }
    }

    private void Stop(bool flush = true)
    {
        _generation++;
        _timer?.Dispose();
        _timer = null;
        string[] slowRuns = monitor?.DrainSlowClickCapture(stop: true) ?? [];
        try
        {
            if (flush && slowRuns.Length > 0)
                _writer?.WriteLine($"Benchmark stopped | NEW SLOW RUNS: {string.Join(" || ", slowRuns)}");
        }
        catch (Exception ex)
        {
            Volatile.Write(ref _error, $"Benchmark: {ex.Message}");
        }
        finally
        {
            try { _writer?.Dispose(); }
            catch (Exception ex) { Volatile.Write(ref _error, $"Benchmark: {ex.Message}"); }
            _writer = null;
        }
    }

    public void Dispose()
    {
        lock (_gate)
            Stop();
    }
}
