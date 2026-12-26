namespace ClickIt.Features.Click;

public sealed partial class ClickAutomationPort
{
    internal ExpeditionPriceOverlay? ExpeditionOverlay { get; set; }
    internal ExpeditionRouteOverlay? ExpeditionRoute { get; set; }

    private sealed class ExpeditionPending(int area, long started, Entity? entity = null, string recipeId = "", decimal price = 0m, bool standalone = false)
    {
        internal Entity? Entity { get; } = entity;
        internal long Address { get; } = entity?.Address ?? 0;
        internal long EntityId { get; } = entity?.Id ?? 0;
        internal int Area { get; } = area;
        internal string RecipeId { get; } = recipeId;
        internal decimal Price { get; } = price;
        internal bool Standalone { get; } = standalone;
        internal long Started { get; } = started;
        internal long WindowAddress;
        internal long LastScrollAt;
        internal float LastRowTop = float.NaN;
        internal int UnmovedScrolls;
        internal int Scrolls;
        internal ExpeditionPriceOverlay.Frame? ChosenWindow;
    }

    private ExpeditionPending? _expeditionPending;
    private readonly Dictionary<(long Address, long EntityId), long> _expeditionRetryAfter = [];
    private int _expeditionRetryArea = -1;

    private bool ExpeditionEnabled()
        => _settings.Enable.Value && _settings.ClickExpeditionRemnants.Value && InputHandler.IsPOEActive(_gameController)
            && Keyboard.IsHotkeyDown(_settings.ClickLabelKey, Keyboard.IsKeyDown);

