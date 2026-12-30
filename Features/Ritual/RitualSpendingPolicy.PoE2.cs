namespace ClickIt.Features.Ritual;

internal static class RitualSpendingPolicy
{
    internal enum Review { None, UnmatchedPrice, ThresholdUnavailable, VariablePrice, ValuableUnique, HighValue, ProtectedName }
    internal readonly record struct ItemQuote(int Version, decimal? Value, long Address = 0, Vector2 Position = default,
        bool IgnoreMissingPrice = false, Review Pause = Review.None, bool ExcludeFromSpending = false, bool DeferralRejected = false);
    internal readonly record struct ServerOffer(int Version, int Price, bool Selected, RitualServerDataItemState State, int BasePrice = 0);
    internal readonly record struct JoinedOffer(ItemQuote Item, ServerOffer Server);
    internal enum TransactionKind { Buy, EnterDefer, Select, Deselect, ConfirmDefer, CancelDefer, Reroll, OfferTribute }
    internal enum Acknowledgement { Pending, Confirmed, Rejected, TimedOut }
    internal readonly record struct Transaction(TransactionKind Kind, long Window, int Page, int Balance, int Cost,
        int ItemVersion, int[] Selection, long Deadline);
    internal readonly record struct Observation(long Window, int Page, bool Complete, bool Deferring, bool DeliveryVerified, int? Balance, int? PendingCost,
        int[] Selection, int[] Protected, int[] Available, int? ServerBalance = null, int? PendingBaseBalance = null, int? DisplayedBalance = null,
        string? Status = null)
    {
        internal bool HasSettledTributeDisplay => Balance is int balance && balance == DisplayedBalance && balance == ServerBalance;
    }
    internal enum Action { Wait, Buy }
    internal enum Completion { Wait, OfferTribute, Close }
    internal enum OfferingControl { Unverified, Available, Hidden }
    internal readonly record struct Decision(Action Kind, long Id = 0);
    internal readonly record struct CloseVerification(int Area, long Window, int Tribute, int[]? Versions, long Until, long RetryAt, bool Closed,
        PricingPreferences? Preferences = null, bool RequiresHiddenOfferingControl = false)
    {
        internal bool ShouldExpire(int area, long now, bool clickHeld)
            => Area != area || now >= Until && !(Closed && clickHeld);

        internal bool CanReclose(int area, long window, int tribute, int[]? versions, long now)
            => !ShouldExpire(area, now, clickHeld: true) && (Closed || now >= RetryAt)
                && window != 0 && Tribute == tribute && Versions != null && versions != null
                && (Versions.Length != 0 || Window == window) && Versions.AsSpan().SequenceEqual(versions);
    }

    internal static bool IsDeferralConfirmation(bool deferring, string? text)
        => deferring && (string.Equals(text, "defer item", StringComparison.OrdinalIgnoreCase)
            || string.Equals(text, "defer items", StringComparison.OrdinalIgnoreCase));

    internal static bool IsTributeOffering(bool deferring, string? text)
        => !deferring && string.Equals(text?.Trim(), "offer tribute to the king", StringComparison.OrdinalIgnoreCase);

    internal static Completion CompletePage(int tribute, bool offerEnabled, bool closeEnabled, OfferingControl control)
        => offerEnabled && tribute > 0 && control != OfferingControl.Hidden
            ? control == OfferingControl.Available ? Completion.OfferTribute : Completion.Wait
            : closeEnabled ? Completion.Close : Completion.Wait;

    internal static int? RerollCost(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        string[] costs = text.Split('\n').Select(line => line.Trim()).Where(line => line.StartsWith("Cost: ", StringComparison.Ordinal)).ToArray();
        if (costs.Length != 1) return null;
        string price = costs[0][6..];
        return price.Equals("Free", StringComparison.OrdinalIgnoreCase) ? 0 : TryParseTribute(price, out int cost) ? cost : null;
    }

    internal static bool RerollUnavailable(bool enabled, int? remaining, int? cost, int tribute)
        => !enabled || remaining == 0 || remaining > 0 && cost > tribute;

    internal static int? PurchaseLimit(int limit, bool rerollEnabled, int? remaining, int? cost, int tribute)
        => RerollUnavailable(rerollEnabled, remaining, cost, tribute) ? int.MaxValue
            : remaining > 0 && cost is >= 0 ? limit : null;

