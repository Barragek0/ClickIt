namespace ClickIt.Core.Runtime;

internal enum GameStateDumpTarget
{
    Cache,
    GameController,
    TheGame,
    Player,
    IngameState,
    PluginWrappers,
    UiHover,
    UiHoverTooltipTitle,
    UiHoverTooltip,
    UiHoverGlobalTooltip,
    UiHoverGlobalTooltipText,
    UiHoverImageDetails,
    DelveWindow,
    UltimatumWindow,
    UltimatumGroundChoices,
    EssenceGroundLabel,
    RitualWindow,
    RitualRerollButton,
    RitualServerState,
    RitualAltars,
}

internal readonly record struct GameStateDumpSnapshot(
    bool InProgress,
    int ProgressPercent,
    string StatusText,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Steps);

// Background game-state dumper, reachable from the debug settings panel: pick one area (or Dump all) and each area's structure-first report is streamed into a dump file next to the plugin, so the report is never held in memory in full and the clipboard's size limit cannot silently truncate it. Progress, recent steps, and errors are published for the settings panel.
internal sealed class GameStateDumpCoordinator(DebugClipboardServiceDependencies dependencies)
{
    private const int MaxSteps = 64;
    private const long StallMs = 15000;
    private const long DumpTimeLimitMs = 600000;
    private static readonly GameStateDumpTarget[] AllDumpTargets =
    [
        GameStateDumpTarget.UiHoverImageDetails, GameStateDumpTarget.UiHoverGlobalTooltipText, GameStateDumpTarget.UiHoverGlobalTooltip,
        GameStateDumpTarget.UiHoverTooltipTitle, GameStateDumpTarget.UiHoverTooltip, GameStateDumpTarget.UiHover,
        .. Enum.GetValues<GameStateDumpTarget>().AsValueEnumerable().Where(static target => target is not (GameStateDumpTarget.UiHoverImageDetails or GameStateDumpTarget.UiHoverGlobalTooltipText or GameStateDumpTarget.UiHoverGlobalTooltip or GameStateDumpTarget.UiHoverTooltipTitle or GameStateDumpTarget.UiHoverTooltip or GameStateDumpTarget.UiHover)).ToArray()
    ];

    // Comprehensive dump profile: the game object graph contains multi-MB members whose reflection reads would otherwise be staged and retained by the traversal — those are skipped outright (pathfinding grids, dat files, label lists: data we don't need for a state overview). Entity lists ARE walked, and every entity node additionally dumps its game components (Beam, Positioned, Render, ...) via ExtractEntityComponents, like the old EntityListWrapper dump. Back-references (element parent/root chains, game/player singletons, hovered/owned targets) point at already-walked parts of the graph and are skipped so the walk terminates. The node and elapsed bounds turn an unbounded game graph into a dump that always finishes. The general profile omits the large Actor component; GameController instead records every component address and expands one readable example of each type, including Actor. Gameplay-relevant components (Render, Positioned, Stats, Life, Monster, BlightTower, Beam, Pathfinding, ...) are still included.
    private static readonly HashSet<string> SkippedComponentTypes = new(StringComparer.Ordinal)
    {
        "Actor",
    };