    private bool TryHandleExpeditionRemnant(bool allowNew, ClickTickContext context, ClickCandidates candidates)
    {
        if (!ExpeditionEnabled() || ExpeditionOverlay is not { } overlay)
            return false;
        try
        {
            long now = Environment.TickCount64;
            int area = EntityEventHub.Instance.AreaRevision;
            if (_expeditionRetryArea != area)
            {
                _expeditionRetryArea = area;
                _expeditionRetryAfter.Clear();
            }
            var window = _gameController.IngameState.IngameUi.Expedition2Window;
            bool windowOpen = window != null && window.IsValid && window.IsVisible && window.Address != 0;
            if (windowOpen)
            {
                _offscreenPathing?.StopKeyboardMovement();
                TryConfirmExpeditionPlacement(windowOpen: true);
                if (IsAwaitingExpeditionWindow(area, now))
                    _expeditionBlastWindows.Until = now + 500;
            }
            if (_expeditionPending is { } pending)
            {
                _offscreenPathing?.StopKeyboardMovement();
                if (pending.Area == area && pending.ChosenWindow == null && now - pending.Started <= 15000
                    && (pending.Entity == null || pending.Entity.IsValid && pending.Entity.Address == pending.Address && pending.Entity.Id == pending.EntityId))
                {
                    if (!windowOpen && pending.WindowAddress == 0)
                        return true;
                    if (windowOpen && (pending.WindowAddress == 0 || pending.WindowAddress == window!.Address))
                    {
                        pending.WindowAddress = window!.Address;
                        return TryChooseExpeditionOption(overlay, pending, now);
                    }
                }
                if (pending.Area == area && windowOpen && pending.ChosenWindow is { } chosen
                    && (overlay.CaptureWindow(_settings) is not { } current || ReadMatchingExpeditionOptions(current, window) == null
                        || ExpeditionRemnantAutomationPolicy.SameWindow(chosen, current)))
                    return true;
                if (pending.Area == area && pending.Entity != null && pending.ChosenWindow == null)
                    _expeditionRetryAfter[(pending.Address, pending.EntityId)] = ExpeditionRemnantAutomationPolicy.RetryAt(false, now);
                _expeditionPending = null;
            }
            if (windowOpen)
            {
                if (_settings.ClickExpeditionMostValuableRemnantOption.Value)
                    return TryChooseExpeditionOption(overlay, _expeditionPending = new(area, now) { WindowAddress = window!.Address }, now);
                return true;
            }
            if (IsAwaitingExpeditionWindow(area, now))
                return true;
            if (!allowNew || !context.GroundItemsVisible || _expeditionPlacement != null
                || ExpeditionRemnantAutomationPolicy.YieldsToExpeditionLabel(candidates.NextLabelMechanicId))
                return false;
            ExpeditionPriceOverlay.GroundFrame? ground = overlay.CaptureGround(_settings);
            bool routeMode = _settings.Pricing.ExpeditionPlanValuableRoute;
            bool autoChoose = _settings.ClickExpeditionMostValuableRemnantOption.Value;
            bool goodOnly = _settings.ExpeditionRemnantsGoodValueOnly.Value;
            ExpeditionPriceOverlay.RouteSite? routeSite = routeMode ? ExpeditionRoute?.CaptureCompletedSite(_settings, _gameController) : null;
            if (routeSite != null && !CanUseExpeditionSite(routeSite.Site.Grid))
                routeSite = null;
            if (routeSite != null && ReadExpeditionPlacementMode(routeSite.Site) != false)
            {
                if (routeSite.Remnants.Remnants.Any(remnant => ExpeditionRemnantAutomationPolicy.ShouldSelectCovered(routeSite, remnant, _settings)))
                {
                    _offscreenPathing?.StopKeyboardMovement();
                    ToggleExpeditionPlacement(() => ExpeditionEnabled() && ExpeditionRoute?.CaptureSite(_settings, _gameController) == routeSite,
                        routeSite.Site, active: true);
                    return true;
                }
                return false;
            }
            if (_gameController.IngameState.IngameUi.ExpeditionDetonatorElement?.Info?.IsExplosivePlacementActive == true)
                return false;
            if (ground == null)
                return TryWalkToUnlabelledExpeditionRemnant(overlay, routeSite, null, context, candidates, now);
            var routeRemnants = routeSite?.Remnants.Remnants.ToDictionary(entry => (entry.Address, entry.EntityId));
            ExpeditionRemnantAutomationPolicy.SiteEvidence? sites = null;
            List<ExpeditionRemnantAutomationPolicy.RankedRemnant> ranked = [];
            for (int i = 0; i < ground.Remnants.Length; i++)
            {
                var remnant = ground.Remnants[i];
                if (_expeditionRetryAfter.TryGetValue((remnant.EntityAddress, remnant.EntityId), out long retryAt) && now < retryAt
                    || !ExpeditionRemnantAutomationPolicy.CanOpenReward(remnant.HasSelection, autoChoose, remnant.Offer)
                    || !ExpeditionRemnantAutomationPolicy.MeetsGoodValue(remnant.Offer?.Price, goodOnly, ground.Preferences, ground.Market?.Rates))
                    continue;
                try
                {
                    bool standalone = routeMode && !(routeRemnants != null
                        && routeRemnants.TryGetValue((remnant.EntityAddress, remnant.EntityId), out var routeRemnant)
                        && routeRemnant.Offer == remnant.Offer && ExpeditionRemnantAutomationPolicy.IsCoveredValuable(routeSite!, routeRemnant));
                    if (standalone && (_expeditionCommitted.HasValue
                        || (sites ??= ReadExpeditionSiteEvidence())?.IsStandalone(remnant.Entity.GridPos) != true))
                        continue;
                    float distance = remnant.Entity.DistancePlayer;
                    if (float.IsFinite(distance) && distance >= 0f)
                        ranked.Add(new(i, distance, CandidateRankingEngine.BuildRank(distance,
                            MechanicIds.ExpeditionShatterRemnants, context.MechanicPriorityContext), standalone));
                }
                catch
                {
                    // A stale remnant must not prevent another candidate from being considered.
                }
            }
            ExpeditionRemnantAutomationPolicy.SortCandidates(ranked);
            foreach (var candidate in ranked)
            {
                try
                {
                    var remnant = ground.Remnants[candidate.Index];
                    var offer = remnant.Offer;
                    if (!ShouldPreferExpeditionTarget(candidate.Distance, context, candidates))
                        continue;
                    bool IsCurrent(bool checkSite = true)
                    {
                        if (!ExpeditionEnabled() || _settings.Pricing.ExpeditionPlanValuableRoute != routeMode
                            || _settings.ClickExpeditionMostValuableRemnantOption.Value != autoChoose
                            || _settings.ExpeditionRemnantsGoodValueOnly.Value != goodOnly
                            || _expeditionPlacement != null
                            || EntityEventHub.Instance.AreaRevision != ground.Area
                            || !GroundLabelEntityAddresses.IsVisibleLabelFresh(remnant.Label)
                            || _gameController.IngameState.IngameUi.ExpeditionDetonatorElement?.Info?.IsExplosivePlacementActive == true
                            || _gameController.IngameState.IngameUi.Expedition2Window.IsVisible)
                            return false;
                        var fresh = overlay.CaptureGround(_settings);
                        if (fresh == null || !fresh.Remnants.Any(entry => entry.EntityAddress == remnant.EntityAddress
                            && entry.EntityId == remnant.EntityId && entry.Shape == remnant.Shape && !entry.HasSelection
                            && entry.Offer == offer)
                            || !ExpeditionRemnantOfferReader.MatchesUnselectedShape(_gameController, remnant.Entity, remnant.Shape))
                            return false;
                        if (candidate.Standalone)
                            return !_expeditionCommitted.HasValue && ReadExpeditionSiteEvidence()?.IsStandalone(remnant.Entity.GridPos) == true;
                        if (routeMode && (!IsInPlacedBlast(routeSite!, remnant.Entity) || checkSite && (ExpeditionRoute?.CaptureCompletedSite(_settings, _gameController) is not { } currentSite
                            || !ExpeditionRemnantAutomationPolicy.IsCoveredValuable(currentSite, remnant.EntityAddress,
                                remnant.EntityId, offer?.RecipeId ?? string.Empty, offer?.Price ?? 0m))))
                            return false;
                        return true;
                    }
                    bool hasButton = TryGetRemnantButton(remnant, out Element? button, out RectangleF rect);
                    Vector2 point = rect.Center;
                    if (!hasButton || !ClickSafetyPolicy.IsWithinSearchRadius(_settings, remnant.Entity)
                        || !ClickAutomationSupport.IsClickableInEitherSpace(point, EntityEventHub.ExpeditionRemnantPath))
                    {
                        if (_settings.ClickExpeditionPathfindToRemnants.Value
                            && ShouldPreferExpeditionTarget(candidate.Distance, context, candidates, walking: true)
                            && OffscreenPathing.TryWalkTowardOffscreenTarget(remnant.Entity,
                                targetGuard: () => IsCurrent(false) && _settings.ClickExpeditionPathfindToRemnants.Value))
                            return true;
                        continue;
                    }
                    _offscreenPathing?.StopKeyboardMovement();
                    RectangleF windowRect = GameWindowRectResolver.Resolve(_gameController);
                    Vector2 absolute = point + new Vector2(windowRect.X, windowRect.Y);
                    bool Check()
                    {
                        if (!IsCurrent() || !ClickSafetyPolicy.IsWithinSearchRadius(_settings, remnant.Entity))
                            return false;
                        return TryGetRemnantButton(remnant, out Element? currentButton, out RectangleF currentRect)
                            && currentButton!.Address == button!.Address && LabelClickPointSearch.IsPointInsideRect(point, currentRect)
                            && ClickAutomationSupport.IsClickableInEitherSpace(point, EntityEventHub.ExpeditionRemnantPath);
                    }
                    if (LockedInteractionDispatcher.PerformClick(absolute, button, _gameController,
                        validateSettledHover: hovered => IsInsideElement(hovered, button), canDispatchClick: Check,
                        finalDispatchCheck: () => IsInsideElement(_gameController.IngameState.UIHoverElement, button)))
                    {
                        _expeditionPending = new(ground.Area, now, remnant.Entity, offer?.RecipeId ?? string.Empty, offer?.Price ?? 0m, candidate.Standalone);
                        if (routeSite != null && !candidate.Standalone)
                            _expeditionCommitted = (ground.Area, routeSite.Site.Grid);
                        return true;
                    }
                }
                catch
                {
                    // A disappearing remnant is skipped without blocking the rest of the list.
                }
            }
            return TryWalkToUnlabelledExpeditionRemnant(overlay, routeSite, ground, context, candidates, now);
        }
        catch
        {
            if (_expeditionPending is { Entity: not null, ChosenWindow: null } pending && pending.Area == EntityEventHub.Instance.AreaRevision)
            {
                _expeditionRetryAfter[(pending.Address, pending.EntityId)] = ExpeditionRemnantAutomationPolicy.RetryAt(false, Environment.TickCount64);
                _expeditionPending = null;
            }
            return true;
        }
    }

