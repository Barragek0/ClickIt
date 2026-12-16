namespace ClickIt.Tests.Shared.Features.Changelog
{
    [TestClass]
    public class SourceBuildIdentityTests
    {
        [TestMethod]
        [TestCategory("Settings")]
        public void FindsOnlyTheMatchingHostOutputForAnAssemblyLoadedFromMemory()
        {
            string root = Directory.CreateTempSubdirectory("ClickItHostOutput_").FullName;
            try
            {
                string source = Directory.CreateDirectory(Path.Combine(root, "Plugins", "Source", "ClickIt")).FullName;
                string outputDirectory = Directory.CreateDirectory(Path.Combine(root, "Plugins", "Temp", "ClickIt")).FullName;
                string output = Path.Combine(outputDirectory, "ClickIt.dll");
                string product = typeof(global::ClickIt.Features.Changelog.SourceBuildIdentity).Assembly.Location;
                byte[] bytes = File.ReadAllBytes(product);
                var loaded = System.Reflection.Assembly.Load(bytes);
                loaded.Location.Should().BeEmpty();
                File.WriteAllBytes(output, bytes);

                global::ClickIt.Features.Changelog.SourceBuildIdentity.FindHostOutput(loaded, source).Should().Be(output);
                File.Copy(typeof(string).Assembly.Location, output, overwrite: true);
                global::ClickIt.Features.Changelog.SourceBuildIdentity.FindHostOutput(loaded, source).Should().BeNull();
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }

        [TestMethod]
        [TestCategory("Settings")]
        public async Task ResolvesAWorktreeWithWindowsLineEndings()
        {
            string root = Directory.CreateTempSubdirectory("ClickItWorktree_").FullName;
            try
            {
                string repository = Directory.CreateDirectory(Path.Combine(root, "repository")).FullName;
                string worktree = Path.Combine(root, "worktree");
                Git(repository, "init", "-q");
                Git(repository, "config", "user.name", "Test");
                Git(repository, "config", "user.email", "test@example.invalid");
                Git(repository, "config", "core.autocrlf", "true");
                File.WriteAllText(Path.Combine(repository, "Example.cs"), "class Example {}\r\n");
                Git(repository, "add", "Example.cs");
                Git(repository, "commit", "-q", "-m", "initial");
                Git(repository, "worktree", "add", "-q", "-b", "test-worktree", worktree);
                string revision = Git(worktree, "rev-parse", "HEAD").Trim();
                string source = Path.Combine(worktree, "Example.cs");
                File.ReadAllText(source).Should().Contain("\r\n");
                string dll = Path.Combine(root, "ClickIt.dll");
                string manifest = Path.Combine(root, "manifest.json");
                File.WriteAllText(dll, "compiled artifact");
                string sourceHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(source)));
                string dllHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(dll)));
                File.WriteAllText(manifest, JsonConvert.SerializeObject(new
                {
                    InputManifest = new { Files = new[] { new { Type = "Compile", Path = "Example.cs", Hash = sourceHash } } },
                    OutputManifest = new { Files = new[] { new { Path = "ClickIt.dll", Hash = dllHash } } }
                }));

                var resolve = () => global::ClickIt.Features.Changelog.SourceBuildIdentity.ResolveAsync(worktree, manifest, dll, CancellationToken.None);
                (await resolve()).Should().Be(revision);
                File.WriteAllText(source, "class Changed {}\r\n");
                var updatedManifest = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(manifest));
                updatedManifest["InputManifest"]!["Files"]![0]!["Hash"] =
                    Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(source)));
                File.WriteAllText(manifest, updatedManifest.ToString());
                (await resolve()).Should().BeNull();
            }
            finally
            {
                foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                    File.SetAttributes(file, FileAttributes.Normal);
                Directory.Delete(root, recursive: true);
            }
        }

        [TestMethod]
        [TestCategory("Settings")]
        public async Task RejectsStaleBuildsAndChangesToCompiledFiles()
        {
            string root = Directory.CreateTempSubdirectory("ClickItSourceIdentity_").FullName;
            try
            {
                Git(root, "init", "-q");
                Git(root, "config", "user.name", "Test");
                Git(root, "config", "user.email", "test@example.invalid");
                string source = Path.Combine(root, "Example.cs");
                string dll = Path.Combine(root, "ClickIt.dll");
                string manifest = Path.Combine(root, "manifest.json");
                File.WriteAllText(source, "class Example {}");
                File.WriteAllText(dll, "compiled artifact");
                Git(root, "add", "Example.cs");
                Git(root, "commit", "-q", "-m", "initial");
                string revision = Git(root, "rev-parse", "HEAD").Trim();
                string sourceHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(source)));
                string dllHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(dll)));
                File.WriteAllText(manifest, JsonConvert.SerializeObject(new
                {
                    InputManifest = new { Files = new[] { new { Type = "Compile", Path = "Example.cs", Hash = sourceHash } } },
                    OutputManifest = new { Files = new[] { new { Path = "ClickIt.dll", Hash = dllHash } } }
                }));

                var resolve = () => global::ClickIt.Features.Changelog.SourceBuildIdentity.ResolveAsync(root, manifest, dll, CancellationToken.None);
                (await resolve()).Should().Be(revision);
                File.WriteAllText(source, "class Changed {}");
                (await resolve()).Should().BeNull();
                File.WriteAllText(source, "class Example {}");
                File.WriteAllText(dll, "different artifact");
                (await resolve()).Should().BeNull();
            }
            finally
            {
                foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                    File.SetAttributes(file, FileAttributes.Normal);
                Directory.Delete(root, recursive: true);
            }
        }

        private static string Git(string root, params string[] arguments)
        {
            var start = new System.Diagnostics.ProcessStartInfo("git")
            {
                WorkingDirectory = root,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            foreach (string argument in arguments) start.ArgumentList.Add(argument);
            using var process = System.Diagnostics.Process.Start(start)!;
            string output = process.StandardOutput.ReadToEnd();
            string error = process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0) throw new InvalidOperationException(error);
            return output;
        }
    }
}
