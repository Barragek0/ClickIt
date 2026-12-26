namespace ClickIt.Tests.Shared.TestUtils;

internal static class AreaBlockedSnapshotFixture
{
    internal static void Publish(AreaService service, AreaBlockedSnapshot snapshot)
        => Publish((AreaBlockedSnapshotProvider)RuntimeMemberAccessor.GetRequiredMemberValue(service, "_blockedSnapshotProvider")!, snapshot);

    internal static void Publish(AreaBlockedSnapshotProvider provider, AreaBlockedSnapshot snapshot)
        => RuntimeMemberAccessor.SetRequiredMember(provider, "_currentSnapshot", snapshot);
}
