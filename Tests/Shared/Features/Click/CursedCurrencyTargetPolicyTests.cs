namespace ClickIt.Tests.Features.Click
{
    [TestClass]
    public class CursedCurrencyTargetPolicyTests
    {
        private const string CurrencyPath = "Metadata/MiscellaneousObjects/Ultimatum/UltimatumCursedCurrency/UltiimatumCursedCurrencyChaos";

        [TestMethod]
        [TestCategory("Settings")]
        public void ShouldSelect_RequiresTheIndependentSettingToBeEnabled()
        {
            ShouldSelect(enabled: false).Should().BeFalse();
            ShouldSelect(enabled: true).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        [DataRow(false, false, true, false)]
        [DataRow(true, true, true, false)]
        [DataRow(true, false, false, false)]
        [DataRow(true, false, true, true)]
        public void ShouldSelect_RejectsInvalidHiddenUntargetableOrOpenedEntities(
            bool valid,
            bool hidden,
            bool targetable,
            bool opened)
        {
            CursedCurrencyTargetPolicy.ShouldSelect(
                enabled: true,
                isValid: valid,
                isHidden: hidden,
                isTargetable: targetable,
                isOpened: opened,
                path: CurrencyPath,
                distance: 10f,
                distanceEnabled: false,
                maxDistance: 0f).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void ShouldSelect_RequiresTheCursedCurrencyMetadataAndAValidDistance()
        {
            CursedCurrencyTargetPolicy.ShouldSelect(true, true, false, true, false,
                "Metadata/MiscellaneousObjects/Ultimatum/Other", 10f, false, 0f).Should().BeFalse();
            CursedCurrencyTargetPolicy.ShouldSelect(true, true, false, true, false,
                CurrencyPath, float.NaN, false, 0f).Should().BeFalse();
            CursedCurrencyTargetPolicy.ShouldSelect(true, true, false, true, false,
                path: CurrencyPath.ToUpperInvariant(), distance: 10f, distanceEnabled: false, maxDistance: 0f).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void ShouldSelect_EnforcesConfiguredClickDistanceOnlyWhenEnabled()
        {
            CursedCurrencyTargetPolicy.ShouldSelect(true, true, false, true, false,
                path: CurrencyPath, distance: 21f, distanceEnabled: true, maxDistance: 20f).Should().BeFalse();
            CursedCurrencyTargetPolicy.ShouldSelect(true, true, false, true, false,
                path: CurrencyPath, distance: 21f, distanceEnabled: false, maxDistance: 20f).Should().BeTrue();
            CursedCurrencyTargetPolicy.ShouldSelect(true, true, false, true, false,
                path: CurrencyPath, distance: 20f, distanceEnabled: true, maxDistance: 20f).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ShouldWalkToward_RequiresAnUnopenedVisibleTargetableCurrencyWithinSearchRange()
        {
            CursedCurrencyTargetPolicy.ShouldWalkToward(true, false, true, false, CurrencyPath, 50000f).Should().BeTrue();
            CursedCurrencyTargetPolicy.ShouldWalkToward(true, false, true, false, CurrencyPath, 50001f).Should().BeFalse();
            CursedCurrencyTargetPolicy.ShouldWalkToward(true, true, true, false, CurrencyPath, 10f).Should().BeFalse();
            CursedCurrencyTargetPolicy.ShouldWalkToward(true, false, false, false, CurrencyPath, 10f).Should().BeFalse();
            CursedCurrencyTargetPolicy.ShouldWalkToward(true, false, true, true, CurrencyPath, 10f).Should().BeFalse();
            CursedCurrencyTargetPolicy.ShouldWalkToward(true, false, true, false,
                "Metadata/MiscellaneousObjects/Ultimatum/Other", 10f).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void IsProjectedPointInWindow_RejectsOffscreenProjectionEvenWhenProbeCouldReachViewport()
        {
            var window = new RectangleF(100f, 50f, 800f, 600f);

            CursedCurrencyTargetPolicy.IsProjectedPointInWindow(new Vector2(99f, 300f), window).Should().BeFalse();
            CursedCurrencyTargetPolicy.IsProjectedPointInWindow(new Vector2(900f, 300f), window).Should().BeTrue();
            CursedCurrencyTargetPolicy.IsProjectedPointInWindow(new Vector2(float.NaN, 300f), window).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void IsDispatchPointAllowed_RequiresVisiblePointAndClickableRegion()
        {
            var window = new RectangleF(100f, 50f, 800f, 600f);
            Vector2 checkedClientPoint = default;

            CursedCurrencyTargetPolicy.IsDispatchPointAllowed(
                new Vector2(250f, 200f), window, CurrencyPath, (point, path) =>
                {
                    checkedClientPoint = point;
                    path.Should().Be(CurrencyPath);
                    return true;
                }).Should().BeTrue();
            checkedClientPoint.Should().Be(new Vector2(150f, 150f));
            CursedCurrencyTargetPolicy.IsDispatchPointAllowed(
                new Vector2(99f, 200f), window, CurrencyPath, static (_, _) => true).Should().BeFalse();
            CursedCurrencyTargetPolicy.IsDispatchPointAllowed(
                new Vector2(250f, 200f), window, CurrencyPath, static (_, _) => false).Should().BeFalse();
            CursedCurrencyTargetPolicy.IsDispatchPointAllowed(
                new Vector2(250f, 200f), window, CurrencyPath, null).Should().BeFalse();
        }

        private static bool ShouldSelect(bool enabled)
            => CursedCurrencyTargetPolicy.ShouldSelect(
                enabled,
                isValid: true,
                isHidden: false,
                isTargetable: true,
                isOpened: false,
                path: CurrencyPath,
                distance: 10f,
                distanceEnabled: false,
                maxDistance: 0f);
    }
}
