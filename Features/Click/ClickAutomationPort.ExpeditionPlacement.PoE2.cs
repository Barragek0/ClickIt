namespace ClickIt.Features.Click;

public sealed partial class ClickAutomationPort
{
    private static readonly int[][] s_expeditionRemnantControls = [[0], [2, 0], [4, 0, 0]];
    private sealed record PendingExpeditionPlacement(int Area, long Address, Vector2 Grid, ImmutableArray<Vector2> Before, Vector2 Target)
    {
        internal long AwaitingSince = Environment.TickCount64;
    }
    private PendingExpeditionPlacement? _expeditionPlacement;
    private (int Area, int Remaining, long Until) _expeditionBlastWindows;
    private (int Area, long Address)? _expeditionPlacementBlocked;
    private (int Area, long Address, Vector2 Grid, bool Active, Keys Key, bool Win, long At, int Attempts)? _expeditionModeTap;
    private (int Area, long Address, Vector2 Grid, Vector2 Screen) _expeditionAim;
    private int _expeditionAimSample;
    private (int Area, Vector2 Grid)? _expeditionCommitted;

    internal void RetryExpeditionPlacement()
    {
        _expeditionAimSample = 0;
        _expeditionModeTap = null;
        _expeditionPlacementBlocked = null;
    }

    private bool ExpeditionPlacementEnabled()
        => _settings.Enable.Value && _settings.Pricing.ExpeditionPlanValuableRoute && _settings.ClickExpeditionPlaceExplosives.Value
            && InputHandler.IsPOEActive(_gameController) && Keyboard.IsHotkeyDown(_settings.ClickLabelKey, Keyboard.IsKeyDown);

    private bool TryConfirmExpeditionPlacement(bool windowOpen = false)
    {
        if (_expeditionPlacement is not { } pending)
            return false;
        if (pending.Area != EntityEventHub.Instance.AreaRevision)
        {
            _expeditionPlacement = null;
            _expeditionPlacementBlocked = null;
            return false;
        }
        try
        {
            var info = _gameController.IngameState.IngameUi.ExpeditionDetonatorElement?.Info;
            if (info != null && info.Address == pending.Address && info.DetonatorGridPosition.X == pending.Grid.X
                && info.DetonatorGridPosition.Y == pending.Grid.Y && info.PlacedExplosiveGridPositions is { } placed)
            {
                Vector2[] live = placed.Select(point => new Vector2(point.X, point.Y)).ToArray();
                if (info.PlacedExplosiveCount == live.Length && !pending.Before.SequenceEqual(live))
                {
                    _expeditionPlacement = null;
                    if (ExpeditionPlacementPolicy.Confirmed(pending.Before, live, pending.Target))
                    {
                        _expeditionCommitted = (pending.Area, pending.Grid);
                        ExpeditionPlacementStage($"Confirmed explosive {live.Length} at {live[^1]}.", "ExpeditionPlacementConfirmation");
                    }
                    else if (live.Length < pending.Before.Length)
                    {
                        RetryExpeditionPlacement();
                        _expeditionBlastWindows = default;
                        ExpeditionPlacementStage($"The chain shortened from {pending.Before.Length} to {live.Length}. Waiting for a route for the updated chain.", "ExpeditionPlacementConfirmation");
                    }
                    else
                    {
                        _expeditionPlacementBlocked = (pending.Area, pending.Address);
                        ExpeditionPlacementStage($"Expected explosive {pending.Before.Length + 1} at {pending.Target}. The live chain has {live.Length}, ending at {live[^1]}. Release and press the click key to retry.", "ExpeditionPlacementConfirmation");
                    }
                    return true;
                }
            }
        }
        catch { }
        if (windowOpen)
            pending.AwaitingSince = Environment.TickCount64;
        else if (Environment.TickCount64 - pending.AwaitingSince > 2500)
        {
            _expeditionPlacementBlocked = (pending.Area, pending.Address);
            _expeditionPlacement = null;
            ExpeditionPlacementStage($"The game did not confirm explosive {pending.Before.Length + 1} at {pending.Target} within 2500 ms. Release and press the click key to retry.", "ExpeditionPlacementConfirmation");
        }
        return ExpeditionPlacementEnabled();
    }

    private bool IsAwaitingExpeditionWindow(int area, long now)
        => _expeditionBlastWindows.Area == area && _expeditionBlastWindows.Remaining > 0 && now < _expeditionBlastWindows.Until;

