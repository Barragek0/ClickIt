namespace ClickIt.Tests.Shared.Core.Settings
{
    [TestClass]
    public class SettingsUiPersistenceTests
    {
        [TestMethod]
        [TestCategory("Settings")]
        public void SavesPersistedNodeAndCollectionEditsButIgnoresSearchAndUnchangedFrames()
        {
            var settings = new ClickItSettings();
            SettingsUiPersistence persistence = settings.TransientState.UiPersistence;
            int saves = 0;

            persistence.BeginSettingsFrame(settings, 1, 0, ex => Assert.Fail(ex.Message));
            settings.UiState.MechanicsSearchFilter = "shrine";
            persistence.EndSettingsFrame(settings, 0, 0, ex => Assert.Fail(ex.Message));
            persistence.SaveIfReady(settings, 0, 0, () => saves++, ex => Assert.Fail(ex.Message));
            saves.Should().Be(0);

            persistence.BeginSettingsFrame(settings, 2, 0, ex => Assert.Fail(ex.Message));
            settings.DebugMode.Value = !settings.DebugMode.Value;
            persistence.EndSettingsFrame(settings, 0, 0, ex => Assert.Fail(ex.Message));
            persistence.SaveIfReady(settings, 0, 1, () => saves++, ex => Assert.Fail(ex.Message));
            persistence.BeginSettingsFrame(settings, 3, 0, ex => Assert.Fail(ex.Message));
            settings.MechanicPriorityIgnoreDistanceWithinById[MechanicIds.Items] = 123;
            persistence.EndSettingsFrame(settings, 0, 0, ex => Assert.Fail(ex.Message));
            persistence.SaveIfReady(settings, 0, 2, () => saves++, ex => Assert.Fail(ex.Message));
            persistence.BeginSettingsFrame(settings, 4, 0, ex => Assert.Fail(ex.Message));
            persistence.EndSettingsFrame(settings, 0, 0, ex => Assert.Fail(ex.Message));
            persistence.SaveIfReady(settings, 0, 3, () => saves++, ex => Assert.Fail(ex.Message));

            // Establish a fresh baseline after the settings window was closed.
            settings.DebugMode.Value = !settings.DebugMode.Value;
            persistence.BeginSettingsFrame(settings, 9, 0, ex => Assert.Fail(ex.Message));
            persistence.EndSettingsFrame(settings, 0, 0, ex => Assert.Fail(ex.Message));
            persistence.SaveIfReady(settings, 0, 4, () => saves++, ex => Assert.Fail(ex.Message));
            saves.Should().Be(2);
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void CancellingATextEditDoesNotSaveAndAnOverlayEditRefreshesTheBaseline()
        {
            var settings = new ClickItSettings();
            SettingsUiPersistence persistence = settings.TransientState.UiPersistence;
            var savedWidths = new List<string>();

            persistence.BeginSettingsFrame(settings, 1, 0, ex => Assert.Fail(ex.Message));
            string initial = settings.DebugWindowSplitterWidth.Value;
            settings.DebugWindowSplitterWidth.Value = "450";
            persistence.EndSettingsFrame(settings, 11, 0, ex => Assert.Fail(ex.Message));
            persistence.SaveIfReady(settings, 11, 0, Save, ex => Assert.Fail(ex.Message));
            settings.DebugWindowSplitterWidth.Value = initial;
            persistence.EndSettingsFrame(settings, 0, 0, ex => Assert.Fail(ex.Message));
            persistence.SaveIfReady(settings, 0, 1, Save, ex => Assert.Fail(ex.Message));
            savedWidths.Should().BeEmpty();

            settings.DebugWindowSplitterWidth.Value = "500";
            persistence.MarkOverlayChange();
            persistence.SaveIfReady(settings, 0, 2, Save, ex => Assert.Fail(ex.Message));
            persistence.BeginSettingsFrame(settings, 2, 0, ex => Assert.Fail(ex.Message));
            persistence.EndSettingsFrame(settings, 0, 0, ex => Assert.Fail(ex.Message));
            persistence.SaveIfReady(settings, 0, 3, Save, ex => Assert.Fail(ex.Message));
            savedWidths.Should().Equal("500");

            void Save() => savedWidths.Add(settings.DebugWindowSplitterWidth.Value);
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void SavesOnlyTheFinalValueAfterEditingAndRetriesAFailedSave()
        {
            var settings = new ClickItSettings();
            SettingsUiPersistence persistence = settings.TransientState.UiPersistence;
            var savedVolumes = new List<int>();
            int failures = 0;

            persistence.BeginSettingsFrame(settings, 1, 0, ex => Assert.Fail(ex.Message));
            settings.AlertSoundVolume.Value = 17;
            persistence.EndSettingsFrame(settings, 11, 0, ex => Assert.Fail(ex.Message));
            persistence.SaveIfReady(settings, 11, 0, () => savedVolumes.Add(settings.AlertSoundVolume.Value), ex => Assert.Fail(ex.Message));
            persistence.BeginSettingsFrame(settings, 2, 0, ex => Assert.Fail(ex.Message));
            settings.AlertSoundVolume.Value = 39;
            persistence.EndSettingsFrame(settings, 11, 0, ex => Assert.Fail(ex.Message));
            persistence.SaveIfReady(settings, 22, 100, () => throw new IOException("Save failed"), _ => failures++);
            persistence.SaveIfReady(settings, 0, 200, () => savedVolumes.Add(settings.AlertSoundVolume.Value), ex => Assert.Fail(ex.Message));
            savedVolumes.Should().BeEmpty();
            persistence.SaveIfReady(settings, 0, 1100, () => savedVolumes.Add(settings.AlertSoundVolume.Value), ex => Assert.Fail(ex.Message));
            savedVolumes.Should().Equal(39);
            failures.Should().Be(1);
            persistence.HasChanges.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void FailedSaveRetriesTheOriginalValueAfterTheUserRevertsTheirEdit()
        {
            var settings = new ClickItSettings();
            SettingsUiPersistence persistence = settings.TransientState.UiPersistence;
            int original = settings.AlertSoundVolume.Value;
            int? saved = null;

            persistence.BeginSettingsFrame(settings, 1, 0, ex => Assert.Fail(ex.Message));
            settings.AlertSoundVolume.Value = original == 17 ? 39 : 17;
            persistence.EndSettingsFrame(settings, 0, 0, ex => Assert.Fail(ex.Message));
            persistence.SaveIfReady(settings, 0, 0, () => throw new IOException("Writer may have already written the changed value"), _ => { });

            persistence.BeginSettingsFrame(settings, 2, 1000, ex => Assert.Fail(ex.Message));
            settings.AlertSoundVolume.Value = original;
            persistence.EndSettingsFrame(settings, 0, 1000, ex => Assert.Fail(ex.Message));
            persistence.SaveIfReady(settings, 0, 1000, () => saved = settings.AlertSoundVolume.Value, ex => Assert.Fail(ex.Message));
            saved.Should().Be(original);
            persistence.HasChanges.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void AReentrantSaveRequestWaitsForTheCurrentSaveAndRemainsPending()
        {
            var settings = new ClickItSettings();
            SettingsUiPersistence persistence = settings.TransientState.UiPersistence;
            var saved = new List<int>();
            settings.AlertSoundVolume.Value = 17;
            persistence.MarkOverlayChange();

            persistence.SaveIfReady(settings, 0, 0, () =>
            {
                saved.Add(settings.AlertSoundVolume.Value);
                settings.AlertSoundVolume.Value = 39;
                persistence.MarkOverlayChange();
                persistence.SaveIfReady(settings, 0, 0, () => Assert.Fail("Save reentered the host"), ex => Assert.Fail(ex.Message));
            }, ex => Assert.Fail(ex.Message));

            persistence.HasChanges.Should().BeTrue();
            persistence.SaveIfReady(settings, 0, 1, () => saved.Add(settings.AlertSoundVolume.Value), ex => Assert.Fail(ex.Message));
            saved.Should().Equal(17, 39);
            persistence.HasChanges.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void SnapshotFailureDoesNotCallTheHostAndRetriesAfterTheWindowStopsDrawing()
        {
            var settings = new UnreadableSettings();
            SettingsUiPersistence persistence = settings.TransientState.UiPersistence;
            int errors = 0;
            int? saved = null;

            persistence.BeginSettingsFrame(settings, 1, 0, ex => Assert.Fail(ex.Message));
            settings.AlertSoundVolume.Value = 39;
            settings.ThrowOnRead = true;
            persistence.EndSettingsFrame(settings, 11, 1, _ => errors++);
            persistence.SaveIfReady(settings, 0, 2, () => Assert.Fail("Unreadable settings reached the host"), _ => errors++);
            errors.Should().Be(1);
            persistence.HasChanges.Should().BeTrue();

            settings.ThrowOnRead = false;
            persistence.SaveIfReady(settings, 0, 1002, () => saved = settings.AlertSoundVolume.Value, ex => Assert.Fail(ex.Message));
            saved.Should().Be(39);
            persistence.HasChanges.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void FailedSettingsDrawCannotTriggerAnAutosaveByItself()
        {
            var settings = new ClickItSettings();
            SettingsUiPersistence persistence = settings.TransientState.UiPersistence;
            int saves = 0;

            persistence.BeginSettingsFrame(settings, 1, 0, ex => Assert.Fail(ex.Message));
            settings.AlertSoundVolume.Value = 17;
            persistence.RejectSettingsFrame();
            persistence.EndSettingsFrame(settings, 0, 0, ex => Assert.Fail(ex.Message));
            persistence.SaveIfReady(settings, 0, 0, () => saves++, ex => Assert.Fail(ex.Message));

            persistence.BeginSettingsFrame(settings, 2, 1, ex => Assert.Fail(ex.Message));
            persistence.EndSettingsFrame(settings, 0, 1, ex => Assert.Fail(ex.Message));
            persistence.SaveIfReady(settings, 0, 1, () => saves++, ex => Assert.Fail(ex.Message));
            saves.Should().Be(0);

            persistence.BeginSettingsFrame(settings, 3, 2, ex => Assert.Fail(ex.Message));
            settings.AlertSoundVolume.Value = 39;
            persistence.EndSettingsFrame(settings, 0, 2, ex => Assert.Fail(ex.Message));
            persistence.SaveIfReady(settings, 0, 2, () => saves++, ex => Assert.Fail(ex.Message));
            saves.Should().Be(1);
        }

        private sealed class UnreadableSettings : ClickItSettings
        {
            internal bool ThrowOnRead { get; set; }

            public int FaultingValue => ThrowOnRead ? throw new InvalidOperationException("Simulated snapshot failure") : 0;
        }
    }
}
