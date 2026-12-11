namespace ClickIt.Core.Runtime.Scheduling
{
    // Bound for one plugin lifecycle and cleared during shutdown.
    internal static class PoE2CoroutineRuntime
    {
        private static PoE2CoroutineRunner? s_runner;

        internal static PoE2CoroutineRunner ParallelRunner
            => Volatile.Read(ref s_runner) ?? throw new InvalidOperationException("The PoE2 coroutine runner is not initialized.");

        // A stopped runner remains bound until its workers and shared cleanup finish.
        internal static bool TryBindAfterShutdown(PoE2CoroutineRunner runner)
        {
            ArgumentNullException.ThrowIfNull(runner);
            PoE2CoroutineRunner? current = Interlocked.CompareExchange(ref s_runner, runner, null);
            if (current == null)
                return true;
            if (current.IsStopping)
                return false;
            throw new InvalidOperationException("A PoE2 coroutine runner is already initialized.");
        }

        internal static void Unbind(PoE2CoroutineRunner runner)
            => Interlocked.CompareExchange(ref s_runner, null, runner);
    }
}
