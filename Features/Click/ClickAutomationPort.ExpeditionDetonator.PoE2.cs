namespace ClickIt.Features.Click;

public sealed partial class ClickAutomationPort
{
    private readonly ExpeditionBlastScouting _expeditionScouting = new();
    private sealed record DetonationObservation(ExpeditionPriceOverlay.RouteSite Site, Entity Entity, long Id, bool Dispatched = false);
    private DetonationObservation? _expeditionDetonationObservation;
    private string? _lastDetonationDecision;
    private long _nextExpeditionScoutAt;
    private long _nextExpeditionActivationCheckAt;

    private bool ExpeditionDetonationEnabled()
        => _settings.Enable.Value && _settings.Pricing.ExpeditionPlanValuableRoute && _settings.ClickExpeditionDetonator.Value
            && InputHandler.IsPOEActive(_gameController) && Keyboard.IsHotkeyDown(_settings.ClickLabelKey, Keyboard.IsKeyDown);

    partial void ObserveExpeditionDetonation()
    {
        EntityEventHub hub = EntityEventHub.Instance;
        int area = hub.AreaRevision;
        var published = ExpeditionRoute?.PublishedSite;
        DetonationObservation? observed = Volatile.Read(ref _expeditionDetonationObservation);
        if (observed != null && (observed.Site.Remnants.Area != area || ExpeditionOverlay?.IsDetonatedSite(area, observed.Site.Site.Grid) == true
            || !observed.Dispatched && published != null && published.Site.Grid != observed.Site.Site.Grid))
        {
            Interlocked.CompareExchange(ref _expeditionDetonationObservation, null, observed);
            observed = null;
        }
        long now = Environment.TickCount64;
        if (now < _nextExpeditionActivationCheckAt || ExpeditionOverlay is not { } overlay
            || (observed?.Site ?? published) is not { } site || site.Remnants.Area != area
            || overlay.IsDetonatedSite(area, site.Site.Grid))
            return;
        _nextExpeditionActivationCheckAt = now + 100;
        try
        {
            Entity? activated = FindExpeditionDetonator(site.Site.Grid, activated: true);
            if (activated == null && observed != null)
            {
                // A spent detonator can leave the active entity list before its state is read.
                if (DetonatorMatches(observed.Entity, site.Site.Grid, observed.Entity.Address, observed.Id, activated: true))
                    activated = observed.Entity;
                else if (EntityQueryService.TryGetInvalidEntityById(_gameController, observed.Id, out Entity? retained) && retained != null
                    && DetonatorMatches(retained, site.Site.Grid, retained.Address, observed.Id, activated: true))
                    activated = retained;
            }
            if (activated != null && overlay.ConfirmDetonatedSite(site, activated: true))
            {
                hub.ForgetExpeditionDetonator(area, activated.Id);
                Interlocked.CompareExchange(ref _expeditionDetonationObservation, null, observed);
                ClickAutomationSupport.DebugLog(() => $"[ExpeditionDetonation] Cleared activated detonator at {site.Site.Grid}.");
            }
            else if (observed == null && FindExpeditionDetonator(site.Site.Grid) is { } idle)
                Interlocked.CompareExchange(ref _expeditionDetonationObservation, new(site, idle, idle.Id), null);
        }
        catch { }
    }

    private void ObserveExpeditionBlasts()
    {
        if (Environment.TickCount64 < _nextExpeditionScoutAt || !ExpeditionDetonationEnabled()
            || ExpeditionRoute?.PublishedSite == null)
            return;
        _nextExpeditionScoutAt = Environment.TickCount64 + 250;
        try
        {
            if (ExpeditionRoute.CaptureSite(_settings, _gameController) is { } site
                && ExpeditionOverlay?.CaptureSite(_settings) is { } frame && StableExpeditionFrame(frame))
                _expeditionScouting.Observe(site, frame, ExpeditionRemnantAutomationPolicy.OnlyAboveGoodValue(_settings));
        }
        catch { }
    }

