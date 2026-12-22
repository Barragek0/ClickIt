namespace ClickIt
{
    public partial class ClickIt : BaseSettingsPlugin<ClickItSettings>
    {
        private readonly Lock _renderLifecycleLock = new();
        private readonly Lock _platformLifecycleLock = new();
        private int _closeStarted;

        public PluginContext State { get; } = new PluginContext();

        private ClickItSettings EffectiveSettings => Settings ?? new ClickItSettings();

        private DebugClipboardService DebugClipboardService
            => field ??= CreateDebugClipboardService();

        private DebugClipboardService CreateDebugClipboardService()
        {
            DebugClipboardService service = new(new DebugClipboardServiceDependencies(
                State,
                this,
                () => GameController));
            GameStateDumpCoordinator.SetSource(() => service.GameStateDump);
            return service;
        }

        internal PluginLifecycleButtonBindings LifecycleButtonBindings
            => field ??= new PluginLifecycleButtonBindings(DebugClipboardService);

        public override void OnLoad()
        {
            OnHostLoad();
            Interlocked.Exchange(ref _closeStarted, 0);
            ExileCorePerformanceApplier.SetSuppressSetupUntilReload(false);
            ExileCorePerformanceApplier.SetGameControllerProvider(() => GameController);
        }

        public override void OnClose()
        {
            if (Interlocked.Exchange(ref _closeStarted, 1) != 0)
                return;
            State.Runtime.IsShuttingDown = true;
            // Finish the active render (including its draw queue flush) before releasing textures.
            lock (_renderLifecycleLock)
            {
                lock (_platformLifecycleLock)
                {
                    try
                    {
#if CLICKIT_POE2
                        if (!_runnerAwaitingPredecessor && !_deferredInitialiseFailed)
#endif
                        PluginLifecycleCoordinator.Shutdown(this, EffectiveSettings);
                    }
                    finally
                    {
                        _changelogService?.Dispose();
                        _changelogService = null;
                        _changelogRenderer = null;
#if CLICKIT_POE2
                        if (_runnerAwaitingPredecessor)
                            CancelPendingHostStartup();
                        else
#endif
                        OnHostShutdown();
                        PerformanceSettingsPanelRenderer.SetCurrent(static () => null);
                        ExileCorePerformanceApplier.SetGameControllerProvider(null);
                        GameStateDumpCoordinator.SetSource(static () => null);
                    }
                }
            }

            if (Settings != null)
                base.OnClose();

        }

        public override bool Initialise()
        {
            ClickItSettings settings = Settings
                ?? throw new InvalidOperationException("Settings is null during plugin initialization.");

#if CLICKIT_POE2
            if (DeferInitialiseForPreviousRunner(settings))
                return true;
#endif
            return PluginLifecycleCoordinator.Initialise(this, settings);
        }

        public override void Render()
        {
            lock (_renderLifecycleLock)
            {
                if (State.Runtime.IsShuttingDown || State.Services.PerformanceMonitor == null) return;

                State.Rendering.IsRendering = true;
                try
                {
                    RenderInternal();
                }
                finally
                {
                    State.Rendering.IsRendering = false;
                }

                if (Volatile.Read(ref _closeStarted) == 0
                    && Settings is { } settings && settings.TransientState.UiPersistence is { HasChanges: true } persistence
                    && !ImGui.GetCurrentContext().IsNull
                    && ImGui.GetFrameCount() - persistence.LastSettingsFrame > 1)
                {
                    // The edit may finish after the host stops drawing the settings window.
                    SaveEditedSettings(settings, ImGuiP.GetActiveID());
                }
            }
        }

        public override void DrawSettings()
        {
            lock (_renderLifecycleLock)
            {
                if (State.Runtime.IsShuttingDown || Volatile.Read(ref _closeStarted) != 0)
                    return;

                if (Settings is not { } settings || ImGui.GetCurrentContext().IsNull)
                    return;

                SettingsUiPersistence persistence = settings.TransientState.UiPersistence;
                persistence.BeginSettingsFrame(settings, ImGui.GetFrameCount(), Environment.TickCount64, ReportSettingsPersistenceError);
                try
                {
                    DrawSettingsContents(settings);
                }
                catch
                {
                    persistence.RejectSettingsFrame();
                    throw;
                }
                finally
                {
                    uint activeItem = ImGuiP.GetActiveID();
                    persistence.EndSettingsFrame(settings, activeItem, Environment.TickCount64, ReportSettingsPersistenceError);
                }
                SaveEditedSettings(settings, ImGuiP.GetActiveID());
            }
        }

        private void SaveEditedSettings(ClickItSettings settings, uint activeItem)
        {
            SettingsUiPersistence persistence = settings.TransientState.UiPersistence;
            if (Volatile.Read(ref _closeStarted) == 0 && persistence.HasChanges)
                persistence.SaveIfReady(settings, activeItem, Environment.TickCount64, _SaveSettings, ReportSettingsPersistenceError);
        }

        private void ReportSettingsPersistenceError(Exception exception)
            => LogError($"ClickIt settings persistence failed: {exception.Message}");

        private void DrawSettingsContents(ClickItSettings settings)
        {
            settings.TransientState.RuntimeCache.AutoAuguryPluginAvailable =
                State.Services.ClickAutomationPort?.IsAutoAuguryPluginAvailable() == true;

            if (ImGui.TreeNodeEx("Debug/Testing##ClickItDebugTesting", ImGuiTreeNodeFlags.DefaultOpen))
            {
                settings.DebugTestingPanel.DrawDelegate?.Invoke();
                ImGui.TreePop();
            }

            // First-run setup is a popup; after confirming, this section holds the performance guide.
            if (ImGui.TreeNodeEx("Performance##ClickItPerformance"))
            {
                settings.PerformancePanel.DrawDelegate?.Invoke();
                ImGui.TreePop();
            }

            if (ImGui.TreeNodeEx("Controls##ClickItControls", ImGuiTreeNodeFlags.DefaultOpen))
            {
                settings.ControlsPanel.DrawDelegate?.Invoke();
                ImGui.TreePop();
            }

            if (ImGui.TreeNodeEx("Pricing##ClickItPricing"))
            {
                settings.PricingPanel.DrawDelegate?.Invoke();
                ImGui.TreePop();
            }

            base.DrawSettings();

        }

        public void LogMessage(string message, int frame = 5)
        {
            if (State.Rendering.IsRendering) return;
            base.LogMessage(message, frame);
        }

        public void LogError(string message, int frame = 0)
        {
            if (State.Rendering.IsRendering) return;
            base.LogError(message, frame);
        }

        internal AlertService GetAlertService()
        {
            return PluginAlertServiceHost.GetOrCreateAlertService(this);
        }

        internal DebugClipboardService GetDebugClipboardService()
        {
            return DebugClipboardService;
        }

        internal ClickItSettings GetEffectiveSettingsForLifecycle()
        {
            return EffectiveSettings;
        }

    }
}
