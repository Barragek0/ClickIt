namespace ClickIt.Tests.Features.Labels.Application;

[TestClass]
public sealed class LazyModeSealedMonsterTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void OnlyAMonsterStillInsideItsMonolith_IsIgnored()
    {
        LazyModeBlockerService.IsSealedInMonolith(new Dictionary<GameStat, int> { [GameStat.MonsterInsideMonolith] = 1 }).Should().BeTrue();
        LazyModeBlockerService.IsSealedInMonolith(new Dictionary<GameStat, int> { [GameStat.MonsterInsideMonolith] = 0 }).Should().BeFalse("it was released");
        LazyModeBlockerService.IsSealedInMonolith(new Dictionary<GameStat, int>()).Should().BeFalse();
        LazyModeBlockerService.IsSealedInMonolith((IReadOnlyDictionary<GameStat, int>?)null).Should().BeFalse();
    }
}
