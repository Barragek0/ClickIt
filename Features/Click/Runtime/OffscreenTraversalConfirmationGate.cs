namespace ClickIt.Features.Click.Runtime
{
    internal sealed class OffscreenTraversalConfirmationGate(Func<long>? getTimestampMs = null)
    {
        private const int ConfirmationWindowMs = 50;

        private readonly Func<long> _getTimestampMs = getTimestampMs ?? (() => Environment.TickCount64);
        private long _pendingTargetAddress;
        private string _pendingTargetPath = string.Empty;
        private long _pendingTargetFirstSeenTimestampMs;

        internal bool ShouldDelay(Entity target, string? targetPath, out long remainingDelayMs)
        {
            if (string.Equals(targetPath, "Metadata/MiscellaneousObjects/WorldItem", StringComparison.Ordinal))
            {
                try
                {
                    long key = GroundItemKey(target.Id);
                    if (key != 0)
                        return ShouldDelay(key, targetPath, out remainingDelayMs);
                }
                catch { }
            }
            return ShouldDelay(target.Address, targetPath, out remainingDelayMs);
        }

        // Negative keys keep item IDs separate from positive remote entity addresses.
        internal static long GroundItemKey(long itemId) => itemId > 0 ? -itemId : 0;

        internal bool ShouldDelay(long targetAddress, string? targetPath, out long remainingDelayMs)
        {
            (bool ShouldDelay, long NextAddress, string NextPath, long NextFirstSeenTimestampMs, long RemainingDelayMs) confirmation = OffscreenPathingMath.EvaluateOffscreenTraversalTargetConfirmation(
                targetAddress,
                targetPath,
                _pendingTargetAddress,
                _pendingTargetPath,
                _pendingTargetFirstSeenTimestampMs,
                _getTimestampMs(),
                ConfirmationWindowMs);

            _pendingTargetAddress = confirmation.NextAddress;
            _pendingTargetPath = confirmation.NextPath;
            _pendingTargetFirstSeenTimestampMs = confirmation.NextFirstSeenTimestampMs;
            remainingDelayMs = confirmation.RemainingDelayMs;
            return confirmation.ShouldDelay;
        }

        internal void Reset()
        {
            _pendingTargetAddress = 0;
            _pendingTargetPath = string.Empty;
            _pendingTargetFirstSeenTimestampMs = 0;
        }
    }
}
