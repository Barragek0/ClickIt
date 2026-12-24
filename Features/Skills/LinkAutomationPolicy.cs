namespace ClickIt.Features.Skills;

internal enum LinkTargetBuffState
{
    Unknown,
    Missing,
    Present
}

internal static class LinkAutomationPolicy
{
    internal const long PollIntervalMs = 100;
    internal const string TargetBuffName = "flame_link_target";

    internal static bool ShouldRunInArea(bool? isHideout)
        => isHideout == false;

    internal static bool IsCaerTarth(string? areaName)
        => string.Equals(areaName, "Caer Tarth", StringComparison.OrdinalIgnoreCase);

    internal static bool IsRitualWendigoBoss(string? path)
        => string.Equals(path, "RitualWendigoBoss", StringComparison.OrdinalIgnoreCase)
            || path?.EndsWith("/RitualWendigoBoss", StringComparison.OrdinalIgnoreCase) == true;

    internal static bool HasVisibleBossLifeBar(IList<StateMachineState>? states)
        => states != null
            && states.AsValueEnumerable().Any(static state => state is { Name: "boss_life_bar", Value: 1 })
            && states.AsValueEnumerable().Any(static state => state is { Name: "hidden", Value: 0 });

    internal static string? GetPoE2LinkBlockReason(string? areaName, object? ingameUi, bool hasVisibleRitualWendigoBoss)
        => IsCaerTarth(areaName) && !hasVisibleRitualWendigoBoss ? "Paused in Caer Tarth"
            : IsConquerorsBattleWindowVisible(ingameUi) ? "Paused while the Conquerors Battle window is visible" : null;

    // The window member is missing from older PoE2 host references.
    internal static bool IsConquerorsBattleWindowVisible(object? ingameUi)
        => DynamicAccess.TryReadBool(ingameUi, static ui => ui.ConquerorsBattleWindow?.IsVisible, out bool visible) && visible;

    internal static bool IsTargetBuffName(string? name, bool destructive = false)
        => string.Equals(name, destructive ? "critical_link_target" : TargetBuffName, StringComparison.OrdinalIgnoreCase);

    internal static bool IsNonPlayerTarget(Entity target)
        => DynamicAccess.TryHasComponent<Player>(target, out bool hasPlayer) && !hasPlayer;

    internal static bool TryResolveAbsoluteScreenPoint(Vector2 clientPoint, RectangleF gameWindow, out Vector2 absolutePoint)
    {
        absolutePoint = default;
        if (gameWindow.Width <= 0
            || gameWindow.Height <= 0
            || clientPoint.X < 0
            || clientPoint.Y < 0
            || clientPoint.X > gameWindow.Width
            || clientPoint.Y > gameWindow.Height)
        {
            return false;
        }

        absolutePoint = new(clientPoint.X + gameWindow.X, clientPoint.Y + gameWindow.Y);
        return true;
    }

    internal static Entity? SelectNextMissingTarget(
        IReadOnlyList<Entity> mercenaries,
        IReadOnlyList<Entity> animateGuardians,
        bool castOnMercenaries,
        bool castOnAnimateGuardian,
        Func<Entity, LinkTargetBuffState> readBuffState,
        Func<Entity, bool> isOwnedTarget,
        IReadOnlyList<Entity>? spectres = null,
        bool castOnSpectres = false)
    {
        ArgumentNullException.ThrowIfNull(mercenaries);
        ArgumentNullException.ThrowIfNull(animateGuardians);
        ArgumentNullException.ThrowIfNull(readBuffState);
        ArgumentNullException.ThrowIfNull(isOwnedTarget);

        if (castOnMercenaries)
        {
            Entity? target = FindMissingTarget(mercenaries, readBuffState, isOwnedTarget);
            if (target != null)
                return target;
        }

        if (castOnAnimateGuardian)
        {
            Entity? target = FindMissingTarget(animateGuardians, readBuffState, isOwnedTarget);
            if (target != null)
                return target;
        }

        return castOnSpectres && spectres != null
            ? FindMissingTarget(spectres, readBuffState, isOwnedTarget)
            : null;
    }

    private static Entity? FindMissingTarget(
        IReadOnlyList<Entity> targets,
        Func<Entity, LinkTargetBuffState> readBuffState,
        Func<Entity, bool> isOwnedTarget)
    {
        for (int i = 0; i < targets.Count; i++)
        {
            Entity? target = targets[i];
            if (target == null
                || !isOwnedTarget(target)
                || !IsNonPlayerTarget(target)
                || readBuffState(target) != LinkTargetBuffState.Missing)
                continue;
            return target;
        }

        return null;
    }
}
