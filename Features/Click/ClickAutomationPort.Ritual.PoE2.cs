namespace ClickIt.Features.Click;

public sealed partial class ClickAutomationPort
{
    private const int RitualPurchaseTimeoutMs = 3000;
    private const int RitualCloseVerificationMs = 2000;
    private const int RitualCloseRetryMs = 50;
    internal RitualPriceOverlay? RitualOverlay { get; set; }
    private RitualSpendingPolicy.DeferralSession? _ritualSession;
    private RitualSpendingPolicy.PendingAction? _ritualPurchase;
    private RitualSpendingPolicy.PendingAction? _ritualReroll;
    private RitualSpendingPolicy.PendingAction? _ritualTributeOffer;
    private RitualSpendingPolicy.JoinedOffer[]? _ritualRerollOffers;
    private HashSet<int>? _ritualRerollOriginalVersions;
    private long _ritualRerollSentAt, _ritualRerollOffersAt;
    private int _ritualRerollPage;
    private (int Area, long Window, int Page)? _ritualConfirmedPage;
    private long _ritualPurchasedAddress, _ritualPurchaseSentAt;
    private decimal? _ritualPendingPurchaseValue;
    private (int Area, decimal Value, PriceRates Rates)? _ritualEarnings;
    private bool _ritualPurchaseRetried;
    private RitualSpendingPolicy.ServerOffer? _ritualPendingPurchaseOffer;
    private (int Area, long Window, int Page, int Balance)? _ritualSettledBalance;
    private Dictionary<int, RitualSpendingPolicy.ServerOffer>? _ritualPurchasedOffers;
    private (int Area, long Window, int Page) _ritualPurchasePage;
    private (int Area, long Window, int Page, HashSet<(int Version, long Address)> Offers)? _ritualRejectedDeferrals;
    private HashSet<long>? _ritualInventoryBefore;
    private (string Path, string? Unique, int Quantity, int Before)? _ritualPurchasedQuantity;
    private (int Area, long Window, int Page)? _ritualVerifiedEmptyPage;
    private long _ritualSessionWindow;
    private int _ritualSessionArea, _ritualSessionPage;
    private string? _ritualStatus;
    private (int Area, long Window, int Page, PricingPreferences Preferences, RitualPriceOverlay.Sources Prices)? _ritualLoggedPage;
    private long? _lastRitualActionAt;
    private (int Area, long Window, int Page, int Cost)? _ritualRerollCost;
    private RitualSpendingPolicy.CloseVerification? _ritualClosing;

    private void ReportRitualStatus(string status, bool decision = false)
    {
        if (_settings.DebugMode?.Value != true || !decision && _ritualStatus == status) return;
        if (!decision) _ritualStatus = status;
        ClickAutomationSupport.DebugLog($"{(decision ? "[Ritual decision]" : "[Ritual]")} {status}");
    }

    private void ReportRitualPlan(string action, RitualSpendingPolicy.Observation observation, RitualSpendingPolicy.JoinedOffer[] offers, decimal? threshold)
    {
        if (!_settings.DebugMode.Value) return;
        var candidates = offers.AsValueEnumerable().Where(offer => offer.Server.State != RitualServerDataItemState.Deferred)
            .OrderByDescending(offer => offer.Item.Value).Select(offer => $"#{offer.Item.Version} {offer.Item.Value?.ToString("G29") ?? "?"} div/{offer.Server.Price}t");
        ReportRitualStatus($"{action} | Page {observation.Page} | Tribute {observation.Balance} | Threshold {threshold:G29} div | Available: {string.Join(", ", candidates.ToArray())}", decision: true);
    }

    private void ReportRitualStock(RitualPriceOverlay.Frame frame, RitualSpendingPolicy.Observation observation,
        RitualSpendingPolicy.JoinedOffer[] offers, decimal? threshold)
    {
        var key = (frame.Area, observation.Window, observation.Page, frame.Preferences, frame.Prices);
        if (!_settings.DebugMode.Value || _ritualLoggedPage == key) return;
        _ritualLoggedPage = key;
        var items = frame.Offers.ToDictionary(offer => offer.Version);
        var stock = offers.Select(offer =>
        {
            var item = items[offer.Item.Version];
            return $"#{item.Version} {item.Name ?? item.Diagnostic?.Base ?? item.Diagnostic?.Metadata ?? "?"}: {item.Price?.ToString("G29") ?? "?"} div, {offer.Server.Price}t (base {offer.Server.BasePrice}), {offer.Server.State}"
                + (frame.NeedsReview(item) ? $", review={item.Pause}" : item.ExcludeFromSpending ? ", excluded" : string.Empty)
                + (item.Price is not > 0m ? $", {item.Diagnostic?.Reason ?? "no price"}" : string.Empty);
        });
        ReportRitualStatus($"Shop stock | Area {frame.Area} | Window 0x{observation.Window:X} | Page {observation.Page} (host {frame.Page}) | Server Tribute {observation.ServerBalance} | Threshold {threshold:G29} div | Purchase limit {frame.Preferences.RitualPurchaseLimit}t | Market {frame.Prices.Market?.Market} | {string.Join("; ", stock)}", decision: true);
    }

    private void ReportRitualRerollRead(string stage, RitualPriceOverlay.Frame frame, RitualSpendingPolicy.Observation observation,
        RitualSpendingPolicy.JoinedOffer[] offers)
    {
        if (!_settings.DebugMode.Value) return;
        var ui = frame.Offers.Select(item => $"#{item.Version} {item.Name ?? item.Diagnostic?.Base ?? "?"}={item.Price?.ToString("G29") ?? "?"}div/0x{item.ItemAddress:X}");
        var server = offers.Select(offer => $"#{offer.Server.Version}:{offer.Server.State}/{offer.Server.Price}t{(offer.Server.Selected ? "/selected" : "")}");
        ReportRitualStatus($"Reroll {stage} | Area {frame.Area} | Window 0x{frame.WindowAddress:X} | Page {observation.Page} (host {frame.Page}) | Frame {frame.At} ms | Full price read {frame.FullReadAt} ms | First matching read {_ritualRerollOffersAt} ms | Sent {_ritualRerollSentAt} ms | Server Tribute {observation.ServerBalance} | UI ({frame.Offers.Length}): {string.Join("; ", ui)} | Matched server ({offers.Length}): {string.Join("; ", server)} | Protected: {string.Join(", ", observation.Protected)}", decision: true);
    }

    private void ResetRitualState()
    {
        _ritualSession = null;
        _ritualPurchase = null;
        _ritualPendingPurchaseOffer = null;
        _ritualPendingPurchaseValue = null;
        _ritualReroll = null;
        _ritualTributeOffer = null;
        _ritualRerollOffers = null;
        _ritualRerollOriginalVersions = null;
        _ritualRerollOffersAt = 0;
        _ritualInventoryBefore = null;
        _ritualPurchasedQuantity = null;
        _ritualStatus = null;
    }

    internal bool IsVerifyingRitualClose => _ritualClosing.HasValue;
    internal bool HasPendingRitualStockAction => _ritualPurchase != null || _ritualReroll != null || _ritualSession?.HasPendingAction == true;

    private int RitualPage(int area, long window, int hostPage)
        => _ritualConfirmedPage is { } page && page.Area == area && page.Window == window
            ? SystemMath.Max(hostPage, page.Page) : hostPage;

