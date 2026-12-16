namespace ClickIt.Features.Changelog
{
    internal static class SourceBuildIdentity
    {
        internal static string? FindHostOutput(Assembly assembly, string sourceDirectory)
        {
            if (!string.IsNullOrEmpty(assembly.Location))
                return assembly.Location;

            // ExileAPI can load plugins from memory, leaving Assembly.Location empty.
            // Its source compiler writes the output beside its compilation manifest.
            try
            {
                string source = Path.GetFullPath(sourceDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                DirectoryInfo? sourceParent = Directory.GetParent(source);
                DirectoryInfo? plugins = sourceParent?.Parent;
                if (plugins == null || !string.Equals(sourceParent!.Name, "Source", StringComparison.OrdinalIgnoreCase))
                    return null;
                string output = Path.Combine(plugins.FullName, "Temp", Path.GetFileName(source), "ClickIt.dll");
                using var stream = File.OpenRead(output);
                using var pe = new System.Reflection.PortableExecutable.PEReader(stream);
                var metadata = System.Reflection.Metadata.PEReaderExtensions.GetMetadataReader(pe);
                Guid moduleId = metadata.GetGuid(metadata.GetModuleDefinition().Mvid);
                return moduleId == assembly.ManifestModule.ModuleVersionId ? output : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or BadImageFormatException or ArgumentException)
            {
                return null;
            }
        }

        internal static async Task<string?> ResolveAsync(string sourceDirectory, string manifestPath, string assemblyPath, CancellationToken cancellationToken)
        {
            // The host manifest links the loaded DLL to the source files it compiled.
            // Git then proves those files were unchanged from the current commit.
            try
            {
                string root = Path.GetFullPath(sourceDirectory);
                var manifest = Newtonsoft.Json.Linq.JObject.Parse(await File.ReadAllTextAsync(manifestPath, cancellationToken));
                var outputs = manifest["OutputManifest"]?["Files"] as Newtonsoft.Json.Linq.JArray;
                var inputs = manifest["InputManifest"]?["Files"] as Newtonsoft.Json.Linq.JArray;
                if (outputs == null || inputs == null || inputs.Count == 0)
                    return null;

                string? outputHash = outputs.FirstOrDefault(item =>
                    string.Equals(item.Value<string>("Path"), "ClickIt.dll", StringComparison.OrdinalIgnoreCase))?.Value<string>("Hash");
                if (!await MatchesHashAsync(assemblyPath, outputHash, cancellationToken))
                    return null;

                var compilePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in inputs)
                {
                    if (!string.Equals(item.Value<string>("Type"), "Compile", StringComparison.Ordinal))
                        continue;
                    string? relative = item.Value<string>("Path");
                    if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative))
                        return null;
                    string full = Path.GetFullPath(Path.Combine(root, relative));
                    if (!full.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                        || !await MatchesHashAsync(full, item.Value<string>("Hash"), cancellationToken))
                        return null;
                    compilePaths.Add(relative.Replace('\\', '/'));
                }
                if (compilePaths.Count == 0)
                    return null;

                Assembly? updaterAssembly = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(static assembly => assembly.GetName().Name == "PluginUpdater");
                if (updaterAssembly != null)
                {
                    string? updaterCommit = CheckUsingUpdater(updaterAssembly, root, compilePaths, cancellationToken);
                    if (updaterCommit != null)
                        return updaterCommit;
                }

                string? commit = await GitAsync(root, ["rev-parse", "HEAD"], cancellationToken);
                if (!ReleaseIdentity.IsCommitId(commit))
                    return null;
                string? tracked = await GitAsync(root, ["ls-files", "-z", "--", "*.cs"], cancellationToken);
                string? changed = await GitAsync(root, ["diff", "--name-only", "-z", "HEAD", "--", "*.cs"], cancellationToken);
                if (tracked == null || changed == null)
                    return null;
                var trackedFiles = new HashSet<string>(tracked.Split('\0', StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
                if (!compilePaths.IsSubsetOf(trackedFiles) || changed.Split('\0', StringSplitOptions.RemoveEmptyEntries).Any(compilePaths.Contains))
                    return null;

                // Reject changes that occurred during verification.
                return string.Equals(commit, await GitAsync(root, ["rev-parse", "HEAD"], cancellationToken), StringComparison.OrdinalIgnoreCase)
                    ? commit : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Newtonsoft.Json.JsonException or System.ComponentModel.Win32Exception)
            {
                return null;
            }
        }

        private static string? CheckUsingUpdater(Assembly updaterAssembly, string root, HashSet<string> compilePaths, CancellationToken cancellationToken)
        {
            object? repository = null;
            object? changes = null;
            try
            {
                Type? gitNative = updaterAssembly.GetType("PluginUpdater.GitNative");
                MethodInfo? open = gitNative?.GetMethod("CreateWithWorkspaceHandling", BindingFlags.Static | BindingFlags.Public);
                repository = open?.Invoke(null, [root]);
                if (repository == null)
                    return null;
                Type repositoryType = repository.GetType();
                object? head = repositoryType.GetProperty("Head")?.GetValue(repository);
                object? tip = head?.GetType().GetProperty("Tip")?.GetValue(head);
                string? commit = tip?.GetType().GetProperty("Sha")?.GetValue(tip) as string;
                object? tree = tip?.GetType().GetProperty("Tree")?.GetValue(tip);
                object? diff = repositoryType.GetProperty("Diff")?.GetValue(repository);
                if (!ReleaseIdentity.IsCommitId(commit) || tree == null || diff == null)
                    return null;

                PropertyInfo? item = tree.GetType().GetProperty("Item", [typeof(string)]);
                if (item == null)
                    return null;
                foreach (string path in compilePaths)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (item.GetValue(tree, [path]) == null)
                        return null;
                }

                Assembly gitAssembly = repositoryType.Assembly;
                Type? targetsType = gitAssembly.GetType("LibGit2Sharp.DiffTargets");
                Type? changesType = gitAssembly.GetType("LibGit2Sharp.TreeChanges");
                if (targetsType == null || changesType == null)
                    return null;
                MethodInfo? compare = diff.GetType().GetMethods()
                    .FirstOrDefault(method => method.Name == "Compare" && method.IsGenericMethodDefinition
                        && method.GetParameters() is var parameters && parameters.Length == 2
                        && parameters[0].ParameterType.IsInstanceOfType(tree)
                        && parameters[1].ParameterType == targetsType);
                changes = compare?.MakeGenericMethod(changesType).Invoke(diff, [tree, Enum.ToObject(targetsType, 3)]);
                if (changes is not IEnumerable entries)
                    return null;
                foreach (object entry in entries)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    string? path = entry.GetType().GetProperty("Path")?.GetValue(entry) as string;
                    string? oldPath = entry.GetType().GetProperty("OldPath")?.GetValue(entry) as string;
                    if ((path != null && compilePaths.Contains(path)) || (oldPath != null && compilePaths.Contains(oldPath)))
                        return null;
                }
                object? currentHead = repositoryType.GetProperty("Head")?.GetValue(repository);
                object? currentTip = currentHead?.GetType().GetProperty("Tip")?.GetValue(currentHead);
                string? currentCommit = currentTip?.GetType().GetProperty("Sha")?.GetValue(currentTip) as string;
                return string.Equals(commit, currentCommit, StringComparison.OrdinalIgnoreCase) ? commit : null;
            }
            catch (Exception ex) when (ex is TargetInvocationException or InvalidOperationException or ArgumentException
                or MemberAccessException or TypeLoadException or ReflectionTypeLoadException or AmbiguousMatchException
                or NotSupportedException or IOException)
            {
                return null;
            }
            finally
            {
                (changes as IDisposable)?.Dispose();
                (repository as IDisposable)?.Dispose();
            }
        }

        private static async Task<bool> MatchesHashAsync(string path, string? expected, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(expected))
                return false;
            await using FileStream file = File.OpenRead(path);
            byte[] hash = await SHA256.HashDataAsync(file, cancellationToken);
            return string.Equals(Convert.ToHexString(hash), expected, StringComparison.OrdinalIgnoreCase);
        }

        private static async Task<string?> GitAsync(string directory, string[] arguments, CancellationToken cancellationToken)
        {
            var start = new ProcessStartInfo("git")
            {
                WorkingDirectory = directory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            foreach (string argument in arguments)
                start.ArgumentList.Add(argument);
            using Process? process = Process.Start(start);
            if (process == null)
                return null;
            Task<string> output = process.StandardOutput.ReadToEndAsync(cancellationToken);
            Task<string> errors = process.StandardError.ReadToEndAsync(cancellationToken);
            try
            {
                await process.WaitForExitAsync(cancellationToken);
                await errors;
                string value = await output;
                return process.ExitCode == 0 ? value.TrimEnd('\r', '\n') : null;
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
                throw;
            }
        }
    }
}
