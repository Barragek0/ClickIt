namespace ClickIt.Tests.Features.Click
{
    public partial class UltimatumPreviewServiceTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void HoverProbe_RechecksAuthorizationInsideCursorDispatch()
        {
            var settings = new ClickItSettings();
            settings.Enable.Value = true;
            bool dispatched = false;
            var dependencies = new UltimatumAutomationServiceDependencies(settings, null!,
                new TimeCache<List<LabelOnGround>>(() => [], 50), _ => true, (_, _) => true, _ => { },
                (_, _, _, _) => true, () => { }, () => false, _ => { },
                DispatchInput: action =>
                {
                    dispatched = true;
                    settings.Enable.Value = false;
                    action();
                    return true;
                });
            var preview = new UltimatumHoverPreview(dependencies);
            var method = typeof(UltimatumHoverPreview).GetMethod("TryMoveCursor", BindingFlags.Instance | BindingFlags.NonPublic)!;
            bool moved = (bool)method.Invoke(preview, [1, 1, (Func<bool>)(() => settings.Enable.Value)])!;
            dispatched.Should().BeTrue();
            moved.Should().BeFalse();
        }
    }
}
