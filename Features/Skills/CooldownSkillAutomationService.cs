namespace ClickIt.Features.Skills;

internal sealed class CooldownSkillAutomationService(ClickItSettings settings, GameController gameController, InputHandler inputHandler)
{
    internal sealed record Diagnostic(string Status, string OrderToMe, string Convocation);

    private static readonly Diagnostic Disabled = new("Both skills disabled", "", "");
    private Diagnostic _diagnostic = new("Waiting for first check", "", "");

    internal Diagnostic GetDiagnostic() => Volatile.Read(ref _diagnostic);

    internal void Update()
    {
        if (!settings.OrderToMeEnabled.Value && !settings.ConvocationEnabled.Value)
        {
            Volatile.Write(ref _diagnostic, Disabled);
            return;
        }

        try
        {
            bool? safeArea = AreaClassification.IsSafeArea(gameController);
            if (safeArea != false)
            {
                PublishStatus(safeArea == true ? "Paused in safe area" : "Area unavailable");
                return;
            }

            if (!inputHandler.CanPerformBackgroundAutomation(gameController) || Mouse.DisableNativeInput)
            {
                const string blocked = "Input safety gate blocked (showing last input-allowed check)";
                if (_diagnostic.Status != blocked)
                    Volatile.Write(ref _diagnostic, _diagnostic with { Status = blocked });
                return;
            }

            object? skillBar = gameController.IngameState?.IngameUi?.SkillBar;
            Volatile.Write(ref _diagnostic, new("Input allowed",
                TryUse(skillBar, settings.OrderToMeEnabled, "call_mercenary"),
                TryUse(skillBar, settings.ConvocationEnabled, "convocation")));
        }
        catch
        {
            PublishStatus("Skill bar or input state unreadable");
        }
    }

    private void PublishStatus(string status)
    {
        if (_diagnostic.Status != status)
            Volatile.Write(ref _diagnostic, new(status, "", ""));
    }

    private string TryUse(object? skillBar, ToggleNode enabled, string internalName)
    {
        if (!enabled.Value)
            return "Disabled";
        if (!SkillBarBindingResolver.TryFindReadySkillBinding(skillBar, internalName, out SkillBinding binding, out string diagnostic))
            return $"No ready binding ({diagnostic})";
        if (!SkillBarBindingResolver.TryResolveSkillRuntimeState(binding.Entry, out bool isUsing, out bool? allowed, out bool? usable))
            return $"Runtime state unavailable ({binding.BoundKey})";
        if (isUsing || allowed == false || usable != true)
            return $"Skill unavailable ({binding.BoundKey}, using={isUsing}, allowed={allowed?.ToString() ?? "unknown"}, usable={usable?.ToString() ?? "unknown"})";
        if (Keyboard.IsKeyDown(binding.BoundKey & Keys.KeyCode))
            return $"Key held ({binding.BoundKey})";

        bool pressed = false;
        if (inputHandler.CanPerformBackgroundAutomation(gameController))
        {
            inputHandler.TryDispatchBackgroundInput(gameController, () =>
            {
                if (enabled.Value)
                {
                    Keyboard.KeyPressSkillBinding(binding.BoundKey, SkillBarBindingResolver.KeyTapDelayMs);
                    pressed = true;
                }
            });
        }
        return pressed ? $"Key dispatched ({binding.BoundKey})" : $"Dispatch blocked ({binding.BoundKey})";
    }
}
