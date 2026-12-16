namespace ClickIt.Core.Settings.Runtime
{
    internal sealed class ClickItSettingsTransientState
    {
        internal ClickItSettingsUiState UiState { get; } = new();
        internal SettingsUiPersistence UiPersistence { get; } = new();
        internal volatile string? DistancePreview;
        internal bool ChangelogOpenRequested;
        internal ClickItSettingsRuntimeCacheState RuntimeCache { get; } = new();
    }
}
