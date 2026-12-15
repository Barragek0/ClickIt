namespace ClickIt.Core.Lifecycle
{
    internal sealed class PluginLifecycleButtonBindings(DebugClipboardService debugClipboardService)
    {
        private readonly DebugClipboardService _debugClipboardService = debugClipboardService;
        private readonly Dictionary<ClickItSettings, (ButtonNode Report, ButtonNode Copy)> _subscriptions = new(ReferenceEqualityComparer.Instance);

        public void Subscribe(ClickItSettings settings)
        {
            ButtonNode report = settings.ReportBugButton;
            ButtonNode copy = settings.CopyAdditionalDebugInfoButton;

            if (_subscriptions.TryGetValue(settings, out var previous))
            {
                if (ReferenceEquals(previous.Report, report) && ReferenceEquals(previous.Copy, copy))
                    return;

                _subscriptions.Remove(settings);
                if (!_subscriptions.Values.AsValueEnumerable().Any(binding => ReferenceEquals(binding.Report, previous.Report)))
                    previous.Report.OnPressed -= ReportBugButtonPressed;
                if (!_subscriptions.Values.AsValueEnumerable().Any(binding => ReferenceEquals(binding.Copy, previous.Copy)))
                    previous.Copy.OnPressed -= CopyAdditionalDebugInfoButtonPressed;
            }

            if (!_subscriptions.Values.AsValueEnumerable().Any(binding => ReferenceEquals(binding.Report, report)))
                report.OnPressed += ReportBugButtonPressed;
            if (!_subscriptions.Values.AsValueEnumerable().Any(binding => ReferenceEquals(binding.Copy, copy)))
                copy.OnPressed += CopyAdditionalDebugInfoButtonPressed;

            _subscriptions.Add(settings, (report, copy));
        }

        public void Unsubscribe()
        {
            // Settings can be replaced while the original nodes remain alive.
            foreach (var binding in _subscriptions.Values)
            {
                binding.Report.OnPressed -= ReportBugButtonPressed;
                binding.Copy.OnPressed -= CopyAdditionalDebugInfoButtonPressed;
            }

            _subscriptions.Clear();
        }

        private void ReportBugButtonPressed()
        {
            using Process? process = Process.Start("explorer", "http://github.com/Barragek0/ClickIt/issues");
        }

        private void CopyAdditionalDebugInfoButtonPressed()
        {
            _debugClipboardService.RequestAdditionalDebugInfoCopy();
        }
    }
}