    private bool TryDetonateExpedition(ClickTickContext context, ClickCandidates candidates)
    {
        if (!ExpeditionDetonationEnabled() || ExpeditionOverlay is not { } overlay)
            return false;
        try
        {
            if (ExpeditionRoute?.CaptureCompletedSite(_settings, _gameController) is not { } site
                || site.Site.Placed.IsEmpty || !CanUseExpeditionSite(site.Site.Grid))
                return _expeditionCommitted.HasValue && DetonationDecision("Waiting for a completed route for the committed Expedition.");
            if (overlay.CaptureSite(_settings) is not { } frame || !StableExpeditionFrame(frame))
                return DetonationDecision("Waiting for a settled remnant snapshot.");
            if (_expeditionPlacement != null || _expeditionPlacementBlocked == (site.Remnants.Area, site.Site.Address))
                return DetonationDecision("Waiting for explosive placement confirmation or a fresh click-key hold.");
            _expeditionScouting.Observe(site, frame, ExpeditionRemnantAutomationPolicy.OnlyAboveGoodValue(_settings));
            if (site.Remnants.Remnants.Any(remnant => ExpeditionRemnantAutomationPolicy.ShouldSelectCovered(site, remnant, _settings)))
                return DetonationDecision("Waiting for a covered valuable reward to be selected.");

            bool Published()
            {
                var info = _gameController.IngameState.IngameUi.ExpeditionDetonatorElement?.Info;
                return ExpeditionDetonationEnabled() && _gameController.IngameState.IngameUi.Expedition2Window?.IsVisible == false
                    && ExpeditionRoute?.IsPublishedSite(site, _settings) == true
                    && site.Site.MatchesPlaced(info) && info.RemainingExplosiveCount == site.Site.Remaining;
            }
            if (ReadExpeditionPlacementMode(site.Site) is not bool active)
                return DetonationDecision("Waiting for the detonator's placement mode to be readable.", handled: true);
            if (active)
            {
                DetonationDecision("Exiting explosive placement mode before returning to the detonator.");
                return YieldExpeditionPlacement(site.Site, active, Published);
            }
            if (!_expeditionScouting.Complete(site, frame, ExpeditionRemnantAutomationPolicy.OnlyAboveGoodValue(_settings)))
            {
                if (_expeditionScouting.NextUnchecked(site) is not { } point)
                    return DetonationDecision("No unchecked blast with evidence of a valuable reward at this site.");
                if (!ShouldPreferExpeditionTarget(point, context, candidates, walking: true))
                    return DetonationDecision("Waiting for blast scouting to win walk priority.");
                Entity? player = _gameController.Player;
                if (player == null || !player.IsValid)
                    return DetonationDecision("Waiting for a valid player position to scout the blasts.");
                if (ExpeditionBlastScouting.WithinLoadedRadius(point, player.GridPos, site.Range.Blast))
                {
                    _offscreenPathing?.StopKeyboardMovement();
                    return DetonationDecision($"Waiting for a settled reward check at blast {point}.");
                }
                DetonationDecision($"Approaching unchecked blast {point}.");
                return OffscreenPathing.TryWalkTowardGuardedPosition(point, () => Published()
                    && ReadExpeditionPlacementMode(site.Site) == false, "expedition-blast-scouting",
                    committedInteraction: _expeditionCommitted.HasValue);
            }

            bool StillTravel()
                => Published() && ReadExpeditionPlacementMode(site.Site) == false
                    && overlay.CaptureSite(_settings) is { } current && StableExpeditionFrame(current)
                    && _expeditionScouting.Complete(site, current, ExpeditionRemnantAutomationPolicy.OnlyAboveGoodValue(_settings))
                    && !current.Remnants.Any(remnant => ExpeditionRemnantAutomationPolicy.ShouldSelectCovered(site, remnant, _settings));
            Entity? detonator = FindExpeditionDetonator(site.Site.Grid);
            if (detonator == null)
            {
                DetonationDecision($"Approaching detonator grid {site.Site.Grid} until its entity is available.");
                return ShouldPreferExpeditionTarget(site.Site.Grid, context, candidates, walking: true)
                    && OffscreenPathing.TryWalkTowardGuardedPosition(site.Site.Grid, StillTravel, EntityEventHub.ExpeditionDetonatorPath,
                        committedInteraction: _expeditionCommitted.HasValue);
            }
            if (!ShouldPreferExpeditionTarget(site.Site.Grid, context, candidates))
                return false;
            long address = detonator.Address, id = detonator.Id;
            bool Ready()
            {
                if (!Published() || !DetonatorMatches(detonator, site.Site.Grid, address, id, activated: false)
                    || ExpeditionRoute?.CaptureCompletedSite(_settings, _gameController) is not { } live
                    || live.Site.Grid != site.Site.Grid || !live.Site.Placed.SequenceEqual(site.Site.Placed)
                    || overlay.CaptureSite(_settings) is not { } current || !StableExpeditionFrame(current))
                    return false;
                _expeditionScouting.Observe(live, current, ExpeditionRemnantAutomationPolicy.OnlyAboveGoodValue(_settings));
                return _expeditionScouting.Complete(live, current, ExpeditionRemnantAutomationPolicy.OnlyAboveGoodValue(_settings))
                    && ReadExpeditionPlacementMode(live.Site) == false
                    && !live.Remnants.Remnants.Any(remnant => ExpeditionRemnantAutomationPolicy.ShouldSelectCovered(live, remnant, _settings))
                    && StableExpeditionFrame(current);
            }
            RectangleF window = GameWindowRectResolver.Resolve(_gameController);
            RectangleF virtualScreen = LabelClickPointSearch.GetVirtualScreenBounds();
            Vector2 windowOrigin = new(window.X, window.Y);
            bool Clickable(Vector2 point) => LabelClickPointSearch.IsSafeAutomationPoint(point + windowOrigin, window, virtualScreen)
                && PointIsInClickableArea(point, EntityEventHub.ExpeditionDetonatorPath);
            bool Approach()
                => ShouldPreferExpeditionTarget(site.Site.Grid, context, candidates, walking: true)
                    && OffscreenPathing.TryWalkTowardOffscreenTarget(detonator, targetGuard: () =>
                        DetonatorMatches(detonator, site.Site.Grid, address, id, activated: false) && StillTravel(),
                        committedInteraction: _expeditionCommitted.HasValue);
            if (!TryGetExpeditionDetonatorLabel(context.AllLabels, detonator,
                out LabelOnGround? label, out Element? root, out RectangleF rect)
                || !ClickSafetyPolicy.IsWithinSearchRadius(_settings, detonator)
                || !LabelClickPointSearch.TryResolveViewportClickPoint(rect, window, Clickable, out Vector2 click)
                || !GroundLabelEntityAddresses.IsVisibleLabelFresh(label!))
            {
                DetonationDecision($"Approaching detonator grid {site.Site.Grid} until its label is clickable.");
                return Approach();
            }
            _offscreenPathing?.StopKeyboardMovement();
            bool hoverBlocked = false;
            string failure = "Input was unavailable or the cursor did not settle.";
            bool Check()
            {
                if (!Ready())
                    failure = "The completed route, covered rewards or live detonator changed.";
                else if (!GroundLabelEntityAddresses.IsVisibleLabelFresh(label!) || !ClickSafetyPolicy.IsWithinSearchRadius(_settings, detonator)
                    || !TryGetExpeditionDetonatorLabel(context.AllLabels, detonator, out LabelOnGround? currentLabel, out Element? currentRoot, out RectangleF currentRect)
                    || currentLabel!.Address != label!.Address || currentRoot!.Address != root!.Address
                    || !LabelClickPointSearch.IsPointInsideRect(click, currentRect) || !Clickable(click))
                    failure = $"Detonator label 0x{root!.Address:X} is no longer clickable at {click}.";
                else
                    return true;
                return false;
            }
            bool CheckHover(Element? hovered)
            {
                if (IsInsideElement(hovered, root))
                    return true;
                Element? worldHover = _gameController.IngameState.UIHover;
                if (IsInsideElement(worldHover, root) && (hovered == null || hovered.Address == 0 || IsInsideElement(root, hovered)))
                    return true;
                hoverBlocked = true;
                failure = $"Point {click}, detonator label 0x{root!.Address:X}, label hover 0x{hovered?.Address ?? 0:X}, world hover 0x{worldHover?.Address ?? 0:X}.";
                return false;
            }
            if (LockedInteractionDispatcher.PerformClick(click + windowOrigin, root, _gameController,
                validateSettledHover: CheckHover, canDispatchClick: Check,
                finalDispatchCheck: () => CheckHover(_gameController.IngameState.UIHoverElement)))
            {
                _expeditionCommitted = (site.Remnants.Area, site.Site.Grid);
                Volatile.Write(ref _expeditionDetonationObservation, new(site, detonator, id, Dispatched: true));
                DetonationDecision("Clicked the detonator. Waiting for activation.");
            }
            else
            {
                DetonationDecision(failure);
                if (hoverBlocked)
                    return Approach();
            }
            return true;
        }
        catch (Exception error) { return DetonationDecision($"Detonation check failed: {error.GetType().Name}.", handled: true); }
    }