    private bool TryPlaceExpeditionExplosive(ClickTickContext context, ClickCandidates candidates)
    {
        if (!_settings.ClickExpeditionPlaceExplosives.Value)
            _expeditionPlacementBlocked = null;
        try { return TryPlaceExpeditionExplosiveCore(context, candidates); }
        catch
        {
            _offscreenPathing?.StopKeyboardMovement();
            return _expeditionCommitted.HasValue;
        }
    }

    private bool TryPlaceExpeditionExplosiveCore(ClickTickContext context, ClickCandidates candidates)
    {
        if (!ExpeditionPlacementEnabled())
            return false;
        if (GameInputSafety.ShouldBlockInput(_gameController, _settings))
        {
            ExpeditionPlacementStage("Input is blocked by the game pause or unavailable pause state.");
            return true;
        }
        if (ExpeditionRoute?.CaptureNext(_settings, _gameController) is not { } next)
        {
            if (_expeditionCommitted == null || !_settings.ClickExpeditionDetonator.Value)
                ExpeditionPlacementStage(ExpeditionRoute?.PlacementStatus ?? "Expedition route planning is unavailable.");
            return false;
        }
        if (!CanUseExpeditionSite(next.Site.Site.Grid))
        {
            ExpeditionPlacementStage("The current route belongs to a different detonator than the committed Expedition.");
            return false;
        }
        if (ReadExpeditionPlacementMode(next.Site.Site) is not bool active)
        {
            ExpeditionPlacementStage("The current detonator's placement mode is unavailable.");
            return true;
        }
        if (_expeditionModeTap is { } tapped && tapped.Active != active)
            _expeditionModeTap = null;
        int area = EntityEventHub.Instance.AreaRevision;
        if (_expeditionPlacementBlocked is { } blocked && blocked.Area != area)
            _expeditionPlacementBlocked = null;
        if (_expeditionPlacementBlocked == (area, next.Site.Site.Address))
        {
            ExpeditionPlacementStage("Placement is paused for this hold after a confirmation failure.");
            return YieldExpeditionPlacement(next.Site.Site, active, ExpeditionPlacementEnabled);
        }
        bool Current()
        {
            var current = ExpeditionRoute?.CaptureNext(_settings, _gameController);
            return ExpeditionPlacementEnabled() && _gameController.IngameState.IngameUi.Expedition2Window?.IsVisible == false
                && current is { } live && live.Site.Site.Address == next.Site.Site.Address
                && live.Grid == next.Grid && live.Site.Site.Placed.SequenceEqual(next.Site.Site.Placed);
        }

        if (PriceCurrencyMath.GoodValueThreshold(next.Site.Remnants.Preferences.ExpeditionGoodValue, next.Site.Remnants.Market.Rates) is not decimal threshold)
            return YieldExpeditionPlacement(next.Site.Site, active, Current);
        float blast = next.Site.Range.Blast;
        var expected = next.Site.Remnants.Remnants.Where(remnant => NeedsLandingVerification(next.Site, remnant, next.Grid, threshold)).ToArray();
        var unloaded = expected.FirstOrDefault(remnant => !remnant.Loaded);
        if (unloaded.EntityId > 0)
        {
            if (!ShouldPreferExpeditionTarget(unloaded.Grid, context, candidates, walking: true))
                return YieldExpeditionPlacement(next.Site.Site, active, Current);
            return ApproachRememberedExpeditionRemnant(next.Site, unloaded, Current);
        }

        Vector2 ProjectAim(Vector2 cell) => next.Camera.WorldToScreen(
            _gameController.IngameState.Data.ToWorldWithTerrainHeight(cell + new Vector2(0.5f)));
        bool CanAimAt(Vector2 point) => PointIsInClickableArea(point, "Expedition");
        Vector2 screen = ProjectAim(next.Grid);
        if (!float.IsFinite(screen.X) || !float.IsFinite(screen.Y))
            return active;
        if (_expeditionAim.Area != area || _expeditionAim.Address != next.Site.Site.Address
            || _expeditionAim.Grid != next.Grid || Vector2.DistanceSquared(_expeditionAim.Screen, screen) > 16f)
            (_expeditionAim, _expeditionAimSample) = ((area, next.Site.Site.Address, next.Grid, screen), 0);
        int probeCount = expected.Length == 0 ? 9 : ExpeditionPlacementPolicy.CoverageProbeCount;
        bool canAim = CanAimAt(screen);
        Vector2 anchor = next.Site.Site.Placed.IsEmpty ? next.Site.Site.Grid : next.Site.Site.Placed[^1];
        bool WithinRange()
        {
            Entity? player = _gameController.Player;
            return player?.IsValid == true && ExpeditionPlacementPolicy.WithinModeRange(player.GridPos, anchor);
        }
        var step = ExpeditionPlacementPolicy.NextStep(active, canAim, WithinRange());
        if (!ShouldPreferExpeditionTarget(step == ExpeditionPlacementPolicy.Step.ApproachChain ? anchor : next.Grid, context, candidates,
            walking: !canAim || step == ExpeditionPlacementPolicy.Step.ApproachChain))
            return YieldExpeditionPlacement(next.Site.Site, active, Current);
        bool WalkGuard()
        {
            var ui = _gameController.IngameState.IngameUi;
            var info = ui.ExpeditionDetonatorElement?.Info;
            return ExpeditionPlacementEnabled() && ExpeditionRoute?.IsPublishedNext(next.Site, next.Grid, _settings) == true
                && ui.Expedition2Window?.IsVisible == false && next.Site.Site.Matches(info)
                && !info.IsExplosivePlacementActive && info.PlacedExplosiveCount == next.Site.Site.Placed.Length;
        }
        if (step == ExpeditionPlacementPolicy.Step.Toggle)
        {
            _offscreenPathing?.StopKeyboardMovement();
            if (!ToggleExpeditionPlacement(Current, next.Site.Site, active))
                ExpeditionPlacementStage("Waiting for the explosive placement key and mode confirmation.");
            return true;
        }
        if (step == ExpeditionPlacementPolicy.Step.ApproachChain)
            return OffscreenPathing.TryWalkTowardGuardedPosition(anchor, () => WalkGuard() && !WithinRange());
        if (step == ExpeditionPlacementPolicy.Step.WalkToPlacement)
            return OffscreenPathing.TryWalkTowardGuardedPosition(next.Grid, () => WalkGuard() && !CanAimAt(ProjectAim(next.Grid)));
        if (_expeditionAimSample >= probeCount)
        {
            ExpeditionPlacementStage($"No safe aim for {next.Grid} after {probeCount} probes. Move the camera or release and press the click key to retry.");
            return YieldExpeditionPlacement(next.Site.Site, active, Current);
        }
        _offscreenPathing?.StopKeyboardMovement();
        Vector2 aimCell;
        do
        {
            if (_expeditionAimSample >= probeCount)
                return YieldExpeditionPlacement(next.Site.Site, active, Current);
            aimCell = ExpeditionPlacementPolicy.AimCell(next.Grid, _expeditionAimSample++, expected.Length > 0);
        }
        while (!next.Site.IsOutsidePlacementExclusions(aimCell)
            || !ExpeditionPlacementPolicy.MatchesLanding(next.Grid, aimCell, expected, blast)
            || !CanAimAt(screen = ProjectAim(aimCell)));
        RectangleF gameWindow = GameWindowRectResolver.Resolve(_gameController);
        string failure = "The placement cursor, UI or route changed before dispatch.";
        bool waitingForHighlight = false;
        Vector2 accepted = default;
        bool CheckLanding()
        {
            waitingForHighlight = false;
            if (ReadExpeditionPlacementMode(next.Site.Site) != true || FindExpeditionIndicator() is not { } indicator)
            {
                failure = "Waiting for the game's placement indicator.";
                return false;
            }
            Vector2 landing = indicator.GridPos;
            Vector2 cell = new(MathF.Floor(landing.X), MathF.Floor(landing.Y));
            if (!ExpeditionPlacementPolicy.MatchesLanding(next.Grid, cell, expected, blast))
            {
                failure = $"Placement indicator at {landing} does not cover the planned targets or reach the planned bridge.";
                return false;
            }
            if (!next.Site.IsOutsidePlacementExclusions(cell) || !ExpeditionValuableRoutePlanner.Spaced(cell, next.Site.Site.Placed))
                failure = $"Landing {cell} is inside a placement exclusion or too close to an existing explosive.";
            else if (!IndicatorAllowsLanding(indicator))
                failure = $"The game reports a blocked or unreadable indicator at {landing}."
                    + (next.Site.PlacementVolumes.IsDefault ? " The site's no-placement volumes could not be read." : "");
            else if (!ExpectedExpeditionRemnantsLit(expected, out string reason))
            {
                waitingForHighlight = true;
                failure = $"Landing {cell}: {reason}";
            }
            else
            {
                accepted = cell;
                return CanAimAt(screen);
            }
            return false;
        }
        bool WorldHover()
        {
            var state = _gameController.IngameState;
            Element? hovered = state.UIHover;
            if (hovered == null || hovered.Address == 0 || hovered.IsValid && (!hovered.IsVisible || hovered.Parent == null))
                return true;
            var ui = state.IngameUi;
            if (hovered.IsValid && (ui.ChatTitlePanel is { IsValid: true, IsVisible: false } && IsInsideElement(hovered, ui.ChatPanel)
                || IsExpeditionRemnantDecoration(hovered, screen, context.AllLabels)))
                return true;
            LabelGeometry.TryGetElementRect(hovered, out RectangleF rect);
            failure = $"Placement hover {hovered.GetType().Name} 0x{hovered.Address:X} at {rect}, "
                + $"parent 0x{hovered.Parent?.Address ?? 0:X}, label hover 0x{state.UIHoverElement?.Address ?? 0:X}.";
            return false;
        }
        bool WaitForLanding()
        {
            long deadline = Environment.TickCount64 + 150;
            do
            {
                if (!Current() || !WorldHover())
                    return false;
                if (CheckLanding())
                    return true;
                if (!waitingForHighlight || Environment.TickCount64 >= deadline)
                    return false;
                ClickPipelineTiming.Sleep(10);
            } while (true);
        }
        if (LockedInteractionDispatcher.PerformClick(screen + new Vector2(gameWindow.X, gameWindow.Y), null, _gameController,
            validateSettledHover: _ => WaitForLanding(), canDispatchClick: () => Current() && ReadExpeditionPlacementMode(next.Site.Site) == true,
            finalDispatchCheck: () => CheckLanding() && WorldHover()))
        {
            _expeditionPlacement = new(area, next.Site.Site.Address, next.Site.Site.Grid, next.Site.Site.Placed, accepted);
            _expeditionBlastWindows = (area, next.Site.Remnants.Remnants.Count(remnant => !remnant.HasSelection
                && Vector2.DistanceSquared(remnant.Grid, accepted) <= blast * blast
                && ExpeditionPriceOverlay.BelongsToSite(remnant.Grid, next.Site.Site.Grid, next.Site.Sites)), Environment.TickCount64 + 500);
            ExpeditionPlacementStage($"Clicked landing {accepted} for planned {next.Grid} with {expected.Length} expected remnants highlighted.");
        }
        else
            ExpeditionPlacementStage($"Probe {_expeditionAimSample}/{probeCount} at {screen} from {aimCell} for {next.Grid}. {failure}");
        return true;
    }

