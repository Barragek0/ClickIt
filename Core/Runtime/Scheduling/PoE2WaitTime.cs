namespace ClickIt.Core.Runtime.Scheduling
{
    /// <summary>A PoE2 scheduler delay, expressed in milliseconds.</summary>
    internal sealed class PoE2WaitTime
    {
        internal PoE2WaitTime(int milliseconds)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(milliseconds);
            Milliseconds = milliseconds;
        }

        internal int Milliseconds { get; }
    }
}
