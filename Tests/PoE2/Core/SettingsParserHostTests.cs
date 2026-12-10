namespace ClickIt.Tests.Core
{
    [TestClass]
    [DoNotParallelize]
    public class SettingsParserHostTests
    {
        [TestMethod]
        [TestCategory("Settings")]
        public void HostParser_BuildsTheProductSettingsTree()
        {
            var baseline = new List<ISettingsHolder>();
            SettingsParser.Parse(new MinimalSettings(), baseline);
            baseline.Should().NotBeEmpty();
            var settings = new ClickItSettings();
            var drawers = new List<ISettingsHolder>();

            SettingsParser.Parse(settings, drawers);

            drawers.Should().NotBeEmpty();
            drawers.Should().ContainSingle(drawer => drawer.Name == "Mechanics")
                .Which.Children.Should().NotBeEmpty();
            settings.MechanicsTablePanel.DrawDelegate.Should().NotBeNull();
            settings.ControlsPanel.DrawDelegate.Should().NotBeNull();
            settings.PerformancePanel.DrawDelegate.Should().NotBeNull();
        }

        [TestMethod]
        [TestCategory("Settings")]
        public void ParserExcludedBackendCollections_StillRoundTripThroughHostSettingsJson()
        {
            var settings = new ClickItSettings();
            settings.MechanicPriorityIgnoreDistanceIds.Add(MechanicIds.Items);
            settings.MechanicPriorityIgnoreDistanceWithinById[MechanicIds.Items] = 123;
            string altarKey = settings.ModTiers.Keys.First();
            settings.ModTiers[altarKey] = 4;

            Type container = typeof(GameController).Assembly.GetType("ExileCore2.SettingsContainer", throwOnError: true)!;
            FieldInfo serializerField = container.GetField("jsonSettings", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
            var hostJsonSettings = (JsonSerializerSettings)serializerField.GetValue(null)!;
            hostJsonSettings.Should().NotBeNull();
            string json = JsonConvert.SerializeObject(settings, hostJsonSettings);
            var restored = JsonConvert.DeserializeObject<ClickItSettings>(json, hostJsonSettings)!;
            restored.MechanicPriorityIgnoreDistanceIds.Should().Contain(MechanicIds.Items);
            restored.MechanicPriorityIgnoreDistanceWithinById[MechanicIds.Items].Should().Be(123);
            restored.ModTiers[altarKey].Should().Be(4);

            var drawers = new List<ISettingsHolder>();
            SettingsParser.Parse(restored, drawers);
            drawers.Should().NotBeEmpty();
        }

        public sealed class MinimalSettings : ISettings
        {
            public ToggleNode Enable { get; set; } = new(true);
            [Menu("Example", 1)]
            public ToggleNode Example { get; set; } = new(true);
            [IgnoreMenu]
            public HashSet<string> MechanicPriorityIgnoreDistanceIds { get; set; } = [];
            [IgnoreMenu]
            public bool ShowLegacySettingsTreeNodes => false;
            [ConditionalDisplay(nameof(ShowLegacySettingsTreeNodes))]
            public ToggleNode HiddenToggle { get; set; } = new(true);
        }
    }
}
