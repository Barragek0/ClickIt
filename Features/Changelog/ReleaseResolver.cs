namespace ClickIt.Features.Changelog
{
    internal sealed record PublishedRelease(string Tag, string Body, DateTimeOffset PublishedAt);

    internal sealed class ReleaseResolver
    {
        private const string ApiRoot = "https://api.github.com/repos/Barragek0/ClickIt/";
        private const int MaxListResponseLength = 16_777_216;
        private readonly HttpClient _http;

        internal ReleaseResolver(HttpClient http) => _http = http;

        internal async Task<PublishedRelease?> ResolveAsync(string? releaseTag, string? sourceRevision, CancellationToken cancellationToken)
        {
            if (!string.IsNullOrWhiteSpace(releaseTag))
            {
                PublishedRelease? release = ParseRelease(await GetJsonAsync("releases/tags/" + Uri.EscapeDataString(releaseTag), cancellationToken));
                return release != null && string.Equals(release.Tag, releaseTag, StringComparison.Ordinal) ? release : null;
            }

            if (!ReleaseIdentity.IsCommitId(sourceRevision))
                return null;

            var releasesFound = new List<PublishedRelease>();
            for (int page = 1; ; page++)
            {
                Newtonsoft.Json.Linq.JToken response = await GetJsonAsync($"releases?per_page=100&page={page}", cancellationToken, MaxListResponseLength);
                if (response is not Newtonsoft.Json.Linq.JArray array)
                    throw new InvalidDataException("GitHub returned an invalid release list.");
                releasesFound.AddRange(array.Select(ParseRelease).Where(static release => release != null).Cast<PublishedRelease>());
                if (array.Count < 100)
                    break;
            }

            // GitHub orders releases by creation time, so explicitly use publication time.
            PublishedRelease[] releases = releasesFound.OrderByDescending(static release => release.PublishedAt).ToArray();
            foreach (PublishedRelease release in releases)
            {
                cancellationToken.ThrowIfCancellationRequested();
                // GitHub includes changed files only on the first comparison page.
                // Page two still supplies the ancestry status, including for identical commits.
                string compare = "compare/" + Uri.EscapeDataString(release.Tag) + "..." + sourceRevision + "?per_page=1&page=2";
                Newtonsoft.Json.Linq.JToken result;
                try
                {
                    result = await GetJsonAsync(compare, cancellationToken, MaxListResponseLength);
                }
                catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    // A published release can outlive its Git tag. It cannot match this build.
                    continue;
                }
                string? status = result.Value<string>("status");
                if (status is "ahead" or "identical")
                    return release;
            }
            return null;
        }

        private async Task<Newtonsoft.Json.Linq.JToken> GetJsonAsync(string relativePath, CancellationToken cancellationToken, int maxLength = 1_048_576)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, ApiRoot + relativePath);
            request.Headers.UserAgent.ParseAdd("ClickIt-Changelog");
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            using HttpResponseMessage response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > maxLength)
                throw new InvalidDataException("GitHub response is too large.");
            await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            char[] buffer = new char[4096];
            var result = new StringBuilder();
            int count;
            while ((count = await reader.ReadAsync(buffer.AsMemory(), cancellationToken)) != 0)
            {
                if (result.Length + count > maxLength)
                    throw new InvalidDataException("GitHub response is too large.");
                result.Append(buffer, 0, count);
            }
            using var jsonReader = new JsonTextReader(new StringReader(result.ToString()))
            {
                DateParseHandling = DateParseHandling.None
            };
            return Newtonsoft.Json.Linq.JToken.ReadFrom(jsonReader);
        }

        private static PublishedRelease? ParseRelease(Newtonsoft.Json.Linq.JToken json)
        {
            if (json.Value<bool>("draft"))
                return null;
            string? tag = json.Value<string>("tag_name");
            string? body = json.Value<string>("body");
            string? publishedText = json.Value<string>("published_at");
            return !string.IsNullOrWhiteSpace(tag) && body != null
                && DateTimeOffset.TryParse(publishedText, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset published)
                ? new PublishedRelease(tag, body, published)
                : null;
        }
    }
}