    private bool TryWalkToUnlabelledExpeditionRemnant(ExpeditionPriceOverlay overlay, ExpeditionPriceOverlay.RouteSite? site,
        ExpeditionPriceOverlay.GroundFrame? ground, ClickTickContext context, ClickCandidates candidates, long now)
    {
        if (!_settings.ClickExpeditionPathfindToRemnants.Value || overlay.CaptureSite(_settings) is not { } frame)
            return false;
        bool autoChoose = _settings.ClickExpeditionMostValuableRemnantOption.Value;
        bool goodOnly = _settings.ExpeditionRemnantsGoodValueOnly.Value;
        var player = _gameController.Player;
        if (player?.IsValid != true) return false;
        Vector2 playerGrid = player.GridPos;
        var labelled = ground?.Remnants.Select(entry => (entry.EntityAddress, entry.EntityId)).ToHashSet();
        ExpeditionRemnantAutomationPolicy.SiteEvidence? evidence = null;
        foreach (var remnant in frame.Remnants.OrderBy(entry => Vector2.DistanceSquared(playerGrid, entry.Grid)))
        {
            try
            {
                if (remnant.Loaded && labelled?.Contains((remnant.Address, remnant.EntityId)) == true
                    || _expeditionRetryAfter.TryGetValue((remnant.Address, remnant.EntityId), out long retryAt) && now < retryAt
                    || !ExpeditionRemnantAutomationPolicy.CanOpenReward(remnant.HasSelection, autoChoose, remnant.Offer)
                    || !ExpeditionRemnantAutomationPolicy.MeetsGoodValue(remnant.Offer?.Price, goodOnly, frame.Preferences, frame.Market.Rates)
                    || !ShouldPreferExpeditionTarget(Vector2.Distance(playerGrid, remnant.Grid), context, candidates, walking: true))
                    continue;
                bool covered = site != null && ExpeditionRemnantAutomationPolicy.IsCoveredValuable(site, remnant);
                if (!covered && (_expeditionCommitted.HasValue
                    || (evidence ??= ReadExpeditionSiteEvidence())?.IsStandalone(remnant.Grid) != true))
                    continue;

                bool Check()
                {
                    if (!ExpeditionEnabled() || !_settings.ClickExpeditionPathfindToRemnants.Value
                        || _settings.ClickExpeditionMostValuableRemnantOption.Value != autoChoose || _expeditionPlacement != null
                        || _settings.ExpeditionRemnantsGoodValueOnly.Value != goodOnly
                        || _gameController.IngameState.IngameUi.Expedition2Window.IsVisible
                        || overlay.CaptureSite(_settings) is not { } current || current.Area != frame.Area
                        || !ReferenceEquals(current.Market, frame.Market)
                        || !current.Remnants.Any(entry => ExpeditionRemnantAutomationPolicy.SameWalkTarget(remnant, entry, autoChoose)))
                        return false;
                    if (remnant.Loaded && (!remnant.Entity.IsValid || remnant.Entity.Address != remnant.Address
                        || remnant.Entity.Id != remnant.EntityId
                        || !ExpeditionRemnantOfferReader.MatchesUnselectedShape(_gameController, remnant.Entity, remnant.Shape)))
                        return false;
                    if (!covered)
                        return !_expeditionCommitted.HasValue && ReadExpeditionSiteEvidence()?.IsStandalone(remnant.Grid) == true;
                    return current.AllTrackedRead && ExpeditionRoute?.CaptureCompletedSite(_settings, _gameController) is { } live
                        && live.Site.Grid == site!.Site.Grid && ExpeditionRemnantAutomationPolicy.IsCoveredValuable(live, remnant)
                        && (!remnant.Loaded || IsInPlacedBlast(live, remnant.Entity));
                }
                bool walking = remnant.Loaded
                    ? OffscreenPathing.TryWalkTowardOffscreenTarget(remnant.Entity, targetGuard: Check)
                    : OffscreenPathing.TryWalkTowardGuardedPosition(remnant.Grid, Check, EntityEventHub.ExpeditionRemnantPath);
                if (walking)
                    return true;
            }
            catch { }
        }
        return false;
    }

