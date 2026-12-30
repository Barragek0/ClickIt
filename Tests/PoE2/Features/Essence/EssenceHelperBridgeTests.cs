using ClickIt.Features.Pricing;

namespace ClickIt.Tests.Features.Essence;

[TestClass]
public sealed class EssenceHelperBridgeTests
{
    private const long Id = 42;

    [TestMethod]
    [TestCategory("Regression")]
    public void HiddenEssencesUseOptionalBridgeMethodOnlyWhenTheListIsShown()
    {
        var harness = new Harness();
        harness.Settings.EssenceHelperOverlay.Value = EssenceHelperBridge.OverlayClickIt;
        harness.Plugins.SaveMethod("EssenceHelper.GetEssences", (long id) => (IReadOnlyList<string>)["Greater Essence of Battle", "Perfect Essence of Ice"]);
        var bridge = new EssenceHelperBridge(harness.Settings, () => harness.Plugins, () => true, showsHiddenEssences: () => true);
        bridge.ReadEssences(Id).Should().Equal("Greater Essence of Battle", "Perfect Essence of Ice");
        var hidden = new EssenceHelperBridge(harness.Settings, () => harness.Plugins, () => true, showsHiddenEssences: () => false);
        hidden.ReadEssences(Id).Should().BeNull();
        harness.Settings.EssenceHelperOverlay.Value = 0;
        bridge.ReadEssences(Id).Should().BeNull();
    }

    private sealed class Harness
    {
        public ClickItSettings Settings { get; } = new();
        public PluginBridge Plugins { get; } = new();
        public (string Action, string Reason, double? ExpectedProfit) Answer { get; set; } = ("Wait", "", null);
        public List<(long Id, string Action, int? ClickTimeoutMs, int? GiveUpMs, int? MaxFailedClicks)> Reported { get; } = [];
        public List<string> Clicked { get; } = [];
        public List<(string Plugin, int? HoldMs)> Blocks { get; } = [];
        public List<string> Logged { get; } = [];
        public bool ButtonWorks { get; set; } = true;
        public bool NotesClicks { get; set; } = true;
        public bool? Running { get; set; } = true;
        public int ClickDelayMs { get; set; } = 80;
        public long Now { get; set; } = 100_000;
        public int Area { get; set; }
        public long OtherId { get; set; }
        public EssenceHelperBridge Bridge { get; }

        public Harness(string? missing = null, int version = EssenceHelperBridge.InterfaceVersion)
        {
            Settings.UseEssenceHelperBridge.Value = true;
            Bridge = new EssenceHelperBridge(Settings, () => Plugins, () => Running, () => ClickDelayMs, message => Logged.Add(message()), () => Now, () => Area);
            if (missing != "InterfaceVersion")
                Plugins.SaveMethod("EssenceHelper.InterfaceVersion", () => version);
            if (missing != "GetAction")
                Plugins.SaveMethod("EssenceHelper.GetAction", (long id) => id == Id || id == OtherId ? Answer : ("NotSeen", "", null));
            if (missing != "OrbClicked")
                Plugins.SaveMethod("EssenceHelper.OrbClicked", (long id, string action, int? clickTimeout, int? giveUp, int? maxFailed) =>
                {
                    Reported.Add((id, action, clickTimeout, giveUp, maxFailed));
                    return NotesClicks;
                });
            if (missing != "BlockPrices")
                Plugins.SaveMethod("EssenceHelper.BlockPrices", (string plugin, int? holdMs) => Blocks.Add((plugin, holdMs)));
        }

        public bool CanSelect(bool onScreen = true) => Bridge.CanSelect(Id, () => onScreen);

        public bool Handle() => Bridge.TryHandle(Id, (orb, canStillClick, beforeDispatch) =>
        {
            if (!ButtonWorks || !canStillClick())
                return false;
            beforeDispatch();
            Clicked.Add(orb);
            return true;
        });

        public void Update(int forMs)
        {
            for (long end = Now + forMs; Now < end; Now += 50)
                Bridge.Update();
            Bridge.Update();
        }
    }

