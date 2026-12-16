namespace ClickIt.Tests.Shared.Features.Changelog
{
    [TestClass]
    public class ReleaseResolverTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void ReleaseBuildEmbedsTheRequestedTag()
        {
            string? expected = Environment.GetEnvironmentVariable("CLICKIT_RELEASE_TAG");
            if (string.IsNullOrWhiteSpace(expected))
                return;

            var tags = typeof(global::ClickIt.Features.Changelog.ReleaseIdentity).Assembly
                .GetCustomAttributes<System.Reflection.AssemblyMetadataAttribute>()
                .Where(attribute => attribute.Key == "ClickItReleaseTag")
                .Select(attribute => attribute.Value)
                .ToArray();
            tags.Should().ContainSingle().Which.Should().Be(expected);
        }

        [TestMethod]
        [TestCategory("Settings")]
        public async Task PublishedPrereleasesAreEligibleButDraftsAreNot()
        {
            var requests = new List<string>();
            using var client = new HttpClient(new StubHandler(request =>
            {
                string path = request.RequestUri!.PathAndQuery;
                requests.Add(path);
                if (path.Contains("/releases?", StringComparison.Ordinal))
                    return """[{"tag_name":"draft","body":"Draft","draft":true,"published_at":"2026-01-03T00:00:00Z"},{"tag_name":"beta","body":"Beta","prerelease":true,"published_at":"2026-01-02T00:00:00Z"},{"tag_name":"stable","body":"Stable","published_at":"2026-01-01T00:00:00Z"}]""";
                if (path.Contains("/releases/tags/beta", StringComparison.Ordinal))
                    return """{"tag_name":"beta","body":"Beta","prerelease":true,"published_at":"2026-01-02T00:00:00Z"}""";
                if (path.Contains("/releases/tags/draft", StringComparison.Ordinal))
                    return """{"tag_name":"draft","body":"Draft","draft":true,"published_at":"2026-01-03T00:00:00Z"}""";
                return """{"status":"ahead"}""";
            }));
            var resolver = new global::ClickIt.Features.Changelog.ReleaseResolver(client);

            (await resolver.ResolveAsync("beta", null, CancellationToken.None))!.Tag.Should().Be("beta");
            (await resolver.ResolveAsync("draft", null, CancellationToken.None)).Should().BeNull();
            (await resolver.ResolveAsync(null, new string('a', 40), CancellationToken.None))!.Tag.Should().Be("beta");
            requests.Should().NotContain(path => path.Contains("/compare/draft...", StringComparison.Ordinal));
        }

        [TestMethod]
        [TestCategory("Settings")]
        public async Task SelectsNewestPublishedReleaseIncludedInTheBuiltCommit()
        {
            var requests = new List<string>();
            using var client = new HttpClient(new StubHandler(request =>
            {
                string path = request.RequestUri!.PathAndQuery;
                requests.Add(path);
                if (path.Contains("/releases?", StringComparison.Ordinal))
                    return """[{"tag_name":"v2","body":"Second","published_at":"2026-01-02T00:00:00Z"},{"tag_name":"v1","body":"First","published_at":"2026-01-01T00:00:00Z"}]""";
                return path.Contains("/v2...", StringComparison.Ordinal) ? """{"status":"behind"}""" : """{"status":"ahead"}""";
            }));
            var resolver = new global::ClickIt.Features.Changelog.ReleaseResolver(client);

            var release = await resolver.ResolveAsync(null, new string('a', 40), CancellationToken.None);
            release!.Tag.Should().Be("v1");
            requests.Should().HaveCount(3);
            requests.Skip(1).Should().OnlyContain(path => path.EndsWith("?per_page=1&page=2", StringComparison.Ordinal));
        }

        [TestMethod]
        [TestCategory("EdgeCase")]
        public async Task DeletedReleaseTagDoesNotHideAnOlderMatchingRelease()
        {
            using var client = new HttpClient(new DeletedTagHandler());
            var resolver = new global::ClickIt.Features.Changelog.ReleaseResolver(client);

            var release = await resolver.ResolveAsync(null, new string('a', 40), CancellationToken.None);
            release!.Tag.Should().Be("v1");
        }

        [TestMethod]
        [TestCategory("Settings")]
        public async Task AcceptsLargeReleaseListResponses()
        {
            using var client = new HttpClient(new StubHandler(request =>
                request.RequestUri!.AbsolutePath.Contains("/releases", StringComparison.Ordinal)
                    ? "[{\"tag_name\":\"v1\",\"body\":\"Notes\",\"published_at\":\"2026-01-01T00:00:00Z\",\"other\":\"" + new string('x', 1_100_000) + "\"}]"
                    : """{"status":"ahead"}"""));
            var resolver = new global::ClickIt.Features.Changelog.ReleaseResolver(client);

            var release = await resolver.ResolveAsync(null, new string('a', 40), CancellationToken.None);
            release!.Tag.Should().Be("v1");
        }

        [TestMethod]
        [TestCategory("Settings")]
        public async Task AcceptsLargeGitHubComparisonResponses()
        {
            using var client = new HttpClient(new StubHandler(request =>
                request.RequestUri!.AbsolutePath.Contains("/releases", StringComparison.Ordinal)
                    ? """[{"tag_name":"v1","body":"Notes","published_at":"2026-01-01T00:00:00Z"}]"""
                    : "{\"status\":\"ahead\",\"patch\":\"" + new string('x', 1_100_000) + "\"}"));
            var resolver = new global::ClickIt.Features.Changelog.ReleaseResolver(client);

            var release = await resolver.ResolveAsync(null, new string('a', 40), CancellationToken.None);
            release!.Tag.Should().Be("v1");
        }

        [TestMethod]
        [TestCategory("Settings")]
        public async Task FindsAReleaseBeyondTheFirstPage()
        {
            using var client = new HttpClient(new StubHandler(request =>
            {
                string path = request.RequestUri!.PathAndQuery;
                if (path.Contains("/releases?", StringComparison.Ordinal) && path.Contains("&page=1", StringComparison.Ordinal))
                    return "[" + string.Join(",", Enumerable.Repeat("{\"draft\":true}", 100)) + "]";
                if (path.Contains("/releases?", StringComparison.Ordinal) && path.Contains("&page=2", StringComparison.Ordinal))
                    return """[{"tag_name":"v1","body":"Notes","published_at":"2026-01-01T00:00:00Z"}]""";
                return """{"status":"identical"}""";
            }));
            var resolver = new global::ClickIt.Features.Changelog.ReleaseResolver(client);

            var release = await resolver.ResolveAsync(null, new string('a', 40), CancellationToken.None);
            release!.Tag.Should().Be("v1");
        }

        [TestMethod]
        [TestCategory("Settings")]
        public async Task EmbeddedTagUsesExactReleaseAndInvalidCommitMakesNoRequest()
        {
            int requests = 0;
            using var client = new HttpClient(new StubHandler(_ =>
            {
                requests++;
                return """{"tag_name":"v1","body":"Notes","published_at":"2026-01-01T00:00:00Z"}""";
            }));
            var resolver = new global::ClickIt.Features.Changelog.ReleaseResolver(client);
            (await resolver.ResolveAsync(null, "abc", CancellationToken.None)).Should().BeNull();
            (await resolver.ResolveAsync("v1", null, CancellationToken.None))!.Tag.Should().Be("v1");
            requests.Should().Be(1);
        }

        [TestMethod]
        [TestCategory("Settings")]
        public async Task RejectsAResponseForADifferentReleaseTag()
        {
            using var client = new HttpClient(new StubHandler(_ =>
                """{"tag_name":"v2","body":"Other release","published_at":"2026-01-01T00:00:00Z"}"""));
            var resolver = new global::ClickIt.Features.Changelog.ReleaseResolver(client);
            (await resolver.ResolveAsync("v1", null, CancellationToken.None)).Should().BeNull();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public async Task ARequestCanSucceedAfterAnEarlierNetworkFailure()
        {
            var handler = new RetryHandler();
            using var client = new HttpClient(handler);
            var resolver = new global::ClickIt.Features.Changelog.ReleaseResolver(client);

            Func<Task> first = async () => await resolver.ResolveAsync("v1", null, CancellationToken.None);
            await first.Should().ThrowAsync<HttpRequestException>();
            var release = await resolver.ResolveAsync("v1", null, CancellationToken.None);
            release!.Tag.Should().Be("v1");
            handler.RequestCount.Should().Be(2);
        }

        [TestMethod]
        [TestCategory("Settings")]
        public async Task NetworkFailureAndCancellationDoNotProduceARelease()
        {
            using var client = new HttpClient(new FailureHandler());
            var resolver = new global::ClickIt.Features.Changelog.ReleaseResolver(client);
            Func<Task> failed = async () => await resolver.ResolveAsync("v1", null, CancellationToken.None);
            await failed.Should().ThrowAsync<HttpRequestException>();

            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            Func<Task> cancelled = async () => await resolver.ResolveAsync(null, new string('a', 40), cancellation.Token);
            await cancelled.Should().ThrowAsync<OperationCanceledException>();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void OnlyUnseenNewerPublishedReleasesAreShown()
        {
            var when = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero);
            var release = new global::ClickIt.Features.Changelog.PublishedRelease("v2", "notes", when);
            global::ClickIt.Features.Changelog.ReleaseIdentity.ShouldShow(release, null, null).Should().BeTrue();
            global::ClickIt.Features.Changelog.ReleaseIdentity.ShouldShow(release, "v2", when.AddDays(-1)).Should().BeFalse();
            global::ClickIt.Features.Changelog.ReleaseIdentity.ShouldShow(release, "v3", when.AddDays(1)).Should().BeFalse();
            global::ClickIt.Features.Changelog.ReleaseIdentity.ShouldShow(release, "v1", when.AddDays(-1)).Should().BeTrue();
        }

        private sealed class StubHandler(Func<HttpRequestMessage, string> response) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
                => Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
                {
                    Content = new StringContent(response(request))
                });
        }

        private sealed class FailureHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable));
            }
        }

        private sealed class DeletedTagHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                string path = request.RequestUri!.PathAndQuery;
                if (path.Contains("/v2...", StringComparison.Ordinal))
                    return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.NotFound));
                string body = path.Contains("/releases?", StringComparison.Ordinal)
                    ? """[{"tag_name":"v2","body":"Deleted tag","published_at":"2026-01-02T00:00:00Z"},{"tag_name":"v1","body":"Notes","published_at":"2026-01-01T00:00:00Z"}]"""
                    : """{"status":"ahead"}""";
                return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(body) });
            }
        }

        private sealed class RetryHandler : HttpMessageHandler
        {
            internal int RequestCount { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                return Task.FromResult(RequestCount == 1
                    ? new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable)
                    : new HttpResponseMessage(System.Net.HttpStatusCode.OK)
                    {
                        Content = new StringContent("""{"tag_name":"v1","body":"Notes","published_at":"2026-01-01T00:00:00Z"}""")
                    });
            }
        }
    }
}