    private bool TryChooseExpeditionOption(ExpeditionPriceOverlay overlay, ExpeditionPending pending, long now)
    {
        if (!CanChooseExpeditionOption(pending))
            return true;
        ExpeditionPriceOverlay.Frame? frame = overlay.CaptureWindow(_settings);
        if (!MatchesExpeditionWindow(frame, pending))
            return true;
        var row = frame!.Rows[frame.BestIndex];
        if (!LabelGeometry.TryGetElementRect(row.Element, out RectangleF rect)
            || !LabelGeometry.TryGetElementRect(frame.Viewport, out RectangleF view))
            return true;
        RectangleF windowRect = GameWindowRectResolver.Resolve(_gameController);
        Vector2 offset = new(windowRect.X, windowRect.Y);
        ExpeditionPriceOverlay.Frame? ReadCurrentChoice()
            => CanChooseExpeditionOption(pending) && overlay.CaptureWindow(_settings) is { } fresh
                && ExpeditionRemnantAutomationPolicy.SameWindow(frame, fresh) && MatchesExpeditionWindow(fresh, pending) ? fresh : null;
        int scrollDelta = ExpeditionRemnantAutomationPolicy.ScrollDelta(rect, view);
        if (scrollDelta != 0)
        {
            if (pending.Scrolls >= 12 || now - pending.LastScrollAt < 200)
                return true;
            if (float.IsFinite(pending.LastRowTop) && MathF.Abs(pending.LastRowTop - rect.Top) < 1f)
                pending.UnmovedScrolls++;
            else
                pending.UnmovedScrolls = 0;
            if (pending.UnmovedScrolls >= 3)
                return true;
            Vector2 point = new(view.Right - SystemMath.Min(20f, view.Width / 2f), view.Center.Y);
            bool Check() => ReadCurrentChoice() != null
                && LabelGeometry.TryGetElementRect(frame.Viewport, out RectangleF liveView)
                && LabelClickPointSearch.IsPointInsideRect(point, liveView);
            if (LockedInteractionDispatcher.PerformScroll(point + offset, _gameController, scrollDelta,
                hovered => IsInsideElement(hovered, frame.Viewport), Check,
                () => IsInsideElement(_gameController.IngameState.UIHoverElement, frame.Viewport)))
            {
                pending.LastScrollAt = now;
                pending.LastRowTop = rect.Top;
                pending.Scrolls++;
            }
            return true;
        }
        if (!ExpeditionPriceOverlay.IsInsideViewport(rect, view))
            return true;
        if (!TryGetExpeditionOptionPoint(row.Element, rect, out Vector2 choice)
            || !ClickAutomationSupport.IsClickableInEitherSpace(choice, "Expedition"))
            return true;
        bool CheckChoice()
            => ReadCurrentChoice() is { } fresh && fresh.Rows[fresh.BestIndex].Address == row.Address
                && LabelGeometry.TryGetElementRect(fresh.Viewport, out RectangleF currentView)
                && ExpeditionPriceOverlay.IsInsideViewport(rect, currentView)
                && TryGetExpeditionOptionPoint(row.Element, rect, out Vector2 current)
                && Vector2.DistanceSquared(current, choice) < 1f
                && ClickAutomationSupport.IsClickableInEitherSpace(choice, "Expedition");
        if (LockedInteractionDispatcher.PerformClick(choice + offset, row.Element, _gameController,
            validateSettledHover: hovered => IsInsideElement(hovered, row.Element), canDispatchClick: CheckChoice,
            finalDispatchCheck: () => IsInsideElement(_gameController.IngameState.UIHoverElement, row.Element)))
        {
            pending.ChosenWindow = frame;
            if (pending.Entity != null)
                _expeditionRetryAfter[(pending.Address, pending.EntityId)] = ExpeditionRemnantAutomationPolicy.RetryAt(true, now);
            if (IsAwaitingExpeditionWindow(pending.Area, now))
                _expeditionBlastWindows.Remaining--;
        }
        return true;
    }

