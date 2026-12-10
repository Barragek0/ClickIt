namespace ClickIt.Tests.Features.Click
{
    public partial class OffscreenPathingCoordinatorTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void TryStartTraversal_ConfirmsPreferredCursedCurrencyBeforeWalking()
        {
            var settings = new ClickItSettings();
            settings.ClickUltimatumCursedCurrency.Value = true;
            var runtimeState = new ClickRuntimeState();
            var coordinator = CreateCoordinator(runtimeState, settings: settings);
            Entity currency = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(
                address: 12, path: "Metadata/MiscellaneousObjects/Ultimatum/UltimatumCursedCurrency/UltiimatumCursedCurrencyChaos", distancePlayer: 20f);

            InvokeTryStartTraversal(coordinator, currency, out _).Should().BeFalse();
            runtimeState.StickyOffscreenTargetAddress.Should().Be(0);
            Thread.Sleep(70);
            InvokeTryStartTraversal(coordinator, currency, out _).Should().BeTrue();
            runtimeState.StickyOffscreenTargetAddress.Should().Be(12);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void CursedCurrencyConfirmedNoRoute_IsExcludedUntilTraversalStateIsCleared()
        {
            var settings = new ClickItSettings();
            settings.ClickUltimatumCursedCurrency.Value = true;
            settings.WalkTowardOffscreenLabels.Value = true;
            var runtimeState = new ClickRuntimeState();
            var coordinator = CreateCoordinator(runtimeState, settings: settings);
            Entity currency = OffscreenStickyTargetGraphShaper.CreateActiveStickyEntity(
                address: 12, path: "Metadata/MiscellaneousObjects/Ultimatum/UltimatumCursedCurrency/UltiimatumCursedCurrencyChaos", distancePlayer: 20f);

            InvokeTryStartTraversal(coordinator, currency, out _).Should().BeFalse();
            Thread.Sleep(70);
            RuntimeMemberAccessor.SetRequiredMember(coordinator, "_blockedTargetAddress", 12L);
            RuntimeMemberAccessor.SetRequiredMember(coordinator, "_blockedAtMs", Environment.TickCount64);
            RuntimeMemberAccessor.SetRequiredMember(coordinator, "_blockedNoRouteWasConfirmed", true);

            coordinator.TryWalkTowardOffscreenTarget(currency).Should().BeFalse();

            var rejected = (Dictionary<long, long>)RuntimeMemberAccessor.GetRequiredMemberValue(coordinator, "_unreachableCurrency")!;
            rejected.Should().ContainKey(12);
            runtimeState.StickyOffscreenTargetAddress.Should().Be(0);
            coordinator.CancelTraversalState();
            rejected.Should().BeEmpty();
        }
    }
}
