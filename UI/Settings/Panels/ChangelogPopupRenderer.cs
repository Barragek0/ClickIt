namespace ClickIt.UI.Settings.Panels
{
    internal sealed class ChangelogPopupRenderer(ClickItSettings settings)
    {
        private const string Title = "What's New in ClickIt##ClickItChangelog";
        private IReadOnlyList<ChangelogLine>? _lines;
        private string? _tag;
        private bool _showingStatus;
        internal bool IsShowing { get; private set; }

        internal bool DrawStatus(bool failed)
        {
            CenterPopup();
            ImGui.OpenPopup(Title);
            if (!ImGui.BeginPopupModal(Title, ImGuiWindowFlags.AlwaysAutoResize))
                return false;
            _showingStatus = true;
            ImGui.TextUnformatted(failed
                ? "The changelog could not be loaded. Please try again later."
                : "Loading changelog...");
            bool closed = ImGui.Button("Close");
            if (closed)
            {
                _showingStatus = false;
                ImGui.CloseCurrentPopup();
            }
            ImGui.EndPopup();
            return closed;
        }

        internal bool Draw(PublishedRelease release, bool acknowledge)
        {
            IsShowing = true;
            if (_tag != release.Tag)
            {
                _tag = release.Tag;
                _lines = ChangelogMarkdown.Parse(release.Body);
            }

            ImGuiViewportPtr viewport = CenterPopup(_showingStatus);
            var maximumSize = new NumericsVector2(SystemMath.Max(1, viewport.WorkSize.X * 0.92f), SystemMath.Max(1, viewport.WorkSize.Y * 0.92f));
            ImGui.SetNextWindowSizeConstraints(new NumericsVector2(SystemMath.Min(320, maximumSize.X), SystemMath.Min(200, maximumSize.Y)), maximumSize);
            ImGui.SetNextWindowSize(new NumericsVector2(SystemMath.Min(1100, viewport.WorkSize.X * 0.88f),
                SystemMath.Min(900, viewport.WorkSize.Y * 0.9f)), _showingStatus ? ImGuiCond.Always : ImGuiCond.Appearing);
            ImGui.OpenPopup(Title);
            if (!ImGui.BeginPopupModal(Title, ImGuiWindowFlags.None))
                return false;
            _showingStatus = false;

            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 0.78f, 0.28f, 1));
            ImGui.TextUnformatted(release.Tag);
            ImGui.PopStyleColor();
            ImGui.Separator();
            float footerHeight = ImGui.GetFrameHeightWithSpacing() * 2;
            if (ImGui.BeginChild("##ChangelogBody", new NumericsVector2(0, -footerHeight), ImGuiChildFlags.None))
            {
                foreach (var line in _lines!)
                {
                    if (line.Kind == ChangelogLineKind.Blank)
                    {
                        ImGui.Spacing();
                        continue;
                    }
                    if (line.Indent > 0) ImGui.Indent(line.Indent * 16);
                    if (line.Kind == ChangelogLineKind.Heading)
                    {
                        ImGui.Spacing();
                        ImGui.PushTextWrapPos(0);
                        ImGui.PushStyleColor(ImGuiCol.Text, line.HeadingLevel <= 2
                            ? new Vector4(0.3f, 0.7f, 1f, 1)
                            : new Vector4(0.3f, 0.95f, 0.72f, 1));
                        ImGui.TextUnformatted(line.Text);
                        ImGui.PopStyleColor();
                        ImGui.PopTextWrapPos();
                        if (line.HeadingLevel <= 2) ImGui.Separator();
                    }
                    else
                    {
                        if (line.Kind == ChangelogLineKind.Bullet)
                        {
                            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.4f, 0.75f, 1f, 1));
                            ImGui.TextUnformatted("-");
                            ImGui.PopStyleColor();
                            ImGui.SameLine();
                        }
                        ImGui.BeginGroup();
                        DrawSpans(line.Spans);
                        ImGui.EndGroup();
                    }
                    if (line.Indent > 0) ImGui.Unindent(line.Indent * 16);
                }
            }
            ImGui.EndChild();
            bool disabled = !settings.ShowChangelogOnUpdate.Value;
            if (ImGui.Checkbox("Don't Show Changelogs for Future Versions", ref disabled))
            {
                settings.ShowChangelogOnUpdate.Value = !disabled;
                settings.ChangelogPreferenceInitialized = true;
                settings.TransientState.UiPersistence.MarkOverlayChange();
            }
            bool closed = ImGui.Button("Close");
            if (closed)
            {
                if (acknowledge)
                {
                    settings.ChangelogAcknowledgedRelease = release.Tag;
                    settings.ChangelogAcknowledgedPublishedAt = release.PublishedAt;
                    settings.TransientState.UiPersistence.MarkOverlayChange();
                }
                IsShowing = false;
                ImGui.CloseCurrentPopup();
            }
            ImGui.EndPopup();
            return closed;
        }

        private static ImGuiViewportPtr CenterPopup(bool afterStatus = false)
        {
            ImGuiViewportPtr viewport = ImGui.GetMainViewport();
            var center = new NumericsVector2(viewport.WorkPos.X + viewport.WorkSize.X / 2, viewport.WorkPos.Y + viewport.WorkSize.Y / 2);
            ImGui.SetNextWindowPos(center, afterStatus ? ImGuiCond.Always : ImGuiCond.Appearing, new NumericsVector2(0.5f, 0.5f));
            return viewport;
        }

        private static void DrawSpans(IReadOnlyList<ChangelogSpan> spans)
        {
            float right = ImGui.GetCursorScreenPos().X + ImGui.GetContentRegionAvail().X;
            bool hasPrevious = false;
            float previousRight = 0;
            foreach (var span in spans)
            {
                foreach (string token in span.Tokens)
                {
                    if (token.Length == 0) continue;
                    float width = ImGui.CalcTextSize(token).X;
                    bool sameLine = hasPrevious && previousRight + width <= right;
                    if (sameLine) ImGui.SameLine(0, 0);
                    if (!sameLine && string.IsNullOrWhiteSpace(token)) continue;

                    if (span.Kind == ChangelogSpanKind.Link && span.Url != null)
                        ImGui.TextLinkOpenURL(token, span.Url);
                    else
                    {
                        Vector4 color = span.Kind switch
                        {
                            ChangelogSpanKind.Code => new Vector4(1f, 0.78f, 0.3f, 1),
                            ChangelogSpanKind.Strong => new Vector4(0.95f, 0.96f, 0.98f, 1),
                            _ => new Vector4(0.78f, 0.81f, 0.85f, 1)
                        };
                        ImGui.PushStyleColor(ImGuiCol.Text, color);
                        ImGui.TextUnformatted(token);
                        ImGui.PopStyleColor();
                    }
                    previousRight = ImGui.GetItemRectMax().X;
                    hasPrevious = true;
                }
            }
        }
    }
}
