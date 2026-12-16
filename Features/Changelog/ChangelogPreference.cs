namespace ClickIt.Features.Changelog
{
    internal static class ChangelogPreference
    {
        internal static bool TryInitialize(ClickItSettings settings, UpdaterAvailability availability)
        {
            if (settings.ChangelogPreferenceInitialized)
                return true;
            if (availability == UpdaterAvailability.Waiting)
                return false;

            settings.ShowChangelogOnUpdate.Value = availability == UpdaterAvailability.Managed;
            settings.ChangelogPreferenceInitialized = true;
            settings.TransientState.UiPersistence.MarkOverlayChange();
            return true;
        }
    }
}