    internal static bool CanReroll(JoinedOffer[]? offers, decimal? threshold, int tribute, bool enabled, int? cost, bool verifiedEmpty = false)
    {
        if (offers == null || threshold is not >= 0m || !enabled || cost is not >= 0 || cost > tribute) return false;
        if (offers.Length == 0) return verifiedEmpty;
        return offers.All(offer => offer.Item.Address != 0) && !BlocksInput(offers)
            && PlanDeferrals(offers, threshold) is { Length: 0 };
    }

    internal static bool HasUnpricedAvailableOffers(JoinedOffer[] offers)
        => offers.AsValueEnumerable().Any(offer => offer.Server.State != RitualServerDataItemState.Deferred
            && offer.Item.Value is not > 0m && !offer.Item.IgnoreMissingPrice);

    internal static Review ReviewOffer(string? name, bool unique, bool variable, decimal? value, bool ignoreMissing,
        decimal? reviewValue, bool omensOnly, decimal? spendingValue, bool pauseForHighValue = true)
    {
        ReadOnlySpan<char> identity = name.AsSpan().Trim();
        if (identity.Equals("Mageblood", StringComparison.OrdinalIgnoreCase) || identity.Equals("Temporalis", StringComparison.OrdinalIgnoreCase)
            || identity.Equals("Mirror of Kalandra", StringComparison.OrdinalIgnoreCase) || identity.Equals("Headhunter", StringComparison.OrdinalIgnoreCase))
            return Review.ProtectedName;
        if (pauseForHighValue && value is > 0m && value >= reviewValue) return Review.HighValue;
        if (variable) return Review.VariablePrice;
        if (value is not > 0m) return ignoreMissing ? Review.None : Review.UnmatchedPrice;
        if (pauseForHighValue && reviewValue == null) return Review.ThresholdUnavailable;
        return omensOnly && unique && (spendingValue == null || value > spendingValue) ? Review.ValuableUnique : Review.None;
    }

    internal static bool BlocksInput(JoinedOffer[] offers)
        => offers.AsValueEnumerable().Any(offer => offer.Server.State != RitualServerDataItemState.Deferred && offer.Item.Pause != Review.None)
            || HasUnpricedAvailableOffers(offers);

    internal static bool ActionDelayElapsed(long? previous, long now, int delay)
        => previous == null || delay <= 0 || now - previous.Value >= SystemMath.Min(delay, PricingPreferences.MaximumRitualDelayMs);

    internal static bool IsOmen(string? name, string metadata)
        => name?.StartsWith("Omen of ", StringComparison.OrdinalIgnoreCase) == true
            || metadata.StartsWith("Metadata/Items/Currency/Omen", StringComparison.OrdinalIgnoreCase);

    internal static bool Qualifies(JoinedOffer offer, decimal? threshold)
        => !offer.Item.ExcludeFromSpending && offer.Item.Value > threshold && offer.Server.State != RitualServerDataItemState.Deferred;

    // A returning favour below the standard 6% discount cannot be discounted again.
    internal static bool CannotDefer(JoinedOffer offer)
        => offer.Item.DeferralRejected || offer.Server is { State: RitualServerDataItemState.DeferredBefore or RitualServerDataItemState.DeferredLastChance, BasePrice: > 0 } server
            && (long)server.Price * 100 < (long)server.BasePrice * 6;

    internal static bool WasDelivered(long address, IReadOnlyCollection<long> before, IEnumerable<long> after)
        => address > 0 && !before.Contains(address) && after.Contains(address);

    internal static bool StackWasDelivered(int quantity, int before, int? after)
        => quantity > 0 && before >= 0 && after == (long)before + quantity;

    internal static bool SettledRerollOffers(long sentAt, long previousAt, JoinedOffer[]? previous, long currentAt, JoinedOffer[] current)
        => previousAt > sentAt && currentAt - previousAt >= 100 && previous != null && previous.SequenceEqual(current);

    internal static bool ReplacedRerollOffers(IReadOnlySet<int> original, JoinedOffer[] current)
        => current.Length > 0 && !current.AsValueEnumerable().Any(offer => original.Contains(offer.Server.Version));

