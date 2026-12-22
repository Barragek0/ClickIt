namespace ClickIt.Features.Click;

public sealed partial class ClickAutomationPort
{
    private readonly ExpeditionBlastScouting _expeditionScouting = new();
    private long _nextExpeditionScoutAt;

    private bool ExpeditionDetonationEnabled()
        => _settings.Enable.Value && _settings.Pricing.ExpeditionPlanValuableRoute && _settings.ClickExpeditionDetonator.Value
            && InputHandler.IsPOEActive(_gameController) && Keyboard.IsHotkeyDown(_settings.ClickLabelKey, Keyboard.IsKeyDown);

    private void ObserveExpeditionBlasts()
    {
        if (Environment.TickCount64 < _nextExpeditionScoutAt || ExpeditionOverlay is not { } overlay
            || ExpeditionRoute?.PublishedSite is not { } published || published.Remnants.Area != EntityEventHub.Instance.AreaRevision
            || overlay.IsDetonatedSite(published.Remnants.Area, published.Site.Grid))
            return;
        _nextExpeditionScoutAt = Environment.TickCount64 + 250;
        try
        {
            if (FindExpeditionDetonator(published.Site.Grid, activated: true) != null)
                overlay.ForgetDetonatedSite(published);
            else if (ExpeditionDetonationEnabled() && ExpeditionRoute?.CaptureSite(_settings, _gameController) is { } site
                && overlay.CaptureSite(_settings) is { } frame && StableExpeditionFrame(frame))
                _expeditionScouting.Observe(site, frame);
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
                || site.Site.Placed.IsEmpty || !CanUseExpeditionSite(site.Site.Grid)
                || overlay.CaptureSite(_settings) is not { } frame || !StableExpeditionFrame(frame))
                return false;
            if (_expeditionPlacement != null || _expeditionPlacementBlocked == (site.Remnants.Area, site.Site.Address))
                return false;
            _expeditionScouting.Observe(site, frame);
            if (site.Remnants.Remnants.Any(remnant => ExpeditionRemnantAutomationPolicy.IsCoveredValuable(site, remnant)))
                return false;

            bool Published()
            {
                var info = _gameController.IngameState.IngameUi.ExpeditionDetonatorElement?.Info;
                return ExpeditionDetonationEnabled() && _gameController.IngameState.IngameUi.Expedition2Window?.IsVisible == false
                    && ExpeditionRoute?.IsPublishedSite(site, _settings) == true
                    && site.Site.Matches(info) && info.RemainingExplosiveCount == site.Site.Remaining
                    && info.PlacedExplosiveCount == site.Site.Placed.Length;
            }
            if (ReadExpeditionPlacementMode(site.Site) is not bool active)
                return true;
            if (active)
                return YieldExpeditionPlacement(site.Site, active, Published);
            if (!_expeditionScouting.Complete(site, frame))
            {
                if (_expeditionScouting.NextUnchecked(site) is not { } point || !ShouldPreferExpeditionTarget(point, context, candidates, walking: true))
                    return false;
                Entity? player = _gameController.Player;
                if (player == null || !player.IsValid)
                    return false;
                if (ExpeditionBlastScouting.WithinLoadedRadius(point, player.GridPos, site.Range.Blast))
                {
                    _offscreenPathing?.StopKeyboardMovement();
                    return false;
                }
                return OffscreenPathing.TryWalkTowardGuardedPosition(point, () => Published()
                    && ReadExpeditionPlacementMode(site.Site) == false);
            }

            Entity? detonator = FindExpeditionDetonator(site.Site.Grid);
            if (detonator == null || !ShouldPreferExpeditionTarget(site.Site.Grid, context, candidates))
                return false;
            long address = detonator.Address, id = detonator.Id;
            bool Ready()
            {
                if (!Published() || !DetonatorMatches(detonator, site.Site.Grid, address, id, activated: false)
                    || ExpeditionRoute?.CaptureCompletedSite(_settings, _gameController) is not { } live
                    || live.Site.Grid != site.Site.Grid || !live.Site.Placed.SequenceEqual(site.Site.Placed)
                    || overlay.CaptureSite(_settings) is not { } current || !StableExpeditionFrame(current))
                    return false;
                _expeditionScouting.Observe(live, current);
                return _expeditionScouting.Complete(live, current)
                    && ReadExpeditionPlacementMode(live.Site) == false
                    && !live.Remnants.Remnants.Any(remnant => ExpeditionRemnantAutomationPolicy.IsCoveredValuable(live, remnant))
                    && StableExpeditionFrame(current);
            }
            bool StillTravel()
                => Published() && ReadExpeditionPlacementMode(site.Site) == false
                    && DetonatorMatches(detonator, site.Site.Grid, address, id, activated: false)
                    && overlay.CaptureSite(_settings) is { } current && StableExpeditionFrame(current)
                    && _expeditionScouting.Complete(site, current)
                    && !current.Remnants.Any(remnant => ExpeditionRemnantAutomationPolicy.IsCoveredValuable(site, remnant));
            bool Clickable(Vector2 point) => ClickAutomationSupport.IsClickableInEitherSpace(point, EntityEventHub.ExpeditionDetonatorPath);
            if (!TryGetExpeditionDetonatorLabel(context.AllLabels, detonator,
                out LabelOnGround? label, out Element? root, out RectangleF rect)
                || !ClickSafetyPolicy.IsWithinSearchRadius(_settings, detonator)
                || !LabelClickPointSearch.TryResolveVisibleClickablePoint(rect, rect.Center, [], Clickable, out Vector2 click))
                return ShouldPreferExpeditionTarget(site.Site.Grid, context, candidates, walking: true)
                    && OffscreenPathing.TryWalkTowardOffscreenTarget(detonator, targetGuard: StillTravel);
            _offscreenPathing?.StopKeyboardMovement();
            RectangleF window = GameWindowRectResolver.Resolve(_gameController);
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
                failure = $"Point {click}, detonator label 0x{root!.Address:X}, label hover 0x{hovered?.Address ?? 0:X}, world hover 0x{worldHover?.Address ?? 0:X}.";
                return false;
            }
            if (LockedInteractionDispatcher.PerformClick(click + new Vector2(window.X, window.Y), root, _gameController,
                validateSettledHover: CheckHover, canDispatchClick: Check,
                finalDispatchCheck: () => CheckHover(_gameController.IngameState.UIHoverElement)))
                overlay.ForgetDetonatedSite(site);
            else
                ClickDebugPublisher.PublishClickFlowDebugStage("ExpeditionDetonation", failure, MechanicIds.ExpeditionRemnants);
            return true;
        }
        catch { return true; }
    }

    private static bool StableExpeditionFrame(ExpeditionPriceOverlay.SiteFrame frame)
        => frame.AllTrackedRead && frame.RetainedReseed > 0 && frame.RetainedReseed == EntityEventHub.Instance.RetainedReseedStamp
            && frame.EntityRevision == EntityEventHub.Instance.EntityEventRevision;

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
            if (!entity.IsValid || address == 0 || id <= 0 || entity.Address != address || entity.Id != id || entity.GridPos != grid
                || !activated && entity.GetComponent<Targetable>()?.isTargetable != true)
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
