namespace ClickIt.Shared.Game
{
    internal static class HostGame
    {
#if CLICKIT_POE2
        internal static bool IsPoE2 => true;
#else
        internal static bool IsPoE2 => false;
#endif

        internal static bool IsCoroutineExecuting(Coroutine? coroutine)
        {
#if CLICKIT_POE2
            return coroutine?.IsExecuting == true;
#else
            return false;
#endif
        }
    }
}
