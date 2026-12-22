namespace ClickIt.Tests.Shared.Game;

[TestClass]
public class PricingLeagueReaderTests
{
    public sealed class DataProbe { public object? ServerData { get; set; } }
    public sealed class ServerProbe { public string? League { get; set; } }

    [TestMethod]
    [TestCategory("Regression")]
    public void ReadsTheFullLeagueNameWithoutRemovingHardcoreOrOtherWords()
    {
        var data = new DataProbe { ServerData = new ServerProbe { League = "Hardcore Test League" } };
        PricingLeagueReader.TryReadData(data, out string league).Should().BeTrue();
        league.Should().Be("Hardcore Test League");
    }

    [TestMethod]
    [TestCategory("EdgeCase")]
    public void MissingOrBlankServerLeagueIsUnavailable()
    {
        PricingLeagueReader.TryReadData(null, out _).Should().BeFalse();
        PricingLeagueReader.TryReadData(new DataProbe { ServerData = new ServerProbe { League = " " } }, out _).Should().BeFalse();
        PricingLeagueReader.TryReadData(new DataProbe { ServerData = new object() }, out _).Should().BeFalse();
    }
}
