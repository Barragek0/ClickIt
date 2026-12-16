namespace ClickIt.Core.Settings
{
    internal sealed class SettingsUiPersistence
    {
        private string? _savedSnapshot;
        private string? _currentSnapshot;
        private bool _overlayChanged;
        private bool _capturePending;
        private bool _saveFailed;
        private bool _saving;
        private bool _drawingSettings;
        private bool _settingsDrawFailed;
        private uint _editingItem;
        private long _retryAfter;
        private long _snapshotReportAfter;

        internal int LastSettingsFrame { get; private set; } = -1;

        internal bool HasChanges => _overlayChanged || _capturePending || _saveFailed || _currentSnapshot != _savedSnapshot;

        internal void BeginSettingsFrame(ClickItSettings settings, int frame, long now, Action<Exception> reportError)
        {
            bool recoveringFromFailedDraw = _settingsDrawFailed;
            _drawingSettings = true;
            _settingsDrawFailed = false;
            if (!HasChanges && (recoveringFromFailedDraw || _savedSnapshot == null || frame - LastSettingsFrame > 1)
                && TryCapture(settings, now, reportError) is { } baseline)
            {
                _savedSnapshot = _currentSnapshot = baseline;
            }
            LastSettingsFrame = frame;
        }

        internal void RejectSettingsFrame()
        {
            if (_drawingSettings)
                _settingsDrawFailed = true;
        }

        internal void EndSettingsFrame(ClickItSettings settings, uint activeItem, long now, Action<Exception> reportError)
        {
            _drawingSettings = false;
            if (_settingsDrawFailed)
                return;

            if (TryCapture(settings, now, reportError) is not { } snapshot)
            {
                _capturePending = true;
                _editingItem = activeItem;
                return;
            }

            _capturePending = false;
            _savedSnapshot ??= snapshot;
            if (_currentSnapshot != snapshot)
                _editingItem = activeItem;
            _currentSnapshot = snapshot;
        }

        internal void MarkOverlayChange(uint editingItem = 0)
        {
            _overlayChanged = true;
            if (editingItem != 0)
                _editingItem = editingItem;
        }

        internal void SaveIfReady(ClickItSettings settings, uint activeItem, long now, Action save, Action<Exception> reportError)
        {
            if (_saving || _drawingSettings || _settingsDrawFailed
                || (_editingItem != 0 && activeItem == _editingItem) || !HasChanges || now < _retryAfter)
                return;

            // A fresh capture includes overlay changes and edits made before the window closed.
            // If capture fails, keep the request pending without calling the host writer.
            if (TryCapture(settings, now, reportError) is not { } snapshot)
            {
                _retryAfter = now + 1000;
                return;
            }

            _capturePending = false;
            _currentSnapshot = snapshot;
            if (!_overlayChanged && !_saveFailed)
            {
                _savedSnapshot ??= snapshot;
                if (_savedSnapshot == snapshot)
                    return;
            }

            _saving = true;
            _overlayChanged = false;
            _editingItem = 0;
            try
            {
                save();
                _savedSnapshot = snapshot;
                _saveFailed = false;
                _retryAfter = 0;
            }
            catch (Exception ex)
            {
                // A throwing writer may already have touched the file.
                _saveFailed = true;
                _retryAfter = now + 1000;
                reportError(ex);
            }
            finally
            {
                _saving = false;
            }
        }

        private string? TryCapture(ClickItSettings settings, long now, Action<Exception> reportError)
        {
            try
            {
                // Serialize through the host contract without retaining a full settings JSON string.
                using var hash = SHA256.Create();
                using var stream = new CryptoStream(Stream.Null, hash, CryptoStreamMode.Write);
                using (var text = new StreamWriter(stream, Encoding.UTF8, 1024, leaveOpen: true))
                using (var json = new JsonTextWriter(text))
                {
                    JsonSerializer serializer = JsonSerializer.CreateDefault(SettingsContainer.jsonSettings);
                    serializer.Formatting = Formatting.None;
                    serializer.Serialize(json, settings);
                }
                stream.FlushFinalBlock();
                return Convert.ToHexString(hash.Hash!);
            }
            catch (Exception ex)
            {
                if (now >= _snapshotReportAfter)
                {
                    _snapshotReportAfter = now + 1000;
                    reportError(ex);
                }
                return null;
            }
        }
    }
}
