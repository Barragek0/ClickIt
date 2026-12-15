namespace ClickIt.Tests.Core.Settings
{
    [TestClass]
    public class ClickItSettingsRuntimeServiceTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void UltimatumPreview_UsesOnlySettingsAvailableInTheCurrentGame()
        {
            var settings = new ClickItSettings();
            settings.ShowUltimatumOptionOverlay.Value = false;
            settings.ClickInitialUltimatum.Value = false;
            settings.ClickUltimatumChoices.Value = true;
            settings.IsUltimatumPreviewRequested().Should().Be(!HostGame.IsPoE2);

            settings.ClickUltimatumChoices.Value = false;
            settings.IsUltimatumPreviewRequested().Should().BeFalse();
            settings.ClickInitialUltimatum.Value = true;
            settings.IsUltimatumPreviewRequested().Should().BeTrue();
            settings.ClickInitialUltimatum.Value = false;
            settings.ShowUltimatumOptionOverlay.Value = true;
            settings.IsUltimatumPreviewRequested().Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PrioritySnapshots_RemainValidWhileUiSwapsAndNormalizes()
        {
            var settings = new ClickItSettings();
            SettingsDefaultsService.EnsureMechanicPrioritiesInitialized(settings);
            string first = settings.MechanicPriorityOrder[0];
            string second = settings.MechanicPriorityOrder[1];
            var panel = new MechanicPriorityTablePanelRenderer(settings);
            MethodInfo swap = typeof(MechanicPriorityTablePanelRenderer).GetMethod("SwapPriorityRows", BindingFlags.Instance | BindingFlags.NonPublic)!;

            Parallel.Invoke(
                () =>
                {
                    for (int i = 0; i < 300; i++)
                    {
                        swap.Invoke(panel, [0, 1, first, second]);
                        swap.Invoke(panel, [0, 1, second, first]);
                    }
                },
                () =>
                {
                    for (int i = 0; i < 600; i++)
                    {
                        SettingsDefaultsService.EnsureMechanicPrioritiesInitialized(settings);
                        var snapshot = settings.GetMechanicPrioritySettings();
                        snapshot.Order.Take(2).Should().BeEquivalentTo(new[] { first, second });
                        snapshot.Within.Should().ContainKey(first).And.ContainKey(second);
                    }
                });

            settings.GetMechanicPriorityOrder().Take(2).Should().Equal(first, second);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void GetMechanicPriorityOrder_ReusesCaseInsensitiveSnapshot()
        {
            var settings = new ClickItSettings();
            IReadOnlyList<string> first = settings.GetMechanicPriorityOrder();
            string original = first[0];
            settings.MechanicPriorityOrder[0] = original.ToUpperInvariant();

            IReadOnlyList<string> second = settings.GetMechanicPriorityOrder();

            second.Should().BeSameAs(first);
            second[0].Should().Be(original);
        }

        [TestMethod]
        public void GetMechanicPriorityOrder_RebuildsSnapshotWhenSelectionChanges()
        {
            var settings = new ClickItSettings
            {
                MechanicPriorityOrder = new List<string> { "essences", "items" },
                MechanicPriorityIgnoreDistanceIds = new HashSet<string>(ClickItSettings.PriorityComparer),
                MechanicPriorityIgnoreDistanceWithinById = new Dictionary<string, int>(ClickItSettings.PriorityComparer)
            };

            IReadOnlyList<string> initial = ClickItSettingsRuntimeService.GetMechanicPriorityOrder(settings);
            settings.MechanicPriorityOrder = new List<string> { "items", "essences" };

            IReadOnlyList<string> updated = ClickItSettingsRuntimeService.GetMechanicPriorityOrder(settings);

            updated.Should().ContainInOrder("items", "essences");
            updated.Should().NotEqual(initial);
        }

        [TestMethod]
        public void GetMechanicPriorityIgnoreDistanceIds_ReusesSnapshot_WhenSetUnchanged()
        {
            var settings = new ClickItSettings
            {
                MechanicPriorityIgnoreDistanceIds = new HashSet<string>(ClickItSettings.PriorityComparer) { "shrines", "essences" },
                MechanicPriorityIgnoreDistanceWithinById = new Dictionary<string, int>(ClickItSettings.PriorityComparer)
            };

            IReadOnlyCollection<string> first = ClickItSettingsRuntimeService.GetMechanicPriorityIgnoreDistanceIds(settings);
            IReadOnlyCollection<string> second = ClickItSettingsRuntimeService.GetMechanicPriorityIgnoreDistanceIds(settings);

            second.Should().BeSameAs(first);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void GetMechanicPriorityIgnoreDistanceIds_OrdersSnapshotByPriorityComparer()
        {
            var settings = new ClickItSettings
            {
                MechanicPriorityIgnoreDistanceIds = new HashSet<string>(ClickItSettings.PriorityComparer) { "strongboxes", "essences", "shrines" },
                MechanicPriorityIgnoreDistanceWithinById = new Dictionary<string, int>(ClickItSettings.PriorityComparer)
            };

            IReadOnlyCollection<string> snapshot = ClickItSettingsRuntimeService.GetMechanicPriorityIgnoreDistanceIds(settings);

            snapshot.Should().Equal("essences", "shrines", "strongboxes");
        }

        [TestMethod]
        public void GetMechanicPriorityIgnoreDistanceIds_Rebuilds_WhenSameCountSetChangesContent()
        {
            var settings = new ClickItSettings
            {
                MechanicPriorityIgnoreDistanceIds = new HashSet<string>(ClickItSettings.PriorityComparer) { "shrines", "essences" },
                MechanicPriorityIgnoreDistanceWithinById = new Dictionary<string, int>(ClickItSettings.PriorityComparer)
            };

            IReadOnlyCollection<string> initial = ClickItSettingsRuntimeService.GetMechanicPriorityIgnoreDistanceIds(settings);

            settings.MechanicPriorityIgnoreDistanceIds = new HashSet<string>(ClickItSettings.PriorityComparer) { "shrines", "strongboxes" };

            IReadOnlyCollection<string> updated = ClickItSettingsRuntimeService.GetMechanicPriorityIgnoreDistanceIds(settings);

            updated.Should().NotBeSameAs(initial);
            updated.Should().Equal("shrines", "strongboxes");
        }

        [TestMethod]
        public void GetMechanicPriorityIgnoreDistanceWithinById_ReusesSnapshot_WhenMapUnchanged()
        {
            var settings = new ClickItSettings
            {
                MechanicPriorityIgnoreDistanceWithinById = new Dictionary<string, int>(ClickItSettings.PriorityComparer)
                {
                    ["shrines"] = 40,
                    ["essences"] = 60,
                }
            };

            IReadOnlyDictionary<string, int> first = ClickItSettingsRuntimeService.GetMechanicPriorityIgnoreDistanceWithinById(settings);
            IReadOnlyDictionary<string, int> second = ClickItSettingsRuntimeService.GetMechanicPriorityIgnoreDistanceWithinById(settings);

            second.Should().BeSameAs(first);
            first["SHRINES"].Should().Be(40);
        }

        [TestMethod]
        public void GetMechanicPriorityIgnoreDistanceWithinById_Rebuilds_WhenValueChanges()
        {
            var settings = new ClickItSettings
            {
                MechanicPriorityIgnoreDistanceWithinById = new Dictionary<string, int>(ClickItSettings.PriorityComparer)
                {
                    ["shrines"] = 40,
                }
            };

            ClickItSettingsRuntimeService.GetMechanicPriorityIgnoreDistanceWithinById(settings);

            settings.MechanicPriorityIgnoreDistanceWithinById = new Dictionary<string, int>(ClickItSettings.PriorityComparer)
            {
                ["shrines"] = 80,
            };

            IReadOnlyDictionary<string, int> updated = ClickItSettingsRuntimeService.GetMechanicPriorityIgnoreDistanceWithinById(settings);

            updated["shrines"].Should().Be(80);
        }

        [TestMethod]
        public void GetMechanicPrioritySnapshots_RebuildsWhenSerializedCollectionsAreNull()
        {
            var settings = new ClickItSettings
            {
                MechanicPriorityOrder = null!,
                MechanicPriorityIgnoreDistanceIds = null!,
                MechanicPriorityIgnoreDistanceWithinById = null!
            };

            ClickItSettingsRuntimeService.GetMechanicPriorityOrder(settings).Should().NotBeEmpty();
            ClickItSettingsRuntimeService.GetMechanicPriorityIgnoreDistanceIds(settings).Should().NotBeNull();
            ClickItSettingsRuntimeService.GetMechanicPriorityIgnoreDistanceWithinById(settings).Should().NotBeNull();
        }
    }
}
