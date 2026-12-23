namespace ClickIt.Core.Runtime
{
    public sealed class PluginServices
    {
        internal PluginServices()
        {
        }

        public PerformanceMonitor? PerformanceMonitor { get; set; }
        public ErrorHandler? ErrorHandler { get; set; }
        public TimeCache<List<LabelOnGround>>? CachedLabels { get; set; }
        internal LabelReadModelService? LabelReadModelService { get; set; }
        internal PluginPricingRuntime? PricingRuntime { get; set; }
        public AreaService? AreaService { get; set; }
        public AltarService? AltarService { get; set; }
        public ShrineService? ShrineService { get; set; }
        public LabelFilterPort? LabelFilterPort { get; set; }
        internal LabelDebugService? LabelDebugService { get; set; }
        internal LazyModeBlockerService? LazyModeBlockerService { get; set; }
        internal InventoryProbeService? InventoryProbeService { get; set; }
        internal InventoryInteractionPolicy? InventoryInteractionPolicy { get; set; }
        internal ClickAutomationSupport? ClickAutomationSupport { get; set; }
        public ClickAutomationPort? ClickAutomationPort { get; set; }
        public PathfindingService? PathfindingService { get; set; }
        public AlertService? AlertService { get; set; }
        public InputHandler? InputHandler { get; set; }
        internal LinkAutomationService? LinkAutomationService { get; set; }
        internal ContingencyPlanAutomationService? ContingencyPlanAutomationService { get; set; }
        internal ContingencyPlanAutomationService? WhispersAutomationService { get; set; }
        internal CooldownSkillAutomationService? CooldownSkillAutomationService { get; set; }
        public WeightCalculator? WeightCalculator { get; set; }
        public BlightService? BlightService { get; set; }

        internal void Clear()
        {
            PerformanceMonitor = null;
            ErrorHandler = null;
            CachedLabels = null;
            LabelReadModelService = null;
            PricingRuntime = null;
            AreaService = null;
            AltarService = null;
            ShrineService = null;
            LabelFilterPort = null;
            LabelDebugService = null;
            LazyModeBlockerService = null;
            InventoryProbeService = null;
            InventoryInteractionPolicy = null;
            ClickAutomationSupport = null;
            ClickAutomationPort = null;
            PathfindingService = null;
            AlertService = null;
            InputHandler = null;
            LinkAutomationService = null;
            ContingencyPlanAutomationService = null;
            WhispersAutomationService = null;
            CooldownSkillAutomationService = null;
            WeightCalculator = null;
            BlightService = null;
        }
    }
}