    private RitualSpendingPolicy.Observation RememberRitualBalance(RitualPriceOverlay.Frame frame, RitualSpendingPolicy.Observation observation)
    {
        if ((observation.ServerBalance ?? observation.Balance) is not int balance) return observation;
        _ritualSettledBalance = (frame.Area, observation.Window, observation.Page, balance);
        return observation with { Balance = balance };
    }

    internal void UpdateRitualWindowState()
    {
        if (_ritualSession == null && _ritualPurchase == null && _ritualReroll == null && _ritualTributeOffer == null && _ritualClosing == null
            && _ritualVerifiedEmptyPage == null && _ritualRerollCost == null && _ritualSettledBalance == null && _ritualEarnings == null) return;
        try
        {
            int area = EntityEventHub.Instance.AreaRevision;
            bool closed = _gameController.IngameState?.IngameUi is { IsValid: true } ui && ui.RitualWindow?.IsVisible != true;
            bool automatedClose = false;
            if (_ritualClosing is { } closing)
            {
                long now = Environment.TickCount64;
                if (!_settings.Pricing.RitualCloseFavoursAfterProcessing || !_settings.Pricing.RitualAutomationEnabled
                    || _settings.Pricing != closing.Preferences)
                    _ritualClosing = null;
                else if (closing.Area == area && closed && !closing.Closed)
                {
                    _settings.TransientState.RuntimeCache.RitualFavoursClosedArea = area;
                    _settings.TransientState.RuntimeCache.RitualFavoursReopenUntil = now + RitualCloseVerificationMs;
                    _ritualClosing = closing with { Closed = true, Until = now + RitualCloseVerificationMs };
                    automatedClose = true;
                }
                else if (closing.ShouldExpire(area, now, closing.Closed && now >= closing.Until && _inputHandler.IsClickHotkeyActiveForCurrentInputState()))
                    _ritualClosing = null;
            }
            if (closed || _ritualSessionArea != area)
            {
                if (closed && _settings.Pricing.ShowRitualCurrencyMade && _ritualEarnings is { } earnings && earnings.Area == area)
                    RitualOverlay?.ShowEarnings(area, earnings.Value, earnings.Rates, _settings.Pricing);
                _ritualEarnings = null;
                ResetRitualState();
                _ritualSettledBalance = null;
                if (_ritualPurchasePage.Area != area) _ritualPurchasedOffers = null;
                if (_ritualConfirmedPage?.Area != area) _ritualConfirmedPage = null;
                _ritualRerollCost = null;
                _ritualVerifiedEmptyPage = null;
                if (automatedClose) ReportRitualStatus("Favours closed | Verifying it stays closed", decision: true);
            }
        }
        catch { }
    }

