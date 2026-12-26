namespace ClickIt.Features.Essence;

/// <summary>
/// Acts on the EssenceHelper plugin's advice for PoE2 essences: use an Exalted Orb, use a Vaal Orb, or open. EssenceHelper
/// owns the decision, the inventory check and the wait after each orb; ClickIt only finds and clicks what it names.
/// </summary>
internal sealed class EssenceHelperBridge(ClickItSettings settings, Func<PluginBridge?> getPluginBridge, Func<long>? clock = null)
{
    internal enum Step { Unavailable, NotSeen, Wait, Leave, Open, Exalt, Corrupt }

    internal delegate string? ClickOrb(string orb, string iconTexture, Func<bool> canStillClick);

    private const string ExaltedOrbIcon = "/CurrencyAddModToRare.dds";
    private const string VaalOrbIcon = "/CurrencyVaal.dds";

    internal const int InterfaceVersion = 1;

    /// <summary>
    /// How long one essence may hold the click loop without an orb being clicked, and how long it is then passed over.
    /// Without this an orb button that cannot be reached would stop everything else from being clicked.
    /// </summary>
    internal const int MostHoldMs = 6_000;
    internal const int PassOverMs = 3_000;
    private const int HoldGapMs = 1_000;
    private const int WarningHoldMs = 3_000;

    private readonly Func<long> _clock = clock ?? (static () => Environment.TickCount64);
    private readonly Lock _lock = new();
    private long _heldId;
    private long _heldSince;
    private long _heldAt;
    private long _passedOverId;
    private long _passedOverUntil;
    private string? _warning;
    private long _warningUntil;

    internal static bool IsEnabled(ClickItSettings settings)
        => HostGame.IsPoE2 && settings.UseEssenceHelperBridge?.Value == true;

    internal string? GetWarning()
    {
        lock (_lock)
            return _clock() < _warningUntil ? _warning : null;
    }

    internal (Step Step, string Reason) Read(LabelOnGround? label)
        => TryGetEntityId(label, out long id) ? Read(id) : (Step.NotSeen, "the essence cannot be read");

    internal (Step Step, string Reason) Read(long id)
    {
        try
        {
            PluginBridge? bridge = getPluginBridge();
            if (bridge?.GetMethod<Func<int>>("EssenceHelper.InterfaceVersion") is not { } version)
                return (Step.Unavailable, "EssenceHelper is missing, or too old to have the bridge");
            if (version() != InterfaceVersion
                || bridge.GetMethod<Func<long, (string Action, string Reason)>>("EssenceHelper.GetAction") is not { } getAction)
                return (Step.Unavailable, "EssenceHelper and ClickIt versions do not match");

            (string action, string reason) = getAction(id);
            return (action switch
            {
                "Exalt" => Step.Exalt,
                "Corrupt" => Step.Corrupt,
                "Open" => Step.Open,
                "Wait" => Step.Wait,
                "NotSeen" => Step.NotSeen,
                _ => Step.Leave
            }, reason);
        }
        catch
        {
            return (Step.Unavailable, "EssenceHelper did not answer");
        }
    }

    /// <summary>Whether the essence is worth selecting now. One that is left to the player must not block other targets.</summary>
    internal bool CanSelect(LabelOnGround label) => TryGetEntityId(label, out long id) && CanSelect(id);

    internal bool CanSelect(long id)
    {
        lock (_lock)
        {
            if (id == _passedOverId && _clock() < _passedOverUntil)
                return false;
        }

        (Step step, string reason) = Read(id);
        if (step == Step.Open)
            return settings.ClickEssences.Value;
        if (step is not (Step.Leave or Step.Unavailable))
            return true;
        Warn(reason);
        return false;
    }

    /// <summary>
    /// Takes the next step on an essence. Returns false only when it should be opened; any other answer uses up the tick,
    /// so an essence is never opened by falling through to the generic label click.
    /// </summary>
    /// <param name="clickOrb">Clicks the button of an orb, given its name and icon, while the check holds. Null once clicked, otherwise why not.</param>
    internal bool TryHandle(LabelOnGround label, ClickOrb clickOrb)
        => !TryGetEntityId(label, out long id) || TryHandle(id, clickOrb);

    internal bool TryHandle(long id, ClickOrb clickOrb)
    {
        (Step step, string reason) = Read(id);
        switch (step)
        {
            case Step.Open:
                return false;
            case Step.Leave or Step.Unavailable:
                Warn(reason);
                return true;
            case Step.Exalt or Step.Corrupt:
                (string orb, string icon) = step == Step.Exalt
                    ? (LabelActionButtons.ExaltedOrb, ExaltedOrbIcon) : (LabelActionButtons.VaalOrb, VaalOrbIcon);
                if (clickOrb(orb, icon, () => Read(id).Step == step) is not { } failure)
                {
                    ReportClick(id, step);
                    lock (_lock)
                        _heldId = 0;
                    return true;
                }
                reason = $"could not click the {orb}: {failure}";
                break;
        }

        Hold(id, reason);
        return true;
    }

    private void ReportClick(long id, Step step)
    {
        try { getPluginBridge()?.GetMethod<Action<long, string>>("EssenceHelper.OrbClicked")?.Invoke(id, step.ToString()); }
        catch { Warn("EssenceHelper did not answer"); }
    }

    private void Hold(long id, string reason)
    {
        bool passOver;
        lock (_lock)
        {
            long now = _clock();
            if (_heldId != id || now - _heldAt > HoldGapMs)
                _heldSince = now;
            _heldId = id;
            _heldAt = now;
            passOver = now - _heldSince >= MostHoldMs;
            if (passOver)
            {
                _heldId = 0;
                _passedOverId = id;
                _passedOverUntil = now + PassOverMs;
            }
        }
        if (passOver)
            Warn(reason);
    }

    private void Warn(string reason)
    {
        lock (_lock)
        {
            _warning = $"Essence: {reason}";
            _warningUntil = _clock() + WarningHoldMs;
        }
    }

    private static bool TryGetEntityId(LabelOnGround? label, out long id)
    {
        id = 0;
        try
        {
            if (DynamicAccess.TryGetLabelItemOnGround(label, out Entity? entity))
                id = entity?.Id ?? 0;
        }
        catch { return false; }
        return id > 0;
    }
}
