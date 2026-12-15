namespace ClickIt
{
    public partial class ClickItSettings
    {
        internal object MechanicPrioritySync { get; } = new();

        internal (IReadOnlyList<string> Order, IReadOnlyCollection<string> IgnoreDistance, IReadOnlyDictionary<string, int> Within)
            GetMechanicPrioritySettings()
        {
            lock (MechanicPrioritySync)
                return (GetMechanicPriorityOrder(), GetMechanicPriorityIgnoreDistanceIds(), GetMechanicPriorityIgnoreDistanceWithinById());
        }

        public bool IsLazyModeDisableHotkeyToggleModeEnabled()
            => ClickItSettingsRuntimeService.IsLazyModeDisableHotkeyToggleModeEnabled(this);

        public bool IsClickHotkeyToggleModeEnabled()
            => ClickItSettingsRuntimeService.IsClickHotkeyToggleModeEnabled(this);

        public bool IsInitialUltimatumClickEnabled()
            => ClickItSettingsRuntimeService.IsInitialUltimatumClickEnabled(this);

        public bool IsOtherUltimatumClickEnabled()
            => ClickItSettingsRuntimeService.IsOtherUltimatumClickEnabled(this);

        internal bool IsUltimatumPreviewRequested()
            => ShowUltimatumOptionOverlay?.Value == true
                || IsInitialUltimatumClickEnabled()
                || (!HostGame.IsPoE2 && IsOtherUltimatumClickEnabled());

        public bool IsUltimatumTakeRewardButtonClickEnabled()
            => ClickItSettingsRuntimeService.IsUltimatumTakeRewardButtonClickEnabled(this);

        public IReadOnlyList<string> GetMechanicPriorityOrder()
            => ClickItSettingsRuntimeService.GetMechanicPriorityOrder(this);

        public IReadOnlyCollection<string> GetMechanicPriorityIgnoreDistanceIds()
            => ClickItSettingsRuntimeService.GetMechanicPriorityIgnoreDistanceIds(this);

        public IReadOnlyDictionary<string, int> GetMechanicPriorityIgnoreDistanceWithinById()
            => ClickItSettingsRuntimeService.GetMechanicPriorityIgnoreDistanceWithinById(this);
    }
}
