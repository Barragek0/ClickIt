namespace ClickIt.UI.Settings.Panels
{
    internal sealed class MechanicPriorityTablePanelRenderer(ClickItSettings settings)
    {
        private readonly ClickItSettings _settings = settings;

        private readonly struct VisibleMechanicPriorityRow(int orderIndex, string mechanicId, MechanicPriorityEntry entry)
        {
            public int OrderIndex { get; } = orderIndex;
            public string MechanicId { get; } = mechanicId;
            public MechanicPriorityEntry Entry { get; } = entry;
        }

        public void Draw()
        {
            SettingsDefaultsService.EnsureMechanicPrioritiesInitialized(_settings);

            SettingsUiRenderHelpers.DrawSearchBar("##MechanicPrioritySearch", "Clear##MechanicPrioritySearchClear", ref _settings.UiState.MechanicPrioritySearchFilter);
            if (SettingsUiRenderHelpers.DrawResetDefaultsButton("Reset Defaults##MechanicPriorityResetDefaults"))
            {
                MechanicSettingsVisibility.ResetVisiblePriorities(_settings);
            }

            DrawMechanicPrioritySectionDescription();

            float tableWidth = SystemMath.Min(700f, SystemMath.Max(160f, ImGui.GetContentRegionAvail().X));
            if (!SettingsUiRenderHelpers.BeginSingleColumnPriorityTable("MechanicPriorityTable", "Mechanics", tableWidth))
                return;

            try
            {
                DrawMechanicPriorityRows();
            }
            finally
            {
                ImGui.EndTable();
            }
        }

        private static void DrawMechanicPrioritySectionDescription()
        {
            ImGui.Spacing();
            SettingsUiRenderHelpers.DrawInstructionText("Priority: top row is highest, bottom row is lowest.");
            SettingsUiRenderHelpers.DrawInstructionText("Click a table row to open Ignore Distance options.");
            SettingsUiRenderHelpers.DrawWrappedText(
                "Non-ignored mechanics use distance + (priority index * Priority Distance Penalty). Ignore Distance mechanics still use priority-first comparison.",
                new Vector4(0.7f, 0.7f, 0.7f, 1f));
            ImGui.Spacing();
        }

        private void DrawMechanicPriorityRows()
        {
            List<VisibleMechanicPriorityRow> visibleRows = GetVisibleMechanicPriorityRows();

            for (int i = 0; i < visibleRows.Count; i++)
            {
                VisibleMechanicPriorityRow row = visibleRows[i];
                if (!SettingsUiRenderHelpers.MatchesSearch(_settings.UiState.MechanicPrioritySearchFilter, row.Entry.DisplayName, row.MechanicId))
                    continue;

                if (TryDrawMechanicPriorityMoveRow(visibleRows, i, row.OrderIndex, row.MechanicId, row.Entry))
                    continue;

                DrawMechanicPriorityExpandedOptions(row.MechanicId);
            }
        }

        private List<VisibleMechanicPriorityRow> GetVisibleMechanicPriorityRows()
        {
            string[] order;
            lock (_settings.MechanicPrioritySync)
                order = [.. _settings.MechanicPriorityOrder];
            List<VisibleMechanicPriorityRow> rows = [];
            for (int orderIndex = 0; orderIndex < order.Length; orderIndex++)
            {
                string mechanicId = order[orderIndex];
                if (!MechanicSettingsVisibility.IsPriorityVisible(mechanicId, MechanicSettingsVisibility.IsPoE2))
                    continue;
                if (!TryGetMechanicPriorityEntry(mechanicId, out MechanicPriorityEntry? entry) || entry == null)
                    continue;
                if (!IsMechanicPriorityMechanicEnabled(mechanicId))
                    continue;

                rows.Add(new VisibleMechanicPriorityRow(orderIndex, mechanicId, entry));
            }

            return rows;
        }

        private bool IsMechanicPriorityMechanicEnabled(string mechanicId)
        {
            if (mechanicId == MechanicIds.Conquerors)
                return _settings.ClickConquerorsCorpse.Value || _settings.ClickConquerorsWarProvisions.Value;
            if (mechanicId == MechanicIds.Betrayal)
                return _settings.ClickBetrayal.Value || _settings.ClickBetrayalCorpseSculpture.Value;
            if (mechanicId == MechanicIds.Harvest)
                return _settings.ClickHarvest.Value || _settings.HarvestBossSeeds.Value;
            if (mechanicId == MechanicIds.Blight)
                return _settings.ClickBlightPump.Value || _settings.ClickBlightTowers.Value;
            if (mechanicId == MechanicIds.Fates)
                return _settings.ClickFates.Value;

            _ = _settings.GetMechanicTableEntries();
            Dictionary<string, ToggleNode>? nodesById = _settings.TransientState.RuntimeCache.MechanicToggleNodeByIdCache;

            if (nodesById != null
                && nodesById.TryGetValue(mechanicId, out ToggleNode? node)
                && node != null)
            {
                return node.Value;
            }

            return true;
        }

        private bool TryDrawMechanicPriorityMoveRow(
            IReadOnlyList<VisibleMechanicPriorityRow> visibleRows,
            int visibleIndex,
            int orderIndex,
            string mechanicId,
            MechanicPriorityEntry entry)
        {
            ImGui.TableNextRow();
            ImGui.TableSetColumnIndex(0);

            Vector4 priorityColor = SettingsUiRenderHelpers.GetUltimatumPriorityRowColor(visibleIndex, visibleRows.Count);
            ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(priorityColor));

            if (SettingsUiRenderHelpers.DrawArrowButton(ImGuiDir.Up, $"MechanicPriorityUp_{mechanicId}_{orderIndex}", enabled: visibleIndex > 0))
            {
                int targetOrderIndex = visibleRows[visibleIndex - 1].OrderIndex;
                SwapPriorityRows(orderIndex, targetOrderIndex, mechanicId, visibleRows[visibleIndex - 1].MechanicId);
                return true;
            }

            ImGui.SameLine();
            if (SettingsUiRenderHelpers.DrawArrowButton(ImGuiDir.Down, $"MechanicPriorityDown_{mechanicId}_{orderIndex}", enabled: visibleIndex < visibleRows.Count - 1))
            {
                int targetOrderIndex = visibleRows[visibleIndex + 1].OrderIndex;
                SwapPriorityRows(orderIndex, targetOrderIndex, mechanicId, visibleRows[visibleIndex + 1].MechanicId);
                return true;
            }

            ImGui.SameLine();
            bool isExpanded = string.Equals(_settings.UiState.ExpandedMechanicPriorityRowId, mechanicId, StringComparison.OrdinalIgnoreCase);
            bool rowClicked = SettingsUiRenderHelpers.DrawSelectableText(
                $"{entry.DisplayName}##MechanicPriority_{mechanicId}",
                isExpanded,
                ImGuiSelectableFlags.AllowDoubleClick,
                new Vector4(0.95f, 0.95f, 0.95f, 1f),
                new NumVector2(0, 0));
            if (rowClicked)
                _settings.UiState.ExpandedMechanicPriorityRowId = isExpanded ? string.Empty : mechanicId;

            return false;
        }

        private void SwapPriorityRows(int first, int second, string firstId, string secondId)
        {
            lock (_settings.MechanicPrioritySync)
            {
                List<string> order = _settings.MechanicPriorityOrder;
                if (first < 0 || second < 0 || first >= order.Count || second >= order.Count
                    || !string.Equals(order[first], firstId, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(order[second], secondId, StringComparison.OrdinalIgnoreCase))
                    return;
                (order[first], order[second]) = (order[second], order[first]);
            }
        }

        private void DrawMechanicPriorityExpandedOptions(string mechanicId)
        {
            if (!string.Equals(_settings.UiState.ExpandedMechanicPriorityRowId, mechanicId, StringComparison.OrdinalIgnoreCase))
                return;

            ImGui.TableNextRow();
            ImGui.TableSetColumnIndex(0);
            ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(new Vector4(0.12f, 0.12f, 0.12f, 0.85f)));
            ImGui.Indent(34f);

            bool ignoreDistance;
            int currentWithin;
            lock (_settings.MechanicPrioritySync)
            {
                ignoreDistance = _settings.MechanicPriorityIgnoreDistanceIds.Contains(mechanicId);
                currentWithin = _settings.MechanicPriorityIgnoreDistanceWithinById.TryGetValue(mechanicId, out int configuredWithin)
                    ? configuredWithin : ClickItSettings.MechanicIgnoreDistanceWithinDefault;
            }
            if (ImGui.Checkbox($"Ignore Distance##IgnoreDistance_{mechanicId}", ref ignoreDistance))
            {
                lock (_settings.MechanicPrioritySync)
                {
                    if (ignoreDistance)
                        _settings.MechanicPriorityIgnoreDistanceIds.Add(mechanicId);
                    else
                        _settings.MechanicPriorityIgnoreDistanceIds.Remove(mechanicId);
                }
            }

            SettingsUiRenderHelpers.DrawWrappedText(
                "When enabled, this mechanic bypasses distance sorting and is resolved from configured priority order.",
                new Vector4(0.7f, 0.7f, 0.7f, 1f));

            if (ignoreDistance)
            {
                ImGui.SetNextItemWidth(400f);
                if (ImGui.SliderInt($"Ignore Distance Within##IgnoreDistanceWithin_{mechanicId}", ref currentWithin, ClickItSettings.MechanicIgnoreDistanceWithinMin, ClickItSettings.MechanicIgnoreDistanceWithinMax))
                {
                    lock (_settings.MechanicPrioritySync)
                        _settings.MechanicPriorityIgnoreDistanceWithinById[mechanicId] = currentWithin;
                }

                SettingsUiRenderHelpers.DrawWrappedText(
                    "Ignore Distance applies only while this mechanic is within the configured distance from the player.",
                    new Vector4(0.7f, 0.7f, 0.7f, 1f));
            }

            ImGui.Unindent(34f);
        }

        private static bool TryGetMechanicPriorityEntry(string id, out MechanicPriorityEntry? entry)
        {
            if (MechanicPriorityCatalog.EntriesById.TryGetValue(id, out MechanicPriorityEntry? found))
            {
                entry = found;
                return true;
            }

            entry = null;
            return false;
        }

    }
}
