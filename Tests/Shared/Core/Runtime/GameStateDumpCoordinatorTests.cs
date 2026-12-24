namespace ClickIt.Tests.Core.Runtime
{
    [TestClass]
    public class GameStateDumpCoordinatorTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void GameControllerCollectionLimit_AllowsAllTileEntitiesWithoutExpandingOtherCollections()
        {
            int fullLimit = GameStateDumpCoordinator.DumpOptions.MaxTotalNodes;
            GameStateDumpCoordinator.GetGameControllerCollectionLimit("Root.Area.TheGameState.IngameState.Data.TileEntities")
                .Should().Be(fullLimit).And.BeGreaterThan(2700);
            GameStateDumpCoordinator.GetGameControllerCollectionLimit("Root.EntityListWrapper.Entities").Should().Be(fullLimit);
            GameStateDumpCoordinator.GetGameControllerCollectionLimit("Root.Area.Unrelated").Should().Be(1024);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void DumpAllTargets_PrioritizesHoverDataAndIncludesEveryTargetOnce()
        {
            var field = typeof(GameStateDumpCoordinator).GetField("AllDumpTargets", BindingFlags.NonPublic | BindingFlags.Static)!;
            var targets = (GameStateDumpTarget[])field.GetValue(null)!;
            targets.Take(6).Should().Equal(
                GameStateDumpTarget.UiHoverImageDetails, GameStateDumpTarget.UiHoverGlobalTooltipText,
                GameStateDumpTarget.UiHoverGlobalTooltip, GameStateDumpTarget.UiHoverTooltipTitle,
                GameStateDumpTarget.UiHoverTooltip, GameStateDumpTarget.UiHover);
            targets.Should().OnlyHaveUniqueItems().And.BeEquivalentTo(Enum.GetValues<GameStateDumpTarget>());
            targets.Skip(6).Should().Equal(Enum.GetValues<GameStateDumpTarget>().Where(target => !targets.Take(6).Contains(target)));
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void DumpOptions_ListsRawTerrainGridsWithoutReadingTheirContents()
        {
            var probe = new RawTerrainProbe();

            string report = RuntimeObjectIntrospection.BuildReport(probe, GameStateDumpCoordinator.DumpOptions);

            probe.ReadCount.Should().Be(0);
            report.Should().Contain("Root.RawPathfindingData: <skipped>")
                .And.Contain("Root.RawTerrainTargetingData: <skipped>")
                .And.Contain("Root.RawFramePathfindingData: <skipped>")
                .And.Contain("Root.RawFrameTerrainTargetingData: <skipped>")
                .And.Contain("Root.RawTerrainHeightData: <skipped>")
                .And.Contain("Root.Other: 42");
        }

        public sealed class RawTerrainProbe
        {
            public int ReadCount { get; private set; }
            public int[][] RawPathfindingData { get { ReadCount++; return []; } }
            public int[][] RawTerrainTargetingData { get { ReadCount++; return []; } }
            public int[][] RawFramePathfindingData { get { ReadCount++; return []; } }
            public int[][] RawFrameTerrainTargetingData { get { ReadCount++; return []; } }
            public float[][] RawTerrainHeightData { get { ReadCount++; return []; } }
            public int Other => 42;
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void GameControllerComponentSampling_ListsRepeatedAndUnavailableComponents()
        {
            var entity = (DumpComponentProbe)RuntimeHelpers.GetUninitializedObject(typeof(DumpComponentProbe));
            entity.CacheComp = new Dictionary<string, long> { ["Positioned"] = 0x1234, ["UnknownComponent"] = 0x5678 };
            var sampled = new HashSet<string>(StringComparer.Ordinal) { "Positioned" };
            MethodInfo extract = typeof(GameStateDumpCoordinator).GetMethod("ExtractEntityComponents",
                BindingFlags.Static | BindingFlags.NonPublic, null, [typeof(object), typeof(HashSet<string>)], null)!;

            var children = (List<(string Name, object? Value)>)extract.Invoke(null, [entity, sampled])!;

            children.Should().Contain(child => child.Name == "Component Positioned (0x1234)"
                && Equals(child.Value, "Component type expanded earlier in GameController"));
            children.Should().Contain(child => child.Name == "Component UnknownComponent (0x5678)"
                && Equals(child.Value, "Component unavailable"));
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ElementTreeComponentSampling_UsesOrdinalNameOrder()
        {
            var entity = (DumpComponentProbe)RuntimeHelpers.GetUninitializedObject(typeof(DumpComponentProbe));
            entity.CacheComp = new Dictionary<string, long> { ["zUnknown"] = 0, ["aUnknown"] = 0, ["AUnknown"] = 0 };
            Type dumper = typeof(ElementTreeDumper);
            Type budgetType = dumper.GetNestedType("NodeBudget", BindingFlags.NonPublic)!;
            object budget = Activator.CreateInstance(budgetType, nonPublic: true)!;
            var nodes = new List<ElementNodeSnapshot>();
            dumper.GetMethod("AddEntityComponents", BindingFlags.Static | BindingFlags.NonPublic)!
                .Invoke(null, ["root", entity, 0, budget, nodes]);

            nodes.Should().ContainSingle();
            nodes[0].Nodes.Select(static node => node.Name).Should().Equal("AUnknown", "aUnknown", "zUnknown");
            nodes[0].Nodes.Should().OnlyContain(node => node.Properties.Any(property => property.IsError));
        }

        public sealed class DumpComponentProbe : Entity
        {
            public new IReadOnlyDictionary<string, long> CacheComp { get; set; } = new Dictionary<string, long>();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void DumpOptions_RetainsCallbackAndReflectionValuesWithoutTraversingRuntimeMetadata()
        {
            Action callback = static () => { };
            MethodInfo method = typeof(string).GetMethod(nameof(string.StartsWith), [typeof(string)])!;

            string report = RuntimeObjectIntrospection.BuildReport(new { Callback = callback, Method = method, GameValue = 42 },
                GameStateDumpCoordinator.DumpOptions);

            report.Should().Contain("Root.Callback:").And.Contain("Root.Method:").And.Contain("Root.GameValue: 42");
            report.Should().NotContain("Root.Callback.Method.").And.NotContain("Root.Method.DeclaringType.");
        }

        [TestMethod]
        public void DumpOptions_SkipsActorActFilesGetter()
        {
            var probe = new ActFilesProbe();

            string report = RuntimeObjectIntrospection.BuildReport(probe, GameStateDumpCoordinator.DumpOptions);

            probe.ActFilesGetterCalls.Should().Be(0);
            report.Should().Contain("Root.ActFiles: <skipped>");
        }

        [TestMethod]
        public void DumpOptions_PrioritizesGameUiBeforeMemberLimit()
        {
            Type type = new { A = 1, B = 2, GameUI = 3 }.GetType();

            RuntimeObjectTraversalSupport.GetReadableMembers(type, GameStateDumpCoordinator.DumpOptions.PriorityMembers!, includeNonPublicMembers: false)
                .First().Name.Should().Be("GameUI");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void DelveDump_PreservesConnectionsAndPrioritizesTheChartGrid()
        {
            var probe = new { GridElement = new { Cells = new[] { new { Connections = new[] { "west" } } } } };

            string report = RuntimeObjectIntrospection.BuildReport(probe, GameStateDumpCoordinator.DelveDumpOptions);

            report.Should().Contain("Root.GridElement.Cells[0].Connections[0]: String = west");
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void UltimatumDump_PreservesTooltipAndSkipsModifierCollections()
        {
            var probe = new { Tooltip = "visible tooltip", Modifiers = "hidden modifier", ChoicesElements = "hidden choices" };

            string report = RuntimeObjectIntrospection.BuildReport(probe, GameStateDumpCoordinator.UltimatumDumpOptions);

            report.Should().Contain("Root.Tooltip").And.Contain("visible tooltip");
            report.Should().NotContain("hidden modifier").And.NotContain("hidden choices");
        }

        [TestMethod]
        public void DumpCoroutine_TimeLimitStopsRemainingSectionsAndReportsPartialFile()
        {
            int reads = 0;
            GameStateDumpCoordinator coordinator = CreateCoordinator(() =>
            {
                reads++;
                Thread.Sleep(30);
                return null;
            });
            var coroutine = (IEnumerator)typeof(GameStateDumpCoordinator)
                .GetMethod("DumpCoroutine", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(coordinator, [new[] { GameStateDumpTarget.Cache, GameStateDumpTarget.GameController }, 10L])!;

            while (coroutine.MoveNext()) { }

            reads.Should().BeInRange(0, 1, "the overall time limit must stop before opening the second section, including when setup exhausts the budget");
            string status = coordinator.GetStatusMessage();
            status.Should().Contain("Partial dump written to").And.Contain("10 ms time limit");
            string path = status["Partial dump written to ".Length..status.LastIndexOf(" (10 ms time limit)", StringComparison.Ordinal)];
            try
            {
                string report = File.ReadAllText(path);
                report.Should().Contain("overall 10 ms time limit");
                if (reads == 1)
                    report.Should().Contain("=== Cache ===");
                else
                    report.Should().NotContain("=== Cache ===");
                report.Should().NotContain("=== GameController ===");
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void DumpCoroutine_RecordsUnreadableSectionAndContinuesToTheNext()
        {
            int reads = 0;
            GameStateDumpCoordinator coordinator = CreateCoordinator(() =>
            {
                if (++reads == 1)
                    throw new InvalidOperationException("host state unavailable");
                return null;
            });
            var coroutine = (IEnumerator)typeof(GameStateDumpCoordinator)
                .GetMethod("DumpCoroutine", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(coordinator, [new[] { GameStateDumpTarget.Cache, GameStateDumpTarget.Player }, 5_000L])!;

            while (coroutine.MoveNext()) { }

            GameStateDumpSnapshot progress = coordinator.GetProgress();
            progress.InProgress.Should().BeFalse();
            progress.Errors.Should().ContainSingle(error => error.Contains("Cache: host state unavailable", StringComparison.Ordinal));
            progress.StatusText.Should().StartWith("Partial dump written to ");
            string path = progress.StatusText["Partial dump written to ".Length..progress.StatusText.LastIndexOf(" (", StringComparison.Ordinal)];
            try
            {
                string report = File.ReadAllText(path);
                report.Should().Contain("=== Cache ===").And.Contain("<section unavailable: host state unavailable>")
                    .And.Contain("=== Player ===");
                reads.Should().Be(2);
            }
            finally
            {
                File.Delete(path);
            }
        }
        [TestMethod]
        public void ResolveAreaProgressPercent_SingleArea_TracksAreaProgress()
        {
            GameStateDumpCoordinator.ResolveAreaProgressPercent(areaIndex: 0, areaCount: 1, areaPct: 40).Should().Be(40);
            GameStateDumpCoordinator.ResolveAreaProgressPercent(areaIndex: 0, areaCount: 1, areaPct: 100).Should().Be(100);
        }

        [TestMethod]
        public void ResolveAreaProgressPercent_MultiArea_WeightsEarlierAreasFully()
        {
            // Two areas: first area at 50% -> overall 25%; second area at 50% -> overall 75%.
            GameStateDumpCoordinator.ResolveAreaProgressPercent(areaIndex: 0, areaCount: 2, areaPct: 50).Should().Be(25);
            GameStateDumpCoordinator.ResolveAreaProgressPercent(areaIndex: 1, areaCount: 2, areaPct: 50).Should().Be(75);
        }

        [TestMethod]
        public void ResolveProgressBucket_GroupsByQuarter()
        {
            GameStateDumpCoordinator.ResolveProgressBucket(0).Should().Be(0);
            GameStateDumpCoordinator.ResolveProgressBucket(24).Should().Be(0);
            GameStateDumpCoordinator.ResolveProgressBucket(25).Should().Be(1);
            GameStateDumpCoordinator.ResolveProgressBucket(99).Should().Be(3);
            GameStateDumpCoordinator.ResolveProgressBucket(100).Should().Be(4);
        }

        [TestMethod]
        public void ResolveRoot_ReturnsGameController_ForGameControllerTarget()
        {
            GameController gameController = ExileCoreOpaqueFactory.CreateOpaqueGameController();
            GameStateDumpCoordinator coordinator = CreateCoordinator(() => gameController);

            InvokeResolveRoot(coordinator, GameStateDumpTarget.GameController).Should().BeSameAs(gameController);
        }

        [TestMethod]
        public void ResolveRoot_ReturnsServices_ForPluginWrappersTarget()
        {
            var context = new PluginContext();
            GameStateDumpCoordinator coordinator = CreateCoordinator(() => null, context);

            InvokeResolveRoot(coordinator, GameStateDumpTarget.PluginWrappers).Should().BeSameAs(context.Services);
        }

        [TestMethod]
        public void ResolveRoot_ReturnsNull_WhenGameControllerMissing()
        {
            GameStateDumpCoordinator coordinator = CreateCoordinator(() => null);

            InvokeResolveRoot(coordinator, GameStateDumpTarget.Cache).Should().BeNull();
            InvokeResolveRoot(coordinator, GameStateDumpTarget.Player).Should().BeNull();
            InvokeResolveRoot(coordinator, GameStateDumpTarget.IngameState).Should().BeNull();
            InvokeResolveRoot(coordinator, GameStateDumpTarget.DelveWindow).Should().BeNull();
            InvokeResolveRoot(coordinator, GameStateDumpTarget.EssenceGroundLabel).Should().BeNull();
            InvokeResolveRoot(coordinator, GameStateDumpTarget.RitualWindow).Should().BeNull();
            InvokeResolveRoot(coordinator, GameStateDumpTarget.RitualRerollButton).Should().BeNull();
            InvokeResolveRoot(coordinator, GameStateDumpTarget.RitualServerState).Should().BeNull();
            InvokeResolveRoot(coordinator, GameStateDumpTarget.RitualAltars).Should().BeNull();
            InvokeResolveRoot(coordinator, GameStateDumpTarget.UiHover).Should().BeNull();
            InvokeResolveRoot(coordinator, GameStateDumpTarget.UiHoverTooltip).Should().BeNull();
            InvokeResolveRoot(coordinator, GameStateDumpTarget.UiHoverTooltipTitle).Should().BeNull();
            InvokeResolveRoot(coordinator, GameStateDumpTarget.UiHoverGlobalTooltip).Should().BeNull();
            InvokeResolveRoot(coordinator, GameStateDumpTarget.UiHoverGlobalTooltipText).Should().BeAssignableTo<IReadOnlyList<string>>().Which.Should().BeEmpty();
            InvokeResolveRoot(coordinator, GameStateDumpTarget.UiHoverImageDetails).Should().BeAssignableTo<IReadOnlyList<string>>().Which.Should().BeEmpty();
        }

        private static GameStateDumpCoordinator CreateCoordinator(Func<GameController?> getGameController, PluginContext? context = null)
            => new(new DebugClipboardServiceDependencies(
                context ?? new PluginContext(),
                new ClickIt(),
                getGameController));

        private static object? InvokeResolveRoot(GameStateDumpCoordinator coordinator, GameStateDumpTarget target)
        {
            return typeof(GameStateDumpCoordinator)
                .GetMethod("ResolveRoot", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(coordinator, [target]);
        }

        private sealed class ActFilesProbe
        {
            public int ActFilesGetterCalls { get; private set; }

            public string ActFiles
            {
                get
                {
                    ActFilesGetterCalls++;
                    return "must not be read";
                }
            }
        }
    }
}
