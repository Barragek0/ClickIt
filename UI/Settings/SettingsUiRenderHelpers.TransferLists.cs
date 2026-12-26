namespace ClickIt.UI.Settings
{
    internal static partial class SettingsUiRenderHelpers
    {
        internal static void DrawDualTransferTable(
            string tableId,
            string leftHeader,
            string rightHeader,
            Vector4 leftBackground,
            Vector4 rightBackground,
            Action drawLeft,
            Action drawRight,
            float leftColumnWeight = 0.5f,
            float rightColumnWeight = 0.5f,
            Action? drawMiddleRows = null,
            Action? drawLeftAfter = null,
            Action? drawRightAfter = null,
            Action? drawBody = null)
        {
            ImGuiTableFlags borderFlags = drawMiddleRows is null && drawBody is null ? ImGuiTableFlags.Borders : ImGuiTableFlags.BordersOuter | ImGuiTableFlags.BordersInnerV;
            if (!ImGui.BeginTable(tableId, 2, ImGuiTableFlags.SizingStretchProp | borderFlags | ImGuiTableFlags.Resizable | ImGuiTableFlags.Hideable))
                return;

            try
            {
                bool hideLeftColumn = leftColumnWeight <= 0f;
                bool hideRightColumn = rightColumnWeight <= 0f;

                SetupTwoColumnFilterTableHeader(leftHeader, rightHeader, leftBackground, rightBackground, leftColumnWeight, rightColumnWeight, hideLeftColumn, hideRightColumn);
                if (drawBody is not null)
                {
                    drawBody();
                    return;
                }
                ImGui.TableNextRow();
                if (ImGui.TableSetColumnIndex(0))
                    drawLeft();


                if (ImGui.TableSetColumnIndex(1))
                    drawRight();

                if (drawMiddleRows is not null)
                {
                    drawMiddleRows();
                    ImGui.TableNextRow();
                    if (ImGui.TableSetColumnIndex(0))
                        drawLeftAfter?.Invoke();
                    if (ImGui.TableSetColumnIndex(1))
                        drawRightAfter?.Invoke();
                }
            }
            finally
            {
                ImGui.EndTable();
            }
        }

        internal static void DrawSingleTransferTable(
            string tableId,
            string header,
            Vector4 background,
            Action drawContent)
        {
            if (!ImGui.BeginTable(tableId, 1, ImGuiTableFlags.Borders))
                return;

            try
            {
                ImGui.TableSetupColumn(header, ImGuiTableColumnFlags.WidthStretch, 1f);
                ImGui.TableNextRow(ImGuiTableRowFlags.None);

                if (ImGui.TableSetColumnIndex(0))
                {
                    ImGui.TableSetBgColor(ImGuiTableBgTarget.CellBg, ImGui.GetColorU32(background));
                    ImGui.TextColored(new Vector4(1.0f, 1.0f, 1.0f, 1.0f), header);
                }

                ImGui.TableNextRow();
                if (ImGui.TableSetColumnIndex(0))
                    drawContent();

            }
            finally
            {
                ImGui.EndTable();
            }
        }

        internal static (NumericsVector2 Min, float Right) GetInsetTransferRowBounds()
        {
            // A clipped column still has layout coordinates after it is selected.
            var style = ImGui.GetStyle();
            ImGui.TableSetColumnIndex(0);
            NumericsVector2 min = ImGui.GetCursorScreenPos() + new NumericsVector2(style.IndentSpacing, 0f) - style.CellPadding;
            ImGui.TableSetColumnIndex(1);
            float right = ImGui.GetCursorScreenPos().X + ImGui.GetContentRegionAvail().X - style.IndentSpacing + style.CellPadding.X;
            return (min, right);
        }

        internal static bool DrawTransferListRow(string listId, string key, string displayText, bool moveToPrimaryList, Vector4 textColor, string? tooltip = null, float rightInset = 0f,
            ToggleNode? goodValueOnly = null, string? goodValueTooltip = null)
        {
            const float arrowWidth = 28f;
            if (moveToPrimaryList)
                goodValueOnly = null;
            bool hasTooltip = !string.IsNullOrWhiteSpace(tooltip);
            float rowStart = ImGui.GetCursorPosX();
            float inlineWidth = goodValueOnly == null ? 0f : ImGui.GetFrameHeight()
                + ImGui.GetStyle().ItemInnerSpacing.X + ImGui.CalcTextSize("Good Value Only").X;
            (float rowWidth, float arrowOffset) = CalculateTransferRowLayout(
                ImGui.GetContentRegionAvail().X, rightInset, arrowWidth, ImGui.GetStyle().ItemSpacing.X,
                ImGui.CalcTextSize(displayText).X, hasTooltip ? ImGui.CalcTextSize("(?)").X : 0f, hasTooltip, inlineWidth);

            void DrawGoodValueOnly()
            {
                if (goodValueOnly == null) return;
                ImGui.SameLine();
                bool enabled = goodValueOnly.Value;
                if (ImGui.Checkbox($"Good Value Only##{listId}_{key}", ref enabled))
                    goodValueOnly.Value = enabled;
                if (goodValueTooltip != null && ImGui.IsItemHovered())
                    ImGui.SetTooltip(goodValueTooltip);
            }

            if (moveToPrimaryList)
            {
                bool leftArrowClicked = ImGui.Button($"<-##Move_{listId}_{key}", new NumericsVector2(arrowWidth, 0));
                ImGui.SameLine();
                DrawTransferListSelectable(listId, key, displayText, rowWidth, textColor);
                if (hasTooltip)
                    DrawInlineTooltip(tooltip!);
                return leftArrowClicked;
            }

            ImGui.AlignTextToFramePadding();
            DrawTransferListSelectable(listId, key, displayText, rowWidth, textColor);
            if (hasTooltip)
                DrawInlineTooltip(tooltip!);
            DrawGoodValueOnly();
            ImGui.SameLine();
            ImGui.SetCursorPosX(rowStart + arrowOffset);
            return ImGui.Button($"->##Move_{listId}_{key}", new NumericsVector2(arrowWidth, 0));
        }

        internal static (float LabelWidth, float ArrowOffset) CalculateTransferRowLayout(
            float availableWidth, float rightInset, float arrowWidth, float spacing, float textWidth, float tooltipWidth, bool hasTooltip, float inlineWidth = 0f)
        {
            float arrowOffset = SystemMath.Max(0f, availableWidth - rightInset - arrowWidth);
            float labelBudget = SystemMath.Max(1f, arrowOffset - spacing - (hasTooltip ? tooltipWidth + spacing : 0f)
                - (inlineWidth > 0f ? inlineWidth + spacing : 0f));
            return (hasTooltip ? SystemMath.Min(labelBudget, SystemMath.Max(1f, textWidth)) : labelBudget, arrowOffset);
        }

        internal static void DrawSimpleTransferList<T>(
            string id,
            T[] entries,
            HashSet<string> source,
            HashSet<string> target,
            string filter,
            bool moveToPrimaryList,
            Vector4 textColor,
            Func<T, string> getId,
            Func<T, string> getDisplayName,
            Func<T, string, bool> matchesSearch,
            Action<string>? onMove = null,
            float rightInset = 0f,
            bool finishFrameOnMove = false)
        {
            ImGui.PushID(id);

            bool hasEntries = false;
            foreach (T entry in entries)
            {
                string entryId = getId(entry);
                if (!source.Contains(entryId))
                    continue;
                if (!matchesSearch(entry, filter))
                    continue;

                hasEntries = true;
                bool arrowClicked = DrawTransferListRow(id, entryId, getDisplayName(entry), moveToPrimaryList, textColor, rightInset: rightInset);

                if (arrowClicked)
                {
                    MoveTransferListEntry(source, target, entryId);
                    onMove?.Invoke(entryId);
                    if (!finishFrameOnMove)
                        break;
                }
            }

            DrawNoEntriesPlaceholder(hasEntries);

            ImGui.PopID();
        }

        internal static void MoveTransferListEntry(HashSet<string> source, HashSet<string> target, string entryId)
        {
            source.Remove(entryId);
            target.Add(entryId);
        }

        internal static (bool Show, bool CanTransfer) GetExpandableTransferRowState(bool hasActions, bool showExpandedHeader)
            => (hasActions || showExpandedHeader, hasActions);

        internal static ExpandableTransferRowState DrawExpandableTransferListRow(
            string moveButtonId,
            string label,
            bool isExpanded,
            bool moveToPrimaryList,
            Vector4 textColor,
            float rightInset = 0f,
            bool canTransfer = true)
        {
            const float arrowWidth = 28f;
            float rowStart = ImGui.GetCursorPosX();
            (float rowWidth, float arrowOffset) = CalculateTransferRowLayout(
                ImGui.GetContentRegionAvail().X, rightInset, arrowWidth, ImGui.GetStyle().ItemSpacing.X, 0f, 0f, false);

            if (moveToPrimaryList)
            {
                var (leftArrowClicked, leftArrowHovered) = DrawArrow("<-");
                ImGui.SameLine();
                bool rowClicked = DrawExpandableTransferSelectable(label, isExpanded, rowWidth, textColor);
                bool rowHovered = ImGui.IsItemHovered();
                return new ExpandableTransferRowState(rowClicked, leftArrowClicked, rowHovered, leftArrowHovered);
            }

            ImGui.AlignTextToFramePadding();
            bool clicked = DrawExpandableTransferSelectable(label, isExpanded, rowWidth, textColor);
            bool hovered = ImGui.IsItemHovered();
            ImGui.SameLine();
            ImGui.SetCursorPosX(rowStart + arrowOffset);
            var (rightArrowClicked, rightArrowHovered) = DrawArrow("->");
            return new ExpandableTransferRowState(clicked, rightArrowClicked, hovered, rightArrowHovered);

            (bool Clicked, bool Hovered) DrawArrow(string arrow)
            {
                if (!canTransfer)
                    ImGui.BeginDisabled();
                bool clicked = ImGui.Button($"{arrow}##{moveButtonId}", new NumericsVector2(arrowWidth, 0));
                bool hovered = ImGui.IsItemHovered();
                if (!canTransfer)
                    ImGui.EndDisabled();
                return (clicked, hovered);
            }
        }

        private static void DrawTransferListSelectable(string listId, string key, string displayText, float rowWidth, Vector4 textColor)
        {
            _ = DrawSelectableText($"{displayText}##{listId}_{key}", false, ImGuiSelectableFlags.None, textColor, new NumericsVector2(rowWidth, 0));
        }

        private static bool DrawExpandableTransferSelectable(string label, bool isExpanded, float rowWidth, Vector4 textColor)
            => DrawSelectableText(label, isExpanded, ImGuiSelectableFlags.AllowDoubleClick, textColor, new NumericsVector2(rowWidth, 0));

        private static void SetupTwoColumnFilterTableHeader(
            string leftHeader,
            string rightHeader,
            Vector4 leftBackground,
            Vector4 rightBackground,
            float leftColumnWeight,
            float rightColumnWeight,
            bool hideLeftColumn,
            bool hideRightColumn)
        {
            float normalizedLeftWeight = SystemMath.Max(0.15f, leftColumnWeight);
            float normalizedRightWeight = SystemMath.Max(0.15f, rightColumnWeight);

            ImGui.TableSetupColumn(leftHeader, ImGuiTableColumnFlags.WidthStretch, normalizedLeftWeight);
            ImGui.TableSetupColumn(rightHeader, ImGuiTableColumnFlags.WidthStretch, normalizedRightWeight);
            ImGui.TableSetColumnEnabled(0, !hideLeftColumn);
            ImGui.TableSetColumnEnabled(1, !hideRightColumn);

            ImGui.TableNextRow(ImGuiTableRowFlags.None);

            if (ImGui.TableSetColumnIndex(0))
            {
                ImGui.TableSetBgColor(ImGuiTableBgTarget.CellBg, ImGui.GetColorU32(leftBackground));
                ImGui.TextColored(new Vector4(1.0f, 1.0f, 1.0f, 1.0f), leftHeader);
            }

            if (ImGui.TableSetColumnIndex(1))
            {
                ImGui.TableSetBgColor(ImGuiTableBgTarget.CellBg, ImGui.GetColorU32(rightBackground));
                ImGui.TextColored(new Vector4(1.0f, 1.0f, 1.0f, 1.0f), rightHeader);
            }
        }
    }
}