    internal static readonly RuntimeObjectIntrospectionOptions DumpOptions = new(
        Title: "Structure-First Memory Dump",
        MaxDepth: 64,
        MaxCollectionItems: 100,
        // IngameUiElements has more readable members than the traversal's per-object limit. Keep GameUI in the dump so league encounter UI state (including Blight indicators) is visible even when world entities are streamed out.
        PriorityMembers: ["GameUI"],
        MaxMembersPerObject: 20,
        IncludeNonPublicMembers: false,
        MaxValueChars: 256,
        MaxTotalNodes: 400000,
        MaxElapsedMs: 600000,
        ProgressNodeTotal: 400000,
        ExtraChildrenProvider: ExtractEntityComponents,
        SkipMemberNames:
        [
            "RawPathfindingData",
            "RawTerrainTargetingData",
            "RawFramePathfindingData",
            "RawFrameTerrainTargetingData",
            "RawTerrainHeightData",
            "Files",
            "CacheComp",
            "ItemsOnGroundLabels",
            "ItemsOnGroundLabelsVisible",
            "Parent",
            "Root",
            "Tooltip",
            "Owner",
            "M",
            "TheGame",
            "Game",
            "Player",
            "HoveredItem",
            // Entity-in-entity recursion: every buff re-expands the entity that applied it (its own buffs -> source entities -> ...) and the Animated component re-expands a full entity. Skipping these two members keeps the Buffs/Animated data but stops the exponential re-walk that dominates the dump.
            "SourceEntity",
            "BaseAnimatedObjectEntity",
            // This host API getter can block indefinitely when traversed through ActorSkill.Actor during an entity buff dump.
            "ActFiles",
            // Pure animation state under the Actor component, and area relation lists that re-expand whole WorldAreas.
            "AnimationController",
            "Connections",
        ],
        IsLeafType: IsRuntimeMetadata);

    private static bool IsRuntimeMetadata(Type type)
        => typeof(Delegate).IsAssignableFrom(type)
            || typeof(MemberInfo).IsAssignableFrom(type)
            || typeof(Assembly).IsAssignableFrom(type)
            || typeof(Module).IsAssignableFrom(type)
            || typeof(ParameterInfo).IsAssignableFrom(type)
            || typeof(CustomAttributeData).IsAssignableFrom(type);

    internal static int GetGameControllerCollectionLimit(string path)
        => (path is "Root.Entities" or "Root.EntityListWrapper.Entities")
            || path.EndsWith(".TileEntities", StringComparison.Ordinal)
            ? DumpOptions.MaxTotalNodes : 1024;

    private static string? SummarizeActorSkillOwner(Type type, string memberName, object value)
    {
        if (!typeof(ActorSkill).IsAssignableFrom(type)
            || !string.Equals(memberName, "Actor", StringComparison.OrdinalIgnoreCase))
            return null;

        if (value is RemoteMemoryObject actor)
            return $"Actor reference at 0x{actor.Address:X}; component type expanded separately";
        return $"Actor reference ({value.GetType().FullName})";
    }
    internal static readonly RuntimeObjectIntrospectionOptions DelveDumpOptions = DumpOptions with
    {
        Title = "Subterranean Chart Dump",
        MaxCollectionItems = 1024,
        MaxMembersPerObject = 64,
        PriorityMembers = ["GridElement", "Cells", "GridPosition", "IconPos", "GameDraws", "IsVisited",
            "IsBehindWall", "Feature", "Biome", "SulphiteCost", "Mods", "Connections", "IsLinked", "DelveCell",
            "IsVisible", "GetClientRectCache", "Children"],
        SkipMemberNames = DumpOptions.SkipMemberNames!.AsValueEnumerable().Where(static name => name != "Connections").ToArray(),
        ExtraChildrenProvider = null
    };
    internal static readonly RuntimeObjectIntrospectionOptions UltimatumDumpOptions = DumpOptions with
    {
        Title = "Ultimatum Choice Data",
        MaxDepth = 9,
        MaxCollectionItems = 16,
        MaxMembersPerObject = 28,
        MaxTotalNodes = 3000,
        ProgressNodeTotal = 3000,
        PriorityMembers = ["ChoicesPanel", "ChoiceElements", "Address", "IsVisible", "Text", "Children", "Tooltip"],
        SkipMemberNames = DumpOptions.SkipMemberNames!.AsValueEnumerable().Where(static name => name is not "Tooltip")
            .Concat(new[] { "Modifiers", "ChoicesElements" }).ToArray(),
        ExtraChildrenProvider = null
    };
    internal static readonly RuntimeObjectIntrospectionOptions RitualWindowDumpOptions = DumpOptions with
    {
        MaxDepth = 12,
        MaxCollectionItems = 100,
        MaxMembersPerObject = 64,
        MaxTotalNodes = 20000,
        ProgressNodeTotal = 20000,
        PriorityMembers = ["Items", "InventoryElement", "DeferToggle", "DeferBar", "RerollButton", "PrimaryActionButton", "IsDeferring", "Text", "Children"],
        ExtraChildrenProvider = null
    };
    internal static readonly RuntimeObjectIntrospectionOptions RitualRerollDumpOptions = UltimatumDumpOptions with
    {
        Title = "Ritual Reroll Button",
        PriorityMembers = ["Address", "IsVisible", "Text", "TextNoTags", "Tooltip", "Children"]
    };
    private static readonly RuntimeObjectIntrospectionOptions EssenceGroundLabelDumpOptions = DumpOptions with
    {
        Title = "Essence Ground Label",
        MaxDepth = 18,
        MaxCollectionItems = 96,
        MaxMembersPerObject = 7,
        MaxTotalNodes = 1500,
        ProgressNodeTotal = 1500,
        PriorityMembers = ["Address", "Text", "TextNoTags", "IsVisible", "ChildCount", "Children"],
        ExtraChildrenProvider = null
    };
    private static Func<GameStateDumpCoordinator?>? s_source;

