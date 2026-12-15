namespace ClickIt.Features.Blight.Strategy;

internal sealed class LockdownArcStrategy : IBlightTowerStrategy
{
    private static readonly TowerBuildRule[] s_rules = LockdownStrategyRules.Create(static () => TowerStrategyBuilder.CreateRule()
        .SetTower(BlightTowerType.ShockNova)
        .SetPriority(TowerBuildPriority.High)
        .SetMaxUpgradeLevel(4)
        .SetSpecialization(TowerSpecialization.ArcTower)
        .PreferCloseFoundationToPump()
        .AlwaysUpgradeBeforeBuildingNew()
        .Build());

    public string Name => "Empowered Lockdown + Arc";
    public bool UsesPhasedLockdown => true;
    public string Description =>
        "Rules in order of priority:\n" +
        "-> Builds Tier 1 Chilling and Seismic Towers where effective.\n" +
        "-> Rushes support and upgrades for the control tower on immune lanes.\n" +
        "-> Upgrades Chilling, then Seismic to Tier 3 on ordinary lanes.\n" +
        "-> Builds and upgrades Empowering Towers to support both control types.\n" +
        "-> Covers every lane segment with Arc Towers, closest foundations to the pump first.\n\n" +
        "Recommended ring anoints:\n" +
        "- Silver + Opalescent -> Chilling Tower (Chilling Beams)\n" +
        "- Silver + Clear -> Arc Tower (+1 repeat)";
    public IReadOnlyList<TowerBuildRule> Rules => s_rules;

    public TowerBuildRule? GetRule(BlightTowerType type)
        => s_rules.AsValueEnumerable().Where(rule => rule.TowerType == type)
            .Select(static rule => (TowerBuildRule?)rule).FirstOrDefault();
}