    internal void TryHandleRitualWindow(bool inputAllowed)
    {
        try
        {
            inputAllowed &= RitualSpendingPolicy.ActionDelayElapsed(_lastRitualActionAt, Environment.TickCount64, _settings.Pricing.RitualActionDelayMs);
            if (_ritualClosing is { } closing)
            {
                bool allowed = inputAllowed && _inputHandler.IsClickHotkeyActiveForCurrentInputState();
                if (allowed && (closing.Closed || Environment.TickCount64 >= closing.RetryAt))
                    TryCloseReopenedRitual(closing);
                else if (!allowed && closing.Closed)
                    ReportRitualStatus("Reopened Favours: waiting for safe input with the click key held");
                return;
            }
            if (!_settings.Pricing.RitualAutomationEnabled) return;
            if (!inputAllowed && _ritualSession == null && _ritualReroll == null && _ritualPurchase == null && _ritualTributeOffer == null)
            {
                ReportRitualStatus("Waiting for safe click-key input or the configured action delay.");
                return;
            }
            RitualPriceOverlay.Frame? frame = RitualOverlay?.Current(_settings);
            if (frame?.Prices.Market == null)
            {
                if (_ritualReroll != null && _ritualStatus != "Pricing snapshot unavailable")
                    ReportRitualStatus("Reroll read rejected | Pricing snapshot unavailable", decision: true);
                _ritualRerollOffers = null;
                ReportRitualStatus("Pricing snapshot unavailable");
                return;
            }
            if (ReadRitualObservation(frame, out var offers, out string reason) is not { } observation)
            {
                if (_ritualReroll != null && _ritualStatus != reason)
                    ReportRitualStatus($"Reroll read rejected | {reason}", decision: true);
                _ritualRerollOffers = null;
                ReportRitualStatus(reason);
                return;
            }
            if (RitualSpendingPolicy.BlocksInput(offers))
            {
                inputAllowed = false;
                ReportRitualStatus("Automation paused for manual price review.");
            }
            if (_ritualTributeOffer != null)
            {
                if (!AcknowledgeRitualOffering(observation)) return;
                observation = RememberRitualBalance(frame, observation);
            }
            if (_ritualReroll != null && _ritualRerollOriginalVersions is { } original)
            {
                bool settled = false;
                if (RitualSpendingPolicy.ReplacedRerollOffers(original, offers))
                {
                    settled = RitualSpendingPolicy.SettledRerollOffers(_ritualRerollSentAt, _ritualRerollOffersAt,
                        _ritualRerollOffers, frame.At, offers);
                    if (_ritualRerollOffers == null || !_ritualRerollOffers.SequenceEqual(offers))
                    {
                        _ritualRerollOffers = offers;
                        _ritualRerollOffersAt = frame.At;
                        ReportRitualRerollRead("replacement changed", frame, observation, offers);
                    }
                }
                else _ritualRerollOffers = null;
                // For a free reroll the host counter and Tribute can both remain unchanged.
                observation = observation with { Page = RitualSpendingPolicy.RerollAcknowledgementPage(_ritualRerollPage, observation.Page, settled) };
                var result = _ritualReroll.Update(observation, Environment.TickCount64);
                if (result != RitualSpendingPolicy.Acknowledgement.Confirmed)
                {
                    if (_settings.DebugMode.Value)
                        ReportRitualStatus($"Reroll: {result} | Host page {frame.Page} | Replacement stock verified {settled} | Server Tribute {observation.ServerBalance}");
                    return;
                }
                ReportRitualRerollRead("replacement settled", frame, observation, offers);
                ResetRitualState();
                _ritualConfirmedPage = (frame.Area, observation.Window, observation.Page);
                _ritualRerollCost = null;
                _ritualVerifiedEmptyPage = null;
                _ritualPurchasedOffers = null;
                observation = RememberRitualBalance(frame, observation);
                if (_settings.DebugMode.Value) ReportRitualStatus($"Reroll confirmed | Page {observation.Page} (host {frame.Page}) | Replacement stock verified {settled} | Tribute {observation.Balance}", decision: true);
            }
            if (_ritualSession != null && (_ritualSessionWindow != observation.Window || _ritualSessionPage != observation.Page || _ritualSessionArea != frame.Area))
            {
                if (!_ritualSession.IsComplete || _ritualSessionWindow != observation.Window || _ritualSessionArea != frame.Area || observation.Page <= _ritualSessionPage)
                {
                    ReportRitualStatus($"Shop changed outside the active transaction. Expected page {_ritualSessionPage}, read page {observation.Page}.");
                    return;
                }
                ResetRitualState();
                _ritualPurchasedOffers = null;
            }
            decimal? threshold = PriceCurrencyMath.GoodValueThreshold(_settings.Pricing.RitualDeferAndBuy, frame.Prices.Rates);
            ReportRitualStock(frame, observation, offers, threshold);
            if (_ritualPurchase != null)
            {
                bool delivered = false;
                bool inventoryReadable = false;
                if (_inventory != null && _ritualInventoryBefore != null
                    && _inventory.TryReadCurrentInventoryItems(_gameController, out IReadOnlyList<Entity> inventory))
                {
                    inventoryReadable = true;
                    delivered = RitualSpendingPolicy.WasDelivered(_ritualPurchasedAddress, _ritualInventoryBefore, inventory.Select(item => item.Address));
                    if (!delivered && _ritualPurchasedQuantity is { } quantity)
                        delivered = RitualSpendingPolicy.StackWasDelivered(quantity.Quantity, quantity.Before, CountRitualItems(inventory, quantity.Path, quantity.Unique));
                }
                var delivery = observation with { DeliveryVerified = delivered };
                var result = _ritualPurchase.Update(delivery, Environment.TickCount64);
                if (result != RitualSpendingPolicy.Acknowledgement.Confirmed)
                {
                    if (inputAllowed && !_settings.Pricing.RitualDeferAllTributeToKing && inventoryReadable
                        && !_ritualPurchaseRetried && _ritualPurchase.CanRetryPurchase(delivery)
                        && _ritualPendingPurchaseOffer is { } previous
                        && offers.Any(offer => offer.Server == previous && offer.Item.Address == _ritualPurchasedAddress)
                        && TryBuyRitualOffer(frame, observation, offers, threshold, new(RitualSpendingPolicy.Action.Buy, previous.Version), retry: true) == true)
                        return;
                    if (_settings.DebugMode.Value)
                        ReportRitualStatus(result == RitualSpendingPolicy.Acknowledgement.Pending && observation.Balance != observation.ServerBalance
                            ? "Purchase: waiting for the Tribute display to settle."
                            : $"Purchase offer {_ritualPendingPurchaseOffer?.Version}: {result} | Tribute {observation.Balance} | Server Tribute {observation.ServerBalance} | Inventory readable {inventoryReadable} | Delivered {delivered}");
                    return;
                }
                if (_ritualPendingPurchaseOffer is { } purchased) (_ritualPurchasedOffers ??= [])[purchased.Version] = purchased;
                if (_settings.DebugMode.Value)
                    ReportRitualStatus($"Purchase confirmed for #{_ritualPendingPurchaseOffer?.Version} by {(delivered ? "inventory delivery" : "matching Tribute debit and offer removal")} | Page {observation.Page} | Server Tribute {observation.ServerBalance} | {Environment.TickCount64 - _ritualPurchaseSentAt} ms", decision: true);
                if (_settings.Pricing.ShowRitualCurrencyMade && _ritualPendingPurchaseValue is > 0m and var value)
                {
                    decimal previous = _ritualEarnings is { } earnings && earnings.Area == frame.Area ? earnings.Value : 0m;
                    _ritualEarnings = (frame.Area, previous + value, frame.Prices.Rates);
                }
                ResetRitualState();
                observation = RememberRitualBalance(frame, observation);
                if (offers.Length == 0) _ritualVerifiedEmptyPage = (frame.Area, observation.Window, observation.Page);
            }
            if (_settings.Pricing.RitualDeferAllTributeToKing)
            {
                if (!HasPendingRitualStockAction)
                {
                    if (inputAllowed && observation.HasSettledTributeDisplay) FinishRitualPage(frame, observation, offers, threshold);
                    return;
                }
                inputAllowed = false;
            }
            if (_ritualSession == null)
            {
                if (!inputAllowed) return;
                if (!observation.Deferring && (offers.Length == 0 || RitualSpendingPolicy.PlanDeferrals(offers, threshold) is { Length: 0 }))
                {
                    FinishRitualPage(frame, observation, offers, threshold);
                    return;
                }
                int purchaseLimit = frame.Preferences.RitualPurchaseLimit;
                if (offers.AsValueEnumerable().Any(offer => offer.Server.Price > purchaseLimit
                    && offer.Server.Price <= (observation.Balance ?? observation.PendingBaseBalance)
                    && RitualSpendingPolicy.Qualifies(offer, threshold)))
                {
                    int? limit = ReadRitualPurchaseLimit(frame, observation, probe: !observation.Deferring);
                    if (limit == null && !observation.Deferring)
                    {
                        ReportRitualStatus("Checking the remaining rerolls and Tribute cost before an expensive purchase.");
                        return;
                    }
                    purchaseLimit = limit ?? purchaseLimit;
                }
                var purchase = RitualSpendingPolicy.ChoosePurchase(offers, threshold, observation.Balance, observation.Deferring, purchaseLimit);
                _ritualSessionArea = frame.Area;
                if (purchase.Kind == RitualSpendingPolicy.Action.Buy
                    && TryBuyRitualOffer(frame, observation, offers, threshold, purchase) != false) return;
                if (!observation.Deferring && (observation.Balance is not int balance || observation.ServerBalance != balance))
                {
                    ReportRitualStatus("Deferral: waiting for a verified Tribute balance before entering Defer mode.");
                    return;
                }
                var initial = RitualSpendingPolicy.DeferralSession.Create(observation, offers, threshold,
                    previewPurchases: purchase.Kind != RitualSpendingPolicy.Action.Buy, purchaseLimit: purchaseLimit);
                if (initial == null)
                {
                    if (_settings.DebugMode.Value)
                        ReportRitualStatus($"Deferral unavailable | Defer mode: {observation.Deferring} | Selected: {string.Join(", ", observation.Selection)} | Displayed Tribute: {observation.DisplayedBalance ?? observation.PendingBaseBalance} | Server Tribute: {observation.ServerBalance}");
                    return;
                }
                _ritualSessionWindow = observation.Window;
                _ritualSessionPage = observation.Page;
                _ritualSession = initial;
                ReportRitualPlan($"Deferral plan | Already in Defer mode {observation.Deferring} | Displayed Tribute {observation.DisplayedBalance} | Server Tribute {observation.ServerBalance} | Effective purchase limit {purchaseLimit}t",
                    observation with { Balance = observation.Balance ?? observation.PendingBaseBalance }, offers, threshold);
            }
            RitualSpendingPolicy.DeferralSession session = _ritualSession;
            long now = Environment.TickCount64;
            bool confirmingDeferral = session.AwaitingConfirmation;
            bool awaitingDeferralAction = session.HasPendingAction;
            RitualSpendingPolicy.DeferralCommand command = session.Next(observation, offers, inputAllowed, now);
            if (session.LastRejectedDeferral is int rejected
                && offers.FirstOrDefault(offer => offer.Server.Version == rejected).Item is { Address: not 0 } rejectedItem)
            {
                if (_ritualRejectedDeferrals is not { } known || (known.Area, known.Window, known.Page) != (frame.Area, observation.Window, observation.Page))
                    _ritualRejectedDeferrals = (frame.Area, observation.Window, observation.Page, []);
                if (_ritualRejectedDeferrals.Value.Offers.Add((rejectedItem.Version, rejectedItem.Address)))
                    ReportRitualStatus($"Page {observation.Page} | Offer {rejected}: deferral did not select it. Reconsidering for purchase. | Game status '{observation.Status}'", decision: true);
            }
            if (command.Step == RitualSpendingPolicy.DeferralStep.Complete)
            {
                if (awaitingDeferralAction && _settings.DebugMode.Value)
                    ReportRitualStatus($"Deferral {(confirmingDeferral ? "confirmed" : "cancelled")} | Page {observation.Page} | Server Tribute {observation.ServerBalance} | Protected offers {string.Join(", ", observation.Protected)}", decision: true);
                if (confirmingDeferral)
                {
                    observation = RememberRitualBalance(frame, observation);
                    if (offers.Length == 0) _ritualVerifiedEmptyPage = (frame.Area, observation.Window, observation.Page);
                }
                bool unresolved = RitualSpendingPolicy.PlanDeferrals(offers, threshold) is { Length: > 0 };
                if (session.LastSkippedVersion.HasValue && (session.Cancelled || unresolved))
                {
                    if (inputAllowed) FinishRitualPage(frame, observation, offers, threshold, closeOnly: true);
                    return;
                }
                if (unresolved) ResetRitualState();
                else if (inputAllowed) FinishRitualPage(frame, observation, offers, threshold);
                return;
            }
            if (_settings.DebugMode.Value)
            {
                string fee = session.LastMeasuredFee is { } measured ? $" | Offer {measured.Version} fee: {measured.Cost} Tribute" : string.Empty;
                string skipped = session.LastSkippedVersion is int skippedVersion ? $" | Last skipped offer: {skippedVersion}" : string.Empty;
                string pending = command.Step is RitualSpendingPolicy.DeferralStep.Wait or RitualSpendingPolicy.DeferralStep.Blocked
                    ? $" | Defer mode: {observation.Deferring} | Selected: {string.Join(", ", observation.Selection)} | Pending fee: {observation.PendingCost} | Preview Tribute: {observation.PendingBaseBalance} | Server Tribute: {observation.ServerBalance} | Game status '{observation.Status}'" : string.Empty;
                if (confirmingDeferral)
                    pending += $" | Displayed Tribute: {observation.DisplayedBalance} | Protected: {string.Join(", ", observation.Protected)}";
                ReportRitualStatus($"Deferral: {command.Step}{fee}{skipped}{pending}");
            }
            bool itemClick = command.Step is RitualSpendingPolicy.DeferralStep.Select or RitualSpendingPolicy.DeferralStep.Deselect;
            Element? target = command.Step is RitualSpendingPolicy.DeferralStep.Enter or RitualSpendingPolicy.DeferralStep.Cancel ? frame.Window.DeferToggle
                : itemClick
                    ? frame.Offers.FirstOrDefault(offer => offer.Version == command.Version).Element
                    : command.Step == RitualSpendingPolicy.DeferralStep.Confirm ? frame.Window.PrimaryActionButton : null;
            bool IsDeferConfirmation() => command.Step != RitualSpendingPolicy.DeferralStep.Confirm
                || RitualSpendingPolicy.IsDeferralConfirmation(frame.Window.IsDeferring, frame.Window.PrimaryActionButton.GetChildAtIndex(0)?.TextNoTags);
            if (target is not { IsValid: true, IsVisible: true, Address: not 0 } || !LabelGeometry.TryGetElementRect(target, out RectangleF rect)
                || rect.Width <= 0 || rect.Height <= 0 || !IsDeferConfirmation() || !ClickAutomationSupport.IsClickableInEitherSpace(rect.Center, "Ritual"))
            {
                if (_settings.DebugMode.Value && command.Step is not (RitualSpendingPolicy.DeferralStep.Wait or RitualSpendingPolicy.DeferralStep.Blocked))
                    ReportRitualStatus($"Deferral {command.Step}: control unavailable or obstructed | Page {observation.Page} | Offer {command.Version} | Visible {target?.IsVisible} | Button '{frame.Window.PrimaryActionButton?.GetChildAtIndex(0)?.TextNoTags}'");
                return;
            }
            long targetAddress = target.Address;
            bool Check()
            {
                var current = RitualOverlay?.Current(_settings);
                return _settings.Pricing == frame.Preferences && _settings.Pricing.RitualDeferAndBuy.Enabled && !_settings.Pricing.RitualDeferAllTributeToKing
                    && current != null && current.WindowAddress == frame.WindowAddress && current.Area == frame.Area
                    && current.Prices == frame.Prices && ReadRitualObservation(current, out var currentOffers, out _) is { } fresh
                    && !RitualSpendingPolicy.BlocksInput(currentOffers)
                    && fresh.PendingCost == observation.PendingCost
                    && (command.Step != RitualSpendingPolicy.DeferralStep.Enter || fresh.Balance is int balance && fresh.ServerBalance == balance)
                    && (!itemClick
                        || target is NormalInventoryItem liveItem && liveItem.ItemVersion == command.Version
                            && current.Offers.Any(item => item.Version == command.Version && item.Address == targetAddress
                                && liveItem.Item?.Address == item.ItemAddress))
                    && session.Next(fresh, currentOffers, true, Environment.TickCount64) == command
                    && target.IsValid && target.IsVisible && target.Address == targetAddress
                    && LabelGeometry.TryGetElementRect(target, out RectangleF live) && live == rect
                    && IsDeferConfirmation() && ClickAutomationSupport.IsClickableInEitherSpace(live.Center, "Ritual");
            }
            if (ClickRitualControl(target, rect, Check))
            {
                session.Sent(command, observation, offers, Environment.TickCount64);
                if (_settings.DebugMode.Value)
                    ReportRitualStatus($"Page {observation.Page} | Deferral: clicked {command.Step}"
                        + (itemClick ? $" offer {command.Version}" : command.Step == RitualSpendingPolicy.DeferralStep.Confirm
                            ? $" | Fee {observation.PendingCost} Tribute | Selected: {string.Join(", ", observation.Selection)} | Tribute reserved for purchases: {session.ReservedPurchaseCost}"
                            : string.Empty), decision: true);
            }
            else if (_settings.DebugMode.Value)
                ReportRitualStatus($"Deferral {command.Step}: input was guarded | Page {observation.Page} | Offer {command.Version} | Pending fee {observation.PendingCost}");
        }
        catch (Exception error) { ReportRitualStatus($"Read or input error: {error.GetType().Name}"); }
    }

