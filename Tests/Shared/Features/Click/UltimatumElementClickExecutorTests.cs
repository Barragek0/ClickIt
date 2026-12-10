namespace ClickIt.Tests.Features.Click
{
    [TestClass]
    public class UltimatumElementClickExecutorTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void TryClickElement_DoesNotReportSuccessOrRecordIntervalWhenInputIsRejected()
        {
            bool recorded = false;
            bool result = UltimatumElementClickExecutor.TryClickElement(
                new RectangleF(10, 10, 20, 20), null!, Vector2.Zero,
                "outside", "reject", "click", _ => true, (_, _) => true,
                _ => { }, (_, _, _) => false, () => recorded = true);

            result.Should().BeFalse();
            recorded.Should().BeFalse();
        }

        [TestMethod]
        public void TryClickElement_ReturnsFalse_WhenCursorIsOutsideWindow()
        {
            bool clicked = false;
            bool recorded = false;

            bool result = UltimatumElementClickExecutor.TryClickElement(
                new RectangleF(10, 10, 20, 20),
                null!,
                new Vector2(100, 200),
                "outside-window",
                "reject",
                "click",
                _ => false,
                (_, _) => true,
                _ => { },
                (_, _, _) => { clicked = true; return true; },
                () => recorded = true);

            result.Should().BeFalse();
            clicked.Should().BeFalse();
            recorded.Should().BeFalse();
        }

        [TestMethod]
        public void TryClickElement_ReturnsFalse_WhenCenterIsNotClickable()
        {
            string? debugLine = null;

            bool result = UltimatumElementClickExecutor.TryClickElement(
                new RectangleF(10, 10, 20, 20),
                null!,
                new Vector2(0, 0),
                "outside-window",
                "[reject]",
                "[click]",
                _ => true,
                (_, _) => false,
                msg => debugLine = msg,
                (_, _, _) => true,
                () => { });

            result.Should().BeFalse();
            debugLine.Should().NotBeNull();
            debugLine!.Should().Contain("[reject]");
            debugLine.Should().Contain("center=");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TryClickElement_UsesUnblockedPartOfChoice()
        {
            Vector2 clicked = default;
            bool result = UltimatumElementClickExecutor.TryClickElement(
                new RectangleF(10, 10, 100, 40), null!, new Vector2(100, 200),
                "outside", "reject", "click", _ => true, (point, _) => point.X < 40,
                _ => { }, (point, _, _) => { clicked = point; return true; }, () => { });
            result.Should().BeTrue();
            clicked.X.Should().BeInRange(110, 140);
            clicked.Y.Should().BeInRange(210, 250);
        }

        [TestMethod]
        public void TryClickElement_ClicksCenterOffsetAndRecordsInterval_WhenAllowed()
        {
            Vector2 clickedPos = default;
            bool recorded = false;

            bool result = UltimatumElementClickExecutor.TryClickElement(
                new RectangleF(10, 20, 30, 40),
                null!,
                new Vector2(100, 200),
                "outside-window",
                "[reject]",
                "[click]",
                _ => true,
                (_, _) => true,
                _ => { },
                (pos, _, _) => { clickedPos = pos; return true; },
                () => recorded = true);

            result.Should().BeTrue();
            clickedPos.Should().Be(new Vector2(125, 240));
            recorded.Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TryClickElement_ForwardsPausedOverride_WhenEnabledForPanelInteraction()
        {
            bool? forwardedPauseOverride = null;

            bool result = UltimatumElementClickExecutor.TryClickElement(
                new RectangleF(10, 20, 30, 40),
                null!,
                new Vector2(100, 200),
                "outside-window",
                "reject",
                "click",
                _ => true,
                (_, _) => true,
                _ => { },
                (_, _, allowWhenPaused) => { forwardedPauseOverride = allowWhenPaused; return true; },
                () => { },
                allowWhenPaused: true);

            result.Should().BeTrue();
            forwardedPauseOverride.Should().BeTrue();
        }
    }
}
