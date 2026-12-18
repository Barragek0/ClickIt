namespace ClickIt.Features.Click.Selection
{
    internal readonly record struct PathfindingLabelSuppressionEvaluatorDependencies(
        ClickItSettings Settings,
        ClickRuntimeState RuntimeState);

    internal sealed class PathfindingLabelSuppressionEvaluator(PathfindingLabelSuppressionEvaluatorDependencies dependencies)
    {
        private readonly PathfindingLabelSuppressionEvaluatorDependencies _dependencies = dependencies;

        public bool ShouldSuppressLeverClick(LabelOnGround label, string? entityPath = null)
        {
            if (!_dependencies.Settings.LazyMode.Value)
                return false;
            if (!ClickLabelSelectionMath.IsLeverLabel(label))
                return false;

            return IsLeverOnCooldown(ClickLabelSelectionMath.GetLeverIdentityKey(label));
        }

        internal bool ShouldSuppressCachedLever(string path, long entityAddress, long labelElementAddress)
            => _dependencies.Settings.LazyMode.Value && ClickLabelSelectionMath.IsLeverPath(path)
                && IsLeverOnCooldown(unchecked((ulong)(entityAddress != 0 ? entityAddress : labelElementAddress)));

        private bool IsLeverOnCooldown(ulong currentLeverKey)
            => ClickLabelSelectionMath.IsLeverClickSuppressedByCooldown(
                _dependencies.RuntimeState.LastLeverKey,
                _dependencies.RuntimeState.LastLeverClickTimestampMs,
                currentLeverKey,
                Environment.TickCount64,
                _dependencies.Settings.LazyModeLeverReclickDelay?.Value ?? 1200);

        public bool ShouldSuppressPathfindingLabel(LabelOnGround label, string? entityPath = null)
            => ClickLabelSelectionMath.ShouldSuppressPathfindingLabel(
                ShouldSuppressLeverClick(label, entityPath),
                UltimatumLabelMath.ShouldSuppressInactiveUltimatumLabel(label, entityPath));

        public void RecordLeverClick(LabelOnGround label)
        {
            if (!_dependencies.Settings.LazyMode.Value)
                return;
            if (!ClickLabelSelectionMath.IsLeverLabel(label))
                return;

            ulong key = ClickLabelSelectionMath.GetLeverIdentityKey(label);
            if (key == 0)
                return;

            _dependencies.RuntimeState.LastLeverKey = key;
            _dependencies.RuntimeState.LastLeverClickTimestampMs = Environment.TickCount64;
        }
    }
}