    private bool AcknowledgeRitualOffering(RitualSpendingPolicy.Observation observation)
    {
        if (_ritualTributeOffer is not { } offer) return true;
        var result = offer.Update(observation, Environment.TickCount64);
        if (_settings.DebugMode.Value)
            ReportRitualStatus(result == RitualSpendingPolicy.Acknowledgement.Pending && observation.Balance != observation.ServerBalance
                ? "Offer Tribute: waiting for the Tribute display to settle."
                : $"Offer Tribute: {result} | Page {observation.Page} | Displayed Tribute {observation.DisplayedBalance} | Server Tribute {observation.ServerBalance}",
                decision: result == RitualSpendingPolicy.Acknowledgement.Confirmed);
        if (result != RitualSpendingPolicy.Acknowledgement.Confirmed) return false;
        _ritualTributeOffer = null;
        return true;
    }

    private static RitualSpendingPolicy.OfferingControl ReadOfferingControl(Element? button, bool settled)
    {
        if (button is not { IsValid: true, Address: not 0 }
            || !RitualSpendingPolicy.IsTributeOffering(false, button.GetChildAtIndex(0)?.TextNoTags))
            return RitualSpendingPolicy.OfferingControl.Unverified;
        if (button is { IsVisible: true, IsActive: true }) return RitualSpendingPolicy.OfferingControl.Available;
        return settled && button is { IsVisible: false, IsVisibleLocal: false }
            ? RitualSpendingPolicy.OfferingControl.Hidden : RitualSpendingPolicy.OfferingControl.Unverified;
    }

