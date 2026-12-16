namespace ClickIt.Tests.Features.Click
{
    public partial class UltimatumAutomationServiceTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void PoE2Selector_DoesNotClickWhileWaveRewardChestIsVisible()
        {
            int clicks = 0;
            List<UltimatumDebugEvent> events = [];
            var label = CreateUltimatumLabel(options:
            [
                (new TestOptionElement(new RectangleF(10f, 20f, 30f, 40f)), "Stormcaller Runes III"),
                (new TestOptionElement(new RectangleF(50f, 20f, 30f, 40f)), "Blood Mist"),
                (new TestOptionElement(new RectangleF(90f, 20f, 30f, 40f)), "Stalking Shade")
            ], beginButton: new TestOptionElement(new RectangleF(50f, 60f, 30f, 40f)));
            var service = CreateService(settings: CreateInitialUltimatumEnabledSettings(),
                performClick: (_, _, _) => clicks++, publishUltimatumDebug: events.Add,
                hasVisibleWaveRewardChest: () => true);

            service.TryClickPreferredModifier(label, Vector2.Zero).Should().BeFalse();
            clicks.Should().Be(0);
            events.Should().ContainSingle().Which.Stage.Should().Be("InitialWaveChestPending");
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(false, 0)]
        [DataRow(true, 1)]
        public void PoE2Selector_StopsWhenWaveChestAppearsBeforeChoiceOrConfirmation(bool afterChoice, int expectedClicks)
        {
            int clicks = 0;
            int checks = 0;
            var label = CreateUltimatumLabel(options:
            [
                (new TestOptionElement(new RectangleF(10f, 20f, 30f, 40f)), "Stormcaller Runes III"),
                (new TestOptionElement(new RectangleF(50f, 20f, 30f, 40f)), "Blood Mist"),
                (new TestOptionElement(new RectangleF(90f, 20f, 30f, 40f)), "Stalking Shade")
            ], beginButton: new TestOptionElement(new RectangleF(50f, 60f, 30f, 40f)));
            var service = CreateService(settings: CreateInitialUltimatumEnabledSettings(),
                performClick: (_, _, _) => clicks++,
                hasVisibleWaveRewardChest: () => afterChoice ? clicks > 0 : ++checks > 1);

            service.TryClickPreferredModifier(label, Vector2.Zero).Should().BeFalse();
            clicks.Should().Be(expectedClicks);
        }

        [TestMethod]
        [TestCategory("Regression")]
        [DataRow("Wager of Rarity", 0)]
        [DataRow("Wager of Rerolling", 1)]
        [DataRow("Wager of the Present", 2)]
        [DataRow("Wager of the Future", 0)]
        public void PoE2Selector_ProtectsPendingRewardsWhenWagerIsOffered(string wager, int slot)
        {
            int clicks = 0;
            List<UltimatumDebugEvent> events = [];
            string[] names = ["Stormcaller Runes III", "Blood Mist", "Stalking Shade"];
            names[slot] = wager;
            var label = CreateUltimatumLabel(options: names.Select((name, index) =>
                ((Element)new TestOptionElement(new RectangleF(10f + index * 40f, 20f, 30f, 40f)), name)).ToArray(),
                beginButton: new TestOptionElement(new RectangleF(50f, 60f, 30f, 40f)));
            var settings = CreateInitialUltimatumEnabledSettings();
            settings.ProtectUltimatumRewardsFromWagers.Value.Should().BeTrue();
            var service = CreateService(settings: settings, performClick: (_, _, _) => clicks++, publishUltimatumDebug: events.Add);

            service.TryClickPreferredModifier(label, Vector2.Zero).Should().BeFalse();
            clicks.Should().Be(0);
            events.Should().ContainSingle().Which.Stage.Should().Be("InitialRewardWager");
            events[0].Notes.Should().Contain(wager);
        }

        [TestMethod]
        [TestCategory("Regression")]
        [DataRow("Wager of Rarity", false)]
        [DataRow("Wager of Danger", true)]
        [DataRow("Wager of Upgrades", true)]
        public void PoE2Selector_SelectsWhenProtectionIsDisabledOrWagerIsNotProtected(string wager, bool protection)
        {
            int clicks = 0;
            var label = CreateUltimatumLabel(options:
            [
                (new TestOptionElement(new RectangleF(10f, 20f, 30f, 40f)), wager),
                (new TestOptionElement(new RectangleF(50f, 20f, 30f, 40f)), "Blood Mist"),
                (new TestOptionElement(new RectangleF(90f, 20f, 30f, 40f)), "Stalking Shade")
            ], beginButton: new TestOptionElement(new RectangleF(50f, 60f, 30f, 40f)));
            var settings = CreateInitialUltimatumEnabledSettings();
            settings.ProtectUltimatumRewardsFromWagers.Value = protection;
            var service = CreateService(settings: settings, performClick: (_, _, _) => clicks++);

            service.TryClickPreferredModifier(label, Vector2.Zero).Should().BeTrue();
            clicks.Should().Be(2);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PoE2Selector_DoesNotClickWhenAnyChoiceIsUnknown()
        {
            int clicks = 0;
            var label = CreateUltimatumLabel(options:
            [
                (new TestOptionElement(new RectangleF(10f, 20f, 30f, 40f)), "Stormcaller Runes III"),
                (new TestOptionElement(new RectangleF(50f, 20f, 30f, 40f)), "Unrecognised modifier"),
                (new TestOptionElement(new RectangleF(90f, 20f, 30f, 40f)), "Blood Mist")
            ], beginButton: new TestOptionElement(new RectangleF(50f, 60f, 30f, 40f)));
            var service = CreateService(settings: CreateInitialUltimatumEnabledSettings(),
                performClick: (_, _, _) => clicks++);

            service.TryClickPreferredModifier(label, Vector2.Zero).Should().BeFalse();
            clicks.Should().Be(0);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void PoE2Selector_DoesNotClickWhenChoiceIsKnownOnlyToPoe1()
        {
            int clicks = 0;
            var label = CreateUltimatumLabel(options:
            [
                (new TestOptionElement(new RectangleF(10f, 20f, 30f, 40f)), "Stormcaller Runes III"),
                (new TestOptionElement(new RectangleF(50f, 20f, 30f, 40f)), "Ruin III"),
                (new TestOptionElement(new RectangleF(90f, 20f, 30f, 40f)), "Blood Mist")
            ], beginButton: new TestOptionElement(new RectangleF(50f, 60f, 30f, 40f)));
            var service = CreateService(settings: CreateInitialUltimatumEnabledSettings(),
                performClick: (_, _, _) => clicks++);

            service.TryClickPreferredModifier(label, Vector2.Zero).Should().BeFalse();
            clicks.Should().Be(0);
        }
    }
}