    [DataTestMethod]
    [TestCategory("Scenario")]
    [DataRow("Exalt", "Exalted Orb")]
    [DataRow("Corrupt", "Vaal Orb")]
    public void OrbAdvice_ClicksThatOrbOnceAndReportsItWithTheClickDelay(string action, string orb)
    {
        var harness = new Harness { Answer = (action, "", 3), ClickDelayMs = 140 };
        harness.CanSelect().Should().BeTrue();
        harness.Handle().Should().BeTrue();
        harness.Clicked.Should().Equal(orb);
        harness.Reported.Should().Equal((Id, action, 140, null, null));
        harness.CanSelect().Should().BeTrue("a noted click must not hold up the next advice");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ActiveCraftFollowsTheStartedEssenceUntilItCanBeReleasedOrCannotContinue()
    {
        var harness = new Harness { Answer = ("Exalt", "", 1), OtherId = Id + 1 };
        harness.Bridge.ActiveCraft().Id.Should().Be(0);
        harness.Handle().Should().BeTrue();
        harness.Bridge.ActiveCraft().Should().Be((Id, EssenceHelperBridge.Step.Exalt));
        harness.Answer = ("Wait", "awaiting result", null);
        harness.Bridge.ActiveCraft().Should().Be((Id, EssenceHelperBridge.Step.Wait));
        harness.Bridge.CanSelect(harness.OtherId, () => true).Should().BeFalse();
        harness.Bridge.ActiveCraft().Should().Be((Id, EssenceHelperBridge.Step.Wait));
        harness.Answer = ("Corrupt", "", 1);
        harness.Bridge.ActiveCraft().Should().Be((Id, EssenceHelperBridge.Step.Corrupt));
        harness.Answer = ("Open", "", 1);
        harness.Bridge.ActiveCraft().Should().Be((Id, EssenceHelperBridge.Step.Open));
        harness.Bridge.ReleaseActiveCraft(Id);
        harness.Bridge.ActiveCraft().Id.Should().Be(0);

        harness.Answer = ("Exalt", "", 1);
        harness.Handle().Should().BeTrue();
        harness.Answer = ("Leave", "no currency", null);
        harness.Bridge.ActiveCraft().Id.Should().Be(0);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ActiveCraftIsReleasedOnAreaChangeOrProlongedWait()
    {
        var harness = new Harness { Answer = ("Exalt", "", 1) };
        harness.Handle();
        harness.Area++;
        harness.Bridge.ActiveCraft().Id.Should().Be(0);
        harness.Handle();
        harness.Answer = ("Wait", "waiting", null);
        for (int elapsed = 0; elapsed < EssenceHelperBridge.MostHoldMs; elapsed += 100, harness.Now += 100)
            harness.Bridge.ActiveCraft().Id.Should().Be(Id);
        harness.Bridge.ActiveCraft().Id.Should().Be(0);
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
        var harness = new Harness { Answer = (action, "reason", null) };
        harness.Handle().Should().Be(handled);
        harness.Clicked.Should().BeEmpty();
        harness.Reported.Should().BeEmpty();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("InterfaceVersion")]
    [DataRow("GetAction")]
    [DataRow("OrbClicked")]
    [DataRow("BlockPrices")]
    [DataRow("version")]
    [DataRow("disabled")]
    public void MissingOrIncompatibleEssenceHelper_LeavesEssencesAloneThenTurnsTheBridgeOff(string problem)
    {
        var harness = new Harness(problem, problem == "version" ? EssenceHelperBridge.InterfaceVersion + 1 : EssenceHelperBridge.InterfaceVersion)
        {
            Answer = ("Open", "", null),
            Running = problem != "disabled"
        };
        harness.CanSelect().Should().BeFalse();
        harness.Handle().Should().BeTrue();
        harness.Bridge.GetWarning().Should().Contain("EssenceHelper");

        harness.Update(EssenceHelperBridge.LostGraceMs - 500);
        harness.Settings.UseEssenceHelperBridge.Value.Should().BeTrue("EssenceHelper may only be reloading");
        harness.Settings.TransientState.RuntimeCache.EssenceHelperAvailable.Should().BeFalse();
        harness.Update(1_000);
        harness.Settings.UseEssenceHelperBridge.Value.Should().BeFalse();
        harness.Clicked.Should().BeEmpty();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void Bridge_StaysOnWhilePluginsLoadAndWhenEssenceHelperComesBackInTime()
    {
        var harness = new Harness { Running = null };
        harness.Update(30_000);
        harness.Settings.UseEssenceHelperBridge.Value.Should().BeTrue();

        harness.Running = false;
        harness.Update(2_000);
        harness.Running = true;
        harness.Update(500);
        harness.Settings.TransientState.RuntimeCache.EssenceHelperAvailable.Should().BeTrue();
        harness.Running = false;
        harness.Update(2_000);
        harness.Settings.UseEssenceHelperBridge.Value.Should().BeTrue("each outage gets the full time");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void LeaveIsNotSelectedAndShowsTheReasonForAWhile()
    {
        var harness = new Harness { Answer = ("Leave", "CORRUPT - no Vaal Orb", 5) };
        harness.CanSelect().Should().BeFalse();
        harness.Bridge.GetWarning().Should().Contain("no Vaal Orb");
        harness.Now += 3_000;
        harness.Bridge.GetWarning().Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ReasonsAreLoggedOnceEach_AndAnUnknownAnswerIsNotMistakenForLeave()
    {
        var harness = new Harness { Answer = ("Leave", "no orb", null) };
        harness.CanSelect();
        harness.CanSelect();
        harness.Answer = ("Dance", "why not", null);
        harness.CanSelect().Should().BeFalse();
        harness.Bridge.Read(Id).Step.Should().Be(EssenceHelperBridge.Step.Unknown);
        harness.Logged.Should().HaveCount(2);
        harness.Logged[0].Should().Contain("Leave: no orb");
        harness.Logged[1].Should().Contain("unknown answer: 'Dance'").And.Contain("why not");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void Wait_IsNotSelectedAndPausesWalkingUntilTheNextAnswer()
    {
        var harness = new Harness();
        harness.Bridge.IsWaiting.Should().BeFalse();
        harness.CanSelect().Should().BeFalse();
        harness.Bridge.IsWaiting.Should().BeTrue();
        harness.Bridge.GetWarning().Should().BeNull();
        harness.Bridge.CanSelect(Id + 1, () => true).Should().BeFalse();
        harness.Bridge.IsWaiting.Should().BeTrue("another essence says nothing about this one");

        harness.Answer = ("Leave", "", null);
        harness.CanSelect();
        harness.Bridge.IsWaiting.Should().BeFalse();

        harness.Answer = ("Wait", "", null);
        harness.CanSelect();
        harness.Now += 1_500;
        harness.Bridge.IsWaiting.Should().BeFalse("nothing has asked about it for a while");
        harness.CanSelect();
        harness.Settings.UseEssenceHelperBridge.Value = false;
        harness.Bridge.IsWaiting.Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void NotSeen_CanBeWalkedToButIsNotSelectedOnScreen()
    {
        var harness = new Harness { Answer = ("NotSeen", "", null) };
        harness.CanSelect(onScreen: true).Should().BeFalse();
        harness.CanSelect(onScreen: false).Should().BeTrue();
        harness.Bridge.IsWaiting.Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void AdviceOrSettingThatChangesDuringTheHover_IsNotClickedOrReported()
    {
        foreach (bool changeAdvice in new[] { true, false })
        {
            var harness = new Harness { Answer = ("Exalt", "", 1) };
            harness.Bridge.TryHandle(Id, (_, canStillClick, _) =>
            {
                canStillClick().Should().BeTrue();
                if (changeAdvice)
                    harness.Answer = ("Wait", "", null);
                else
                    harness.Settings.EssenceHelperExalt.Value = false;
                return canStillClick();
            }).Should().BeTrue();
            harness.Reported.Should().BeEmpty();
        }
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("Exalt")]
    [DataRow("Corrupt")]
    public void OrbProfit_RemainsCurrentDuringPreparationAndInvalidatesAtDispatch(string action)
    {
        var harness = new Harness { Answer = (action, "", 3) };
        int initial = harness.Bridge.OrbRevision;
        harness.Bridge.TryHandle(Id, (_, canClick, beforeDispatch) =>
        {
            harness.Bridge.OrbRevision.Should().Be(initial);
            canClick().Should().BeTrue();
            harness.Bridge.OrbRevision.Should().Be(initial);
            beforeDispatch();
            harness.Bridge.OrbRevision.Should().Be(initial + 1);
            return true;
        }).Should().BeTrue();
        harness.Bridge.OrbRevision.Should().Be(initial + 2);

        harness.Bridge.TryHandle(Id, (_, _, _) => false).Should().BeTrue();
        harness.Bridge.OrbRevision.Should().Be(initial + 2, "a rejected attempt did not change the advice");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void UnconfirmedOrbClicks_LeaveEachMonolithForManualReviewUntilAreaChange()
    {
        var harness = new Harness { Answer = ("Exalt", "", 1), NotesClicks = false, OtherId = Id + 1 };
        harness.Handle().Should().BeTrue();
        harness.Bridge.TryHandle(harness.OtherId, (_, canClick, beforeDispatch) =>
        {
            if (!canClick()) return false;
            beforeDispatch();
            return true;
        }).Should().BeTrue();
        harness.Now += EssenceHelperBridge.PassOverMs + 1;
        harness.CanSelect().Should().BeFalse();
        harness.Handle().Should().BeTrue();
        harness.Clicked.Should().HaveCount(1, "a second orb could be wasted");
        harness.Reported.Should().HaveCount(2);
        harness.Bridge.CanSelect(harness.OtherId, () => true).Should().BeFalse();
        harness.Bridge.Read(Id).ExpectedProfit.Should().BeNull();

        harness.Answer = ("Open", "", null);
        harness.Handle().Should().BeTrue("unconfirmed monoliths must not fall through to opening");
        harness.Area++;
        harness.CanSelect().Should().BeTrue();
        harness.Handle().Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void AnOrbButtonThatCannotBeClicked_IsPassedOverThenRetried()
    {
        var harness = new Harness { Answer = ("Exalt", "", 1), ButtonWorks = false };
        for (int elapsed = 0; elapsed < EssenceHelperBridge.MostHoldMs; elapsed += 100, harness.Now += 100)
        {
            harness.CanSelect().Should().BeTrue();
            harness.Handle().Should().BeTrue();
        }
        harness.Handle().Should().BeTrue("a failed orb click must never turn into an open");
        harness.CanSelect().Should().BeFalse();
        harness.Bridge.GetWarning().Should().Contain("could not click the Exalted Orb");

        harness.Now += EssenceHelperBridge.PassOverMs;
        harness.ButtonWorks = true;
        harness.CanSelect().Should().BeTrue();
        harness.Handle();
        harness.Clicked.Should().Equal("Exalted Orb");
    }

    [DataTestMethod]
    [TestCategory("Settings")]
    [DataRow("Exalt")]
    [DataRow("Corrupt")]
    [DataRow("Open")]
    public void AnActionThatIsOff_IsLeftToThePlayer(string action)
    {
        var harness = new Harness { Answer = (action, "", 1) };
        harness.CanSelect().Should().BeTrue();
        ToggleNode row = action switch
        {
            "Exalt" => harness.Settings.EssenceHelperExalt,
            "Corrupt" => harness.Settings.EssenceHelperCorrupt,
            _ => harness.Settings.EssenceHelperRelease
        };
        row.Value = false;
        harness.CanSelect().Should().BeFalse();
        harness.Handle().Should().BeTrue("it must not fall through to opening the essence");
        harness.Clicked.Should().BeEmpty();
        harness.Bridge.GetWarning().Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Settings")]
    public void ClickItsOwnEssenceSwitchHasNoEffectWhileTheBridgeIsOn()
    {
        var harness = new Harness { Answer = ("Open", "", null) };
        harness.Settings.ClickEssences.Value = false;
        harness.CanSelect().Should().BeTrue();
        harness.Settings.EssenceHelperRelease.Value = false;
        harness.Settings.ClickEssences.Value = true;
        harness.CanSelect().Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Scenario")]
    public void EssenceHelpersPrices_AreHiddenOnlyWhileClickItDrawsThem()
    {
        var harness = new Harness();
        harness.Update(1_000);
        harness.Blocks.Should().BeEmpty();

        harness.Settings.EssenceHelperOverlay.Value = EssenceHelperBridge.OverlayClickIt;
        harness.Update(5_000);
        harness.Blocks.Should().OnlyContain(block => block.Plugin == "ClickIt" && block.HoldMs == null);
        harness.Blocks.Count.Should().BeInRange(15, 25, "it is renewed well before EssenceHelper's 2 seconds run out");

        harness.Blocks.Clear();
        harness.Settings.EssenceHelperOverlay.Value = 0;
        harness.Update(1_000);
        harness.Blocks.Should().Equal(("ClickIt", 0));

        harness.Settings.EssenceHelperOverlay.Value = EssenceHelperBridge.OverlayClickIt;
        harness.Update(100);
        harness.Blocks.Clear();
        harness.Settings.UseEssenceHelperBridge.Value = false;
        harness.Update(1_000);
        harness.Blocks.Should().Equal(("ClickIt", 0));
    }

    [TestMethod]
    [TestCategory("Scenario")]
    public void ExpectedProfit_ComesWithTheAdviceAndIsBlankWhileWaiting()
    {
        var harness = new Harness { Answer = ("Exalt", "", 12.5) };
        harness.Bridge.Read(Id).ExpectedProfit.Should().Be(12.5);
        harness.Answer = ("Wait", "", 12.5);
        harness.Bridge.Read(Id).ExpectedProfit.Should().BeNull();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("Exalt", 12d, "chaos", "Exalt", "+2.4 c")]
    [DataRow("Corrupt", -3d, "exalted", "Vaal", "-3 ex")]
    [DataRow("Exalt", 100d, "chaos", "Exalt", "+1 div")]
    [DataRow("Exalt", 0d, "chaos", "Exalt", "+0 c")]
    public void ExpectedProfit_UsesEssencePricingCurrencyAndColor(string action, double value, string unit, string orb, string amount)
    {
        var harness = new Harness { Answer = (action, "", value) };
        var preferences = new PricingPreferences { EssenceGoodValue = new() { Unit = unit, ChaosAmount = 20m, ExaltedAmount = 100m } };
        var rates = new PriceRates(100m, 20m);
        var formatted = GroundPriceOverlay.FormatExpectedProfit(harness.Bridge.Read(Id), preferences, rates);
        formatted.Should().NotBeNull();
        formatted.Value.Prefix.Should().Be($"Estimated Profit from using {orb}:");
        formatted.Value.Amount.Should().Be(amount);
        formatted.Value.Color.Should().Be(PriceCurrencyMath.GoodValueColor((decimal)value / 100m, preferences.EssenceGoodValue, rates));
        harness.Answer = (action, "", double.NaN);
        GroundPriceOverlay.FormatExpectedProfit(harness.Bridge.Read(Id), preferences, rates).Should().BeNull();
        harness.Answer = ("Open", "", value);
        GroundPriceOverlay.FormatExpectedProfit(harness.Bridge.Read(Id), preferences, rates).Should().BeNull();
        harness.Answer = (action, "", null);
        GroundPriceOverlay.FormatExpectedProfit(harness.Bridge.Read(Id), preferences, rates).Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void ExpectedProfit_HandlesUnavailableRates()
    {
        var harness = new Harness { Answer = ("Exalt", "", 12d) };
        var preferences = new PricingPreferences { EssenceGoodValue = new() { Unit = "chaos" } };
        GroundPriceOverlay.FormatExpectedProfit(harness.Bridge.Read(Id), preferences, default)!.Value.Amount.Should().Be("?");
        preferences = preferences with { EssenceGoodValue = new() { Unit = "exalted" } };
        var result = GroundPriceOverlay.FormatExpectedProfit(harness.Bridge.Read(Id), preferences, default)!.Value;
        result.Amount.Should().Be("+12 ex");
        result.Color.Should().Be(System.Drawing.Color.White);
    }

    [TestMethod]
    [TestCategory("Settings")]
    public void Overlay_FollowsTheChoiceWhileTheBridgeIsOnAndClickItsOwnSettingOtherwise()
    {
        var settings = new ClickItSettings();
        var overlay = new GroundPriceOverlay();
        foreach (bool own in new[] { true, false })
        {
            settings.Pricing = settings.Pricing with
            {
                Pickup = settings.Pricing.Pickup with { ShowPriceOverlay = false },
                Essence = settings.Pricing.Essence with { ShowPriceOverlay = own }
            };
            settings.UseEssenceHelperBridge.Value = false;
            settings.EssenceHelperOverlay.Value = EssenceHelperBridge.OverlayClickIt;
            overlay.IsEnabled(settings).Should().Be(own);
            settings.UseEssenceHelperBridge.Value = true;
            overlay.IsEnabled(settings).Should().BeTrue();
            settings.EssenceHelperOverlay.Value = 0;
            overlay.IsEnabled(settings).Should().BeFalse();
        }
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
    public void MechanicsTable_ShowsThreeActionsInPlaceOfEssencesOnlyWhileTheBridgeIsOn()
    {
        const BindingFlags members = BindingFlags.Instance | BindingFlags.NonPublic;
        var settings = new ClickItSettings();
        settings.ClickEssences.Value = false;
        var renderer = new MechanicsTablePanelRenderer(settings, null!);
        var type = typeof(MechanicsTablePanelRenderer);
        IReadOnlyList<MechanicToggleTableEntry> Entries(bool bridge)
        {
            settings.UseEssenceHelperBridge.Value = bridge;
            type.GetMethod("UpdateEssenceHelperRows", members)!.Invoke(renderer, null);
            return (IReadOnlyList<MechanicToggleTableEntry>)type.GetMethod("GetVisibleEntries", members)!.Invoke(renderer, null)!;
        }

        var off = Entries(false);
        off.Should().ContainSingle(entry => entry.Id == MechanicIds.Essences).Which.GroupId.Should().BeNull();
        off.Should().NotContain(entry => entry.GroupId == MechanicIds.Essences);

        var on = Entries(true);
        on.Should().NotContain(entry => entry.Id == MechanicIds.Essences);
        var actions = on.Where(entry => entry.GroupId == MechanicIds.Essences).ToArray();
        actions.Select(entry => entry.DisplayName).Should().Equal("Exalt Monolith", "Vaal Monolith", "Release Monster");
        actions.Should().OnlyContain(entry => entry.Node.Value && entry.DefaultEnabled);
        on.Count.Should().Be(off.Count + 2);
        MechanicsTablePanelRenderer.IsSharedFilterVisible(on, MechanicIds.Essences, "vaal mono").Should().BeTrue();

        ClickItSettings.SetMechanicGroupState(MechanicIds.Essences, on, false);
        settings.EssenceHelperExalt.Value.Should().BeFalse();
        settings.EssenceHelperCorrupt.Value.Should().BeFalse();
        settings.EssenceHelperRelease.Value.Should().BeFalse();
        MechanicSettingsVisibility.ResetVisibleMechanicGroup(on, MechanicIds.Essences, true);
        settings.EssenceHelperExalt.Value.Should().BeTrue();
        settings.ClickEssences.Value.Should().BeFalse("ClickIt's own setting is not touched");

        settings.UiState.ExpandedMechanicsTableRowId = $"Click##Mechanics:{MechanicIds.Essences}";
        Entries(false).Select(entry => entry.Id).Should().Equal(off.Select(entry => entry.Id));
        settings.UiState.ExpandedMechanicsTableRowId.Should().Be($"DontClick##Mechanics:{MechanicIds.Essences}", "that is the column the row returns to");
    }
}
