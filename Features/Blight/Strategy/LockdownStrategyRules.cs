namespace ClickIt.Features.Blight.Strategy;

internal static class LockdownStrategyRules
{
    internal static TowerBuildRule[] Create(Func<TowerBuildRule> damageRuleFactory) =>
    [
        TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Chilling)
            .SetPriority(TowerBuildPriority.Critical)
            .SetMaxUpgradeLevel(3)
            .TreatAsCoverageTower()
            .PreferCloseFoundationToPump()
            .UpgradeOnlyWhenNeededForCoverage()
            .UpgradeBeforeMovingOntoLowerPriority(),
        TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Seismic)
            .SetPriority(TowerBuildPriority.Critical)
            .SetMaxUpgradeLevel(3)
            .TreatAsCoverageTower()
            .PreferCloseFoundationToPump()
            .UpgradeOnlyWhenNeededForCoverage()
            .UpgradeBeforeMovingOntoLowerPriority(),
        damageRuleFactory(),
        TowerStrategyBuilder.CreateRule()
            .SetTower(BlightTowerType.Empowering)
            .SetPriority(TowerBuildPriority.High)
            .SetMaxUpgradeLevel(3)
            .AlwaysUpgradeBeforeBuildingNew()
            .BuildUntilTowersAreEmpowered(BlightTowerType.Seismic, BlightTowerType.Chilling),
    ];
}