    internal static int RerollAcknowledgementPage(int originalPage, int observedPage, bool settled)
        => observedPage < originalPage || observedPage > originalPage + 1 ? observedPage : settled ? originalPage + 1 : originalPage;

    internal sealed class PendingAction
    {
        private Transaction? _pending;
        private Acknowledgement? _failure;
        internal bool Blocked => _failure.HasValue;
        internal bool Waiting => _pending.HasValue;

        internal bool Begin(Transaction transaction)
        {
            if (Blocked || _pending.HasValue || transaction.Window == 0 || transaction.Deadline <= 0 || transaction.Selection == null) return false;
            _pending = transaction with { Selection = (int[])transaction.Selection.Clone() };
            return true;
        }

        internal Acknowledgement Update(Observation observation, long now)
        {
            if (_pending is not { } pending) return Acknowledgement.Rejected;
            if (_failure == Acknowledgement.Rejected) return Acknowledgement.Rejected;
            Acknowledgement result = Observe(pending, observation, now);
            if (result == Acknowledgement.Confirmed) Reset();
            else if (result is Acknowledgement.Rejected or Acknowledgement.TimedOut) _failure = result;
            return result;
        }

        internal bool CanRetryPurchase(Observation observation)
            => _failure == Acknowledgement.TimedOut && _pending is { Kind: TransactionKind.Buy } purchase
                && observation.Complete && observation.Window == purchase.Window && observation.Page == purchase.Page
                && !observation.Deferring && observation.Selection.Length == 0 && !observation.DeliveryVerified
                && observation.Balance == purchase.Balance && observation.ServerBalance == purchase.Balance
                && observation.Available.Contains(purchase.ItemVersion);

        internal void Reset() { _pending = null; _failure = null; }
    }

    internal enum DeferralStep { Wait, Enter, Select, Deselect, Confirm, Cancel, Complete, Blocked }
    internal readonly record struct DeferralCommand(DeferralStep Step, int Version = 0);

    internal static Decision ChoosePurchase(JoinedOffer[]? offers, decimal? threshold, int? tribute, bool deferring = false,
        int purchaseLimit = int.MaxValue)
    {
        if (deferring || offers == null || tribute is not >= 0 || PlanDeferrals(offers, threshold) is not { Length: > 0 }
            || BlocksInput(offers)) return new(Action.Wait);
        var wanted = offers.AsValueEnumerable().Where(offer => Qualifies(offer, threshold))
            .OrderByDescending(offer => offer.Item.Value).ThenBy(offer => offer.Server.Price).ThenBy(offer => offer.Item.Version).ToArray();
        bool canBuyAll = wanted.AsValueEnumerable().Sum(offer => (long)offer.Server.Price) <= tribute;
        if (wanted.AsValueEnumerable().Skip(1).Any(offer => !CannotDefer(offer)
            && (offer.Server.Price > purchaseLimit || !canBuyAll && CannotDefer(wanted[0])))) return new(Action.Wait);
        return wanted[0].Server.Price <= purchaseLimit && wanted[0].Server.Price <= tribute
            && (canBuyAll || wanted[0].Server.Price == 0 || CannotDefer(wanted[0]))
            ? new(Action.Buy, wanted[0].Item.Version) : new(Action.Wait);
    }

    internal sealed class DeferralSession
    {
        private readonly long _window;
        private readonly int _page, _balance;
        private readonly int[] _plan;
        private readonly JoinedOffer[] _offers;
        private readonly PendingAction _pending = new();
        private DeferralStep _stage, _sent;
        private readonly Dictionary<int, int> _selected = [];
        private readonly bool _previewPurchases;
        private readonly int _purchaseLimit;
        private int _next, _pendingBeforeSelect, _removeVersion, _removePreviewCost, _afterRemoveCost, _purchaseCost;
        private string? _statusBeforeSelect;

        private DeferralSession(Observation observation, int balance, int[] plan, JoinedOffer[] offers, bool previewPurchases, int purchaseLimit)
        {
            _window = observation.Window;
            _page = observation.Page;
            _balance = balance;
            _stage = observation.Deferring ? DeferralStep.Select : DeferralStep.Enter;
            _plan = plan;
            _offers = (JoinedOffer[])offers.Clone();
            _previewPurchases = previewPurchases && !HasUnpricedAvailableOffers(offers);
            _purchaseLimit = purchaseLimit;
        }