    private void ExpeditionPlacementStage(string message, string stage = "ExpeditionPlacement")
    {
        ClickDebugPublisher.PublishClickFlowDebugStage(stage, message, MechanicIds.ExpeditionRemnants);
        if (_settings.DebugMode.Value) ClickAutomationSupport.DebugLog($"[{stage}] {message}");
    }

    private static bool IsExpeditionRemnantDecoration(Element hovered, Vector2 screen, IReadOnlyList<LabelOnGround>? labels)
    {
        if (labels == null)
            return false;
        foreach (var candidate in labels)
        {
            if (!DynamicAccess.TryGetDynamicValue(candidate, DynamicAccessProfiles.Label, out object? raw) || raw is not Element label
                || !label.IsValid || !label.IsVisible || !IsInsideElement(hovered, label))
                continue;
            if (!DynamicAccess.TryGetLabelItemOnGround(candidate, out Entity? entity) || entity?.IsValid != true
                || entity.Path?.StartsWith(EntityEventHub.ExpeditionRemnantPath, StringComparison.OrdinalIgnoreCase) != true)
                return false;
            foreach (int[] path in s_expeditionRemnantControls)
            {
                Element? control = label;
                foreach (int index in path)
                {
                    if (index >= control.ChildCount)
                    {
                        control = null;
                        break;
                    }
                    if (!DynamicAccess.TryGetChildAtIndex(control, index, out object? child)
                        || child is not Element element || !element.IsValid || element.Address == 0)
                        return false;
                    control = element;
                }
                if (control is { IsVisible: true } && (IsInsideElement(hovered, control)
                    || !LabelGeometry.TryGetElementRect(control, out RectangleF rect)
                    || LabelClickPointSearch.IsPointInsideRect(screen, rect)))
                    return false;
            }
            return true;
        }
        return false;
    }

