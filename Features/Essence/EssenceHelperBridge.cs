namespace ClickIt.Features.Essence;

/// <summary>
/// Follows the EssenceHelper plugin's advice for PoE2 essences: use an Exalted Orb, use a Vaal Orb, or release the monster.
/// EssenceHelper owns the decision, the inventory check and the wait after each orb; ClickIt only clicks what it names.
/// While it is off, ClickIt's own essence settings apply and nothing here has any effect.
/// </summary>
internal sealed class EssenceHelperBridge(ClickItSettings settings, Func<PluginBridge?> getPluginBridge,
    Func<bool?>? isPluginEnabled = null, Func<int>? getClickDelayMs = null, Action<Func<string>>? log = null, Func<long>? clock = null,
    Func<int>? getAreaRevision = null, Func<bool>? showsHiddenEssences = null)
{
    /// <summary>Unknown is an answer this version of ClickIt does not know. It is left alone like Leave, but reported as such.</summary>
    internal enum Step { Unavailable, NotSeen, Wait, Leave, Unknown, Open, Exalt, Corrupt }

    /// <summary>ExpectedProfit is in exalts, as EssenceHelper shows it. Null when there is none, or it may be out of date.</summary>
    internal readonly record struct Advice(Step Step, string Reason, double? ExpectedProfit = null);

    /// <summary>Clicks the button of an orb while the check holds. True once the click was sent.</summary>
    internal delegate bool ClickOrb(string orb, Func<bool> canStillClick, Action beforeDispatch);

    private readonly record struct Methods(
        Func<long, (string Action, string Reason, double? ExpectedProfit)> GetAction,
        Func<long, string, int?, int?, int?, bool> OrbClicked,
        Action<string, int?> BlockPrices);

    internal const int InterfaceVersion = 2;

    /// <summary>The choice of ClickItSettings.EssenceHelperOverlay that lets ClickIt draw the prices.</summary>
    internal const int OverlayClickIt = 1;

    /// <summary>EssenceHelper may be reloading. Essences are left alone for this long before the bridge turns itself off.</summary>
    internal const int LostGraceMs = 3_000;
    private const int CheckEveryMs = 250;

    /// <summary>
    /// How long one essence may hold the click loop without an orb being clicked, and how long it is then passed over.
    /// Without this an orb button that cannot be reached would stop everything else from being clicked.
    /// </summary>
    internal const int MostHoldMs = 6_000;
    internal const int PassOverMs = 3_000;
    private const int HoldGapMs = 1_000;
    private const int WarningHoldMs = 3_000;
    private const string UnconfirmedOrbReason = "Orb click could not be confirmed. Check this monolith manually.";

    /// <summary>Longer than the slowest click interval, so that a waiting essence is asked about again before this runs out.</summary>
    private const int WaitingHoldMs = 1_500;

    private readonly Func<long> _clock = clock ?? (static () => Environment.TickCount64);
    private readonly Lock _lock = new();
    private long _heldId;
    private long _heldSince;
    private long _heldAt;
    private long _activeId;
    private int _activeArea;
    private long _passedOverId;
    private long _passedOverUntil;
    private readonly HashSet<long> _unconfirmedOrbs = [];
    private int _unconfirmedArea;
    private int _orbRevision;
    private long _waitingId;
    private long _waitingUntil;
    private string? _warning;
    private long _warningUntil;
    private readonly Dictionary<long, string> _logged = [];
    private long _nextCheckAt;
    private long? _lostSince;
    private bool _blocksPrices;

    private int AreaRevision => getAreaRevision?.Invoke() ?? EntityEventHub.Instance.AreaRevision;

    // An odd revision means an orb click is being dispatched or reported. Any change invalidates pre-click advice.
    internal int OrbRevision => Volatile.Read(ref _orbRevision);

    internal (long Id, Step Step) ActiveCraft()
    {
        long id;
        lock (_lock)
        {
            id = _activeId;
            if (id == 0) return default;
            if (!IsEnabled(settings) || _activeArea != AreaRevision || id == _passedOverId && _clock() < _passedOverUntil
                || !IsAllowed(Step.Exalt) && !IsAllowed(Step.Corrupt) && !IsAllowed(Step.Open))
            {
                _activeId = 0;
                return default;
            }
        }
        Advice advice = Read(id);
        if (advice.Step == Step.Wait)
        {
            Hold(id, advice.Reason);
            lock (_lock)
                if (id == _passedOverId && _clock() < _passedOverUntil) _activeId = 0;
        }
        else if (!IsAllowed(advice.Step))
            ReleaseActiveCraft(id);
        lock (_lock)
            return _activeId == id ? (id, advice.Step) : default;
    }

    internal void ReleaseActiveCraft(long id)
    {
        lock (_lock)
            if (_activeId == id) _activeId = 0;
    }

    internal static bool IsEnabled(ClickItSettings settings)
        => HostGame.IsPoE2 && settings.UseEssenceHelperBridge?.Value == true;

    /// <summary>Whether ClickIt draws the essence prices while EssenceHelper decides.</summary>
    internal static bool ShowsClickItPrices(ClickItSettings settings)
        => IsEnabled(settings) && settings.EssenceHelperOverlay.Value == OverlayClickIt;

    /// <summary>Whether EssenceHelper is loaded and turned on. Null while plugins are still being loaded.</summary>
    internal static bool? IsPluginEnabled(PluginManager? manager)
    {
        try
        {
            if (manager?.Plugins.Any(static wrapper => wrapper.IsEnable
                && wrapper.Plugin?.GetType().FullName == "EssenceHelper.EssenceHelper") == true)
                return true;
            return manager?.AllPluginsLoaded == true ? false : null;
        }
        catch { return null; }
    }

    internal static bool ShowsHiddenEssences(PluginManager? manager)
    {
        try
        {
            foreach (var wrapper in manager?.Plugins ?? [])
                if (wrapper.IsEnable && wrapper.Plugin?.GetType().FullName == "EssenceHelper.EssenceHelper")
                    return DynamicAccess.TryReadBool(wrapper.Plugin, static plugin => plugin.Settings.Display.ShowHiddenEssences.Value, out bool shown) && shown;
        }
        catch { }
        return false;
    }

    internal IReadOnlyList<string>? ReadEssences(long id)
    {
        if (!ShowsClickItPrices(settings) || showsHiddenEssences?.Invoke() != true || !TryConnect(out _, out _))
            return null;
        try { return getPluginBridge()?.GetMethod<Func<long, IReadOnlyList<string>>>("EssenceHelper.GetEssences")?.Invoke(id); }
        catch { return null; }
    }

    internal string? GetWarning()
    {
        lock (_lock)
            return _clock() < _warningUntil ? _warning : null;
    }

    /// <summary>An essence is between two steps, so this is no time to walk away from it.</summary>
    internal bool IsWaiting
    {
        get
        {
            if (!IsEnabled(settings))
                return false;
            lock (_lock)
                return _waitingId != 0 && _clock() < _waitingUntil;
        }
    }

    /// <summary>
    /// Call this on every host tick. Finds out whether EssenceHelper can be used, turns the bridge off when it is gone, and
    /// keeps its prices hidden while ClickIt draws them. EssenceHelper shows them again by itself once this stops.
    /// </summary>
    internal void Update()
    {
        if (!HostGame.IsPoE2)
            return;
        long now = _clock();
        bool wantsPrices = settings.Enable?.Value == true && ShowsClickItPrices(settings);
        if (now < _nextCheckAt && wantsPrices == _blocksPrices)
            return;
        _nextCheckAt = now + CheckEveryMs;

        bool available = TryConnect(out Methods methods, out string problem);
        settings.TransientState.RuntimeCache.EssenceHelperAvailable = available;
        if (available)
        {
            _lostSince = null;
            BlockPrices(methods, wantsPrices);
            return;
        }

        _blocksPrices = false;
        bool stillLoading = isPluginEnabled != null && isPluginEnabled() == null;
        if (stillLoading || !IsEnabled(settings))
        {
            _lostSince = null;
            return;
        }
        _lostSince ??= now;
        if (now - _lostSince < LostGraceMs)
            return;
        _lostSince = null;
        settings.UseEssenceHelperBridge.Value = false;
        Log(0, $"bridge turned off: {problem}");
    }

    private void BlockPrices(Methods methods, bool block)
    {
        if (!block && !_blocksPrices)
            return;
        try
        {
            methods.BlockPrices("ClickIt", block ? null : 0);
            _blocksPrices = block;
        }
        catch { _blocksPrices = false; }
    }

    private bool TryConnect(out Methods methods, out string problem)
    {
        methods = default;
        problem = "EssenceHelper is not enabled and running";
        try
        {
            if (isPluginEnabled != null && isPluginEnabled() != true
                || getPluginBridge() is not { } bridge
                || bridge.GetMethod<Func<int>>("EssenceHelper.InterfaceVersion") is not { } version)
                return false;

            problem = "EssenceHelper and ClickIt versions do not match";
            if (version() != InterfaceVersion
                || bridge.GetMethod<Func<long, (string, string, double?)>>("EssenceHelper.GetAction") is not { } getAction
                || bridge.GetMethod<Func<long, string, int?, int?, int?, bool>>("EssenceHelper.OrbClicked") is not { } orbClicked
                || bridge.GetMethod<Action<string, int?>>("EssenceHelper.BlockPrices") is not { } blockPrices)
                return false;
            methods = new(getAction, orbClicked, blockPrices);
            return true;
        }
        catch { return false; }
    }

    internal Advice Read(LabelOnGround? label)
        => TryGetEntityId(label, out long id) ? Read(id) : new(Step.NotSeen, "the essence cannot be read");

    internal Advice Read(long id)
    {
        lock (_lock)
            if (_unconfirmedArea == AreaRevision && _unconfirmedOrbs.Contains(id))
                return new(Step.Leave, UnconfirmedOrbReason);
        if (!TryConnect(out Methods methods, out string problem))
            return new(Step.Unavailable, problem);
        try
        {
            (string action, string reason, double? profit) = methods.GetAction(id);
            return action switch
            {
                "Exalt" => new(Step.Exalt, reason, profit),
                "Corrupt" => new(Step.Corrupt, reason, profit),
                "Open" => new(Step.Open, reason, profit),
                "Wait" => new(Step.Wait, reason),
                "NotSeen" => new(Step.NotSeen, reason),
                "Leave" => new(Step.Leave, reason, profit),
                _ => new(Step.Unknown, $"EssenceHelper gave an unknown answer: '{action}' ({reason})")
            };
        }
        catch { return new(Step.Unavailable, "EssenceHelper did not answer"); }
    }

    /// <summary>Whether the player lets ClickIt take this step. One that is off is left to the player.</summary>
    internal bool IsAllowed(Step step) => step switch
    {
        Step.Exalt => settings.EssenceHelperExalt.Value,
        Step.Corrupt => settings.EssenceHelperCorrupt.Value,
        Step.Open => settings.EssenceHelperRelease.Value,
        _ => false
    };

    /// <summary>Whether to select the essence now. One that cannot be acted on must not hold up other targets.</summary>
    /// <param name="isOnScreen">One off the screen can be walked to, so that EssenceHelper gets to see it.</param>
    internal bool CanSelect(LabelOnGround label, Func<bool> isOnScreen) => TryGetEntityId(label, out long id) && CanSelect(id, isOnScreen);

    internal bool CanSelect(long id, Func<bool> isOnScreen)
    {
        if (!IsAllowed(Step.Exalt) && !IsAllowed(Step.Corrupt) && !IsAllowed(Step.Open))
            return false;

        Advice advice = Read(id);
        lock (_lock)
        {
            if (advice.Step == Step.Wait)
                (_waitingId, _waitingUntil) = (id, _clock() + WaitingHoldMs);
            else if (_waitingId == id)
                _waitingId = 0;
            if (id == _passedOverId && _clock() < _passedOverUntil)
                return false;
        }

        switch (advice.Step)
        {
            case Step.Wait:
                return false;
            case Step.NotSeen:
                return !isOnScreen();
            case Step.Leave or Step.Unknown or Step.Unavailable:
                Warn(id, advice);
                return false;
            default:
                return IsAllowed(advice.Step);
        }
    }

    /// <summary>
    /// Takes the next step on an essence. Returns false only when it should be opened; any other answer uses up the tick,
    /// so an essence is never opened by falling through to the generic label click. The caller must not let two of these
    /// run at the same time: the decision, the click and the report belong together.
    /// </summary>
    internal bool TryHandle(LabelOnGround label, ClickOrb clickOrb)
        => !TryGetEntityId(label, out long id) || TryHandle(id, clickOrb);

    internal bool TryHandle(long id, ClickOrb clickOrb)
    {
        Advice advice = Read(id);
        Step step = advice.Step;
        string reason = advice.Reason;
        switch (step)
        {
            case Step.Open:
                return !IsAllowed(step);
            case Step.Leave or Step.Unknown or Step.Unavailable:
                Warn(id, advice);
                return true;
            case Step.Exalt or Step.Corrupt:
                if (!IsAllowed(step))
                    return true;
                lock (_lock)
                {
                    if (id == _passedOverId && _clock() < _passedOverUntil)
                        return true;
                }
                string orb = step == Step.Exalt ? LabelActionButtons.ExaltedOrb : LabelActionButtons.VaalOrb;
                int area = AreaRevision;
                bool dispatching = false;
                try
                {
                    if (clickOrb(orb, () => area == AreaRevision && CanStillTake(id, step), () =>
                    {
                        if (!dispatching)
                        {
                            Interlocked.Increment(ref _orbRevision);
                            dispatching = true;
                        }
                    }))
                    {
                        bool needsReview = area == AreaRevision && !ReportClick(id, step);
                        lock (_lock)
                        {
                            _heldId = 0;
                            if (!needsReview && area == AreaRevision)
                                (_activeId, _activeArea) = (id, area);
                            if (needsReview && area == AreaRevision)
                            {
                                if (_unconfirmedArea != area)
                                    _unconfirmedOrbs.Clear();
                                _unconfirmedArea = area;
                                _unconfirmedOrbs.Add(id);
                            }
                        }
                        if (needsReview)
                            Warn(id, new(Step.Leave, UnconfirmedOrbReason));
                        return true;
                    }
                }
                finally { if (dispatching) Interlocked.Increment(ref _orbRevision); }
                reason = $"could not click the {orb}";
                break;
        }

        Hold(id, reason);
        return true;
    }

    /// <summary>Whether a step is still the advice, and still wanted. Checked again right before each click.</summary>
    internal bool CanStillTake(LabelOnGround label, Step step) => TryGetEntityId(label, out long id) && CanStillTake(id, step);

    private bool CanStillTake(long id, Step step) => IsEnabled(settings) && IsAllowed(step) && Read(id).Step == step;

    private bool ReportClick(long id, Step step)
    {
        try
        {
            return TryConnect(out Methods methods, out _)
                && methods.OrbClicked(id, step.ToString(), getClickDelayMs?.Invoke(), null, null);
        }
        catch { return false; }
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
                _heldId = 0;
        }
        if (!passOver)
            return;
        PassOver(id);
        Warn(id, new(Step.Leave, reason));
    }

    private void PassOver(long id)
    {
        lock (_lock)
            (_passedOverId, _passedOverUntil) = (id, _clock() + PassOverMs);
    }

    private void Warn(long id, Advice advice)
    {
        lock (_lock)
        {
            _warning = $"Essence: {advice.Reason}";
            _warningUntil = _clock() + WarningHoldMs;
        }
        Log(id, $"{advice.Step}: {advice.Reason}");
    }

    // Every pass asks about the same essences again, so only changes are worth logging.
    private void Log(long id, string message)
    {
        lock (_lock)
        {
            if (_logged.TryGetValue(id, out string? last) && last == message)
                return;
            if (_logged.Count >= 64)
                _logged.Clear();
            _logged[id] = message;
        }
        log?.Invoke(() => $"[Essence] {id} {message}");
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
