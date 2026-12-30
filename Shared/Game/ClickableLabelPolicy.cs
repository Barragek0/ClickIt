namespace ClickIt.Shared.Game
{
    internal static class ClickableLabelPolicy
    {
        internal const string EssenceImprisonmentText = "The monster is imprisoned by powerful Essences.";

        internal static bool IsValidEntityTypeCore(EntityType type, string? path, bool chestOpenOnDamage)
        {
            string resolvedPath = path ?? string.Empty;
            if (type == EntityType.WorldItem)
                return true;
            if (type == EntityType.AreaTransition)
                return true;
            if (resolvedPath.Contains("AreaTransition"))
                return true;
            if (type == EntityType.Chest && !chestOpenOnDamage)
                return true;
            return false;
        }

        internal static bool IsValidClickableLabelCore(bool labelNotNull, bool itemNotNull, bool isVisible, bool labelElementValid, bool inClickableArea, EntityType type, string? path, bool chestOpenOnDamage, bool hasEssenceImprisonment)
        {
            if (!labelNotNull || !itemNotNull || !isVisible || !labelElementValid)
                return false;

            string resolvedPath = path ?? string.Empty;
            if (!inClickableArea)
                return false;

            if (IsValidEntityTypeCore(type, path, chestOpenOnDamage))
                return true;
            if (!string.IsNullOrEmpty(path) && IsPathForClickableObject(path))
                return true;
            if (hasEssenceImprisonment)
                return true;
            return false;
        }

        /// <summary>
        /// Lightweight label validity check used by the label cache factory.
        /// Verifies the label has a visible element, an associated entity, and a
        /// valid item entity so stale removed ground items leave the shared list.
        /// Does NOT check clickable-area, entity-type, or path matching - those
        /// decisions belong to downstream consumers.
        /// </summary>
        public static bool IsBasicLabelValid(LabelOnGround label)
        {
            return label != null
                && DynamicAccess.TryGetLabelItemOnGround(label, out Entity? item)
                && DynamicAccess.TryReadBool(item, DynamicAccessProfiles.IsValid, out bool itemIsValid)
                && itemIsValid
                && DynamicAccess.TryReadBool(label, DynamicAccessProfiles.IsVisible, out bool isVisible)
                && isVisible
                && IsLabelElementValid(label);
        }

        public static bool IsValidClickableLabel(LabelOnGround label, Func<Vector2, bool> pointIsInClickableArea)
        {
            if (label == null
                || !DynamicAccess.TryGetLabelItemOnGround(label, out Entity? item)
                || item is null
                || !DynamicAccess.TryReadBool(label, DynamicAccessProfiles.IsVisible, out bool isVisible)
                || !isVisible
                || !IsLabelElementValid(label))
                return false;

            string path = DynamicAccess.TryReadString(item, DynamicAccessProfiles.Path, out string resolvedPath)
                ? resolvedPath
                : string.Empty;
            if (!IsLabelInClickableArea(label, pointIsInClickableArea))
                return false;

            return IsValidEntityType(item)
                || IsValidEntityPath(item)
                || HasEssenceImprisonmentText(label);
        }

        public static bool IsValidEntityPath(Entity item)
            => IsValidEntityPath((object?)item);

        private static bool IsValidEntityPath(object? item)
            => DynamicAccess.TryReadString(item, DynamicAccessProfiles.Path, out string path)
                && IsValidEntityPathCore(path);

        internal static bool IsValidEntityPathCore(string? path)
        {
            string value = path ?? string.Empty;
            if (string.IsNullOrEmpty(value))
                return false;

            return IsPathForClickableObject(value);
        }

        public static bool IsPathForClickableObject(string path)
        {
            return path.Contains(Constants.DelveMineral)
                || (HostGame.IsPoE2 && (MechanicIds.IsSimulacrumPath(path) || MechanicIds.IsSimulacrumEndMirrorPath(path) || MechanicIds.GetSimulacrumEscalationChoice(path) != 0))
                || path.Contains(Constants.DelveEncounter)
                || path.Contains(Constants.AzuriteEncounterController)
                  || path.Contains("Harvest/Objects/HarvestEncounterTree", StringComparison.OrdinalIgnoreCase)
                || (HostGame.IsPoE2 && (MechanicClassifier.IsAbyssDoorPath(path) || MechanicClassifier.IsTreasuryDoorPath(path)))
                || (HostGame.IsPoE2 && path.Contains(Constants.Sanctum, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.VaalBeaconPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.SummoningCirclesPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.SetAblazePath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.GrelwoodRunicSealPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.TombOfTheConsortChestPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.CemeteryOfTheEternalsSarcophagusPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.OghamFarmlandsLuteBoxPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.ManorRampartsBodyPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.VastiriOutskirtsChestPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.TraitorsPassageBellChestPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.TitanGrottoSwordPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.DesharFallenDekharaPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.SpiresOfDesharSistersPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.IsleOfKinFlayedSailerPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.KedgeBayDeadMansChestPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.WhakapanuPetrifiedPiratePath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.ShrikeIslandCorpseNestPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.ShrikeIslandImpaledKaruiPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.HeartOfTheTribeChestPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.SingingCavernsBeckoningClamPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.HallsOfTheDeadTotemPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && MechanicClassifier.IsArastasBellsPath(path))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.ExcavationChestPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.OriathHarbourChestPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.PlazaOfPatronsChestPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.TheUndercroftChestsPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && MechanicClassifier.IsSlumsOfTheopolisChestPath(path))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.CisternsChestPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.HallowedTombsPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.GardensOfCeciliaMazeChestsPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.FallenEstatesPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.HighTemplarGemChestPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.HighTemplarCurrencyPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && MechanicClassifier.IsCradleOfTheNineChestPath(path))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.ProcessionHallPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && MechanicClassifier.IsNobleTerracesBellPath(path))
                || (HostGame.IsPoE2 && MechanicClassifier.IsSquareOfTheSaviourPath(path))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.LumeriusLootPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.TheBeastLootPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.ExpeditionEncounterPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.StoneAltarPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.PrecursorRelayPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.PrecursorBeaconPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.CorruptedPrecursorBeaconPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.VesselOfEstazuntiPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.EndsWith(MechanicIds.TemporalTetherPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.EndsWith(MechanicIds.DraiochtHengestonePath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.RunicSealPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.EzomyteMegalithRocksPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.EzomyteMegalithEmpoweredRunePath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.DeliriumGrandMirrorPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.BallistaPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && MechanicClassifier.IsCampaignStrongboxPath(path))
                || (HostGame.IsPoE2 && MechanicClassifier.IsAbandonedPrisonLeverPath(path))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.AbandonedPrisonRiotArmamentsPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.JourneysEndExplodingChestsPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.IsleOfKinBeastPenPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.IsleOfKinRhoaPenPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.UtzaalGoldenIdolPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.AggoratExceptionalIdolPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.AggoratElegantIdolPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.AggoratExquisiteIdolPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && MechanicClassifier.IsPoE2AdditionalLeverPath(path))
                || (HostGame.IsPoE2 && path.Contains("Doors/BrutalistDoor", StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains("Objects/DoorRandom", StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains("Objects/ChapelDoor", StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains("Objects/TemplesDoor", StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.UltimatumEntrancePedestalPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.UltimatumCorruptionTrialPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.UltimatumSoulCoresPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.UltimatumTrialRewardsPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.ConquerorsCorpsePath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && path.Contains(MechanicIds.ConquerorsWarProvisionsPath, StringComparison.OrdinalIgnoreCase))
                || (HostGame.IsPoE2 && MechanicClassifier.IsConquerorsGoldCoffersPath(path))
                || path.Contains(MechanicIds.BeyondInitiatorPath, StringComparison.OrdinalIgnoreCase)
                || path.Contains(MechanicIds.SentinelEncounterPath, StringComparison.OrdinalIgnoreCase)
                || MechanicIds.IsFatesPath(path)
                || path.Contains("Leagues/Harvest/Objects/BossSeed", StringComparison.OrdinalIgnoreCase)
                || path.Contains(Constants.CleansingFireAltar)
                || path.Contains(Constants.TangleAltar)
                || path.Contains(Constants.CraftingUnlocks)
                || path.Contains(Constants.Brequel)
                || path.Contains(Constants.CrimsonIron)
                || path.Contains(Constants.CopperAltar)
                || path.Contains(Constants.PetrifiedWood)
                || path.Contains(Constants.Bismuth)
                || path.Contains(Constants.MiscellaneousObjectsLights)
                || path.Contains(Constants.MiscellaneousObjectsDoor)
                  || IsHeistDoorPath(path)
                || path.Contains(Constants.HeistDoorBasic)
                || path.Contains(Constants.HeistHazards)
                || path.Contains(Constants.ClosedDoorPast)
                || path.Contains(Constants.LegionInitiator)
                || path.Contains(Constants.DarkShrine)
                || path.Contains(Constants.Sanctum)
                || path.Contains(Constants.BetrayalMakeChoice)
                || path.Contains(MechanicIds.BetrayalCorpseSculpturePath, StringComparison.OrdinalIgnoreCase)
                || path.Contains(Constants.BlightPump)
                || path.Contains(Constants.BlightFoundation)
                || (HostGame.IsPoE2 ? Constants.IsUltimatumInteractablePath(path) : path.Contains(Constants.UltimatumChallengeInteractablePath))
                || path.Contains(Constants.SwitchOnce)
                || path.Contains(Constants.RitualPath);
        }

        public static bool HasEssenceImprisonmentText(LabelOnGround label)
            => LabelElementSearch.TryGetLabelAdapter(label, out IElementAdapter? adapter)
                && LabelElementSearch.GetElementByStringCore(adapter, EssenceImprisonmentText) != null;

        public static bool IsLabelElementValid(LabelOnGround label)
        {
            return LabelGeometry.TryGetLabelRect(label, out _)
                   && TryGetLabelRoot(label, out object? root)
                   && DynamicAccess.TryReadBool(root, DynamicAccessProfiles.IsVisible, out bool isVisible)
                   && isVisible;
        }

        public static bool IsLabelInClickableArea(LabelOnGround label, Func<Vector2, bool> pointIsInClickableArea)
        {
            return LabelGeometry.TryGetLabelRect(label, out RectangleF rect)
                && HasClickablePoint(rect, pointIsInClickableArea);
        }

        public static bool IsValidEntityType(Entity item)
        {
            return IsValidEntityType((object?)item);
        }

        private static bool IsValidEntityType(object? item)
        {
            EntityType type = ResolveEntityType(item);
            string path = DynamicAccess.TryReadString(item, DynamicAccessProfiles.Path, out string resolvedPath)
                ? resolvedPath
                : string.Empty;
            return type == EntityType.WorldItem
                   || type == EntityType.AreaTransition
                   || path.Contains("AreaTransition")
                   || (type == EntityType.Chest && !TryGetChestOpenOnDamage(item));
        }

        private static bool HasClickablePoint(RectangleF rect, Func<Vector2, bool> pointIsInClickableArea)
        {
            if (pointIsInClickableArea(rect.Center))
                return true;

            const int cols = 7;
            const int rows = 5;
            float stepX = rect.Width / cols;
            float stepY = rect.Height / rows;

            for (int y = 0; y < rows; y++)
            {
                float sampleY = rect.Top + ((y + 0.5f) * stepY);
                for (int x = 0; x < cols; x++)
                {
                    float sampleX = rect.Left + ((x + 0.5f) * stepX);
                    if (pointIsInClickableArea(new Vector2(sampleX, sampleY)))
                        return true;
                }
            }

            return false;
        }

        private static bool IsHeistDoorPath(string path)
            => !string.IsNullOrWhiteSpace(path)
               && path.Contains("Heist/Objects/Level/Door", StringComparison.OrdinalIgnoreCase)
               && !path.Contains(Constants.HeistDoorBasic, StringComparison.OrdinalIgnoreCase);

        private static bool TryGetLabelRoot(LabelOnGround? label, out object? root)
        {
            return DynamicAccess.TryGetDynamicValue(label, DynamicAccessProfiles.Label, out root)
                && root != null;
        }

        private static EntityType ResolveEntityType(object? item)
        {
            if (!DynamicAccess.TryGetDynamicValue(item, DynamicAccessProfiles.Type, out object? rawType)
                || rawType == null)
                return EntityType.WorldItem;

            return rawType switch
            {
                EntityType entityType => entityType,
                int entityTypeValue => (EntityType)entityTypeValue,
                _ => EntityType.WorldItem,
            };
        }

        private static bool TryGetChestOpenOnDamage(object? item)
        {
            return DynamicAccess.TryGetComponent(item, out Chest? rawChest)
                && rawChest != null
                && DynamicAccess.TryReadBool(rawChest, DynamicAccessProfiles.OpenOnDamage, out bool openOnDamage)
                && openOnDamage;
        }
    }
}
