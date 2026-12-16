namespace ClickIt.Tests.Shared.Features.Changelog
{
    [TestClass]
    public class ChangelogMarkdownTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void FullChangelogBareUrlIsClickableWithoutIncludingTrailingPunctuation()
        {
            const string url = "https://github.com/Barragek0/ClickIt/compare/v3.30.9...v4.0.0";
            var lines = global::ClickIt.Features.Changelog.ChangelogMarkdown.Parse($"**Full Changelog**: {url}.\nSee `{url}`");

            lines[0].Spans.Should().ContainSingle(span =>
                span.Kind == global::ClickIt.Features.Changelog.ChangelogSpanKind.Link && span.Text == url && span.Url == url);
            lines[0].Text.Should().Be($"Full Changelog: {url}.");
            lines[1].Spans.Should().NotContain(span => span.Kind == global::ClickIt.Features.Changelog.ChangelogSpanKind.Link);
        }

        [TestMethod]
        [TestCategory("Boundary")]
        public void LeavesMalformedOrUnsupportedLinksAsReadableText()
        {
            var lines = global::ClickIt.Features.Changelog.ChangelogMarkdown.Parse(
                "- [incomplete](https://example.com\n- [unsafe](javascript:alert)\n- **unfinished");

            lines[0].Text.Should().Be("[incomplete](https://example.com");
            lines[1].Text.Should().Be("[unsafe](javascript:alert)");
            lines[2].Text.Should().Be("**unfinished");
            lines.SelectMany(line => line.Spans).Should().NotContain(span =>
                span.Kind == global::ClickIt.Features.Changelog.ChangelogSpanKind.Link);
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void FormatsReleaseHeadingsBulletsCodeAndLinks()
        {
            var lines = global::ClickIt.Features.Changelog.ChangelogMarkdown.Parse(
                "## Changes\n- Fixed `items` and **more**\n  - See [details](https://example.com)\n\nText");
            lines[0].Text.Should().Be("Changes");
            lines[0].HeadingLevel.Should().Be(2);
            lines[1].Text.Should().Be("Fixed items and more");
            lines[1].Spans.Should().Contain(span => span.Text == "items" && span.Kind == global::ClickIt.Features.Changelog.ChangelogSpanKind.Code);
            lines[1].Spans.Should().Contain(span => span.Text == "more" && span.Kind == global::ClickIt.Features.Changelog.ChangelogSpanKind.Strong);
            lines[2].Text.Should().Be("See details");
            lines[2].Spans.Should().Contain(span => span.Text == "details" && span.Url == "https://example.com");
            lines[2].Indent.Should().Be(1);
            lines[3].Kind.Should().Be(global::ClickIt.Features.Changelog.ChangelogLineKind.Blank);
        }
    }
}
