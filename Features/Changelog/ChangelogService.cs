namespace ClickIt.Features.Changelog
{
    internal sealed class ChangelogService : IDisposable
    {
        private readonly CancellationTokenSource _shutdown = new();
        private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };
        private Task<PublishedRelease?>? _request;
        private bool _disposed;

        internal void Start(string? sourceDirectory)
        {
            if (_disposed || _request != null)
                return;
            string? tag = ReleaseIdentity.GetMetadata("ClickItReleaseTag");
            string? revision = ReleaseIdentity.GetMetadata("ClickItSourceRevision");
            CancellationToken token = _shutdown.Token;
            _request = Task.Run(async () =>
            {
                if (string.IsNullOrWhiteSpace(tag) && !ReleaseIdentity.IsCommitId(revision)
                    && !string.IsNullOrWhiteSpace(sourceDirectory))
                {
                    string? assemblyPath = SourceBuildIdentity.FindHostOutput(typeof(ReleaseIdentity).Assembly, sourceDirectory);
                    string? assemblyDirectory = assemblyPath == null ? null : Path.GetDirectoryName(assemblyPath);
                    if (!string.IsNullOrEmpty(assemblyDirectory))
                    {
                        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                        timeout.CancelAfter(TimeSpan.FromSeconds(20));
                        revision = await SourceBuildIdentity.ResolveAsync(sourceDirectory,
                            Path.Combine(assemblyDirectory, "__compilationManifest.json"), assemblyPath, timeout.Token);
                    }
                }
                using var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                requestTimeout.CancelAfter(TimeSpan.FromSeconds(30));
                return await new ReleaseResolver(_http).ResolveAsync(tag, revision, requestTimeout.Token);
            }, token);
        }

        internal bool TryGetResult(out PublishedRelease? release)
        {
            release = null;
            if (_request == null || !_request.IsCompleted)
                return false;
            if (_request.IsCompletedSuccessfully)
                release = _request.Result;
            else if (_request.IsFaulted)
                _ = _request.Exception;
            return true;
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            _shutdown.Cancel();
            _http.Dispose();
            _shutdown.Dispose();
        }
    }
}
