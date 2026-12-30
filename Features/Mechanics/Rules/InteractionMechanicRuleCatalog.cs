namespace ClickIt.Features.Mechanics.Rules
{
    internal readonly record struct InteractionRuleContext(
        ClickSettings Settings,
        string Path,
        LabelOnGround Label,
        GameController? GameController,
        InventoryInteractionPolicy InventoryInteractionPolicy,
        bool SuppressSanctum = false);

    internal static class InteractionMechanicRuleCatalog
    {
        private static readonly Func<InteractionRuleContext, string?>[] OrderedRules =
        [
            static ctx => (MechanicClassifier.IsHarvestBossSeedPath(ctx.Path)
                ? ctx.Settings.HarvestBossSeeds
                : ctx.Settings.ClickHarvest && MechanicClassifier.IsHarvestPath(ctx.Path))
                ? MechanicIds.Harvest : null,
            static ctx => ctx.Settings.ClickSulphite && ctx.Path.Contains(Constants.DelveMineral, StringComparison.OrdinalIgnoreCase)
                ? MechanicIds.DelveSulphiteVeins : null,
            static ctx => (ctx.Settings.StrongboxClickMetadata?.Count ?? 0) > 0
                && MechanicClassifier.ShouldClickStrongbox(ctx.Settings, ctx.Path, ctx.Label)
                    ? MechanicIds.Strongboxes : null,
            static ctx => HostGame.IsPoE2 && ctx.Settings.ClickLevers && MechanicClassifier.IsSanctumLeverPath(ctx.Path)
                ? MechanicIds.Levers : null,
            static ctx => !ctx.SuppressSanctum && ctx.Settings.ClickSanctum && ctx.Path.Contains("Sanctum", StringComparison.OrdinalIgnoreCase)
                && (!HostGame.IsPoE2 || !MechanicClassifier.IsSanctumLeverPath(ctx.Path))
                ? MechanicIds.Sanctum : null,
            static ctx => (ctx.Path.Contains(MechanicIds.BetrayalCorpseSculpturePath, StringComparison.OrdinalIgnoreCase)
                ? ctx.Settings.ClickBetrayalCorpseSculpture
                : ctx.Settings.ClickBetrayal && ctx.Path.Contains("BetrayalMakeChoice", StringComparison.OrdinalIgnoreCase))
                ? MechanicIds.Betrayal : null,
            static ctx => ctx.Settings.ClickBlightPump
                && ctx.Path.Contains("BlightPump", StringComparison.OrdinalIgnoreCase)
                    ? MechanicIds.Blight : null,
            static ctx => ctx.Settings.ClickAlvaTempleDoors
                && ctx.Path.Contains(Constants.ClosedDoorPast, StringComparison.OrdinalIgnoreCase)
                && ctx.InventoryInteractionPolicy.ShouldAllowClosedDoorPastMechanic(ctx.GameController)
                    ? MechanicIds.AlvaTempleDoors : null,
            static ctx => ctx.Settings.ClickLegionPillars
                && ctx.Path.Contains(Constants.LegionInitiator, StringComparison.OrdinalIgnoreCase)
                    ? MechanicIds.LegionPillars : null,
            static ctx => ctx.Settings.ClickBeyond && ctx.Path.Contains(MechanicIds.BeyondInitiatorPath, StringComparison.OrdinalIgnoreCase)
                ? MechanicIds.Beyond : null,
            static ctx => ctx.Settings.ClickSentinel && ctx.Path.Contains(MechanicIds.SentinelEncounterPath, StringComparison.OrdinalIgnoreCase)
                ? MechanicIds.Sentinel : null,
            static ctx => ctx.Settings.ClickFates && MechanicIds.IsFatesPath(ctx.Path)
                ? (MechanicIds.IsFatesBossPath(ctx.Path) ? MechanicIds.FatesBoss : MechanicIds.Fates) : null,
            static ctx => ctx.Settings.ClickMemories && ctx.Path.Contains(MechanicIds.BeginMemoryLinePath, StringComparison.OrdinalIgnoreCase)
                ? MechanicIds.Memories : null,
            static ctx => ctx.Settings.ClickAzurite
                && ctx.Path.Contains(Constants.AzuriteEncounterController, StringComparison.OrdinalIgnoreCase)
                    ? MechanicIds.DelveAzuriteVeins : null,
            static ctx => ctx.Settings.ClickAzuriteOnGround && MechanicIds.IsDelveAzuriteShardPath(ctx.Path)
                ? MechanicIds.DelveAzuriteOnGround : null,
            static ctx => ctx.Settings.ClickInitialUltimatum
                && Constants.IsUltimatumInteractablePath(ctx.Path)
                    ? MechanicIds.UltimatumInitialOverlay : null,
            static ctx => ctx.Settings.ClickUltimatumCursedCurrency
                && MechanicIds.IsUltimatumCursedCurrencyPath(ctx.Path)
                    ? MechanicIds.UltimatumCursedCurrency : null,
            static ctx => ctx.Settings.ClickDelveCrawler
                && MechanicIds.IsDelveCrawlerPath(ctx.Path)
                    ? MechanicIds.DelveCrawler : null,
            static ctx => ctx.Settings.ClickDelveSpawners
                && MechanicIds.IsIceCavesFossilPath(ctx.Path)
                    ? MechanicIds.IceCavesFossil : null,
            static ctx => ctx.Settings.ClickDelveSpawners
                && !ctx.Path.Contains(Constants.AzuriteEncounterController, StringComparison.OrdinalIgnoreCase)
                && (ctx.Path.Contains(Constants.DelveEncounter, StringComparison.OrdinalIgnoreCase)
                    || MechanicIds.IsTangledFossilInitiatorPath(ctx.Path))
                    ? MechanicIds.DelveEncounterInitiators : null,
            static ctx => ctx.Settings.ClickCrafting
                && ctx.Path.Contains("CraftingUnlocks", StringComparison.OrdinalIgnoreCase)
                    ? MechanicIds.CraftingRecipes : null,
            static ctx => ctx.Settings.ClickConquerorsWarProvisions
                && ctx.Path.Contains(MechanicIds.ConquerorsWarProvisionsPath, StringComparison.OrdinalIgnoreCase)
                    ? MechanicIds.Conquerors : null,
            static ctx => ctx.Settings.ClickConquerorsCorpse
                && ctx.Path.Contains(MechanicIds.ConquerorsCorpsePath, StringComparison.OrdinalIgnoreCase)
                    ? MechanicIds.Conquerors : null,
            static ctx => ctx.Settings.ClickVaalBeacon
                && ctx.Path.Contains(MechanicIds.VaalBeaconPath, StringComparison.OrdinalIgnoreCase)
                    ? MechanicIds.VaalBeacon : null,
            static ctx => ctx.Settings.ClickBreach
                && ctx.Path.Contains(Constants.Brequel, StringComparison.OrdinalIgnoreCase)
                    ? MechanicIds.BreachNodes : null,
        ];

        internal static string? TryResolve(
            ClickSettings settings,
            string path,
            LabelOnGround label,
            GameController? gameController,
            InventoryInteractionPolicy inventoryInteractionPolicy,
            bool suppressSanctum = false)
        {
            if (MechanicIds.IsSimulacrumEndMirrorPath(path))
                return HostGame.IsPoE2 && settings.ClickSimulacrumEndMirror ? MechanicIds.SimulacrumEndMirror : null;
            int escalation = HostGame.IsPoE2 ? MechanicIds.GetSimulacrumEscalationChoice(path) : 0;
            if (escalation != 0)
                return escalation == settings.SimulacrumEscalationChoice ? MechanicIds.SimulacrumEscalation : null;
            if (MechanicIds.IsSimulacrumPath(path))
                return settings.ClickSimulacrum ? MechanicIds.Simulacrum : null;

            InteractionRuleContext context = new(settings, path, label, gameController, inventoryInteractionPolicy, suppressSanctum);
            for (int i = 0; i < OrderedRules.Length; i++)
            {
                string? mechanicId = OrderedRules[i](context);
                if (!string.IsNullOrWhiteSpace(mechanicId))
                    return mechanicId;
            }

            return null;
        }
    }
}
