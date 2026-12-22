namespace ClickIt.Tests.UI;

[TestClass]
public class PricingThresholdEditorTests
{
    [TestMethod]
    [TestCategory("Boundary")]
    public void CommitClampsAndRejectsUnavailableOrMalformedValues()
    {
        PricingThresholdEditor.TryParseAmount("100.129", 100.12m, out decimal clamped).Should().BeTrue();
        clamped.Should().Be(100.12m);
        PricingThresholdEditor.TryParseAmount("-2", 10m, out decimal zero).Should().BeTrue();
        zero.Should().Be(0m);
        PricingThresholdEditor.TryParseAmount("bad", 10m, out _).Should().BeFalse();
        PricingThresholdEditor.TryParseAmount("1", null, out _).Should().BeFalse();
    }
}