    private bool DetonationDecision(string reason, bool handled = false)
    {
        ClickDebugPublisher.PublishClickFlowDebugStage("ExpeditionDetonation", reason, MechanicIds.ExpeditionRemnants);
        if (!_settings.DebugMode.Value)
            _lastDetonationDecision = null;
        else if (_lastDetonationDecision != reason)
        {
            _lastDetonationDecision = reason;
            ClickAutomationSupport.DebugLog(() => $"[ExpeditionDetonation] {reason}");
        }
        return handled;
    }

    private static bool StableExpeditionFrame(ExpeditionPriceOverlay.SiteFrame frame)
        => frame.AllTrackedRead && frame.RetainedReseed > 0 && frame.RetainedReseed == EntityEventHub.Instance.RetainedReseedStamp
            && frame.RemnantRevision == EntityEventHub.Instance.ExpeditionRemnantRevision;

    private static Entity? FindExpeditionDetonator(Vector2 grid, bool activated = false)
    {
        Entity? found = null;
        foreach (Entity entity in EntityEventHub.Instance.ExpeditionDetonators.Snapshot())
        {
            try
            {
                if (!DetonatorMatches(entity, grid, entity.Address, entity.Id, activated))
                    continue;
                if (found != null)
                    return null;
                found = entity;
            }
            catch { }
        }
        return found;
    }