        internal (int Version, int Cost)? LastMeasuredFee { get; private set; }
        internal bool HasPendingAction => _pending.Waiting;
        internal bool AwaitingConfirmation => _sent == DeferralStep.Confirm && _pending.Waiting;
        internal bool IsComplete => _stage == DeferralStep.Complete;
        internal bool Cancelled => IsComplete && _sent == DeferralStep.Cancel;
        internal int? LastSkippedVersion { get; private set; }
        internal int? LastRejectedDeferral { get; private set; }
        internal int ReservedPurchaseCost { get; private set; }

        internal bool IsFreePreview(long window, int page, int? displayed, int serverBalance, JoinedOffer[] offers, string? status)
        {
            int[] selection = offers.Where(offer => offer.Server.Selected).Select(offer => offer.Item.Version).ToArray();
            bool selecting = _pending.Waiting && _sent == DeferralStep.Select && _next < _plan.Length && _pendingBeforeSelect == 0;
            bool deselecting = _pending.Waiting && _sent == DeferralStep.Deselect && _afterRemoveCost == 0 && _selected.ContainsKey(_removeVersion);
            bool owned = _stage != DeferralStep.Blocked && selection.Length == _selected.Count + (selecting ? 1 : 0) - (deselecting ? 1 : 0)
                && selection.Length > 0 && _selected.Keys.All(version => deselecting && version == _removeVersion || selection.Contains(version))
                && (!selecting || selection.Contains(_plan[_next])) && _selected.Values.All(fee => fee == 0);
            return owned && window == _window && page == _page && displayed == _balance && serverBalance == _balance
                && string.IsNullOrEmpty(status) && SameOffers(offers);
        }

        internal static DeferralSession? Create(Observation observation, JoinedOffer[]? offers, decimal? threshold, bool previewPurchases = false,
            int purchaseLimit = int.MaxValue)
        {
            if (offers == null) return null;
            previewPurchases &= !offers.AsValueEnumerable().Any(offer => Qualifies(offer, threshold) && CannotDefer(offer));
            int[]? plan = offers.Length == 0 && threshold is >= 0m ? [] : PlanDeferrals(offers, threshold, deferrableOnly: true);
            int? balance = !observation.Deferring ? observation.Balance
                : observation.PendingCost == 0 && observation.PendingBaseBalance == observation.ServerBalance ? observation.ServerBalance : null;
            return observation.Complete && observation.Window != 0 && observation.Page >= 0
                && balance is >= 0 && observation.Selection is { Length: 0 } && plan != null && (plan.Length > 0 || observation.Deferring)
                && observation.Available != null && observation.Protected != null
                && observation.Available.Order().SequenceEqual(offers.Where(offer => offer.Server.State != RitualServerDataItemState.Deferred).Select(offer => offer.Item.Version).Order())
                && offers.Where(offer => offer.Server.State == RitualServerDataItemState.Deferred)
                    .All(offer => observation.Protected.Contains(offer.Item.Version))
                ? new(observation, balance.Value, plan, offers, previewPurchases, purchaseLimit) : null;
        }

