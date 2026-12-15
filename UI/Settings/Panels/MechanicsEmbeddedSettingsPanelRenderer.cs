namespace ClickIt.UI.Settings.Panels
{
    internal sealed class MechanicsEmbeddedSettingsPanelRenderer(
        ClickItSettings settings,
        ItemTypeFiltersPanelRenderer itemTypeFiltersPanelRenderer,
        EssenceCorruptionPanelRenderer essenceCorruptionPanelRenderer,
        StrongboxFilterPanelRenderer strongboxFilterPanelRenderer,
        UltimatumSettingsPanelRenderer ultimatumSettingsPanelRenderer,
        AltarSettingsPanelRenderer? altarSettingsPanelRenderer,
        BlightSettingsPanelRenderer? blightSettingsPanelRenderer)
    {
        private readonly ClickItSettings _settings = settings;
        private readonly ItemTypeFiltersPanelRenderer _itemTypeFiltersPanelRenderer = itemTypeFiltersPanelRenderer;
        private readonly EssenceCorruptionPanelRenderer _essenceCorruptionPanelRenderer = essenceCorruptionPanelRenderer;
        private readonly StrongboxFilterPanelRenderer _strongboxFilterPanelRenderer = strongboxFilterPanelRenderer;
        private readonly UltimatumSettingsPanelRenderer _ultimatumSettingsPanelRenderer = ultimatumSettingsPanelRenderer;
        private readonly AltarSettingsPanelRenderer? _altarSettingsPanelRenderer = altarSettingsPanelRenderer;
        private readonly BlightSettingsPanelRenderer? _blightSettingsPanelRenderer = blightSettingsPanelRenderer;

        internal readonly record struct HarvestTarget(
            string Id, string Label, ToggleNode Node, RangeNode<int>? Minimum, int Min, int Max, bool Slider);

        internal static bool CanSetHarvestTarget(HarvestTarget[] targets, string targetId, bool enabled)
            => enabled || targets.AsValueEnumerable().Any(item => item.Id != targetId && item.Node.Value);

        private readonly struct ChestDropSettleSettingsDescriptor(
            string labelPrefix,
            string idPrefix,
            ToggleNode pauseNode,
            RangeNode<int> initialDelayNode,
            RangeNode<int> pollIntervalNode,
            RangeNode<int> quietWindowNode)
        {
            public string LabelPrefix { get; } = labelPrefix;
            public string IdPrefix { get; } = idPrefix;
            public ToggleNode PauseNode { get; } = pauseNode;
            public RangeNode<int> InitialDelayNode { get; } = initialDelayNode;
            public RangeNode<int> PollIntervalNode { get; } = pollIntervalNode;
            public RangeNode<int> QuietWindowNode { get; } = quietWindowNode;
        }

        internal void DrawMechanicEntrySubmenu(string entryId)
        {
            ImGui.Indent();

            if (string.Equals(entryId, MechanicIds.Items, StringComparison.OrdinalIgnoreCase))
                _itemTypeFiltersPanelRenderer.DrawPanel();

            else if (string.Equals(entryId, MechanicIds.SummoningCircles, StringComparison.OrdinalIgnoreCase))
            {
                SettingsUiRenderHelpers.DrawToggleNodeControl(
                    "Rocks##SummoningCirclesRocks", _settings.ClickSummoningCircles,
                    "Click Summoning Circle rocks.", GetSettingTextColor(_settings.ClickSummoningCircles.Value));
                if (_settings.ClickSummoningCircles.Value)
                {
                    ImGui.Indent();
                    SettingsUiRenderHelpers.DrawToggleNodeControl(
                        "Runes##SummoningCirclesRunes", _settings.ClickSummoningCircleRunes,
                        "Click runes that modify Summoning Circles, such as granting an additional use.",
                        GetSettingTextColor(_settings.ClickSummoningCircleRunes.Value));
                    ImGui.Unindent();
                }
            }

            else if (string.Equals(entryId, MechanicIds.Essences, StringComparison.OrdinalIgnoreCase))
            {
                SettingsUiRenderHelpers.DrawToggleNodeControl(
                    "Corrupt ALL Essences##MechanicsEssenceCorruptAll",
                    _settings.CorruptAllEssences,
                    "Overrides the essence table and attempts to corrupt every eligible essence encounter.",
                    GetSettingTextColor(_settings.CorruptAllEssences.Value));
                if (!HostGame.IsPoE2)
                    SettingsUiRenderHelpers.DrawToggleNodeControl(
                    "Only corrupt when there are no Deafening##EssenceSkipIfDeafening",
                    _settings.EssenceCorruptionSkipIfDeafening,
                    "Never corrupt an essence whose label reads Deafening, whether it is the first corruption or a second one.");
                SettingsUiRenderHelpers.DrawToggleNodeControl(
                    "Only corrupt when there are no special essences##EssenceSkipIfSpecialEssence",
                    _settings.EssenceCorruptionSkipIfSpecialEssence,
                    HostGame.IsPoE2
                        ? "Never corrupt an essence containing Hysteria, Insanity, Horror, Delirium, the Abyss, or the Breach."
                        : "Never corrupt an essence that is one of the corruption-only essences (Hysteria, Insanity, Horror, Delirium, Desolation, or Trickery).\n\nThis applies to the first corruption and to the second, so a special essence is left alone rather than risked.");

                if (_settings.ShowEssenceCorruptionTablePanel)
                    _essenceCorruptionPanelRenderer.DrawPanel();

            }
            else if (string.Equals(entryId, MechanicIds.Fates, StringComparison.OrdinalIgnoreCase))
            {
                if (_settings.ClickFates.Value)
                {
                    bool available = _settings.TransientState.RuntimeCache.AutoAuguryPluginAvailable;
                    ImGui.BeginDisabled(!available);
                    SettingsUiRenderHelpers.DrawToggleNodeControl(
                        "Choose AutoAugury Recommendations##FatesAutoAugury",
                        _settings.ClickRecommendedFates,
                        "Follow AutoAugury's recommended Fates while the click key is active. Requires AutoAugury to be enabled and running.",
                        GetSettingTextColor(available && AutoAuguryFatesClickService.IsEnabledBySettings(_settings)));
                    ImGui.EndDisabled();
                    if (!available)
                        ImGui.TextDisabled("Requires AutoAugury to be enabled and running. You can download it via PluginUpdater.");
                }
            }
            else if (string.Equals(entryId, MechanicIds.Strongboxes, StringComparison.OrdinalIgnoreCase))
                DrawStrongboxSettings();

            else if (string.Equals(entryId, MechanicIds.Simulacrum, StringComparison.OrdinalIgnoreCase))
            {
                ImGui.Spacing();
                SettingsUiRenderHelpers.DrawToggleNodeControl("Wait for Drops to Settle##Simulacrum", _settings.WaitForSimulacrumDropsToSettle,
                    "Wait for loot from the previous round to finish dropping.\nEligible loot still takes priority.");
                SettingsUiRenderHelpers.DrawRangeNodeControl("Initial delay (ms)##Simulacrum", _settings.SimulacrumInitialDelayMs, 100, 1500,
                    "Time to wait after first detecting the starter before the initial drop observation.");
                SettingsUiRenderHelpers.DrawRangeNodeControl("Poll interval (ms)##Simulacrum", _settings.SimulacrumPollIntervalMs, 50, 500, "How often to check for new drops.");
                SettingsUiRenderHelpers.DrawRangeNodeControl("Quiet window (ms)##Simulacrum", _settings.SimulacrumQuietWindowMs, 100, 2000, "Time without new drops required to start the next round.");
            }
            else if (string.Equals(entryId, MechanicIds.Harvest, StringComparison.OrdinalIgnoreCase))
            {
                bool harvestEnabled = _settings.ClickHarvest.Value;
                ImGui.BeginDisabled(!harvestEnabled);
                SettingsUiRenderHelpers.DrawToggleNodeControl(
                    "Reroll to Target Specific Modifiers##HarvestRerollTargetMods",
                    _settings.HarvestRerollTargetMods,
                    "Requires Harvest in the Click column.\n\nUpgrades normal and magic Harvest trees to rare,\nthen rerolls them using your chosen currency.\nAll enabled AND targets must match, plus at least one enabled OR target if present.",
                    GetSettingTextColor(harvestEnabled && _settings.HarvestRerollTargetMods.Value));
                ImGui.EndDisabled();
                if (_settings.HarvestRerollTargetMods.Value)
                {
                    ImGui.BeginDisabled(!harvestEnabled);
                    ImGui.Indent();
                    int method = Math.Clamp(_settings.HarvestRerollMethod.Value, 0, 1);
                    string[] methods = ["Chaos Orbs", "Scour > Alch"];
                    ImGui.TextUnformatted("Reroll Method");
                    ImGui.SetNextItemWidth(150f);
                    if (ImGui.Combo("##HarvestRerollMethod", ref method, methods, methods.Length))
                        _settings.HarvestRerollMethod.Value = method;
                    SettingsUiRenderHelpers.DrawInlineTooltip(
                        "Keep Scrolls of Wisdom, Orbs of Scouring, and Orbs of Alchemy in your inventory.\nIf using Chaos Orbs to reroll, keep those too; Scouring and Alchemy still prepare magic and normal trees.\nAll enabled AND targets must match, along with at least one enabled OR target when present.\nThe Sacred Fauna targets support values increased by the 50% Harvest modifier, up to 6 additional fauna or 150% increased chance to be Rare.");
                    SettingsUiRenderHelpers.DrawWrappedText(
                        "The node must match every checked AND option and at least one checked OR option. Empty columns are ignored. Leave everything in OR to match any checked option.",
                        new Vector4(0.65f, 0.65f, 0.65f, 1f), 1f);
                    _settings.HarvestRerollAndTargets ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    SettingsUiRenderHelpers.DrawSearchBar("##HarvestTargetsSearch", "Clear##HarvestTargetsSearchClear", ref _settings.UiState.HarvestTargetsSearchFilter);
                    if (SettingsUiRenderHelpers.DrawResetDefaultsButton("Reset Defaults##HarvestTargetsReset"))
                        SettingsDefaultsService.ResetHarvestTargetDefaults(_settings);
                    SettingsUiRenderHelpers.DrawDualTransferTable(
                        "HarvestRerollConditions", "AND", "OR",
                        new Vector4(0.2f, 0.4f, 0.6f, 0.3f), new Vector4(0.2f, 0.6f, 0.2f, 0.3f),
                        () => DrawHarvestTargets(true),
                        () => DrawHarvestTargets(false));
                    ImGui.Unindent();
                    ImGui.EndDisabled();
                }
                if (!_settings.HarvestRerollTargetMods.Value || !harvestEnabled)
                {
                    ImGui.BeginDisabled(!harvestEnabled);
                    SettingsUiRenderHelpers.DrawToggleNodeControl(
                        "Identify > Scour > Alch if Magic##HarvestIdentifyScourAlchMagic",
                        _settings.HarvestIdentifyScourAlchMagic,
                        "When enabled, identify magic Harvest encounters, scour them to normal, then use an Alchemy Orb before opening them. Requires Scrolls of Wisdom, Orbs of Scouring, and Orbs of Alchemy in your inventory.",
                        GetSettingTextColor(harvestEnabled && _settings.HarvestIdentifyScourAlchMagic.Value));
                    SettingsUiRenderHelpers.DrawToggleNodeControl(
                        "Alch if Normal##HarvestAlchNormal",
                        _settings.HarvestAlchNormal,
                        "Use an Orb of Alchemy on Normal Harvest encounters before opening them.",
                        GetSettingTextColor(harvestEnabled && _settings.HarvestAlchNormal.Value));
                    ImGui.EndDisabled();
                }
                if (!harvestEnabled)
                    SettingsUiRenderHelpers.DrawWrappedText("Enable Harvest Trees above to use these settings.", new Vector4(0.65f, 0.65f, 0.65f, 1f), 1f);
            }

            else if (string.Equals(entryId, MechanicIds.Blight, StringComparison.OrdinalIgnoreCase))
                _blightSettingsPanelRenderer?.DrawPanel();


            ImGui.Unindent();
        }

        private void DrawHarvestTargets(bool andColumn)
        {
            HarvestTarget[] targets =
            {
                new("decks", "Stacked Decks", _settings.HarvestTargetStackedDecks, _settings.HarvestMinStackedDecks, 1, 3, false),
                new("threads", "Threads", _settings.HarvestTargetThreads, _settings.HarvestMinThreads, 1, 3, false),
                new("currency", "Currency Items", _settings.HarvestTargetCurrencyItems, _settings.HarvestMinCurrencyItems, 1, 4, false),
                new("unique", "Unique Items", _settings.HarvestTargetUniqueItems, null, 0, 0, false),
                new("duplicated", "Duplicated Items", _settings.HarvestTargetDuplicatedItems, null, 0, 0, false),
                new("fauna", "Additional Rare Tier 3 Sacred Fauna", _settings.HarvestTargetAdditionalRareTier3SacredFauna, _settings.HarvestMinAdditionalRareTier3SacredFauna, 2, 6, false),
                new("lifeforce", "Lifeforce Quantity", _settings.HarvestTargetLifeforceQuantity, _settings.HarvestMinLifeforceQuantity, 50, 150, true),
                new("chance", "Rare Chance (%)", _settings.HarvestTargetRareFaunaChance, _settings.HarvestMinRareFaunaChance, 50, 150, true)
            };

            foreach (var target in targets)
            {
                if (!SettingsUiRenderHelpers.MatchesSearch(_settings.UiState.HarvestTargetsSearchFilter, target.Label))
                    continue;
                if (_settings.HarvestRerollAndTargets.Contains(target.Id) != andColumn)
                    continue;

                const float arrowWidth = 28f;
                float arrowX = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - arrowWidth - (ImGui.GetStyle().ItemSpacing.X * 1.5f);
                ImGui.PushID(andColumn ? "and" : "or");
                ImGui.PushID(target.Id);
                if (!andColumn && ImGui.Button("<-", new NumVector2(arrowWidth, 0)))
                    _settings.HarvestRerollAndTargets.Add(target.Id);
                if (!andColumn)
                    ImGui.SameLine();

                bool enabled = target.Node.Value;
                if (ImGui.Checkbox(target.Label, ref enabled))
                {
                    if (CanSetHarvestTarget(targets, target.Id, enabled))
                        target.Node.Value = enabled;
                }

                if (target.Minimum != null)
                {
                    ImGui.SameLine();
                    if (target.Slider)
                    {
                        int value = Math.Clamp(target.Minimum.Value, target.Min, target.Max);
                        ImGui.SetNextItemWidth(120f);
                        if (ImGui.SliderInt("##minimum", ref value, target.Min, target.Max, "%d%%"))
                            target.Minimum.Value = value;
                    }
                    else
                        DrawIntegerStepper("##minimum", target.Minimum, target.Min, target.Max);
                }

                if (andColumn)
                {
                    ImGui.SameLine(arrowX);
                    if (ImGui.Button("->", new NumVector2(arrowWidth, 0)))
                        _settings.HarvestRerollAndTargets.Remove(target.Id);
                }
                ImGui.PopID();
                ImGui.PopID();
            }
        }

        private static void DrawIntegerStepper(string id, RangeNode<int> node, int minimum, int maximum)
        {
            int value = Math.Clamp(node.Value, minimum, maximum);
            ImGui.SetNextItemWidth(70f);
            bool changed = ImGui.InputInt(id, ref value, 1, 1);
            value = Math.Clamp(value, minimum, maximum);
            if (changed || value != node.Value)
                node.Value = value;
        }

        private static Vector4 GetSettingTextColor(bool effectivelyEnabled)
            => effectivelyEnabled ? SettingsUiPalette.WhitelistTextColor : SettingsUiPalette.BlacklistTextColor;

        internal void DrawMechanicGroupExtraSettings(string groupId)
        {
            if (string.Equals(groupId, "basic-chests", StringComparison.OrdinalIgnoreCase))
            {
                DrawChestDropSettleSettings(new ChestDropSettleSettingsDescriptor("Basic Chest", "BasicChests", _settings.PauseAfterOpeningBasicChests, _settings.PauseAfterOpeningBasicChestsInitialDelayMs, _settings.PauseAfterOpeningBasicChestsPollIntervalMs, _settings.PauseAfterOpeningBasicChestsQuietWindowMs));
                return;
            }

            if (string.Equals(groupId, "league-chests", StringComparison.OrdinalIgnoreCase))
            {
                DrawChestDropSettleSettings(new ChestDropSettleSettingsDescriptor("League Mechanic Chest", "LeagueChests", _settings.PauseAfterOpeningBasicChests, _settings.PauseAfterOpeningBasicChestsInitialDelayMs, _settings.PauseAfterOpeningBasicChestsPollIntervalMs, _settings.PauseAfterOpeningBasicChestsQuietWindowMs));
                return;
            }

            if (string.Equals(groupId, "delve", StringComparison.OrdinalIgnoreCase))
            {
                DrawDelveSettings();
                return;
            }

            if (string.Equals(groupId, "ultimatum", StringComparison.OrdinalIgnoreCase))
            {
                DrawUltimatumSettings();
                return;
            }

            if (string.Equals(groupId, "altars", StringComparison.OrdinalIgnoreCase))
                DrawAltarsSettings();

        }

        internal void DrawMechanicSubgroupExtraSettings(string groupId, string subgroupName)
        {
            if (string.Equals(groupId, "heist", StringComparison.OrdinalIgnoreCase)
                && string.Equals(subgroupName, "Chests", StringComparison.OrdinalIgnoreCase))
                DrawChestDropSettleSettings(new ChestDropSettleSettingsDescriptor("Heist Chest", "HeistChests", _settings.PauseAfterOpeningBasicChests, _settings.PauseAfterOpeningBasicChestsInitialDelayMs, _settings.PauseAfterOpeningBasicChestsPollIntervalMs, _settings.PauseAfterOpeningBasicChestsQuietWindowMs));

        }

        private void DrawChestDropSettleSettings(ChestDropSettleSettingsDescriptor descriptor)
        {
            ImGui.Spacing();
            SettingsUiRenderHelpers.DrawToggleNodeControl($"Wait for Drops to Settle##{descriptor.IdPrefix}PauseEnabled", descriptor.PauseNode, $"When enabled, ClickIt waits for new loot labels after opening a {descriptor.LabelPrefix} before resuming clicks.");
            SettingsUiRenderHelpers.DrawToggleAndRangeNodeControls(
                $"Allow Nearby Mechanics while Waiting##{descriptor.IdPrefix}AllowNearbyMechanics",
                _settings.AllowNearbyMechanicsWhileWaitingForChestDropsToSettle,
                "When enabled, nearby mechanics around the opened chest can still be clicked while drops are settling.",
                $"Nearby mechanic distance##{descriptor.IdPrefix}AllowNearbyMechanicsDistance",
                _settings.AllowNearbyMechanicsWhileWaitingForChestDropsToSettleDistance,
                0,
                100,
                "Maximum distance from the opened chest where mechanics are still allowed during settle wait.");
            SettingsUiRenderHelpers.DrawRangeNodeControl($"Initial delay (ms)##{descriptor.IdPrefix}InitialDelayMs", descriptor.InitialDelayNode, 100, 1500, "How long to wait after click confirmation before checking for new labels.");
            SettingsUiRenderHelpers.DrawRangeNodeControl($"Poll interval (ms)##{descriptor.IdPrefix}PollIntervalMs", descriptor.PollIntervalNode, 50, 500, "How frequently ClickIt checks ItemsOnGroundLabels for newly added drops.");
            SettingsUiRenderHelpers.DrawRangeNodeControl($"Quiet window (ms)##{descriptor.IdPrefix}QuietWindowMs", descriptor.QuietWindowNode, 100, 2000, "Loot is considered settled after this many milliseconds pass without new labels.");
        }

        private void DrawStrongboxSettings()
        {
            DrawStrongboxOverlaySetting();
            _strongboxFilterPanelRenderer.DrawPanel();
        }

        private void DrawStrongboxOverlaySetting()
        {
            ImGui.Spacing();
            SettingsUiRenderHelpers.DrawToggleNodeControl(
                "Show Strongbox Overlay##MechanicsStrongboxesOverlay",
                _settings.ShowStrongboxFrames,
                "When enabled, draws a visual frame around strongboxes indicating whether or not they are locked.");
        }

        internal void DrawSharedFilterControls(string entryId)
        {
            if (entryId == MechanicIds.Items)
                _itemTypeFiltersPanelRenderer.DrawControls();
            else if (entryId == MechanicIds.Strongboxes)
            {
                DrawStrongboxOverlaySetting();
                _strongboxFilterPanelRenderer.DrawControls();
            }
        }

        internal void DrawSharedFilterColumn(string entryId, bool moveToClick)
        {
            if (entryId == MechanicIds.Items)
                _itemTypeFiltersPanelRenderer.DrawSharedColumn(moveToClick);
            else if (entryId == MechanicIds.Strongboxes)
                _strongboxFilterPanelRenderer.DrawSharedColumn(moveToClick);
        }

        internal void PrepareSharedFilterColumns(string entryId)
        {
            if (entryId == MechanicIds.Items)
                _itemTypeFiltersPanelRenderer.PrepareSharedColumns();
            else if (entryId == MechanicIds.Strongboxes)
                _strongboxFilterPanelRenderer.PrepareSharedColumns();
        }

        internal string[] GetStrongboxSections() => _strongboxFilterPanelRenderer.GetSharedSections();

        internal void DrawStrongboxSection(string section, bool moveToClick)
            => _strongboxFilterPanelRenderer.DrawSharedSection(section, moveToClick);

        private void DrawDelveSettings()
        {
            ImGui.Spacing();
            SettingsUiRenderHelpers.DrawToggleNodeControl(
                "Reveal Full Map##MechanicsDelveRevealMap", _settings.RevealDelveMap,
                "Shows hidden encounters and draws red lines for known connections.\n\nThe lines indicating paths won't be entirely accurate, as they are estimated based on known node connections, however the nodes themselves as well as the nodes they connect to should always be correct.");
            SettingsUiRenderHelpers.DrawToggleNodeControl(
                "Reveal Shortest Route to Targets##MechanicsDelveTargetRoutes", _settings.ShowDelveTargetRoutes,
                "Draws green lines from the closest explored encounter to each selected target along the shortest known route.\n\nThe lines indicating paths won't be entirely accurate, as they are estimated based on known node connections, however the nodes themselves as well as the nodes they connect to should always be correct.");
            ImGui.Indent();
            DrawDelveTargets();
            DrawDelveRoutePriorities();
            ImGui.Unindent();
            SettingsUiRenderHelpers.DrawToggleNodeControl(
                "Fractured Walls##MechanicsDelveFracturedWalls", _settings.RevealDelveFracturedWalls,
                "Shows fractured-wall routes in red when the approach is revealed. Green target routes will still be shown for walls even when this is off.");

            SettingsUiRenderHelpers.DrawToggleNodeControl(
                "Use Flares##MechanicsDelveFlares",
                _settings.ClickDelveFlares,
                "Use flares when darkness stacks and health or energy shield thresholds are reached.");
            SettingsUiRenderHelpers.DrawRangeNodeControl(
                "Darkness Debuff Stacks##MechanicsDelveStacks",
                _settings.DarknessDebuffStacks,
                1,
                10,
                "Minimum darkness debuff stacks before a flare can be used.");
            SettingsUiRenderHelpers.DrawRangeNodeControl(
                "Flare Health %##MechanicsDelveHealth",
                _settings.DelveFlareHealthThreshold,
                2,
                100,
                "Health threshold below which ClickIt can use a flare.");
            SettingsUiRenderHelpers.DrawRangeNodeControl(
                "Flare Energy Shield %##MechanicsDelveEnergyShield",
                _settings.DelveFlareEnergyShieldThreshold,
                2,
                100,
                "Energy shield threshold below which ClickIt can use a flare.");
            SettingsUiRenderHelpers.DrawHotkeyNodeControl(
                _settings.DelveFlareHotkey,
                "Flare Hotkey##MechanicsDelveFlareHotkey",
                "Set this to your in-game keybind for flares. The plugin will press this button to use a flare.");
            DrawDelveSupplyWarning("Flares", _settings.ShowLowDelveFlaresWarning, _settings.LowDelveFlaresThreshold);
            DrawDelveSupplyWarning("Dynamite", _settings.ShowLowDelveDynamiteWarning, _settings.LowDelveDynamiteThreshold);
        }

        private void DrawDelveRoutePriorities()
        {
            bool open = ImGui.TreeNode("Encounter Priorities##DelveRoutePriorities");
            SettingsUiRenderHelpers.DrawInlineTooltip(
                "Checked encounters count as less work when choosing a route.\n"
                + "The rows remove 1, 0.75, and 0.5 encounters from the route score.\n"
                + "Individual routes use chart distance when all rows and cavern avoidance are off.\n"
                + "The icon still shows the actual number of unfinished encounters.");
            if (!open)
                return;

            SettingsUiRenderHelpers.DrawWrappedText(
                "Instant encounters complete as soon as you arrive. Azurite I and II are faster than most other encounters. Tick a row to favor that encounter and move it up to increase its discount.",
                new Vector4(0.7f, 0.7f, 0.7f, 1f));

            float width = Math.Clamp(ImGui.GetContentRegionAvail().X, 160f, 460f);
            if (SettingsUiRenderHelpers.BeginSingleColumnPriorityTable("DelvePriorityTable", "Encounter / Route Score Discount", width))
            {
                try
                {
                    string[] order = DelveRouteOptions.GetPriorityOrder(_settings);
                    for (int i = 0; i < order.Length; i++)
                    {
                        string name = order[i];
                        ImGui.TableNextRow();
                        ImGui.TableSetColumnIndex(0);
                        Vector4 color = SettingsUiRenderHelpers.GetUltimatumPriorityRowColor(i, order.Length);
                        ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(color));

                        string label = DelveRouteOptions.PriorityDisplayName(name);
                        bool enabled = DelveRouteOptions.IsPriorityEnabled(_settings, name);
                        if (ImGui.Checkbox($"{label}##DelvePriority{name}", ref enabled))
                        {
                            List<string> priorities = _settings.EnabledDelveEncounterPriorities ?? [];
                            _settings.EnabledDelveEncounterPriorities = enabled
                                ? [.. priorities, name]
                                : priorities.FindAll(entry => DelveRouteOptions.Classify(entry) != DelveRouteOptions.Classify(name));
                        }

                        ImGui.SameLine();
                        float discount = (float)DelveRouteOptions.DiscountAtRow(i) / DelveRouteOptions.EncounterCost;
                        ImGui.TextUnformatted($"-{discount:0.##}");
                        ImGui.SameLine();
                        bool up = SettingsUiRenderHelpers.DrawArrowButton(ImGuiDir.Up, $"DelvePriorityUp{name}", i > 0);
                        ImGui.SameLine();
                        bool down = SettingsUiRenderHelpers.DrawArrowButton(ImGuiDir.Down, $"DelvePriorityDown{name}", i < order.Length - 1);
                        if (name == DelveRouteOptions.InstantEncounters)
                            SettingsUiRenderHelpers.DrawInlineTooltip(
                                "Groups encounters that finish the moment you arrive, such as Primeval Ruins, Abyssal City, Vaal Outpost, Inhospitable Camp, Lifeless Camp, Ravaged Camp, Mouldy Camp, Singed Camp and Wretched Camp.\n"
                                + "They all share the discount shown on this row.");
                        if (up || down)
                        {
                            int other = up ? i - 1 : i + 1;
                            (order[i], order[other]) = (order[other], order[i]);
                            _settings.DelveEncounterPriorityOrder = [.. order];
                            break;
                        }
                    }
                }
                finally
                {
                    ImGui.EndTable();
                }
            }
            ImGui.TreePop();
        }

        private void DrawDelveTargets()
        {
            bool targetsOpen = ImGui.TreeNode("Targets##MechanicsDelveTargets");
            SettingsUiRenderHelpers.DrawInlineTooltip("Choose which encounters to highlight with green routes.");
            if (!targetsOpen)
                return;

            SettingsUiRenderHelpers.DrawToggleNodeControl("Show Remaining Node Count", _settings.ShowDelveTargetNodeCounts,
                "Shows the number of unfinished encounters along each green route at the bottom of its target icon. Includes the destination.");
            SettingsUiRenderHelpers.DrawToggleNodeControl("Show Nodes Along Target Routes", _settings.ShowDelveTargetRouteNodes,
                "Shows hidden encounter icons along the green routes to selected targets.");
            SettingsUiRenderHelpers.DrawToggleNodeControl("Combine Target Routes Into One Trip", _settings.CombineDelveTargetRoutes,
                "Chains connected targets into a numbered, color-coded trip across the fully zoomed-out chart,\n"
                + "using connected explored paths where useful while limiting other backtracking; each unfinished\n"
                + "encounter counts once, even if revisited, and unconnected targets keep plain green routes.\n\n"
                + "When reopened, the chart preserves as many stop numbers as possible among equally fast trips;\n"
                + "right-click a target icon to toggle it in or out.");

            bool bossOpen = ImGui.TreeNode("Boss##MechanicsDelveBossTargets");
            SettingsUiRenderHelpers.DrawInlineTooltip("Choose which Delve boss encounters to target.");
            if (bossOpen)
            {
                SettingsUiRenderHelpers.DrawToggleNodeControl("Aul", _settings.TargetDelveAul,
                    "Target Aul at the Crystal King's Throne in the Primeval Ruins.");
                SettingsUiRenderHelpers.DrawToggleNodeControl("Lich", _settings.TargetDelveLich,
                    "Target Kurgal at the Lich's Tomb in the Abyssal City.");
                SettingsUiRenderHelpers.DrawToggleNodeControl("Architect", _settings.TargetDelveArchitect,
                    "Target Ahuatotli at the Grand Architect's Temple in the Vaal Outpost.");
                ImGui.TreePop();
            }

            bool fossilsOpen = ImGui.TreeNode("Fossils##MechanicsDelveFossilTargets");
            SettingsUiRenderHelpers.DrawInlineTooltip("Choose which fossil encounters to target, including Smuggler's Stash.");
            if (fossilsOpen)
            {
                SettingsUiRenderHelpers.DrawToggleNodeControl("Crystal Spire", _settings.TargetDelveCrystalSpire,
                    "Drops a Hollow Fossil. Found in the Abyssal Depths.");
                SettingsUiRenderHelpers.DrawToggleNodeControl("Molten Cavity", _settings.TargetDelveMoltenCavity,
                    "Drops a Faceted Fossil. Found in Magma Fissure.");
                SettingsUiRenderHelpers.DrawToggleNodeControl("Humid Fissure", _settings.TargetDelveHumidFissure,
                    "Drops a Fractured Fossil. Found in Sulphur Vents.");
                bool timeLost = _settings.TargetDelveTimeLostCavern.Value;
                if (ImGui.Checkbox("Time-Lost Cavern", ref timeLost))
                {
                    _settings.TargetDelveTimeLostCavern.Value = timeLost;
                    if (timeLost)
                        _settings.AvoidDelveTimeLostCavern.Value = false;
                }
                SettingsUiRenderHelpers.DrawInlineTooltip(
                    "Drops a Glyphic Fossil. Found in Frozen Hollow.\nThe deeper you delve, the worse its scaling gets, until it is far harder than any other node.");
                bool avoid = _settings.AvoidDelveTimeLostCavern.Value;
                if (ImGui.Checkbox("Avoid Time-Lost Cavern where Possible", ref avoid))
                {
                    _settings.AvoidDelveTimeLostCavern.Value = avoid;
                    if (avoid)
                        _settings.TargetDelveTimeLostCavern.Value = false;
                }
                SettingsUiRenderHelpers.DrawInlineTooltip(
                    "Routes around Time-Lost Cavern nodes when there is a reasonable alternative.\n"
                    + "The deeper you delve, the more its scaling ramps up, until it becomes significantly harder than other nodes for the same reward.\n"
                    + "It is still used when there is no other way through. Ignored while Time-Lost Cavern is a target.");
                bool targetStonewood = _settings.TargetDelveStonewoodHollow.Value;
                if (ImGui.Checkbox("Stonewood Hollow", ref targetStonewood))
                {
                    _settings.TargetDelveStonewoodHollow.Value = targetStonewood;
                    if (targetStonewood)
                        _settings.AvoidDelveStonewoodHollow.Value = false;
                }
                SettingsUiRenderHelpers.DrawInlineTooltip("Drops a Bloodstained Fossil. Found in Petrified Forest.");
                bool avoidStonewood = _settings.AvoidDelveStonewoodHollow.Value;
                if (ImGui.Checkbox("Avoid Stonewood Hollow where Possible", ref avoidStonewood))
                {
                    _settings.AvoidDelveStonewoodHollow.Value = avoidStonewood;
                    if (avoidStonewood)
                        _settings.TargetDelveStonewoodHollow.Value = false;
                }
                SettingsUiRenderHelpers.DrawInlineTooltip(
                    "Routes around Stonewood Hollow nodes when there is a reasonable alternative.\n"
                    + "The encounter takes quite a long time to complete. It is still used when there is no other way through.\n"
                    + "Ignored while Stonewood Hollow is a target.");
                SettingsUiRenderHelpers.DrawToggleNodeControl("Haunted Tomb", _settings.TargetDelveHauntedTomb,
                    "Drops a Tangled Fossil. Found in Fungal Caverns.");
                SettingsUiRenderHelpers.DrawToggleNodeControl("Smuggler's Stash", _settings.TargetDelveSmugglersStash,
                    "Target the fossil variant of Smuggler's Stash, which contains assorted fossils.");
                ImGui.TreePop();
            }

            bool azuriteOpen = ImGui.TreeNode("Azurite##MechanicsDelveAzuriteTargets");
            SettingsUiRenderHelpers.DrawInlineTooltip("Choose which tiers of Azurite encounters to target.");
            if (azuriteOpen)
            {
                SettingsUiRenderHelpers.DrawToggleNodeControl("Azurite I", _settings.TargetDelveAzurite1,
                    "Draw green routes to tier I Azurite encounters.");
                SettingsUiRenderHelpers.DrawToggleNodeControl("Azurite II", _settings.TargetDelveAzurite2,
                    "Draw green routes to tier II Azurite encounters.");
                bool targetAzurite3 = _settings.TargetDelveAzurite3.Value;
                if (ImGui.Checkbox("Azurite III", ref targetAzurite3))
                {
                    _settings.TargetDelveAzurite3.Value = targetAzurite3;
                    if (targetAzurite3)
                        _settings.AvoidDelveAzurite3.Value = false;
                }
                SettingsUiRenderHelpers.DrawInlineTooltip("Draw green routes to tier III Azurite encounters.");
                bool avoidAzurite3 = _settings.AvoidDelveAzurite3.Value;
                if (ImGui.Checkbox("Avoid Azurite III where Possible", ref avoidAzurite3))
                {
                    _settings.AvoidDelveAzurite3.Value = avoidAzurite3;
                    if (avoidAzurite3)
                        _settings.TargetDelveAzurite3.Value = false;
                }
                SettingsUiRenderHelpers.DrawInlineTooltip(
                    "Routes around Azurite III nodes when there is a reasonable alternative.\n"
                    + "It is still used when there is no other way through. Ignored while Azurite III is a target.");
                ImGui.TreePop();
            }

            bool itemsOpen = ImGui.TreeNode("Items##MechanicsDelveItemTargets");
            SettingsUiRenderHelpers.DrawInlineTooltip("Choose which item encounters to target.");
            if (itemsOpen)
            {
                SettingsUiRenderHelpers.DrawToggleNodeControl("Minion or Aura Items", _settings.TargetDelveMinionAuraItems,
                    "Target encounters that contain items with Delve minion or aura modifiers.");
                ImGui.TreePop();
            }
            ImGui.TreePop();
        }

        private static void DrawDelveSupplyWarning(string supply, ToggleNode enabled, RangeNode<int> threshold)
        {
            bool value = enabled.Value;
            if (ImGui.Checkbox($"Show warning when less than##DelveWarning{supply}", ref value))
                enabled.Value = value;
            ImGui.SameLine();
            int count = Math.Clamp(threshold.Value, 1, 10);
            ImGui.SetNextItemWidth(78f);
            if (ImGui.InputInt($"##DelveWarningThreshold{supply}", ref count, 1, 1))
                threshold.Value = Math.Clamp(count, 1, 10);
            ImGui.SameLine();
            ImGui.TextUnformatted(supply);
        }

        private void DrawUltimatumSettings()
        {
            ImGui.Spacing();
            SettingsUiRenderHelpers.DrawToggleNodeControl(
                "Show Option Overlay##MechanicsUltimatumOverlay",
                _settings.ShowUltimatumOptionOverlay,
                "Draws outlines on Ultimatum options: green for the selected option and priority colors for the other options.");

            bool modifiersOpen = ImGui.TreeNode("Modifier Priority##MechanicsUltimatumModifiers");
            if (modifiersOpen)
            {
                if (HostGame.IsPoE2)
                    SettingsUiRenderHelpers.DrawInstructionText("Modifiers higher in the list are preferred.");
                _ultimatumSettingsPanelRenderer.DrawModifierTablePanel(embedded: true);
                ImGui.TreePop();
            }

            if (HostGame.IsPoE2)
                return;

            bool takeRewardOpen = ImGui.TreeNode("Grueling Gauntlet##MechanicsUltimatumTakeReward");
            if (!takeRewardOpen)
                return;

            SettingsUiRenderHelpers.DrawToggleNodeControl(
                "Click Take Reward Button##MechanicsUltimatumTakeRewardButton",
                _settings.ClickUltimatumTakeRewardButton,
                "When enabled, ClickIt can press the Take Reward button for Grueling Gauntlet based on your table decisions.");
            _ultimatumSettingsPanelRenderer.DrawTakeRewardModifierTablePanel(embedded: true);
            ImGui.TreePop();
        }

        private void DrawAltarsSettings()
        {
            if (_altarSettingsPanelRenderer == null)
                return;

            ImGui.Spacing();
            _altarSettingsPanelRenderer.DrawAltarsPanel(embedded: true);
        }
    }
}
