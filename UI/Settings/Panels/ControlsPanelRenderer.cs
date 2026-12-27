namespace ClickIt.UI.Settings.Panels
{
    internal sealed class ControlsPanelRenderer(ClickItSettings settings)
    {
        private readonly ClickItSettings _settings = settings;

        public void Draw()
        {
            DrawControlsSection();
            DrawSkillAutomationSection();
            DrawPathfindingSection();
            DrawLazyModeSection();
        }

        private void DrawControlsSection()
        {
            SettingsUiRenderHelpers.DrawHotkeyNodeControl(_settings.ClickLabelKey, "Click Hotkey##ControlsClickHotkey", "Held hotkey to start clicking");
            SettingsUiRenderHelpers.DrawToggleNodeControl("Click Hotkey Toggle Mode##ControlsClickHotkeyToggleMode", _settings.ClickHotkeyToggleMode, "When enabled, pressing the Click Hotkey toggles clicking on/off.\nWhen disabled, clicking only occurs while holding the Click Hotkey (or via Lazy Mode).");
            SettingsUiRenderHelpers.DrawToggleNodeControl("Manual Cursor Target Mode##ControlsManualCursorTargetMode", _settings.ClickOnManualUiHoverOnly, "When enabled, ClickIt repeatedly checks what your cursor is currently over, and only clicks when that on-cursor target is a valid ClickIt mechanic.\n\nSimple version: point your mouse at what you want picked up/clicked, and ClickIt will click that target without moving your cursor.\n\nThis feature is only for non-lazy mode. If Lazy Mode is enabled, this feature is ignored.\n\nHolding your Click Hotkey still overrides this feature exactly like normal, and while the hotkey is active this manual-cursor click mode is paused.");

            DrawSliderWidthSection(_settings.ControlsSliderWidthStart, _settings.ControlsSliderWidthEnd, () =>
            {
                bool searchRadiusEnabled = _settings.ClickDistanceEnabled.Value;
                if (ImGui.Checkbox("Search Radius##ControlsSearchRadiusEnabled", ref searchRadiusEnabled))
                    _settings.ClickDistanceEnabled.Value = searchRadiusEnabled;
                SettingsUiRenderHelpers.DrawInlineTooltip("When enabled, ClickIt only clicks targets within this distance of the player. Pathfinding can still approach more distant targets. When disabled, ClickIt searches the full game viewport.");
                ImGui.SameLine();
                ImGui.SetNextItemWidth(200f);
                int searchRadius = _settings.ClickDistance.Value;
                if (ImGui.SliderInt("##ControlsSearchRadius", ref searchRadius, 0, 300))
                    _settings.ClickDistance.Value = searchRadius;
                ImGui.SameLine();
                SettingsUiRenderHelpers.DrawDistancePreviewButton(_settings, "ClickSearchRadius");
                SettingsUiRenderHelpers.DrawToggleNodeControl("Humanise Mouse Movement##ControlsHumaniseMouseMovement", _settings.HumaniseMouseMovement,
                    "Moves the cursor to ClickIt's target along a shallow curve with smooth acceleration and deceleration. The pace follows your Windows pointer-speed setting. Manual Cursor Target Mode still leaves the cursor in place.");
                ImGui.SameLine();
                ImGui.SetNextItemWidth(200f);
                float movementSpeed = _settings.HumaniseMouseSpeedPercent.Value / 100f;
                if (ImGui.SliderFloat("##ControlsHumaniseMouseSpeed", ref movementSpeed, 0.5f, 2f, "%.2fx"))
                    _settings.HumaniseMouseSpeedPercent.Value = (int)SystemMath.Round(movementSpeed * 100f);
                SettingsUiRenderHelpers.DrawInlineTooltip("Controls the speed of humanised mouse movement. 2x moves twice as fast as 1x.");
                bool randomiseClickTiming = _settings.RandomiseClickTiming.Value;
                if (ImGui.Checkbox("Randomise Click Timing##ControlsRandomiseClickTiming", ref randomiseClickTiming))
                    _settings.RandomiseClickTiming.Value = randomiseClickTiming;
                SettingsUiRenderHelpers.DrawInlineTooltip("Adds a separate random delay from 0 ms to the selected maximum before each ClickIt click. For held clicks, the delay applies before the button goes down.");
                ImGui.SameLine();
                ImGui.SetNextItemWidth(200f);
                int randomClickDelayMs = _settings.RandomClickDelayMs.Value;
                if (ImGui.SliderInt("##ControlsRandomClickDelayMs", ref randomClickDelayMs,
                    ClickItSettings.RandomClickDelayMinMs, ClickItSettings.RandomClickDelayMaxMs, "%d ms"))
                    _settings.RandomClickDelayMs.Value = randomClickDelayMs;
                SettingsUiRenderHelpers.DrawInlineTooltip("Maximum extra delay in milliseconds. For example, 20 ms adds anywhere from 0 to 20 ms to a click.");
                SettingsUiRenderHelpers.DrawRangeNodeControl("Click Frequency Target (ms)##ControlsClickFrequencyTarget", _settings.ClickFrequencyTarget, 80, 250, "Target milliseconds between clicks for non-altar/shrine actions. Higher = less frequent clicks.\n\nThe plugin will try to maintain this target as best it can, but heavy CPU load or many visible labels may increase delays.");
                SettingsUiRenderHelpers.DrawRangeNodeControl("Chest Height Offset##ControlsChestHeightOffset", _settings.ChestHeightOffset, -100, 100, "If you're experiencing a lot of missclicking for chests specifically (clicking too high or low),\nchange this value. If you're clicking too high, lower the value, if you're clicking too low, raise the value");
                SettingsUiRenderHelpers.DrawRangeNodeControl("Toggle Item View Interval (ms)##ControlsToggleItemsInterval", _settings.ToggleItemsIntervalMs, 500, 10000, "How often Toggle Item View is allowed to trigger.\n1000 ms = 1 second.");
                SettingsUiRenderHelpers.DrawRangeNodeControl("Disable Clicking after Toggle Items (ms)##ControlsToggleItemsPostClickBlock", _settings.ToggleItemsPostToggleClickBlockMs, 0, 250, "Temporarily blocks further clicks after Toggle Item View triggers.\n\nIncrease this if clicks right after toggling are clicking incorrect labels.");
            });

            SettingsUiRenderHelpers.DrawToggleNodeControl("Block when Left or Right Panel Open##ControlsBlockOnOpenPanels", _settings.BlockOnOpenLeftRightPanel, "Prevent clicks when the inventory or character screen are open");
            SettingsUiRenderHelpers.DrawToggleNodeControl("Verify Cursor is within Game Window before Clicking##ControlsVerifyCursorInWindow", _settings.VerifyCursorInGameWindowBeforeClick, "When enabled, the plugin will verify the OS cursor is inside the Path of Exile window before performing any automated clicks. If the cursor is outside the window, the click will be skipped.");
            SettingsUiRenderHelpers.DrawToggleNodeControl("Allow Mouse Movement and Clicking while the Game is Paused##ControlsAllowMouseInputWhilePaused", _settings.AllowMouseInputWhilePaused, "Allows ClickIt input while the game is paused. Other input restrictions still apply.");
            SettingsUiRenderHelpers.DrawToggleNodeControl("Left-Handed##ControlsLeftHanded", _settings.LeftHanded, "Changes the primary mouse button the plugin uses from left to right.");
            SettingsUiRenderHelpers.DrawToggleNodeControl("Toggle Item View##ControlsToggleItems", _settings.ToggleItems, "This will occasionally double tap your Toggle Items Hotkey to correct the position of ground items / labels.");
            SettingsUiRenderHelpers.DrawHotkeyNodeControl(_settings.ToggleItemsHotkey, "Toggle Items Hotkey##ControlsToggleItemsHotkey", "Hotkey to toggle the display of ground items / labels.");
            SettingsUiRenderHelpers.DrawToggleNodeControl("UIHover Verification (Non-Lazy)##ControlsVerifyUiHoverWhenNotLazy", _settings.VerifyUIHoverWhenNotLazy, "When enabled, the plugin verifies UIHover before clicking while not in Lazy Mode.\n\nThis extra verification step can make clicking slower and less frequent, however, enabling this helps prevent accidentally picking up blacklisted items.\n\nI'd recommend keeping this disabled unless you frequently encounter issues with blacklisted items being picked up.");
            SettingsUiRenderHelpers.DrawToggleNodeControl("Avoid Overlapping Labels when Clicking##ControlsAvoidOverlappingLabels", _settings.AvoidOverlappingLabelClickPoints, "When enabled, the plugin attempts to click a visible, non-overlapped part of the target label instead of always clicking center. Helps when one label partially covers another.");
            SettingsUiRenderHelpers.DrawRangeNodeControl("Blocked UI Refresh Interval (ms)##ControlsBlockedUiRefreshInterval", _settings.BlockedUiRefreshIntervalMs, 50, 5000, "How often ClickIt refreshes blocked UI rectangles such as buffs, debuffs, quest tracker panels, chat, map, altar, ritual, and similar overlays.\n\nLower values react faster to UI changes but use more CPU. Higher values reduce CPU usage but increase the chance that a newly appeared UI element lags behind for a short time.");
            bool showChangelog = _settings.ShowChangelogOnUpdate.Value;
            if (ImGui.Checkbox("Show Changelog when a New Version is Loaded", ref showChangelog))
            {
                _settings.ShowChangelogOnUpdate.Value = showChangelog;
                _settings.ChangelogPreferenceInitialized = true;
            }
            ImGui.SameLine();
            if (ImGui.Button("Show Changelog##ControlsShowChangelog"))
                _settings.TransientState.ChangelogOpenRequested = true;
        }

        private void DrawPathfindingSection()
        {
            if (!ImGui.TreeNodeEx("Pathfinding##ControlsPathfinding", ImGuiTreeNodeFlags.DefaultOpen))
                return;

            SettingsUiRenderHelpers.DrawToggleNodeControl("Walk toward Offscreen Labels##ControlsPathfindingWalkTowardOffscreen", _settings.WalkTowardOffscreenLabels, "When enabled and no clickable labels are on screen, attempt to walk toward the nearest priority offscreen interactable target using terrain pathfinding data.\n\nI would be careful enabling this feature as its somewhat likely GGG could flag you as a bot.\n\nI've been using this feature myself since it was released and have not been flagged, but I can't guarantee it won't happen.");
            SettingsUiRenderHelpers.DrawToggleNodeControl("Prioritize On-Screen Clickable Mechanics##ControlsPathfindingPrioritizeOnscreen", _settings.PrioritizeOnscreenClickableMechanicsOverPathfinding, "When enabled, offscreen pathfinding is skipped whenever there is at least one clickable on-screen mechanic candidate (for example: altars, shrines, settlers ore, or lost shipment).");
            SettingsUiRenderHelpers.DrawToggleNodeControl("Path Around Terrain Blocking Loot##ControlsPathAroundTerrain",
                _settings.PathAroundTerrainBlockedLabels, "Loads the area's terrain on demand and reuses it to guide the player around walls when approaching a selected item or chest.");

            DrawSliderWidthSection(_settings.PathfindingSliderWidthStart, _settings.PathfindingSliderWidthEnd, () =>
            {
                SettingsUiRenderHelpers.DrawRangeNodeControl("Offscreen Pathfinding Search Budget##ControlsPathfindingSearchBudget", _settings.OffscreenPathfindingSearchBudget, 1000, 50000, "Controls pathfinding search complexity for offscreen walking.\n\nHigher values search deeper but increase delays and CPU usage. 6000 is recommended for most users.");
                SettingsUiRenderHelpers.DrawRangeNodeControl("Offscreen Path Line Timeout (ms)##ControlsPathfindingLineTimeout", _settings.OffscreenPathfindingLineTimeoutMs, 250, 10000, "Maximum age of the red pathfinding line. If pathfinding has not run within this timeout, the line is automatically cleared.");
                SettingsUiRenderHelpers.DrawRangeNodeControl("Movement Skill Minimum Path Subsection Length##ControlsPathfindingMovementSkillMinLength", _settings.OffscreenMovementSkillMinPathSubsectionLength, 1, 100, "Minimum remaining path node count required before a movement skill cast is attempted. Lower values cast more often; higher values are more conservative.");
                SettingsUiRenderHelpers.DrawRangeNodeControl("Shield Charge Post-Cast Delay (ms)##ControlsPathfindingShieldChargeDelay", _settings.OffscreenShieldChargePostCastClickDelayMs, 0, 1000, "Delay before normal clicking resumes after Shield Charge is used for offscreen pathing. Lower values cast/recover faster; higher values are safer for slower attack speed setups.");
            });

            SettingsUiRenderHelpers.DrawToggleNodeControl("Use Movement Skills for Offscreen Pathfinding##ControlsPathfindingUseMovementSkills", _settings.UseMovementSkillsForOffscreenPathfinding, "When enabled, the plugin will attempt to use an equipped movement skill keybind while pathing to offscreen targets. Supports common travel/blink gems when they are off cooldown and have a keyboard keybind.");

            ImGui.TreePop();
        }

        private void DrawSkillAutomationSection()
        {
            if (!ImGui.TreeNodeEx("Automation##ControlsSkillAutomation", ImGuiTreeNodeFlags.DefaultOpen))
                return;

            if (!HostGame.IsPoE2)
            {
                DrawCooldownSkillSettings("Convocation", "Convocation", _settings.ConvocationEnabled, new Vector4(0.3f, 1f, 0.3f, 1f));
                DrawLinkAutomationSettings();
                DrawCooldownSkillSettings("Order: To Me!", "OrderToMe", _settings.OrderToMeEnabled, new Vector4(1f, 0.85f, 0.25f, 1f));
            }
            else
            {
                DrawMonsterSkillSettings(whispers: false);
                DrawHolyflameLinkSettings();
            }

            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.45f, 0.8f, 1.0f, 1.0f));
            bool portalOpen = ImGui.TreeNodeEx(HostGame.IsPoE2 ? "Portal##ControlsPortalScroll" : "Portal Scroll##ControlsPortalScroll", ImGuiTreeNodeFlags.DefaultOpen);
            ImGui.PopStyleColor();
            SettingsUiRenderHelpers.DrawInlineTooltip(HostGame.IsPoE2
                ? "Press your in-game Portal key to watch for a new portal.\n\nClickIt waits up to four seconds and clicks its visible label.\nOther automatic clicks are paused until the wait ends or you change area.\n\nThis doesn't work correctly with MTX, you need to use the default portal."
                : "Press your in-game Use Portal Scroll key to watch for a new portal.\n\nClickIt waits up to two seconds and clicks its visible label.\nOther automatic clicks are paused until the wait ends or you change area.\n\nThis doesn't work correctly with MTX, you need to use the default portal.");
            if (portalOpen)
            {
                SettingsUiRenderHelpers.DrawToggleNodeControl("Enable##ControlsPortalScrollEnabled", _settings.PortalScrollAutomation, HostGame.IsPoE2 ? "Automatically click the new portal after using Portal." : "Automatically click the new portal after using a Portal Scroll.");
                SettingsUiRenderHelpers.DrawHotkeyNodeControl(_settings.PortalScrollHotkey, HostGame.IsPoE2 ? "Portal Key##ControlsPortalScrollKey" : "Use Portal Scroll Key##ControlsPortalScrollKey", HostGame.IsPoE2 ? "Set this to your in-game Portal keybind." : "Set this to your in-game Use Portal Scroll keybind.");
                ImGui.TreePop();
            }

            if (!HostGame.IsPoE2)
                DrawVaalMoltenShellSettings();
            else
                DrawMonsterSkillSettings(whispers: true);

            ImGui.TreePop();
        }

        private static void DrawCooldownSkillSettings(string name, string id, ToggleNode enabled, Vector4 color)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, color);
            bool open = ImGui.TreeNodeEx($"{name}##Controls{id}", ImGuiTreeNodeFlags.DefaultOpen);
            ImGui.PopStyleColor();
            SettingsUiRenderHelpers.DrawInlineTooltip($"Uses {name} whenever it is off cooldown and available.");
            if (!open)
                return;
            SettingsUiRenderHelpers.DrawToggleNodeControl($"Enable##Controls{id}Enabled", enabled, $"Uses {name} whenever it is off cooldown and available.");
            ImGui.TreePop();
        }

        private void DrawHolyflameLinkSettings()
        {
            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1.0f, 0.52f, 0.18f, 1.0f));
            bool open = ImGui.TreeNodeEx("Holyflame Link##ControlsHolyflameLink", ImGuiTreeNodeFlags.DefaultOpen);
            ImGui.PopStyleColor();
            SettingsUiRenderHelpers.DrawInlineTooltip("Automatically casts Holyflame Link on your squire, even when the Click Hotkey is not held.");
            if (!open) return;
            SettingsUiRenderHelpers.DrawToggleNodeControl("Squire##ControlsHolyflameLinkMercenaries", _settings.CastFlameLinkOnMercenaries, "Keep Holyflame Link active on your squire.");
            ImGui.TreePop();
        }

        private void DrawLinkAutomationSettings()
        {
            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.45f, 0.8f, 1.0f, 1.0f));
            bool destructiveLinkOpen = ImGui.TreeNodeEx("Destructive Link##ControlsSkillAutomationDestructiveLink", ImGuiTreeNodeFlags.DefaultOpen);
            ImGui.PopStyleColor();
            SettingsUiRenderHelpers.DrawInlineTooltip("Automatically casts Destructive Link on enabled targets, even when the Click Hotkey is not held. Keeps recasting until each target has Destructive Link.");

            if (destructiveLinkOpen)
            {
                DrawSkillAutomationToggle("ControlsDestructiveLinkMercenaries", "Mercenaries", _settings.CastDestructiveLinkOnMercenaries, _settings.CastFlameLinkOnMercenaries);
                DrawSkillAutomationToggle("ControlsDestructiveLinkAnimateGuardian", "Animate Guardian", _settings.CastDestructiveLinkOnAnimateGuardian, _settings.CastFlameLinkOnAnimateGuardian);
                DrawSkillAutomationToggle("ControlsDestructiveLinkSpectres", "Spectres", _settings.CastDestructiveLinkOnSpectres, _settings.CastFlameLinkOnSpectres);
                ImGui.TreePop();
            }

            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1.0f, 0.52f, 0.18f, 1.0f));
            bool flameLinkOpen = ImGui.TreeNodeEx("Flame Link##ControlsSkillAutomationFlameLink", ImGuiTreeNodeFlags.DefaultOpen);
            ImGui.PopStyleColor();
            SettingsUiRenderHelpers.DrawInlineTooltip("Automatically casts Flame Link on enabled targets, even when the Click Hotkey is not held. Keeps recasting until each target has Flame Link.");

            if (flameLinkOpen)
            {
                DrawSkillAutomationToggle(
                    "ControlsFlameLinkMercenaries",
                    "Mercenaries",
                    _settings.CastFlameLinkOnMercenaries, _settings.CastDestructiveLinkOnMercenaries);
                DrawSkillAutomationToggle(
                    "ControlsFlameLinkAnimateGuardian",
                    "Animate Guardian",
                    _settings.CastFlameLinkOnAnimateGuardian, _settings.CastDestructiveLinkOnAnimateGuardian);
                DrawSkillAutomationToggle(
                    "ControlsFlameLinkSpectres",
                    "Spectres",
                    _settings.CastFlameLinkOnSpectres, _settings.CastDestructiveLinkOnSpectres);

                ImGui.TreePop();
            }
        }

        private void DrawVaalMoltenShellSettings()
        {
            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1.0f, 0.3f, 0.3f, 1.0f));
            bool vaalMoltenShellOpen = ImGui.TreeNodeEx("Vaal Molten Shell##ControlsVaalMoltenShell", ImGuiTreeNodeFlags.DefaultOpen);
            ImGui.PopStyleColor();
            SettingsUiRenderHelpers.DrawInlineTooltip("Enabled Life and Energy Shield thresholds must both be met. If any monster conditions are enabled, at least one of them must also be met.\n\nFor example, with Life below 90 percent and Magic, Rare and Unique monster conditions enabled, Life must be below 90 percent and any one of those monster conditions must be met.\n\nAlways Use when Available overrides the other conditions.");
            if (vaalMoltenShellOpen)
            {
                bool always = _settings.VaalMoltenShellAlways.Value;
                if (ImGui.Checkbox("Always Use when Available##VaalMoltenShellAlways", ref always))
                    _settings.VaalMoltenShellAlways.Value = always;
                if (!always)
                {
                    float labelWidth = ImGui.CalcTextSize("AND").X;
                    float bracketIndent = (labelWidth * 2f) + 48f;
                    ImGui.Indent(bracketIndent);
                    NumericsVector2 start = ImGui.GetCursorScreenPos();
                    DrawVaalPercent("Life", _settings.VaalMoltenShellLifeEnabled, _settings.VaalMoltenShellLifePercent);
                    DrawVaalPercent("Energy Shield", _settings.VaalMoltenShellEnergyShieldEnabled, _settings.VaalMoltenShellEnergyShieldPercent);
                    float thresholdsBottom = ImGui.GetItemRectMax().Y;
                    float monstersTop = ImGui.GetCursorScreenPos().Y;
                    DrawVaalMonsterRule("Normal", _settings.VaalMoltenShellNormalEnabled, _settings.VaalMoltenShellNormalCount, _settings.VaalMoltenShellNormalDistance);
                    DrawVaalMonsterRule("Magic", _settings.VaalMoltenShellMagicEnabled, _settings.VaalMoltenShellMagicCount, _settings.VaalMoltenShellMagicDistance);
                    DrawVaalMonsterRule("Rare", _settings.VaalMoltenShellRareEnabled, _settings.VaalMoltenShellRareCount, _settings.VaalMoltenShellRareDistance);
                    DrawVaalMonsterRule("Unique", _settings.VaalMoltenShellUniqueEnabled, _settings.VaalMoltenShellUniqueCount, _settings.VaalMoltenShellUniqueDistance);
                    float monstersBottom = ImGui.GetItemRectMax().Y;
                    float innerX = start.X - 12f;
                    SettingsUiRenderHelpers.DrawConditionBracket(innerX, start.Y, thresholdsBottom, "AND");
                    SettingsUiRenderHelpers.DrawConditionBracket(innerX, monstersTop, monstersBottom, "OR");
                    SettingsUiRenderHelpers.DrawConditionBracket(innerX - labelWidth - 24f, start.Y, monstersBottom, "AND");
                    ImGui.Unindent(bracketIndent);
                }
                ImGui.TreePop();
            }
        }

        private void DrawMonsterSkillSettings(bool whispers)
        {
            string name = whispers ? "Whispers of the Damned" : "Contingency Plan";
            string id = whispers ? "Whispers" : "Contingency";
            ImGui.PushStyleColor(ImGuiCol.Text, whispers ? new Vector4(0.82f, 0.67f, 1f, 1f) : new Vector4(0.3f, 1f, 0.3f, 1f));
            bool open = ImGui.TreeNodeEx(whispers ? "Whispers of the Damned##ControlsWhispers" : "Contingency Plan##ControlsContingencyPlan",
                ImGuiTreeNodeFlags.DefaultOpen);
            ImGui.PopStyleColor();
            SettingsUiRenderHelpers.DrawInlineTooltip($"Automatically uses {name} when any enabled monster condition is met. The skill must be assigned to a supported keyboard binding and ready to use.");
            if (!open)
                return;

            SettingsUiRenderHelpers.DrawToggleNodeControl(whispers ? "Enable##WhispersEnabled" : "Enable##ContingencyPlanEnabled",
                whispers ? _settings.WhispersOfTheDamned.Enabled : _settings.ContingencyPlanEnabled, $"If no monster conditions are enabled, {name} will not be used.");
            if (whispers)
                SettingsUiRenderHelpers.DrawToggleNodeControl("Only include monsters not already affected by Whispers of the Damned##WhispersUnaffected",
                    _settings.WhispersOfTheDamned.OnlyUnaffectedMonsters, "Count only monsters that can be confirmed to be free of the Whispers of the Damned debuff.");
            float indent = ImGui.CalcTextSize("OR").X + 24f;
            ImGui.Indent(indent);
            NumericsVector2 start = ImGui.GetCursorScreenPos();
            var (magic, rare, unique) = _settings.GetMonsterSkillRules(whispers);
            DrawMonsterRule(id, "Magic", magic.Enabled, magic.Count, magic.Distance);
            DrawMonsterRule(id, "Rare", rare.Enabled, rare.Count, rare.Distance);
            DrawMonsterRule(id, "Unique", unique.Enabled, unique.Count, unique.Distance);
            SettingsUiRenderHelpers.DrawConditionBracket(start.X - 12f, start.Y, ImGui.GetItemRectMax().Y, "OR");
            ImGui.Unindent(indent);
            ImGui.TreePop();
        }

        private static void DrawVaalPercent(string label, ToggleNode enabled, RangeNode<int> threshold)
        {
            bool value = enabled.Value;
            if (ImGui.Checkbox($"Below {label} %##Vaal{label}Enabled", ref value))
                enabled.Value = value;
            if (value)
            {
                ImGui.SameLine();
                ImGui.SetNextItemWidth(160f);
                int percent = threshold.Value;
                if (ImGui.SliderInt($"##Vaal{label}Percent", ref percent, 1, 100, "%d%%"))
                    threshold.Value = percent;
            }
        }

        private void DrawVaalMonsterRule(string rarity, ToggleNode enabled, RangeNode<int> countNode, RangeNode<int> distanceNode)
            => DrawMonsterRule("Vaal", rarity, enabled, countNode, distanceNode);

        private void DrawMonsterRule(string prefix, string rarity, ToggleNode enabled, RangeNode<int> countNode, RangeNode<int> distanceNode)
        {
            bool value = enabled.Value;
            if (ImGui.Checkbox($"When##{prefix}{rarity}Enabled", ref value))
                enabled.Value = value;
            ImGui.SameLine();
            ImGui.SetNextItemWidth(78f);
            int count = countNode.Value;
            if (ImGui.InputInt($"##{prefix}{rarity}Count", ref count))
                countNode.Value = SystemMath.Clamp(count, 1, 9);
            ImGui.SameLine();
            ImGui.TextUnformatted($"{rarity} Monsters are within");
            ImGui.SameLine();
            ImGui.SetNextItemWidth(88f);
            int distance = distanceNode.Value;
            if (ImGui.InputInt($"##{prefix}{rarity}Distance", ref distance))
                distanceNode.Value = SystemMath.Clamp(distance, 1, 99);
            ImGui.SameLine();
            ImGui.TextUnformatted("Distance");
            ImGui.SameLine();
            SettingsUiRenderHelpers.DrawDistancePreviewButton(_settings, $"{prefix}{rarity}");
        }
        private static void DrawSkillAutomationToggle(string id, string label, ToggleNode node, ToggleNode other)
        {
            bool value = node.Value;
            if (ImGui.Checkbox($"{label}##{id}", ref value))
            {
                node.Value = value;
                if (value) other.Value = false;
            }
        }

        private void DrawLazyModeSection()
        {
            if (!ImGui.TreeNodeEx("Lazy Mode##ControlsLazyMode", ImGuiTreeNodeFlags.DefaultOpen))
                return;

            SettingsUiRenderHelpers.DrawToggleNodeControl("Lazy Mode - Important Info in Tooltip ->##ControlsLazyModeEnabled", _settings.LazyMode, "Will automatically click most things for you, without you needing to hold the key.\n\nThere are inherent limitations to this feature that cannot be fixed:\n\n-> If you are holding down a skill, for instance, Cyclone, you cannot interact with most things in the game.\n   If you use a skill that requires you to hold a key, you must set it to left or right click and enable\n   the 'Disable Lazy Mode while Left Click Held' or 'Disable Lazy Mode while Right Click Held' setting below for lazy mode to function correctly.\n\n-> The plugin cannot detect when a chest becomes unlocked,\n   This is a limitation with ExileAPI and not the plugin and for this reason, lazy mode is not allowed\n   to click chests that were locked when spawned. When a locked-on-spawn chest is on-screen,\n   lazy mode will be temporarily disabled, until the blacklisted item is off of the screen, which will\n   allow you to manually press the hotkey to click these items specifically if you want to.\n\n-> This will take control away from you at crucial moments, potentially causing you to die.\n\nHolding the click items hotkey you have set in Controls will override lazy mode blocking.");

            DrawSliderWidthSection(_settings.LazyModeSliderWidthStart, _settings.LazyModeSliderWidthEnd, () =>
            {
                SettingsUiRenderHelpers.DrawRangeNodeControl("Click Limiting (ms)##ControlsLazyModeClickLimiting", _settings.LazyModeClickLimiting, 80, 1000, "When lazy mode is enabled, this sets the minimum delay (in milliseconds)\nthat must pass between consecutive clicks performed by the plugin.\nThis limiter applies to all automated clicks (shrines, altars, strongboxes, etc.)\nonly while lazy mode is active. Increase this value to reduce click spam and\nprevent the plugin from taking control away from you.");
                SettingsUiRenderHelpers.DrawRangeNodeControl("Restore Cursor Delay (ms)##ControlsLazyModeRestoreCursorDelay", _settings.LazyModeRestoreCursorDelayMs, 0, 40, "Delay before restoring cursor position after a lazy-mode click when cursor restore is enabled.\n\nWhen set below 20, this may cause the plugin to have to click an item multiple times to pick it up.");
                SettingsUiRenderHelpers.DrawRangeNodeControl("Item Hover Sleep (ms)##ControlsLazyModeUiHoverSleep", _settings.LazyModeUIHoverSleep, 20, 40, "Sleep duration before UIHover verification in lazy mode.\nIncrease if you notice the mouse moving and not successfully clicking on things when it should.\n\nA value of 20 is recommended.");
                SettingsUiRenderHelpers.DrawRangeNodeControl("Lever Reclick Delay (ms)##ControlsLazyModeLeverReclickDelay", _settings.LazyModeLeverReclickDelay, 10000, 30000, "When lazy mode is enabled, prevents repeatedly clicking the same lever too quickly.\nIncrease this value if a lever is being clicked repeatedly.");
            });

            SettingsUiRenderHelpers.DrawHotkeyNodeControl(_settings.LazyModeDisableKey, "Disable Hotkey##ControlsLazyModeDisableHotkey", "When lazy mode is enabled and active, holding this key will temporarily disable lazy mode clicking.\nThis allows you to pause automated clicking without disabling lazy mode entirely.");
            SettingsUiRenderHelpers.DrawToggleNodeControl("Disable Hotkey Toggle Mode##ControlsLazyModeDisableHotkeyToggleMode", _settings.LazyModeDisableKeyToggleMode, "When enabled, pressing the Disable Hotkey toggles lazy mode clicking on/off until you press it again.\nWhen disabled, the hotkey works as hold-to-disable.");
            SettingsUiRenderHelpers.DrawToggleNodeControl("Restore Cursor Position after Each Click##ControlsLazyModeRestoreCursor", _settings.RestoreCursorInLazyMode, "When enabled, restores cursor to original position after clicking in lazy mode.");
            SettingsUiRenderHelpers.DrawToggleNodeControl("Disable Lazy Mode while Left Click Held##ControlsLazyModeDisableLeftClickHeld", _settings.DisableLazyModeLeftClickHeld, "When enabled, holding left mouse button will disable lazy mode auto-clicking.");
            SettingsUiRenderHelpers.DrawToggleNodeControl("Disable Lazy Mode while Right Click Held##ControlsLazyModeDisableRightClickHeld", _settings.DisableLazyModeRightClickHeld, "When enabled, holding right mouse button will disable lazy mode auto-clicking.");

            ImGui.Spacing();
            ImGui.TextDisabled("Nearby Monster Blockers");
            SettingsUiRenderHelpers.DrawInlineTooltip("Prevents lazy mode clicking when nearby monster density reaches your configured thresholds.");
            _settings.LazyModeNearbyMonsterRulesPanel.DrawDelegate?.Invoke();

            ImGui.TreePop();
        }

        private static void DrawSliderWidthSection(CustomNode start, CustomNode end, Action drawContent)
        {
            start.DrawDelegate?.Invoke();
            drawContent();
            end.DrawDelegate?.Invoke();
        }
    }
}
