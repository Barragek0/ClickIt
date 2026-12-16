namespace ClickIt
{
    public partial class ClickIt
    {
        private global::ClickIt.Features.Changelog.ChangelogService? _changelogService;
        private ChangelogPopupRenderer? _changelogRenderer;
        private bool _changelogManuallyRequested;
        private long _nextChangelogPreferenceCheck;

        private void RenderInternal()
            => PluginRenderHost.Render(State, EffectiveSettings, GameController, Graphics, DebugClipboardService, DrawStartupPopups);

        private void DrawStartupPopups()
        {
            PerformanceSettingsPanelRenderer.DrawStartupSetupFlow();
            ClickItSettings settings = EffectiveSettings;
            if (!PerformanceSettingsPanelRenderer.StartupSetupFinished(settings))
                return;

            if (settings.TransientState.ChangelogOpenRequested)
            {
                settings.TransientState.ChangelogOpenRequested = false;
                _changelogManuallyRequested = true;
                if (_changelogService != null && _changelogService.TryGetResult(out var previous) && previous == null)
                {
                    _changelogService.Dispose();
                    _changelogService = null;
                }
            }

            if (!settings.ChangelogPreferenceInitialized)
            {
                long now = Environment.TickCount64;
                if (now >= _nextChangelogPreferenceCheck)
                {
                    _nextChangelogPreferenceCheck = now + 1000;
                    var status = global::ClickIt.Features.Changelog.PluginUpdaterLookup.Find(PluginManager, out _);
                    global::ClickIt.Features.Changelog.ChangelogPreference.TryInitialize(settings, status);
                }
                if (!settings.ChangelogPreferenceInitialized && !_changelogManuallyRequested)
                    return;
            }

            if (!settings.ShowChangelogOnUpdate.Value && !_changelogManuallyRequested && _changelogRenderer?.IsShowing != true)
                return;
            if (_changelogService == null)
            {
                var updaterStatus = global::ClickIt.Features.Changelog.PluginUpdaterLookup.Find(PluginManager, out var checkout);
                _changelogService = new global::ClickIt.Features.Changelog.ChangelogService();
                _changelogService.Start(updaterStatus == global::ClickIt.Features.Changelog.UpdaterAvailability.Managed
                    ? checkout.Path : DirectoryFullName);
            }
            bool completed = _changelogService.TryGetResult(out var release);
            if (!completed || release == null)
            {
                if (_changelogManuallyRequested)
                {
                    _changelogRenderer ??= new ChangelogPopupRenderer(settings);
                    if (_changelogRenderer.DrawStatus(completed))
                        _changelogManuallyRequested = false;
                }
                return;
            }

            bool unseen = global::ClickIt.Features.Changelog.ReleaseIdentity.ShouldShow(release,
                settings.ChangelogAcknowledgedRelease, settings.ChangelogAcknowledgedPublishedAt);
            if (!_changelogManuallyRequested && !unseen && _changelogRenderer?.IsShowing != true)
                return;
            _changelogRenderer ??= new ChangelogPopupRenderer(settings);
            if (_changelogRenderer.Draw(release, unseen))
                _changelogManuallyRequested = false;
        }

    }
}