    private static bool DetonatorMatches(Entity entity, Vector2 grid, long address, long id, bool activated)
    {
        try
        {
            if (address == 0 || id <= 0 || entity.Address != address || entity.Id != id
                || (activated ? !(Vector2.DistanceSquared(entity.GridPos, grid) <= 9f) : entity.GridPos != grid)
                || !activated && (!entity.IsValid || entity.GetComponent<Targetable>()?.isTargetable != true))
                return false;
            var states = entity.GetComponent<StateMachine>()?.States;
            return states != null && states.Any(state => state?.Name == "activated" && state.Value == (activated ? 1 : 0));
        }
        catch { return false; }
    }

    private static bool TryGetExpeditionDetonatorLabel(IReadOnlyList<LabelOnGround>? labels, Entity detonator,
        out LabelOnGround? label, out Element? root, out RectangleF rect)
    {
        label = null;
        root = null;
        rect = default;
        if (labels == null)
            return false;
        foreach (LabelOnGround candidate in labels)
        {
            try
            {
                if (!DynamicAccess.TryGetLabelItemOnGround(candidate, out Entity? item) || item?.Address != detonator.Address || item.Id != detonator.Id
                    || !DynamicAccess.TryGetDynamicValue(candidate, DynamicAccessProfiles.Label, out object? raw) || raw is not Element element
                    || !element.IsValid || !element.IsVisible || element.Address == 0)
                    continue;
                if (!(DynamicAccess.TryGetChildAtIndex(element, 1, out object? child) && child is Element { IsValid: true, IsVisible: true } button
                    && LabelGeometry.TryGetElementRect(button, out rect)) && !LabelGeometry.TryGetElementRect(element, out rect))
                    continue;
                label = candidate;
                root = element;
                return true;
            }
            catch { }
        }
        return false;
    }
}
