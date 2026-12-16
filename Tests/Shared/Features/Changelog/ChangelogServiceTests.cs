namespace ClickIt.Tests.Shared.Features.Changelog
{
    [TestClass]
    public class ChangelogServiceTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void DisposedServiceCannotStartAnotherRequest()
        {
            var service = new global::ClickIt.Features.Changelog.ChangelogService();
            service.Dispose();

            service.Start(null);
            service.TryGetResult(out var release).Should().BeFalse();
            release.Should().BeNull();
            service.Dispose();
        }
    }
}
