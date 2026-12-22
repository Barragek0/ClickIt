namespace ClickIt.Features.Pricing.Providers;

internal sealed class PriceFeedRequestException(HttpStatusCode statusCode, TimeSpan? retryAfter)
    : HttpRequestException($"Pricing request returned HTTP {(int)statusCode}.", null, statusCode)
{
    public TimeSpan? RetryAfter { get; } = retryAfter;
}

internal sealed class PriceFeedHttpClient : IDisposable
{
    private const int MaximumResponseBytes = 32 * 1024 * 1024;
    private readonly HttpClient _client;

    public PriceFeedHttpClient(HttpMessageHandler? handler = null)
    {
        handler ??= new HttpClientHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli
        };
        _client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        _client.DefaultRequestHeaders.UserAgent.ParseAdd("ClickIt-Pricing/1.0 (+https://github.com/Barragek0/ClickIt)");
    }

    public Task<JToken> GetJsonAsync(Uri uri, CancellationToken cancellationToken)
        => ReadJsonAsync(uri, MaximumResponseBytes, static async (reader, token) =>
            await JToken.ReadFromAsync(reader, token).ConfigureAwait(false), cancellationToken);

    public Task<JArray> GetWatchCompactAsync(Uri uri, CancellationToken cancellationToken)
    {
        if (!IsAllowed(uri) || !uri.Host.Equals("api.poe.watch", StringComparison.OrdinalIgnoreCase) || uri.AbsolutePath != "/compact")
            throw new InvalidOperationException("Unsupported poe.watch compact endpoint.");
        return ReadJsonAsync(uri, 128 * 1024 * 1024, PoeWatchPriceProvider.ReadCompactRowsAsync, cancellationToken);
    }

    private async Task<T> ReadJsonAsync<T>(Uri uri, int maximumBytes, Func<JsonTextReader, CancellationToken, Task<T>> read,
        CancellationToken cancellationToken)
    {
        if (!IsAllowed(uri))
            throw new InvalidOperationException("Unsupported pricing endpoint.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        using HttpResponseMessage response = await _client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            TimeSpan? retryAfter = response.Headers.RetryAfter?.Delta;
            if (!retryAfter.HasValue && response.Headers.RetryAfter?.Date is DateTimeOffset date)
                retryAfter = date - DateTimeOffset.UtcNow;
            if (retryAfter <= TimeSpan.Zero)
                retryAfter = null;
            throw new PriceFeedRequestException(response.StatusCode, retryAfter);
        }
        if (response.RequestMessage?.RequestUri is not Uri finalUri || !IsAllowed(finalUri))
            throw new InvalidOperationException("Pricing response came from an unsupported endpoint.");
        if (response.Content.Headers.ContentLength > maximumBytes)
            throw new InvalidDataException("Pricing response exceeds the size limit.");

        await using Stream input = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
        using var bounded = new BoundedResponseStream(input, maximumBytes);
        using var text = new StreamReader(bounded, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        using var json = new JsonTextReader(text) { MaxDepth = 32, DateParseHandling = DateParseHandling.None };
        T result = await read(json, timeout.Token).ConfigureAwait(false);
        if (await json.ReadAsync(timeout.Token).ConfigureAwait(false))
            throw new InvalidDataException("Pricing response contains trailing JSON.");
        return result;
    }

    private sealed class BoundedResponseStream(Stream input, int maximumBytes) : Stream
    {
        private long _bytesRead;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => _bytesRead; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count) => Count(input.Read(buffer, offset, count));

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => Count(await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false));

        private int Count(int count)
        {
            _bytesRead += count;
            if (_bytesRead > maximumBytes)
                throw new InvalidDataException("Pricing response exceeds the size limit.");
            return count;
        }
    }

    private static bool IsAllowed(Uri uri)
        => uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort
            && string.IsNullOrEmpty(uri.UserInfo)
            && (uri.Host.Equals("poe.ninja", StringComparison.OrdinalIgnoreCase)
                || uri.Host.Equals("api.poe.watch", StringComparison.OrdinalIgnoreCase)
                || uri.Host.Equals("api.poe2scout.com", StringComparison.OrdinalIgnoreCase));

    public void Dispose() => _client.Dispose();
}