    private static int? RemainingRitualRerolls(Element? control)
        => control is { IsValid: true, IsVisible: true }
            && int.TryParse(control.GetChildAtIndex(0)?.TextNoTags, out int count) && count >= 0 ? count : null;

    private int? ReadRitualRerollCost(RitualPriceOverlay.Frame frame, int page, Element? control)
    {
        int? cost = control?.Tooltip is { IsVisible: true } tooltip ? RitualSpendingPolicy.RerollCost(tooltip.TextNoTags) : null;
        if (cost is int price) _ritualRerollCost = (frame.Area, frame.WindowAddress, page, price);
        return cost;
    }

    private int? KnownRitualRerollCost(RitualPriceOverlay.Frame frame, int page)
        => _ritualRerollCost is { } known && known.Area == frame.Area && known.Window == frame.WindowAddress && known.Page == page ? known.Cost : null;

    private int? ReadRitualPurchaseLimit(RitualPriceOverlay.Frame frame, RitualSpendingPolicy.Observation observation, bool probe = false)
    {
        PricingPreferences preferences = frame.Preferences;
        if (!preferences.RitualRerollAfterProcessing) return int.MaxValue;
        Element? reroll = frame.Window.RerollButton;
        int? remaining = RemainingRitualRerolls(reroll);
        int? cost = remaining > 0 ? ReadRitualRerollCost(frame, observation.Page, reroll) ?? KnownRitualRerollCost(frame, observation.Page) : null;
        if (probe && remaining > 0 && cost == null && reroll is { Address: not 0 }
            && LabelGeometry.TryGetElementRect(reroll, out RectangleF rect) && rect.Width > 0 && rect.Height > 0
            && !IsInsideElement(_gameController.IngameState?.UIHoverElement, reroll))
        {
            RectangleF gameWindow = GameWindowRectResolver.Resolve(_gameController);
            LockedInteractionDispatcher.PerformRitualHover(rect.Center + new Vector2(gameWindow.X, gameWindow.Y), _gameController,
                () => _settings.Pricing == preferences && EntityEventHub.Instance.AreaRevision == frame.Area
                    && _gameController.IngameState?.IngameUi?.RitualWindow is { IsValid: true, IsVisible: true, IsDeferring: false } current
                    && current.Address == frame.WindowAddress && current.RerollButton?.Address == reroll.Address
                    && LabelGeometry.TryGetElementRect(reroll, out RectangleF live) && live == rect
                    && ClickAutomationSupport.IsClickableInEitherSpace(live.Center, "Ritual"));
        }
        return RitualSpendingPolicy.PurchaseLimit(preferences.RitualPurchaseLimit, true, remaining, cost, observation.ServerBalance ?? 0);
    }

    private void FinishRitualPage(RitualPriceOverlay.Frame frame, RitualSpendingPolicy.Observation observation,
        RitualSpendingPolicy.JoinedOffer[] offers, decimal? threshold, bool closeOnly = false)
    {
        PricingPreferences preferences = _settings.Pricing;
        bool offerAll = preferences.RitualDeferAllTributeToKing;
        RitualWindow window = frame.Window;
        int area = frame.Area;
        bool rerollEnabled = !closeOnly && !offerAll && preferences.RitualRerollAfterProcessing;
        bool offerEnabled = !closeOnly && (offerAll || preferences.RitualOfferLeftoverTribute);
        if (!rerollEnabled && !offerEnabled && !preferences.RitualCloseFavoursAfterProcessing) return;
        if (RitualSpendingPolicy.BlocksInput(offers))
        {
            ReportRitualStatus("Favours remain open because some offers are unpriced. See Pricing for the affected items.");
            return;
        }
        if (observation.Deferring || observation.Balance is not int balance || observation.ServerBalance != balance || observation.Selection.Length != 0) return;
        bool CanFinish(RitualSpendingPolicy.JoinedOffer[] stock) => closeOnly || offerAll || RitualSpendingPolicy.CanReroll(stock, threshold, balance, true, 0,
            verifiedEmpty: _ritualVerifiedEmptyPage == (area, observation.Window, observation.Page));
        if (!CanFinish(offers))
        {
            ReportRitualStatus("Favours remain open because the page still has unresolved offers or incomplete data.");
            return;
        }

        _ritualSessionArea = area;
        Element? reroll = rerollEnabled ? window.RerollButton : null;
        int? ReadCost() => ReadRitualRerollCost(frame, observation.Page, reroll);
        int? KnownCost() => KnownRitualRerollCost(frame, observation.Page);
        int? remaining = RemainingRitualRerolls(reroll);
        if (remaining > 0) ReadCost();
        bool RerollUnavailable(int? count) => RitualSpendingPolicy.RerollUnavailable(rerollEnabled, count, KnownCost(), balance);
        bool finished = RerollUnavailable(remaining);
        bool awaitingOffer = finished && offerEnabled && balance > 0;
        Element? offerButton = awaitingOffer ? window.PrimaryActionButton : null;
        var offeringControl = ReadOfferingControl(offerButton, observation.HasSettledTributeDisplay);
        var completion = RitualSpendingPolicy.CompletePage(balance, offerEnabled, preferences.RitualCloseFavoursAfterProcessing, offeringControl);
        bool offerTribute = finished && completion == RitualSpendingPolicy.Completion.OfferTribute;
        if (finished && completion == RitualSpendingPolicy.Completion.Wait)
        {
            ReportRitualStatus(awaitingOffer && offeringControl == RitualSpendingPolicy.OfferingControl.Unverified
                ? "Waiting for the verified Offer Tribute to the King control."
                : "Favours remain open because automatic closing is disabled.");
            return;
        }
        if (!finished && remaining is not > 0)
        {
            ReportRitualStatus("Favours remain open because the remaining reroll count is unreadable.");
            return;
        }
        // The visible close control is child 12. Child 2 is the hidden outer frame control.
        Element? button = finished ? offerTribute ? offerButton : window.GetChildAtIndex(12) : reroll;
        string action = offerTribute ? "Offer Tribute" : finished ? "Close Favours" : "Reroll";
        if (button is not { IsValid: true, IsVisible: true, Address: not 0 } || finished && !button.IsActive
            || !LabelGeometry.TryGetElementRect(button, out RectangleF rect) || rect.Width <= 0 || rect.Height <= 0
            || !ClickAutomationSupport.IsClickableInEitherSpace(rect.Center, "Ritual"))
        {
            if (_settings.DebugMode.Value) ReportRitualStatus($"{action} control is unavailable or obstructed.");
            return;
        }

        long address = button.Address;
        (RitualPriceOverlay.Frame Frame, RitualSpendingPolicy.Observation Observation, RitualSpendingPolicy.JoinedOffer[] Offers)? checkedStock = null;
        RitualSpendingPolicy.Observation? ReadCurrent()
        {
            if (RitualOverlay?.Current(_settings) is not { } priced || priced.WindowAddress != observation.Window || priced.Area != area
                || priced.Prices != frame.Prices || ReadRitualObservation(priced, out var freshOffers, out _) is not { } fresh
                || RitualSpendingPolicy.BlocksInput(freshOffers) || !CanFinish(freshOffers) || offerAll && !fresh.HasSettledTributeDisplay)
                return null;
            if (_settings.DebugMode.Value && !finished) checkedStock = (priced, fresh, freshOffers);
            return fresh;
        }
        bool Check()
            => _settings.Pricing == preferences && EntityEventHub.Instance.AreaRevision == area
                && _gameController.IngameState?.IngameUi?.RitualWindow is { IsValid: true, IsVisible: true } current
                && current.Address == observation.Window && ReadCurrent() is { } state && state.Page == observation.Page
                && !state.Deferring && state.Balance == balance && state.ServerBalance == balance && state.Selection.Length == 0
                && button is { IsValid: true, IsVisible: true } && button.Address == address
                && LabelGeometry.TryGetElementRect(button, out RectangleF live) && live == rect
                && ClickAutomationSupport.IsClickableInEitherSpace(live.Center, "Ritual")
                && (finished ? button.IsActive && RerollUnavailable(rerollEnabled ? RemainingRitualRerolls(current.RerollButton) : null) && (offerTribute
                    ? current.PrimaryActionButton?.Address == address
                        && ReadOfferingControl(current.PrimaryActionButton, state.HasSettledTributeDisplay) == RitualSpendingPolicy.OfferingControl.Available
                    : current.GetChildAtIndex(12)?.Address == address && (!awaitingOffer
                        || ReadOfferingControl(current.PrimaryActionButton, state.HasSettledTributeDisplay) == RitualSpendingPolicy.OfferingControl.Hidden))
                    : current.RerollButton is { } liveReroll && liveReroll.Address == address
                        && RemainingRitualRerolls(liveReroll) is int count && count > 0 && !RerollUnavailable(count));

        int[]? closingVersions = finished && !offerTribute ? ReadRitualCloseVersions(window) : null;
        int? cost = null;
        if (!ClickRitualControl(button, rect, Check, finished ? null : () => (cost = ReadCost()) is >= 0 && cost <= balance && button.IsActive))
        {
            if (_settings.DebugMode.Value) ReportRitualStatus($"{action} input was guarded | Tribute {balance} | Reroll cost {KnownCost()} | Remaining {remaining}");
            return;
        }
        if (offerTribute)
        {
            _ritualTributeOffer = new();
            _ritualTributeOffer.Begin(new(RitualSpendingPolicy.TransactionKind.OfferTribute, observation.Window, observation.Page,
                balance, balance, 0, [], Environment.TickCount64 + 2000));
            if (_settings.DebugMode.Value)
                ReportRitualPlan($"Offering {balance} {(offerAll ? "Tribute" : "leftover Tribute")} to the King | Reroll enabled {rerollEnabled} | Cost {KnownCost()} | Remaining {remaining}", observation, offers, threshold);
            return;
        }
        if (finished)
        {
            long now = Environment.TickCount64;
            _ritualClosing = new(area, observation.Window, balance, closingVersions, now + RitualCloseVerificationMs, now + RitualCloseRetryMs, false,
                preferences, RequiresHiddenOfferingControl: awaitingOffer);
            if (_settings.DebugMode.Value)
                ReportRitualStatus($"Closing completed Favours | Page {observation.Page} | Tribute {balance} | Offering control {offeringControl} | Reroll cost {KnownCost()} | Remaining rerolls {remaining}", decision: true);
            return;
        }
        _ritualRerollPage = observation.Page;
        _ritualRerollOriginalVersions = offers.Select(offer => offer.Server.Version).ToHashSet();
        _ritualRerollSentAt = Environment.TickCount64;
        _ritualReroll = new();
        _ritualReroll.Begin(new(RitualSpendingPolicy.TransactionKind.Reroll, observation.Window, observation.Page, balance,
            cost!.Value, 0, [], _ritualRerollSentAt + 2000));
        if (checkedStock is { } checkedRead) ReportRitualRerollRead("dispatch checked", checkedRead.Frame, checkedRead.Observation, checkedRead.Offers);
        ReportRitualPlan($"Reroll: clicked | Expected page {observation.Page + 1} | Listed cost {cost.Value} Tribute", observation, offers, threshold);
    }