    private bool ShouldPreferExpeditionTarget(Vector2 target, ClickTickContext context, ClickCandidates candidates, bool walking = false)
        => _gameController.Player is { IsValid: true } player
            && ShouldPreferExpeditionTarget(Vector2.Distance(player.GridPos, target), context, candidates, walking);

    private bool ShouldPreferExpeditionTarget(float distance, ClickTickContext context, ClickCandidates candidates, bool walking = false)
        => float.IsFinite(distance) && distance >= 0f && (_expeditionCommitted.HasValue
            || (!walking || _settings.PrioritizeOnscreenClickableMechanicsOverPathfinding?.Value != true
                || candidates.NextLabel == null && context.NextShrine == null && candidates.LostShipment == null
                    && candidates.SettlersOre == null && candidates.CursedCurrency == null)
            && CandidateRankingEngine.ShouldPreferWalkTarget(MechanicIds.ExpeditionShatterRemnants,
                distance, context, candidates, LabelInteraction, yieldToCloser: true));

    private bool CanUseExpeditionSite(Vector2 grid)
        => _expeditionCommitted is not { } committed || committed.Grid == grid;

    private void UpdateExpeditionCommitment()
    {
        if (_expeditionCommitted is not { } committed)
            return;
        bool detonated = ExpeditionOverlay?.IsDetonatedSite(committed.Area, committed.Grid) == true;
        if (detonated)
            CancelOffscreenPathingState();
        if (committed.Area != EntityEventHub.Instance.AreaRevision || !_settings.Pricing.ExpeditionPlanValuableRoute
            || !_settings.ClickExpeditionPlaceExplosives.Value && !_settings.ClickExpeditionRemnants.Value && !_settings.ClickExpeditionDetonator.Value
            || detonated
            || !_settings.ClickExpeditionDetonator.Value
                && ExpeditionRoute?.CaptureCompletedSite(_settings, _gameController) is { } site
                && site.Site.Grid == committed.Grid && (!_settings.ClickExpeditionRemnants.Value
                    || !site.Remnants.Remnants.Any(remnant => ExpeditionRemnantAutomationPolicy.ShouldSelectCovered(site, remnant, _settings))))
            _expeditionCommitted = null;
    }