        internal DeferralCommand Next(Observation observation, JoinedOffer[]? offers, bool inputAllowed, long now)
        {
            if (_stage is DeferralStep.Complete or DeferralStep.Blocked) return new(_stage);
            bool SameShop() => observation.Window == _window && observation.Page == _page && observation.Complete && SameOffers(offers);
            bool OwnsPreview(int? extra = null) => observation.Deferring && observation.Selection != null
                && observation.Selection.Length == _selected.Count + (extra.HasValue ? 1 : 0)
                && _selected.Keys.All(observation.Selection.Contains) && (!extra.HasValue || observation.Selection.Contains(extra.Value))
                && (observation.ServerBalance ?? _balance) == _balance
                && (observation.PendingBaseBalance == null || observation.PendingBaseBalance == _balance);
            if (_pending.Waiting)
            {
                if (_sent == DeferralStep.Select && !string.Equals(observation.Status, _statusBeforeSelect, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(observation.Status, "Deferring Failed: Item is too cheap to defer again", StringComparison.OrdinalIgnoreCase)
                    && observation.PendingCost == _pendingBeforeSelect && SameShop() && OwnsPreview())
                {
                    RejectDeferral();
                }
                else if (_sent == DeferralStep.Select && observation.PendingCost is int overBudget && overBudget > _balance
                    && SameShop() && OwnsPreview(_plan[_next]))
                {
                    _pending.Reset();
                    PrepareDeselect(_plan[_next], overBudget, _pendingBeforeSelect);
                }
                else
                {
                    Acknowledgement result = _pending.Update(observation, now);
                    if (result == Acknowledgement.Pending) return new(DeferralStep.Wait);
                    if (result == Acknowledgement.TimedOut && _sent == DeferralStep.Select
                        && observation.PendingCost == _pendingBeforeSelect && SameShop() && OwnsPreview())
                    {
                        if (_offers.First(offer => offer.Server.Version == _plan[_next]).Server.Price <= SystemMath.Min(_purchaseLimit, _balance - _pendingBeforeSelect))
                            RejectDeferral();
                        else
                        {
                            _pending.Reset();
                            LastSkippedVersion = _plan[_next++];
                        }
                    }
                    else if (result == Acknowledgement.TimedOut && _sent != DeferralStep.Select) return new(DeferralStep.Wait);
                    else if (result != Acknowledgement.Confirmed) return Block();
                    else if (_sent is DeferralStep.Confirm or DeferralStep.Cancel) return new(_stage = DeferralStep.Complete);
                    else if (_sent == DeferralStep.Deselect)
                    {
                        if (_selected.Remove(_removeVersion)) ReservedPurchaseCost += _purchaseCost;
                        else LastSkippedVersion = _plan[_next++];
                    }
                    else if (_sent == DeferralStep.Select)
                    {
                        int cost = observation.PendingCost!.Value - _pendingBeforeSelect;
                        if (cost < 0) return Block();
                        LastMeasuredFee = (_plan[_next], cost);
                        _selected.Add(_plan[_next++], cost);
                    }
                    _stage = DeferralStep.Select;
                }
            }
            if (!SameShop() || observation.Selection == null) return Block();
            if (_stage == DeferralStep.Enter)
            {
                if (observation.Deferring || observation.Balance != _balance || observation.Selection.Length != 0) return Block();
                return inputAllowed ? new(DeferralStep.Enter) : new(DeferralStep.Wait);
            }
            if (_stage == DeferralStep.Deselect)
            {
                if (!OwnsPreview(_selected.ContainsKey(_removeVersion) ? null : _removeVersion)
                    || observation.PendingCost != _removePreviewCost) return Block();
                return inputAllowed ? new(DeferralStep.Deselect, _removeVersion) : new(DeferralStep.Wait);
            }
            // The Tribute display may still be animating after entering an empty preview.
            if (_selected.Count == 0 && observation.Deferring && observation.Selection.Length == 0
                && observation.PendingCost == 0 && observation.ServerBalance == _balance
                && observation.PendingBaseBalance is int displayed && displayed != _balance)
                return new(DeferralStep.Wait);
            if (!OwnsPreview() || observation.PendingCost is not int total || total < 0 || total > _balance) return Block();
            if (!inputAllowed) return new(DeferralStep.Wait);
            if (_next < _plan.Length) return new(DeferralStep.Select, _plan[_next]);
            if (_previewPurchases && LastSkippedVersion == null && _selected.Count > 1
                && _selected.Values.AsValueEnumerable().Sum(fee => (long)fee) == total)
            {
                var candidate = _offers.AsValueEnumerable().Where(offer => _selected.TryGetValue(offer.Item.Version, out int fee)
                        && offer.Server.Price <= _purchaseLimit
                        && (long)total - fee + ReservedPurchaseCost + offer.Server.Price <= _balance)
                    .OrderByDescending(offer => offer.Item.Value).ThenBy(offer => offer.Server.Price).ThenBy(offer => offer.Item.Version).FirstOrDefault();
                if (candidate.Item.Version > 0)
                {
                    _purchaseCost = candidate.Server.Price;
                    return PrepareDeselect(candidate.Item.Version, total, total - _selected[candidate.Item.Version]);
                }
            }
            if (_selected.Count > 0) return new(DeferralStep.Confirm);
            return total == 0 && (_plan.Length == 0 || LastSkippedVersion.HasValue || LastRejectedDeferral.HasValue) ? new(DeferralStep.Cancel) : Block();
        }

        private void RejectDeferral()
        {
            _pending.Reset();
            LastRejectedDeferral = _plan[_next++];
            // Exit an empty preview and let the next purchase decision reconsider the rejected favour.
            if (_selected.Count == 0) _next = _plan.Length;
        }

        private DeferralCommand PrepareDeselect(int version, int currentCost, int remainingCost)
        {
            _removeVersion = version;
            _removePreviewCost = currentCost;
            _afterRemoveCost = remainingCost;
            return new(_stage = DeferralStep.Deselect, version);
        }

        internal bool Sent(DeferralCommand command, Observation observation, JoinedOffer[]? offers, long now)
        {
            if (Next(observation, offers, true, now) != command) { Block(); return false; }
            TransactionKind? kind = command.Step switch
            {
                DeferralStep.Enter => TransactionKind.EnterDefer,
                DeferralStep.Select => TransactionKind.Select,
                DeferralStep.Deselect => TransactionKind.Deselect,
                DeferralStep.Confirm => TransactionKind.ConfirmDefer,
                DeferralStep.Cancel => TransactionKind.CancelDefer,
                _ => null
            };
            if (kind == null) return false;
            int expectedCost = kind == TransactionKind.Deselect ? _afterRemoveCost : observation.PendingCost ?? 0;
            if (!_pending.Begin(new(kind.Value, _window, _page, _balance, expectedCost,
                command.Version, observation.Selection, now + 2000))) return false;
            if (command.Step == DeferralStep.Select)
            {
                _pendingBeforeSelect = observation.PendingCost ?? 0;
                _statusBeforeSelect = observation.Status;
            }
            _sent = command.Step;
            return true;
        }

        private bool SameOffers(JoinedOffer[]? offers)
        {
            if (offers == null || offers.Length != _offers.Length) return false;
            // Keep the original priority while a batch is open. The next decision uses fresh quotes.
            for (int i = 0; i < offers.Length; i++)
                if (offers[i].Item.Version != _offers[i].Item.Version || offers[i].Item.Address != _offers[i].Item.Address
                    || (offers[i].Server with { Selected = false }) != _offers[i].Server) return false;
            return true;
        }

        private DeferralCommand Block() => new(_stage = DeferralStep.Blocked);
    }

