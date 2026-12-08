namespace ClickIt.Tests.Core.Lifecycle
{
    [TestClass]
    public class PluginLifecycleButtonBindingsTests
    {
        [TestMethod]
        public void Subscribe_WiresCopyAdditionalDebugInfoButton_ToClipboardRequestPath()
        {
            var plugin = new ClickIt();
            var settings = new ClickItSettings();
            DebugClipboardService debugClipboardService = plugin.GetDebugClipboardService();
            var bindings = new PluginLifecycleButtonBindings(debugClipboardService);

            bindings.Subscribe(settings);

            SettingsUiRenderHelpers.TriggerButtonNode(settings.CopyAdditionalDebugInfoButton);

            debugClipboardService.HasPendingAdditionalDebugInfoCopyRequest.Should().BeTrue();
        }

        [TestMethod]
        public void Unsubscribe_RemovesCopyAdditionalDebugInfoHandler_FromRuntimeAndEffectiveSettings()
        {
            var plugin = new ClickIt();
            var runtimeSettings = new ClickItSettings();
            var effectiveSettings = new ClickItSettings();
            DebugClipboardService debugClipboardService = plugin.GetDebugClipboardService();
            var bindings = new PluginLifecycleButtonBindings(debugClipboardService);

            bindings.Subscribe(runtimeSettings);
            bindings.Subscribe(effectiveSettings);
            bindings.Unsubscribe();

            SettingsUiRenderHelpers.TriggerButtonNode(runtimeSettings.CopyAdditionalDebugInfoButton);
            SettingsUiRenderHelpers.TriggerButtonNode(effectiveSettings.CopyAdditionalDebugInfoButton);

            debugClipboardService.HasPendingAdditionalDebugInfoCopyRequest.Should().BeFalse();
        }

        [TestMethod]
        public void Subscribe_RepeatedSubscribeAndNodeReplacement_DoesNotRetainOldHandlers()
        {
            var plugin = new ClickIt();
            var settings = new ClickItSettings();
            var bindings = new PluginLifecycleButtonBindings(plugin.GetDebugClipboardService());
            ButtonNode originalReport = settings.ReportBugButton;
            ButtonNode originalCopy = settings.CopyAdditionalDebugInfoButton;
            int reportCount = GetHandlerCount(originalReport);
            int copyCount = GetHandlerCount(originalCopy);

            bindings.Subscribe(settings);
            bindings.Subscribe(settings);
            GetHandlerCount(originalReport).Should().Be(reportCount + 1);
            GetHandlerCount(originalCopy).Should().Be(copyCount + 1);

            settings.ReportBugButton = new ButtonNode();
            settings.CopyAdditionalDebugInfoButton = new ButtonNode();
            int replacementReportCount = GetHandlerCount(settings.ReportBugButton);
            int replacementCopyCount = GetHandlerCount(settings.CopyAdditionalDebugInfoButton);
            bindings.Subscribe(settings);

            GetHandlerCount(originalReport).Should().Be(reportCount);
            GetHandlerCount(originalCopy).Should().Be(copyCount);
            GetHandlerCount(settings.ReportBugButton).Should().Be(replacementReportCount + 1);
            GetHandlerCount(settings.CopyAdditionalDebugInfoButton).Should().Be(replacementCopyCount + 1);

            bindings.Unsubscribe();
            bindings.Unsubscribe();
            GetHandlerCount(settings.ReportBugButton).Should().Be(replacementReportCount);
            GetHandlerCount(settings.CopyAdditionalDebugInfoButton).Should().Be(replacementCopyCount);
        }

        [TestMethod]
        public void Unsubscribe_RemovesOriginalNodes_EvenWhenSettingsAreReplaced()
        {
            var plugin = new ClickIt();
            var settings = new ClickItSettings();
            var bindings = new PluginLifecycleButtonBindings(plugin.GetDebugClipboardService());
            ButtonNode originalReport = settings.ReportBugButton;
            ButtonNode originalCopy = settings.CopyAdditionalDebugInfoButton;
            int reportCount = GetHandlerCount(originalReport);
            int copyCount = GetHandlerCount(originalCopy);
            bindings.Subscribe(settings);

            settings.ReportBugButton = new ButtonNode();
            settings.CopyAdditionalDebugInfoButton = new ButtonNode();
            bindings.Unsubscribe();

            GetHandlerCount(originalReport).Should().Be(reportCount);
            GetHandlerCount(originalCopy).Should().Be(copyCount);
        }

        [TestMethod]
        public void Subscribe_SharedNodesBetweenSettings_AreBoundOnceAndRetainedUntilLastBindingIsRemoved()
        {
            var plugin = new ClickIt();
            var runtimeSettings = new ClickItSettings();
            var effectiveSettings = new ClickItSettings
            {
                ReportBugButton = runtimeSettings.ReportBugButton,
                CopyAdditionalDebugInfoButton = runtimeSettings.CopyAdditionalDebugInfoButton
            };
            var bindings = new PluginLifecycleButtonBindings(plugin.GetDebugClipboardService());
            ButtonNode sharedReport = runtimeSettings.ReportBugButton;
            ButtonNode sharedCopy = runtimeSettings.CopyAdditionalDebugInfoButton;
            int reportCount = GetHandlerCount(sharedReport);
            int copyCount = GetHandlerCount(sharedCopy);

            bindings.Subscribe(runtimeSettings);
            bindings.Subscribe(effectiveSettings);
            GetHandlerCount(sharedReport).Should().Be(reportCount + 1);
            GetHandlerCount(sharedCopy).Should().Be(copyCount + 1);

            runtimeSettings.ReportBugButton = new ButtonNode();
            runtimeSettings.CopyAdditionalDebugInfoButton = new ButtonNode();
            bindings.Subscribe(runtimeSettings);
            GetHandlerCount(sharedReport).Should().Be(reportCount + 1);
            GetHandlerCount(sharedCopy).Should().Be(copyCount + 1);

            bindings.Unsubscribe();
            GetHandlerCount(sharedReport).Should().Be(reportCount);
            GetHandlerCount(sharedCopy).Should().Be(copyCount);
        }

        private static int GetHandlerCount(ButtonNode buttonNode)
            => buttonNode.OnPressed?.GetInvocationList().Length ?? 0;
    }
}
