namespace ClickIt.Tests.Features.Click;

[TestClass]
public class LabelActionButtonsTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void StrongboxSnapshotReadsVisibleTextWithoutCurrencyRowsOrHoverTooltips()
    {
        var modifiers = new Node { TextNoTags = "Guarded by Monsters\r\nCorrupted" };
        var hidden = new Node { TextNoTags = "Unidentified", IsVisible = false };
        var root = new Node(new Node(modifiers, hidden), Button("Orb of Alchemy"), Button("Exalted Orb"))
        {
            TextNoTags = "Large Strongbox",
            Tooltip = Button("Tooltip-only text")
        };
        StrongboxRolling.ReadLabelText(root).Should().Be("\nLarge Strongbox\nGuarded by Monsters\nCorrupted\n");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void HarvestIdentification_ReadsTheParentTextRatherThanModifierChild()
    {
        var unidentified = new Node(new Node(), new Node(new Node(), new Node(), new Node(),
            new Node(new Node { TextNoTags = "different modifier text" }) { TextNoTags = "Unidentified" }));
        var root = new Node(unidentified);
        HarvestEncounterUpgrade.ReadIdentificationStateFromRoot(root).Should().BeFalse();
        var identified = new Node(new Node(new Node(), new Node(new Node(), new Node(), new Node(),
            new Node(new Node { TextNoTags = "Unidentified" }) { TextNoTags = "" })));
        HarvestEncounterUpgrade.ReadIdentificationStateFromRoot(identified).Should().BeTrue();
        var identifiedWithNullParentText = new Node(new Node(new Node(), new Node(new Node(), new Node(), new Node(),
            new Node(new Node { TextNoTags = "Tier 3 Sacred Fauna drop 2 additional Threads" }))));
        HarvestEncounterUpgrade.ReadIdentificationStateFromRoot(identifiedWithNullParentText).Should().BeTrue();
        var nullTextWithoutModifiers = new Node(new Node(new Node(), new Node(new Node(), new Node(), new Node(), new Node())));
        HarvestEncounterUpgrade.ReadIdentificationStateFromRoot(nullTextWithoutModifiers).Should().BeNull();
        var nullTextWithUnidentifiedChild = new Node(new Node(new Node(), new Node(new Node(), new Node(), new Node(),
            new Node(new Node { TextNoTags = "Unidentified" }))));
        HarvestEncounterUpgrade.ReadIdentificationStateFromRoot(nullTextWithUnidentifiedChild).Should().BeNull();
        HarvestEncounterUpgrade.ReadIdentificationStateFromRoot(new Node()).Should().BeNull();
    }

    [TestMethod]
    public void VisibleIconCanBeProbedBeforeItsTooltipGetsChildren()
    {
        var icon = new Node { Tooltip = new Node() };
        var root = new Node(new Node(), new Node(new Node(icon)));

        LabelActionButtons.CountButtons(root, 1).Should().Be(1);
        LabelActionButtons.ReadVisibleButton(root, 1, 0).Should().BeSameAs(icon);
        LabelActionButtons.ReadTitle(icon).Should().BeNull();

        icon.Tooltip = Button("Scroll of Wisdom").Tooltip;

        LabelActionButtons.ReadTitle(icon).Should().Be(LabelActionButtons.ScrollOfWisdom);
        LabelActionButtons.ReadVisibleButton(root, 1, 0).Should().BeSameAs(icon);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void EmptyKnownRowRequiresReadableUnambiguousLayout()
    {
        var nestedEmpty = new Node(new Node(), new Node(new Node()));
        var nestedWithButton = new Node(new Node(), new Node(new Node(Button("Exalted Orb"))));
        var ambiguous = new Node(new Node(), new Node(new Node(), Button("Cryptic Key")));
        var flatEmpty = new Node(new Node(), new Node());
        LabelActionButtons.IsKnownActionRowEmpty(nestedEmpty, 1, nested: true).Should().BeTrue();
        LabelActionButtons.IsKnownActionRowEmpty(nestedWithButton, 1, nested: true).Should().BeFalse();
        LabelActionButtons.IsKnownActionRowEmpty(ambiguous, 1, nested: true).Should().BeFalse();
        LabelActionButtons.IsKnownActionRowEmpty(flatEmpty, 1, nested: false).Should().BeTrue();
        LabelActionButtons.IsKnownActionRowEmpty(flatEmpty, 1, nested: true).Should().BeFalse();
        LabelActionButtons.IsKnownActionRowEmpty(null, 1, nested: true).Should().BeFalse();

        (int Row, int Index, bool Nested) known = (1, 0, true);
        StrongboxRolling.HasConfirmedEmptyRow(true, nestedEmpty, known, null).Should().BeTrue();
        StrongboxRolling.HasConfirmedEmptyRow(false, nestedEmpty, known, null).Should().BeFalse();
        StrongboxRolling.HasConfirmedEmptyRow(true, nestedWithButton, known, null).Should().BeFalse();
        StrongboxRolling.HasConfirmedEmptyRow(true, ambiguous, known, null).Should().BeFalse();
        StrongboxRolling.HasConfirmedEmptyRow(true, nestedEmpty, null, null).Should().BeFalse();
        StrongboxRolling.HasConfirmedEmptyRow(true, nestedEmpty, known, 2).Should().BeFalse();
        var emptyOtherRow = new Node(new Node(), new Node(new Node()), new Node());
        StrongboxRolling.HasConfirmedEmptyRow(true, emptyOtherRow, known, null).Should().BeTrue();
        var otherRow = new Node(new Node(), new Node(new Node()), new Node(Button("Cryptic Key")));
        StrongboxRolling.HasConfirmedEmptyRow(true, otherRow, known, null).Should().BeFalse();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(3, -1, 2, 2, 0, 1)]
    [DataRow(3, 1, 2, 1, 2, 0)]
    [DataRow(3, -1, 3, 0, 1, 2)]
    [DataRow(3, -1, -1, 0, 1, 2)]
    [DataRow(3, -1, null, 0, 1, 2)]
    public void CurrencySearchPrioritizesVerifiedThenPreviousPositionAndStillVisitsEveryButton(
        int count, int verified, int? previous, int first, int second, int third)
    {
        Enumerable.Range(0, count).Select(offset => LabelActionButtons.SearchIndex(offset, count, verified, previous))
            .Should().Equal(first, second, third);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void PreviousCurrencyPositionIsOnlyAHintWhenTheButtonMovesOrChangesTitle()
    {
        var previous = new Node { Tooltip = new Node() };
        var current = Button("Exalted Orb");
        var root = new Node(new Node(), new Node(new Node(previous, current)));

        LabelActionButtons.FindButton(root, 1, LabelActionButtons.ExaltedOrb, out int verified).Should().BeSameAs(current);
        LabelActionButtons.SearchIndex(0, 2, verified, previous: 0).Should().Be(1);
        LabelActionButtons.ReadTitle(previous).Should().BeNull();
        LabelActionButtons.ShouldSkipStrongboxButton(Button("Vaal Orb"), LabelActionButtons.ExaltedOrb, LabelActionButtons.ExaltedOrb).Should().BeTrue();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("Exalted Orb", "Vaal Orb", null, true)]
    [DataRow("Vaal Orb", "Vaal Orb", "Exalted Orb", false)]
    [DataRow("Wisdom Scroll", "Scroll of Wisdom", null, false)]
    [DataRow(null, "Vaal Orb", "Exalted Orb", false)]
    [DataRow("Regal Orb", "Exalted Orb", "Regal Orb", false)]
    [DataRow("Regal Orb", "Exalted Orb", "Scroll of Wisdom", true)]
    public void StrongboxProbesAllowThePreviousCurrencyWhileItsTooltipRefreshes(string? title, string expected, string? previous, bool skipped)
    {
        var icon = title == null ? new Node { Tooltip = new Node() } : Button(title);
        LabelActionButtons.ShouldSkipStrongboxButton(icon, expected, previous).Should().Be(skipped);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void AReusedStrongboxSlotMustShowExaltedBeforeItMatches()
    {
        const string regal = "Regal Orb", exalted = "Exalted Orb";
        var icon = Button(regal);
        var root = new Node(new Node(), new Node(new Node(icon)));

        LabelActionButtons.ShouldSkipStrongboxButton(icon, exalted, regal).Should().BeFalse();
        LabelActionButtons.ReadButton(root, 1, 0, exalted).Should().BeNull();

        icon.Tooltip = Button(exalted).Tooltip;

        LabelActionButtons.ReadButton(root, 1, 0, exalted).Should().BeSameAs(icon);
        LabelActionButtons.ReadButton(root, 1, 0, regal).Should().BeNull();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ExaltedButtonMustStillBeVisibleToBeSelected()
    {
        var exalted = Button("Exalted Orb");
        var key = Button("Cryptic Key");
        var root = new Node(new Node(), new Node(new Node(exalted, key)));

        LabelActionButtons.FindButton(root, 1, LabelActionButtons.ExaltedOrb, out _).Should().BeSameAs(exalted);
        exalted.IsVisible = false;
        LabelActionButtons.FindButton(root, 1, LabelActionButtons.ExaltedOrb, out _).Should().BeNull();
        LabelActionButtons.ShouldSkipStrongboxButton(key, LabelActionButtons.ExaltedOrb, LabelActionButtons.ExaltedOrb).Should().BeTrue();
        LabelActionButtons.FindButton(root, 1, "Cryptic Key", out _).Should().BeSameAs(key);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void ADirectCurrencyRowUsesTheVisibleIconAndRecognizesEitherWisdomTitle()
    {
        var wisdom = Button("Wisdom Scroll");
        var row = new Node(wisdom, new Node { IsVisible = false });
        var root = new Node(new Node(), row);

        LabelActionButtons.CountButtons(root, 1).Should().Be(0);
        LabelActionButtons.CountButtons(root, 1, nested: false).Should().Be(2);
        LabelActionButtons.ReadVisibleButton(root, 1, 0, nested: false).Should().BeSameAs(wisdom);
        LabelActionButtons.ReadVisibleButton(root, 1, 1, nested: false).Should().BeNull();
        LabelActionButtons.MatchesTitle(LabelActionButtons.ReadTitle(wisdom), LabelActionButtons.ScrollOfWisdom).Should().BeTrue();
        LabelActionButtons.MatchesTitle("Greater Regal Orb", "Regal Orb").Should().BeFalse();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void DescribeRow_ReportsWhereTooltipTitleIsUnavailable()
    {
        var icon = new Node { Tooltip = new Node() };
        var root = new Node(new Node(), new Node(new Node(icon)));
        LabelActionButtons.DescribeRow(root, 1).Should().Contain("tooltip children=0, body unavailable");
        icon.Tooltip = Button("Scroll of Wisdom").Tooltip;
        LabelActionButtons.DescribeRow(root, 1).Should().Contain("Scroll of Wisdom").And.Contain("body children=1");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void CurrencyIconSearchFindsUnhoveredButtonsAndRechecksTheirTexture()
    {
        var alchemy = new Node(new Node { TextureName = "Art/2DItems/Currency/CurrencyUpgradeToRare.dds" });
        var icon = new Node { TextureName = "Art/2DItems/Currency/CurrencyAddModToRare.dds" };
        var exalted = new Node(icon) { IsVisible = false };
        var root = new Node(new Node(), new Node(new Node(alchemy, exalted)));
        string texture = LabelActionButtons.KnownCurrencyIcon(LabelActionButtons.ExaltedOrb)!;

        LabelActionButtons.FindButtonByIcon(root, 1, 2, texture).Should().Be(1);
        LabelActionButtons.FindButtonByIcon(root, 1, 2, texture, requireVisible: true).Should().Be(-1);
        LabelActionButtons.MatchesIcon(exalted, texture).Should().BeTrue();
        LabelActionButtons.MatchesIcon(exalted, "Art/2DItems/Currency/CurrencyAddModToRare.dds").Should().BeTrue();
        LabelActionButtons.MatchesIcon(exalted, "Art/2DItems/Currency/Other/CurrencyAddModToRare.dds").Should().BeFalse();
        icon.TextureName = "Art/2DItems/Currency/CurrencyVaal.dds";
        LabelActionButtons.MatchesIcon(exalted, texture).Should().BeFalse();
        LabelActionButtons.FindButtonByIcon(root, 1, 2, texture).Should().Be(-1);
        LabelActionButtons.FindButtonByIcon(root, 1, 2, "").Should().Be(-1);
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void Poe1CurrencySearchSkipsHiddenIconsAndCanUseTheTooltipWhenTextureIsUnreadable()
    {
        const string texture = "Art/2DItems/Currency/CurrencyVaal.dds";
        var hidden = new Node(new Node { TextureName = texture }) { IsVisible = false };
        var visible = new Node(new Node { TextureName = texture }) { Tooltip = Button("Vaal Orb").Tooltip };
        var root = new Node(new Node(), new Node(new Node(hidden, visible)));

        LabelActionButtons.FindButtonByIcon(root, 1, 2, texture, requireVisible: true).Should().Be(1);
        LabelActionButtons.FindButtonByIcon(root, 1, 2, "missing.dds", requireVisible: true).Should().Be(-1);
        LabelActionButtons.FindButton(root, 1, "Vaal Orb", out int index).Should().BeSameAs(visible);
        index.Should().Be(1);
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("Scroll of Wisdom", "Art/2DItems/Currency/CurrencyIdentification.dds")]
    [DataRow("Regal Orb", "Art/2DItems/Currency/CurrencyUpgradeMagicToRare.dds")]
    [DataRow("Cryptic Key", "Art/2DItems/Currency/StrongboxSkeletonKey.dds")]
    [DataRow("Vaal Orb", "Art/2DItems/Currency/CurrencyVaal.dds")]
    [DataRow("Orb of Alchemy", "Art/2DItems/Currency/CurrencyUpgradeToRare.dds")]
    [DataRow("Orb of Scouring", "Art/2DItems/Currency/CurrencyConvertToNormal.dds")]
    [DataRow("Chaos Orb", "Art/2DItems/Currency/CurrencyRerollRare.dds")]
    public void StrongboxCurrencyFallbackMatchesItsGameArt(string name, string texture)
    {
        var icon = new Node(new Node { TextureName = texture });
        LabelActionButtons.MatchesIcon(icon, LabelActionButtons.KnownCurrencyIcon(name)).Should().BeTrue();
    }

    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow("Exalted Orb", "Greater Exalted Orb", "/CurrencyAddModToRare.dds")]
    [DataRow("Regal Orb", "Greater Regal Orb", "/CurrencyUpgradeMagicToRare.dds")]
    public void SharedTierIconsRequireTheRequestedCurrentTitle(string expected, string otherTier, string texture)
    {
        var icon = new Node(new Node { TextureName = "Art/2DItems/Currency" + texture });
        LabelActionButtons.MatchesActionIcon(icon, texture, expected).Should().BeFalse();
        icon.Tooltip = Button(otherTier).Tooltip;
        LabelActionButtons.MatchesActionIcon(icon, texture, expected).Should().BeFalse();
        icon.Tooltip = Button(expected).Tooltip;
        LabelActionButtons.MatchesActionIcon(icon, texture, expected).Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void HiddenIconCanBeLocatedForGeometryWithoutBeingClickable()
    {
        var icon = new Node { IsVisible = false };
        var root = new Node(new Node(), new Node(new Node(icon)));
        LabelActionButtons.ReadButtonElement(root, 1, 0).Should().BeSameAs(icon);
        LabelActionButtons.ReadVisibleButton(root, 1, 0).Should().BeNull();
    }

    [TestMethod]
    public void FindsCurrencyWhenTheRawTooltipTitleHasFormatting()
    {
        var title = new Node { Text = "formatted wisdom title", TextNoTags = "Scroll of Wisdom" };
        var button = new Node { Tooltip = new Node(new Node(title)) };
        var root = new Node(new Node(), new Node(new Node(button)));

        LabelActionButtons.FindButton(root, 1, LabelActionButtons.ScrollOfWisdom, out _).Should().BeSameAs(button);
    }

    [DataTestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void FindsTheRequestedIconAmongOtherCurrencyButtons(bool nested)
    {
        var alteration = Button("Orb of Alteration");
        var wisdom = Button(" Scroll of Wisdom ");
        var scouring = Button("Orb of Scouring");
        var alchemy = Button("Orb of Alchemy");
        var row = new Node(alteration, wisdom, scouring, alchemy);
        var root = new Node(new Node(), nested ? new Node(row) : row);

        LabelActionButtons.FindButton(root, 1, LabelActionButtons.ScrollOfWisdom, out int index, nested)
            .Should().BeSameAs(wisdom);
        index.Should().Be(1);
        LabelActionButtons.FindButton(root, 1, LabelActionButtons.OrbOfScouring, out _, nested)
            .Should().BeSameAs(scouring);
        LabelActionButtons.FindButton(root, 1, LabelActionButtons.OrbOfAlchemy, out _, nested)
            .Should().BeSameAs(alchemy);
    }

    [TestMethod]
    public void CorruptionRequiresAnExactNameAndAVisibleIcon()
    {
        var hidden = Button("Vaal Orb");
        hidden.IsVisible = false;
        var substring = Button("Vaal Orb Shard");
        var vaal = Button("Vaal Orb");
        var root = new Node(new Node(), new Node(new Node(hidden, substring)), new Node(new Node(new Node(), vaal)));

        LabelActionButtons.FindButton(root, 1, LabelActionButtons.VaalOrb, out _).Should().BeNull();
        LabelActionButtons.FindButton(root, 2, LabelActionButtons.VaalOrb, out int index).Should().BeSameAs(vaal);
        index.Should().Be(1);
    }

    [TestMethod]
    public void RereadingChosenSlotRejectsChangedTooltip()
    {
        var button = Button("Orb of Alchemy");
        var root = new Node(new Node(), new Node(new Node(button)));
        LabelActionButtons.FindButton(root, 1, LabelActionButtons.OrbOfAlchemy, out int index)
            .Should().BeSameAs(button);

        button.Tooltip = Button("Orb of Alteration").Tooltip;

        LabelActionButtons.ReadButton(root, 1, index, LabelActionButtons.OrbOfAlchemy).Should().BeNull();
    }

    private static Node Button(string name) => new() { Tooltip = new Node(new Node(new Node { Text = name })) };

    public sealed class Node(params Node[] children)
    {
        public bool IsVisible { get; set; } = true;
        public Node? Tooltip { get; set; }
        public string? Text { get; init; }
        public string? TextNoTags { get; init; }
        public string? TextureName { get; set; }
        public int ChildCount => children.Length;
        public Node? GetChildAtIndex(int index) => (uint)index < (uint)children.Length ? children[index] : null;
    }
}
