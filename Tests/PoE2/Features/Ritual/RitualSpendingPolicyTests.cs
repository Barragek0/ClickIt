namespace ClickIt.Tests.PoE2.Features.Ritual;

using global::ClickIt.Features.Pricing;

[TestClass]
public class RitualSpendingPolicyTests
{
    [DataTestMethod]
    [DataRow("Mageblood")]
    [DataRow("temporalis")]
    [DataRow(" Mirror of Kalandra ")]
    [DataRow("Headhunter")]
    public void NamedRewardsPauseWithAnIncorrectlyLowOrMissingQuote(string name)
    {
        foreach (decimal? value in new decimal?[] { null, 0.001m, 200m })
            RitualSpendingPolicy.ReviewOffer(name, false, false, value, true, 500m, false, 1m)
                .Should().Be(RitualSpendingPolicy.Review.ProtectedName);
    }

    [TestMethod]
    public void ReviewProtectsThresholdPriceRangesAndOmensOnlyUniques()
    {
        RitualSpendingPolicy.ReviewOffer("Offer", false, false, 20m, false, 20m, false, 0.1m).Should().Be(RitualSpendingPolicy.Review.HighValue);
        RitualSpendingPolicy.ReviewOffer("Offer", false, false, 19.99m, false, 20m, false, 0.1m).Should().Be(RitualSpendingPolicy.Review.None);
        RitualSpendingPolicy.ReviewOffer("Unknown", true, true, null, true, 20m, false, 0.1m).Should().Be(RitualSpendingPolicy.Review.VariablePrice);
        RitualSpendingPolicy.ReviewOffer("Unknown", true, false, null, false, 20m, false, 0.1m).Should().Be(RitualSpendingPolicy.Review.UnmatchedPrice);
        RitualSpendingPolicy.ReviewOffer("Unknown", true, false, null, true, 20m, false, 0.1m).Should().Be(RitualSpendingPolicy.Review.None);
        RitualSpendingPolicy.ReviewOffer("Unique", true, false, 0.11m, false, 20m, true, 0.1m).Should().Be(RitualSpendingPolicy.Review.ValuableUnique);
        RitualSpendingPolicy.ReviewOffer("Unique", true, false, 0.09m, false, 20m, true, 0.1m).Should().Be(RitualSpendingPolicy.Review.None);
        RitualSpendingPolicy.ReviewOffer("Offer", false, false, 1m, false, null, false, 0.1m).Should().Be(RitualSpendingPolicy.Review.ThresholdUnavailable);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void DisabledHighValuePauseStillAppliesOtherReviewRules()
    {
        RitualSpendingPolicy.ReviewOffer("Omen", false, false, 25m, false, 20m, false, 1m, pauseForHighValue: false)
            .Should().Be(RitualSpendingPolicy.Review.None);
        RitualSpendingPolicy.ReviewOffer("Omen", false, false, 25m, false, null, false, 1m, pauseForHighValue: false)
            .Should().Be(RitualSpendingPolicy.Review.None);
        RitualSpendingPolicy.ReviewOffer("Mirror of Kalandra", false, false, 100m, false, null, false, 1m, pauseForHighValue: false)
            .Should().Be(RitualSpendingPolicy.Review.ProtectedName);
        RitualSpendingPolicy.ReviewOffer("Unique", true, true, 25m, false, null, false, 1m, pauseForHighValue: false)
            .Should().Be(RitualSpendingPolicy.Review.VariablePrice);
        RitualSpendingPolicy.ReviewOffer("Unique", true, false, 25m, false, null, true, 1m, pauseForHighValue: false)
            .Should().Be(RitualSpendingPolicy.Review.ValuableUnique);
        RitualSpendingPolicy.ReviewOffer("Unknown", false, false, null, false, null, false, 1m, pauseForHighValue: false)
            .Should().Be(RitualSpendingPolicy.Review.UnmatchedPrice);
    }

    [TestMethod]
    [TestCategory("Settings")]
    public void HighValuePauseStartsEnabledForExistingSavesAndPersistsWhenDisabled()
    {
        const string legacySave = """{"RitualReviewValue":{"Enabled":false,"Unit":"chaos","ChaosAmount":57}}""";
        var previous = JsonConvert.DeserializeObject<PricingPreferences>(legacySave)!.Normalize();
        previous.RitualPauseForHighValueItems.Should().BeTrue();
        var updated = previous with { RitualPauseForHighValueItems = false };
        var restored = JsonConvert.DeserializeObject<PricingPreferences>(JsonConvert.SerializeObject(updated))!.Normalize();
        restored.RitualPauseForHighValueItems.Should().BeFalse();
        restored.RitualReviewValue.Unit.Should().Be("chaos");
        restored.RitualReviewValue.ChaosAmount.Should().Be(57m);
    }

    [TestMethod]
    public void PausedFavourBlocksBuyingAndRerollingUntilItIsDeferred()
    {
        RitualSpendingPolicy.JoinedOffer[] offers = [
            new(new(1, 0.001m, 101, Pause: RitualSpendingPolicy.Review.ProtectedName), new(1, 4000, false, RitualServerDataItemState.Available)),
            new(new(2, 0.4m, 102), new(2, 900, false, RitualServerDataItemState.Available))];
        RitualSpendingPolicy.ChoosePurchase(offers, 0.01m, 1900).Kind.Should().Be(RitualSpendingPolicy.Action.Wait);
        RitualSpendingPolicy.CanReroll(offers, 1m, 1900, true, 1000).Should().BeFalse();
        offers[0] = offers[0] with { Server = offers[0].Server with { State = RitualServerDataItemState.Deferred } };
        RitualSpendingPolicy.ChoosePurchase(offers, 0.01m, 1900).Id.Should().Be(2);
        RitualSpendingPolicy.CanReroll(offers, 1m, 1900, true, 1000).Should().BeTrue();
    }

    [TestMethod]
    public void OmensOnlyExcludesOtherRewardsFromPurchaseAndDeferralPlans()
    {
        RitualSpendingPolicy.IsOmen("OMEN OF WHITTLING", "").Should().BeTrue();
        RitualSpendingPolicy.IsOmen(null, "Metadata/Items/Currency/OmenOnExaltAddPrefixes").Should().BeTrue();
        RitualSpendingPolicy.IsOmen("Aldur's Saga", "Metadata/Items/Expedition/Expedition2LogbookSpecial").Should().BeFalse();
        RitualSpendingPolicy.JoinedOffer[] offers = [
            new(new(1, 2m, 101, ExcludeFromSpending: true), new(1, 5000, false, RitualServerDataItemState.Available)),
            new(new(2, 0.4m, 102), new(2, 900, false, RitualServerDataItemState.Available))];
        RitualSpendingPolicy.PlanDeferrals(offers, 0.01m).Should().Equal(2);
        RitualSpendingPolicy.ChoosePurchase(offers, 0.01m, 1000).Id.Should().Be(2);
    }

    [TestMethod]
    public void EndingRitualPreservesRemainingTributeWhileTheOfferingButtonSettles()
    {
        RitualSpendingPolicy.CompletePage(2059, true, true, RitualSpendingPolicy.OfferingControl.Unverified).Should().Be(RitualSpendingPolicy.Completion.Wait);
        RitualSpendingPolicy.CompletePage(2059, true, true, RitualSpendingPolicy.OfferingControl.Available).Should().Be(RitualSpendingPolicy.Completion.OfferTribute);
        RitualSpendingPolicy.CompletePage(0, true, true, RitualSpendingPolicy.OfferingControl.Unverified).Should().Be(RitualSpendingPolicy.Completion.Close);
        RitualSpendingPolicy.CompletePage(2059, false, true, RitualSpendingPolicy.OfferingControl.Unverified).Should().Be(RitualSpendingPolicy.Completion.Close);
        RitualSpendingPolicy.CompletePage(2059, false, false, RitualSpendingPolicy.OfferingControl.Unverified).Should().Be(RitualSpendingPolicy.Completion.Wait);
    }

    [TestMethod]
    public void EndingRitualWithTheOfferingButtonHiddenHonorsAutomaticClosing()
    {
        RitualSpendingPolicy.CompletePage(125, true, true, RitualSpendingPolicy.OfferingControl.Hidden).Should().Be(RitualSpendingPolicy.Completion.Close);
        RitualSpendingPolicy.CompletePage(125, true, false, RitualSpendingPolicy.OfferingControl.Hidden).Should().Be(RitualSpendingPolicy.Completion.Wait);
    }

    [TestMethod]
    public void ActionDelayStartsAtTheLastSuccessfulClickAndNormalizesSavedValues()
    {
        var preferences = new PricingPreferences().Normalize();
        preferences.RitualPauseForHighValueItems.Should().BeTrue();
        preferences.RitualReviewValue.Unit.Should().Be("divine");
        preferences.RitualReviewValue.DivineAmount.Should().Be(20m);
        preferences.RitualActionDelayMs.Should().Be(0);
        (preferences with { RitualActionDelayMs = 100 }).Normalize().RitualActionDelayMs.Should().Be(50);
        (preferences with { RitualActionDelayMs = -1 }).Normalize().RitualActionDelayMs.Should().Be(0);
        RitualSpendingPolicy.ActionDelayElapsed(null, 100, 50).Should().BeTrue();
        RitualSpendingPolicy.ActionDelayElapsed(100, 100, 0).Should().BeTrue();
        RitualSpendingPolicy.ActionDelayElapsed(100, 149, 50).Should().BeFalse();
        RitualSpendingPolicy.ActionDelayElapsed(100, 150, 50).Should().BeTrue();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow((int)RitualSpendingPolicy.TransactionKind.Buy)]
    [DataRow((int)RitualSpendingPolicy.TransactionKind.EnterDefer)]
    [DataRow((int)RitualSpendingPolicy.TransactionKind.Select)]
    [DataRow((int)RitualSpendingPolicy.TransactionKind.Deselect)]
    [DataRow((int)RitualSpendingPolicy.TransactionKind.ConfirmDefer)]
    [DataRow((int)RitualSpendingPolicy.TransactionKind.CancelDefer)]
    [DataRow((int)RitualSpendingPolicy.TransactionKind.Reroll)]
    [DataRow((int)RitualSpendingPolicy.TransactionKind.OfferTribute)]
    public void EveryTransactionLatchesAnUnexpectedWindowOrTimeout(int action)
    {
        var transaction = new RitualSpendingPolicy.Transaction((RitualSpendingPolicy.TransactionKind)action, 1, 0, 1000, 10, 2, [], 2000);
        var observation = new RitualSpendingPolicy.Observation(2, 0, true, false, false, 1000, null, [], [], [2]);
        var changedWindow = new RitualSpendingPolicy.PendingAction();
        changedWindow.Begin(transaction).Should().BeTrue();
        changedWindow.Update(observation, 100).Should().Be(RitualSpendingPolicy.Acknowledgement.Rejected);
        changedWindow.Begin(transaction).Should().BeFalse();
        var timeout = new RitualSpendingPolicy.PendingAction();
        timeout.Begin(transaction).Should().BeTrue();
        timeout.Update(observation with { Window = 1 }, 2000).Should().Be(RitualSpendingPolicy.Acknowledgement.TimedOut);
        timeout.Begin(transaction).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void RerollRequiresTwoMatchingRefreshesAfterDispatch()
    {
        RitualSpendingPolicy.JoinedOffer[] first = [new(new(1, 450m, 101), new(1, 100, false, RitualServerDataItemState.Available))];
        var same = (RitualSpendingPolicy.JoinedOffer[])first.Clone();
        var changed = (RitualSpendingPolicy.JoinedOffer[])first.Clone();
        changed[0] = changed[0] with { Item = changed[0].Item with { Address = 102 } };
        RitualSpendingPolicy.SettledRerollOffers(100, 99, first, 101, same).Should().BeFalse();
        RitualSpendingPolicy.SettledRerollOffers(100, 101, first, 101, same).Should().BeFalse();
        RitualSpendingPolicy.SettledRerollOffers(100, 101, first, 102, changed).Should().BeFalse();
        RitualSpendingPolicy.SettledRerollOffers(100, 101, null, 102, same).Should().BeFalse();
        RitualSpendingPolicy.SettledRerollOffers(100, 101, first, 200, same).Should().BeFalse();
        RitualSpendingPolicy.SettledRerollOffers(100, 101, first, 201, same).Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void RerollWaitsForChangedStockAndProcessesPricedOffersAlongsideUnpricedItems()
    {
        RitualSpendingPolicy.JoinedOffer unpriced = new(new(21, null, 121, IgnoreMissingPrice: true),
            new(21, 100, false, RitualServerDataItemState.Available));
        RitualSpendingPolicy.JoinedOffer valuable = new(new(22, 1m, 122),
            new(22, 300, false, RitualServerDataItemState.Available));
        RitualSpendingPolicy.JoinedOffer[] partial = [unpriced];
        RitualSpendingPolicy.JoinedOffer[] complete = [unpriced, valuable];
        RitualSpendingPolicy.SettledRerollOffers(100, 101, partial, 201, complete).Should().BeFalse();
        RitualSpendingPolicy.SettledRerollOffers(100, 201, complete, 250, complete).Should().BeFalse();
        RitualSpendingPolicy.SettledRerollOffers(100, 201, complete, 301, complete).Should().BeTrue();
        RitualSpendingPolicy.ChoosePurchase(complete, 0.05m, 1000).Id.Should().Be(22);
        RitualSpendingPolicy.CanReroll(complete, 0.05m, 1000, true, 0).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ReportedRerollAcceptsOneLessTributeOnlyAfterReplacementStockSettles()
    {
        HashSet<int> original = [2, 3];
        RitualSpendingPolicy.JoinedOffer[] replacement = [
            new(new(20, 1m, 120), new(20, 1000, false, RitualServerDataItemState.Available))];
        var gate = new RitualSpendingPolicy.PendingAction();
        gate.Begin(new(RitualSpendingPolicy.TransactionKind.Reroll, 1, 0, 19334, 280, 0, [], 2000)).Should().BeTrue();
        var state = new RitualSpendingPolicy.Observation(1, 1, true, false, false, 19334, null, [], [], [20], ServerBalance: 19055);
        RitualSpendingPolicy.ReplacedRerollOffers(original, replacement).Should().BeTrue();
        bool settled = RitualSpendingPolicy.SettledRerollOffers(100, 101, replacement, 200, replacement);
        gate.Update(state with { Page = RitualSpendingPolicy.RerollAcknowledgementPage(0, 1, settled) }, 1900)
            .Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        gate.Update(state with { Page = 0 }, 2000).Should().Be(RitualSpendingPolicy.Acknowledgement.TimedOut);
        settled = RitualSpendingPolicy.SettledRerollOffers(100, 101, replacement, 201, replacement);
        gate.Update(state with { Page = RitualSpendingPolicy.RerollAcknowledgementPage(0, 1, settled), ServerBalance = 19056 }, 2100)
            .Should().Be(RitualSpendingPolicy.Acknowledgement.TimedOut);
        gate.Update(state with { Page = RitualSpendingPolicy.RerollAcknowledgementPage(0, 1, settled) }, 2200)
            .Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        RitualSpendingPolicy.ChoosePurchase(replacement, 0.05m, 19055).Id.Should().Be(20);
        var oneCost = new RitualSpendingPolicy.Transaction(RitualSpendingPolicy.TransactionKind.Reroll, 1, 0, 100, 1, 0, [], 2000);
        RitualSpendingPolicy.Observe(oneCost, state with { ServerBalance = 100, Balance = null }, 1000)
            .Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("Reroll to receive new Favours.\nThis can only be done once per area.\nCost: 1,000 Tribute", 1000)]
    [DataRow("Cost: 0 Tribute", 0)]
    [DataRow("Reroll to receive new Favours.\nCost: Free", 0)]
    [DataRow("Cost: Free\nCost: 1,000 Tribute", -1)]
    [DataRow("Cost: 1,000 Tribute\nCost: 2,000 Tribute", -1)]
    [DataRow("Cost: 1,00 Tribute", -1)]
    [DataRow("Cost: 1,000 Tribute extra", -1)]
    [DataRow("1,000 Tribute", -1)]
    [DataRow(null, -1)]
    public void RerollCostRequiresExactlyOneUnambiguousCostLine(string? text, int expected)
        => RitualSpendingPolicy.RerollCost(text).Should().Be(expected < 0 ? null : expected);

    [TestMethod]
    [TestCategory("Regression")]
    public void RerollWithAnUnchangedHostCounterResumesOnlyAfterTheEntireNewStockSettles()
    {
        HashSet<int> original = [24, 25, 26, 28, 29, 30, 31, 32, 33, 34, 35];
        RitualSpendingPolicy.JoinedOffer[] replacement = Enumerable.Range(48, 12)
            .Select(id => new RitualSpendingPolicy.JoinedOffer(
                new(id, id == 54 ? 0.08m : 0.01m, id + 100), new(id, id == 54 ? 1423 : 824, false, RitualServerDataItemState.Available)))
            .ToArray();
        RitualSpendingPolicy.ReplacedRerollOffers(original, []).Should().BeFalse();
        RitualSpendingPolicy.ReplacedRerollOffers(original, [.. replacement, new(new(32, 0.01m, 132),
            new(32, 1450, false, RitualServerDataItemState.Available))]).Should().BeFalse();
        RitualSpendingPolicy.ReplacedRerollOffers(original, replacement).Should().BeTrue();
        var reroll = new RitualSpendingPolicy.PendingAction();
        reroll.Begin(new(RitualSpendingPolicy.TransactionKind.Reroll, 1, 1, 1669, 430, 0, [], 2000)).Should().BeTrue();
        var state = RitualSpendingPolicy.CaptureObservation(1, 1, false, "1,669 Tribute", replacement)!.Value with { ServerBalance = 1669 };
        ObservationAt(1, settled: false).Page.Should().Be(1);
        reroll.Update(ObservationAt(2, settled: false), 1900).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        reroll.Update(ObservationAt(1, settled: false), 2100).Should().Be(RitualSpendingPolicy.Acknowledgement.TimedOut);
        var verified = ObservationAt(1, settled: true);
        reroll.Update(verified with { ServerBalance = 1600 }, 2200).Should().Be(RitualSpendingPolicy.Acknowledgement.TimedOut);
        reroll.Update(verified, 2300).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        RitualSpendingPolicy.ChoosePurchase(replacement, 0.03176m, verified.ServerBalance!.Value).Id.Should().Be(54);

        RitualSpendingPolicy.Observation ObservationAt(int page, bool settled)
            => state with { Page = RitualSpendingPolicy.RerollAcknowledgementPage(1, page, settled) };
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void VerifiedNewPageSupportsAFreeRerollProcWithoutAcceptingAStaleBalance()
    {
        RitualSpendingPolicy.Transaction reroll = new(RitualSpendingPolicy.TransactionKind.Reroll, 1, 2, 1123, 1000, 0, [], 2000);
        RitualSpendingPolicy.Observation state = new(1, 3, true, false, false, 1123, null, [], [], [36, 37], ServerBalance: 123);
        RitualSpendingPolicy.Observe(reroll, state, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        RitualSpendingPolicy.Observe(reroll, state with { Page = 2 }, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(reroll, state with { ServerBalance = 122 }, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(reroll, state with { Balance = 123, ServerBalance = 1123 }, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        var freeProc = state with { ServerBalance = 1123 };
        RitualSpendingPolicy.Observe(reroll, freeProc with { Page = 2 }, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(reroll, freeProc with { Selection = [36] }, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(reroll, freeProc, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        RitualSpendingPolicy.Observe(reroll, state with { Balance = 123 }, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void QueenSizedPageWithUnpricedIdolCannotBeRerolled()
    {
        var offers = Enumerable.Range(1, 24).Select(version => new RitualSpendingPolicy.JoinedOffer(
            new(version, 0.01m, version + 100), new(version, 100, false, RitualServerDataItemState.Available))).ToArray();
        RitualSpendingPolicy.CanReroll(offers, 0.05m, 1000, true, 0).Should().BeTrue();
        offers[23] = offers[23] with { Item = offers[23].Item with { Value = null } };
        RitualSpendingPolicy.CanReroll(offers, 0.05m, 1000, true, 0).Should().BeFalse();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(true, 1, 1000, 403, true)]
    [DataRow(true, 1, 1000, 1000, false)]
    [DataRow(true, 1, 0, 0, false)]
    [DataRow(true, 1, -1, 403, false)]
    [DataRow(true, 0, -1, 403, true)]
    [DataRow(true, -1, -1, 403, false)]
    [DataRow(true, 1, -1, 3400, false)]
    [DataRow(true, 1, 1000, 3400, false)]
    [DataRow(true, 1, 3500, 3400, true)]
    [DataRow(true, -1, 3500, 3400, false)]
    [DataRow(false, 1, -1, 403, true)]
    public void RerollIsExhaustedOnlyWhenDisabledSpentOrKnownUnaffordable(bool enabled, int remaining, int cost, int balance, bool expected)
        => RitualSpendingPolicy.RerollUnavailable(enabled, remaining < 0 ? null : remaining, cost < 0 ? null : cost, balance).Should().Be(expected);

    [DataTestMethod]
    [TestCategory("Boundary")]
    [DataRow(true, 4, 500, 7697, 2000)]
    [DataRow(true, 1, 500, 500, 2000)]
    [DataRow(true, 1, 500, 499, int.MaxValue)]
    [DataRow(true, 1, 0, 0, 2000)]
    [DataRow(true, 0, -1, 7697, int.MaxValue)]
    [DataRow(false, 4, 500, 7697, int.MaxValue)]
    [DataRow(true, 4, -1, 7697, -1)]
    [DataRow(true, -1, 500, 7697, -1)]
    public void PurchaseCapRequiresARemainingAffordableReroll(bool enabled, int count, int cost, int balance, int expected)
        => RitualSpendingPolicy.PurchaseLimit(2000, enabled, count < 0 ? null : count, cost < 0 ? null : cost, balance)
            .Should().Be(expected < 0 ? null : expected);

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(2000, 2)]
    [DataRow(2001, 0)]
    [DataRow(7308, 0)]
    public void OutrightPurchaseRespectsThePerItemCap(int price, int purchase)
    {
        RitualSpendingPolicy.JoinedOffer irongrasp = new(new(2, 0.5264m, 102), new(2, price, false, RitualServerDataItemState.Available));
        RitualSpendingPolicy.ChoosePurchase([irongrasp], 0.03202m, 7697, purchaseLimit: 2000).Id.Should().Be(purchase);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void OverLimitFavourIsDeferredBeforeBuyingAnAffordableOne()
    {
        RitualSpendingPolicy.JoinedOffer[] offers =
        [
            new(new(1, 10m, 101), new(1, 500, false, RitualServerDataItemState.Available)),
            new(new(2, 5m, 102), new(2, 3000, false, RitualServerDataItemState.Available))
        ];
        var state = new RitualSpendingPolicy.Observation(1, 0, true, false, false, 5000, null, [], [], [1, 2]);
        RitualSpendingPolicy.ChoosePurchase(offers, 1m, state.Balance, purchaseLimit: 2000).Kind.Should().Be(RitualSpendingPolicy.Action.Wait);
        var session = RitualSpendingPolicy.DeferralSession.Create(state, offers, 1m, previewPurchases: true, purchaseLimit: 2000)!;
        void Send(RitualSpendingPolicy.DeferralStep step, int version, long time)
        {
            var command = new RitualSpendingPolicy.DeferralCommand(step, version);
            session.Next(state, offers, true, time).Should().Be(command);
            session.Sent(command, state, offers, time).Should().BeTrue();
        }
        Send(RitualSpendingPolicy.DeferralStep.Enter, 0, 1);
        state = state with { Deferring = true, Balance = null, PendingCost = 0 };
        Send(RitualSpendingPolicy.DeferralStep.Select, 1, 2);
        state = state with { Selection = [1], PendingCost = 10 };
        Send(RitualSpendingPolicy.DeferralStep.Select, 2, 3);
        state = state with { Selection = [1, 2], PendingCost = 60 };
        Send(RitualSpendingPolicy.DeferralStep.Deselect, 1, 4);
        state = state with { Selection = [2], PendingCost = 50 };
        Send(RitualSpendingPolicy.DeferralStep.Confirm, 0, 5);
        offers[1] = offers[1] with { Server = offers[1].Server with { Price = 65535, State = RitualServerDataItemState.Deferred } };
        state = state with { Deferring = false, Selection = [], PendingCost = null, Balance = 4950, Protected = [2], Available = [1] };
        session.Next(state, offers, true, 6).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Complete);
        RitualSpendingPolicy.ChoosePurchase(offers, 1m, state.Balance, purchaseLimit: 2000).Id.Should().Be(1);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void DeferralPreviewKeepsIrongraspDeferredAndReservesOnlyTheCheaperPurchase()
    {
        RitualSpendingPolicy.JoinedOffer[] offers =
        [
            new(new(2, 0.5264m, 102), new(2, 7308, false, RitualServerDataItemState.Available)),
            new(new(8, 0.03781m, 108), new(8, 1426, false, RitualServerDataItemState.Available))
        ];
        const decimal threshold = 0.03202m;
        var state = new RitualSpendingPolicy.Observation(1, 0, true, false, false, 7697, null, [], [], [2, 8]);
        int limit = RitualSpendingPolicy.PurchaseLimit(2000, true, 4, 500, 7697)!.Value;
        RitualSpendingPolicy.ChoosePurchase(offers, threshold, state.Balance, purchaseLimit: limit).Kind.Should().Be(RitualSpendingPolicy.Action.Wait);
        var session = RitualSpendingPolicy.DeferralSession.Create(state, offers, threshold, previewPurchases: true, purchaseLimit: limit)!;
        long now = 1000;
        void Send(RitualSpendingPolicy.DeferralStep step, int version = 0)
        {
            var command = session.Next(state, offers, true, now);
            command.Should().Be(new RitualSpendingPolicy.DeferralCommand(step, version));
            session.Sent(command, state, offers, now++).Should().BeTrue();
        }

        Send(RitualSpendingPolicy.DeferralStep.Enter);
        state = state with { Deferring = true, Balance = null, PendingCost = 0 };
        Send(RitualSpendingPolicy.DeferralStep.Select, 2);
        state = state with { Selection = [2], PendingCost = 44 };
        Send(RitualSpendingPolicy.DeferralStep.Select, 8);
        state = state with { Selection = [2, 8], PendingCost = 53 };
        Send(RitualSpendingPolicy.DeferralStep.Deselect, 8);
        state = state with { Selection = [2], PendingCost = 44 };
        Send(RitualSpendingPolicy.DeferralStep.Confirm);
        session.ReservedPurchaseCost.Should().Be(1426);
        state = state with { Deferring = false, Selection = [], PendingCost = null, Balance = 7653, Available = [8], Protected = [2] };
        offers[0] = offers[0] with { Server = offers[0].Server with { State = RitualServerDataItemState.Deferred, Price = 65535 } };
        session.Next(state, offers, true, now).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Complete);
        RitualSpendingPolicy.ChoosePurchase(offers, threshold, state.Balance, purchaseLimit: limit).Id.Should().Be(8);
        RitualSpendingPolicy.CanReroll([offers[0]], threshold, 6227, true, 500).Should().BeTrue();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(2000)]
    [DataRow(3500)]
    public void ReappearingFavourIsDeferredUntilItsTributeCostReachesTheConfiguredLimit(int configuredLimit)
    {
        const decimal threshold = 0.03202m;
        const int rerollCost = 500;
        const int fee = 44;
        var preferences = (new PricingPreferences { RitualPurchaseLimit = configuredLimit }).Normalize();
        int[] prices = [7308, configuredLimit + 1, configuredLimit];
        var stock = new[] { Favour(0) };
        var state = new RitualSpendingPolicy.Observation(1, 0, true, false, false, 7697, null, [], [], [1],
            ServerBalance: 7697, DisplayedBalance: 7697);
        long now = 1000;

        for (int page = 0; page < prices.Length - 1; page++)
        {
            int version = stock[0].Server.Version;
            int balance = state.Balance!.Value;
            RitualSpendingPolicy.ChoosePurchase(stock, threshold, balance, purchaseLimit: Limit())
                .Kind.Should().Be(RitualSpendingPolicy.Action.Wait);
            var session = RitualSpendingPolicy.DeferralSession.Create(state, stock, threshold, previewPurchases: true, purchaseLimit: Limit())!;

            Send(RitualSpendingPolicy.DeferralStep.Enter);
            state = state with { Deferring = true, Balance = null, PendingCost = 0 };
            Send(RitualSpendingPolicy.DeferralStep.Select, version);
            state = state with { Selection = [version], PendingCost = fee };
            Send(RitualSpendingPolicy.DeferralStep.Confirm);
            session.AwaitingConfirmation.Should().BeTrue();
            session.IsComplete.Should().BeFalse();
            balance -= fee;
            state = state with { Deferring = false, Balance = balance, ServerBalance = balance, DisplayedBalance = balance,
                PendingCost = null, Selection = [], Available = [], Protected = [version] };
            stock[0] = stock[0] with { Server = stock[0].Server with { State = RitualServerDataItemState.Deferred, Price = 65535 } };
            session.Next(state, stock, true, now++).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Complete);
            session.AwaitingConfirmation.Should().BeFalse();
            session.IsComplete.Should().BeTrue();
            RitualSpendingPolicy.CanReroll(stock, threshold, balance, true, rerollCost).Should().BeTrue();

            var reroll = new RitualSpendingPolicy.Transaction(RitualSpendingPolicy.TransactionKind.Reroll, state.Window,
                page, balance, rerollCost, 0, [], now + 2000);
            stock = [Favour(page + 1)];
            RitualSpendingPolicy.ReplacedRerollOffers(new HashSet<int> { version }, stock).Should().BeTrue();
            balance -= rerollCost;
            state = state with { Page = page + 1, Balance = balance, ServerBalance = balance, DisplayedBalance = balance,
                Available = [stock[0].Server.Version], Protected = [] };
            RitualSpendingPolicy.Observe(reroll, state, now++).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);

            void Send(RitualSpendingPolicy.DeferralStep step, int target = 0)
            {
                var command = session.Next(state, stock, true, now);
                command.Should().Be(new RitualSpendingPolicy.DeferralCommand(step, target));
                session.Sent(command, state, stock, now++).Should().BeTrue();
            }
        }

        RitualSpendingPolicy.CanReroll(stock, threshold, state.Balance!.Value, true, rerollCost).Should().BeFalse();
        var decision = RitualSpendingPolicy.ChoosePurchase(stock, threshold, state.Balance, purchaseLimit: Limit());
        decision.Should().Be(new RitualSpendingPolicy.Decision(RitualSpendingPolicy.Action.Buy, stock[0].Server.Version));
        var purchase = new RitualSpendingPolicy.Transaction(RitualSpendingPolicy.TransactionKind.Buy, state.Window, state.Page,
            state.Balance.Value, configuredLimit, stock[0].Server.Version, [], now + 3000);
        RitualSpendingPolicy.Observe(purchase, state, now).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(purchase, state with { Available = [], DeliveryVerified = true, ServerBalance = state.Balance - configuredLimit }, now)
            .Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);

        int Limit() => RitualSpendingPolicy.PurchaseLimit(preferences.RitualPurchaseLimit, true, 4 - state.Page, rerollCost, state.Balance!.Value)!.Value;
        RitualSpendingPolicy.JoinedOffer Favour(int page) => new(new(page + 1, 0.5264m, 102 + page),
            new(page + 1, prices[page], false, page == 0 ? RitualServerDataItemState.Available : RitualServerDataItemState.DeferredBefore));
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CancelDeferralAcceptsVerifiedServerBalanceDuringLabelAnimation()
    {
        var cancel = new RitualSpendingPolicy.Transaction(RitualSpendingPolicy.TransactionKind.CancelDefer,
            1, 2, 80, 0, 0, [], 2000);
        var state = new RitualSpendingPolicy.Observation(1, 2, true, false, false, 80, null, [], [], [12], ServerBalance: 79);
        RitualSpendingPolicy.Observe(cancel, state, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(cancel, state with { ServerBalance = 80, Balance = null }, 1000)
            .Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        RitualSpendingPolicy.Observe(cancel, state with { ServerBalance = null }, 1000)
            .Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
    }

    [TestMethod]
    [TestCategory("Scenario")]
    public void RerollProtectsEveryValuableOrUnresolvedOffer()
    {
        RitualSpendingPolicy.JoinedOffer[] offers = [
            new(new(1, 450m, 101), new(1, 65535, false, RitualServerDataItemState.Deferred)),
            new(new(2, 0.001m, 102), new(2, 100, false, RitualServerDataItemState.Available))];
        RitualSpendingPolicy.CanReroll(offers, 0.01m, 1000, true, 1000).Should().BeTrue();
        RitualSpendingPolicy.CanReroll(offers, 0.01m, 999, true, 1000).Should().BeFalse();
        RitualSpendingPolicy.CanReroll(offers, 0.01m, 1000, false, 1000).Should().BeFalse();
        RitualSpendingPolicy.CanReroll(offers, 0.01m, 1000, true, null).Should().BeFalse();
        var changed = (RitualSpendingPolicy.JoinedOffer[])offers.Clone();
        changed[0] = changed[0] with { Server = changed[0].Server with { State = RitualServerDataItemState.DeferredLastChance } };
        RitualSpendingPolicy.CanReroll(changed, 0.01m, 1000, true, 0).Should().BeFalse();
        changed = (RitualSpendingPolicy.JoinedOffer[])offers.Clone();
        changed[1] = changed[1] with { Item = changed[1].Item with { Value = null } };
        RitualSpendingPolicy.CanReroll(changed, 0.01m, 1000, true, 0).Should().BeFalse();
        changed[1] = offers[1] with { Server = offers[1].Server with { Selected = true } };
        RitualSpendingPolicy.CanReroll(changed, 0.01m, 1000, true, 0).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Scenario")]
    public void ValuableOfferIsDeferredBeforeRerollAcknowledgement()
    {
        RitualSpendingPolicy.JoinedOffer[] offers = [
            new(new(1, 450m, 101), new(1, 6000, false, RitualServerDataItemState.Available)),
            new(new(2, 0.001m, 102), new(2, 100, false, RitualServerDataItemState.Available))];
        var state = new RitualSpendingPolicy.Observation(1, 0, true, false, false, 2000, null, [], [], [1, 2]);
        long time = 1;
        void Send(RitualSpendingPolicy.DeferralSession session, RitualSpendingPolicy.DeferralStep expected)
        {
            var command = session.Next(state, offers, true, time);
            command.Step.Should().Be(expected);
            session.Sent(command, state, offers, time++).Should().BeTrue();
        }
        RitualSpendingPolicy.CanReroll(offers, 0.01m, 2000, true, 1000).Should().BeFalse();
        var deferral = RitualSpendingPolicy.DeferralSession.Create(state, offers, 0.01m)!;
        Send(deferral, RitualSpendingPolicy.DeferralStep.Enter);
        state = state with { Deferring = true, Balance = null, PendingCost = 0 };
        Send(deferral, RitualSpendingPolicy.DeferralStep.Select);
        state = state with { Selection = [1], PendingCost = 500 };
        Send(deferral, RitualSpendingPolicy.DeferralStep.Confirm);
        offers[0] = offers[0] with { Server = offers[0].Server with { State = RitualServerDataItemState.Deferred, Price = 65535 } };
        state = state with { Deferring = false, Balance = 1500, PendingCost = null, Selection = [], Protected = [1], Available = [2] };
        deferral.Next(state, offers, true, time++).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Complete);
        RitualSpendingPolicy.CanReroll(offers, 0.01m, 1500, true, 1000).Should().BeTrue();

        var pending = new RitualSpendingPolicy.PendingAction();
        pending.Begin(new(RitualSpendingPolicy.TransactionKind.Reroll, 1, 0, 1500, 1000, 0, [], 2000)).Should().BeTrue();
        pending.Update(state, time++).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        pending.Update(state with { Page = 1, Balance = 500 }, time).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void DeliveryRequiresTheExactPreviouslyAbsentItemAddress()
    {
        RitualSpendingPolicy.WasDelivered(42, [1, 2], [1, 2, 42]).Should().BeTrue();
        RitualSpendingPolicy.WasDelivered(42, [1, 42], [1, 42]).Should().BeFalse();
        RitualSpendingPolicy.WasDelivered(42, [1], [1, 43]).Should().BeFalse();
        RitualSpendingPolicy.WasDelivered(0, [], [0]).Should().BeFalse();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(5, 3, 8, true)]
    [DataRow(5, 3, 7, false)]
    [DataRow(5, 3, 9, false)]
    [DataRow(0, 3, 3, false)]
    [DataRow(5, 3, null, false)]
    public void StackedPurchaseRequiresTheExactIncrease(int quantity, int before, int? after, bool delivered)
        => RitualSpendingPolicy.StackWasDelivered(quantity, before, after).Should().Be(delivered);

    [TestMethod]
    [TestCategory("Regression")]
    public void InventoryDeliveryAndExactServerDebitDoNotWaitForTheAnimatedLabel()
    {
        RitualSpendingPolicy.JoinedOffer[] stock = [new(new(4, 0.1059m, 104), new(4, 525, false, RitualServerDataItemState.Available))];
        var buy = new RitualSpendingPolicy.Transaction(RitualSpendingPolicy.TransactionKind.Buy, 1, 0, 2360, 420, 3, [], 3000);
        var observation = RitualSpendingPolicy.CaptureObservation(1, 0, false, "???", stock, allowUnreadableBalance: true)!.Value
            with { DeliveryVerified = true, ServerBalance = 1940 };
        RitualSpendingPolicy.Observe(buy, observation, 100).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        RitualSpendingPolicy.Observe(buy, observation with { DeliveryVerified = false }, 100).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(buy, observation with { ServerBalance = 2360 }, 100).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(buy, observation with { Available = [3, 4] }, 100).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.CaptureObservation(1, 0, true, "???", [stock[0] with { Server = stock[0].Server with { Selected = true } }],
            allowUnreadableBalance: true).Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void TimedOutPurchaseCanRetryOnlyWhenNothingWasSpentOrDelivered()
    {
        var buy = new RitualSpendingPolicy.Transaction(RitualSpendingPolicy.TransactionKind.Buy, 1, 0, 2360, 420, 3, [], 3000);
        var state = new RitualSpendingPolicy.Observation(1, 0, true, false, false, 2360, null, [], [], [3], ServerBalance: 2360);
        var pending = new RitualSpendingPolicy.PendingAction();
        pending.Begin(buy).Should().BeTrue();
        pending.Update(state, 2999).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        pending.CanRetryPurchase(state).Should().BeFalse();
        pending.Update(state, 3000).Should().Be(RitualSpendingPolicy.Acknowledgement.TimedOut);
        pending.CanRetryPurchase(state).Should().BeTrue();
        pending.CanRetryPurchase(state with { ServerBalance = 1940 }).Should().BeFalse();
        pending.CanRetryPurchase(state with { Balance = 1940 }).Should().BeFalse();
        pending.CanRetryPurchase(state with { Available = [] }).Should().BeFalse();
        pending.CanRetryPurchase(state with { DeliveryVerified = true }).Should().BeFalse();
        pending.CanRetryPurchase(state with { Window = 2 }).Should().BeFalse();
        pending.CanRetryPurchase(state with { Page = 1 }).Should().BeFalse();
        pending.CanRetryPurchase(state with { Deferring = true }).Should().BeFalse();
        pending.CanRetryPurchase(state with { Selection = [3] }).Should().BeFalse();
        var lateDelivery = state with { Available = [], Balance = 1940, ServerBalance = 1940, DeliveryVerified = true };
        pending.CanRetryPurchase(lateDelivery).Should().BeFalse();
        pending.Update(lateDelivery, 3100).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ReopenedShopClosesImmediatelyAndAStillVisibleShopCanRetryAfterOneShortWait()
    {
        int[] stock = [48, 49, 50, 59];
        var closing = new RitualSpendingPolicy.CloseVerification(9, 120, 53, stock, 2000, 50, Closed: true);
        closing.CanReclose(9, 121, 53, [48, 49, 50, 59], 1).Should().BeTrue();
        var stillVisible = closing with { Closed = false };
        stillVisible.CanReclose(9, 120, 53, stock, 49).Should().BeFalse();
        stillVisible.CanReclose(9, 120, 53, stock, 50).Should().BeTrue();
        stillVisible.CanReclose(9, 120, 53, stock, 2000).Should().BeFalse();
        closing.CanReclose(10, 121, 53, stock, 1999).Should().BeFalse();
        closing.CanReclose(9, 120, 53, [48, 49, 50, 60], 1999).Should().BeFalse();
        closing.CanReclose(9, 120, 53, [48, 49, 50], 1999).Should().BeFalse();
        closing.CanReclose(9, 120, 53, null, 1999).Should().BeFalse();
        closing.CanReclose(9, 120, 343, stock, 1999).Should().BeFalse();
        (closing with { Versions = [] }).CanReclose(9, 121, 53, [], 1).Should().BeFalse();
        (closing with { Versions = [] }).CanReclose(9, 120, 53, [], 1).Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void LateReopenOfCompletedShopIsStillEligibleWhileHoldingClick()
    {
        int[] stock = [48, 49, 50, 59];
        var closing = new RitualSpendingPolicy.CloseVerification(9, 120, 0, stock, 2000, 50, Closed: true);
        closing.ShouldExpire(9, 2001, clickHeld: true).Should().BeFalse();
        closing.CanReclose(9, 121, 0, stock, 2001).Should().BeTrue();
        closing.CanReclose(9, 121, 0, [48, 49, 50, 60], 2001).Should().BeFalse();
        closing.ShouldExpire(9, 2001, clickHeld: false).Should().BeTrue();
        closing.ShouldExpire(10, 2001, clickHeld: true).Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void AfterRerollDeferralCanEnterWhileTributeAnimatesButWaitsToSelect()
    {
        RitualSpendingPolicy.JoinedOffer[] stock = [
            new(new(32, 0.0419m, 132), new(32, 6016, false, RitualServerDataItemState.DeferredBefore)),
            new(new(34, 0.0419m, 134), new(34, 1635, false, RitualServerDataItemState.Available))];
        var reroll = new RitualSpendingPolicy.Transaction(RitualSpendingPolicy.TransactionKind.Reroll, 1, 1, 2391, 1000, 0, [], 2000);
        var animating = RitualSpendingPolicy.CaptureObservation(1, 2, false, "1,457 Tribute", stock)!.Value with { ServerBalance = 1391 };
        RitualSpendingPolicy.Observe(reroll, animating, 100).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        animating.HasSettledTributeDisplay.Should().BeFalse();
        var verified = animating with { Balance = animating.ServerBalance };
        verified.HasSettledTributeDisplay.Should().BeFalse();
        var session = RitualSpendingPolicy.DeferralSession.Create(verified, stock, 0.0342m)!;
        var enter = new RitualSpendingPolicy.DeferralCommand(RitualSpendingPolicy.DeferralStep.Enter);
        session.Sent(enter, verified, stock, 101).Should().BeTrue();
        var previewAnimating = RitualSpendingPolicy.CaptureObservation(1, 2, true, "1,457 Tribute", stock)!.Value with { ServerBalance = 1391 };
        session.Next(previewAnimating, stock, true, 102).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Wait);
        session.Next(previewAnimating with { PendingBaseBalance = 1410 }, stock, true, 103).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Wait);
        var settledPreview = previewAnimating with { PendingBaseBalance = 1391 };
        var first = new RitualSpendingPolicy.DeferralCommand(RitualSpendingPolicy.DeferralStep.Select, 32);
        session.Next(settledPreview, stock, true, 104).Should().Be(first);
        session.Sent(first, settledPreview, stock, 104).Should().BeTrue();
        session.Next(settledPreview with { Selection = [32], PendingCost = 320 }, stock, true, 105)
            .Should().Be(new RitualSpendingPolicy.DeferralCommand(RitualSpendingPolicy.DeferralStep.Select, 34));

        var unreadable = RitualSpendingPolicy.CaptureObservation(1, 2, false, "???", stock, allowUnreadableBalance: true)!.Value;
        (unreadable with { Balance = 1391, ServerBalance = 1391 }).HasSettledTributeDisplay.Should().BeFalse();
        var settled = RitualSpendingPolicy.CaptureObservation(1, 2, false, "1,391 Tribute", stock)!.Value with { ServerBalance = 1391 };
        settled.HasSettledTributeDisplay.Should().BeTrue();
        stock[0] = stock[0] with { Server = stock[0].Server with { Selected = true } };
        var preview = RitualSpendingPolicy.CaptureObservation(1, 2, true, "1,391( -320 ) Tribute", stock)!.Value;
        preview.PendingCost.Should().Be(320);
        preview.Selection.Should().Equal(32);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ConfirmedDeferralsUseTheExactServerDebitWhileTributeAnimates()
    {
        var confirm = new RitualSpendingPolicy.Transaction(RitualSpendingPolicy.TransactionKind.ConfirmDefer, 1, 2, 770, 427, 0, [36, 38], 2000);
        var state = new RitualSpendingPolicy.Observation(1, 2, true, false, false, 770, null, [], [36, 38], [41], ServerBalance: 343);
        RitualSpendingPolicy.Observe(confirm, state, 100).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        RitualSpendingPolicy.Observe(confirm, state with { Protected = [36] }, 100).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(confirm, state with { Balance = 343, ServerBalance = 770 }, 100).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(confirm, state with { Deferring = true }, 100).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ConfirmedMultipleDeferralsAllowRoundingButRequireEveryProtectedOffer()
    {
        var confirm = new RitualSpendingPolicy.Transaction(RitualSpendingPolicy.TransactionKind.ConfirmDefer, 1, 5, 9354, 491, 0, [97, 98], 2000);
        var result = new RitualSpendingPolicy.Observation(1, 5, true, false, false, 8862, null, [], [97, 98], [96], ServerBalance: 8862);
        RitualSpendingPolicy.Observe(confirm, result, 100).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        RitualSpendingPolicy.Observe(confirm, result with { Protected = [97] }, 100).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(confirm, result with { ServerBalance = 8861 }, 100).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(confirm, result with { ServerBalance = 8864 }, 100).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(confirm with { Selection = [97] }, result, 100).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        RitualSpendingPolicy.Observe(confirm with { Balance = 491 }, result with { ServerBalance = -1 }, 100).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        var three = confirm with { Selection = [97, 98, 99] };
        var threeResult = result with { Protected = [97, 98, 99], ServerBalance = 8861 };
        RitualSpendingPolicy.Observe(three, threeResult, 100).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        RitualSpendingPolicy.Observe(three, threeResult with { ServerBalance = 8860 }, 100).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ReportedDeferralsCompleteAndLeaveTheOtherOfferAvailableForPurchase()
    {
        RitualSpendingPolicy.JoinedOffer[] offers = [
            new(new(97, 4.48m, 197), new(97, 5731, false, RitualServerDataItemState.DeferredBefore)),
            new(new(98, 1m, 198), new(98, 14500, false, RitualServerDataItemState.Available)),
            new(new(96, 0.07902m, 196), new(96, 1869, false, RitualServerDataItemState.DeferredBefore))];
        var state = new RitualSpendingPolicy.Observation(1, 5, true, true, false, null, 0, [], [], [96, 97, 98],
            ServerBalance: 9354, PendingBaseBalance: 9354);
        var session = RitualSpendingPolicy.DeferralSession.Create(state, offers, 0.04072m, previewPurchases: true, purchaseLimit: 2000)!;
        session.Sent(new(RitualSpendingPolicy.DeferralStep.Select, 97), state, offers, 1).Should().BeTrue();
        state = state with { Selection = [97], PendingCost = 288 };
        session.Sent(new(RitualSpendingPolicy.DeferralStep.Select, 98), state, offers, 2).Should().BeTrue();
        state = state with { Selection = [97, 98], PendingCost = 491 };
        session.Sent(new(RitualSpendingPolicy.DeferralStep.Select, 96), state, offers, 3).Should().BeTrue();
        state = state with { Selection = [97, 98, 96], PendingCost = 569 };
        session.Sent(new(RitualSpendingPolicy.DeferralStep.Deselect, 96), state, offers, 4).Should().BeTrue();
        state = state with { Selection = [97, 98], PendingCost = 491 };
        session.Sent(new(RitualSpendingPolicy.DeferralStep.Confirm), state, offers, 5).Should().BeTrue();
        state = state with { Deferring = false, Selection = [], PendingCost = null, Protected = [97, 98], ServerBalance = 8862, Balance = 8862 };
        session.Next(state, offers, true, 6).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Complete);
        offers[0] = offers[0] with { Server = offers[0].Server with { State = RitualServerDataItemState.Deferred, Price = 65535 } };
        offers[1] = offers[1] with { Server = offers[1].Server with { State = RitualServerDataItemState.Deferred, Price = 65535 } };
        RitualSpendingPolicy.ChoosePurchase(offers, 0.04072m, 8862, purchaseLimit: 2000).Id.Should().Be(96);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void FinalPageBuysReservedOmenAfterSingleDeferralCostsOneMoreThanPreview()
    {
        RitualSpendingPolicy.JoinedOffer[] offers = [
            new(new(138, 4.48m, 138), new(138, 3269, false, RitualServerDataItemState.DeferredBefore)),
            new(new(139, 1m, 139), new(139, 12758, false, RitualServerDataItemState.DeferredBefore))];
        int? limit = RitualSpendingPolicy.PurchaseLimit(2000, true, 0, null, 5541);
        limit.Should().Be(int.MaxValue);
        var state = new RitualSpendingPolicy.Observation(1, 6, true, true, false, null, 0, [], [], [138, 139],
            ServerBalance: 5541, PendingBaseBalance: 5541);
        var session = RitualSpendingPolicy.DeferralSession.Create(state, offers, 0.04072m, previewPurchases: true, purchaseLimit: limit!.Value)!;
        session.Sent(new(RitualSpendingPolicy.DeferralStep.Select, 138), state, offers, 1).Should().BeTrue();
        state = state with { Selection = [138], PendingCost = 288 };
        session.Sent(new(RitualSpendingPolicy.DeferralStep.Select, 139), state, offers, 2).Should().BeTrue();
        state = state with { Selection = [138, 139], PendingCost = 491 };
        session.Sent(new(RitualSpendingPolicy.DeferralStep.Deselect, 138), state, offers, 3).Should().BeTrue();
        state = state with { Selection = [139], PendingCost = 203 };
        session.Sent(new(RitualSpendingPolicy.DeferralStep.Confirm), state, offers, 4).Should().BeTrue();
        state = state with { Deferring = false, Selection = [], PendingCost = null, Protected = [139], ServerBalance = 5337, Balance = 5337 };
        session.Next(state, offers, true, 5).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Complete);
        offers[1] = offers[1] with { Server = offers[1].Server with { State = RitualServerDataItemState.Deferred, Price = 65535 } };
        RitualSpendingPolicy.ChoosePurchase(offers, 0.04072m, 5337, purchaseLimit: limit.Value).Id.Should().Be(138);

        var confirm = new RitualSpendingPolicy.Transaction(RitualSpendingPolicy.TransactionKind.ConfirmDefer, 1, 6, 5541, 203, 0, [139], 2000);
        RitualSpendingPolicy.Observe(confirm, state with { Protected = [] }, 6).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(confirm, state with { ServerBalance = 5336 }, 6).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void LastPurchaseCanEmptyTheShopWithoutMistakingAnUnloadedPageForAnEmptyOne()
    {
        RitualSpendingPolicy.ServerOffer stillAvailable = new(29, 412, false, RitualServerDataItemState.DeferredBefore);
        RitualSpendingPolicy.JoinOffers([], [stillAvailable]).Should().BeNull();
        var emptyOffers = RitualSpendingPolicy.JoinOffers([], []);
        emptyOffers.Should().BeEmpty();
        RitualSpendingPolicy.CanReroll(emptyOffers, 10m, 46, true, 0).Should().BeFalse();

        var purchase = new RitualSpendingPolicy.Transaction(RitualSpendingPolicy.TransactionKind.Buy, 1, 1, 458, 412, 29, [], 2000);
        var empty = RitualSpendingPolicy.CaptureObservation(1, 1, false, "46 Tribute", emptyOffers)!.Value;
        RitualSpendingPolicy.Observe(purchase, empty, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(purchase, empty with { DeliveryVerified = true }, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        RitualSpendingPolicy.CanReroll(emptyOffers, 10m, 46, true, 0, verifiedEmpty: true).Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ConfirmedDeferralCanLeaveAVerifiablyEmptyPage()
    {
        RitualSpendingPolicy.ServerOffer deferred = new(44, 65535, false, RitualServerDataItemState.Deferred);
        var offers = RitualSpendingPolicy.JoinOffers([], [deferred]);
        offers.Should().BeEmpty();
        var observation = RitualSpendingPolicy.CaptureObservation(1, 2, false, "1,095 Tribute", offers, [44])!.Value;
        var confirm = new RitualSpendingPolicy.Transaction(RitualSpendingPolicy.TransactionKind.ConfirmDefer, 1, 2, 1415, 320, 0, [44], 2000);
        var result = RitualSpendingPolicy.Observe(confirm, observation, 100);
        result.Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        RitualSpendingPolicy.CanReroll(offers, 0.0342m, 1095, true, 1000).Should().BeFalse();
        RitualSpendingPolicy.CanReroll(offers, 0.0342m, 1095, true, 1000, verifiedEmpty: true).Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void PurchasedOmenCanRemainInServerStockWhileTheNextActionProceeds()
    {
        RitualSpendingPolicy.ServerOffer purchased = new(8, 742, false, RitualServerDataItemState.DeferredBefore);
        RitualSpendingPolicy.ServerOffer other = new(17, 217, false, RitualServerDataItemState.DeferredLastChance);
        RitualSpendingPolicy.ItemQuote[] visible = [new(17, 16m, 117)];
        RitualSpendingPolicy.ServerOffer[] server = [other, purchased];
        RitualSpendingPolicy.JoinOffers(visible, server).Should().BeNull();
        var pending = RitualSpendingPolicy.JoinOffers(visible, server, pendingPurchase: purchased);
        pending.Should().ContainSingle().Which.Server.Should().Be(other);

        var transaction = new RitualSpendingPolicy.Transaction(RitualSpendingPolicy.TransactionKind.Buy, 1, 0, 1420, 742, 8, [], 2000);
        var observation = RitualSpendingPolicy.CaptureObservation(1, 0, false, "678 Tribute", pending)!.Value;
        RitualSpendingPolicy.Observe(transaction, observation, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        observation = observation with { DeliveryVerified = true };
        RitualSpendingPolicy.Observe(transaction, observation with { Balance = 677 }, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(transaction, observation with { Protected = [8] }, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(transaction, observation, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);

        Dictionary<int, RitualSpendingPolicy.ServerOffer> confirmed = new() { [8] = purchased };
        var remaining = RitualSpendingPolicy.JoinOffers(visible, server, confirmed);
        RitualSpendingPolicy.PlanDeferrals(remaining, 10m).Should().Equal(17);
        RitualSpendingPolicy.CanReroll(remaining, 10m, 678, true, 100).Should().BeFalse();
        server[0] = other with { Price = 65535, State = RitualServerDataItemState.Deferred };
        RitualSpendingPolicy.CanReroll(RitualSpendingPolicy.JoinOffers(visible, server, confirmed), 10m, 678, true, 100).Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void PaidPurchaseNeedsExactDebitAndOfferRemovalWhenDeliveryCannotBeMatched()
    {
        var buy = new RitualSpendingPolicy.Transaction(RitualSpendingPolicy.TransactionKind.Buy, 1, 0, 1707, 1339, 6, [], 2000);
        var state = new RitualSpendingPolicy.Observation(1, 0, true, false, false, 368, null, [], [3, 4, 5, 7, 8, 11], [2, 10], ServerBalance: 368);
        RitualSpendingPolicy.Observe(buy, state with { Balance = 373 }, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(buy, state with { ServerBalance = 1707 }, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(buy, state with { ServerBalance = null }, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(buy, state with { Available = [2, 6, 10] }, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(buy, state with { Selection = [2] }, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(buy, state, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        RitualSpendingPolicy.Observe(buy with { Cost = 0 }, state with { Balance = 1707, ServerBalance = 1707 }, 1000)
            .Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(false, "Offer Tribute to the King", true)]
    [DataRow(true, "Offer Tribute to the King", false)]
    [DataRow(false, "Defer Items", false)]
    [DataRow(false, null, false)]
    public void OfferingTributeRequiresTheRecognizedPrimaryAction(bool deferring, string? text, bool expected)
        => RitualSpendingPolicy.IsTributeOffering(deferring, text).Should().Be(expected);

    [TestMethod]
    [TestCategory("Scenario")]
    public void LeftoverOfferingWaitsForBothBalancesBeforeClosing()
    {
        RitualSpendingPolicy.JoinedOffer[] stock = [new(new(2, 0.01m, 102), new(2, 100, false, RitualServerDataItemState.Available))];
        RitualSpendingPolicy.CanReroll(stock, 0.1m, 368, true, 0).Should().BeTrue();
        RitualSpendingPolicy.RerollUnavailable(true, 1, 100, 368).Should().BeFalse();
        RitualSpendingPolicy.RerollUnavailable(true, 1, 1000, 368).Should().BeTrue();

        var state = new RitualSpendingPolicy.Observation(1, 0, true, false, false, 368, null, [], [], [2], ServerBalance: 368);
        var offering = new RitualSpendingPolicy.PendingAction();
        offering.Begin(new(RitualSpendingPolicy.TransactionKind.OfferTribute, 1, 0, 368, 368, 0, [], 2000)).Should().BeTrue();
        offering.Update(state with { ServerBalance = 0 }, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        offering.Update(state with { Balance = 0 }, 1001).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        offering.Update(state with { Balance = 0, ServerBalance = 0, Deferring = true }, 1002).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        offering.Update(state with { Balance = 0, ServerBalance = 0 }, 1003).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void PurchaseHistoryCannotHideUnmatchedChangedOrReappearingOffers()
    {
        RitualSpendingPolicy.ServerOffer first = new(8, 742, false, RitualServerDataItemState.DeferredBefore);
        RitualSpendingPolicy.ServerOffer second = new(17, 217, false, RitualServerDataItemState.Available);
        Dictionary<int, RitualSpendingPolicy.ServerOffer> confirmed = new() { [8] = first };
        RitualSpendingPolicy.JoinOffers([], [first, second], confirmed, pendingPurchase: second).Should().BeEmpty();
        RitualSpendingPolicy.JoinOffers([], [first, second], confirmed).Should().BeNull();
        RitualSpendingPolicy.JoinOffers([], [first with { Price = 741 }], confirmed).Should().BeNull();
        RitualSpendingPolicy.JoinOffers([], [first with { Selected = true }], confirmed).Should().BeNull();
        RitualSpendingPolicy.JoinOffers([new(8, 30m, 108)], [first], confirmed).Should().BeNull();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(true, "defer item", true)]
    [DataRow(true, "DEFER ITEMS", true)]
    [DataRow(false, "defer item", false)]
    [DataRow(true, "offer tribute to the king", false)]
    [DataRow(true, "defer item now", false)]
    [DataRow(true, null, false)]
    public void PrimaryActionIsAuthorizedOnlyForRecognizedDeferral(bool deferring, string? text, bool expected)
        => RitualSpendingPolicy.IsDeferralConfirmation(deferring, text).Should().Be(expected);

    [TestMethod]
    [TestCategory("Regression")]
    public void DeferralDoesNotTakeOverManualDeferralOrAdvanceWithoutInput()
    {
        RitualSpendingPolicy.JoinedOffer[] offers = [new(new(2, 450m), new(2, 1000, false, RitualServerDataItemState.Available))];
        var state = new RitualSpendingPolicy.Observation(1, 0, true, false, false, 1000, null, [], [], [2]);
        RitualSpendingPolicy.DeferralSession.Create(state with { Deferring = true }, offers, 0.1m).Should().BeNull();
        var session = RitualSpendingPolicy.DeferralSession.Create(state, offers, 0.1m)!;
        session.Next(state, offers, false, 1).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Wait);
        var enter = session.Next(state, offers, true, 2);
        session.Sent(enter, state, offers, 2).Should().BeTrue();
        state = state with { Deferring = true, Balance = null, PendingCost = 0 };
        session.Next(state, offers, false, 3).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Wait);
        session.Next(state, offers, true, 4).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Select);
    }

    [TestMethod]
    [TestCategory("Scenario")]
    public void PurchasesUseTheAvailableTributeInsteadOfAQuarterBudget()
    {
        var cheap = new RitualSpendingPolicy.JoinedOffer(new(2, 20m, 101), new(2, 250, false, RitualServerDataItemState.Available));
        var other = new RitualSpendingPolicy.JoinedOffer(new(3, 2m, 102), new(3, 800, false, RitualServerDataItemState.Available));
        RitualSpendingPolicy.ChoosePurchase([cheap], 1m, 1000).Should().Be(new RitualSpendingPolicy.Decision(RitualSpendingPolicy.Action.Buy, 2));
        RitualSpendingPolicy.ChoosePurchase([cheap], 1m, 250).Kind.Should().Be(RitualSpendingPolicy.Action.Buy);
        RitualSpendingPolicy.ChoosePurchase([cheap], 1m, 249).Kind.Should().Be(RitualSpendingPolicy.Action.Wait);
        RitualSpendingPolicy.ChoosePurchase([cheap, other], 1m, 1000).Kind.Should().Be(RitualSpendingPolicy.Action.Wait);
        RitualSpendingPolicy.ChoosePurchase([cheap, other], 1m, 1050).Should().Be(new RitualSpendingPolicy.Decision(RitualSpendingPolicy.Action.Buy, 2));
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void UndeferableOmenWaitsUntilOtherOffersAreProtected()
    {
        RitualSpendingPolicy.JoinedOffer[] offers =
        [
            new(new(208, 2.3m, 208), new(208, 1823, false, RitualServerDataItemState.DeferredBefore, 11455)),
            new(new(209, 10.46m, 209), new(209, 768, false, RitualServerDataItemState.DeferredBefore, 19488)),
            new(new(210, 0.03153m, 210), new(210, 4797, false, RitualServerDataItemState.DeferredBefore, 5104))
        ];
        const decimal threshold = 0.03113m;

        RitualSpendingPolicy.ChoosePurchase(offers, threshold, 1010, purchaseLimit: 3000).Kind.Should().Be(RitualSpendingPolicy.Action.Wait);
        RitualSpendingPolicy.ChoosePurchase(offers, threshold, 767, purchaseLimit: 3000).Kind.Should().Be(RitualSpendingPolicy.Action.Wait);
        RitualSpendingPolicy.ChoosePurchase(offers, threshold, 1010, purchaseLimit: 500).Kind.Should().Be(RitualSpendingPolicy.Action.Wait);
        RitualSpendingPolicy.PlanDeferrals(offers, threshold, deferrableOnly: true).Should().Equal(208, 210);
        RitualSpendingPolicy.CanReroll([offers[1]], threshold, 1010, true, 500).Should().BeFalse();

        var state = new RitualSpendingPolicy.Observation(1, 0, true, false, false, 1010, null, [], [], [208, 209, 210]);
        var session = RitualSpendingPolicy.DeferralSession.Create(state, offers, threshold, previewPurchases: true, purchaseLimit: 3000)!;
        void Send(RitualSpendingPolicy.DeferralStep step, int version, long time)
        {
            var command = new RitualSpendingPolicy.DeferralCommand(step, version);
            session.Next(state, offers, true, time).Should().Be(command);
            session.Sent(command, state, offers, time).Should().BeTrue();
        }
        Send(RitualSpendingPolicy.DeferralStep.Enter, 0, 1);
        state = state with { Deferring = true, Balance = null, PendingCost = 0 };
        Send(RitualSpendingPolicy.DeferralStep.Select, 208, 2);
        state = state with { Selection = [208], PendingCost = 100 };
        Send(RitualSpendingPolicy.DeferralStep.Select, 210, 3);
        state = state with { Selection = [208, 210], PendingCost = 200 };
        Send(RitualSpendingPolicy.DeferralStep.Confirm, 0, 4);
        session.ReservedPurchaseCost.Should().Be(0);
        offers[0] = offers[0] with { Server = offers[0].Server with { Price = 65535, State = RitualServerDataItemState.Deferred } };
        offers[2] = offers[2] with { Server = offers[2].Server with { Price = 65535, State = RitualServerDataItemState.Deferred } };
        state = state with { Deferring = false, Selection = [], PendingCost = null, Balance = 810, Protected = [208, 210], Available = [209] };
        session.Next(state, offers, true, 5).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Complete);
        RitualSpendingPolicy.ChoosePurchase(offers, threshold, state.Balance, purchaseLimit: 3000).Id.Should().Be(209);
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void UnchangedSelectionRecoversFromFreshAndStaleTooCheapMessages(bool stale)
    {
        const string rejection = "Deferring Failed: Item is too cheap to defer again";
        RitualSpendingPolicy.JoinedOffer[] offers =
        [
            new(new(209, 10.46m, 209), new(209, 768, false, RitualServerDataItemState.DeferredBefore)),
            new(new(210, 2.3m, 210), new(210, 1823, false, RitualServerDataItemState.Available))
        ];
        var state = new RitualSpendingPolicy.Observation(1, 10, true, true, false, null, 0, [], [], [209, 210],
            ServerBalance: 1010, PendingBaseBalance: 1010, Status: stale ? rejection : null);
        var session = RitualSpendingPolicy.DeferralSession.Create(state, offers, 1m, purchaseLimit: 3000)!;
        session.Sent(new(RitualSpendingPolicy.DeferralStep.Select, 209), state, offers, 1).Should().BeTrue();

        state = state with { Status = rejection };
        if (stale)
        {
            session.Next(state, offers, true, 2).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Wait);
            session.LastRejectedDeferral.Should().BeNull();
        }
        long acknowledgedAt = stale ? 2001 : 2;
        session.Sent(new(RitualSpendingPolicy.DeferralStep.Cancel), state, offers, acknowledgedAt).Should().BeTrue();
        session.LastRejectedDeferral.Should().Be(209);

        offers[0] = offers[0] with { Item = offers[0].Item with { DeferralRejected = true } };
        state = state with { Deferring = false, Balance = 1010, PendingCost = null };
        session.Next(state, offers, true, acknowledgedAt + 1).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Complete);
        RitualSpendingPolicy.ChoosePurchase(offers, 1m, state.Balance, purchaseLimit: 3000).Kind.Should().Be(RitualSpendingPolicy.Action.Wait);
        offers[1] = offers[1] with { Server = offers[1].Server with { Price = 65535, State = RitualServerDataItemState.Deferred } };
        RitualSpendingPolicy.ChoosePurchase(offers, 1m, state.Balance, purchaseLimit: 3000).Id.Should().Be(209);
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(1415, 2)]
    [DataRow(1409, 1)]
    [DataRow(881, 1)]
    [DataRow(880, 0)]
    public void CapturedShopBuysTheBestAffordableOffersAfterPayingTheOtherDeferrals(int tribute, int purchases)
    {
        RitualSpendingPolicy.JoinedOffer[] offers =
        [
            new(new(3, 0.1059m, 103), new(3, 484, false, RitualServerDataItemState.DeferredBefore)),
            new(new(4, 0.1059m, 104), new(4, 580, false, RitualServerDataItemState.DeferredBefore)),
            new(new(5, 0.0838m, 105), new(5, 1165, false, RitualServerDataItemState.DeferredBefore)),
            new(new(2, 0.08033m, 102), new(2, 673, false, RitualServerDataItemState.DeferredBefore)),
            new(new(6, 0.08033m, 106), new(6, 2552, false, RitualServerDataItemState.Available))
        ];
        int[] versions = [3, 4, 5, 2, 6];
        int[] fees = [53, 46, 84, 122, 145];
        const decimal threshold = 0.03421m;
        var state = new RitualSpendingPolicy.Observation(1, 0, true, false, false, tribute, null, [], [], versions);
        RitualSpendingPolicy.ChoosePurchase(offers, threshold, state.Balance).Kind.Should().Be(RitualSpendingPolicy.Action.Wait);
        var session = RitualSpendingPolicy.DeferralSession.Create(state, offers, threshold, previewPurchases: true)!;
        long now = 1000;
        void Send(RitualSpendingPolicy.DeferralStep step, int version = 0)
        {
            var command = session.Next(state, offers, true, now);
            command.Should().Be(new RitualSpendingPolicy.DeferralCommand(step, version));
            session.Sent(command, state, offers, now++).Should().BeTrue();
        }
        Send(RitualSpendingPolicy.DeferralStep.Enter);
        state = state with { Deferring = true, Balance = null, PendingCost = 0 };
        for (int i = 0; i < versions.Length; i++)
        {
            Send(RitualSpendingPolicy.DeferralStep.Select, versions[i]);
            state = state with { Selection = versions[..(i + 1)], PendingCost = state.PendingCost + fees[i] };
        }
        for (int i = 0; i < purchases; i++)
        {
            Send(RitualSpendingPolicy.DeferralStep.Deselect, versions[i]);
            state = state with { Selection = versions[(i + 1)..] };
            session.Next(state, offers, true, now++).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Wait);
            state = state with { PendingCost = state.PendingCost - fees[i] };
        }
        Send(RitualSpendingPolicy.DeferralStep.Confirm);
        state = state with { Deferring = false, Selection = [], PendingCost = null, Balance = tribute - state.PendingCost,
            Available = versions[..purchases], Protected = state.Selection };
        for (int i = purchases; i < offers.Length; i++)
            offers[i] = offers[i] with { Server = offers[i].Server with { Price = 65535, State = RitualServerDataItemState.Deferred } };
        session.Next(state, offers, true, now).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Complete);
        session.ReservedPurchaseCost.Should().Be(purchases == 2 ? 1064 : purchases == 1 ? 484 : 0);
        RitualSpendingPolicy.ChoosePurchase(offers, threshold, state.Balance)
            .Should().Be(purchases > 0 ? new RitualSpendingPolicy.Decision(RitualSpendingPolicy.Action.Buy, 3) : new(RitualSpendingPolicy.Action.Wait));
        RitualSpendingPolicy.CanReroll(offers, threshold, state.Balance!.Value, true, 0).Should().Be(purchases == 0);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void FreeFavourDoesNotJumpAheadOfMoreValuableOffers()
    {
        RitualSpendingPolicy.JoinedOffer[] offers =
        [
            new(new(1, 200m, 101), new(1, 1500, false, RitualServerDataItemState.Available)),
            new(new(2, 10m, 102), new(2, 0, false, RitualServerDataItemState.DeferredBefore)),
            new(new(3, 8m, 103), new(3, 0, false, RitualServerDataItemState.Available))
        ];
        RitualSpendingPolicy.ChoosePurchase(offers, 5m, 0).Kind.Should().Be(RitualSpendingPolicy.Action.Wait);
        RitualSpendingPolicy.PlanDeferrals(offers, 5m).Should().Equal(1, 2, 3);
        offers[0] = offers[0] with { Server = offers[0].Server with { Price = 0 } };
        offers[1] = offers[1] with { Server = offers[1].Server with { Price = 250 } };
        RitualSpendingPolicy.ChoosePurchase(offers, 5m, 0).Should().Be(new RitualSpendingPolicy.Decision(RitualSpendingPolicy.Action.Buy, 1));
    }

    [TestMethod]
    [TestCategory("Scenario")]
    public void DeferralSessionWaitsForEachAcknowledgementBeforeNextAction()
    {
        RitualSpendingPolicy.JoinedOffer[] offers = [new(new(2, 450m, 101, new(0, 78)), new(2, 1000, false, RitualServerDataItemState.Available)),
            new(new(3, 2m, 102), new(3, 800, false, RitualServerDataItemState.DeferredLastChance))];
        var state = new RitualSpendingPolicy.Observation(1, 0, true, false, false, 1000, null, [], [], [2, 3]);
        var session = RitualSpendingPolicy.DeferralSession.Create(state, offers, 0.1m)!;
        var enter = session.Next(state, offers, true, 1);
        enter.Step.Should().Be(RitualSpendingPolicy.DeferralStep.Enter);
        session.Sent(enter, state, offers, 1).Should().BeTrue();
        session.Next(state, offers, true, 2).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Wait);
        state = state with { Deferring = true, Balance = null, PendingCost = 0 };
        var first = session.Next(state, offers, true, 3);
        first.Should().Be(new RitualSpendingPolicy.DeferralCommand(RitualSpendingPolicy.DeferralStep.Select, 2));
        session.Sent(first, state, offers, 3).Should().BeTrue();
        state = state with { Selection = [2], PendingCost = 20 };
        session.Next(state, offers, false, 4).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Wait);
        session.LastMeasuredFee.Should().Be((2, 20));
        var second = session.Next(state, offers, true, 5);
        second.Should().Be(new RitualSpendingPolicy.DeferralCommand(RitualSpendingPolicy.DeferralStep.Select, 3));
        session.Sent(second, state, offers, 5).Should().BeTrue();
        state = state with { Selection = [3, 2], PendingCost = 50 };
        var confirm = session.Next(state, offers, true, 6);
        confirm.Step.Should().Be(RitualSpendingPolicy.DeferralStep.Confirm);
        session.LastMeasuredFee.Should().Be((3, 30));
        session.Sent(confirm, state, offers, 6).Should().BeTrue();
        RitualSpendingPolicy.CanReroll(offers, 0.1m, 1000, true, 0).Should().BeFalse();
        offers[0] = offers[0] with { Server = offers[0].Server with { State = RitualServerDataItemState.Deferred, Price = 65535 } };
        RitualSpendingPolicy.CanReroll(offers, 0.1m, 950, true, 0).Should().BeFalse();
        offers[1] = offers[1] with { Server = offers[1].Server with { State = RitualServerDataItemState.Deferred, Price = 65535 } };
        state = state with { Deferring = false, Selection = [], PendingCost = null, Protected = [2, 3], Balance = 950 };
        session.Next(state, offers, true, 7).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Complete);
        RitualSpendingPolicy.CanReroll(offers, 0.1m, 950, true, 0).Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void UnaffordableSelectionPreservesTheAffordablePartOfTheBatchAndCanTryAThirdOffer()
    {
        RitualSpendingPolicy.JoinedOffer[] offers = [
            new(new(37, 30m, 137), new(37, 800, false, RitualServerDataItemState.Available)),
            new(new(39, 20m, 139), new(39, 900, false, RitualServerDataItemState.Available)),
            new(new(36, 15m, 136), new(36, 15, false, RitualServerDataItemState.Available))];
        var state = new RitualSpendingPolicy.Observation(1, 1, true, false, false, 240, null, [], [], [37, 39, 36]);
        var session = RitualSpendingPolicy.DeferralSession.Create(state, offers, 10m, previewPurchases: true)!;
        void Send(RitualSpendingPolicy.DeferralStep step, long at, int version = 0)
        {
            var command = session.Next(state, offers, true, at);
            command.Should().Be(new RitualSpendingPolicy.DeferralCommand(step, version));
            session.Sent(command, state, offers, at).Should().BeTrue();
        }
        Send(RitualSpendingPolicy.DeferralStep.Enter, 1);
        state = state with { Deferring = true, Balance = null, PendingCost = 0 };
        Send(RitualSpendingPolicy.DeferralStep.Select, 2, 37);
        state = state with { Selection = [37], PendingCost = 221, PendingBaseBalance = 240 };
        Send(RitualSpendingPolicy.DeferralStep.Select, 3, 39);
        state = state with { Selection = [37, 39], PendingCost = 267 };
        session.Next(state, offers, false, 4).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Wait);
        Send(RitualSpendingPolicy.DeferralStep.Deselect, 5, 39);
        state = state with { Selection = [37], PendingCost = 267 };
        session.Next(state, offers, true, 6).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Wait);
        state = state with { PendingCost = 221 };
        Send(RitualSpendingPolicy.DeferralStep.Select, 7, 36);
        state = state with { Selection = [37, 36], PendingCost = 235 };
        Send(RitualSpendingPolicy.DeferralStep.Confirm, 8);
        session.LastSkippedVersion.Should().Be(39);
        state = state with { Deferring = false, Selection = [], PendingCost = null, Protected = [37, 36], Available = [39], Balance = 5 };
        session.Next(state, offers, true, 9).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Complete);
        RitualSpendingPolicy.CanReroll([offers[1]], 10m, 5, true, 0).Should().BeFalse();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(false)]
    [DataRow(true)]
    public void RejectedSelectionOnlyAllowsEarlierDeferralsIfThePreviewIsUnchanged(bool changed)
    {
        RitualSpendingPolicy.JoinedOffer[] offers = [
            new(new(37, 30m, 137), new(37, 800, false, RitualServerDataItemState.Available)),
            new(new(39, 20m, 139), new(39, 900, false, RitualServerDataItemState.Available))];
        var state = new RitualSpendingPolicy.Observation(1, 1, true, false, false, 240, null, [], [], [37, 39]);
        var session = RitualSpendingPolicy.DeferralSession.Create(state, offers, 10m)!;
        session.Sent(new(RitualSpendingPolicy.DeferralStep.Enter), state, offers, 1).Should().BeTrue();
        state = state with { Deferring = true, Balance = null, PendingCost = 0 };
        session.Sent(new(RitualSpendingPolicy.DeferralStep.Select, 37), state, offers, 2).Should().BeTrue();
        state = state with { Selection = [37], PendingCost = 221, PendingBaseBalance = 240 };
        session.Sent(new(RitualSpendingPolicy.DeferralStep.Select, 39), state, offers, 3).Should().BeTrue();
        if (changed) state = state with { PendingCost = 222 };
        session.Next(state, offers, true, 2002).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Wait);
        session.Next(state, offers, true, 2003).Step.Should()
            .Be(changed ? RitualSpendingPolicy.DeferralStep.Blocked : RitualSpendingPolicy.DeferralStep.Confirm);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void EmptyDeferModeCanResumeWithTheSettledTributeAndNoExistingFee()
    {
        RitualSpendingPolicy.JoinedOffer[] stock = [new(new(44, 0.0419m, 144), new(44, 5376, false, RitualServerDataItemState.Available))];
        var empty = RitualSpendingPolicy.CaptureObservation(1, 2, true, "1,415 Tribute", stock)!.Value with { ServerBalance = 1415 };
        RitualSpendingPolicy.DeferralSession.Create(empty with { ServerBalance = 95 }, stock, 0.0342m).Should().BeNull();
        RitualSpendingPolicy.DeferralSession.Create(empty with { Selection = [44] }, stock, 0.0342m).Should().BeNull();
        var stalePreview = RitualSpendingPolicy.CaptureObservation(1, 2, true, "1,415( -320 ) Tribute", stock)!.Value with { ServerBalance = 1415 };
        RitualSpendingPolicy.DeferralSession.Create(stalePreview, stock, 0.0342m).Should().BeNull();
        RitualSpendingPolicy.CaptureObservation(1, 2, true, "???", stock).Should().BeNull();

        var session = RitualSpendingPolicy.DeferralSession.Create(empty, stock, 0.0342m)!;
        var select = new RitualSpendingPolicy.DeferralCommand(RitualSpendingPolicy.DeferralStep.Select, 44);
        session.Next(empty, stock, true, 1).Should().Be(select);
        session.Sent(select, empty, stock, 1).Should().BeTrue();
        var selected = empty with { Selection = [44], PendingCost = 320 };
        session.Next(selected, stock, true, 2).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Confirm);
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(false)]
    [DataRow(true)]
    public void UnaffordableLastPageCancelsTheEmptyBatchWithoutSpendingTribute(bool selectionAccepted)
    {
        RitualSpendingPolicy.JoinedOffer[] stock = [new(new(66, 0.0419m, 166), new(66, 4992, false, RitualServerDataItemState.DeferredBefore))];
        var normal = new RitualSpendingPolicy.Observation(1, 3, true, false, false, 95, null, [], [], [66], ServerBalance: 95);
        var empty = normal with { Deferring = true, Balance = null, PendingCost = 0, PendingBaseBalance = 95 };
        var session = RitualSpendingPolicy.DeferralSession.Create(normal, stock, 0.0342m)!;
        session.Sent(new(RitualSpendingPolicy.DeferralStep.Enter), normal, stock, 1).Should().BeTrue();
        session.Sent(new(RitualSpendingPolicy.DeferralStep.Select, 66), empty, stock, 2).Should().BeTrue();
        long cancelAt = 2002;
        if (selectionAccepted)
        {
            var overBudget = empty with { Selection = [66], PendingCost = 320 };
            var deselect = new RitualSpendingPolicy.DeferralCommand(RitualSpendingPolicy.DeferralStep.Deselect, 66);
            session.Next(overBudget, stock, true, 3).Should().Be(deselect);
            session.Sent(deselect, overBudget, stock, 3).Should().BeTrue();
            session.Next(empty with { PendingCost = 320 }, stock, true, 4).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Wait);
            cancelAt = 5;
        }
        else session.Next(empty, stock, true, 2001).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Wait);
        var cancel = new RitualSpendingPolicy.DeferralCommand(RitualSpendingPolicy.DeferralStep.Cancel);
        session.Next(empty, stock, true, cancelAt).Should().Be(cancel);
        session.Sent(cancel, empty, stock, cancelAt).Should().BeTrue();
        session.Next(normal with { Balance = 94, ServerBalance = 94 }, stock, true, cancelAt + 1).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Wait);
        session.Next(normal, stock, true, cancelAt + 2).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Complete);
        session.Cancelled.Should().BeTrue();
        RitualSpendingPolicy.CanReroll(stock, 0.0342m, 95, true, 0).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void DeferralSessionRecoversFromLateEntryAndKeepsItsPriorityAcrossQuoteRefreshes()
    {
        RitualSpendingPolicy.JoinedOffer[] offers = [new(new(2, 450m), new(2, 1000, false, RitualServerDataItemState.Available))];
        var state = new RitualSpendingPolicy.Observation(1, 0, true, false, false, 1000, null, [], [], [2]);
        var session = RitualSpendingPolicy.DeferralSession.Create(state, offers, 0.1m)!;
        var enter = session.Next(state, offers, true, 1);
        session.Sent(enter, state, offers, 1).Should().BeTrue();
        session.Next(state, offers, true, 2001).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Wait);
        var other = RitualSpendingPolicy.DeferralSession.Create(state, offers, 0.1m)!;
        other.Next(state with { Selection = [2] }, offers, true, 1).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Blocked);
        var modified = new[] { offers[0] with { Item = offers[0].Item with { Value = null, Position = new(10, 20) } } };
        session.Next(state with { Deferring = true, Balance = null, PendingCost = 0 }, modified, true, 2002)
            .Should().Be(new RitualSpendingPolicy.DeferralCommand(RitualSpendingPolicy.DeferralStep.Select, 2));
        var identityChanged = RitualSpendingPolicy.DeferralSession.Create(state, offers, 0.1m)!;
        var replaced = new[] { offers[0] with { Item = offers[0].Item with { Address = 42 } } };
        identityChanged.Next(state, replaced, true, 1).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Blocked);
        var interrupted = RitualSpendingPolicy.DeferralSession.Create(state, offers, 0.1m)!;
        var enterAgain = interrupted.Next(state, offers, true, 1);
        interrupted.Sent(enterAgain, state, offers, 1).Should().BeTrue();
        interrupted.Next(state with { Deferring = true, Balance = null, PendingCost = 0, Selection = [99] }, offers, true, 2)
            .Step.Should().NotBe(RitualSpendingPolicy.DeferralStep.Select);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void PendingActionRejectsRepeatsUntilLateConfirmation()
    {
        var gate = new RitualSpendingPolicy.PendingAction();
        var transaction = new RitualSpendingPolicy.Transaction(RitualSpendingPolicy.TransactionKind.EnterDefer, 1, 0, 100, 0, 0, [], 2000);
        var state = new RitualSpendingPolicy.Observation(1, 0, true, false, false, 100, null, [], [], [2]);
        gate.Begin(transaction).Should().BeTrue();
        gate.Begin(transaction).Should().BeFalse();
        gate.Update(state, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        gate.Update(state, 2000).Should().Be(RitualSpendingPolicy.Acknowledgement.TimedOut);
        gate.Begin(transaction).Should().BeFalse();
        gate.Update(state with { Deferring = true }, 2001).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        gate.Waiting.Should().BeFalse();
        gate.Begin(transaction).Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ConfirmedMissingPriceIsSkippedAndOtherOffersKeepTheirNormalProtection()
    {
        RitualSpendingPolicy.JoinedOffer missing = new(new(11, null, 100, IgnoreMissingPrice: true),
            new(11, 4500, false, RitualServerDataItemState.Available));
        RitualSpendingPolicy.JoinedOffer valuable = new(new(12, 0.5m, 101), new(12, 300, false, RitualServerDataItemState.Available));
        RitualSpendingPolicy.PlanDeferrals([missing, valuable], 0.05m).Should().Equal(12);
        RitualSpendingPolicy.ChoosePurchase([missing, valuable], 0.05m, 1000)
            .Should().Be(new RitualSpendingPolicy.Decision(RitualSpendingPolicy.Action.Buy, 12));
        RitualSpendingPolicy.CanReroll([missing, valuable], 0.05m, 1000, true, 1000).Should().BeFalse();
        RitualSpendingPolicy.CanReroll([missing], 0.05m, 1000, true, 1000).Should().BeTrue();
        RitualSpendingPolicy.CanReroll([missing with { Item = missing.Item with { IgnoreMissingPrice = false } }],
            0.05m, 1000, true, 1000).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ProtectedUnpricedOffersDoNotPreventBuyingOrRerolling()
    {
        RitualSpendingPolicy.JoinedOffer[] offers = [
            new(new(42, null, 100), new(42, 65535, false, RitualServerDataItemState.Deferred)),
            new(new(44, 0.08564m, 101), new(44, 410, false, RitualServerDataItemState.Available))];
        RitualSpendingPolicy.ChoosePurchase(offers, 0.0342m, 2608).Kind.Should().Be(RitualSpendingPolicy.Action.Buy);
        RitualSpendingPolicy.ChoosePurchase(offers, 0.0342m, 2608, deferring: true).Kind.Should().Be(RitualSpendingPolicy.Action.Wait);
        RitualSpendingPolicy.CanReroll([offers[0]], 0.0342m, 2608, true, 1000).Should().BeTrue();
        var lastChance = offers[0] with { Server = new(42, 410, false, RitualServerDataItemState.DeferredLastChance) };
        RitualSpendingPolicy.CanReroll([lastChance], 0.0342m, 2608, true, 1000).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void TwoRejectedDeferralsWithFourteenTributeExitTheOwnedEmptyBatch()
    {
        RitualSpendingPolicy.JoinedOffer[] offers = [
            new(new(78, 0.2216m, 100), new(78, 4050, false, RitualServerDataItemState.Available)),
            new(new(76, 0.03887m, 101), new(76, 11162, false, RitualServerDataItemState.Available))];
        var normal = new RitualSpendingPolicy.Observation(1, 4, true, false, false, 14, null, [], [], [78, 76], ServerBalance: 14);
        var preview = normal with { Deferring = true, Balance = null, PendingCost = 0, PendingBaseBalance = 14 };
        var session = RitualSpendingPolicy.DeferralSession.Create(preview, offers, 0.0342m)!;

        var first = session.Next(preview, offers, true, 1);
        first.Should().Be(new RitualSpendingPolicy.DeferralCommand(RitualSpendingPolicy.DeferralStep.Select, 78));
        session.Sent(first, preview, offers, 1).Should().BeTrue();
        session.Next(preview, offers, false, 2001).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Wait);
        var second = session.Next(preview, offers, true, 2002);
        second.Should().Be(new RitualSpendingPolicy.DeferralCommand(RitualSpendingPolicy.DeferralStep.Select, 76));
        session.Sent(second, preview, offers, 2002).Should().BeTrue();
        var cancel = session.Next(preview, offers, true, 4002);
        cancel.Step.Should().Be(RitualSpendingPolicy.DeferralStep.Cancel);
        session.Sent(cancel, preview, offers, 4002).Should().BeTrue();
        session.Next(normal, offers, true, 4003).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Complete);
        session.Cancelled.Should().BeTrue();
        RitualSpendingPolicy.CanReroll(offers, 0.0342m, 14, true, 0).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void AlreadyOpenDeferModeExitsWhenThereIsNothingToSelect()
    {
        RitualSpendingPolicy.JoinedOffer[] offers = [new(new(1, 0.001m, 100), new(1, 300, false, RitualServerDataItemState.Available))];
        var preview = new RitualSpendingPolicy.Observation(1, 2, true, true, false, null, 0, [], [], [1],
            ServerBalance: 2000, PendingBaseBalance: 2000);
        var session = RitualSpendingPolicy.DeferralSession.Create(preview, offers, 0.0342m)!;
        var cancel = session.Next(preview, offers, true, 1);
        cancel.Step.Should().Be(RitualSpendingPolicy.DeferralStep.Cancel);
        session.Sent(cancel, preview, offers, 1).Should().BeTrue();
        session.Next(preview with { Deferring = false, PendingCost = null }, offers, true, 2).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Complete);
        session.LastSkippedVersion.Should().BeNull();
        RitualSpendingPolicy.CanReroll(offers, 0.0342m, 2000, true, 1000).Should().BeTrue();
        RitualSpendingPolicy.DeferralSession.Create(preview with { Selection = [1], PendingCost = 10 }, offers, 0.0342m).Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void PendingActionRetainsItsOriginalSelectionWhenCallerMutatesArray()
    {
        var selection = new[] { 2 };
        var transaction = new RitualSpendingPolicy.Transaction(RitualSpendingPolicy.TransactionKind.Select, 1, 0, 100, 0, 3, selection, 2000);
        var gate = new RitualSpendingPolicy.PendingAction();
        gate.Begin(transaction).Should().BeTrue();
        selection[0] = 4;
        var state = new RitualSpendingPolicy.Observation(1, 0, true, true, false, null, 20, [2, 3], [], [2, 3]);
        gate.Update(state, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
    }

    [TestMethod]
    [TestCategory("Scenario")]
    public void DeferralPlanUsesMarketValueThenColumnAndRow()
    {
        RitualSpendingPolicy.JoinedOffer[] offers =
        [
            new(new(2, 450m, 102, new(78, 0)), new(2, 1000, false, RitualServerDataItemState.Available)),
            new(new(3, 2m, 103, new(0, 156)), new(3, 800, false, RitualServerDataItemState.DeferredLastChance)),
            new(new(4, 500m, 104, new(0, 78)), new(4, 65535, false, RitualServerDataItemState.Deferred)),
            new(new(5, 0.1m, 105, new(78, 78)), new(5, 100, false, RitualServerDataItemState.Available)),
            new(new(9, 2m, 109, new(0, 0)), new(9, 900, false, RitualServerDataItemState.Available)),
            new(new(8, 2m, 108, new(78, 156)), new(8, 80, false, RitualServerDataItemState.Available))
        ];
        RitualSpendingPolicy.PlanDeferrals(offers, 0.1m).Should().Equal(2, 9, 3, 8);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void DeferralPlanSkipsUnknownValueAndRejectsManualSelectionAndDuplicateIdentity()
    {
        var mageblood = new RitualSpendingPolicy.JoinedOffer(new(2, 450m), new(2, 1000, false, RitualServerDataItemState.Available));
        var unknown = new RitualSpendingPolicy.JoinedOffer(new(3, null), new(3, 800, false, RitualServerDataItemState.Available));
        RitualSpendingPolicy.PlanDeferrals([mageblood, unknown], 0.1m).Should().Equal(2);
        RitualSpendingPolicy.PlanDeferrals([mageblood with { Server = mageblood.Server with { Selected = true } }], 0.1m).Should().BeNull();
        RitualSpendingPolicy.PlanDeferrals([mageblood, mageblood], 0.1m).Should().BeNull();
        RitualSpendingPolicy.PlanDeferrals([mageblood], null).Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void UnpricedOfferAllowsVerifiedDeferralAndPreventsPurchaseAndReroll()
    {
        var known = new RitualSpendingPolicy.JoinedOffer(new(2, 3m, 101), new(2, 50, false, RitualServerDataItemState.Available));
        var unknown = new RitualSpendingPolicy.JoinedOffer(new(3, null, 102), new(3, 800, false, RitualServerDataItemState.Available));
        RitualSpendingPolicy.ChoosePurchase([known, unknown], 1m, 1000).Kind.Should().Be(RitualSpendingPolicy.Action.Wait);
        var deferred = known with { Server = known.Server with { State = RitualServerDataItemState.Deferred, Price = 65535 } };
        RitualSpendingPolicy.CanReroll([deferred, unknown], 1m, 1000, true, 0).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void FreeDeferralImmediatelyConfirmsOwnedSelection()
    {
        RitualSpendingPolicy.JoinedOffer[] offers =
        [new(new(2, 0.2878m, 101), new(2, 7568, false, RitualServerDataItemState.DeferredBefore, 14568))];
        var initial = RitualSpendingPolicy.CaptureObservation(1, 0, false, "13,108 Tribute", offers)!.Value with { ServerBalance = 13108 };
        var session = RitualSpendingPolicy.DeferralSession.Create(initial, offers, 0.12m)!;
        var enter = session.Next(initial, offers, true, 1);
        enter.Step.Should().Be(RitualSpendingPolicy.DeferralStep.Enter);
        session.Sent(enter, initial, offers, 1).Should().BeTrue();
        var empty = RitualSpendingPolicy.CaptureObservation(1, 0, true, "13,108 Tribute", offers)!.Value with { ServerBalance = 13108 };
        var select = session.Next(empty, offers, true, 2);
        select.Step.Should().Be(RitualSpendingPolicy.DeferralStep.Select);
        session.Sent(select, empty, offers, 2).Should().BeTrue();
        offers[0] = offers[0] with { Server = offers[0].Server with { Selected = true } };

        RitualSpendingPolicy.CaptureObservation(1, 0, true, "13,108 Tribute", offers).Should().BeNull();
        session.IsFreePreview(1, 0, null, 13108, offers, null).Should().BeFalse();
        session.IsFreePreview(1, 0, 13108, 13107, offers, null).Should().BeFalse();
        session.IsFreePreview(1, 0, 13108, 13108, offers, "Deferring Failed").Should().BeFalse();
        session.IsFreePreview(1, 0, 13108, 13108, offers, null).Should().BeTrue();
        var selected = RitualSpendingPolicy.CaptureObservation(1, 0, true, "13,108 Tribute", offers,
            allowZeroFeeSelection: true)!.Value with { ServerBalance = 13108 };
        var confirm = session.Next(selected, offers, true, 3);
        confirm.Step.Should().Be(RitualSpendingPolicy.DeferralStep.Confirm);
        session.Sent(confirm, selected, offers, 3).Should().BeTrue();
        offers[0] = offers[0] with { Server = offers[0].Server with { Selected = false, State = RitualServerDataItemState.Deferred } };
        var complete = selected with { Deferring = false, Selection = [], PendingCost = null, Protected = [2], Available = [], ServerBalance = 13108 };
        session.Next(complete, offers, true, 4).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Complete);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void FreeDeferralPreviewCanRemoveReservedPurchaseBeforeConfirming()
    {
        RitualSpendingPolicy.JoinedOffer[] offers =
        [new(new(2, 10m, 102), new(2, 500, false, RitualServerDataItemState.Available)),
         new(new(3, 5m, 103), new(3, 3000, false, RitualServerDataItemState.Available))];
        var initial = RitualSpendingPolicy.CaptureObservation(1, 0, false, "5,000 Tribute", offers)!.Value with { ServerBalance = 5000 };
        var session = RitualSpendingPolicy.DeferralSession.Create(initial, offers, 1m, previewPurchases: true, purchaseLimit: 1000)!;
        var enter = session.Next(initial, offers, true, 1);
        session.Sent(enter, initial, offers, 1).Should().BeTrue();
        var preview = RitualSpendingPolicy.CaptureObservation(1, 0, true, "5,000 Tribute", offers)!.Value with { ServerBalance = 5000 };
        var selectFirst = session.Next(preview, offers, true, 2);
        session.Sent(selectFirst, preview, offers, 2).Should().BeTrue();
        offers[0] = offers[0] with { Server = offers[0].Server with { Selected = true } };
        preview = ReadFree();
        var selectSecond = session.Next(preview, offers, true, 3);
        selectSecond.Step.Should().Be(RitualSpendingPolicy.DeferralStep.Select);
        session.Sent(selectSecond, preview, offers, 3).Should().BeTrue();
        offers[1] = offers[1] with { Server = offers[1].Server with { Selected = true } };
        preview = ReadFree();
        var remove = session.Next(preview, offers, true, 4);
        remove.Should().Be(new RitualSpendingPolicy.DeferralCommand(RitualSpendingPolicy.DeferralStep.Deselect, 2));
        session.Sent(remove, preview, offers, 4).Should().BeTrue();
        offers[0] = offers[0] with { Server = offers[0].Server with { Selected = false } };
        preview = ReadFree();
        session.Next(preview, offers, true, 5).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Confirm);
        session.ReservedPurchaseCost.Should().Be(500);

        RitualSpendingPolicy.Observation ReadFree()
        {
            session.IsFreePreview(1, 0, 5000, 5000, offers, null).Should().BeTrue();
            return RitualSpendingPolicy.CaptureObservation(1, 0, true, "5,000 Tribute", offers,
                allowZeroFeeSelection: true)!.Value with { ServerBalance = 5000 };
        }
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CapturedDeferralReadsPendingFeeWithoutUpdatingBalance()
    {
        RitualSpendingPolicy.JoinedOffer[] offers = [new(new(2, 1m), new(2, 189, true, RitualServerDataItemState.DeferredBefore)),
            new(new(8, 2m), new(8, 65535, false, RitualServerDataItemState.Deferred))];
        var observation = RitualSpendingPolicy.CaptureObservation(1, 0, true, "2,367( -21 ) Tribute", offers);
        observation.Should().NotBeNull();
        observation!.Value.Balance.Should().BeNull();
        observation.Value.PendingBaseBalance.Should().Be(2367);
        observation.Value.PendingCost.Should().Be(21);
        observation.Value.Selection.Should().Equal(2);
        observation.Value.Protected.Should().Equal(8);
        RitualSpendingPolicy.CaptureObservation(1, 0, true, "unreadable", offers).Should().BeNull();
        var normal = RitualSpendingPolicy.CaptureObservation(1, 0, false, "1,500 Tribute", offers);
        normal!.Value.Balance.Should().Be(1500);
    }

    [TestMethod]
    [TestCategory("Scenario")]
    public void DeferralAcknowledgementsRequireExactOwnedSelectionAndProtection()
    {
        var enter = new RitualSpendingPolicy.Transaction(RitualSpendingPolicy.TransactionKind.EnterDefer, 1, 0, 2367, 0, 0, [], 2000);
        var state = new RitualSpendingPolicy.Observation(1, 0, true, true, false, null, 0, [], [], [2, 3]);
        RitualSpendingPolicy.Observe(enter, state, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        var select = enter with { Kind = RitualSpendingPolicy.TransactionKind.Select, ItemVersion = 2 };
        RitualSpendingPolicy.Observe(select, state, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        state = state with { Selection = [2], PendingCost = 21 };
        RitualSpendingPolicy.Observe(select, state with { PendingBaseBalance = 2500 }, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(select, state with { PendingBaseBalance = 2367, PendingCost = 0 }, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        RitualSpendingPolicy.Observe(select, state with { PendingCost = 2368 }, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(select, state, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        var confirm = enter with { Kind = RitualSpendingPolicy.TransactionKind.ConfirmDefer, Cost = 21, Selection = [2] };
        var completed = state with { Deferring = false, Selection = [], Protected = [2], Balance = 2346 };
        RitualSpendingPolicy.Observe(confirm, completed, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        RitualSpendingPolicy.Observe(confirm, completed with { Protected = [] }, 2000).Should().Be(RitualSpendingPolicy.Acknowledgement.TimedOut);
        RitualSpendingPolicy.Observe(confirm, completed with { Balance = 2367 }, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void SpendingAcknowledgementsFailClosedOnStaleOrIncompleteObservations()
    {
        var buy = new RitualSpendingPolicy.Transaction(RitualSpendingPolicy.TransactionKind.Buy, 1, 3, 1000, 200, 2, [], 2000);
        var state = new RitualSpendingPolicy.Observation(1, 3, true, false, true, 800, null, [], [], [3]);
        RitualSpendingPolicy.Observe(buy, state, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        RitualSpendingPolicy.Observe(buy, state, 2000).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        RitualSpendingPolicy.Observe(buy, state with { DeliveryVerified = false }, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        RitualSpendingPolicy.Observe(buy, state with { Complete = false }, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Rejected);
        RitualSpendingPolicy.Observe(buy, state with { Window = 2 }, 1000).Should().Be(RitualSpendingPolicy.Acknowledgement.Rejected);
        RitualSpendingPolicy.Observe(buy, state with { Available = [2, 3] }, 2000).Should().Be(RitualSpendingPolicy.Acknowledgement.TimedOut);
        var reroll = buy with { Kind = RitualSpendingPolicy.TransactionKind.Reroll, Cost = 0 };
        RitualSpendingPolicy.Observe(reroll, state with { Page = 4, Balance = 1000, Available = [2, 3] }, 1000)
            .Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        RitualSpendingPolicy.Observe(reroll, state with { Page = 3, Balance = 1000 }, 2000)
            .Should().Be(RitualSpendingPolicy.Acknowledgement.TimedOut);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CapturedOffersHaveStableOrderAcrossUiAndServerReordering()
    {
        RitualSpendingPolicy.ItemQuote[] items = [new(2, 450m), new(3, null)];
        RitualSpendingPolicy.ServerOffer[] server = [new(3, 4550, false, RitualServerDataItemState.Available),
            new(2, 189, true, RitualServerDataItemState.DeferredBefore)];
        var joined = RitualSpendingPolicy.JoinOffers(items, server);
        joined.Should().NotBeNull();
        joined![0].Server.Should().Be(server[1]);
        joined[1].Item.Value.Should().BeNull();
        RitualSpendingPolicy.JoinOffers([items[1], items[0]], [server[1], server[0]]).Should().Equal(joined);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void RerollResumesSpendingWhenNewPageRetainsConfirmedDeferral()
    {
        RitualSpendingPolicy.ItemQuote[] items = [new(16, 8.34m, 101), new(25, 17.1m, 102, new(78, 0))];
        RitualSpendingPolicy.ServerOffer deferred = new(8, 65535, false, RitualServerDataItemState.Deferred);
        RitualSpendingPolicy.ServerOffer[] server = [new(16, 191, false, RitualServerDataItemState.DeferredBefore),
            new(25, 800, false, RitualServerDataItemState.Available), deferred];
        var offers = RitualSpendingPolicy.JoinOffers(items, server);
        offers.Should().HaveCount(2);
        RitualSpendingPolicy.JoinOffers(items, [server[0], server[1], deferred with { Selected = true }]).Should().BeNull();
        RitualSpendingPolicy.JoinOffers(items, [server[0], server[1], new(26, 120, false, RitualServerDataItemState.Available)]).Should().BeNull();

        var oldBalance = RitualSpendingPolicy.CaptureObservation(1, 1, false, "2,294 Tribute", offers, [8])!.Value;
        var newBalance = RitualSpendingPolicy.CaptureObservation(1, 1, false, "1,294 Tribute", offers, [8])!.Value;
        var pending = new RitualSpendingPolicy.PendingAction();
        RitualSpendingPolicy.Transaction reroll = new(RitualSpendingPolicy.TransactionKind.Reroll, 1, 0, 2294, 1000, 0, [], 2000);
        pending.Begin(reroll).Should().BeTrue();
        pending.Update(oldBalance, 1100).Should().Be(RitualSpendingPolicy.Acknowledgement.Pending);
        pending.Update(newBalance, 1200).Should().Be(RitualSpendingPolicy.Acknowledgement.Confirmed);
        RitualSpendingPolicy.Observe(reroll, newBalance with { Page = 2 }, 1200).Should().Be(RitualSpendingPolicy.Acknowledgement.Rejected);

        RitualSpendingPolicy.PlanDeferrals(offers, 5m).Should().Equal(25, 16);
        RitualSpendingPolicy.ChoosePurchase(offers, 5m, 1294).Should().Be(new RitualSpendingPolicy.Decision(RitualSpendingPolicy.Action.Buy, 25));
        RitualSpendingPolicy.CanReroll(offers, 5m, 1294, true, 1000).Should().BeFalse();

        var deferral = RitualSpendingPolicy.DeferralSession.Create(newBalance, offers, 5m)!;
        var state = newBalance;
        void Send(RitualSpendingPolicy.DeferralStep step, long at, int version = 0)
        {
            var command = deferral.Next(state, offers, true, at);
            command.Should().Be(new RitualSpendingPolicy.DeferralCommand(step, version));
            deferral.Sent(command, state, offers, at).Should().BeTrue();
            deferral.Next(state, offers, true, at + 1).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Wait);
        }
        Send(RitualSpendingPolicy.DeferralStep.Enter, 1201);
        state = state with { Deferring = true, Balance = null, PendingCost = 0 };
        Send(RitualSpendingPolicy.DeferralStep.Select, 1203, 25);
        state = state with { Selection = [25], PendingCost = 72 };
        Send(RitualSpendingPolicy.DeferralStep.Select, 1205, 16);
        state = state with { Selection = [25, 16], PendingCost = 93 };
        Send(RitualSpendingPolicy.DeferralStep.Confirm, 1207);
        state = newBalance with { Balance = 1201, Protected = [8, 16, 25], Available = [] };
        deferral.Next(state, offers, true, 1209).Step.Should().Be(RitualSpendingPolicy.DeferralStep.Complete);
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void OfferJoinRejectsMissingDuplicateOrUnusableServerData()
    {
        RitualSpendingPolicy.ItemQuote[] items = [new(2, 450m), new(3, 1m)];
        RitualSpendingPolicy.ServerOffer[] server = [new(2, 189, false, RitualServerDataItemState.Available),
            new(3, 4550, false, RitualServerDataItemState.Available)];
        RitualSpendingPolicy.JoinOffers(items, [server[0]]).Should().BeNull();
        RitualSpendingPolicy.JoinOffers(items, [server[0], server[0]]).Should().BeNull();
        RitualSpendingPolicy.JoinOffers([items[0], items[0]], server).Should().BeNull();
        RitualSpendingPolicy.JoinOffers(items, [server[0], server[1] with { Price = 65535 }]).Should().BeNull();
        RitualSpendingPolicy.JoinOffers(items, [server[0], server[1] with { State = (RitualServerDataItemState)999 }]).Should().BeNull();
        RitualSpendingPolicy.JoinOffers(items, [server[0], server[1] with { Price = 65535, State = RitualServerDataItemState.Deferred }]).Should().NotBeNull();
    }

    [DataTestMethod]
    [TestCategory("Boundary")]
    [DataRow("2,367( -21 ) Tribute", true, 21)]
    [DataRow("2,367( -1,200 ) Tribute", true, 1200)]
    [DataRow("0( -0 ) Tribute", true, 0)]
    [DataRow("2,367 Tribute", false, 0)]
    [DataRow("2,367( +21 ) Tribute", false, 0)]
    [DataRow("2,367( -21 ) Tribute extra", false, 0)]
    [DataRow("2,36( -21 ) Tribute", false, 0)]
    [DataRow(null, false, 0)]
    public void PendingDeferralParserAcceptsOnlyUnambiguousDisplayedDebits(string? text, bool valid, int expected)
    {
        RitualSpendingPolicy.TryParsePendingDeferral(text, out int cost, out _).Should().Be(valid);
        cost.Should().Be(expected);
    }

    [DataTestMethod]
    [TestCategory("Boundary")]
    [DataRow("1,130 Tribute", true, 1130)]
    [DataRow("1\u00A0130 Tribute", true, 1130)]
    [DataRow("1\u202F130 Tribute", true, 1130)]
    [DataRow("0 Tribute", true, 0)]
    [DataRow("2147483647 Tribute", true, 2147483647)]
    [DataRow("2,147,483,648 Tribute", false, 0)]
    [DataRow("1,13 Tribute", false, 0)]
    [DataRow("1,000,00 Tribute", false, 0)]
    [DataRow("-10 Tribute", false, 0)]
    [DataRow("1,130 Tribute pending", false, 0)]
    [DataRow("", false, 0)]
    [DataRow(null, false, 0)]
    public void TributeParserAcceptsOnlyCompleteUnambiguousBalances(string? text, bool valid, int expected)
    {
        RitualSpendingPolicy.TryParseTribute(text, out int tribute).Should().Be(valid);
        tribute.Should().Be(expected);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void UnpricedMagebloodBlocksPurchasesAndRerollsButAllowsOtherDeferrals()
    {
        RitualSpendingPolicy.JoinedOffer[] offers = [
            new(new(1, null, 101), new(1, 500, false, RitualServerDataItemState.Available)),
            new(new(2, 2m, 102), new(2, 100, false, RitualServerDataItemState.Available))];
        RitualSpendingPolicy.ChoosePurchase(offers, 0.01m, 2000).Kind.Should().Be(RitualSpendingPolicy.Action.Wait);
        RitualSpendingPolicy.CanReroll(offers, 0.01m, 2000, true, 0).Should().BeFalse();
        RitualSpendingPolicy.PlanDeferrals(offers, 0.01m).Should().Equal(2);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void RerollRequiresAValuableLastChanceOfferToBeProtectedAgain()
    {
        RitualSpendingPolicy.JoinedOffer[] offers = [
            new(new(1, 450m, 101), new(1, 10000, false, RitualServerDataItemState.DeferredLastChance))];
        RitualSpendingPolicy.CanReroll(offers, 0.01m, 1000, true, 0).Should().BeFalse();
        RitualSpendingPolicy.PlanDeferrals(offers, 0.01m).Should().Equal(1);
        offers[0] = offers[0] with { Server = offers[0].Server with { State = RitualServerDataItemState.Deferred } };
        RitualSpendingPolicy.CanReroll(offers, 0.01m, 1000, true, null).Should().BeFalse();
        RitualSpendingPolicy.CanReroll(offers, 0.01m, 1000, true, 0).Should().BeTrue();
        RitualSpendingPolicy.CanReroll(offers, 0.01m, 1000, false, 0).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void DuplicateLowValueOfferStillBlocksReroll()
    {
        RitualSpendingPolicy.JoinedOffer offer = new(new(1, 0.001m, 101), new(1, 100, false, RitualServerDataItemState.Available));
        RitualSpendingPolicy.CanReroll([offer, offer], 0.01m, 1000, true, 0).Should().BeFalse();
    }

    [DataTestMethod]
    [TestCategory("Boundary")]
    [DataRow(0, true, 0, true)]
    [DataRow(0, true, 1, false)]
    [DataRow(100, false, 0, false)]
    [DataRow(100, true, -1, false)]
    public void RerollRequiresEnabledAffordableNonnegativeCost(int tribute, bool enabled, int cost, bool expected)
    {
        RitualSpendingPolicy.JoinedOffer offer = new(new(1, 0.001m, 101), new(1, 100, false, RitualServerDataItemState.Available));
        RitualSpendingPolicy.CanReroll([offer], 0.01m, tribute, enabled, cost).Should().Be(expected);
    }
}
