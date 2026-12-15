namespace ClickIt.Tests.Features.Click.Application;

[TestClass]
public sealed class AutoAuguryFatesClickServiceTests
{
    private static readonly RectangleF CardRect = new(50, 60, 100, 120);
    private static readonly RectangleF ConfirmRect = new(400, 500, 100, 40);

    [TestMethod]
    [TestCategory("Regression")]
    public void BridgeOrderProjection_UsesEnumeratorAndPreservesOrderAndSelection()
    {
        var order = new EnumeratedOrder([("first", CardRect, true), ("second", ConfirmRect, false)]);
        var cards = AutoAuguryFatesClickService.ProjectCards(order);

        cards.Should().Equal(
            new AutoAuguryFatesClickService.Card("first", CardRect, true),
            new AutoAuguryFatesClickService.Card("second", ConfirmRect, false));
        order.EnumerationCount.Should().Be(1);
        AutoAuguryFatesClickService.ProjectCards(new EnumeratedOrder([])).Should().BeEmpty();
    }

    private sealed class EnumeratedOrder((string Fate, RectangleF CardRect, bool Selected)[] items)
        : IReadOnlyList<(string Fate, RectangleF CardRect, bool Selected)>
    {
        public int EnumerationCount { get; private set; }
        public int Count => items.Length;
        public (string Fate, RectangleF CardRect, bool Selected) this[int index] => throw new InvalidOperationException("Use the enumerator.");
        public IEnumerator<(string Fate, RectangleF CardRect, bool Selected)> GetEnumerator()
        {
            EnumerationCount++;
            return ((IEnumerable<(string Fate, RectangleF CardRect, bool Selected)>)items).GetEnumerator();
        }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void BridgeOrderProjection_PropagatesUnreadableEnumerationAndDisposesIt()
    {
        var order = new UnreadableOrder();
        FluentActions.Invoking(() => AutoAuguryFatesClickService.ProjectCards(order)).Should().Throw<InvalidOperationException>();
        order.Disposed.Should().BeTrue();
    }

    private sealed class UnreadableOrder : IReadOnlyList<(string Fate, RectangleF CardRect, bool Selected)>
    {
        public bool Disposed { get; private set; }
        public int Count => 2;
        public (string Fate, RectangleF CardRect, bool Selected) this[int index] => throw new InvalidOperationException();
        public IEnumerator<(string Fate, RectangleF CardRect, bool Selected)> GetEnumerator()
        {
            try
            {
                yield return ("first", CardRect, false);
                throw new InvalidOperationException("Bridge changed while reading.");
            }
            finally { Disposed = true; }
        }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    [DataTestMethod]
    [TestCategory("Settings")]
    [DataRow(false, false, false)]
    [DataRow(false, true, false)]
    [DataRow(true, false, false)]
    [DataRow(true, true, true)]
    public void IsEnabledBySettings_RequiresFateEncountersAndRecommendations(bool clickFates, bool recommendations, bool expected)
    {
        var settings = new ClickItSettings();
        settings.ClickFates.Value = clickFates;
        settings.ClickRecommendedFates.Value = recommendations;

        AutoAuguryFatesClickService.IsEnabledBySettings(settings).Should().Be(expected);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void OpeningAndHover_RequireASettledPanelAndReadableTarget()
    {
        AutoAuguryFatesClickService.IsWithinOpeningSettle(1000, 1099).Should().BeTrue();
        AutoAuguryFatesClickService.IsWithinOpeningSettle(1000, 1100).Should().BeFalse();
        AutoAuguryFatesClickService.IsHoverOnElement(null, 0).Should().BeFalse();
        AutoAuguryFatesClickService.IsHoverOnElement(null, 123).Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Scenario")]
    public void Cauldron_ChoosesUnselectedCardThenConfirmsSelectedCard()
    {
        var card = new AutoAuguryFatesClickService.Card("Fate", CardRect, false);
        var advice = new AutoAuguryFatesClickService.Advice(true, false, "Fate", CardRect, ConfirmRect);
        AutoAuguryFatesClickService.TryChooseAction(advice, [card], out var target, out bool confirm).Should().BeTrue();
        target.Should().Be(card);
        confirm.Should().BeFalse();

        advice = advice with { Fate = "", CardRect = default };
        AutoAuguryFatesClickService.TryChooseAction(advice, [card with { Selected = true }], out _, out confirm).Should().BeTrue();
        confirm.Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void Boss_RespectsOrderAndWaitsForSelectionBeforeProceeding()
    {
        RectangleF second = new(200, 60, 100, 120);
        var first = new AutoAuguryFatesClickService.Card("Fate", CardRect, false);
        var next = new AutoAuguryFatesClickService.Card("Fate", second, false);
        var advice = new AutoAuguryFatesClickService.Advice(true, true, "Fate", CardRect, ConfirmRect);
        AutoAuguryFatesClickService.TryChooseAction(advice, [first, next], out var target, out _).Should().BeTrue();
        target.Rect.Should().Be(CardRect);
        var pending = new AutoAuguryFatesClickService.PendingClick(true, false, "Fate", CardRect, 0);
        AutoAuguryFatesClickService.HasPlacementAdvanced(pending, advice, [first, next]).Should().BeFalse();
        advice = advice with { CardRect = second };
        AutoAuguryFatesClickService.HasPlacementAdvanced(pending, advice, [first with { Selected = true }, next]).Should().BeTrue();
        AutoAuguryFatesClickService.HasPlacementAdvanced(pending with { SelectedCount = 1 }, advice, [first with { Selected = true }, next]).Should().BeFalse();
        AutoAuguryFatesClickService.HasPlacementAdvanced(pending with { SelectedCount = 1 }, advice, [first with { Selected = true }, next with { Selected = true }]).Should().BeTrue();
        AutoAuguryFatesClickService.TryChooseAction(advice, [first with { Selected = true }, next], out target, out _).Should().BeTrue();
        target.Rect.Should().Be(second);
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void PlacementProgress_EnumeratesCustomReadOnlyCards()
    {
        var card = new AutoAuguryFatesClickService.Card("Fate", CardRect, true);
        var cards = new global::ClickIt.Tests.Shared.TestUtils.EnumeratorOnlyReadOnlyList<AutoAuguryFatesClickService.Card>(card);
        var advice = new AutoAuguryFatesClickService.Advice(true, true, "Fate", CardRect, ConfirmRect);
        var pending = new AutoAuguryFatesClickService.PendingClick(true, false, "Fate", CardRect, 0);

        AutoAuguryFatesClickService.HasPlacementAdvanced(pending, advice, cards).Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void BridgeAdvice_DisagreesOrIsNotReady_DoesNotAuthorizeClick()
    {
        var card = new AutoAuguryFatesClickService.Card("Fate", CardRect, false);
        var advice = new AutoAuguryFatesClickService.Advice(true, true, "Different", CardRect, ConfirmRect);
        AutoAuguryFatesClickService.TryChooseAction(advice, [card], out _, out _).Should().BeFalse();
        AutoAuguryFatesClickService.TryChooseAction(advice with { Ready = false }, [card], out _, out _).Should().BeFalse();
        AutoAuguryFatesClickService.TryChooseAction(advice with { Fate = "", CardRect = default }, [], out _, out bool confirm).Should().BeTrue();
        confirm.Should().BeTrue();
        var pendingConfirm = new AutoAuguryFatesClickService.PendingClick(true, true, "", ConfirmRect, 0);
        AutoAuguryFatesClickService.HasPlacementAdvanced(pendingConfirm, advice, [card with { Selected = true }]).Should().BeFalse();
    }
}
