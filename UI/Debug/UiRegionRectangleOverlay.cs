namespace ClickIt.UI.Debug
{
    /// <summary>
    /// Debug-only overlay: draws the AreaService UI-region rectangles (blocked screen regions)
    /// every frame via the ImGui foreground draw list when Debug Mode and its setting are enabled.
    /// </summary>
    internal sealed class UiRegionRectangleOverlay(ClickItSettings settings, AreaService areaService)
    {
        private readonly ClickItSettings _settings = settings;
        private readonly AreaService _areaService = areaService;

        private static readonly Vector4 FullScreenColor = ToVec4(Color.LightSkyBlue);
        private static readonly Vector4 LifeColor = ToVec4(Color.Red);
        private static readonly Vector4 SkillsColor = ToVec4(Color.DeepSkyBlue);
        private static readonly Vector4 BuffsColor = ToVec4(Color.HotPink);
        private static readonly Vector4 DebuffsColor = ToVec4(Color.MediumPurple);
        private static readonly Vector4 ChatColor = ToVec4(Color.Green);
        private static readonly Vector4 MapColor = ToVec4(Color.Pink);
        private static readonly Vector4 XpBarColor = ToVec4(Color.Orange);
        private static readonly Vector4 DelveColor = ToVec4(Color.DarkOrange);
        private static readonly Vector4 ButtonsColor = ToVec4(Color.Cyan);
        private static readonly Vector4 QuestTrackerColor = ToVec4(Color.MediumPurple);

        internal static bool IsEnabled(ClickItSettings settings)
            => settings.DebugMode.Value && settings.DebugShowUnclickableScreenRegions.Value;

        internal void Render()
        {
            if (!IsEnabled(_settings))
                return;

            ImDrawListPtr draw = ImGui.GetForegroundDrawList();

            // The screen bounds are only a reference frame; individual blocked regions carry labels.
            DrawRect(draw, _areaService.FullScreenRectangle, FullScreenColor);
            DrawRect(draw, _areaService.HealthSquareRectangle, LifeColor, "HP Orb");
            DrawRect(draw, _areaService.FlaskRectangle, LifeColor, "Flasks");
            DrawRect(draw, _areaService.FlaskTertiaryRectangle, LifeColor, "Flasks", clipTopRight: HostGame.IsPoE2);
            DrawRect(draw, _areaService.SkillsRectangle, SkillsColor, "Skills");
            DrawRect(draw, _areaService.SkillsTertiaryRectangle, SkillsColor, "Skills", clipTopLeft: HostGame.IsPoE2);
            DrawRect(draw, _areaService.ManaSquareRectangle, SkillsColor, "Mana Orb");
            DrawRects(draw, _areaService.NotificationChildRectangles, ButtonsColor, "Notification");
            DrawRect(draw, _areaService.ChatPanelBlockedRectangle, ChatColor, AreaBlockedRectangleResolver.GetLabel(AreaBlockedRectangleKind.ChatPanel));
            if (HostGame.IsPoE2)
                DrawRect(draw, _areaService.ChatInvisBlockedRectangle, ChatColor, AreaBlockedRectangleResolver.GetLabel(AreaBlockedRectangleKind.ChatInvis));
            DrawRect(draw, _areaService.NotificationButtonsBlockedRectangle, ButtonsColor, AreaBlockedRectangleResolver.GetLabel(AreaBlockedRectangleKind.NotificationButtons));
            DrawRect(draw, _areaService.MapPanelBlockedRectangle, MapColor, AreaBlockedRectangleResolver.GetLabel(AreaBlockedRectangleKind.MapPanel));
            DrawRect(draw, _areaService.XpBarBlockedRectangle, XpBarColor, AreaBlockedRectangleResolver.GetLabel(AreaBlockedRectangleKind.XpBar));
            DrawRect(draw, _areaService.DelveBlockedRectangle, DelveColor, AreaBlockedRectangleResolver.GetLabel(AreaBlockedRectangleKind.Delve));
            if (HostGame.IsPoE2)
                DrawRect(draw, _areaService.DeliriumBarBlockedRectangle, DebuffsColor, "Delirium Bar (ignored during Ritual)");
            DrawRects(draw, _areaService.ButtonRectangles, ButtonsColor, "Button");
            if (HostGame.IsPoE2)
            {
                var (detonator, undo, _) = _areaService.ExpeditionControls;
                DrawRect(draw, detonator, ButtonsColor, AreaBlockedRectangleResolver.GetLabel(AreaBlockedRectangleKind.Detonator));
                DrawRect(draw, undo, ButtonsColor, AreaBlockedRectangleResolver.GetLabel(AreaBlockedRectangleKind.DetonatorUndo));
            }

            DrawRect(draw, _areaService.BuffsRectangle, BuffsColor, "Buffs");
            DrawRect(draw, _areaService.DebuffsRectangle, DebuffsColor, "Debuffs");
            DrawRects(draw, _areaService.QuestTrackerBlockedRectangles, QuestTrackerColor, "Quest Tracker");
        }

        // AreaService rectangles are standard X/Y/W/H client coordinates.
        internal static bool TryGetDrawRect(RectangleF rect, out NumericsVector2 min, out NumericsVector2 max)
        {
            if (rect.Width <= 0f || rect.Height <= 0f)
            {
                min = default;
                max = default;
                return false;
            }

            min = new NumericsVector2(rect.X, rect.Y);
            max = new NumericsVector2(rect.X + rect.Width, rect.Y + rect.Height);
            return true;
        }

        private static void DrawRect(ImDrawListPtr draw, RectangleF rect, Vector4 color, string? label = null, bool clipTopRight = false, bool clipTopLeft = false)
        {
            if (!TryGetDrawRect(rect, out NumericsVector2 min, out NumericsVector2 max))
                return;
            uint colorU32 = ImGui.GetColorU32(color);
            if (clipTopRight)
            {
                NumericsVector2 topEnd = new(min.X + rect.Width * BlockedAreaHitTestEngine.PoE2OuterTopWidthRatio, min.Y);
                NumericsVector2 bottomLeft = new(min.X, max.Y);
                draw.AddLine(min, topEnd, colorU32);
                draw.AddLine(topEnd, max, colorU32);
                draw.AddLine(max, bottomLeft, colorU32);
                draw.AddLine(bottomLeft, min, colorU32);
            }
            else if (clipTopLeft)
            {
                NumericsVector2 topStart = new(min.X + rect.Width * (1f - BlockedAreaHitTestEngine.PoE2OuterTopWidthRatio), min.Y);
                NumericsVector2 topRight = new(max.X, min.Y);
                NumericsVector2 bottomLeft = new(min.X, max.Y);
                draw.AddLine(topStart, topRight, colorU32);
                draw.AddLine(topRight, max, colorU32);
                draw.AddLine(max, bottomLeft, colorU32);
                draw.AddLine(bottomLeft, topStart, colorU32);
            }
            else
                draw.AddRect(min, max, colorU32);

            if (string.IsNullOrWhiteSpace(label))
                return;

            NumericsVector2 textSize = ImGui.CalcTextSize(label);
            NumericsVector2 textPosition = new(
                rect.X + ((rect.Width - textSize.X) * 0.5f),
                rect.Y + ((rect.Height - textSize.Y) * 0.5f));
            draw.AddText(textPosition, colorU32, label);
        }

        private static void DrawRects(ImDrawListPtr draw, IReadOnlyList<RectangleF> rects, Vector4 color, string label)
        {
            for (int i = 0; i < rects.Count; i++)
                DrawRect(draw, rects[i], color, label);
        }

        private static Vector4 ToVec4(Color c)
            => new(c.R / 255f, c.G / 255f, c.B / 255f, c.A / 255f);
    }
}