    private bool CanChooseExpeditionOption(ExpeditionPending pending)
        => ExpeditionEnabled() && _settings.ClickExpeditionMostValuableRemnantOption.Value
            && (pending.Entity == null || !_settings.Pricing.ExpeditionPlanValuableRoute
            || pending.Standalone && ReadExpeditionSiteEvidence()?.IsStandalone(pending.Entity.GridPos) == true
            || ExpeditionRoute?.CaptureSite(_settings, _gameController) is { } site
                && IsInPlacedBlast(site, pending.Entity)
                && ExpeditionRemnantAutomationPolicy.IsCoveredValuable(site, pending.Address, pending.EntityId, pending.RecipeId, pending.Price));

    private ExpeditionRemnantAutomationPolicy.SiteEvidence? ReadExpeditionSiteEvidence()
    {
        try
        {
            EntityEventHub hub = EntityEventHub.Instance;
            int area = hub.AreaRevision;
            var info = _gameController.IngameState.IngameUi.ExpeditionDetonatorElement?.Info;
            if (info?.IsExplosivePlacementActive == true) return null;
            var detonators = hub.ExpeditionDetonators.Snapshot().Select(entity => entity.GridPos).ToList();
            if (ExpeditionOverlay is { } overlay) detonators.AddRange(overlay.DetonatedSitePositions(area));
            bool grand = info?.TotalExplosiveCount >= 15;
            if (info is { Address: not 0 })
            {
                var nearest = info.DetonatorGridPosition;
                detonators.Add(new(nearest.X, nearest.Y));
                if (info.Encounters is { } encounters)
                    foreach (var encounter in encounters)
                    {
                        var position = encounter.DetonatorGridPosition;
                        detonators.Add(new(position.X, position.Y));
                        grand |= encounter.TotalExplosiveCount >= 15;
                    }
            }
            Vector2[] markers = hub.ExpeditionMarkers.Snapshot().Select(entity => entity.GridPos).ToArray();
            return area == hub.AreaRevision ? new(grand, detonators, markers) : null;
        }
        catch { return null; }
    }

