namespace ClickIt.Tests.Features.Essence;

[TestClass]
public sealed class EssenceHelperBridgeTests
{
    private const long Id = 42;

    private sealed class Harness
    {
        public ClickItSettings Settings { get; } = new();
        public PluginBridge Plugins { get; } = new();
        public (string Action, string Reason) Answer { get; set; } = ("Wait", "");
        public List<(long Id, string Action)> Reported { get; } = [];
        public List<string> Clicked { get; } = [];
        public List<string> Icons { get; } = [];
        public bool ButtonWorks { get; set; } = true;
        public long Now { get; set; } = 100_000;
        public EssenceHelperBridge Bridge { get; }

        public Harness(bool loaded = true, int version = EssenceHelperBridge.InterfaceVersion)
        {
            Settings.UseEssenceHelperBridge.Value = true;
            Bridge = new EssenceHelperBridge(Settings, () => Plugins, () => Now);
            if (!loaded)
                return;
            Plugins.SaveMethod("EssenceHelper.InterfaceVersion", () => version);
            Plugins.SaveMethod("EssenceHelper.GetAction", (long id) => id == Id ? Answer : ("NotSeen", ""));
            Plugins.SaveMethod("EssenceHelper.OrbClicked", (long id, string action) => Reported.Add((id, action)));
        }

        public bool Handle() => Bridge.TryHandle(Id, (orb, icon, canStillClick) =>
        {
            if (!ButtonWorks || !canStillClick())
                return "button not found";
            Clicked.Add(orb);
            Icons.Add(icon);
            return null;
        });
    }

    [DataTestMethod]
    [TestCategory("Scenario")]
    [DataRow("Exalt", "Exalted Orb", "/CurrencyAddModToRare.dds")]
    [DataRow("Corrupt", "Vaal Orb", "/CurrencyVaal.dds")]
    public void OrbAdvice_ClicksThatOrbOnceAndReportsIt(string action, string orb, string icon)
    {
        var harness = new Harness { Answer = (action, "") };
        harness.Bridge.CanSelect(Id).Should().BeTrue();
        harness.Handle().Should().BeTrue();
        harness.Clicked.Should().Equal(orb);
        harness.Icons.Should().Equal(icon);
        harness.Reported.Should().Equal((Id, action));
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("Open", false)]
    [DataRow("Wait", true)]
    [DataRow("NotSeen", true)]
    [DataRow("Leave", true)]
    [DataRow("SomethingNew", true)]
    public void OnlyOpenLetsTheEssenceBeOpened(string action, bool handled)
    {
        var harness = new Harness { Answer = (action, "reason") };
        harness.Handle().Should().Be(handled);
        harness.Clicked.Should().BeEmpty();
        harness.Reported.Should().BeEmpty();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void MissingOrIncompatibleEssenceHelper_LeavesEssencesAloneAndSaysWhy()
    {
        foreach (var harness in new[] { new Harness(loaded: false), new Harness(version: EssenceHelperBridge.InterfaceVersion + 1) })
        {
            harness.Answer = ("Open", "");
            harness.Bridge.CanSelect(Id).Should().BeFalse();
            harness.Handle().Should().BeTrue();
            harness.Clicked.Should().BeEmpty();
            harness.Bridge.GetWarning().Should().Contain("EssenceHelper");
        }
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void LeaveIsNotSelectedAndShowsTheReasonForAWhile()
    {
        var harness = new Harness { Answer = ("Leave", "CORRUPT needs a Vaal Orb") };
        harness.Bridge.CanSelect(Id).Should().BeFalse();
        harness.Bridge.GetWarning().Should().Contain("needs a Vaal Orb");
        harness.Now += 3_000;
        harness.Bridge.GetWarning().Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void AdviceThatChangesDuringTheHover_IsNotClickedOrReported()
    {
        var harness = new Harness { Answer = ("Exalt", "") };
        harness.Bridge.TryHandle(Id, (_, _, canStillClick) =>
        {
            harness.Answer = ("Wait", "");
            return canStillClick() ? null : "advice changed";
        }).Should().BeTrue();
        harness.Reported.Should().BeEmpty();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void AnOrbButtonThatCannotBeClicked_IsPassedOverThenRetried()
    {
        var harness = new Harness { Answer = ("Exalt", ""), ButtonWorks = false };
        for (int elapsed = 0; elapsed < EssenceHelperBridge.MostHoldMs; elapsed += 100, harness.Now += 100)
        {
            harness.Bridge.CanSelect(Id).Should().BeTrue();
            harness.Handle().Should().BeTrue();
        }
        harness.Handle().Should().BeTrue("a failed orb click must never turn into an open");
        harness.Bridge.CanSelect(Id).Should().BeFalse();
        harness.Bridge.GetWarning().Should().Contain("Exalted Orb: button not found");

        harness.Now += EssenceHelperBridge.PassOverMs;
        harness.ButtonWorks = true;
        harness.Bridge.CanSelect(Id).Should().BeTrue();
        harness.Handle();
        harness.Clicked.Should().Equal("Exalted Orb");
    }

    [TestMethod]
    [TestCategory("Settings")]
    public void Toggle_IsOffByDefaultAndReplacesTheCorruptionTable()
    {
        var settings = new ClickItSettings();
        EssenceHelperBridge.IsEnabled(settings).Should().BeFalse();
        settings.CorruptAllEssences.Value = false;
        settings.EssenceCorruptNames.Clear();
        EssenceService.HasCorruptionSelection(settings).Should().BeFalse();
        settings.UseEssenceHelperBridge.Value = true;
        EssenceService.HasCorruptionSelection(settings).Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Settings")]
    public void OpenAdvice_RespectsTheEssencesToggle()
    {
        var harness = new Harness { Answer = ("Open", "") };
        harness.Bridge.CanSelect(Id).Should().BeTrue();
        harness.Settings.ClickEssences.Value = false;
        harness.Bridge.CanSelect(Id).Should().BeFalse();
    }
}
