namespace ClickIt.UI.Settings.Panels
{
    internal sealed class StrongboxFilterPanelRenderer(ClickItSettings settings)
    {
        internal static readonly ClickItSettings.StrongboxFilterEntry[] VisibleEntries =
            ClickItSettings.StrongboxTableEntries.AsValueEnumerable().Where(static entry => MechanicSettingsVisibility.IsStrongboxTypeVisible(entry.Id, HostGame.IsPoE2)).ToArray();

        private readonly ClickItSettings _settings = settings;
        private HashSet<string> _sharedClick = new(StringComparer.OrdinalIgnoreCase);
        private HashSet<string> _sharedDontClick = new(StringComparer.OrdinalIgnoreCase);

        public void DrawPanel()
        {
            DrawControls();
            PrepareSharedColumns();
            SettingsUiRenderHelpers.DrawDualTransferTable(
                tableId: "StrongboxFilterLists",
                leftHeader: "Click",
                rightHeader: "Don't Click",
                leftBackground: new Vector4(0.2f, 0.6f, 0.2f, 0.3f),
                rightBackground: new Vector4(0.6f, 0.2f, 0.2f, 0.3f),
                drawLeft: static () => { }, drawRight: static () => { },
                drawBody: () => DrawRows(VisibleEntries, embedded: false));
        }

        internal void DrawControls()
        {
            SettingsUiRenderHelpers.DrawSearchBar("##StrongboxSearch", "Clear##StrongboxSearchClear", ref _settings.UiState.StrongboxSearchFilter);
            if (SettingsUiRenderHelpers.DrawResetDefaultsButton("Reset Defaults##StrongboxResetDefaults"))
            {
                SettingsDefaultsService.EnsureStrongboxFiltersInitialized(_settings);
                MechanicSettingsVisibility.ResetVisibleStrongboxTypes(_settings);
                if (HostGame.IsPoE2)
                {
                    lock (_settings.StrongboxFilterSync)
                        _settings.StrongboxCurrencyPermissions?.Clear();
                    _settings.UiState.ExpandedStrongboxTypeId = string.Empty;
                }
            }

            ImGui.Spacing();
        }

        internal void PrepareSharedColumns()
            => (_sharedClick, _sharedDontClick) = GetStrongboxSelectionSnapshot();

        internal string[] GetSharedSections()
            => VisibleEntries.AsValueEnumerable().Where(entry => MatchesStrongboxSearch(entry, _settings.UiState.StrongboxSearchFilter))
                .Select(static entry => entry.Section).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        internal void DrawSharedSection(string section) => DrawRows(GetSharedSectionEntries(section), embedded: true);

        internal static ClickItSettings.StrongboxFilterEntry[] GetSharedSectionEntries(string section)
            => VisibleEntries.AsValueEnumerable().Where(entry => entry.Section == section).ToArray();