    private static int[]? ReadRitualCloseVersions(RitualWindow window)
    {
        if (window.Items is not { Count: <= 512 } items) return null;
        var versions = items.AsValueEnumerable()
            .Select(item => item is { IsValid: true, Address: not 0 } ? item.ItemVersion : 0).OrderBy(version => version).ToArray();
        return versions.Length == items.Count && (versions.Length == 0 || versions[0] > 0)
            && versions.Distinct().Count() == versions.Length ? versions : null;
    }

    private void TryCloseReopenedRitual(RitualSpendingPolicy.CloseVerification closing)
    {
        bool Matches(RitualWindow? window)
            => window is { IsValid: true, IsVisible: true, IsDeferring: false, Address: not 0 }
                && _gameController.IngameState?.ServerData?.RitualState is { Address: not 0 } shop
                && (!closing.RequiresHiddenOfferingControl
                    || ReadOfferingControl(window.PrimaryActionButton, RitualSpendingPolicy.TryParseTribute(
                        window.GetChildAtIndex(7)?.GetChildAtIndex(1)?.TextNoTags, out int displayed) && displayed == shop.Tribute)
                    == RitualSpendingPolicy.OfferingControl.Hidden)
                && !(RitualOverlay?.Current(_settings) is { } frame && frame.WindowAddress == window.Address
                    && frame.Offers.AsValueEnumerable().Any(frame.NeedsReview))
                && closing.CanReclose(EntityEventHub.Instance.AreaRevision, window.Address, shop.Tribute,
                    ReadRitualCloseVersions(window), Environment.TickCount64);
        RitualWindow? window = _gameController.IngameState?.IngameUi?.RitualWindow;
        if (!Matches(window))
        {
            ReportRitualStatus("Close verification: waiting for the completed offers and Tribute to match");
            if (Environment.TickCount64 >= closing.Until) _ritualClosing = null;
            return;
        }
        Element? button = window?.GetChildAtIndex(12);
        if (button is not { IsValid: true, IsVisible: true, IsActive: true, Address: not 0 }
            || !LabelGeometry.TryGetElementRect(button, out RectangleF rect) || rect.Width <= 0 || rect.Height <= 0
            || !ClickAutomationSupport.IsClickableInEitherSpace(rect.Center, "Ritual"))
        {
            ReportRitualStatus("Close verification: the Favours close button is unavailable or obstructed");
            return;
        }

        long address = button.Address;
        bool Check() => _settings.Pricing == closing.Preferences && _ritualClosing == closing
            && _inputHandler.IsClickHotkeyActiveForCurrentInputState()
            && _gameController.IngameState?.IngameUi?.RitualWindow is { } current && Matches(current)
            && current.GetChildAtIndex(12)?.Address == address && button.Address == address
            && button is { IsValid: true, IsVisible: true, IsActive: true }
            && LabelGeometry.TryGetElementRect(button, out RectangleF live) && live == rect
            && ClickAutomationSupport.IsClickableInEitherSpace(live.Center, "Ritual");
        if (ClickRitualControl(button, rect, Check))
        {
            long now = Environment.TickCount64;
            _ritualClosing = closing with { Closed = false, Until = closing.Closed ? now + RitualCloseVerificationMs : closing.Until, RetryAt = now + RitualCloseRetryMs };
            ReportRitualStatus(closing.Closed ? "Closed the reopened Favours window" : "Retried closing the still-visible Favours window", decision: true);
        }
        else ReportRitualStatus("Close verification: Favours close input was guarded");
    }

