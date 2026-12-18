namespace ClickIt.Features.Altars
{
    /// <summary>
    /// Owns the altar choice overlay. Pure per-frame draw of the cached altar snapshot — the heavy
    /// mod parsing runs on the altar scan coroutine and each PrimaryAltarComponent caches its
    /// validity (1s) and weights (5s) via TimedValueCache. Fresh element rects per frame so the
    /// boxes follow the player at full refresh rate.
    /// </summary>
    public sealed class AltarOverlay : IOverlay
    {
        private static readonly Vector2 Offset120_Minus60 = new(120, -80);
        private static readonly Vector2 Offset120_Minus25 = new(120, -25);
        private static readonly Vector2 Offset5_Minus32 = new(5, -32);
        private static readonly Vector2 Offset5_Minus20 = new(5, -20);
        private static readonly Vector2 Offset10_Minus32 = new(10, -32);
        private static readonly Vector2 Offset10_Minus20 = new(10, -20);
        private static readonly Vector2 Offset10_5 = new(10, 5);
        private static readonly Color WeightWinColor = Color.LawnGreen;
        private static readonly Color WeightLoseColor = Color.OrangeRed;
        private static readonly Color WeightTieColor = Color.Yellow;

        private readonly AltarService? _altarService;
        private readonly WeightCalculator _weightCalculator;
        private readonly AltarChoiceEvaluator _altarChoiceEvaluator;
        private readonly Action<string, int> _logMessage;

        public AltarOverlay(WeightCalculator weightCalculator, AltarChoiceEvaluator altarChoiceEvaluator, AltarService? altarService, Action<string, int>? logMessage)
        {
            _weightCalculator = weightCalculator;
            _altarChoiceEvaluator = altarChoiceEvaluator;
            _altarService = altarService;
            _logMessage = logMessage ?? ((msg, frame) => { });
        }

        public string Name => "Altar";

        public RenderSection Section => RenderSection.AltarOverlay;

        public OverlayRefreshPolicy RefreshPolicy => OverlayRefreshPolicy.None;

        public TimingChannel? RefreshTimingChannel => null;

        public ProcessingSection ProcessingSection => ProcessingSection.Altar;

        public bool IsEnabled(ClickItSettings settings)
            => (settings.HighlightExarchAltars.Value || settings.HighlightEaterAltars.Value)
                && (_altarService?.GetAltarComponentCount() ?? 0) > 0;

        public void Refresh(OverlayRefreshContext ctx)
        {
        }

        public void Draw(OverlayRenderContext ctx)
        {
            IReadOnlyList<PrimaryAltarComponent>? altarSnapshot = _altarService?.GetAltarComponentsReadOnly();
            if (altarSnapshot == null || altarSnapshot.Count == 0)
                return;

            foreach (PrimaryAltarComponent altar in altarSnapshot)
            {
                bool showOverlay = altar.AltarType switch
                {
                    AltarType.SearingExarch => ctx.Settings.HighlightExarchAltars.Value,
                    AltarType.EaterOfWorlds => ctx.Settings.HighlightEaterAltars.Value,
                    _ => false
                };
                if (showOverlay)
                    RenderSingleAltar(ctx.DrawQueue, ctx.WindowArea, ctx.GameController, altar);
            }
        }

        private void RenderSingleAltar(DeferredDrawQueue drawQueue, RectangleF windowArea, GameController? gameController, PrimaryAltarComponent altar)
        {
            if (altar.SourceEntity != null && (altar.SourceLabel is not { } label || !IsSourceLabelVisible(label)))
                return;

            // Mod recognition controls whether automation may choose, but it must not suppress the warning overlay for unmatched mods.
            if (!AreModElementsVisible(altar))
            {
                return;
            }

            AltarWeights? altarWeights = altar.GetCachedWeights(_weightCalculator.CalculateAltarWeights);

            if (!altarWeights.HasValue)
            {
                return;
            }

            if (!LabelGeometry.TryGetElementRect(altar.TopMods?.Element, out RectangleF topModsRect)
                || !LabelGeometry.TryGetElementRect(altar.BottomMods?.Element, out RectangleF bottomModsRect)
                || !AreUsableOverlayRectangles(topModsRect, bottomModsRect))
            {
                return;
            }

            // Skip altars whose mods have left the window: the stale element rect would otherwise draw a box near a screen corner.
            if (windowArea.Width <= 0 || windowArea.Height <= 0
                || (!LabelGeometry.IsRectOnScreen(topModsRect, windowArea) && !LabelGeometry.IsRectOnScreen(bottomModsRect, windowArea)))
            {
                return;
            }

            // Production altars come from ground labels. Their option elements can remain
            // visible after the world object leaves view, so check the world projection too.
            if (altar.SourceEntity is { } entity
                && (!TryProjectSource(gameController, entity, out Vector2 source)
                    || !IsSourceNearOptions(source, topModsRect, bottomModsRect)))
                return;

            Vector2 topModsTopLeft = topModsRect.TopLeft;
            Vector2 bottomModsTopLeft = bottomModsRect.TopLeft;

            AltarChoiceEvaluation evaluation = _altarChoiceEvaluator.EvaluateChoice(altar, altarWeights.Value, topModsRect, bottomModsRect);
            RenderChoiceEvaluation(drawQueue, evaluation, topModsRect, bottomModsRect, topModsTopLeft);

            DrawWeightTexts(drawQueue, altarWeights.Value, topModsTopLeft, bottomModsTopLeft);
        }

        internal static bool IsSourceLabelVisible(object label)
            => DynamicAccess.TryReadBool(label, DynamicAccessProfiles.IsVisible, out bool visible) && visible
                && DynamicAccess.TryGetDynamicValue(label, DynamicAccessProfiles.Label, out object? root)
                && root != null
                && DynamicAccess.TryReadBool(root, DynamicAccessProfiles.IsValid, out bool valid) && valid
                && DynamicAccess.TryReadBool(root, DynamicAccessProfiles.IsVisible, out bool rootVisible) && rootVisible;

        internal static bool TryProjectSource(GameController? gameController, Entity entity, out Vector2 source)
        {
            source = default;
            try
            {
                var camera = gameController?.IngameState?.Camera;
                if (camera == null || !entity.IsValid)
                    return false;

                NumericsVector2 point = camera.WorldToScreen(entity.GetClickItWorldPosition());
                source = new(point.X, point.Y);
                return float.IsFinite(point.X) && float.IsFinite(point.Y);
            }
            catch
            {
                return false;
            }
        }

        internal static bool IsSourceNearOptions(Vector2 source, RectangleF top, RectangleF bottom)
        {
            float horizontalAllowance = SystemMath.Max(top.Width, bottom.Width) / 2f;
            float verticalAllowance = bottom.Bottom - top.Top;
            return source.X >= SystemMath.Min(top.Left, bottom.Left) - horizontalAllowance
                && source.X <= SystemMath.Max(top.Right, bottom.Right) + horizontalAllowance
                && source.Y >= top.Top
                && source.Y <= bottom.Bottom + verticalAllowance;
        }

        private static bool AreModElementsVisible(PrimaryAltarComponent altar)
        {
            try
            {
                Element? top = altar.TopMods?.Element;
                Element? bottom = altar.BottomMods?.Element;
                return top?.IsValid == true && bottom?.IsValid == true
                    && DynamicAccess.TryReadBool(top, DynamicAccessProfiles.IsVisible, out bool topVisible) && topVisible
                    && DynamicAccess.TryReadBool(bottom, DynamicAccessProfiles.IsVisible, out bool bottomVisible) && bottomVisible;
            }
            catch
            {
                return false;
            }
        }

        internal static bool AreUsableOverlayRectangles(RectangleF top, RectangleF bottom)
            => AltarChoiceEvaluator.IsValidRectangles(top, bottom)
                && float.IsFinite(top.X) && float.IsFinite(top.Y) && float.IsFinite(top.Width) && float.IsFinite(top.Height)
                && float.IsFinite(bottom.X) && float.IsFinite(bottom.Y) && float.IsFinite(bottom.Width) && float.IsFinite(bottom.Height)
                && top.Bottom <= bottom.Top;

        private static Color GetWeightColor(decimal weight1, decimal weight2, Color winColor, Color loseColor, Color tieColor)
        {
            if (weight1 > weight2) return winColor;
            if (weight2 > weight1) return loseColor;
            return tieColor;
        }

        private void DrawWeightTexts(DeferredDrawQueue drawQueue, AltarWeights weights, Vector2 topModsTopLeft, Vector2 bottomModsTopLeft)
        {
            drawQueue.EnqueueText($"Upside: {weights.TopUpsideWeight}", topModsTopLeft + Offset5_Minus32, WeightWinColor, 14);
            drawQueue.EnqueueText($"Downside: {weights.TopDownsideWeight}", topModsTopLeft + Offset5_Minus20, WeightLoseColor, 14);
            drawQueue.EnqueueText($"Upside: {weights.BottomUpsideWeight}", bottomModsTopLeft + Offset10_Minus32, WeightWinColor, 14);
            drawQueue.EnqueueText($"Downside: {weights.BottomDownsideWeight}", bottomModsTopLeft + Offset10_Minus20, WeightLoseColor, 14);
            Color topWeightColor = GetWeightColor(weights.TopWeight, weights.BottomWeight, WeightWinColor, WeightLoseColor, WeightTieColor);
            Color bottomWeightColor = GetWeightColor(weights.BottomWeight, weights.TopWeight, WeightWinColor, WeightLoseColor, WeightTieColor);
            drawQueue.EnqueueText($"{weights.TopWeight}", topModsTopLeft + Offset10_5, topWeightColor, 18);
            drawQueue.EnqueueText($"{weights.BottomWeight}", bottomModsTopLeft + Offset10_5, bottomWeightColor, 18);
        }

        private void RenderChoiceEvaluation(DeferredDrawQueue drawQueue, AltarChoiceEvaluation evaluation, RectangleF topModsRect, RectangleF bottomModsRect, Vector2 topModsTopLeft)
        {
            Vector2 textPos1 = new(topModsTopLeft.X + 120f, topModsTopLeft.Y - 32f);
            Vector2 textPos2 = topModsTopLeft + Offset120_Minus25;

            switch (evaluation.Outcome)
            {
                case AltarChoiceOutcome.InvalidRectangles:
                    drawQueue.EnqueueText("Invalid altar rectangles detected", textPos1, Color.Red, 30);
                    break;
                case AltarChoiceOutcome.UnmatchedMods:
                    DrawFailedToMatchModText(drawQueue, textPos1);
                    DrawRedFrames(drawQueue, topModsRect, bottomModsRect);
                    break;
                case AltarChoiceOutcome.UnrecognizedTopUpside:
                case AltarChoiceOutcome.UnrecognizedTopDownside:
                case AltarChoiceOutcome.UnrecognizedBottomUpside:
                case AltarChoiceOutcome.UnrecognizedBottomDownside:
                    DrawUnrecognizedWeightText(drawQueue, evaluation.UnrecognizedWeightType ?? string.Empty, evaluation.UnrecognizedMods ?? [], textPos1);
                    DrawYellowFrames(drawQueue, topModsRect, bottomModsRect);
                    break;
                case AltarChoiceOutcome.HighValueTopChosen:
                    drawQueue.EnqueueText("Override Triggered: Valuable Upside", textPos1, Color.LawnGreen, 30);
                    drawQueue.EnqueueFrame(topModsRect, Color.LawnGreen, 3);
                    drawQueue.EnqueueFrame(bottomModsRect, Color.OrangeRed, 2);
                    break;
                case AltarChoiceOutcome.HighValueBottomChosen:
                    drawQueue.EnqueueText("Override Triggered: Valuable Upside", textPos1, Color.LawnGreen, 30);
                    drawQueue.EnqueueFrame(topModsRect, Color.OrangeRed, 2);
                    drawQueue.EnqueueFrame(bottomModsRect, Color.LawnGreen, 3);
                    break;
                case AltarChoiceOutcome.BothDangerousManual:
                    drawQueue.EnqueueText("Override Triggered: Dangerous Downside", textPos1, Color.Orange, 30);
                    drawQueue.EnqueueFrame(topModsRect, Color.OrangeRed, 2);
                    drawQueue.EnqueueFrame(bottomModsRect, Color.OrangeRed, 2);
                    _logMessage("[RenderChoiceEvaluation] BOTH DANGEROUS CASE - both sides >= threshold", 10);
                    break;
                case AltarChoiceOutcome.DangerousTopChooseBottom:
                    drawQueue.EnqueueText("Override Triggered: Dangerous Downside", textPos1, Color.LawnGreen, 30);
                    drawQueue.EnqueueFrame(topModsRect, Color.OrangeRed, 3);
                    drawQueue.EnqueueFrame(bottomModsRect, Color.LawnGreen, 2);
                    break;
                case AltarChoiceOutcome.DangerousBottomChooseTop:
                    drawQueue.EnqueueText("Override Triggered: Dangerous Downside", textPos1, Color.LawnGreen, 30);
                    drawQueue.EnqueueFrame(topModsRect, Color.LawnGreen, 2);
                    drawQueue.EnqueueFrame(bottomModsRect, Color.OrangeRed, 3);
                    break;
                case AltarChoiceOutcome.BothLowValueManual:
                    drawQueue.EnqueueText($"Both options have low value modifiers (weight <= {evaluation.Threshold}), you should choose.", textPos1, Color.Orange, 30);
                    DrawYellowFrames(drawQueue, topModsRect, bottomModsRect);
                    break;
                case AltarChoiceOutcome.TopLowValueChooseBottom:
                    drawQueue.EnqueueText("Override Triggered: Unvaluable Upside", textPos1, Color.Yellow, 30);
                    drawQueue.EnqueueFrame(topModsRect, Color.OrangeRed, 3);
                    drawQueue.EnqueueFrame(bottomModsRect, Color.LawnGreen, 2);
                    break;
                case AltarChoiceOutcome.BottomLowValueChooseTop:
                    drawQueue.EnqueueText("Override Triggered: Unvaluable Upside", textPos1, Color.Yellow, 30);
                    drawQueue.EnqueueFrame(topModsRect, Color.LawnGreen, 2);
                    drawQueue.EnqueueFrame(bottomModsRect, Color.OrangeRed, 3);
                    break;
                case AltarChoiceOutcome.BothBelowMinimumManual:
                    drawQueue.EnqueueText($"Both options have final weights below the minimum threshold ({evaluation.Threshold}) - please choose manually.", textPos1, Color.Orange, 30);
                    DrawYellowFrames(drawQueue, topModsRect, bottomModsRect);
                    break;
                case AltarChoiceOutcome.TopBelowMinimumChooseBottom:
                    drawQueue.EnqueueText("Override Triggered: Minimum Weight", textPos1, Color.Yellow, 30);
                    drawQueue.EnqueueFrame(topModsRect, Color.OrangeRed, 3);
                    drawQueue.EnqueueFrame(bottomModsRect, Color.LawnGreen, 2);
                    break;
                case AltarChoiceOutcome.BottomBelowMinimumChooseTop:
                    drawQueue.EnqueueText("Override Triggered: Minimum Weight", textPos1, Color.Yellow, 30);
                    drawQueue.EnqueueFrame(topModsRect, Color.LawnGreen, 2);
                    drawQueue.EnqueueFrame(bottomModsRect, Color.OrangeRed, 3);
                    break;
                case AltarChoiceOutcome.TopWeightHigher:
                    drawQueue.EnqueueFrame(topModsRect, Color.LawnGreen, 3);
                    drawQueue.EnqueueFrame(bottomModsRect, Color.OrangeRed, 2);
                    break;
                case AltarChoiceOutcome.BottomWeightHigher:
                    drawQueue.EnqueueFrame(topModsRect, Color.OrangeRed, 2);
                    drawQueue.EnqueueFrame(bottomModsRect, Color.LawnGreen, 3);
                    break;
                case AltarChoiceOutcome.EqualWeightHigherTopUpsideChosen:
                case AltarChoiceOutcome.EqualWeightRandomTopChosen:
                    drawQueue.EnqueueText(evaluation.Outcome == AltarChoiceOutcome.EqualWeightRandomTopChosen
                        ? "Random tie-break" : "Override Triggered: Higher Upside", textPos1, Color.LawnGreen, 30);
                    drawQueue.EnqueueFrame(topModsRect, Color.LawnGreen, 3);
                    drawQueue.EnqueueFrame(bottomModsRect, Color.OrangeRed, 2);
                    break;
                case AltarChoiceOutcome.EqualWeightHigherBottomUpsideChosen:
                case AltarChoiceOutcome.EqualWeightRandomBottomChosen:
                    drawQueue.EnqueueText(evaluation.Outcome == AltarChoiceOutcome.EqualWeightRandomBottomChosen
                        ? "Random tie-break" : "Override Triggered: Higher Upside", textPos1, Color.LawnGreen, 30);
                    drawQueue.EnqueueFrame(topModsRect, Color.OrangeRed, 2);
                    drawQueue.EnqueueFrame(bottomModsRect, Color.LawnGreen, 3);
                    break;
                case AltarChoiceOutcome.EqualWeightsManual:
                    drawQueue.EnqueueText("Mods have equal weight, you should choose.", textPos2, Color.Orange, 30);
                    DrawYellowFrames(drawQueue, topModsRect, bottomModsRect);
                    break;
                default:
                    break;
            }
        }

        private void DrawUnrecognizedWeightText(DeferredDrawQueue drawQueue, string weightType, string[] mods, Vector2 position)
        {
            if (mods == null || mods.Length == 0) return;

            StringBuilder modsText = new();
            bool first = true;
            for (int i = 0; i < mods.Length; i++)
            {
                if (!string.IsNullOrEmpty(mods[i]))
                {
                    if (!first) modsText.Append('\n');
                    modsText.Append($"{i + 1}:{mods[i]}");
                    first = false;
                }
            }

            if (modsText.Length > 0)
            {
                drawQueue.EnqueueText($"{weightType} weights couldn't be recognised\n{modsText}\nPlease report this as a bug on github", position, Color.Orange, 30);
            }
        }

        private void DrawFailedToMatchModText(DeferredDrawQueue drawQueue, Vector2 position)
        {
            drawQueue.EnqueueText("Failed to match mod - unable to determine best choice.\nPlease report this as a bug on github", position, Color.Red, 30);
        }

        private void DrawRedFrames(DeferredDrawQueue drawQueue, RectangleF topModsRect, RectangleF bottomModsRect)
        {
            if (!AltarChoiceEvaluator.IsValidRectangles(topModsRect, bottomModsRect)) return;
            drawQueue.EnqueueFrame(topModsRect, Color.Red, 2);
            drawQueue.EnqueueFrame(bottomModsRect, Color.Red, 2);
        }

        private void DrawYellowFrames(DeferredDrawQueue drawQueue, RectangleF topModsRect, RectangleF bottomModsRect)
        {
            if (!AltarChoiceEvaluator.IsValidRectangles(topModsRect, bottomModsRect)) return;
            drawQueue.EnqueueFrame(topModsRect, Color.Yellow, 2);
            drawQueue.EnqueueFrame(bottomModsRect, Color.Yellow, 2);
        }
    }
}
