namespace ClickIt.Tests.UI;

[TestClass]
public class UiRegionRectangleOverlayTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void IsEnabled_RequiresDebugModeAndRegionToggle()
    {
        var settings = new ClickItSettings();
        settings.DebugShowUnclickableScreenRegions.Value = true;

        UiRegionRectangleOverlay.IsEnabled(settings).Should().BeFalse();

        settings.DebugMode.Value = true;
        UiRegionRectangleOverlay.IsEnabled(settings).Should().BeTrue();

        settings.DebugShowUnclickableScreenRegions.Value = false;
        UiRegionRectangleOverlay.IsEnabled(settings).Should().BeFalse();
    }

    [TestMethod]
    public void TryGetDrawRect_ConvertsStandardRectToMinMax()
    {
        bool ok = UiRegionRectangleOverlay.TryGetDrawRect(
            new RectangleF(100f, 200f, 400f, 400f), out NumericsVector2 min, out NumericsVector2 max);

        ok.Should().BeTrue();
        min.Should().Be(new NumericsVector2(100f, 200f), "left/top are the draw-list min");
        max.Should().Be(new NumericsVector2(500f, 600f), "right/bottom are left/top plus extents");
    }

    [TestMethod]
    public void TryGetDrawRect_ReturnsFalse_ForEmptyOrDegenerateRect()
    {
        UiRegionRectangleOverlay.TryGetDrawRect(RectangleF.Empty, out _, out _).Should().BeFalse();
        UiRegionRectangleOverlay.TryGetDrawRect(new RectangleF(100f, 100f, 0f, 50f), out _, out _).Should().BeFalse();
    }
}