    internal static int[]? PlanDeferrals(JoinedOffer[]? offers, decimal? threshold, bool deferrableOnly = false)
    {
        if (offers is not { Length: > 0 } || threshold is not >= 0m
            || offers.Any(offer => offer.Item.Version <= 0 || offer.Item.Version != offer.Server.Version
                || offer.Server.Selected || !Enum.IsDefined(offer.Server.State)
                || offer.Server.Price < 0 || offer.Server.Price > 65535
                || offer.Server.Price == 65535 && offer.Server.State != RitualServerDataItemState.Deferred)
            || offers.Select(offer => offer.Item.Version).Distinct().Count() != offers.Length)
            return null;
        return offers.Where(offer => Qualifies(offer, threshold) && (!deferrableOnly || !CannotDefer(offer)))
            .OrderByDescending(offer => offer.Item.Value).ThenBy(offer => offer.Item.Position.X)
            .ThenBy(offer => offer.Item.Position.Y).ThenBy(offer => offer.Item.Version)
            .Select(offer => offer.Item.Version).ToArray();
    }

    internal static Observation? CaptureObservation(long window, int page, bool deferring, string? tributeText, JoinedOffer[]? offers,
        int[]? protectedVersions = null, bool allowUnreadableBalance = false, bool allowZeroFeeSelection = false)
    {
        if (window == 0 || page < 0 || offers == null) return null;
        int[] selected = offers.Where(offer => offer.Server.Selected).Select(offer => offer.Item.Version).ToArray();
        int? balance = null, pending = null, pendingBase = null;
        if (deferring)
        {
            if (TryParsePendingDeferral(tributeText, out int fee, out int shownBalance))
            {
                pending = fee;
                pendingBase = shownBalance;
            }
            else if ((selected.Length == 0 || allowZeroFeeSelection) && TryParseTribute(tributeText, out int displayed))
            {
                pending = 0;
                pendingBase = displayed;
            }
            else return null;
        }
        else if (TryParseTribute(tributeText, out int tribute)) balance = tribute;
        else if (!allowUnreadableBalance) return null;
        return new(window, page, true, deferring, false, balance, pending, selected,
            protectedVersions ?? offers.Where(offer => offer.Server.State == RitualServerDataItemState.Deferred).Select(offer => offer.Item.Version).ToArray(),
            offers.Where(offer => offer.Server.State != RitualServerDataItemState.Deferred).Select(offer => offer.Item.Version).ToArray(),
            PendingBaseBalance: pendingBase, DisplayedBalance: balance);
    }

