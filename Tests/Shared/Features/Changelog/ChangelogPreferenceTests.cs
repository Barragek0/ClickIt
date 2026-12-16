namespace ClickIt.Tests.Shared.Features.Changelog
{
    [TestClass]
    public class ChangelogPreferenceTests
    {
        [TestMethod]
        [TestCategory("Settings")]
        public void WaitsForUpdaterAndInitializesAccordingToManagedEntry()
        {
            var settings = new ClickItSettings();
            global::ClickIt.Features.Changelog.ChangelogPreference.TryInitialize(settings,
                global::ClickIt.Features.Changelog.UpdaterAvailability.Waiting).Should().BeFalse();
            settings.ChangelogPreferenceInitialized.Should().BeFalse();
            global::ClickIt.Features.Changelog.ChangelogPreference.TryInitialize(settings,
                global::ClickIt.Features.Changelog.UpdaterAvailability.Managed).Should().BeTrue();
            settings.ChangelogPreferenceInitialized.Should().BeTrue();
            settings.ShowChangelogOnUpdate.Value.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void PreservesExplicitOptInOrOptOutRegardlessOfUpdaterAvailability()
        {
            foreach (bool enabled in new[] { false, true })
            {
                var settings = new ClickItSettings { ChangelogPreferenceInitialized = true };
                settings.ShowChangelogOnUpdate.Value = enabled;
                foreach (var availability in Enum.GetValues<global::ClickIt.Features.Changelog.UpdaterAvailability>())
                {
                    global::ClickIt.Features.Changelog.ChangelogPreference.TryInitialize(settings, availability).Should().BeTrue();
                    settings.ShowChangelogOnUpdate.Value.Should().Be(enabled);
                }
            }
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void DefaultsOffWithoutUpdaterAndRoundTripsAcknowledgement()
        {
            var settings = new ClickItSettings();
            global::ClickIt.Features.Changelog.ChangelogPreference.TryInitialize(settings,
                global::ClickIt.Features.Changelog.UpdaterAvailability.Unavailable).Should().BeTrue();
            settings.ShowChangelogOnUpdate.Value.Should().BeFalse();
            settings.ChangelogAcknowledgedRelease = "v4.1.0";
            settings.ChangelogAcknowledgedPublishedAt = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
            string json = JsonConvert.SerializeObject(settings, SettingsContainer.jsonSettings);
            var restored = JsonConvert.DeserializeObject<ClickItSettings>(json, SettingsContainer.jsonSettings)!;
            restored.ChangelogPreferenceInitialized.Should().BeTrue();
            restored.ShowChangelogOnUpdate.Value.Should().BeFalse();
            restored.ChangelogAcknowledgedRelease.Should().Be("v4.1.0");
            restored.ChangelogAcknowledgedPublishedAt.Should().Be(settings.ChangelogAcknowledgedPublishedAt);
        }
    }
}
