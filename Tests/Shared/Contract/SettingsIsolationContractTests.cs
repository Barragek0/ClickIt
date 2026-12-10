namespace ClickIt.Tests.Platforms.Contract
{
    [TestClass]
    public class SettingsIsolationContractTests
    {
        [TestMethod]
        [TestCategory("Settings")]
        public void IndependentOrdinaryFixtures_MigrateReloadAndResetWithoutCrossWriting()
        {
            string directory = Path.Combine(Path.GetTempPath(), "ClickItSettingsIsolation_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string firstPath = Path.Combine(directory, "first.json");
            string secondPath = Path.Combine(directory, "second.json");
            try
            {
                // Disposable selected-host settings instances. Actual selected-host
                // native schema compatibility is checked in the isolated probes.
                var first = new ClickItSettings();
                first.DebugMode.Value = true;
                first.LogMessages.Value = true;
                first.AlertSoundVolume.Value = 17;
                var second = new ClickItSettings();
                second.DebugMode.Value = false;
                second.LogMessages.Value = true;
                second.AlertSoundVolume.Value = 39;

                File.WriteAllText(firstPath, JsonConvert.SerializeObject(first));
                File.WriteAllText(secondPath, JsonConvert.SerializeObject(second));
                byte[] secondBefore = File.ReadAllBytes(secondPath);
                var restoredFirst = JsonConvert.DeserializeObject<ClickItSettings>(File.ReadAllText(firstPath))!;
                var restoredSecond = JsonConvert.DeserializeObject<ClickItSettings>(File.ReadAllText(secondPath))!;

                restoredFirst.DebugMode.Value.Should().BeTrue();
                restoredFirst.LogMessages.Value.Should().BeTrue();
                restoredFirst.AlertSoundVolume.Value.Should().Be(17);
                restoredSecond.DebugMode.Value.Should().BeFalse();
                restoredSecond.LogMessages.Value.Should().BeTrue();
                restoredSecond.AlertSoundVolume.Value.Should().Be(39);
                restoredFirst.LogMessages.Should().NotBeSameAs(restoredSecond.LogMessages);

                // Simulate resetting only the ordinary diagnostics section of
                // this disposable fixture, not a production reset action.
                var defaults = new ClickItSettings();
                restoredFirst.DebugMode.Value = defaults.DebugMode.Value;
                restoredFirst.LogMessages.Value = defaults.LogMessages.Value;
                File.WriteAllText(firstPath, JsonConvert.SerializeObject(restoredFirst));

                var resetFirst = JsonConvert.DeserializeObject<ClickItSettings>(File.ReadAllText(firstPath))!;
                resetFirst.DebugMode.Value.Should().BeFalse();
                resetFirst.LogMessages.Value.Should().BeFalse();
                resetFirst.AlertSoundVolume.Value.Should().Be(17);
                File.ReadAllBytes(secondPath).Should().Equal(secondBefore);
                restoredSecond.LogMessages.Value.Should().BeTrue();
                restoredSecond.AlertSoundVolume.Value.Should().Be(39);
            }
            finally
            {
                File.Delete(firstPath);
                File.Delete(secondPath);
                Directory.Delete(directory);
            }
        }
    }
}
