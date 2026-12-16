namespace ClickIt.Features.Changelog
{
    internal static class ReleaseIdentity
    {
        internal static string? GetMetadata(string key)
            => typeof(ReleaseIdentity).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(attribute => string.Equals(attribute.Key, key, StringComparison.Ordinal))?.Value;

        internal static bool IsCommitId(string? value)
            => value is { Length: 40 } && value.All(static c =>
                (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'));

        internal static bool ShouldShow(PublishedRelease release, string? acknowledgedTag, DateTimeOffset? acknowledgedAt)
            => !string.Equals(acknowledgedTag, release.Tag, StringComparison.Ordinal)
                && (!acknowledgedAt.HasValue || release.PublishedAt > acknowledgedAt.Value);
    }
}
