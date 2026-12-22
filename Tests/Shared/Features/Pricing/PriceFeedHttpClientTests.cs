namespace ClickIt.Tests.Shared.Features.Pricing;

using global::ClickIt.Features.Pricing.Providers;

[TestClass]
public class PriceFeedHttpClientTests
{
    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(send(request));
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public async Task ReadsApprovedJsonAndRejectsUnapprovedHostsAndRedirects()
    {
        using var client = new PriceFeedHttpClient(new Handler(request => new HttpResponseMessage(HttpStatusCode.OK)
        {
            RequestMessage = request,
            Content = new StringContent("{\"value\":2}")
        }));
        JToken json = await client.GetJsonAsync(new Uri("https://poe.ninja/test"), CancellationToken.None);
        json["value"]!.Value<int>().Should().Be(2);
        await FluentActions.Invoking(() => client.GetJsonAsync(new Uri("https://poe.ninja.example/test"), CancellationToken.None))
            .Should().ThrowAsync<InvalidOperationException>();

        using var redirected = new PriceFeedHttpClient(new Handler(_ => new HttpResponseMessage(HttpStatusCode.Redirect)));
        await FluentActions.Invoking(() => redirected.GetJsonAsync(new Uri("https://poe.ninja/test"), CancellationToken.None))
            .Should().ThrowAsync<HttpRequestException>();
    }

    [TestMethod]
    [TestCategory("EdgeCase")]
    public async Task RetryAfterIsAvailableToTheRefreshScheduler()
    {
        using var client = new PriceFeedHttpClient(new Handler(request =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests) { RequestMessage = request };
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromMinutes(30));
            return response;
        }));
        var action = () => client.GetJsonAsync(new Uri("https://poe.ninja/test"), CancellationToken.None);
        var error = await action.Should().ThrowAsync<PriceFeedRequestException>();
        error.Which.RetryAfter.Should().Be(TimeSpan.FromMinutes(30));
    }

    [TestMethod]
    [TestCategory("EdgeCase")]
    public async Task RejectsOversizedAndTrailingResponses()
    {
        using var oversized = new PriceFeedHttpClient(new Handler(request =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = request, Content = new StringContent("{}") };
            response.Content.Headers.ContentLength = 32 * 1024 * 1024 + 1;
            return response;
        }));
        await FluentActions.Invoking(() => oversized.GetJsonAsync(new Uri("https://api.poe.watch/test"), CancellationToken.None))
            .Should().ThrowAsync<InvalidDataException>();

        using var trailing = new PriceFeedHttpClient(new Handler(request => new HttpResponseMessage(HttpStatusCode.OK)
        {
            RequestMessage = request,
            Content = new StringContent("{} {}")
        }));
        await FluentActions.Invoking(() => trailing.GetJsonAsync(new Uri("https://api.poe2scout.com/test"), CancellationToken.None))
            .Should().ThrowAsync<Exception>();
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    [TestCategory("Regression")]
    public async Task ProjectsCompactRowsWithoutKeepingHistory(bool wrapped)
    {
        const string rows = """
            [{"name":"Example Orb","mean":1.25,"group":"stackable","category":"currency","lowConfidence":false,
              "history":[{"volume":100,"quotes":[1,2,3]}],"type":"orb"}]
            """;
        string body = wrapped ? "{\"time\":123,\"items\":" + rows + ",\"extra\":{}}" : rows;
        using var client = new PriceFeedHttpClient(new Handler(request => new HttpResponseMessage(HttpStatusCode.OK)
        {
            RequestMessage = request,
            Content = new StringContent(body)
        }));
        var uri = new Uri("https://api.poe.watch/compact?league=Test");
        JArray compact = await client.GetWatchCompactAsync(uri, CancellationToken.None);
        JObject row = (JObject)compact.Single();
        row.Properties().Select(property => property.Name).Should().BeEquivalentTo("name", "mean", "group", "category", "lowConfidence", "type");
        row["mean"]!.Value<decimal>().Should().Be(1.25m);
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public async Task CompactRequestsStillEnforceEndpointAndSizeLimits()
    {
        using var client = new PriceFeedHttpClient(new Handler(request =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = request, Content = new StringContent("[]") };
            response.Content.Headers.ContentLength = 128 * 1024 * 1024 + 1;
            return response;
        }));
        await FluentActions.Invoking(() => client.GetWatchCompactAsync(new Uri("https://api.poe.watch/compact"), CancellationToken.None))
            .Should().ThrowAsync<InvalidDataException>();
        Action unapproved = () => client.GetWatchCompactAsync(new Uri("https://api.poe.watch/exchange"), CancellationToken.None);
        unapproved.Should().Throw<InvalidOperationException>();
    }
}