    private readonly DebugClipboardServiceDependencies _dependencies = dependencies;
    private readonly Lock _stateLock = new();
    private string _currentRead = "Waiting to start";
    private long _lastReadAtMs;
    private readonly List<string> _errors = [];
    private readonly List<string> _steps = [];
    private bool _inProgress;
    private bool _cancelRequested;
    private int _progressPercent;
    private int _currentSectionNodes;
    private int _lastProgressBucket = -1;
    private long _lastProgressAtMs;
    private string _statusText = string.Empty;

    internal static void SetSource(Func<GameStateDumpCoordinator?> source)
        => s_source = source;

    internal static GameStateDumpCoordinator? Current
        => s_source?.Invoke();

    internal void QueueDump(GameStateDumpTarget target)
        => QueueDumpCore([target]);

    internal void QueueDumpAll()
        => QueueDumpCore(AllDumpTargets);

    internal void CancelDump()
    {
        lock (_stateLock)
        {
            if (!_inProgress)
                return;
            _cancelRequested = true;
        }
    }


    internal string GetStatusMessage()
    {
        lock (_stateLock) return _statusText;
    }

    internal GameStateDumpSnapshot GetProgress()
    {
        lock (_stateLock)
        {
            long lastActivity = SystemMath.Max(_lastProgressAtMs, Volatile.Read(ref _lastReadAtMs));
            bool stalled = _inProgress && Environment.TickCount64 - lastActivity > StallMs;
            string statusText = stalled ? $"{_statusText} - stalled at {Volatile.Read(ref _currentRead)}" : _statusText;
            return new GameStateDumpSnapshot(_inProgress, _progressPercent, statusText, [.. _errors], [.. _steps]);
        }
    }

    private void QueueDumpCore(GameStateDumpTarget[] targets)
    {
        lock (_stateLock)
        {
            PluginRuntimeState runtime = _dependencies.State.Runtime;
            if (runtime.IsShuttingDown || _inProgress)
                return;

            _inProgress = true;
            _cancelRequested = false;
            _progressPercent = 0;
            _currentSectionNodes = 0;
            _errors.Clear();
            _steps.Clear();
            _statusText = $"Game state dump in progress ({targets.Length} area{(targets.Length == 1 ? "" : "s")})...";
            _lastProgressAtMs = Environment.TickCount64;
            Volatile.Write(ref _lastReadAtMs, _lastProgressAtMs);
            AddStepCore($"Game state dump started ({targets.Length} area{(targets.Length == 1 ? "" : "s")})");

            runtime.GameStateDumpCoroutine = new Coroutine(
                DumpCoroutine(targets, DumpTimeLimitMs),
                _dependencies.Owner,
                PluginCoroutineNames.GameStateDump,
                true)
            {
                Priority = CoroutinePriority.Normal
            };

            try
            {
                _ = CoroutineRuntime.ParallelRunner.Run(runtime.GameStateDumpCoroutine);
            }
            catch (Exception error)
            {
                runtime.GameStateDumpCoroutine = null;
                _inProgress = false;
                _errors.Add($"Could not schedule the game state dump: {error.Message}");
                _statusText = "Game state dump failed to start";
                AddStepCore(_statusText);
            }
        }
    }

