namespace ClickIt.Features.Labels.Diagnostics;

// Invoked only for Copy All on its background worker. The lists are live and can change during capture.
internal static class OffscreenCandidateDiagnostics
{
    internal static string Capture(GameController? controller, TimeCache<List<LabelOnGround>> cache, LabelFilterPort filter)
    {
        StringBuilder output = new();
        output.AppendLine("--- Offscreen candidates (live, on-demand) ---");
        if (controller == null)
            return output.AppendLine("  Game controller unavailable").ToString();

        output.AppendLine(filter.GetGroundItemObservationDiagnostics());
        foreach (var item in filter.GetGroundLabelSnapshotsForDiagnostics())
        {
            output.AppendLine($"  Cached ground label: mechanic={item.MechanicId} id={item.ItemId} label=0x{item.LabelAddress:X} grid=({item.Grid.X:F1},{item.Grid.Y:F1}) metadata={item.Metadata} name={item.BaseName} text={item.LabelText}");
            try
            {
                var invalid = controller.EntityListWrapper?.NotValidDict;
                if (invalid == null)
                    output.AppendLine("    NotValidDict: unavailable");
                else if (EntityQueryService.TryGetInvalidEntityById(controller, item.ItemId, out Entity? retained) && retained != null)
                {
                    string grid = DynamicAccess.TryGetDynamicValue(retained, DynamicAccessProfiles.GridPosNum, out object? position)
                        ? position?.ToString() ?? "unavailable" : "unavailable";
                    string path = DynamicAccess.TryReadString(retained, DynamicAccessProfiles.Path, out string value) ? value : "unavailable";
                    output.AppendLine($"    NotValidDict: found entity=0x{retained.Address:X} id={retained.Id} grid={grid} path={path} valid={ReadBool(retained, DynamicAccessProfiles.IsValid)} hidden={ReadBool(retained, DynamicAccessProfiles.IsHidden)}");
                }
                else
                    output.AppendLine("    NotValidDict: not found");
            }
            catch (Exception ex) { output.AppendLine($"    NotValidDict: unreadable ({ex.GetType().Name})"); }
        }

        Dictionary<long, Entity> visibleItems = [];
        HashSet<long> visibleItemIds = [];
        HashSet<string> visibleLabelTexts = new(StringComparer.OrdinalIgnoreCase);
        try
        {
            IList<LabelOnGround>? all = controller.IngameState?.IngameUi?.ItemsOnGroundLabels;
            IList<LabelOnGround>? visible = controller.IngameState?.IngameUi?.ItemsOnGroundLabelsVisible;
            IReadOnlyList<LabelOnGround>? cached = cache.Value;
            HashSet<long> fullAddresses = LabelAddresses(all);
            HashSet<long> visibleAddresses = LabelAddresses(visible);
            HashSet<long> cachedAddresses = LabelAddresses(cached);
            output.AppendLine($"  Full labels: {Count(all)}; visible labels: {Count(visible)}; cached labels: {Count(cached)}");
            output.AppendLine("  Label entries (up to 250; snapshots may change during capture):");
            List<LabelOnGround> combined = [];
            HashSet<long> added = [];
            AddLabels(combined, added, visible);
            AddLabels(combined, added, cached);
            AddLabels(combined, added, all);
            if (combined.Count > 0)
            {
                int count = SystemMath.Min(combined.Count, 250);
                var itemPolicy = new WorldItemMetadataPolicy();
                ClickSettings? clickSettings = null;
                for (int i = 0; i < count; i++)
                {
                    LabelOnGround? label = combined[i];
                    if (label == null)
                    {
                        output.AppendLine($"    [{i}] null");
                        continue;
                    }
                    try
                    {
                        long address = label.Address;
                        bool hasItem = DynamicAccess.TryGetLabelItemOnGround(label, out Entity? item) && item != null;
                        if (hasItem && visibleAddresses.Contains(address) && item!.Address != 0)
                            visibleItems[item.Address] = item;
                        string path = hasItem && DynamicAccess.TryReadString(item, DynamicAccessProfiles.Path, out string p) ? p : "unavailable";
                        string distance = hasItem && DynamicAccess.TryReadFloat(item, DynamicAccessProfiles.DistancePlayer, out float d) ? d.ToString("F1") : "unavailable";
                        string valid = hasItem ? ReadBool(item, DynamicAccessProfiles.IsValid) : "unavailable";
                        string hidden = hasItem ? ReadBool(item, DynamicAccessProfiles.IsHidden) : "unavailable";
                        string mechanic = visibleAddresses.Contains(address) ? filter.GetMechanicIdForLabel(label) ?? "none" : "not evaluated";
                        string grid = hasItem && DynamicAccess.TryGetDynamicValue(item, DynamicAccessProfiles.GridPosNum, out object? pos) ? pos?.ToString() ?? "unavailable" : "unavailable";
                        string itemId = DynamicAccess.TryGetDynamicValue(label, static value => value.ItemEntityId, out object? rawId) ? rawId?.ToString() ?? "unavailable" : "unavailable";
                        if (visibleAddresses.Contains(address) && long.TryParse(itemId, out long parsedId) && parsedId > 0)
                            visibleItemIds.Add(parsedId);
                        string localVisible = DynamicAccess.TryReadBool(label, static value => value.IsVisibleLocal, out bool local) ? local.ToString() : "unavailable";
                        string itemName = hasItem && path.Contains("WorldItem", StringComparison.OrdinalIgnoreCase) ? itemPolicy.GetWorldItemBaseName(item!) : string.Empty;
                        string type = hasItem && DynamicAccess.TryGetDynamicValue(item, DynamicAccessProfiles.Type, out object? rawType) ? rawType?.ToString() ?? "unavailable" : "unavailable";
                        string itemMetadata = hasItem && path.Contains("WorldItem", StringComparison.OrdinalIgnoreCase) ? itemPolicy.GetWorldItemMetadataPath(item!) : string.Empty;
                        string labelText = visibleAddresses.Contains(address) ? ReadLabelText(label) : string.Empty;
                        if (!string.IsNullOrWhiteSpace(labelText) && labelText != "unavailable")
                            visibleLabelTexts.Add(labelText);
                        output.AppendLine($"    [{i}] label=0x{address:X} itemId={itemId} entity={(hasItem ? $"0x{item!.Address:X}" : "unavailable")} type={type} path={path} itemMetadata={itemMetadata} name={itemName} text={labelText} distance={distance} grid={grid} entityValid={valid} entityHidden={hidden} labelVisible={ReadBool(label, DynamicAccessProfiles.IsVisible)} labelVisibleLocal={localVisible} elementValid={ClickableLabelPolicy.IsLabelElementValid(label)} fullList={fullAddresses.Contains(address)} visibleList={visibleAddresses.Contains(address)} cached={cachedAddresses.Contains(address)} mechanic={mechanic}");
                        if (visibleAddresses.Contains(address))
                            output.AppendLine($"        groundLabelSnapshot: {filter.DescribeCachedGroundLabel(label)}");
                        if (hasItem && HostGame.IsPoE2 && MechanicClassifier.IsOtherExpeditionChestPath(path))
                            AppendExpeditionChest(output, item!, path, clickSettings ??= filter.CaptureClickSettingsForDiagnostics());
                    }
                    catch (Exception ex) { output.AppendLine($"    [{i}] unreadable: {ex.GetType().Name}"); }
                }
                if (combined.Count > count)
                    output.AppendLine($"    Truncated: {combined.Count - count} more labels");
            }
        }
        catch (Exception ex) { output.AppendLine($"  Label comparison unavailable: {ex.GetType().Name}"); }

        try
        {
            var entities = controller.EntityListWrapper?.Entities;
            if (entities == null)
                output.AppendLine("  Entity list unavailable");
            else
            {
                List<(float Distance, string Description)> candidates = [];
                HashSet<long> matchedLabels = [];
                HashSet<long> matchedIds = [];
                var itemPolicy = new WorldItemMetadataPolicy();
                int visited = 0;
                int unreadablePaths = 0;
                bool truncated = false;
                foreach (Entity entity in entities)
                {
                    if (visited >= 10000) { truncated = true; break; }
                    visited++;
                    if (entity != null && DynamicAccess.TryGetDynamicValue(entity, static value => value.Id, out object? rawId)
                        && long.TryParse(rawId?.ToString(), out long id) && visibleItemIds.Contains(id))
                    {
                        matchedIds.Add(id);
                        string pathById = DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string resolved) ? resolved : "unavailable";
                        string distanceById = DynamicAccess.TryReadFloat(entity, DynamicAccessProfiles.DistancePlayer, out float d) ? d.ToString("F1") : "unavailable";
                        output.AppendLine($"  Visible label ID in retained list: itemId={id} entity=0x{entity.Address:X} path={pathById} distance={distanceById} valid={ReadBool(entity, DynamicAccessProfiles.IsValid)} itemMetadata={itemPolicy.GetWorldItemMetadataPath(entity)} name={itemPolicy.GetWorldItemBaseName(entity)}");
                    }
                    if (entity != null && visibleItems.TryGetValue(entity.Address, out Entity? labelEntity))
                    {
                        matchedLabels.Add(entity.Address);
                        string metadata = itemPolicy.GetWorldItemMetadataPath(entity);
                        string name = itemPolicy.GetWorldItemBaseName(entity);
                        output.AppendLine($"  Label entity in retained list: entity=0x{entity.Address:X} sameInstance={ReferenceEquals(entity, labelEntity)} valid={ReadBool(entity, DynamicAccessProfiles.IsValid)} itemMetadata={metadata} name={name}");
                    }
                    if (entity == null)
                        continue;
                    string itemId = DynamicAccess.TryGetDynamicValue(entity, static value => value.Id, out object? candidateId) ? candidateId?.ToString() ?? "unavailable" : "unavailable";
                    if (!DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string path))
                    {
                        unreadablePaths++;
                        candidates.Add((float.MaxValue, $"itemId={itemId} entity=0x{entity.Address:X} path=unavailable"));
                        continue;
                    }
                    if (!path.Contains("WorldItem", StringComparison.OrdinalIgnoreCase) && !path.Contains("Chests/Abyss/", StringComparison.OrdinalIgnoreCase)
                        && !(HostGame.IsPoE2 && MechanicClassifier.IsOtherExpeditionChestPath(path)))
                        continue;
                    string itemName = string.Empty;
                    string itemMetadata = string.Empty;
                    if (path.Equals("Metadata/MiscellaneousObjects/WorldItem", StringComparison.OrdinalIgnoreCase))
                    {
                        itemName = itemPolicy.GetWorldItemBaseName(entity);
                        itemMetadata = itemPolicy.GetWorldItemMetadataPath(entity);
                        if (!string.IsNullOrWhiteSpace(itemName) && visibleLabelTexts.Contains(itemName))
                            output.AppendLine($"  Visible label name in retained list: name={itemName} itemMetadata={itemMetadata} entity=0x{entity.Address:X}");
                    }
                    bool hasDistance = DynamicAccess.TryReadFloat(entity, DynamicAccessProfiles.DistancePlayer, out float distance);
                    string grid = DynamicAccess.TryGetDynamicValue(entity, DynamicAccessProfiles.GridPosNum, out object? position) ? position?.ToString() ?? "unavailable" : "unavailable";
                    string desc = $"itemId={itemId} entity=0x{entity.Address:X} path={path} distance={(hasDistance ? distance.ToString("F1") : "unavailable")} grid={grid} valid={ReadBool(entity, DynamicAccessProfiles.IsValid)} hidden={ReadBool(entity, DynamicAccessProfiles.IsHidden)} itemMetadata={itemMetadata} name={itemName}";
                    candidates.Add((hasDistance ? distance : float.MaxValue, desc));
                }
                output.AppendLine($"  Entity list: visited={visited} matches={candidates.Count} unreadablePaths={unreadablePaths} truncated={truncated}; world items, Abyss and Expedition chests, and unreadable paths:");
                foreach (long address in visibleItems.Keys)
                    if (!matchedLabels.Contains(address))
                        output.AppendLine($"    Visible label entity 0x{address:X} not found in scanned retained entities");
                foreach (long id in visibleItemIds)
                    if (!matchedIds.Contains(id))
                        output.AppendLine($"    Visible label itemId={id} not found in scanned retained entities");
                foreach (var candidate in candidates.OrderBy(x => x.Distance))
                    output.AppendLine($"    {candidate.Description}");
            }
        }
        catch (Exception ex) { output.AppendLine($"  Entity list scan unavailable: {ex.GetType().Name}"); }

        try
        {
            List<Entity>? tiles = controller.IngameState?.Data?.TileEntities;
            if (tiles == null)
                return output.AppendLine("  TileEntities unavailable").ToString();
            var itemPolicy = new WorldItemMetadataPolicy();
            int visited = 0;
            int worldItems = 0;
            int readableMetadata = 0;
            int unreadablePaths = 0;
            output.AppendLine($"  TileEntities world items (total entries={tiles.Count}; up to 10000 scanned):");
            foreach (Entity entity in tiles)
            {
                if (visited >= 10000) break;
                visited++;
                if (entity == null)
                    continue;
                string id = DynamicAccess.TryGetDynamicValue(entity, static value => value.Id, out object? rawId) ? rawId?.ToString() ?? "unavailable" : "unavailable";
                if (!DynamicAccess.TryReadString(entity, DynamicAccessProfiles.Path, out string path))
                {
                    unreadablePaths++;
                    output.AppendLine($"    itemId={id} entity=0x{entity.Address:X} path=unavailable");
                    continue;
                }
                if (!path.Equals("Metadata/MiscellaneousObjects/WorldItem", StringComparison.OrdinalIgnoreCase))
                    continue;
                worldItems++;
                string metadata = itemPolicy.GetWorldItemMetadataPath(entity);
                string name = itemPolicy.GetWorldItemBaseName(entity);
                if (metadata.StartsWith("Metadata/Items/", StringComparison.OrdinalIgnoreCase)) readableMetadata++;
                string grid = DynamicAccess.TryGetDynamicValue(entity, DynamicAccessProfiles.GridPosNum, out object? position) ? position?.ToString() ?? "unavailable" : "unavailable";
                bool visibleId = long.TryParse(id, out long parsedId) && visibleItemIds.Contains(parsedId);
                output.AppendLine($"    itemId={id} visibleId={visibleId} entity=0x{entity.Address:X} grid={grid} valid={ReadBool(entity, DynamicAccessProfiles.IsValid)} itemMetadata={metadata} name={name}");
            }
            output.AppendLine($"  TileEntities scan: visited={visited} worldItems={worldItems} readableMetadata={readableMetadata} unreadablePaths={unreadablePaths} truncated={visited < tiles.Count}");
        }
        catch (Exception ex) { output.AppendLine($"  TileEntities scan unavailable: {ex.GetType().Name}"); }
        return output.ToString();
    }

    private static void AppendExpeditionChest(StringBuilder output, Entity item, string path, ClickSettings settings)
    {
        string? configured = MechanicClassifier.GetChestMechanicIdFromConfiguredRules(false, settings.ClickLeagueChests,
            settings.ClickLeagueChestsOther, settings.EnabledLeagueChestSpecificIds, EntityType.Chest, path, string.Empty);
        string blockage = DynamicAccess.TryGetComponent<TriggerableBlockage>(item, out object? component)
            ? ReadBool(component, DynamicAccessProfiles.IsOpened)
            : DynamicAccess.TryHasComponent<TriggerableBlockage>(item, out bool hasBlockage) && !hasBlockage ? "absent" : "unavailable";
        DynamicAccess.TryGetComponent<Chest>(item, out object? chest);
        output.AppendLine($"        Expedition chest: configuredMechanic={configured ?? "none"} leagueChests={settings.ClickLeagueChests} blockageOpened={blockage} chestOpened={ReadBool(chest, DynamicAccessProfiles.IsOpened)} targetable={ReadBool(item, DynamicAccessProfiles.IsTargetable)}");
    }

    private static HashSet<long> LabelAddresses(IEnumerable<LabelOnGround>? labels)
    {
        HashSet<long> addresses = [];
        if (labels != null)
            foreach (LabelOnGround label in labels)
                if (label != null)
                    addresses.Add(label.Address);
        return addresses;
    }

    private static void AddLabels(List<LabelOnGround> combined, HashSet<long> added, IEnumerable<LabelOnGround>? labels)
    {
        if (labels == null)
            return;
        foreach (LabelOnGround label in labels)
            if (label != null && added.Add(label.Address))
                combined.Add(label);
    }

    private static string Count<T>(IReadOnlyCollection<T>? values) => values?.Count.ToString() ?? "unavailable";
    private static string Count<T>(IList<T>? values) => values?.Count.ToString() ?? "unavailable";
    private static string ReadBool(object? value, IDynamicMemberReaderProfile profile)
        => DynamicAccess.TryReadBool(value, profile, out bool result) ? result.ToString() : "unavailable";

    private static string ReadLabelText(LabelOnGround label)
    {
        try { return label.Label?.GetText(512)?.Replace('\n', ' ').Replace('\r', ' ') ?? string.Empty; }
        catch { return "unavailable"; }
    }
}