    // A failed dispatch is retried. Only a verified lack of inventory space permits deferral instead.
    private bool? TryBuyRitualOffer(RitualPriceOverlay.Frame frame,
        RitualSpendingPolicy.Observation observation, RitualSpendingPolicy.JoinedOffer[] offers, decimal? threshold, RitualSpendingPolicy.Decision decision, bool retry = false)
    {
        var offer = frame.Offers.FirstOrDefault(item => item.Version == decision.Id);
        NormalInventoryItem? target = offer.Element;
        if (_inventory == null || target is not { IsValid: true, IsVisible: true, Address: not 0, Item: { IsValid: true, Address: not 0 } ritualItem }
            || ritualItem.Address != offer.ItemAddress
            || observation.Balance is not int balance) return null;
        var priced = offers.First(item => item.Item.Version == decision.Id);
        InventoryFitResult fit = _inventory.GetFreshItemFit(ritualItem, _gameController);
        if (!fit.HasSpace)
        {
            if (_settings.DebugMode.Value)
                ReportRitualStatus($"Purchase offer {offer.Version}: {fit.Status} | Item {fit.ItemWidth}x{fit.ItemHeight} | Inventory {fit.InventoryWidth}x{fit.InventoryHeight} | Cost {priced.Server.Price} | Tribute {balance}");
            return fit.Status == InventoryFitStatus.NoFit ? false : null;
        }
        if (!LabelGeometry.TryGetElementRect(target, out RectangleF rect)
            || !ClickAutomationSupport.IsClickableInEitherSpace(rect.Center, "Ritual")) return null;
        if (!_inventory.TryReadCurrentInventoryItems(_gameController, out IReadOnlyList<Entity> inventory))
        {
            ReportRitualStatus("Purchase waiting for readable backpack item identities.");
            return null;
        }
        HashSet<long> before = inventory.Select(item => item.Address).ToHashSet();
        if (before.Contains(offer.ItemAddress)) return null;
        string? unique = ReadRitualUniqueName(ritualItem);
        (string Path, string? Unique, int Quantity, int Before)? delivery = null;
        if (ritualItem.Path is { Length: > 0 } path)
        {
            int quantity = unique != null ? 1 : InventoryStackMatchService.TryReadStackSize(ritualItem.GetComponent<StackComponent>(), out int size) ? size : 0;
            if (quantity > 0 && CountRitualItems(inventory, path, unique) is int total)
                delivery = (path, unique, quantity, total);
        }
        long targetAddress = target.Address;
        int PurchaseLimit(RitualPriceOverlay.Frame current, RitualSpendingPolicy.Observation fresh)
            => priced.Server.Price <= current.Preferences.RitualPurchaseLimit ? current.Preferences.RitualPurchaseLimit
                : ReadRitualPurchaseLimit(current, fresh) ?? current.Preferences.RitualPurchaseLimit;
        string failure = "input dispatch, final hover, or cursor guard rejected the click";
        bool Require(bool condition, string reason)
        {
            if (!condition) failure = reason;
            return condition;
        }
        bool Check()
        {
            var current = RitualOverlay?.Current(_settings);
            if (!Require(_settings.Pricing == frame.Preferences && !_settings.Pricing.RitualDeferAllTributeToKing, "settings changed")
                || !Require(current != null, "current pricing frame unavailable")
                || !Require(current!.WindowAddress == frame.WindowAddress && current.Area == frame.Area && current.Prices == frame.Prices, "window, area, or pricing sources changed")) return false;
            var fresh = ReadRitualObservation(current, out var currentOffers, out string reason);
            if (fresh == null) { failure = $"observation unavailable: {reason}"; return false; }
            if (!Require(!RitualSpendingPolicy.BlocksInput(currentOffers), "an offer requires review or has no price")
                || !Require(current.Offers.Any(item => item.Version == offer.Version && item.Address == targetAddress && item.ItemAddress == offer.ItemAddress), "target absent from current pricing frame")
                || !Require(!fresh.Value.Deferring && fresh.Value.Balance == balance && fresh.Value.Page == observation.Page && fresh.Value.Selection.Length == 0 && fresh.Value.ServerBalance == balance, "page, mode, selection, or tribute changed")
                || !Require(RitualSpendingPolicy.ChoosePurchase(currentOffers, threshold, balance, purchaseLimit: PurchaseLimit(current, fresh.Value)) == decision, "purchase selection changed")
                || !Require(currentOffers.Any(item => item.Item == priced.Item && item.Server == priced.Server), "target quote or server offer changed")
                || !Require(target.IsValid && target.IsVisible && target.Address == targetAddress && target.ItemVersion == offer.Version && target.Item?.Address == offer.ItemAddress, "target element changed or became invalid")
                || !Require(LabelGeometry.TryGetElementRect(target, out RectangleF live) && live == rect, "target rectangle changed or became unreadable")
                || !Require(_inventory.GetFreshItemFit(ritualItem, _gameController).HasSpace, "inventory fit recheck failed")
                || !Require(_inventory.TryReadCurrentInventoryItems(_gameController, out IReadOnlyList<Entity> currentInventory), "inventory identities unreadable")
                || !Require(!currentInventory.Any(item => item.Address == offer.ItemAddress), "target already in inventory")
                || !Require(delivery == null || CountRitualItems(currentInventory, delivery.Value.Path, delivery.Value.Unique) == delivery.Value.Before, "matching inventory quantity changed")
                || !Require(ClickAutomationSupport.IsClickableInEitherSpace(live.Center, "Ritual"), "target position obstructed")) return false;
            return true;
        }
        if (!ClickRitualControl(target, rect, Check, controlLeftClick: true, reportFailure: reason => failure = reason))
        {
            string status = $"Purchase offer {offer.Version} input guarded: {failure} | Page {observation.Page} | Cost {priced.Server.Price} | Tribute {balance}";
            ReportRitualStatus(status);
            return null;
        }
        _ritualPurchase = new();
        _ritualPurchaseRetried = retry;
        var page = (frame.Area, observation.Window, observation.Page);
        if (_ritualPurchasePage != page) _ritualPurchasedOffers = null;
        _ritualPurchasePage = page;
        _ritualPendingPurchaseOffer = priced.Server;
        _ritualPendingPurchaseValue = priced.Item.Value;
        _ritualPurchasedAddress = offer.ItemAddress;
        _ritualPurchaseSentAt = Environment.TickCount64;
        _ritualInventoryBefore = before;
        _ritualPurchasedQuantity = delivery;
        _ritualPurchase.Begin(new(RitualSpendingPolicy.TransactionKind.Buy, observation.Window, observation.Page, balance,
            priced.Server.Price, offer.Version, [], _ritualPurchaseSentAt + RitualPurchaseTimeoutMs));
        if (_settings.DebugMode.Value)
            ReportRitualPlan($"Purchase{(retry ? " retry" : string.Empty)}: Ctrl-clicked offer {offer.Version} ({offer.Diagnostic?.Unique ?? offer.Diagnostic?.Base}) | Cost {priced.Server.Price} Tribute",
                observation, offers, threshold);
        return true;
    }

    private static string? ReadRitualUniqueName(Entity item)
        => item.GetComponent<Mods>() is { ItemRarity: ItemRarity.Unique, Identified: true, UniqueName.Length: > 0 } mods ? mods.UniqueName : null;

