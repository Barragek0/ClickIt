namespace ClickIt.Tests.Features.Labels.Application
{
    using global::ClickIt.Features.Pricing;

    [TestClass]
    [DoNotParallelize]
    public class LabelFilterPortSnapshotTests
    {
        [TestCleanup]
        public void Cleanup() => EntityEventHub.Instance.Dispose();

        [TestMethod]
        [TestCategory("Regression")]
        public void CachedItem_RechecksLabelIdentityAndCurrentSettings()
        {
            var settings = new ClickItSettings();
            settings.WalkTowardOffscreenLabels.Value = true;
            settings.ClickItems.Value = true;
            settings.Pricing = new() { Pickup = new() { Enabled = true, Unit = "divine", DivineAmount = 1m } };
            settings.ItemTypeWhitelistIds = ["currency"];
            settings.ItemTypeBlacklistIds = [];
            var filter = new LabelFilterPort(settings, new EssenceService(settings),
                new ErrorHandler(settings, static (_, _) => { }, static (_, _) => { }), null);
            var cache = (GroundLabelSnapshotCache)RuntimeMemberAccessor.GetRequiredMemberValue(filter, "_groundLabelSnapshots")!;
            var element = new SnapshotElement { DisplayedText = "Vaal Orb" };
            var label = new LabelProbe { Label = element };
            SetAddress(label, 100);
            SetAddress(element, 200);
            var snapshot = new GroundLabelSnapshotCache.Snapshot(42, new NumericsVector2(12, 13),
                "Metadata/Items/Currency/CurrencyCorrupt", "Vaal Orb", null, 100, 200, "Vaal Orb");
            snapshot = Observe(cache, snapshot);
            ILabelInteractionPort port = filter;

            port.HasCachedGroundLabels.Should().BeTrue();
            var copies = new GroundLabelSnapshotCache.Snapshot[1];
            port.CopyCachedGroundLabels(copies, out _).Should().Be(1);
            copies[0].Should().Be(snapshot);
            port.IsCachedGroundLabelAllowed(snapshot).Should().BeTrue();
            port.TryGetCachedGroundItem(label, out var actual).Should().BeTrue();
            actual.Should().Be(snapshot);

            var market = new PricingMarket(HostGame.IsPoE2 ? PricingHost.PoE2 : PricingHost.PoE1, PricingProvider.PoeNinja, "Test");
            var key = MarketItemKey.Create(MarketItemKind.Currency, "Vaal Orb");
            var quotes = new Dictionary<MarketItemKey, decimal> { [key] = 0.5m };
            var prices = new PricingSnapshot(market, DateTimeOffset.UtcNow, default,
                System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(quotes), []);
            settings.TransientState.PricingSnapshot = () => new(market, settings.Pricing, prices, 1);
            snapshot = Observe(cache, snapshot with { PriceFacts = new(MarketItemKey.Create(MarketItemKind.Currency, "Unknown"), 1) });
            port.IsCachedGroundLabelAllowed(snapshot).Should().BeTrue();
            snapshot = Observe(cache, snapshot with { PriceFacts = new(key, 1) });
            port.IsCachedGroundLabelAllowed(snapshot).Should().BeFalse();
            snapshot = Observe(cache, snapshot with { PriceFacts = new(key, 3) });
            port.IsCachedGroundLabelAllowed(snapshot).Should().BeTrue();

            settings.ItemTypeBlacklistIds.Add("unique-items");
            port.TryGetCachedGroundItem(label, out _).Should().BeTrue();
            settings.ItemTypeBlacklistIds.Remove("unique-items");

            settings.ItemTypeWhitelistIds.Remove("currency");
            settings.ItemTypeBlacklistIds.Add("currency");
            port.TryGetCachedGroundItem(label, out _).Should().BeFalse();
            port.IsCachedGroundLabelAllowed(snapshot).Should().BeFalse();
            settings.ItemTypeBlacklistIds.Remove("currency");
            settings.ItemTypeWhitelistIds.Add("currency");
            port.TryGetCachedGroundItem(label, out _).Should().BeTrue();

            element.DisplayedText = "Different item";
            port.TryGetCachedGroundItem(label, out _).Should().BeFalse();
            element.DisplayedText = "Vaal Orb";
            SetAddress(element, 201);
            port.TryGetCachedGroundItem(label, out _).Should().BeFalse();
            SetAddress(element, 200);
            settings.WalkTowardOffscreenLabels.Value = false;
            port.HasCachedGroundLabels.Should().BeFalse();
            port.TryGetCachedGroundItem(label, out _).Should().BeFalse();
            settings.WalkTowardOffscreenLabels.Value = true;
            EntityEventHub.Instance.Dispose();
            port.HasCachedGroundLabels.Should().BeFalse();
            port.CopyCachedGroundLabels(copies, out _).Should().Be(0);
            port.IsCachedGroundLabelAllowed(snapshot).Should().BeFalse();
            port.TryGetCachedGroundItem(label, out _).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void CachedPriceExemptionStillRespectsTheItemsColumns()
        {
            var settings = new ClickItSettings();
            settings.WalkTowardOffscreenLabels.Value = true;
            settings.ClickItems.Value = true;
            settings.ItemTypeWhitelistIds = ["gems"];
            settings.Pricing = new() { Pickup = new() { Enabled = true, Unit = "divine", DivineAmount = 1m } };
            var filter = new LabelFilterPort(settings, new EssenceService(settings),
                new ErrorHandler(settings, static (_, _) => { }, static (_, _) => { }), null);
            var cache = (GroundLabelSnapshotCache)RuntimeMemberAccessor.GetRequiredMemberValue(filter, "_groundLabelSnapshots")!;
            var market = new PricingMarket(HostGame.IsPoE2 ? PricingHost.PoE2 : PricingHost.PoE1, PricingProvider.PoeNinja, "Test");
            const string path = "Metadata/Items/Gems/SkillGemFireball";
            var key = MarketItemKey.Create(MarketItemKind.Item, "Fireball");
            var quotes = new Dictionary<MarketItemKey, decimal> { [key] = 0.25m };
            var prices = new PricingSnapshot(market, DateTimeOffset.UtcNow, default,
                System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(quotes), []);
            settings.TransientState.PricingSnapshot = () => new(market, settings.Pricing, prices, 1);
            var entry = Observe(cache, new GroundLabelSnapshotCache.Snapshot(43, new NumericsVector2(12, 13), path,
                "Fireball", false, 100, 200, "Fireball", PriceFacts: new(key, 1, path)));
            ILabelInteractionPort port = filter;

            port.IsCachedGroundLabelAllowed(entry).Should().BeTrue();
            settings.ItemTypeWhitelistIds.Remove("gems");
            settings.ItemTypeBlacklistIds.Add("gems");
            port.IsCachedGroundLabelAllowed(entry).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void CachedEquipment_RequiresKnownRarityWhenUniqueFilterChangesDecision()
        {
            var settings = new ClickItSettings();
            settings.WalkTowardOffscreenLabels.Value = true;
            settings.ClickItems.Value = true;
            settings.ItemTypeWhitelistIds = ["armour"];
            settings.ItemTypeBlacklistIds = ["unique-items"];
            var filter = new LabelFilterPort(settings, new EssenceService(settings),
                new ErrorHandler(settings, static (_, _) => { }, static (_, _) => { }), null);
            var cache = (GroundLabelSnapshotCache)RuntimeMemberAccessor.GetRequiredMemberValue(filter, "_groundLabelSnapshots")!;
            var element = new SnapshotElement { DisplayedText = "Iron Hat" };
            var label = new LabelProbe { Label = element };
            SetAddress(label, 100);
            SetAddress(element, 200);
            var snapshot = new GroundLabelSnapshotCache.Snapshot(42, new NumericsVector2(12, 13),
                "Metadata/Items/Armours/Helmets/Helmet1", "Iron Hat", null, 100, 200, "Iron Hat");
            ILabelInteractionPort port = filter;

            Observe(cache, snapshot);
            port.TryGetCachedGroundItem(label, out _).Should().BeFalse();
            Observe(cache, snapshot with { IsUnique = true });
            port.TryGetCachedGroundItem(label, out _).Should().BeFalse();
            Observe(cache, snapshot with { ItemId = 43, IsUnique = false });
            port.TryGetCachedGroundItem(label, out _).Should().BeTrue();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void CachedMechanic_RechecksItsToggleAndCannotBeUsedAsLoot()
        {
            var settings = new ClickItSettings();
            settings.WalkTowardOffscreenLabels.Value = true;
            settings.ClickShrines.Value = true;
            var filter = new LabelFilterPort(settings, new EssenceService(settings),
                new ErrorHandler(settings, static (_, _) => { }, static (_, _) => { }), null);
            var cache = (GroundLabelSnapshotCache)RuntimeMemberAccessor.GetRequiredMemberValue(filter, "_groundLabelSnapshots")!;
            var label = new LabelProbe();
            SetAddress(label, 100);
            var snapshot = new GroundLabelSnapshotCache.Snapshot(42, new NumericsVector2(12, 13),
                "Metadata/Shrines/Shrine", string.Empty, null, 100, 0, string.Empty, LabelMechanicId: MechanicIds.Shrines);
            snapshot = Observe(cache, snapshot);
            ILabelInteractionPort port = filter;

            port.IsCachedGroundLabelAllowed(snapshot).Should().BeTrue();
            port.TryGetCachedGroundItem(label, out _).Should().BeFalse();
            settings.ClickShrines.Value = false;
            port.IsCachedGroundLabelAllowed(snapshot).Should().BeFalse();
            settings.ClickShrines.Value = true;
            EntityEventHub.Instance.Dispose();
            port.IsCachedGroundLabelAllowed(snapshot).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void AreaChange_RejectsOldSnapshotWhenTheNextAreaReusesItsIdentity()
        {
            var settings = new ClickItSettings();
            settings.WalkTowardOffscreenLabels.Value = true;
            settings.ClickItems.Value = true;
            settings.ItemTypeWhitelistIds = ["currency"];
            settings.ItemTypeBlacklistIds = [];
            var filter = new LabelFilterPort(settings, new EssenceService(settings),
                new ErrorHandler(settings, static (_, _) => { }, static (_, _) => { }), null);
            var cache = (GroundLabelSnapshotCache)RuntimeMemberAccessor.GetRequiredMemberValue(filter, "_groundLabelSnapshots")!;
            ILabelInteractionPort port = filter;
            var previous = Observe(cache, new GroundLabelSnapshotCache.Snapshot(42, new NumericsVector2(12, 13),
                "Metadata/Items/Currency/CurrencyCorrupt", "Vaal Orb", null, 100, 200, "Vaal Orb"));
            port.IsCachedGroundLabelAllowed(previous).Should().BeTrue();

            typeof(EntityEventHub).GetMethod("OnAreaChanged", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(EntityEventHub.Instance, [null]);

            port.HasCachedGroundLabels.Should().BeFalse();
            port.IsCachedGroundLabelAllowed(previous).Should().BeFalse();

            var current = Observe(cache, previous);
            port.IsCachedGroundLabelAllowed(current).Should().BeTrue();
            port.IsCachedGroundLabelAllowed(previous).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        [DataRow(MechanicIds.Simulacrum, true)]
        [DataRow(MechanicIds.RitualInitiate, true)]
        [DataRow(MechanicIds.RitualCompleted, true)]
        [DataRow(MechanicIds.DelveSulphiteVeins, true)]
        [DataRow(MechanicIds.DelveCurrency, false)]
        [DataRow(MechanicIds.DelveResonatorStash, false)]
        [DataRow(MechanicIds.DelveFossil, false)]
        [DataRow(MechanicIds.DelveEssence, false)]
        [DataRow(MechanicIds.DelveMaps, false)]
        [DataRow(MechanicIds.DelveFlareChests, false)]
        [DataRow(MechanicIds.DelveDynamiteChests, false)]
        [DataRow(MechanicIds.DelveSpecialArmour, false)]
        [DataRow(MechanicIds.DelveSpecialTrinket, false)]
        [DataRow(MechanicIds.DelveSpecialWeapon, false)]
        [DataRow(MechanicIds.DelveFallbackArmour, false)]
        [DataRow(MechanicIds.DelveFallbackJewellery, false)]
        [DataRow(MechanicIds.DelveFallbackWeapons, false)]
        [DataRow(MechanicIds.DelveAzuriteVeins, false)]
        [DataRow(MechanicIds.DelveAzuriteOnGround, false)]
        [DataRow(MechanicIds.DelveEncounterInitiators, false)]
        [DataRow(MechanicIds.DelveCrawler, false)]
        [DataRow(MechanicIds.IceCavesFossil, false)]
        [DataRow(MechanicIds.BlightTowers, false)]
        [DataRow(MechanicIds.UltimatumWindow, false)]
        [DataRow(MechanicIds.UltimatumCursedCurrency, false)]
        public void CachedMechanic_UsesItsOwnEligibilityAndVisibleLabelIdentity(string mechanicId, bool allowed)
        {
            var settings = new ClickItSettings();
            settings.WalkTowardOffscreenLabels.Value = true;
            var toggle = mechanicId == MechanicIds.IceCavesFossil ? settings.ClickDelveSpawners
                : settings.GetMechanicTableEntries().Single(entry => entry.Id == mechanicId).Node;
            toggle.Value = true;
            var filter = new LabelFilterPort(settings, new EssenceService(settings),
                new ErrorHandler(settings, static (_, _) => { }, static (_, _) => { }), null);
            var cache = (GroundLabelSnapshotCache)RuntimeMemberAccessor.GetRequiredMemberValue(filter, "_groundLabelSnapshots")!;
            string labelText = mechanicId == MechanicIds.RitualCompleted ? "Interact to view Favours" : "Start";
            var element = new SnapshotElement { DisplayedText = labelText };
            var label = new LabelProbe { Label = element };
            SetAddress(label, 100);
            SetAddress(element, 200);
            string path = mechanicId is MechanicIds.RitualInitiate or MechanicIds.RitualCompleted
                ? "Metadata/Terrain/Leagues/Ritual/Objects/RitualRuneInteractable"
                : "Metadata/Terrain/Leagues/Affliction/Act4_DeliriumTown/Objects/AfflictionatorAct4";
            var snapshot = Observe(cache, new GroundLabelSnapshotCache.Snapshot(42, new NumericsVector2(12, 13),
                path, string.Empty, null, 100, 200, labelText, LabelMechanicId: mechanicId));
            ILabelInteractionPort port = filter;

            port.IsCachedGroundLabelAllowed(snapshot).Should().Be(allowed);
            port.TryGetCachedTraversalLabel(label, out _).Should().Be(allowed);
            element.DisplayedText = "Different action";
            port.TryGetCachedTraversalLabel(label, out _).Should().BeFalse();
            element.DisplayedText = labelText;
            toggle.Value = false;
            port.IsCachedGroundLabelAllowed(snapshot).Should().BeFalse();
            port.TryGetCachedTraversalLabel(label, out _).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void AzuriteMine_BlocksCacheForItemsAndMechanics()
        {
            var settings = new ClickItSettings();
            settings.WalkTowardOffscreenLabels.Value = true;
            settings.ClickItems.Value = true;
            settings.ClickShrines.Value = true;
            var controller = ExileCoreVisibleObjectBuilder.CreateGameControllerWithWindow(default);
            Type areaType = RuntimeMemberAccessor.ResolveRequiredMemberType(controller, nameof(GameController.Area));
            object area = RuntimeHelpers.GetUninitializedObject(areaType);
            Type currentAreaType = RuntimeMemberAccessor.ResolveRequiredMemberType(area, "CurrentArea");
            object currentArea = RuntimeHelpers.GetUninitializedObject(currentAreaType);
            RuntimeMemberAccessor.SetRequiredMember(currentArea, "Name", "Azurite Mine");
            RuntimeMemberAccessor.SetRequiredMember(area, "CurrentArea", currentArea);
            RuntimeMemberAccessor.SetRequiredMember(controller, nameof(GameController.Area), area);
            var filter = new LabelFilterPort(settings, new EssenceService(settings),
                new ErrorHandler(settings, static (_, _) => { }, static (_, _) => { }), controller);
            var cache = (GroundLabelSnapshotCache)RuntimeMemberAccessor.GetRequiredMemberValue(filter, "_groundLabelSnapshots")!;
            var item = Observe(cache, new GroundLabelSnapshotCache.Snapshot(42, new NumericsVector2(12, 13),
                "Metadata/Items/Currency/CurrencyCorrupt", "Vaal Orb", false, 100, 200, "Vaal Orb"));
            var shrine = Observe(cache, new GroundLabelSnapshotCache.Snapshot(43, new NumericsVector2(14, 15),
                "Metadata/Shrines/Shrine", string.Empty, null, 101, 201, "Shrine", LabelMechanicId: MechanicIds.Shrines));
            ILabelInteractionPort port = filter;

            filter.CanUseTraversalLabelCache().Should().BeFalse();
            port.HasCachedGroundLabels.Should().BeFalse();
            port.IsCachedGroundLabelAllowed(item).Should().BeFalse();
            port.IsCachedGroundLabelAllowed(shrine).Should().BeFalse();
            port.CopyCachedGroundLabels(new GroundLabelSnapshotCache.Snapshot[2], out _).Should().Be(0);
        }

        private static GroundLabelSnapshotCache.Snapshot Observe(GroundLabelSnapshotCache cache, GroundLabelSnapshotCache.Snapshot snapshot)
        {
            var observation = EntityEventHub.Instance.BeginGroundLabelObservation(snapshot.ItemId);
            cache.Observe(observation.AreaRevision, snapshot, observation);
            cache.TryGetByItemId(observation.AreaRevision, snapshot.ItemId, out var observed).Should().BeTrue();
            return observed;
        }

        private static void SetAddress(RemoteMemoryObject target, long address)
            => typeof(RemoteMemoryObject).GetProperty(nameof(RemoteMemoryObject.Address))!.SetValue(target, address);

        public sealed class SnapshotElement : Element
        {
            public string DisplayedText { get; set; } = string.Empty;
            public new string GetText(int maxLength) => DisplayedText;
        }
    }
}
