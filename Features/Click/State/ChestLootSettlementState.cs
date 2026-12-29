namespace ClickIt.Features.Click.State
{
    internal sealed class ChestLootSettlementState
    {
        internal bool IsWatcherActive;
        internal int WatchAreaRevision;
        internal long InitialDelayUntilTimestampMs;
        internal long NextPollTimestampMs;
        internal long LastNewItemTimestampMs;
        internal long UnreadableSampleSinceTimestampMs;
        internal int PollIntervalMs;
        internal int QuietWindowMs;
        internal readonly HashSet<long> KnownGroundItemAddresses = [];
        internal bool PendingOpenConfirmationActive;
        internal string? PendingOpenMechanicId;
        internal string? PendingOpenOriginalMechanicId;
        internal long PendingOpenItemAddress;
        internal long PendingOpenItemId;
        internal int PendingOpenAreaRevision;
        internal long PendingOpenLabelAddress;
        internal long PendingOpenStartedAtMs;
        internal bool SourceGridValid;
        internal Vector2 SourceGrid;
    }
}
