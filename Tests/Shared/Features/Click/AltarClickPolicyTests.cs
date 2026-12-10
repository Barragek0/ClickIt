namespace ClickIt.Tests.Features.Click
{
    [TestClass]
    public class AltarClickPolicyTests
    {
        [DataTestMethod]
        [TestCategory("Settings")]
        [DataRow(AltarType.EaterOfWorlds, true, false, true)]
        [DataRow(AltarType.EaterOfWorlds, false, true, false)]
        [DataRow(AltarType.SearingExarch, false, true, true)]
        [DataRow(AltarType.SearingExarch, true, false, false)]
        [DataRow(AltarType.Unknown, true, true, false)]
        public void IsEnabledForType_UsesOnlyTheMatchingAltarToggle(AltarType type, bool eater, bool exarch, bool expected)
            => AltarClickPolicy.IsEnabledForType(type, eater, exarch).Should().Be(expected);

        [TestMethod]
        public void ShouldEvaluateAltarScan_ReturnsTrue_WhenEitherAltarTypeEnabled()
        {
            AltarClickPolicy.ShouldEvaluateAltarScan(clickEaterEnabled: true, clickExarchEnabled: false).Should().BeTrue();
            AltarClickPolicy.ShouldEvaluateAltarScan(clickEaterEnabled: false, clickExarchEnabled: true).Should().BeTrue();
            AltarClickPolicy.ShouldEvaluateAltarScan(clickEaterEnabled: true, clickExarchEnabled: true).Should().BeTrue();
            AltarClickPolicy.ShouldEvaluateAltarScan(clickEaterEnabled: false, clickExarchEnabled: false).Should().BeFalse();
        }

        [TestMethod]
        public void AreBothAltarOptionsActionable_RequiresBothVisibleAndClickable()
        {
            AltarClickPolicy.AreBothAltarOptionsActionable(topVisibleAndClickable: true, bottomVisibleAndClickable: true).Should().BeTrue();
            AltarClickPolicy.AreBothAltarOptionsActionable(topVisibleAndClickable: true, bottomVisibleAndClickable: false).Should().BeFalse();
            AltarClickPolicy.AreBothAltarOptionsActionable(topVisibleAndClickable: false, bottomVisibleAndClickable: true).Should().BeFalse();
            AltarClickPolicy.AreBothAltarOptionsActionable(topVisibleAndClickable: false, bottomVisibleAndClickable: false).Should().BeFalse();
        }
    }
}
