namespace ClickIt.Features.Click
{
    public sealed partial class ClickAutomationPort
    {
        private const string PortalScrollPath = "MiscellaneousObjects/MultiplexPortal";
        internal static int PortalScrollWaitMs => HostGame.IsPoE2 ? 4000 : 2000;
        private readonly Lock _portalScrollLock = new();
        private readonly HashSet<long> _existingPortalAddresses = [];
        private long _portalScrollDeadline;
        private long _portalScrollArea;
        private int _portalScrollAreaRevision;
        private bool _portalScrollAreaKnown;
        private bool _portalScrollBaselineReady;
        private bool _portalScrollKeyWasDown;
        private volatile bool _portalScrollClicked;

        internal bool IsPortalScrollWaiting()
        {
            lock (_portalScrollLock)
            {
                if (_portalScrollDeadline == 0)
                    return false;
                long? currentArea = AreaUiSnapshotReader.TryReadCurrentAreaHash(_gameController, out long area) ? area : null;
                if (!ShouldKeepPortalScrollWait(_portalScrollDeadline, Environment.TickCount64,
                    _settings.Enable.Value && _settings.PortalScrollAutomation.Value, _portalScrollAreaKnown, _portalScrollArea, currentArea)
                    || EntityEventHub.Instance.AreaRevision != _portalScrollAreaRevision)
                {
                    _portalScrollDeadline = 0;
                    _existingPortalAddresses.Clear();
                    return false;
                }
                return true;
            }
        }

        internal void UpdatePortalScrollAutomation()
        {
            bool foreground = _gameController.Window?.IsForeground() == true;
            Keys key = _settings.PortalScrollHotkey.Value.Key;
            bool down = _settings.Enable.Value && _settings.PortalScrollAutomation.Value
                && foreground && key != Keys.None && (HostGame.IsPoE2
                    ? Keyboard.IsHotkeyDown(_settings.PortalScrollHotkey, Keyboard.IsHostKeyDown)
                    : Keyboard.IsHostKeyDown(key));
            bool pressed = down && !_portalScrollKeyWasDown;
            _portalScrollKeyWasDown = down;
            if (pressed && !IsPortalScrollWaiting())
            {
                EntityEventHub.Instance.EnsureSubscribed(_gameController);
                lock (_portalScrollLock)
                {
                    _existingPortalAddresses.Clear();
                    _portalScrollDeadline = Environment.TickCount64 + PortalScrollWaitMs;
                    _portalScrollAreaKnown = AreaUiSnapshotReader.TryReadCurrentAreaHash(_gameController, out _portalScrollArea);
                    _portalScrollAreaRevision = EntityEventHub.Instance.AreaRevision;
                    _portalScrollBaselineReady = false;
                    _portalScrollClicked = false;
                }
                CancelOffscreenPathingState();
                List<Entity>? entities = _gameController.EntityListWrapper?.OnlyValidEntities;
                if (entities != null)
                {
                    lock (_portalScrollLock)
                    {
                        foreach (Entity entity in entities)
                            if (TryGetPortalEntity(entity, out long address))
                                _existingPortalAddresses.Add(address);
                        _portalScrollBaselineReady = true;
                    }
                }
            }

            if (!IsPortalScrollWaiting() || !_portalScrollBaselineReady || !_portalScrollAreaKnown
                || !AreaUiSnapshotReader.TryReadCurrentAreaHash(_gameController, out long currentArea) || currentArea != _portalScrollArea
                || _portalScrollClicked || !_inputHandler.CanClickPortal(_gameController))
                return;
            IReadOnlyList<LabelOnGround>? currentLabels = _cachedLabels.Value;
            if (currentLabels == null)
                return;
            RectangleF window = GameWindowRectResolver.Resolve(_gameController);
            foreach (LabelOnGround label in currentLabels)
            {
                if (!TryGetPortal(label, out long address) || IsExistingPortal(address)
                    || !DynamicAccess.TryGetDynamicValue(label, DynamicAccessProfiles.Label, out object? rawElement)
                    || rawElement is not Element element || !element.IsValid || !element.IsVisible
                    || !LabelGeometry.TryGetLabelRectOnScreen(label, window, out _)
                    || !_labelClickPointResolver.TryCalculateClickPosition(label, new Vector2(window.X, window.Y), currentLabels,
                        point => PointIsInClickableArea(point, "Portal Scroll"), out Vector2 clickPoint))
                    continue;

                bool clicked = LockedInteractionDispatcher.PerformClick(clickPoint, element, _gameController,
                    forceUiHoverVerification: true, allowWhenHotkeyInactive: true,
                    canDispatchClick: () => IsPortalScrollWaiting() && !_portalScrollClicked
                        && AreaUiSnapshotReader.TryReadCurrentAreaHash(_gameController, out long area) && area == _portalScrollArea
                        && _inputHandler.CanClickPortal(_gameController) && TryGetPortal(label, out long currentAddress) && currentAddress == address,
                    portalScrollClick: true);
                if (clicked)
                    _portalScrollClicked = true;
                break;
            }
        }

        private static bool TryGetPortal(LabelOnGround? label, out long address)
        {
            address = 0;
            return DynamicAccess.TryGetLabelItemOnGround(label, out Entity? entity)
                && TryGetPortalEntity(entity, out address);
        }

        private bool IsExistingPortal(long address)
        {
            lock (_portalScrollLock)
                return _existingPortalAddresses.Contains(address);
        }

        private static bool TryGetPortalEntity(Entity? entity, out long address)
        {
            address = 0;
            return DynamicAccess.TryReadEntityAddress(entity, out address) && address != 0
                && DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string path)
                && path.Contains(PortalScrollPath, StringComparison.OrdinalIgnoreCase);
        }

        internal static bool ShouldKeepPortalScrollWait(long deadline, long now, bool enabled, bool areaKnown, long initialArea, long? currentArea)
            => deadline != 0 && enabled && now < deadline
                && (!areaKnown || currentArea == null || currentArea == initialArea);
    }
}
