namespace ClickIt.Features.Click;

// A placed blast is checked while the player is close enough for its entire radius to be streamed in.
internal sealed class ExpeditionBlastScouting
{
    private const float LoadedRadius = 160f;
    // Keep only framework values here so restoring a checkpoint cannot retain an unloaded plugin assembly.
    internal const string CheckpointSlot = "ClickIt.PoE2.ExpeditionBlastScouting.v1";
    private readonly Lock _gate = new();
    private readonly HashSet<Vector2> _checked = [];
    private readonly Dictionary<Vector2, (long At, long Reseed)> _nearSince = [];
    private int _area = -1;
    private Vector2 _detonator;
    private PricingPreferences? _preferences;
    private PricingSnapshot? _market;
    private float _radius;
    private bool _sawValuable;
    private bool _onlyAbove;
    private string? _checkpointKey;

    internal void Observe(ExpeditionPriceOverlay.RouteSite site, ExpeditionPriceOverlay.SiteFrame frame, bool onlyAbove = false)
    {
        lock (_gate)
            ObserveCore(site, frame, onlyAbove);
    }

    private void ObserveCore(ExpeditionPriceOverlay.RouteSite site, ExpeditionPriceOverlay.SiteFrame frame, bool onlyAbove)
    {
        decimal? threshold = PriceCurrencyMath.GoodValueThreshold(frame.Preferences.ExpeditionGoodValue, frame.Market.Rates);
        if (!frame.AllTrackedRead || frame.RetainedReseed <= 0 || !threshold.HasValue || frame.Area != site.Remnants.Area
            || frame.Preferences != site.Remnants.Preferences || !ReferenceEquals(frame.Market, site.Remnants.Market))
        {
            _nearSince.Clear();
            return;
        }
        if (_area != frame.Area || _detonator != site.Site.Grid || _preferences != frame.Preferences
            || !ReferenceEquals(_market, frame.Market) || _radius != site.Range.Blast || _onlyAbove != onlyAbove)
        {
            _checked.Clear();
            _nearSince.Clear();
            (_area, _detonator, _preferences, _market, _radius, _sawValuable) =
                (frame.Area, site.Site.Grid, frame.Preferences, frame.Market, site.Range.Blast, false);
            _onlyAbove = onlyAbove;
            _checkpointKey = site.AreaHash > 0 && site.DataAddress > 0
                ? FormattableString.Invariant($"{site.AreaHash}:{site.DataAddress}:{_detonator.X}:{_detonator.Y}:{_radius:R}:{threshold.Value}:{onlyAbove}:{frame.Market.Market.Provider}:{frame.Market.FetchedAt.UtcTicks}:{frame.Market.Market.League}")
                : null;
            if (_checkpointKey != null
                && AppDomain.CurrentDomain.GetData(CheckpointSlot) is ValueTuple<string, Vector2[], Vector2[], Vector2[], bool> saved
                && saved.Item1 == _checkpointKey && saved.Item2.SequenceEqual(site.Sites)
                && saved.Item3.SequenceEqual(site.Site.Placed.Take(saved.Item3.Length)))
            {
                _checked.UnionWith(saved.Item4);
                _sawValuable = saved.Item5;
            }
        }
        int previousCount = _checked.Count;
        bool sawValuable = _sawValuable;
        _checked.IntersectWith(site.Site.Placed);
        bool changed = _checked.Count != previousCount;
        foreach (Vector2 removed in _nearSince.Keys.Where(point => !site.Site.Placed.Contains(point)).ToArray())
            _nearSince.Remove(removed);
        float radiusSquared = _radius * _radius;
        foreach (Vector2 point in site.Site.Placed)
        {
            bool unselected = false;
            foreach (var remnant in frame.Remnants)
            {
                if (remnant.Offer is not { } offer || offer.Price <= 0m || offer.Price < threshold.Value
                    || !ExpeditionPriceOverlay.BelongsToSite(remnant.Grid, site.Site.Grid, site.Sites)
                    || Vector2.DistanceSquared(point, remnant.Grid) > radiusSquared)
                    continue;
                _sawValuable = true;
                unselected |= !remnant.HasSelection && (!onlyAbove || offer.Price > threshold.Value);
            }
            if (unselected)
                changed |= _checked.Remove(point);
            if (unselected || frame.Observer is not { } observer || !WithinLoadedRadius(point, observer, _radius))
            {
                _nearSince.Remove(point);
                continue;
            }
            if (!_nearSince.TryGetValue(point, out var since) || frame.At < since.At || frame.RetainedReseed < since.Reseed)
                _nearSince[point] = (frame.At, frame.RetainedReseed);
            else if (frame.At > since.At)
                changed |= _checked.Add(point);
        }
        if (_checkpointKey != null && (changed || _sawValuable != sawValuable))
            AppDomain.CurrentDomain.SetData(CheckpointSlot, (_checkpointKey, site.Sites.ToArray(), site.Site.Placed.ToArray(), _checked.ToArray(), _sawValuable));
    }

    internal static bool WithinLoadedRadius(Vector2 point, Vector2 observer, float blast)
    {
        float reach = LoadedRadius - blast;
        return float.IsFinite(blast) && blast > 0f && float.IsFinite(reach) && reach > 0f
            && Vector2.DistanceSquared(point, observer) <= reach * reach;
    }

    internal bool Complete(ExpeditionPriceOverlay.RouteSite site, ExpeditionPriceOverlay.SiteFrame frame, bool onlyAbove = false)
    {
        lock (_gate)
            return frame.AllTrackedRead && frame.RetainedReseed > 0 && frame.Area == _area && frame.Area == site.Remnants.Area
                && site.Site.Grid == _detonator && frame.Preferences == _preferences && frame.Preferences == site.Remnants.Preferences
                && ReferenceEquals(frame.Market, _market) && ReferenceEquals(frame.Market, site.Remnants.Market)
                && site.Range.Blast == _radius && _onlyAbove == onlyAbove && _sawValuable
                && !site.Site.Placed.IsEmpty && site.Site.Placed.All(_checked.Contains);
    }

    internal Vector2? NextUnchecked(ExpeditionPriceOverlay.RouteSite site)
    {
        lock (_gate)
        {
            if (!_sawValuable || site.Remnants.Area != _area || site.Site.Grid != _detonator)
                return null;
            foreach (Vector2 point in site.Site.Placed)
                if (!_checked.Contains(point))
                    return point;
            return null;
        }
    }
}