    private bool YieldExpeditionPlacement(ExpeditionPriceOverlay.Detonator site, bool active, Func<bool> current)
    {
        _offscreenPathing?.StopKeyboardMovement();
        if (active)
            ToggleExpeditionPlacement(current, site, active);
        return active;
    }

    private bool? ReadExpeditionPlacementMode(ExpeditionPriceOverlay.Detonator site)
    {
        var info = _gameController.IngameState.IngameUi.ExpeditionDetonatorElement?.Info;
        return site.Matches(info) ? info.IsExplosivePlacementActive : null;
    }

    private bool ToggleExpeditionPlacement(Func<bool> current, ExpeditionPriceOverlay.Detonator site, bool active)
    {
        int area = EntityEventHub.Instance.AreaRevision;
        long now = Environment.TickCount64;
        var hotkey = _settings.ExpeditionPlacementKey;
        Keys chord = hotkey?.Value?.Key ?? Keys.None;
        Keys key = chord & Keys.KeyCode;
        bool win = hotkey?.Value?.Win == true;
        bool KeyReady() => ExpeditionPlacementPolicy.IsUsableKey(key) && !Keyboard.IsKeyDown(key)
            && ((chord & Keys.Shift) != 0 || !Keyboard.IsKeyDown(Keys.ShiftKey))
            && ((chord & Keys.Control) != 0 || !Keyboard.IsKeyDown(Keys.ControlKey))
            && ((chord & Keys.Alt) != 0 || !Keyboard.IsKeyDown(Keys.Menu))
            && (win || !Keyboard.IsKeyDown(Keys.LWin) && !Keyboard.IsKeyDown(Keys.RWin));
        if (!KeyReady())
            return false;
        int attempts = 0;
        if (_expeditionModeTap is { } pending && pending.Area == area && pending.Address == site.Address && pending.Grid == site.Grid
            && pending.Active == active && pending.Key == chord && pending.Win == win)
        {
            if (now < pending.At || now - pending.At < 1000 || pending.Attempts >= 3)
                return false;
            attempts = pending.Attempts;
        }
        bool sent = false;
        _inputHandler.TryDispatchInput(() =>
        {
            if (!current() || _gameController.IngameState.IngameUi.Expedition2Window?.IsVisible != false
                || !_inputHandler.CanClick(_gameController) || ReadExpeditionPlacementMode(site) != active
                || !ReferenceEquals(hotkey, _settings.ExpeditionPlacementKey)
                || hotkey?.Value?.Key != chord || (hotkey?.Value?.Win == true) != win || !KeyReady())
                return;
            Keyboard.KeyPressHotkey(hotkey, 20);
            sent = true;
        });
        if (sent)
            _expeditionModeTap = (area, site.Address, site.Grid, active, chord, win, now, attempts + 1);
        return sent;
    }