    internal static Acknowledgement Observe(Transaction transaction, Observation observation, long now)
    {
        if (transaction.Window == 0 || observation.Window != transaction.Window || transaction.Page < 0 || observation.Page < transaction.Page || !observation.Complete
            || transaction.Balance < 0 || transaction.Cost < 0 || transaction.Cost > transaction.Balance || transaction.Deadline <= 0
            || transaction.Selection == null || observation.Selection == null || observation.Protected == null || observation.Available == null
            || transaction.Selection.Distinct().Count() != transaction.Selection.Length
            || observation.Selection.Distinct().Count() != observation.Selection.Length)
            return Acknowledgement.Rejected;
        bool timedOut = now >= transaction.Deadline;
        bool samePage = observation.Page == transaction.Page;
        bool sameSelection = transaction.Selection.Order().SequenceEqual(observation.Selection.Order());
        bool confirmed = transaction.Kind switch
        {
            TransactionKind.EnterDefer => samePage && observation.Deferring && transaction.Selection.Length == 0 && observation.Selection.Length == 0,
            TransactionKind.Select => samePage && observation.Deferring && transaction.ItemVersion > 0
                && !transaction.Selection.Contains(transaction.ItemVersion)
                && observation.Selection.Length == transaction.Selection.Length + 1
                && transaction.Selection.All(observation.Selection.Contains) && observation.Selection.Contains(transaction.ItemVersion)
                && observation.PendingCost is >= 0 && observation.PendingCost <= transaction.Balance
                && (observation.PendingBaseBalance == null || observation.PendingBaseBalance == transaction.Balance),
            TransactionKind.Deselect => samePage && observation.Deferring && transaction.ItemVersion > 0
                && transaction.Selection.Contains(transaction.ItemVersion) && !observation.Selection.Contains(transaction.ItemVersion)
                && observation.Selection.Length == transaction.Selection.Length - 1 && observation.Selection.All(transaction.Selection.Contains)
                && observation.PendingCost == transaction.Cost
                && (observation.PendingBaseBalance == null || observation.PendingBaseBalance == transaction.Balance),
            TransactionKind.ConfirmDefer => samePage && !observation.Deferring && transaction.Selection.Length > 0
                && observation.Selection.Length == 0 && transaction.Selection.All(observation.Protected.Contains)
                // The server has charged one more Tribute than the preview for both single and multiple offers.
                && (observation.ServerBalance ?? observation.Balance) is int deferredBalance && deferredBalance >= 0
                && deferredBalance <= transaction.Balance - transaction.Cost
                && (long)transaction.Balance - transaction.Cost - deferredBalance <= SystemMath.Max(1, transaction.Selection.Length - 1),
            TransactionKind.CancelDefer => samePage && !observation.Deferring && transaction.Cost == 0
                && transaction.Selection.Length == 0 && observation.Selection.Length == 0
                && (observation.ServerBalance ?? observation.Balance) == transaction.Balance,
            TransactionKind.Buy => samePage && !observation.Deferring && transaction.ItemVersion > 0 && observation.Selection.Length == 0
                && !observation.Available.Contains(transaction.ItemVersion) && !observation.Protected.Contains(transaction.ItemVersion)
                && (observation.DeliveryVerified && (observation.ServerBalance ?? observation.Balance) == transaction.Balance - transaction.Cost
                    || transaction.Cost > 0 && observation.Balance == transaction.Balance - transaction.Cost && observation.ServerBalance == observation.Balance),
            TransactionKind.Reroll => observation.Page == transaction.Page + 1 && !observation.Deferring
                && observation.Selection.Length == 0 && ((observation.ServerBalance ?? observation.Balance) == transaction.Balance - transaction.Cost
                    || transaction.Cost > 1 && (observation.ServerBalance ?? observation.Balance) == transaction.Balance - transaction.Cost + 1
                    || observation.Balance == transaction.Balance && observation.ServerBalance == transaction.Balance),
            TransactionKind.OfferTribute => samePage && !observation.Deferring && observation.Selection.Length == 0
                && transaction.Balance > 0 && transaction.Cost == transaction.Balance && observation.Balance == 0 && observation.ServerBalance == 0,
            _ => false
        };
        if (confirmed) return Acknowledgement.Confirmed;
        if (timedOut) return Acknowledgement.TimedOut;
        if (transaction.Kind == TransactionKind.Reroll && observation.Page == transaction.Page + 1)
            return Acknowledgement.Pending; // The page counter and the Tribute label can update independently.
        if (!samePage || transaction.Kind == TransactionKind.Select && observation.Deferring
            && !sameSelection && !observation.Selection.Contains(transaction.ItemVersion)) return Acknowledgement.Rejected;
        return Acknowledgement.Pending;
    }