    private bool IsInPlacedBlast(ExpeditionPriceOverlay.RouteSite site, Entity entity)
    {
        try
        {
            var info = _gameController.IngameState.IngameUi.ExpeditionDetonatorElement?.Info;
            if (site.Site.Placed.IsEmpty || !site.Site.MatchesPlaced(info) || info.IsExplosivePlacementActive)
                return false;
            Vector2 grid = entity.GridPos;
            float radius = site.Range.Blast;
            return site.Site.Placed.Any(point => Vector2.DistanceSquared(point, grid) <= radius * radius);
        }
        catch { }
        return false;
    }

    private bool MatchesExpeditionWindow(ExpeditionPriceOverlay.Frame? frame, ExpeditionPending pending)
    {
        return frame != null && frame.Area == pending.Area && frame.WindowAddress == pending.WindowAddress
            && frame.BestIndex >= 0 && frame.BestIndex < frame.Rows.Length && frame.Rows[frame.BestIndex].Price is > 0m
            && ExpeditionRemnantAutomationPolicy.MeetsGoodValue(frame.Rows[frame.BestIndex].Price,
                _settings.ExpeditionOptionGoodValueOnly.Value, frame.Preferences, frame.Market.Rates)
            && ReadMatchingExpeditionOptions(frame, _gameController.IngameState.IngameUi.Expedition2Window) is { } options
            && (pending.Entity == null || pending.Entity.IsValid && pending.Entity.Address == pending.Address && pending.Entity.Id == pending.EntityId
                && ExpeditionRemnantOfferReader.MatchesOpenWindow(pending.Entity, options)
                && ExpeditionRemnantAutomationPolicy.CanSelect(frame.Rows, frame.BestIndex, pending.RecipeId, pending.Price));
    }

    private static IReadOnlyList<Expedition2WindowOption>? ReadMatchingExpeditionOptions(ExpeditionPriceOverlay.Frame frame, Expedition2Window? window)
    {
        if (window is not { IsValid: true, IsVisible: true } || window.Address != frame.WindowAddress
            || window.Options is not { } options || options.Count != frame.Rows.Length)
            return null;
        for (int i = 0; i < options.Count; i++)
            if (options[i] == null || options[i].Address != frame.Rows[i].Address || options[i].Recipe?.Id != frame.Rows[i].RecipeId)
                return null;
        return options;
    }