    private static Entity? FindExpeditionIndicator()
    {
        Entity? found = null, fallback = null;
        bool ambiguousFallback = false;
        foreach (Entity entity in EntityEventHub.Instance.ExpeditionIndicators.Snapshot())
        {
            try
            {
                if (!entity.IsValid || entity.Address == 0 || entity.Id <= 0)
                    continue;
                if (!string.IsNullOrWhiteSpace(ExpeditionIndicatorAnimation(entity)))
                {
                    if (found != null)
                        return null;
                    found = entity;
                }
                else if (entity.GetComponent<StateMachine>()?.States?.Any(state => state?.Name == "blocked") == true)
                {
                    ambiguousFallback |= fallback != null;
                    fallback = entity;
                }
            }
            catch { }
        }
        return found ?? (ambiguousFallback ? null : fallback);
    }

    private static bool IndicatorAllowsLanding(Entity indicator)
    {
        try
        {
            string? animation = ExpeditionIndicatorAnimation(indicator);
            long? blocked = null;
            var states = indicator.GetComponent<StateMachine>()?.States;
            if (states != null)
                for (int i = 0; i < states.Count; i++)
                    if (states[i]?.Name == "blocked")
                    {
                        blocked = states[i].Value;
                        break;
                    }
            return ExpeditionPlacementPolicy.AllowsLanding(animation, blocked);
        }
        catch { return false; }
    }

    private static string? ExpeditionIndicatorAnimation(Entity indicator)
    {
        try { return indicator.GetComponent<Animated>()?.MiscAnimated?.AOFile; }
        catch { return null; }
    }

    private static bool ExpectedExpeditionRemnantsLit(ExpeditionPriceOverlay.SiteRemnant[] expected, out string reason)
    {
        reason = string.Empty;
        foreach (var remnant in expected)
        {
            try
            {
                if (!remnant.Loaded || !remnant.Entity.IsValid || remnant.Entity.Address != remnant.Address || remnant.Entity.Id != remnant.EntityId
                    || remnant.Entity.GridPos != remnant.Grid)
                {
                    reason = $"Remnant {remnant.EntityId} at {remnant.Grid} is unloaded or changed identity or position.";
                    return false;
                }
                var states = remnant.Entity.GetComponent<StateMachine>()?.States;
                if (!ExpeditionPlacementPolicy.RemnantHighlighted(states))
                {
                    reason = $"Remnant {remnant.EntityId} at {remnant.Grid} has no confirmed highlight (states: "
                        + (states == null ? "unreadable" : string.Join(", ", states.Where(state => state != null).Select(state => $"{state.Name}={state.Value}"))) + ").";
                    return false;
                }
            }
            catch { reason = $"Remnant {remnant.EntityId} at {remnant.Grid} could not be read."; return false; }
        }
        return true;
    }

    private static bool NeedsLandingVerification(ExpeditionPriceOverlay.RouteSite site, ExpeditionPriceOverlay.SiteRemnant remnant,
        Vector2 target, decimal threshold)
    {
        float radiusSquared = site.Range.Blast * site.Range.Blast;
        return remnant.Offer is { Price: > 0m } offer && offer.Price >= threshold
            && ExpeditionPriceOverlay.BelongsToSite(remnant.Grid, site.Site.Grid, site.Sites)
            && Vector2.DistanceSquared(remnant.Grid, target) <= radiusSquared
            && !site.Site.Placed.Any(point => Vector2.DistanceSquared(point, remnant.Grid) <= radiusSquared);
    }

