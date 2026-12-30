namespace ClickIt.Tests.Features.Click
{
    using global::ClickIt.Features.Pricing;

    [TestClass]
    public class ClickLabelInteractionServiceTests
    {
        [TestMethod]
        [TestCategory("Regression")]
        public void ExpeditionManualClick_RechecksActionVisibilityBoundsAndSetting()
        {
            var action = new LabelClickPointResolverTests.ExpeditionElementProbe { Rect = new RectangleF(100, 120, 40, 20) };
            var section = new LabelClickPointResolverTests.ExpeditionElementProbe { Children = [action] };
            var root = new LabelClickPointResolverTests.ExpeditionElementProbe { Children = [null, null, section] };
            var label = new LabelProbe { Label = root, ItemOnGround = EntityProbeFactory.Create(path: "Metadata/Terrain/Expedition2/Expedition2Encounter") };
            var settings = new ClickItSettings();
            var service = CreateService(request => request.CanDispatchClick?.Invoke() != false,
                labelInteractionPort: new MutableMechanicPort { MechanicId = MechanicIds.ExpeditionShatterRemnants }, settings: settings);

            bool Click(Vector2 point) => service.PerformManualCursorInteraction(point, false, clientClickPosition: point,
                label: label, mechanicId: MechanicIds.ExpeditionShatterRemnants);
            Click(new Vector2(110, 130)).Should().BeTrue();
            Click(new Vector2(10, 10)).Should().BeFalse();
            action.IsVisible = false;
            Click(new Vector2(110, 130)).Should().BeFalse();
            action.IsVisible = true;
            settings.ClickExpeditionShatterRemnants.Value = false;
            Click(new Vector2(110, 130)).Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        [TestCategory("Regression")]
        public void LabelDispatch_ChecksVisibleCollectionOnFirstClickAndRetries(bool manual)
        {
            var item = EntityProbeFactory.Create(path: "Metadata/CraftingUnlocks/Recipe", address: 0x111);
            var label = ClickPipelineScenarioFactory.CreateLabel(new RectangleF(100, 100, 60, 20), item, 0x2001);
            bool visible = true;
            int reads = 0;
            var service = CreateService(CheckDispatch,
                labelInteractionPort: new MutableMechanicPort { MechanicId = MechanicIds.CraftingRecipes },
                settings: new ClickItSettings(), isLabelVisibleFresh: _ => { reads++; return visible; });

            bool Click() => manual
                ? service.PerformManualCursorInteraction(Vector2.Zero, false, label: label, mechanicId: MechanicIds.CraftingRecipes)
                : service.PerformResolvedLabelInteraction(Vector2.Zero, label, MechanicIds.CraftingRecipes);

            Click().Should().BeTrue();
            reads.Should().Be(1);
            visible = false;
            Click().Should().BeFalse();
            reads.Should().Be(2);
            service.CanSelectLabel(label, MechanicIds.CraftingRecipes).Should().BeFalse();
            visible = true;
            service.CanSelectLabel(label, MechanicIds.CraftingRecipes).Should().BeTrue();
            Click().Should().BeTrue("a still-visible target must remain retryable");
        }

        [DataTestMethod]
        [DataRow(false, "removed")]
        [DataRow(true, "removed")]
        [DataRow(false, "moved")]
        [DataRow(true, "moved")]
        [DataRow(false, "new entity")]
        [DataRow(true, "new element")]
        [DataRow(false, "new area")]
        [DataRow(true, "invalid entity")]
        [TestCategory("Regression")]
        public void FirstLabelClick_RejectsChangesDuringCursorPreparation(bool manual, string change)
        {
            var item = (EntityProbe)EntityProbeFactory.Create(address: 0x111, type: EntityType.WorldItem);
            var label = (LabelProbe)ClickPipelineScenarioFactory.CreateLabel(new RectangleF(100, 100, 60, 20), item, 0x2001);
            var element = (ClickPipelineScenarioFactory.ScenarioLabelElement)label.Label!;
            IList<LabelOnGround> visible = [label];
            var provider = new GroundLabelEntityAddressProvider(() => visible, () => visible);
            int area = 1;
            var service = CreateService(request =>
            {
                request.CanDispatchClick!().Should().BeTrue();
                switch (change)
                {
                    case "removed": visible = []; break;
                    case "moved": element.ClientRect = new RectangleF(200, 100, 60, 20); break;
                    case "new entity": label.ItemOnGround = EntityProbeFactory.Create(address: 0x222, type: EntityType.WorldItem); break;
                    case "new element": ClickPipelineScenarioFactory.SetElementAddress(element, element.Address + 1); break;
                    case "new area": area++; break;
                    case "invalid entity": item.IsValid = false; break;
                }
                return request.FinalDispatchCheck!();
            }, labelInteractionPort: new MutableMechanicPort { MechanicId = MechanicIds.Items }, settings: new ClickItSettings(),
                isLabelVisibleFresh: provider.IsVisibleLabelFresh, getAreaRevision: () => area);

            Vector2 click = new(120, 110);
            bool clicked = manual
                ? service.PerformManualCursorInteraction(click, false, clientClickPosition: click, label: label, mechanicId: MechanicIds.Items)
                : service.PerformResolvedLabelInteraction(click, label, MechanicIds.Items, clientClickPosition: click);

            clicked.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void RepeatLabel_TracksChestRetriesWithoutBlockingDifferentTargetsAndClearsOnAreaChange()
        {
            var first = ClickPipelineScenarioFactory.CreateLabel(new RectangleF(100, 100, 60, 20),
                EntityProbeFactory.Create(path: "Metadata/CraftingUnlocks/Recipe", address: 0x111), 0x2001);
            var second = ClickPipelineScenarioFactory.CreateLabel(new RectangleF(200, 100, 60, 20),
                EntityProbeFactory.Create(path: "Metadata/CraftingUnlocks/Recipe", address: 0x222), 0x2002);
            int area = 1;
            int reads = 0;
            bool visible = true;
            var service = CreateService(CheckDispatch,
                labelInteractionPort: new MutableMechanicPort { MechanicId = MechanicIds.CraftingRecipes },
                settings: new ClickItSettings(), isLabelVisibleFresh: _ => { reads++; return visible; }, getAreaRevision: () => area);

            service.PerformResolvedLabelInteraction(Vector2.Zero, first, MechanicIds.CraftingRecipes).Should().BeTrue();
            service.PerformResolvedLabelInteraction(Vector2.Zero, second, MechanicIds.CraftingRecipes).Should().BeTrue();
            visible = false;
            service.PerformTrackedLabelClick(Vector2.Zero, first, false, MechanicIds.CraftingRecipes, [first]).Should().BeFalse();
            reads.Should().Be(3);
            area++;
            service.CanSelectLabel(first, MechanicIds.CraftingRecipes).Should().BeTrue();
            reads.Should().Be(3);
            visible = true;
            service.PerformResolvedLabelInteraction(Vector2.Zero, first, MechanicIds.CraftingRecipes).Should().BeTrue();
            reads.Should().Be(4);
        }

        [DataTestMethod]
        [DataRow("automatic", MechanicIds.BreachGraspingCoffers, "Metadata/Chests/Breach/BreachBoxChest03")]
        [DataRow("manual", MechanicIds.BasicChests, "Metadata/Chests/MuddyChest2")]
        [DataRow("retry", MechanicIds.LeagueChests, "Metadata/Chests/Abyss/AbyssChestGeneric")]
        [TestCategory("Regression")]
        public void ChestDispatch_RejectsChestThatOpensWhileLabelRemains(string mode, string mechanic, string path)
        {
            var chest = new OffscreenTraversalTargetResolverTests.TraversalChestProbe();
            Entity item = EntityProbeFactory.Create(path: path, address: 0x111, type: EntityType.Chest);
            EntityProbeFactory.WithComponent<Chest>(item, chest);
            LabelOnGround label = ClickPipelineScenarioFactory.CreateLabel(new RectangleF(100, 100, 60, 20), item, 0x2001);
            var settings = new ClickItSettings();
            settings.VerifyUIHoverWhenNotLazy.Value = true;
            var service = CreateService(request =>
            {
                request.CanDispatchClick!().Should().BeTrue();
                request.FinalDispatchCheck!().Should().BeTrue();
                chest.IsOpened = true;
                return request.FinalDispatchCheck!();
            }, labelInteractionPort: new MutableMechanicPort { MechanicId = mechanic }, settings: settings,
                isLabelVisibleFresh: _ => true);

            Vector2 point = new(120, 110);
            bool clicked = mode switch
            {
                "manual" => service.PerformManualCursorInteraction(point, false, point, label, mechanic),
                "retry" => service.PerformTrackedLabelClick(point, label, true, mechanic, [label], point),
                _ => service.PerformResolvedLabelInteraction(point, label, mechanic, clientClickPosition: point)
            };

            clicked.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void RejectedLabelClick_DoesNotMarkTargetAsClicked()
        {
            var label = ClickPipelineScenarioFactory.CreateLabel(new RectangleF(100, 100, 60, 20),
                EntityProbeFactory.Create(path: "Metadata/CraftingUnlocks/Recipe", address: 0x111), 0x2001);
            bool send = false;
            bool visible = false;
            var service = CreateService(request => send && CheckDispatch(request),
                labelInteractionPort: new MutableMechanicPort { MechanicId = MechanicIds.CraftingRecipes },
                settings: new ClickItSettings(), isLabelVisibleFresh: _ => visible);

            service.PerformResolvedLabelInteraction(Vector2.Zero, label, MechanicIds.CraftingRecipes).Should().BeFalse();
            service.CanSelectLabel(label, MechanicIds.CraftingRecipes).Should().BeTrue();
            send = true;
            visible = true;
            service.PerformResolvedLabelInteraction(Vector2.Zero, label, MechanicIds.CraftingRecipes).Should().BeTrue();
        }

        private static bool CheckDispatch(InteractionExecutionRequest request)
            => request.CanDispatchClick?.Invoke() != false && request.FinalDispatchCheck?.Invoke() != false;

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        [TestCategory("Regression")]
        public void SimulacrumChoice_RecordsOnlySentClicks(bool manual)
        {
            var label = ClickPipelineScenarioFactory.CreateLabel(new RectangleF(100, 100, 60, 20),
                EntityProbeFactory.Create(path: "Metadata/Objects/SimulacrumEscalationShardElite", address: 0x111), 0x2001);
            bool send = false;
            var recorded = new List<(long Label, long Entity, int Area)>();
            var service = CreateService(request => send && CheckDispatch(request),
                labelInteractionPort: new MutableMechanicPort { MechanicId = MechanicIds.SimulacrumEscalation },
                settings: new ClickItSettings(), isLabelVisibleFresh: _ => true, getAreaRevision: () => 7,
                recordSimulacrumChoice: (labelAddress, entityAddress, area) => recorded.Add((labelAddress, entityAddress, area)));
            bool Click() => manual
                ? service.PerformManualCursorInteraction(Vector2.Zero, false, label: label, mechanicId: MechanicIds.SimulacrumEscalation)
                : service.PerformResolvedLabelInteraction(Vector2.Zero, label, MechanicIds.SimulacrumEscalation);

            Click().Should().BeFalse();
            recorded.Should().BeEmpty();
            send = true;
            Click().Should().BeTrue();
            recorded.Should().ContainSingle().Which.Should().Be((0x2001L, 0x111L, 7));
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void CompletedSimulacrumChoice_IsExcludedFromSelection()
        {
            var label = ClickPipelineScenarioFactory.CreateLabel(new RectangleF(100, 100, 60, 20),
                EntityProbeFactory.Create(path: "Metadata/Objects/SimulacrumEscalationShardElite", address: 0x111), 0x2001);
            bool completed = false;
            var service = CreateService(_ => true, settings: new ClickItSettings(),
                isCompletedSimulacrumChoice: _ => completed);
            service.CanSelectLabel(label, MechanicIds.SimulacrumEscalation).Should().BeTrue();
            completed = true;
            service.CanSelectLabel(label, MechanicIds.SimulacrumEscalation).Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void SimulacrumEndMirror_DoesNotUseRoundStarterDispatchGate()
        {
            var label = ClickPipelineScenarioFactory.CreateLabel(new RectangleF(100, 100, 60, 20),
                EntityProbeFactory.Create(path: "Metadata/Terrain/DeliriumTown/Objects/SimulacrumEndMirror", address: 0x111), 0x2001);
            var service = CreateService(CheckDispatch,
                labelInteractionPort: new MutableMechanicPort { MechanicId = MechanicIds.SimulacrumEndMirror },
                settings: new ClickItSettings(), isLabelVisibleFresh: _ => true);

            service.PerformResolvedLabelInteraction(Vector2.Zero, label, MechanicIds.SimulacrumEndMirror).Should().BeTrue();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(false, false, false)]
        [DataRow(true, false, true)]
        [DataRow(false, true, true)]
        public void ResolvedLabel_MissingHoverIdentityIsRejectedOnlyWhenRequired(bool lazy, bool verify, bool strict)
        {
            var label = OffscreenStickyTargetGraphShaper.CreateVisibleLabel(EntityProbeFactory.Create(path: "Metadata/CraftingUnlocks/Recipe"));
            var settings = new ClickItSettings();
            settings.LazyMode.Value = lazy;
            settings.VerifyUIHoverWhenNotLazy.Value = verify;
            var service = CreateService(request => request.CanDispatchClick!(),
                labelInteractionPort: new MutableMechanicPort { MechanicId = MechanicIds.CraftingRecipes }, settings: settings);

            service.PerformResolvedLabelInteraction(Vector2.Zero, label, MechanicIds.CraftingRecipes)
                .Should().Be(!strict);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TrackedLabel_ForcedHoverVerificationRejectsMissingIdentity()
        {
            var label = OffscreenStickyTargetGraphShaper.CreateVisibleLabel(EntityProbeFactory.Create(path: "Metadata/Chests/Abyss"));
            var service = CreateService(request => request.CanDispatchClick?.Invoke() != false,
                labelInteractionPort: new MutableMechanicPort { MechanicId = MechanicIds.AbyssChests }, settings: new ClickItSettings());

            service.PerformTrackedLabelClick(Vector2.Zero, label, true, MechanicIds.AbyssChests, [label])
                .Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ResolvedLabel_RechecksEntityValidityAtDispatch()
        {
            var item = (EntityProbe)EntityProbeFactory.Create(path: "Metadata/CraftingUnlocks/Recipe");
            var label = OffscreenStickyTargetGraphShaper.CreateVisibleLabel(item);
            var port = new MutableMechanicPort { MechanicId = MechanicIds.CraftingRecipes };
            var service = CreateService(request =>
            {
                request.CanDispatchClick!().Should().BeTrue();
                item.IsValid = false;
                return request.CanDispatchClick();
            }, labelInteractionPort: port, settings: new ClickItSettings());

            bool clicked = service.PerformResolvedLabelInteraction(Vector2.Zero, label, MechanicIds.CraftingRecipes);

            clicked.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TrackedChestRetry_RechecksOriginalMechanic()
        {
            var port = new MutableMechanicPort { MechanicId = MechanicIds.AbyssChests };
            var label = OffscreenStickyTargetGraphShaper.CreateVisibleLabel(EntityProbeFactory.Create(path: "Metadata/Chests/Abyss"));
            var service = CreateService(request =>
            {
                request.CanDispatchClick.Should().NotBeNull();
                request.CanDispatchClick!().Should().BeTrue();
                port.MechanicId = null;
                return request.CanDispatchClick();
            }, labelInteractionPort: port, settings: new ClickItSettings());

            bool clicked = service.PerformTrackedLabelClick(Vector2.Zero, label, false, MechanicIds.AbyssChests, [label]);

            clicked.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void CrawlerChartCheck_RequiresAReadableValidClosedChart()
        {
            var chart = new ChartVisibilityProbe { IsValid = true, IsVisible = false };
            ClickLabelInteractionService.IsDelveChartConfirmedClosed(chart).Should().BeTrue();
            chart.IsVisible = true;
            ClickLabelInteractionService.IsDelveChartConfirmedClosed(chart).Should().BeFalse();
            chart.IsValid = false;
            chart.IsVisible = false;
            ClickLabelInteractionService.IsDelveChartConfirmedClosed(chart).Should().BeFalse();
            ClickLabelInteractionService.IsDelveChartConfirmedClosed(null).Should().BeFalse();
            ClickLabelInteractionService.IsDelveChartConfirmedClosed(new object()).Should().BeFalse();
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(false, MechanicIds.DelveCrawler)]
        [DataRow(true, MechanicIds.DelveCrawler)]
        [DataRow(true, null)]
        public void CrawlerDispatch_BlocksWhenChartCannotBeRead(bool manual, string? mechanicId)
        {
            var label = OffscreenStickyTargetGraphShaper.CreateVisibleLabel(
                EntityProbeFactory.Create(path: "Metadata/Terrain/Leagues/Delve/Objects/DelveNode"));
            var port = new MutableMechanicPort { MechanicId = mechanicId };
            var service = CreateService(request => request.CanDispatchClick?.Invoke() == true,
                labelInteractionPort: port, settings: new ClickItSettings());

            bool clicked = manual
                ? service.PerformManualCursorInteraction(Vector2.Zero, false, label: label, mechanicId: mechanicId)
                : service.PerformResolvedLabelInteraction(Vector2.Zero, label, mechanicId);

            clicked.Should().BeFalse();
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void CrawlerDispatch_RechecksChartAfterItOpens()
        {
            var chart = new ChartVisibilityProbe { IsValid = true, IsVisible = false };
            var label = OffscreenStickyTargetGraphShaper.CreateVisibleLabel(
                EntityProbeFactory.Create(path: "Metadata/Terrain/Leagues/Delve/Objects/DelveNode"));
            var service = CreateService(request =>
            {
                request.CanDispatchClick!().Should().BeTrue();
                chart.IsVisible = true;
                return request.CanDispatchClick();
            }, labelInteractionPort: new MutableMechanicPort { MechanicId = MechanicIds.DelveCrawler },
                settings: new ClickItSettings(), getDelveChart: () => chart);

            service.PerformResolvedLabelInteraction(Vector2.Zero, label, MechanicIds.DelveCrawler).Should().BeFalse();
        }

        public sealed class ChartVisibilityProbe
        {
            public bool IsValid { get; set; }
            public bool IsVisible { get; set; }
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void ResolvedLabel_RechecksMechanicBeforeDispatch()
        {
            var port = new MutableMechanicPort { MechanicId = MechanicIds.CraftingRecipes };
            var label = OffscreenStickyTargetGraphShaper.CreateVisibleLabel(EntityProbeFactory.Create(path: "Metadata/CraftingUnlocks/Recipe"));
            IReadOnlyList<LabelOnGround> labels = [label];
            var service = CreateService(request =>
            {
                request.CanDispatchClick.Should().NotBeNull();
                request.CanDispatchClick!().Should().BeTrue();
                port.Labels.Should().BeSameAs(labels);
                port.MechanicId = null;
                return request.CanDispatchClick();
            }, labelInteractionPort: port, settings: new ClickItSettings());

            service.PerformResolvedLabelInteraction(Vector2.Zero, label, MechanicIds.CraftingRecipes, allLabels: labels).Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow("automatic", false)]
        [DataRow("manual", true)]
        [DataRow("tracked", false)]
        [TestCategory("Regression")]
        public void ItemDispatchRechecksStackValueAndMarketAfterSelection(string route, bool changeMarket)
        {
            var settings = new ClickItSettings
            {
                Pricing = new() { Pickup = new() { Enabled = true, Unit = "divine", DivineAmount = 1m } }
            };
            var host = HostGame.IsPoE2 ? PricingHost.PoE2 : PricingHost.PoE1;
            var key = MarketItemKey.Create(MarketItemKind.Currency, "Example Orb");
            var prices = new Dictionary<MarketItemKey, decimal> { [key] = 0.5m };
            var snapshot = new PricingSnapshot(new(host, PricingProvider.PoeNinja, "Test League"), DateTimeOffset.UtcNow,
                new PriceRates(100m, 20m), System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(prices), []);
            int quantity = 3;
            var port = new MutableMechanicPort
            {
                ResolveCurrentMechanic = () => GroundItemPricePolicy.Evaluate(settings.Pricing, HostGame.IsPoE2, snapshot,
                    new GroundItemPriceFacts(key, quantity)) != PricingDecision.Rejected ? MechanicIds.Items : null
            };
            var entity = EntityProbeFactory.Create(address: 0x111, type: EntityType.WorldItem,
                path: "Metadata/MiscellaneousObjects/WorldItem");
            LabelOnGround label = ClickPipelineScenarioFactory.CreateLabel(new RectangleF(100, 100, 60, 20), entity, 0x2001);
            IReadOnlyList<LabelOnGround> labels = [label];
            int checks = 0;
            var service = CreateService(request =>
            {
                CheckDispatch(request).Should().BeTrue();
                port.Labels.Should().BeSameAs(labels);
                checks++;
                if (changeMarket)
                {
                    settings.Pricing = HostGame.IsPoE2
                        ? settings.Pricing with { PoE2Source = "poe.watch" }
                        : settings.Pricing with { PoE1Source = "poe.watch" };
                }
                else
                    quantity = 1;
                return CheckDispatch(request);
            }, labelInteractionPort: port, settings: settings, isLabelVisibleFresh: _ => true);

            Vector2 point = new(120, 110);
            bool sent = route switch
            {
                "automatic" => service.PerformResolvedLabelInteraction(point, label, MechanicIds.Items, clientClickPosition: point, allLabels: labels),
                "manual" => service.PerformManualCursorInteraction(point, false, clientClickPosition: point, label: label, mechanicId: MechanicIds.Items, allLabels: labels),
                _ => service.PerformTrackedLabelClick(point, label, false, MechanicIds.Items, labels, point)
            };
            checks.Should().Be(1);
            sent.Should().Be(changeMarket);
        }

        [DataTestMethod]
        [TestCategory("Regression")]
        [DataRow(false, MechanicIds.DelveAzuriteOnGround, false)]
        [DataRow(true, MechanicIds.DelveAzuriteOnGround, false)]
        [DataRow(false, null, false)]
        [DataRow(false, MechanicIds.Items, false)]
        [DataRow(false, null, true)]
        public void GroundAzuriteDispatch_RechecksForceAndPositionEvenWithAStaleMechanicId(
            bool manualCursor, string? mechanicId, bool moveWithZeroForce)
        {
            Entity shard = EntityProbeFactory.Create(path: "Delve/Objects/DelveAzuriteShard");
            var magnetic = new MagneticProbe();
            EntityProbeFactory.WithComponent<Magnetic>(shard, magnetic);
            LabelOnGround label = OffscreenStickyTargetGraphShaper.CreateVisibleLabel(shard);
            var service = CreateService(request =>
            {
                request.CanDispatchClick.Should().NotBeNull();
                request.CanDispatchClick!().Should().BeTrue();
                if (moveWithZeroForce)
                    ((EntityProbe)shard).PosNum = new NumericsVector3(3, 5, 0);
                else
                    magnetic.Force = 1;
                return request.CanDispatchClick();
            }, settings: new ClickItSettings());

            bool clicked = manualCursor
                ? service.PerformManualCursorInteraction(Vector2.Zero, useHoldClick: false, label: label, mechanicId: mechanicId)
                : service.PerformResolvedLabelInteraction(Vector2.Zero, label, mechanicId);

            clicked.Should().BeFalse();
            magnetic.Force.Should().Be(moveWithZeroForce ? 0 : 1);
        }

        [TestMethod]
        [TestCategory("Regression")]
        public void TooltipRetry_ChoosesAnInWindowPointOutsideTheIcon()
        {
            RectangleF icon = new(10, 20, 30, 40);
            ClickLabelInteractionService.TryFindTooltipResetPoint(icon, new Vector2(100, 200),
                point => point.X > 100 && point.Y > 200, out Vector2 reset).Should().BeTrue();
            reset.Should().Be(new Vector2(152, 240));
            ClickLabelInteractionService.TryFindTooltipResetPoint(icon, Vector2.Zero,
                _ => false, out _).Should().BeFalse();
        }
        [TestMethod]
        public void PerformManualCursorInteraction_AllowsHotkeyInactiveAndAvoidsCursorMove()
        {
            InteractionExecutionRequest? capturedRequest = null;
            var service = CreateService(request =>
            {
                capturedRequest = request;
                return true;
            });

            bool executed = service.PerformManualCursorInteraction(new Vector2(12, 34), useHoldClick: true);

            executed.Should().BeTrue();
            capturedRequest.Should().NotBeNull();
            capturedRequest!.Value.UseHoldClick.Should().BeTrue();
            capturedRequest.Value.AllowWhenHotkeyInactive.Should().BeTrue();
            capturedRequest.Value.AvoidCursorMove.Should().BeTrue();
            capturedRequest.Value.ExpectedElement.Should().BeNull();
        }

        [TestMethod]
        public void PerformMechanicInteraction_UsesStandardMechanicInteractionFlags()
        {
            InteractionExecutionRequest? capturedRequest = null;
            var service = CreateService(request =>
            {
                capturedRequest = request;
                return true;
            });

            bool executed = service.PerformMechanicInteraction(new Vector2(55, 66), useHoldClick: false);

            executed.Should().BeTrue();
            capturedRequest.Should().NotBeNull();
            capturedRequest!.Value.UseHoldClick.Should().BeFalse();
            capturedRequest.Value.ForceUiHoverVerification.Should().BeFalse();
            capturedRequest.Value.AllowWhenHotkeyInactive.Should().BeFalse();
            capturedRequest.Value.AvoidCursorMove.Should().BeFalse();
            capturedRequest.Value.ExpectedElement.Should().BeNull();
        }

        [TestMethod]
        public void PerformMechanicClick_UsesDefaultClickFlags()
        {
            InteractionExecutionRequest? capturedRequest = null;
            var service = CreateService(request =>
            {
                capturedRequest = request;
                return true;
            });

            bool executed = service.PerformMechanicClick(new Vector2(11, 22));

            executed.Should().BeTrue();
            capturedRequest.Should().NotBeNull();
            capturedRequest!.Value.UseHoldClick.Should().BeFalse();
            capturedRequest.Value.AllowWhenHotkeyInactive.Should().BeFalse();
            capturedRequest.Value.AvoidCursorMove.Should().BeFalse();
            capturedRequest.Value.OutsideWindowLogMessage.Should().Be("[PerformLabelClick] Skipping label click - cursor outside PoE window");
        }

        [TestMethod]
        public void ExecuteInteraction_UsesCustomOutsideWindowMessage_WhenProvided()
        {
            InteractionExecutionRequest? capturedRequest = null;
            var service = CreateService(request =>
            {
                capturedRequest = request;
                return true;
            });

            bool executed = service.ExecuteInteraction(
                new Vector2(77, 88),
                expectedElement: null,
                controller: null,
                useHoldClick: false,
                outsideWindowLogMessage: "custom-outside-window");

            executed.Should().BeTrue();
            capturedRequest.Should().NotBeNull();
            capturedRequest!.Value.OutsideWindowLogMessage.Should().Be("custom-outside-window");
        }

        [TestMethod]
        public void TryResolveLabelClickPosition_DoesNotRetry_WhenMechanicIsNotSettlers()
        {
            int callCount = 0;
            var service = CreateService(
                _ => true,
                (_, _, _, _) =>
                {
                    callCount++;
                    return (false, default);
                });

            bool resolved = service.TryResolveLabelClickPosition(
                (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround)),
                mechanicId: "items",
                windowTopLeft: Vector2.Zero,
                allLabels: null,
                out Vector2 clickPos,
                explicitPath: "metadata/test");

            resolved.Should().BeFalse();
            clickPos.Should().Be(new Vector2(0, 0));
            callCount.Should().Be(1);
        }

        [TestMethod]
        public void TryResolveLabelClickPosition_DoesNotRetry_WhenSettlersFallbackHasNoItemProjection()
        {
            int callCount = 0;
            var service = CreateService(
                _ => true,
                (_, _, _, _) =>
                {
                    callCount++;
                    return (false, default);
                });

            bool resolved = service.TryResolveLabelClickPosition(
                CreateOpaqueLabel(),
                mechanicId: MechanicIds.SettlersCrimsonIron,
                windowTopLeft: Vector2.Zero,
                allLabels: null,
                out Vector2 clickPos,
                explicitPath: "Metadata/Terrain/Leagues/Settlers/Node/Objects/NodeTypes/CrimsonIron");

            resolved.Should().BeFalse();
            clickPos.Should().Be(new Vector2(0, 0));
            callCount.Should().Be(1);
        }

        [TestMethod]
        public void TryResolveLabelClickPositionResult_ReturnsResolvedTuple_WhenFirstAttemptSucceeds()
        {
            var expectedClickPos = new Vector2(12, 34);
            var service = CreateService(
                _ => true,
                (_, _, _, _) => (true, expectedClickPos));

            (bool success, Vector2 clickPos) = service.TryResolveLabelClickPositionResult(
                CreateOpaqueLabel(),
                mechanicId: MechanicIds.SettlersCrimsonIron,
                windowTopLeft: Vector2.Zero,
                allLabels: null,
                explicitPath: "Metadata/Terrain/Leagues/Settlers/Node/Objects/NodeTypes/CrimsonIron");

            success.Should().BeTrue();
            clickPos.Should().Be(expectedClickPos);
        }

        [TestMethod]
        public void TryGetCursorDistanceSquaredToEntity_ReturnsNull_WhenEntityIsNull()
        {
            var service = CreateService(static _ => true);

            float? distance = service.TryGetCursorDistanceSquaredToEntity(null, new Vector2(10, 20), new Vector2(100, 200));

            distance.Should().BeNull();
        }

        [TestMethod]
        public void BuildNoLabelDebugSummary_ReturnsDefaultSelectionRange_WhenLabelsAreMissing()
        {
            var service = CreateService(static _ => true, groundItemsVisible: static () => false);

            string summary = service.BuildNoLabelDebugSummary(allLabels: null);

            summary.Should().Be("visible:0 cached:0 groundVisible:False | selection:r:0-0 t:0");
        }

        [TestMethod]
        public void BuildNoLabelDebugSummary_UsesSelectionSummary_WhenLabelsExist()
        {
            SelectionDebugSummary selectionSummary = new(0, 2, 2, 0, 1, 0, 0, 1, 0, 0, 0, 0, 0);
            var service = CreateService(
                static _ => true,
                labelInteractionPort: new SummaryLabelInteractionPort(selectionSummary),
                groundItemsVisible: static () => true);

            string summary = service.BuildNoLabelDebugSummary([CreateOpaqueLabel(), CreateOpaqueLabel()]);

            summary.Should().Be("visible:0 cached:2 groundVisible:True | r:0-2 t:2 nl:0 ne:1 os:0 u:0 nm:1 wi:0/0");
        }

        [TestMethod]
        public void BuildLabelRangeRejectionDebugSummary_FormatsRangeAndExaminedCount()
        {
            SelectionDebugSummary selectionSummary = new(1, 3, 4, 0, 0, 1, 0, 2, 0, 0, 0, 0, 0);
            var service = CreateService(
                static _ => true,
                labelInteractionPort: new SummaryLabelInteractionPort(selectionSummary));

            string summary = service.BuildLabelRangeRejectionDebugSummary(
                [CreateOpaqueLabel(), CreateOpaqueLabel(), CreateOpaqueLabel(), CreateOpaqueLabel()],
                start: 1,
                endExclusive: 3,
                examined: 2);

            summary.Should().Be("range:1-3 ex:2 | r:1-3 t:4 nl:0 ne:0 os:1 u:0 nm:2 wi:0/0");
        }

        private static ClickLabelInteractionService CreateService(
            Func<InteractionExecutionRequest, bool> executeInteraction,
            Func<LabelOnGround, Vector2, IReadOnlyList<LabelOnGround>?, Func<Vector2, bool>?, (bool Success, Vector2 ClickPos)>? tryResolveClickPosition = null,
            ILabelInteractionPort? labelInteractionPort = null,
            Func<bool>? groundItemsVisible = null,
            ClickItSettings? settings = null,
            Func<object?>? getDelveChart = null,
            Func<LabelOnGround, bool>? isLabelVisibleFresh = null,
            Func<int>? getAreaRevision = null,
            Action<long, long, int>? recordSimulacrumChoice = null,
            Func<LabelOnGround, bool>? isCompletedSimulacrumChoice = null)
        {
            return new ClickLabelInteractionService(new ClickLabelInteractionServiceDependencies(
                Settings: settings ?? (ClickItSettings)RuntimeHelpers.GetUninitializedObject(typeof(ClickItSettings)),
                GameController: (GameController)RuntimeHelpers.GetUninitializedObject(typeof(GameController)),
                LabelInteractionPort: labelInteractionPort ?? (ILabelInteractionPort)RuntimeHelpers.GetUninitializedObject(typeof(LabelFilterPort)),
                TryResolveClickPosition: tryResolveClickPosition ?? (static (_, _, _, _) => (false, default)),
                IsClickableInEitherSpace: static (_, _) => true,
                IsInsideWindowInEitherSpace: static _ => true,
                ExecuteInteraction: executeInteraction,
                GroundItemsVisible: groundItemsVisible ?? (static () => true),
                DebugLog: static _ => { },
                GetDelveChart: getDelveChart ?? (static () => null),
                IsLabelVisibleFresh: isLabelVisibleFresh,
                GetAreaRevision: getAreaRevision,
                RecordSimulacrumChoice: recordSimulacrumChoice,
                IsCompletedSimulacrumChoice: isCompletedSimulacrumChoice));
        }

        private static LabelOnGround CreateOpaqueLabel()
            => (LabelOnGround)RuntimeHelpers.GetUninitializedObject(typeof(LabelOnGround));

        private sealed class SummaryLabelInteractionPort(SelectionDebugSummary summary) : ILabelInteractionPort
        {
            public SelectionDebugSummary GetSelectionDebugSummary(IReadOnlyList<LabelOnGround>? allLabels, int startIndex, int maxCount)
                => summary;

            public void LogSelectionDiagnostics(IReadOnlyList<LabelOnGround>? allLabels, int startIndex, int maxCount)
            {
            }

            public string? GetMechanicIdForLabel(LabelOnGround? label)
                => null;

            public bool ShouldCorruptEssence(LabelOnGround label)
                => false;
        }

        private sealed class MutableMechanicPort : ILabelInteractionPort
        {
            internal string? MechanicId { get; set; }
            internal Func<string?>? ResolveCurrentMechanic { get; init; }
            internal IReadOnlyList<LabelOnGround>? Labels { get; private set; }
            public SelectionDebugSummary GetSelectionDebugSummary(IReadOnlyList<LabelOnGround>? labels, int startIndex, int maxCount) => default;
            public void LogSelectionDiagnostics(IReadOnlyList<LabelOnGround>? labels, int startIndex, int maxCount) { }
            public string? GetMechanicIdForLabel(LabelOnGround? label) => MechanicId;
            public string? GetMechanicIdForLabelInContext(LabelOnGround? label, IReadOnlyList<LabelOnGround>? labels)
            {
                Labels = labels;
                return ResolveCurrentMechanic == null ? MechanicId : ResolveCurrentMechanic();
            }
            public bool ShouldCorruptEssence(LabelOnGround label) => false;
        }
    }
}