        private void DrawRows(ClickItSettings.StrongboxFilterEntry[] entries, bool embedded)
        {
            var visible = entries.AsValueEnumerable().Where(entry => MatchesStrongboxSearch(entry, _settings.UiState.StrongboxSearchFilter)).ToArray();
            var click = visible.AsValueEnumerable().Where(entry => _sharedClick.Contains(entry.Id)).ToList();
            var dontClick = visible.AsValueEnumerable().Where(entry => _sharedDontClick.Contains(entry.Id)).ToList();
            var expanded = visible.AsValueEnumerable().FirstOrDefault(entry => StrongboxRolling.CanConfigure(entry.Id, HostGame.IsPoE2)
                && entry.Id == _settings.UiState.ExpandedStrongboxTypeId);
            if (expanded == null)
            {
                DrawPair(right =>
                {
                    var rows = right ? dontClick : click;
                    DrawList(rows, 0, rows.Count, right);
                    SettingsUiRenderHelpers.DrawNoEntriesPlaceholder(rows.Count != 0);
                });
                return;
            }

            StrongboxCurrency currencies = _settings.GetStrongboxCurrencies(expanded.Id);
            bool inClick = _sharedClick.Contains(expanded.Id);
            (int left, int rightSplit) = ItemTypeFiltersPanelRenderer.GetExpandedSplit(click.IndexOf(expanded), dontClick.IndexOf(expanded),
                click.Count, dontClick.Count, inClick);
            click.Remove(expanded);
            dontClick.Remove(expanded);
            if (left > 0 || rightSplit > 0)
                DrawPair(r => DrawList(r ? dontClick : click, 0, r ? rightSplit : left, r));
            DrawPair(r => DrawBox(expanded, r, expanded: true, canTransfer: r != inClick));
            DrawPair(r =>
            {
                ImGui.Indent();
                foreach (var currency in StrongboxRolling.Currencies)
                {
                    bool enabled = (currencies & currency.Kind) != 0;
                    if (enabled != r && SettingsUiRenderHelpers.DrawTransferListRow($"StrongboxCurrency_{expanded.Id}_{r}",
                        currency.Name, currency.Name, r, ColorFor(r), currency.Tooltip, Inset(r)))
                    {
                        lock (_settings.StrongboxFilterSync)
                        {
                            _settings.StrongboxCurrencyPermissions ??= new(StringComparer.OrdinalIgnoreCase);
                            _settings.StrongboxCurrencyPermissions[expanded.Id] = currencies ^ currency.Kind;
                        }
                    }
                }
                ImGui.Unindent();
            });
            if (left < click.Count || rightSplit < dontClick.Count)
                DrawPair(r => DrawList(r ? dontClick : click, r ? rightSplit : left, r ? dontClick.Count : click.Count, r));

            void DrawPair(Action<bool> draw)
            {
                ImGui.TableNextRow();
                if (ImGui.TableSetColumnIndex(0))
                {
                    if (embedded)
                        ImGui.Indent();
                    draw(false);
                    if (embedded)
                        ImGui.Unindent();
                }
                if (ImGui.TableSetColumnIndex(1))
                    draw(true);
            }

            void DrawList(List<ClickItSettings.StrongboxFilterEntry> rows, int start, int end, bool rightColumn)
            {
                for (int i = start; i < end; i++)
                    DrawBox(rows[i], rightColumn);
            }

            void DrawBox(ClickItSettings.StrongboxFilterEntry box, bool rightColumn, bool expanded = false, bool canTransfer = true)
            {
                string listId = rightColumn ? "DontClick##Strongbox" : "Click##Strongbox";
                string name = box.GetDisplayName(HostGame.IsPoE2);
                if (!StrongboxRolling.CanConfigure(box.Id, HostGame.IsPoE2))
                {
                    if (SettingsUiRenderHelpers.DrawTransferListRow(listId, box.Id, name, rightColumn, ColorFor(rightColumn), rightInset: Inset(rightColumn)))
                        MoveStrongbox(box.Id, rightColumn);
                    return;
                }

                var state = SettingsUiRenderHelpers.DrawExpandableTransferListRow($"Move_{listId}_{box.Id}",
                    $"{name} [v]##{listId}_{box.Id}", expanded, rightColumn, ColorFor(rightColumn), Inset(rightColumn), canTransfer);
                if (state.ArrowClicked)
                    MoveStrongbox(box.Id, rightColumn);
                else if (state.RowClicked)
                    _settings.UiState.ExpandedStrongboxTypeId = expanded ? string.Empty : box.Id;
            }

            float Inset(bool rightColumn) => embedded && rightColumn ? ImGui.GetStyle().IndentSpacing : 0f;
            static Vector4 ColorFor(bool rightColumn) => rightColumn ? SettingsUiPalette.BlacklistTextColor : SettingsUiPalette.WhitelistTextColor;
        }

        private (HashSet<string> Click, HashSet<string> DontClick) GetStrongboxSelectionSnapshot()
        {
            lock (_settings.StrongboxFilterSync)
            {
                SettingsDefaultsService.EnsureStrongboxFiltersInitialized(_settings);
                return (new HashSet<string>(_settings.StrongboxClickIds, StringComparer.OrdinalIgnoreCase),
                    new HashSet<string>(_settings.StrongboxDontClickIds, StringComparer.OrdinalIgnoreCase));
            }
        }

        private void MoveStrongbox(string entryId, bool moveToClick)
        {
            lock (_settings.StrongboxFilterSync)
            {
                HashSet<string> source = moveToClick ? _settings.StrongboxDontClickIds : _settings.StrongboxClickIds;
                HashSet<string> target = moveToClick ? _settings.StrongboxClickIds : _settings.StrongboxDontClickIds;
                SettingsUiRenderHelpers.MoveTransferListEntry(source, target, entryId);
            }
        }

        private static bool MatchesStrongboxSearch(ClickItSettings.StrongboxFilterEntry entry, string filter)
        {
            return SettingsUiRenderHelpers.MatchesSearch(
                filter,
                entry.GetDisplayName(HostGame.IsPoE2),
                entry.GetMetadataIdentifiers(HostGame.IsPoE2),
                entry.Section);
        }
    }
}
