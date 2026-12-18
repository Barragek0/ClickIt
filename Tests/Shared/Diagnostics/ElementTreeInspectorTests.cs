namespace ClickIt.Tests.Shared.Diagnostics;

[TestClass]
public sealed class ElementTreeInspectorTests
{
    [TestMethod]
    [TestCategory("Regression")]
    public void ApplyDiff_EnumeratesRootAndChildLists()
    {
        var child = new ElementNodeSnapshot("root.child", "child", "", 0, [], []);
        var children = new EnumeratorOnlyReadOnlyList<ElementNodeSnapshot>(child);
        var root = new ElementNodeSnapshot("root", "root", "", 0, [], children);
        var roots = new EnumeratorOnlyReadOnlyList<ElementNodeSnapshot>(root);
        var method = typeof(ElementTreeInspector)
            .GetMethod("ApplyDiff", BindingFlags.Static | BindingFlags.NonPublic)!;

        var result = (List<ElementNodeSnapshot>)method.Invoke(null,
            [Array.Empty<ElementNodeSnapshot>(), roots])!;

        result.Should().ContainSingle().Which.Nodes.Should().ContainSingle().Which.Name.Should().Be("child");
    }

    [TestMethod]
    [TestCategory("Regression")]
    public void Capture_PreservesNestedNodeOrderAndReportsPreviousValues()
    {
        var inspector = new ElementTreeInspector();
        var root = new InspectionProbe
        {
            Value = "before",
            Entries = [new InspectionProbe { Value = "first" }, new InspectionProbe { Value = "second" }]
        };

        inspector.Capture(root, null, "initial");
        inspector.Latest!.Value.IsBaseline.Should().BeTrue();
        root.Value = "after";
        root.Entries[0].Value = "changed";
        inspector.Capture(root, null, "updated");

        var capture = inspector.Latest!.Value;
        capture.IsBaseline.Should().BeFalse();
        var node = capture.Nodes.Should().ContainSingle().Which;
        node.Properties.Should().Contain(property => property.Name == nameof(InspectionProbe.Value)
            && property.Value == "after" && property.PreviousValue == "before");
        var entries = node.Nodes.Single(child => child.Name == nameof(InspectionProbe.Entries));
        entries.Nodes.Select(child => child.Name).Should().Equal("[0]", "[1]");
        entries.Nodes[0].Properties.Should().Contain(property => property.Name == nameof(InspectionProbe.Value)
            && property.Value == "changed" && property.PreviousValue == "first");
        entries.Nodes[1].Properties.Should().Contain(property => property.Name == nameof(InspectionProbe.Value)
            && property.Value == "second" && property.PreviousValue == null);
    }

    public sealed class InspectionProbe
    {
        public string Value { get; set; } = string.Empty;
        public List<InspectionProbe> Entries { get; set; } = [];
    }
}