    private bool ApproachRememberedExpeditionRemnant(ExpeditionPriceOverlay.RouteSite site,
        ExpeditionPriceOverlay.SiteRemnant remnant, Func<bool> stillWanted)
    {
        bool Current()
        {
            return stillWanted() && ExpeditionRoute?.IsPublishedSite(site, _settings) == true
                && _gameController.IngameState.IngameUi.Expedition2Window?.IsVisible == false
                && ReadExpeditionPlacementMode(site.Site).HasValue;
        }
        if (ReadExpeditionPlacementMode(site.Site) is not bool active)
            return true;
        if (active)
            return YieldExpeditionPlacement(site.Site, active, Current);
        return OffscreenPathing.TryWalkTowardGuardedPosition(remnant.Grid, () => Current()
            && ReadExpeditionPlacementMode(site.Site) == false);
    }
}

internal static class ExpeditionPlacementPolicy
{
    internal const int CoverageProbeCount = 17;
    internal static bool RemnantHighlighted(IList<StateMachineState>? states)
        => states != null && states.AsValueEnumerable().Any(state => state != null
            && (state.Name == "in_placing_range" || state.Name == "glow_epk") && state.Value == 1);
    internal enum Step { Toggle, ApproachChain, WalkToPlacement, Aim }

    internal static Step NextStep(bool placementActive, bool canAim, bool withinRange)
        => placementActive ? canAim ? Step.Aim : Step.Toggle
            : !canAim ? Step.WalkToPlacement : withinRange ? Step.Toggle : Step.ApproachChain;

    internal static bool WithinModeRange(Vector2 player, Vector2 anchor)
        => player != Vector2.Zero && anchor != Vector2.Zero && float.IsFinite(player.X) && float.IsFinite(player.Y)
            && player.X >= 0 && player.Y >= 0 && anchor.X >= 0 && anchor.Y >= 0
            && float.IsFinite(anchor.X) && float.IsFinite(anchor.Y) && Vector2.DistanceSquared(player, anchor) < 175f * 175f;

    internal static bool IsUsableKey(Keys key)
        => key is not (Keys.None or Keys.LButton or Keys.RButton or Keys.MButton or Keys.XButton1 or Keys.XButton2
            or Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey or Keys.ControlKey or Keys.LControlKey or Keys.RControlKey
            or Keys.Menu or Keys.LMenu or Keys.RMenu or Keys.LWin or Keys.RWin);

    internal static bool Confirmed(IReadOnlyList<Vector2> before, IReadOnlyList<Vector2> after, Vector2 target)
        => after.Count == before.Count + 1 && before.SequenceEqual(after.Take(before.Count)) && SameCell(after[^1], target);

    internal static bool SameCell(Vector2 first, Vector2 second)
        => float.IsFinite(first.X) && float.IsFinite(first.Y) && float.IsFinite(second.X) && float.IsFinite(second.Y)
            && MathF.Round(first.X) == MathF.Round(second.X) && MathF.Round(first.Y) == MathF.Round(second.Y);

    internal static Vector2 AimCell(Vector2 cell, int sample, bool hasTargets)
    {
        if (sample == 0)
            return cell;
        int index = (sample - 1) % 8;
        if (index >= 4)
            index++;
        int spacing = !hasTargets ? 1 : sample <= 8 ? 4 : 12;
        return cell + new Vector2(index % 3 - 1, index / 3 - 1) * spacing;
    }

    internal static bool MatchesLanding(Vector2 target, Vector2 cell, ExpeditionPriceOverlay.SiteRemnant[] expected, float radius)
        => cell != Vector2.Zero && cell.X >= 0f && cell.Y >= 0f && float.IsFinite(cell.X) && float.IsFinite(cell.Y)
            && (expected.Length == 0 ? Vector2.DistanceSquared(target, cell) <= 4f
                : expected.All(remnant => Vector2.DistanceSquared(cell, remnant.Grid) <= radius * radius));

    internal static bool AllowsLanding(string? animation, long? blocked)
        => blocked is null or 0
            && (!string.IsNullOrWhiteSpace(animation) ? !animation.EndsWith("_fail.ao", StringComparison.OrdinalIgnoreCase) : blocked == 0);
}
