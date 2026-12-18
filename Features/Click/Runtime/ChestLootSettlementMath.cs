namespace ClickIt.Features.Click.Runtime
{
    internal static class ChestLootSettlementMath
    {
        internal const string HeistChestSettleMechanicId = "heist-chests";

        internal const int DefaultInitialDelayMs = 500;
        internal const int DefaultPollIntervalMs = 100;
        internal const int DefaultQuietWindowMs = 500;

        private static readonly HashSet<string> PostChestLootSettlementTimingMechanicIds =
            new(StringComparer.OrdinalIgnoreCase)
            {
                MechanicIds.BasicChests,
                MechanicIds.LeagueChests,
                HeistChestSettleMechanicId,
            };

        internal static LabelOnGround? FindPendingChestLabel(IReadOnlyList<LabelOnGround>? allLabels, long itemAddress, long labelAddress)
        {
            if (allLabels == null || allLabels.Count == 0)
                return null;

            for (int i = 0; i < allLabels.Count; i++)
            {
                LabelOnGround? label = allLabels[i];
                if (label == null)
                    continue;

                long currentItemAddress = TryReadLabelMemberAddress(label, DynamicAccessProfiles.ItemOnGround);
                long currentLabelAddress = TryReadLabelMemberAddress(label, DynamicAccessProfiles.Label);
                if ((itemAddress != 0 && currentItemAddress == itemAddress)
                    || (labelAddress != 0 && currentLabelAddress == labelAddress))
                    return label;

            }

            return null;
        }

        private static long TryReadLabelMemberAddress(LabelOnGround label, IDynamicMemberReaderProfile profile)
            => DynamicAccess.TryGetDynamicValue(label, profile, out object? rawMember)
                ? TryReadAddress(rawMember)
                : 0;

        private static long TryReadAddress(object? source)
            => source != null
                && DynamicAccess.TryGetDynamicValue(source, DynamicAccessProfiles.Address, out object? raw)
                && raw is long address
                ? address
                : 0;

        internal static void SeedKnownGroundItemAddresses(HashSet<long> knownAddresses, IReadOnlySet<long>? snapshot)
        {
            knownAddresses.Clear();
            _ = MergeNewGroundItemAddresses(knownAddresses, snapshot);
        }

        internal static bool MergeNewGroundItemAddresses(HashSet<long> knownAddresses, IReadOnlySet<long>? snapshot)
        {
            if (snapshot == null || snapshot.Count == 0)
                return false;

            bool addedAny = false;
            foreach (long address in snapshot)
            {
                if (address == 0)
                    continue;
                if (knownAddresses.Add(address))
                    addedAny = true;
            }

            return addedAny;
        }

        internal static bool IsMechanicEligibleForNearbyChestLootSettlementBypass(string? mechanicId)
            => !string.IsNullOrWhiteSpace(mechanicId) && MechanicIds.GetFallbackTier(mechanicId) == 0;

        internal static bool IsWithinNearbyChestLootSettlementBypassDistance(Vector2 sourceGridPos, Vector2 entityGridPos, int maxDistance)
        {
            if (maxDistance < 0)
                return false;

            float maxDistanceSq = maxDistance * maxDistance;
            float distanceSq = CoordinateSpace.DistanceSquared(sourceGridPos, entityGridPos);
            return distanceSq <= maxDistanceSq;
        }

        internal static bool TryGetEntityGridPosition(Entity? entity, out Vector2 gridPos)
        {
            gridPos = default;
            if (entity == null || !entity.IsValid)
                return false;

            NumericsVector2 grid = entity.GetClickItGridPosition();
            gridPos = new Vector2(grid.X, grid.Y);
            return true;
        }

        internal static bool ShouldWaitForChestLootSettlement(string? mechanicId, bool waitAfterOpeningChests)
            => waitAfterOpeningChests
               && mechanicId != null
               && PostChestLootSettlementTimingMechanicIds.Contains(mechanicId);

        internal static string? ResolveChestLootSettlementMechanicIdForOpenedLabel(
            string? mechanicId,
            string? entityPath,
            string? entityRenderName)
        {
            if (!IsLeagueChestMechanic(mechanicId))
                return mechanicId;

            return IsHeistChestPath(entityPath) || IsHeistChestRenderName(entityRenderName)
                ? HeistChestSettleMechanicId
                : MechanicIds.LeagueChests;
        }

        internal static ChestLootSettlementTiming ResolvePostChestLootSettlementTimingSettings(
            string? mechanicId,
            in ChestLootSettlementTimingOptions options)
        {
            if (mechanicId != null && PostChestLootSettlementTimingMechanicIds.Contains(mechanicId))
                return NormalizeChestLootSettlementTiming(options.Shared);

            return new ChestLootSettlementTiming(
                DefaultInitialDelayMs,
                DefaultPollIntervalMs,
                DefaultQuietWindowMs);
        }

        internal static bool ShouldContinueChestOpenRetries(bool pendingChestOpenConfirmationActive, bool chestLabelVisible)
            => pendingChestOpenConfirmationActive && chestLabelVisible;

        internal static bool ShouldStartChestLootSettlementAfterClick(bool pendingChestOpenConfirmationActive, bool chestLabelVisible)
            => pendingChestOpenConfirmationActive && !chestLabelVisible;

        internal static bool IsChestLootSettlementQuietPeriodElapsed(
            long now,
            long lastNewGroundItemTimestampMs,
            int quietWindowMs,
            out long remainingMs)
        {
            if (quietWindowMs <= 0)
            {
                remainingMs = 0;
                return true;
            }

            if (lastNewGroundItemTimestampMs <= 0)
            {
                remainingMs = quietWindowMs;
                return false;
            }

            long elapsed = SystemMath.Max(0, now - lastNewGroundItemTimestampMs);
            if (elapsed >= quietWindowMs)
            {
                remainingMs = 0;
                return true;
            }

            remainingMs = quietWindowMs - elapsed;
            return false;
        }

        private static bool IsHeistChestPath(string? entityPath)
            => !string.IsNullOrWhiteSpace(entityPath)
               && entityPath.Contains("/LeagueHeist/", StringComparison.OrdinalIgnoreCase);

        private static bool IsLeagueChestMechanic(string? mechanicId)
            => string.Equals(mechanicId, MechanicIds.LeagueChests, StringComparison.OrdinalIgnoreCase)
               || string.Equals(mechanicId, MechanicIds.MirageGoldenDjinnCache, StringComparison.OrdinalIgnoreCase)
               || string.Equals(mechanicId, MechanicIds.MirageSilverDjinnCache, StringComparison.OrdinalIgnoreCase)
               || string.Equals(mechanicId, MechanicIds.MirageBronzeDjinnCache, StringComparison.OrdinalIgnoreCase)
               || string.Equals(mechanicId, MechanicIds.HeistSecureLocker, StringComparison.OrdinalIgnoreCase)
               || string.Equals(mechanicId, MechanicIds.HeistSecureRepository, StringComparison.OrdinalIgnoreCase)
               || string.Equals(mechanicId, MechanicIds.BlightCyst, StringComparison.OrdinalIgnoreCase)
               || string.Equals(mechanicId, MechanicIds.BreachGraspingCoffers, StringComparison.OrdinalIgnoreCase)
               || (HostGame.IsPoE2 && (string.Equals(mechanicId, MechanicIds.AbyssChests, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(mechanicId, MechanicIds.AbyssFinalDepthsChests, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(mechanicId, MechanicIds.AbyssWeaponChests, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(mechanicId, MechanicIds.AbyssGenericChests, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(mechanicId, MechanicIds.AbyssArmourChests, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(mechanicId, MechanicIds.AbyssCurrencyChests, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(mechanicId, MechanicIds.AbyssJewelleryChests, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(mechanicId, MechanicIds.ExpeditionChests, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(mechanicId, MechanicIds.ExpeditionBetterCurrencyChests, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(mechanicId, MechanicIds.ExpeditionCurrencyChests, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(mechanicId, MechanicIds.ExpeditionUniqueChests, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(mechanicId, MechanicIds.ExpeditionGenericChests, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(mechanicId, MechanicIds.ExpeditionOtherChests, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(mechanicId, MechanicIds.SekhemasCaches, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(mechanicId, MechanicIds.ConquerorsChests, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(mechanicId, MechanicIds.ConquerorsSmallChests, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(mechanicId, MechanicIds.ConquerorsTreasuryChests, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(mechanicId, MechanicIds.SanctumBasicChests, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(mechanicId, MechanicIds.UltimatumWaveRewardChest, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(mechanicId, MechanicIds.ConquerorsSpoilsChests, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(mechanicId, MechanicIds.ConquerorsGoldCoffers, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(mechanicId, MechanicIds.VaalBeaconChests, StringComparison.OrdinalIgnoreCase)))
               || string.Equals(mechanicId, MechanicIds.DelveResonatorStash, StringComparison.OrdinalIgnoreCase)
               || string.Equals(mechanicId, MechanicIds.DelveFossil, StringComparison.OrdinalIgnoreCase)
               || string.Equals(mechanicId, MechanicIds.DelveEssence, StringComparison.OrdinalIgnoreCase)
               || string.Equals(mechanicId, MechanicIds.DelveMaps, StringComparison.OrdinalIgnoreCase)
               || string.Equals(mechanicId, MechanicIds.DelveFlareChests, StringComparison.OrdinalIgnoreCase)
               || string.Equals(mechanicId, MechanicIds.DelveDynamiteChests, StringComparison.OrdinalIgnoreCase)
               || string.Equals(mechanicId, MechanicIds.DelveSpecialArmour, StringComparison.OrdinalIgnoreCase)
               || string.Equals(mechanicId, MechanicIds.DelveSpecialWeapon, StringComparison.OrdinalIgnoreCase)
               || string.Equals(mechanicId, MechanicIds.DelveSpecialTrinket, StringComparison.OrdinalIgnoreCase)
               || string.Equals(mechanicId, MechanicIds.DelveCurrency, StringComparison.OrdinalIgnoreCase)
               || string.Equals(mechanicId, MechanicIds.DelveFallbackJewellery, StringComparison.OrdinalIgnoreCase)
               || string.Equals(mechanicId, MechanicIds.DelveFallbackArmour, StringComparison.OrdinalIgnoreCase)
               || string.Equals(mechanicId, MechanicIds.DelveFallbackWeapons, StringComparison.OrdinalIgnoreCase)
               || string.Equals(mechanicId, MechanicIds.SynthesisSynthesisedStash, StringComparison.OrdinalIgnoreCase);

        private static bool IsHeistChestRenderName(string? entityRenderName)
            => !string.IsNullOrWhiteSpace(entityRenderName)
               && (entityRenderName.Contains("Secure Locker", StringComparison.OrdinalIgnoreCase)
                   || entityRenderName.Contains("Secure Repository", StringComparison.OrdinalIgnoreCase));

        private static ChestLootSettlementTiming NormalizeChestLootSettlementTiming(in ChestLootSettlementTiming timing)
            => new(
                SystemMath.Max(0, timing.InitialDelayMs),
                SystemMath.Max(1, timing.PollIntervalMs),
                SystemMath.Max(0, timing.QuietWindowMs));
    }
}
