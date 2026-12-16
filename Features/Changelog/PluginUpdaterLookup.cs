namespace ClickIt.Features.Changelog
{
    internal enum UpdaterAvailability { Waiting, Unavailable, Managed }

    internal readonly record struct ManagedCheckout(string Path, string Commit);

    internal static class PluginUpdaterLookup
    {
        internal static UpdaterAvailability Find(PluginManager? manager, out ManagedCheckout checkout)
        {
            checkout = default;
            if (manager == null)
                return UpdaterAvailability.Waiting;

            try
            {
                // Do not persist a disabled default while the host is still discovering plugins.
                if (!manager.AllPluginsLoaded)
                    return UpdaterAvailability.Waiting;
                var wrapper = manager.Plugins.FirstOrDefault(static entry =>
                    entry.Plugin?.GetType().FullName == "PluginUpdater.PluginUpdater");
                if (wrapper == null || !wrapper.IsEnable)
                    return UpdaterAvailability.Unavailable;

                object plugin = wrapper.Plugin!;
                Type type = plugin.GetType();
                var startup = type.GetField("_startupTask", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(plugin) as Task;
                if (startup == null || !startup.IsCompleted)
                    return UpdaterAvailability.Waiting;
                if (!startup.IsCompletedSuccessfully)
                    return UpdaterAvailability.Waiting;

                object? settings = type.GetProperty("Settings")?.GetValue(plugin);
                object? panel = settings?.GetType().GetProperty("PluginConfig")?.GetValue(settings);
                object? updater = panel?.GetType().GetField("_updater", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(panel);
                if (updater?.GetType().GetMethod("GetPluginInfo")?.Invoke(updater, null) is not IEnumerable entries)
                    return UpdaterAvailability.Waiting;

                foreach (object entry in entries)
                {
                    Type entryType = entry.GetType();
                    string? name = entryType.GetProperty("Name")?.GetValue(entry) as string;
                    if (!string.Equals(name, "ClickIt", StringComparison.OrdinalIgnoreCase))
                        continue;
                    string? path = entryType.GetProperty("Path")?.GetValue(entry) as string;
                    string? commit = entryType.GetProperty("CurrentCommit")?.GetValue(entry) as string;
                    if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(commit))
                        return UpdaterAvailability.Waiting;
                    checkout = new ManagedCheckout(path, commit);
                    return UpdaterAvailability.Managed;
                }
                // PluginUpdater clears its list while refreshing it. An empty snapshot
                // during a refresh must not permanently disable the default.
                var updateTask = updater.GetType().GetField("_updateTask", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(updater) as Task;
                if (updateTask != null && !updateTask.IsCompletedSuccessfully)
                    return UpdaterAvailability.Waiting;
                return UpdaterAvailability.Unavailable;
            }
            catch
            {
                return UpdaterAvailability.Waiting;
            }
        }
    }
}
