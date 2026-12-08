namespace ClickIt.Platforms.PoE2
{
    // Bound for one plugin lifecycle and cleared during shutdown.
    internal static class PoE2CoroutineRuntime
    {
        private static PoE2CoroutineRunner? s_runner;

        internal static PoE2CoroutineRunner ParallelRunner
            => Volatile.Read(ref s_runner) ?? throw new InvalidOperationException("The PoE2 coroutine runner is not initialized.");

        internal static void Bind(PoE2CoroutineRunner runner)
        {
            ArgumentNullException.ThrowIfNull(runner);
            if (Interlocked.CompareExchange(ref s_runner, runner, null) != null)
                throw new InvalidOperationException("A PoE2 coroutine runner is already initialized.");
        }

        internal static void Unbind(PoE2CoroutineRunner runner)
            => Interlocked.CompareExchange(ref s_runner, null, runner);
    }
}