    private static bool TryGetRemnantButton(ExpeditionPriceOverlay.Remnant remnant, out Element? button, out RectangleF rect)
    {
        button = null;
        rect = default;
        if (!remnant.Entity.IsValid || remnant.Entity.Address != remnant.EntityAddress || remnant.Entity.Id != remnant.EntityId
            || !DynamicAccess.TryGetLabelItemOnGround(remnant.Label, out Entity? current) || current?.Address != remnant.EntityAddress
            || !DynamicAccess.TryGetDynamicValue(remnant.Label, DynamicAccessProfiles.Label, out object? root)
            || root is not Element label || label.Address != remnant.LabelAddress || !label.IsValid || !label.IsVisible
            || !DynamicAccess.TryGetChildAtIndex(label, 0, out object? raw) || raw is not Element child
            || !child.IsValid || !child.IsVisible || child.Address == 0 || !LabelGeometry.TryGetElementRect(child, out rect))
            return false;
        button = child;
        return true;
    }

    private static bool IsInsideElement(Element? hovered, Element? expected)
    {
        if (hovered == null || expected == null || expected.Address == 0)
            return false;
        for (int depth = 0; hovered != null && depth < 24; depth++, hovered = hovered.Parent)
            if (hovered.Address == expected.Address)
                return true;
        return false;
    }

    private static bool TryGetExpeditionOptionPoint(Expedition2WindowOption option, RectangleF row, out Vector2 point)
    {
        point = default;
        long count = option.ChildCount;
        if (!option.IsValid || !LabelGeometry.TryGetElementRect(option, out RectangleF current)
            || current != row || count is < 1 or > 64)
            return false;
        List<RectangleF> blocked = [];
        for (int i = 0; i < count; i++)
        {
            if (!DynamicAccess.TryGetChildAtIndex(option, i, out object? raw) || raw is not Element child)
                return false;
            if (i == 0)
            {
                if (!CollectExpeditionKeywords(child, blocked, 0))
                    return false;
            }
            else if (LabelGeometry.TryGetElementRect(child, out RectangleF icon))
                blocked.Add(icon);
        }
        return LabelClickPointSearch.TryResolveVisibleClickablePoint(row, row.Center, blocked, null, out point);
    }

    private static bool CollectExpeditionKeywords(Element element, List<RectangleF> blocked, int depth)
    {
        if (depth >= 3)
            return true;
        long count = element.ChildCount;
        if (count is < 0 or > 64)
            return false;
        for (int i = 0; i < count; i++)
        {
            if (!DynamicAccess.TryGetChildAtIndex(element, i, out object? raw) || raw is not Element child)
                return false;
            if (LabelGeometry.TryGetElementRect(child, out RectangleF rect) && rect.Width > 1f && rect.Height > 1f)
                blocked.Add(rect);
            if (!CollectExpeditionKeywords(child, blocked, depth + 1))
                return false;
        }
        return true;
    }
}

internal static class ExpeditionRemnantAutomationPolicy
{
    internal static bool OnlyAboveGoodValue(ClickItSettings settings)
        => settings.ClickExpeditionRemnants.Value && (settings.ExpeditionRemnantsGoodValueOnly.Value
            || settings.ClickExpeditionMostValuableRemnantOption.Value && settings.ExpeditionOptionGoodValueOnly.Value);

    internal static bool MeetsGoodValue(decimal? price, bool enabled, PricingPreferences preferences, PriceRates? rates)
        => !enabled || price is > 0m && rates is { } current
            && PriceCurrencyMath.GoodValueThreshold(preferences.ExpeditionGoodValue, current) is decimal threshold && price > threshold;

    internal static bool ShouldSelectCovered(ExpeditionPriceOverlay.RouteSite site, ExpeditionPriceOverlay.SiteRemnant remnant, ClickItSettings settings)
        => IsCoveredValuable(site, remnant)
            && MeetsGoodValue(remnant.Offer?.Price, OnlyAboveGoodValue(settings), site.Remnants.Preferences, site.Remnants.Market.Rates);

    internal sealed record SiteEvidence(bool Grand, IReadOnlyList<Vector2> Detonators, IReadOnlyList<Vector2> Markers)
    {
        // Match AutoExpedition's conservative bounds for a regular site and its nearby dig markers.
        internal bool IsStandalone(Vector2 point)
            => !Grand && point != Vector2.Zero && float.IsFinite(point.X) && float.IsFinite(point.Y)
                && Detonators.All(site => site == Vector2.Zero || Vector2.DistanceSquared(point, site) > ExpeditionPriceOverlay.RegularSiteReachSquared)
                && Markers.All(marker => marker == Vector2.Zero || Vector2.DistanceSquared(point, marker) > 150f * 150f);
    }