    internal static JoinedOffer[]? JoinOffers(IReadOnlyList<ItemQuote> items, IReadOnlyList<ServerOffer> server,
        IReadOnlyDictionary<int, ServerOffer>? purchased = null, ServerOffer? pendingPurchase = null)
    {
        if (items.Count > server.Count) return null;
        Dictionary<int, ServerOffer> byVersion = [];
        foreach (ServerOffer offer in server)
            if (offer.Version <= 0 || offer.Price < 0 || offer.Price > 65535
                || !Enum.IsDefined(offer.State) || offer.Price == 65535 && offer.State != RitualServerDataItemState.Deferred
                || !byVersion.TryAdd(offer.Version, offer)) return null;
        JoinedOffer[] joined = new JoinedOffer[items.Count];
        for (int i = 0; i < items.Count; i++)
        {
            ItemQuote item = items[i];
            if (purchased?.ContainsKey(item.Version) == true || !byVersion.Remove(item.Version, out ServerOffer offer)) return null;
            joined[i] = new(item, offer);
        }
        // The server can retain the exact original entry after the UI removes a purchase.
        if (!byVersion.Values.All(offer => !offer.Selected && (offer is { State: RitualServerDataItemState.Deferred, Price: 65535 }
            || offer == pendingPurchase || purchased?.TryGetValue(offer.Version, out ServerOffer original) == true && offer == original)))
            return null;
        Array.Sort(joined, static (left, right) => left.Server.Version.CompareTo(right.Server.Version));
        return joined;
    }

    internal static bool TryParseTribute(string? text, out int tribute)
    {
        tribute = 0;
        const string suffix = " Tribute";
        if (text == null || !text.EndsWith(suffix, StringComparison.Ordinal)) return false;
        string amount = text[..^suffix.Length];
        string[] groups = amount.Split(',', '\u00A0', '\u202F');
        if (groups.Length == 0 || groups[0].Length is < 1 or > 3 && groups.Length > 1
            || groups.Any(group => group.Length == 0 || group.Any(character => character is < '0' or > '9'))
            || groups.Skip(1).Any(group => group.Length != 3)) return false;
        return int.TryParse(string.Concat(groups), NumberStyles.None, CultureInfo.InvariantCulture, out tribute);
    }

    internal static bool TryParsePendingDeferral(string? text, out int cost, out int balance)
    {
        cost = balance = 0;
        if (text == null) return false;
        int start = text.IndexOf("( -", StringComparison.Ordinal);
        const string suffix = " ) Tribute";
        return start > 0 && text.EndsWith(suffix, StringComparison.Ordinal)
            && TryParseTribute(text[..start] + " Tribute", out balance)
            && TryParseTribute(text[(start + 3)..^suffix.Length] + " Tribute", out cost);
    }
}