    private static int? CountRitualItems(IReadOnlyList<Entity> inventory, string path, string? unique)
    {
        int total = 0;
        foreach (Entity item in inventory)
        {
            if (item.Path != path) continue;
            if (unique != null)
            {
                if (ReadRitualUniqueName(item) == unique) total++;
                continue;
            }
            if (!InventoryStackMatchService.TryReadStackSize(item.GetComponent<StackComponent>(), out int count) || count <= 0)
                return null;
            total += count;
        }
        return total;
    }

    private bool ClickRitualControl(Element target, RectangleF rect, Func<bool> check, Func<bool>? checkAfterHover = null, bool controlLeftClick = false, Action<string>? reportFailure = null)
    {
        RectangleF gameWindow = GameWindowRectResolver.Resolve(_gameController);
        bool FinalHover()
        {
            bool valid = IsInsideElement(_gameController.IngameState?.UIHoverElement, target) && checkAfterHover?.Invoke() != false;
            if (!valid) reportFailure?.Invoke("final hover no longer matches the target");
            return valid;
        }
        bool sent = LockedInteractionDispatcher.PerformClick(rect.Center + new Vector2(gameWindow.X, gameWindow.Y), target, _gameController,
            validateSettledHover: hovered => IsInsideElement(hovered, target) && checkAfterHover?.Invoke() != false, canDispatchClick: check,
            finalDispatchCheck: () => FinalHover(),
            ritualWindowClick: true, controlLeftClick: controlLeftClick, reportFailure: reportFailure);
        if (sent) _lastRitualActionAt = Environment.TickCount64;
        return sent;
    }

    private RitualSpendingPolicy.Observation? ReadRitualObservation(RitualPriceOverlay.Frame frame,
        out RitualSpendingPolicy.JoinedOffer[] offers, out string reason)
    {
        offers = [];
        if (frame.Prices.Market == null) { reason = "Pricing snapshot unavailable"; return null; }
        var server = _gameController.IngameState?.ServerData;
        reason = server == null ? "Server data unavailable" : "Not all altars are complete";
        if (server is not { RitualsTotal: > 0 } || server.RitualsCompleted != server.RitualsTotal) return null;

        reason = "Ritual window or offer sources incomplete";
        if (server.RitualState is not { Items: { Count: <= 512 } items } state || frame.Page is not int hostPage
            || hostPage != state.RerollsPerformed || !frame.Complete || !frame.Window.IsValid || !frame.Window.IsVisible
            || frame.Window.Items is not { Count: <= 512 } visibleItems || !RitualPriceOverlay.MatchesStock(visibleItems, frame.Offers)
            || frame.Window.Address != frame.WindowAddress)
        {
            if (_settings.DebugMode.Value && _ritualReroll != null)
            {
                var live = frame.Window.Items;
                var stock = server.RitualState?.Items;
                reason += $" | Frame page {frame.Page} | Host page {server.RitualState?.RerollsPerformed} | Complete {frame.Complete} | Window valid {frame.Window.IsValid} visible {frame.Window.IsVisible} | Frame UI: {string.Join(", ", frame.Offers.Select(offer => offer.Version))} | Live UI ({live?.Count}): {(live == null ? "unavailable" : string.Join(", ", live.Take(512).Select(item => item?.ItemVersion.ToString() ?? "?")))} | Server ({stock?.Count}): {(stock == null ? "unavailable" : string.Join(", ", stock.Take(512).Select(item => item == null ? "?" : $"{item.Version}:{item.State}/{item.Price}")))}";
            }
            return null;
        }

        var serverOffers = items.Select(offer => new RitualSpendingPolicy.ServerOffer(offer.Version, offer.Price, offer.IsSelected, offer.State, offer.BasePrice)).ToArray();
        int page = RitualPage(frame.Area, frame.WindowAddress, hostPage);
        bool purchasePage = _ritualPurchasePage == (frame.Area, frame.WindowAddress, page);
        var rejected = _ritualRejectedDeferrals is { } known && (known.Area, known.Window, known.Page) == (frame.Area, frame.WindowAddress, page)
            ? known.Offers : null;
        var joined = RitualSpendingPolicy.JoinOffers(
            frame.Offers.Select(offer => new RitualSpendingPolicy.ItemQuote(offer.Version, offer.Price, offer.ItemAddress, offer.Position,
                offer.IgnoreMissingPrice, offer.Pause, offer.ExcludeFromSpending, rejected?.Contains((offer.Version, offer.ItemAddress)) == true)).ToArray(),
            serverOffers, purchasePage ? _ritualPurchasedOffers : null, purchasePage ? _ritualPendingPurchaseOffer : null);
        if (joined == null)
        {
            if (_settings.DebugMode.Value)
                reason = $"Ritual offers could not be matched on page {page} | UI versions: {string.Join(", ", frame.Offers.Select(offer => offer.Version))} | Server: {string.Join(", ", serverOffers.Select(offer => $"{offer.Version}:{offer.State}/{offer.Price}"))}";
            return null;
        }
        offers = joined;
        string? text = frame.Window.GetChildAtIndex(7)?.GetChildAtIndex(1)?.TextNoTags;
        int serverBalance = state.Tribute;
        bool awaitingDebit = _ritualPurchase != null || _ritualReroll != null || _ritualTributeOffer != null || _ritualSession?.AwaitingConfirmation == true;
        bool trustSettledBalance = !awaitingDebit && _ritualSettledBalance == (frame.Area, frame.WindowAddress, page, serverBalance);
        bool deferring = frame.Window.IsDeferring;
        bool zeroFee = deferring && _ritualSession?.IsFreePreview(frame.WindowAddress, page,
                RitualSpendingPolicy.TryParseTribute(text, out int displayed) ? displayed : null, serverBalance, offers,
                frame.Window.StatusText) == true;
        var observation = RitualSpendingPolicy.CaptureObservation(frame.WindowAddress, page, deferring, text, offers,
            serverOffers.Where(offer => offer.State == RitualServerDataItemState.Deferred).Select(offer => offer.Version).ToArray(),
            allowUnreadableBalance: awaitingDebit || trustSettledBalance, allowZeroFeeSelection: zeroFee);
        reason = "Ritual price snapshot changed during read";
        if (observation == null && _settings.DebugMode.Value)
        {
            string detail = deferring && offers.Any(offer => offer.Server.Selected)
                ? "Deferral: waiting for the pending fee after selection" : "Ritual Tribute or mode unreadable";
            reason = $"{detail} on page {page} | Label: '{text}'";
        }
        if (observation == null) return null;
        if (state.RerollsPerformed != hostPage) { reason = "Ritual host page changed during read"; return null; }
        if (frame.Window.Items is not { Count: <= 512 } currentItems || !RitualPriceOverlay.MatchesStock(currentItems, frame.Offers))
        { reason = "Ritual live stock changed during read"; return null; }
        if (!ReferenceEquals(RitualOverlay?.Current(_settings)?.Offers, frame.Offers))
        { reason = "Ritual pricing frame replaced or unavailable during read"; return null; }
        return observation.Value with
        {
            Balance = trustSettledBalance && !observation.Value.Deferring ? serverBalance : observation.Value.Balance,
            ServerBalance = serverBalance,
            Status = deferring ? frame.Window.StatusText : null
        };
    }
}