    internal static bool YieldsToExpeditionLabel(string? mechanicId)
        => mechanicId == MechanicIds.ExpeditionShatterRemnants || MechanicIds.IsExpeditionChest(mechanicId);

    internal static bool CanOpenReward(bool hasSelection, bool autoChoose, ExpeditionRemnantOfferPolicy.Offer? offer)
        => !hasSelection && (!autoChoose || offer is { Price: > 0m } priced && !string.IsNullOrWhiteSpace(priced.RecipeId));

    internal static bool SameWalkTarget(ExpeditionPriceOverlay.SiteRemnant expected, ExpeditionPriceOverlay.SiteRemnant current, bool autoChoose)
        => current.Address == expected.Address && current.EntityId == expected.EntityId && current.Grid == expected.Grid
            && current.Shape == expected.Shape && current.Offer == expected.Offer && current.Loaded == expected.Loaded
            && CanOpenReward(current.HasSelection, autoChoose, current.Offer);

    internal static bool SameWindow(ExpeditionPriceOverlay.Frame first, ExpeditionPriceOverlay.Frame second)
    {
        if (first.OpenRevision != second.OpenRevision || first.WindowAddress != second.WindowAddress || first.Rows.Length != second.Rows.Length)
            return false;
        for (int i = 0; i < first.Rows.Length; i++)
            if (first.Rows[i].Address != second.Rows[i].Address || first.Rows[i].RecipeId != second.Rows[i].RecipeId)
                return false;
        return true;
    }

    internal static bool IsCoveredValuable(ExpeditionPriceOverlay.RouteSite site, long address, long id, string recipeId, decimal price)
        => site.Remnants.Remnants.Any(remnant => remnant.Address == address && remnant.EntityId == id
            && remnant.Offer is { } offer && offer.RecipeId == recipeId && offer.Price == price && IsCoveredValuable(site, remnant));

    internal static bool IsCoveredValuable(ExpeditionPriceOverlay.RouteSite site, ExpeditionPriceOverlay.SiteRemnant remnant)
    {
        decimal? threshold = PriceCurrencyMath.GoodValueThreshold(site.Remnants.Preferences.ExpeditionGoodValue, site.Remnants.Market.Rates);
        if (!threshold.HasValue || remnant.HasSelection || remnant.Offer is not { } offer || offer.Price <= 0m
            || offer.Price < threshold.Value || site.Site.Placed.IsEmpty)
            return false;
        float radius = site.Range.Blast;
        return ExpeditionPriceOverlay.BelongsToSite(remnant.Grid, site.Site.Grid, site.Sites)
            && site.Site.Placed.Any(point => Vector2.DistanceSquared(point, remnant.Grid) <= radius * radius);
    }

    // The window can close before the server reports the chosen recipe. Never spend the same
    // remnant twice in one area after sending a choice; an unchosen opening may be retried.
    internal static long RetryAt(bool chosen, long now) => chosen ? long.MaxValue : now + 2000;

    internal readonly record struct RankedRemnant(int Index, float Distance, MechanicRank Rank, bool Standalone = false);

    internal static void SortCandidates(List<RankedRemnant> candidates)
        => candidates.Sort(static (left, right) =>
        {
            int rank = CandidateRankingEngine.CompareRanks(left.Rank, right.Rank);
            return rank != 0 ? rank : left.Index.CompareTo(right.Index);
        });

    internal static bool CanSelect(IReadOnlyList<ExpeditionPriceOverlay.Row> rows, int bestIndex, string expectedId, decimal expectedPrice)
    {
        if (bestIndex < 0 || bestIndex >= rows.Count || string.IsNullOrWhiteSpace(expectedId)
            || expectedPrice <= 0m || rows[bestIndex].Price != expectedPrice)
            return false;
        for (int i = 0; i < rows.Count; i++)
            if (rows[i].RecipeId == expectedId && rows[i].Price == expectedPrice)
                return true;
        return false;
    }

    internal static int ScrollDelta(RectangleF row, RectangleF viewport)
    {
        if (row.Height <= 0f || viewport.Height <= 0f || row.Height > viewport.Height)
            return 0;
        return row.Top < viewport.Top ? 120 : row.Bottom > viewport.Bottom ? -120 : 0;
    }
}