    private IEnumerator DumpCoroutine(GameStateDumpTarget[] targets, long timeLimitMs)
    {
        Stopwatch overallTime = Stopwatch.StartNew();
        // Stream every area's report straight into a dump file next to the plugin, so the report is never held in memory in full and cannot be silently truncated by the clipboard's size limit; the coroutine yields between node slices, keeping the runner responsive.
        string dumpName = targets.Length == 1 ? targets[0].ToString() : "All";
        string dumpPath = Path.Combine(PluginDirectory, $"{dumpName}-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
        string breadcrumbPath = dumpPath + ".current-read.txt";
        StreamWriter? writer = null;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(dumpPath)!);
            writer = new StreamWriter(dumpPath, false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        catch (Exception ex)
        {
            SetFinished($"Game state dump failed: could not create the dump file - {ex.Message}");
            yield break;
        }

        if (writer == null)
        {
            SetFinished("Game state dump failed: could not create the dump file");
            yield break;
        }

        try
        {
            using ThreadingTimer breadcrumbTimer = new(_ => WriteReadBreadcrumb(breadcrumbPath), null, TimeSpan.Zero, TimeSpan.FromSeconds(1));
            using (writer)
            {
                int totalNodes = 0;
                bool failed = false;
                AddStep($"Dump file: {dumpPath}");
                for (int i = 0; i < targets.Length; i++)
                {
                    if (overallTime.ElapsedMilliseconds >= timeLimitMs)
                    {
                        FinishTimedOut(writer, dumpPath, timeLimitMs);
                        yield break;
                    }
                    GameStateDumpTarget target = targets[i];
                    int areaIndex = i;
                    _lastProgressBucket = -1;
                    _currentSectionNodes = 0;
                    AddStep($"Dumping {target} (area {i + 1}/{targets.Length})...");

                    if (!TryWriteLine(writer, $"=== {target} ===\n"))
                    {
                        failed = true;
                        AddStep($"{target}: dump file write failed");
                        break;
                    }

                    object? root;
                    try
                    {
                        Volatile.Write(ref _currentRead, $"Resolving section: {target}");
                        root = ResolveRoot(target);
                    }
                    catch (Exception error)
                    {
                        failed = true;
                        RecordTargetFailure(target, error.Message);
                        if (!TryWriteLine(writer, $"<section unavailable: {error.Message}>\n"))
                            break;
                        continue;
                    }

                    int areaNodes = 0;
                    bool areaFailed = false;
                    HashSet<string>? sampledComponentTypes = target == GameStateDumpTarget.GameController
                        ? new HashSet<string>(StringComparer.Ordinal)
                        : null;
                    RuntimeObjectIntrospectionOptions options = target switch
                    {
                        GameStateDumpTarget.DelveWindow => DelveDumpOptions,
                        GameStateDumpTarget.UltimatumWindow or GameStateDumpTarget.UltimatumGroundChoices => UltimatumDumpOptions,
                        GameStateDumpTarget.RitualWindow => RitualWindowDumpOptions,
                        GameStateDumpTarget.RitualRerollButton => RitualRerollDumpOptions,
                        GameStateDumpTarget.EssenceGroundLabel => EssenceGroundLabelDumpOptions,
                        GameStateDumpTarget.GameController => DumpOptions with
                        {
                            MaxMembersPerObject = 128,
                            MaxCollectionItems = 1024,
                            PriorityMembers = ["GameUI", "Window", "Settings", "Area", "IngameState"],
                            ExtraChildrenProvider = value => ExtractEntityComponents(value, sampledComponentTypes),
                            SummarizeMember = SummarizeActorSkillOwner,
                            GetCollectionLimit = GetGameControllerCollectionLimit
                        },
                        _ => DumpOptions,
                    };
                    Volatile.Write(ref _currentRead, $"Opening section: {target}");
                    IEnumerator routine = RuntimeObjectIntrospection.WriteReportCoroutine(
                        root,
                        writer,
                        options with { ReadObserver = message => ObserveRead(target, message) },
                        onProgress: pct => PublishAreaProgress(targets, areaIndex, pct),
                        onError: error =>
                        {
                            failed = true;
                            areaFailed = true;
                            RecordTargetFailure(target, error);
                        },
                        nodeBudgetPerYield: 500,
                        onTotalNodes: nodes =>
                        {
                            totalNodes += nodes;
                            areaNodes = nodes;
                        },
                        maxSliceMsPerYield: 5,
                        onProcessedNodes: nodes => PublishAreaNodes(target, areaIndex, targets.Length, nodes));
                    using var routineLifetime = routine as IDisposable;

                    bool cancelled = false;
                    long sliceStart = Stopwatch.GetTimestamp();
                    long sliceAllocStart = GC.GetAllocatedBytesForCurrentThread();
                    while (true)
                    {
                        if (IsCancelRequested())
                        {
                            cancelled = true;
                            break;
                        }
                        if (overallTime.ElapsedMilliseconds >= timeLimitMs)
                        {
                            FinishTimedOut(writer, dumpPath, timeLimitMs);
                            yield break;
                        }
                        bool hasNext;
                        try
                        {
                            hasNext = routine.MoveNext();
                        }
                        catch (Exception error)
                        {
                            failed = true;
                            areaFailed = true;
                            RecordTargetFailure(target, error.Message);
                            _ = TryWriteLine(writer, $"<section failed: {error.Message}>\n");
                            break;
                        }
                        if (!hasNext)
                            break;
                        RecordDumpSlice(sliceStart, sliceAllocStart);
                        overallTime.Stop();
                        yield return null;
                        overallTime.Start();
                        sliceStart = Stopwatch.GetTimestamp();
                        sliceAllocStart = GC.GetAllocatedBytesForCurrentThread();
                    }
                    RecordDumpSlice(sliceStart, sliceAllocStart);
                    if (cancelled)
                    {
                        AddStep("Cancelled by user");
                        SetFinished("Game state dump cancelled");
                        yield break;
                    }

                    if (overallTime.ElapsedMilliseconds >= timeLimitMs)
                    {
                        FinishTimedOut(writer, dumpPath, timeLimitMs);
                        yield break;
                    }

                    if (!areaFailed)
                    {
                        _ = TryWriteLine(writer, "\n");
                        AddStep($"{target}: complete ({areaNodes} nodes)");
                    }
                }

                if (!failed)
                {
                    AddStep($"Wrote dump file ({totalNodes} nodes)");
                    SetFinished($"Dump written to {dumpPath} ({totalNodes} nodes)");
                }
                else
                {
                    SetFinished($"Partial dump written to {dumpPath} (one or more sections failed)");
                }
            }
        }
        finally
        {
            lock (_stateLock)
            {
                if (_inProgress)
                {
                    _inProgress = false;
                    _statusText = $"Dump interrupted; partial file may be available at {dumpPath}";
                    AddStepCore(_statusText);
                }
            }
        }
    }

    private void WriteReadBreadcrumb(string path)
    {
        try
        {
            long tick = Interlocked.Read(ref _dependencies.State.Runtime.LastPoE2TickAtMs);
            string tickStatus = tick == 0 ? "unavailable" : $"{Environment.TickCount64 - tick} ms ago";
            File.WriteAllText(path, $"{Volatile.Read(ref _currentRead)}{Environment.NewLine}Last PoE2 tick: {tickStatus}");
        }
        catch { /* A diagnostic breadcrumb must not interrupt the dump. */ }
    }

    private void ObserveRead(GameStateDumpTarget target, string message)
    {
        Volatile.Write(ref _currentRead, $"{target}: {message}");
        Volatile.Write(ref _lastReadAtMs, Environment.TickCount64);
    }

    private void RecordTargetFailure(GameStateDumpTarget target, string error)
    {
        lock (_stateLock) _errors.Add($"{target}: {error}");
        AddStep($"{target}: failed - {error}");
    }

    private void FinishTimedOut(StreamWriter writer, string dumpPath, long timeLimitMs)
    {
        string message = $"Dump stopped: overall {timeLimitMs} ms time limit reached; remaining data was not captured.";
        if (!TryWriteLine(writer, $"\n{message}\n"))
        {
            lock (_stateLock) _errors.Add("Could not write the time-limit marker to the dump file.");
            SetFinished($"Dump timed out; could not write the time-limit marker to {dumpPath}");
            return;
        }
        AddStep(message);
        SetFinished($"Partial dump written to {dumpPath} ({timeLimitMs} ms time limit)");
    }

    private bool IsCancelRequested()
    {
        lock (_stateLock) return _cancelRequested;
    }

    // Records one dump slice (a bounded traversal chunk) into the GameStateDump processing section so the debug tables show how much CPU + allocation the dump actually consumes while running.
    private void RecordDumpSlice(long sliceStartTimestamp, long sliceAllocStart)
    {
        PerformanceMonitor? monitor = _dependencies.State.Services.PerformanceMonitor;
        if (monitor == null)
            return;
        double ms = (Stopwatch.GetTimestamp() - sliceStartTimestamp) * 1000.0 / Stopwatch.Frequency;
        long bytes = GC.GetAllocatedBytesForCurrentThread() - sliceAllocStart;
        monitor.RecordProcessingTiming(ProcessingSection.GameStateDump, ms);
        monitor.RecordAllocation(ProcessingSection.GameStateDump, bytes);
    }

    private void PublishAreaProgress(GameStateDumpTarget[] targets, int areaIndex, int pct)
    {
        lock (_stateLock)
        {
            _lastProgressAtMs = Environment.TickCount64;
            _progressPercent = ResolveAreaProgressPercent(areaIndex, targets.Length, pct);
            _statusText = $"{targets[areaIndex]}: {pct}% ({_currentSectionNodes} nodes visited)";

            int bucket = ResolveProgressBucket(pct);
            if (bucket != _lastProgressBucket)
            {
                _lastProgressBucket = bucket;
                AddStepCore($"{targets[areaIndex]}: traversing... {pct}%");
            }
        }
    }

    private void PublishAreaNodes(GameStateDumpTarget target, int areaIndex, int areaCount, int nodes)
    {
        lock (_stateLock)
        {
            _currentSectionNodes = nodes;
            _lastProgressAtMs = Environment.TickCount64;
            _statusText = $"{target} (section {areaIndex + 1}/{areaCount}): {nodes} nodes visited";
        }
    }

    internal static int ResolveAreaProgressPercent(int areaIndex, int areaCount, int areaPct)
        => ((areaIndex * 100) + areaPct) / areaCount;

    internal static int ResolveProgressBucket(int areaPct)
        => areaPct / 25;

    // Entity nodes expose their game components (Beam, Positioned, Render, ...) through CacheComp; the generic traversal cannot see them, so they are supplied as extra children the same way the old EntityListWrapper dump did.
    private static List<(string Name, object? Value)>? ExtractEntityComponents(object value)
        => ExtractEntityComponents(value, sampledTypes: null);

    private static List<(string Name, object? Value)>? ExtractEntityComponents(object value, HashSet<string>? sampledTypes)
    {
        if (value is not Entity entity)
            return null;
        if (!ElementTreeDumper.TryGetEntityComponents(entity, out IReadOnlyDictionary<string, long> cache) || cache.Count == 0)
            return null;

        List<(string Name, object? Value)> extras = [];
        foreach (KeyValuePair<string, long> component in cache)
        {
            if (sampledTypes == null && SkippedComponentTypes.Contains(component.Key))
                continue;
            string name = $"Component {component.Key} (0x{component.Value:X})";
            if (sampledTypes?.Contains(component.Key) == true)
            {
                extras.Add((name, "Component type expanded earlier in GameController"));
                continue;
            }
            RemoteMemoryObject? instance = ElementTreeDumper.CreateComponent(component.Key, component.Value);
            if (instance != null)
            {
                sampledTypes?.Add(component.Key);
                extras.Add((name, instance));
            }
            else if (sampledTypes != null)
                extras.Add((name, "Component unavailable"));
        }
        return extras;
    }

    // The plugin's own folder (ExileCore sets DirectoryFullName to the plugin directory); dump files land here next to the DLL. Falls back to the assembly folder for hosts that never initialized the plugin directory (e.g. tests).
    private string PluginDirectory
    {
        get
        {
            string? fullName = _dependencies.Owner.DirectoryFullName;
            return !string.IsNullOrWhiteSpace(fullName)
                ? fullName
                : Path.GetDirectoryName(typeof(GameStateDumpCoordinator).Assembly.Location) ?? ".";
        }
    }

    private static bool TryWriteLine(StreamWriter writer, string text)
    {
        try
        {
            writer.Write(text);
            writer.Flush();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private object? ResolveRoot(GameStateDumpTarget target)
    {
        GameController? gc = _dependencies.GetGameController();
        return target switch
        {
            GameStateDumpTarget.Cache => gc?.Cache,
            GameStateDumpTarget.GameController => gc,
            GameStateDumpTarget.TheGame => gc?.Game,
            GameStateDumpTarget.Player => gc?.Player,
            GameStateDumpTarget.IngameState => gc?.IngameState,
            GameStateDumpTarget.DelveWindow => HostUi.GetDelveChart(gc),
            GameStateDumpTarget.UltimatumWindow => UltimatumPanelUiQuery.TryGetVisiblePanelObject(gc, false, static _ => { }, out object? panel) ? panel : null,
            GameStateDumpTarget.UltimatumGroundChoices => UltimatumUiTreeResolver.GetGroundChoicePanelForDump(_dependencies.State.Services.CachedLabels?.Value),
            GameStateDumpTarget.EssenceGroundLabel => ResolveEssenceGroundLabel(_dependencies.State.Services.CachedLabels?.Value),
            GameStateDumpTarget.RitualWindow => HostGame.IsPoE2 && DynamicAccess.TryGetDynamicValue(gc?.IngameState?.IngameUi, static ui => ui.RitualWindow, out object? ritualWindow) ? ritualWindow : null,
            GameStateDumpTarget.RitualRerollButton => HostGame.IsPoE2 && DynamicAccess.TryGetDynamicValue(gc?.IngameState?.IngameUi, static ui => ui.RitualWindow.RerollButton, out object? rerollButton) ? rerollButton : null,
            GameStateDumpTarget.RitualServerState => HostGame.IsPoE2 && DynamicAccess.TryGetDynamicValue(gc?.IngameState?.ServerData, static data => data.RitualState, out object? ritualState) ? ritualState : null,
            GameStateDumpTarget.RitualAltars => HostGame.IsPoE2 && DynamicAccess.TryGetDynamicValue(gc?.IngameState?.ServerData, static data => data.RitualAltars, out object? ritualAltars) ? ritualAltars : null,
            GameStateDumpTarget.PluginWrappers => _dependencies.State.Services,
            GameStateDumpTarget.UiHover => gc?.IngameState?.UIHover,
            GameStateDumpTarget.UiHoverTooltip => gc?.IngameState?.UIHoverElement?.Tooltip,
            GameStateDumpTarget.UiHoverTooltipTitle => ReadHoveredTooltipTitle(gc?.IngameState?.UIHoverElement),
            GameStateDumpTarget.UiHoverGlobalTooltip => gc?.IngameState?.UIHoverTooltip,
            GameStateDumpTarget.UiHoverGlobalTooltipText => DescribeGlobalTooltip(gc?.IngameState?.UIHoverTooltip),
            GameStateDumpTarget.UiHoverImageDetails => DescribeHoveredIcon(gc?.IngameState?.UIHoverElement),
            _ => null,
        };
    }

    private static Element? ResolveEssenceGroundLabel(IReadOnlyList<LabelOnGround>? labels)
    {
        if (labels == null)
            return null;
        int count = SystemMath.Min(labels.Count, 64);
        for (int i = 0; i < count; i++)
        {
            LabelOnGround label = labels[i];
            if (MechanicClassifier.ShouldClickEssence(true, label)
                && LabelElementSearch.TryGetLabelAdapter(label, out IElementAdapter? adapter))
                return adapter?.Underlying;
        }
        return null;
    }

    private static IReadOnlyList<string> DescribeGlobalTooltip(Element? tooltip)
    {
        List<string> result = [];
        if (tooltip == null)
            return result;
        Queue<(object Node, string Path, int Depth)> pending = new();
        pending.Enqueue((tooltip, "tooltip", 0));
        while (pending.Count > 0 && result.Count < 40)
        {
            (object node, string path, int depth) = pending.Dequeue();
            int count = DynamicAccess.TryReadInt(node, static element => element.ChildCount, out int children) ? SystemMath.Clamp(children, 0, 40) : 0;
            string text = DynamicAccess.TryReadString(node, static element => element.TextNoTags, out string plain) ? plain
                : DynamicAccess.TryReadString(node, static element => element.Text, out string raw) ? raw : "<unreadable>";
            string texture = DynamicAccess.TryReadString(node, static element => element.TextureName, out string name) ? name : "<unreadable>";
            result.Add($"{path}: children={count}, texture={texture}, text={text}");
            if (depth >= 3)
                continue;
            for (int i = 0; i < count && pending.Count + result.Count < 40; i++)
                if (DynamicAccess.TryGetChildAtIndex(node, i, out object? child) && child != null)
                    pending.Enqueue((child, $"{path}[{i}]", depth + 1));
        }
        return result;
    }

    private static IReadOnlyList<string> DescribeHoveredIcon(Element? hovered)
    {
        List<string> result = [.. DescribeGlobalTooltip(hovered)];
        Element? current = hovered;
        for (int depth = 0; depth < 5 && current != null && current.Address != 0; depth++)
        {
            object? tooltipPointer = DynamicAccess.TryGetDynamicValue(current, static element => element.Elem.Tooltip, out object? rawTooltip) ? rawTooltip : null;
            object? texturePointer = DynamicAccess.TryGetDynamicValue(current, static element => element.Elem.TextureNamePtr, out object? rawTexture) ? rawTexture : null;
            string texture = DynamicAccess.TryReadString(current, static element => element.TextureName, out string name) ? name : "<unreadable>";
            string title = ReadHoveredTooltipTitle(current) ?? "<unreadable>";
            result.Add($"ancestor[{depth}]: address={current.Address:X}, tooltipPtr={tooltipPointer ?? "<unreadable>"}, texturePtr={texturePointer ?? "<unreadable>"}, texture={texture}, title={title}");
            current = DynamicAccess.TryGetDynamicValue(current, static element => element.Parent, out object? parent) ? parent as Element : null;
        }
        return result;
    }

    private static string? ReadHoveredTooltipTitle(Element? hovered)
    {
        if (!DynamicAccess.TryGetDynamicValue(hovered, static element => element.Tooltip, out object? tooltip)
            || !DynamicAccess.TryGetChildAtIndex(tooltip, 0, out object? body)
            || !DynamicAccess.TryGetChildAtIndex(body, 0, out object? title))
            return null;
        return DynamicAccess.TryReadString(title, static element => element.TextNoTags, out string plain) ? plain
            : DynamicAccess.TryReadString(title, static element => element.Text, out string raw) ? raw : null;
    }

    private void SetFinished(string statusText)
    {
        lock (_stateLock)
        {
            _inProgress = false;
            _statusText = statusText;
        }
    }

    private void AddStep(string step)
    {
        lock (_stateLock) AddStepCore(step);
    }

    private void AddStepCore(string step)
    {
        _steps.Add($"[{DateTime.Now:HH:mm:ss}] {step}");
        if (_steps.Count > MaxSteps)
            _steps.RemoveAt(0);
    }
}
