namespace ClickIt.Features.Altars
{
    internal sealed class AltarScanPipeline(
        AltarComponentStore altarStore,
        AltarServiceDebugInfo debugInfo,
        AltarComponentFactory componentFactory,
        BreakdownRecorder? recordBreakdown = null)
    {
        private readonly AltarComponentStore _altarStore = altarStore;
        private readonly AltarServiceDebugInfo _debugInfo = debugInfo;
        private readonly AltarComponentFactory _componentFactory = componentFactory;
        private readonly BreakdownRecorder? _recordBreakdown = recordBreakdown;
        private List<LabelOnGround>? _lastProcessedLabels;
        private bool _lastScanFoundAltarLabels;
        private (bool Exarch, bool Eater) _lastIncludedTypes;

        internal void ProcessScan(
            TimeCache<List<LabelOnGround>>? cachedLabels,
            bool includeExarch,
            bool includeEater)
        {
            List<LabelOnGround>? labelsFromCache = cachedLabels?.Value;
            if (labelsFromCache == null || labelsFromCache.Count == 0)
            {
                _debugInfo.ResetForScan(DateTime.Now);
                _altarStore.Clear();
                _lastProcessedLabels = null;
                _lastScanFoundAltarLabels = false;
                _debugInfo.AddDebugStage("AltarScan: no labels, store cleared");
                return;
            }

            // The read model returns the same list reference while the visible label set is unchanged — skip the per-label element-tree walk and component rebuild (warmed components stay valid; the store prunes invalid ones on the next real label-set change). Re-process if the store was cleared externally so it re-populates even with an unchanged label set.
            if (ReferenceEquals(labelsFromCache, _lastProcessedLabels)
                && _lastIncludedTypes == (includeExarch, includeEater)
                && (!_lastScanFoundAltarLabels || _altarStore.GetComponentCount() > 0))
                return;

            _debugInfo.ResetForScan(DateTime.Now);
            _lastProcessedLabels = labelsFromCache;
            if (_lastIncludedTypes != (includeExarch, includeEater))
            {
                _altarStore.RemoveWhere(component => component.AltarType switch
                {
                    AltarType.SearingExarch => !includeExarch,
                    AltarType.EaterOfWorlds => !includeEater,
                    _ => true
                });
                _lastIncludedTypes = (includeExarch, includeEater);
            }

            long labelsStart = Stopwatch.GetTimestamp();
            long labelsAllocStart = GC.GetAllocatedBytesForCurrentThread();
            List<LabelOnGround> altarLabels = AltarScanner.CollectVisibleAltarLabels(
                cachedLabels,
                includeExarch,
                includeEater,
                _debugInfo);
            double labelsMs = (Stopwatch.GetTimestamp() - labelsStart) * 1000.0 / Stopwatch.Frequency;
            long labelsBytes = GC.GetAllocatedBytesForCurrentThread() - labelsAllocStart;
            if (altarLabels.Count == 0)
            {
                _lastScanFoundAltarLabels = false;
                _altarStore.Clear();
                _debugInfo.AddDebugStage("AltarScan: no altar labels, store cleared");
                return;
            }
            _lastScanFoundAltarLabels = true;
            _debugInfo.AddDebugStage($"AltarScan: {altarLabels.Count} altar label(s) found");

            long buildStart = Stopwatch.GetTimestamp();
            long buildAllocStart = GC.GetAllocatedBytesForCurrentThread();
            ProcessLabels(altarLabels);
            double buildMs = (Stopwatch.GetTimestamp() - buildStart) * 1000.0 / Stopwatch.Frequency;
            long buildBytes = GC.GetAllocatedBytesForCurrentThread() - buildAllocStart;

            if (_recordBreakdown != null)
            {
                Span<long> bytes = stackalloc long[2];
                Span<double> ms = stackalloc double[2];
                bytes[0] = labelsBytes; ms[0] = labelsMs;
                bytes[1] = buildBytes; ms[1] = buildMs;
                _recordBreakdown.Invoke(bytes, ms);
            }
        }

        internal void ProcessLabels(List<LabelOnGround> altarLabels)
        {
            var elementsToProcess = AltarScanner.CollectElementsWithEntities(altarLabels);
            _debugInfo.ElementsFound = elementsToProcess.Count;
            _debugInfo.AddDebugStage($"AltarScan: {elementsToProcess.Count} element(s) to process");

            _altarStore.RemoveWhere(AltarComponentValidation.ShouldRemoveInvalidCachedComponent);

            foreach ((Element? element, string path, Entity? entity, LabelOnGround label) in elementsToProcess)
            {
                if (element == null)
                    continue;

                AltarType altarType = AltarScanner.DetermineAltarType(path);
                PrimaryAltarComponent altarComponent = _componentFactory.CreateFromElement(element, altarType);
                altarComponent.SourceEntity = entity;
                altarComponent.SourceLabel = label;

                if (!TryValidate(altarComponent))
                    continue;

                bool wasAdded = _altarStore.Add(altarComponent);
                AltarComponentFactory.WarmAddedData(altarComponent, wasAdded);
                _debugInfo.RecordProcessedComponent(altarType, wasAdded);
                _debugInfo.AddDebugStage(wasAdded
                    ? $"AltarScan: added {altarType} component (store={_altarStore.GetComponentCount()})"
                    : $"AltarScan: {altarType} component already tracked (duplicate)");
            }
        }

        private bool TryValidate(PrimaryAltarComponent altarComponent)
        {
            bool isValid = AltarComponentValidation.IsComponentComplete(altarComponent);
            if (!isValid)
            {
                _debugInfo.RecordInvalidComponent("Invalid altar component - missing parts");
                _debugInfo.AddDebugStage($"AltarScan: invalid component skipped ({altarComponent.AltarType})");
            }

            return isValid;
        }
    }
}
