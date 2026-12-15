namespace ClickIt.Tests.Features.Altars
{
    [TestClass]
    public class AltarComponentStoreTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void AltarKey_PreservesFourModifierSectionsAndEmptySlots()
        {
            var top = TestBuilders.BuildSecondary(["top-up"], ["top-down"]);
            var bottom = TestBuilders.BuildSecondary(["bottom-up"], ["bottom-down"]);
            var altar = TestBuilders.BuildPrimary(top, bottom);
            var build = typeof(AltarComponentStore).GetMethod("BuildAltarKey", BindingFlags.Static | BindingFlags.NonPublic)!;

            string key = (string)build.Invoke(null, [altar])!;
            string[] sections = key.Split('|');

            sections.Should().HaveCount(32);
            sections[0].Should().Be("top-up");
            sections[8].Should().Be("top-down");
            sections[16].Should().Be("bottom-up");
            sections[24].Should().Be("bottom-down");
            sections.Count(static section => section.Length == 0).Should().Be(28);
        }

        [TestMethod]
        public void AddDuplicateKeyComponent_RefreshesTrackedComponentElementReferences()
        {
            var store = new AltarComponentStore();

            PrimaryAltarComponent first = TestBuilders.BuildPrimary();
            store.Add(first).Should().BeTrue();

            PrimaryAltarComponent refreshed = TestBuilders.BuildPrimary();
            store.Add(refreshed).Should().BeFalse();

            first.TopMods.Should().BeSameAs(refreshed.TopMods);
            first.BottomMods.Should().BeSameAs(refreshed.BottomMods);
            first.TopButton.Should().BeSameAs(refreshed.TopButton);
            first.BottomButton.Should().BeSameAs(refreshed.BottomButton);
        }
    }
}
