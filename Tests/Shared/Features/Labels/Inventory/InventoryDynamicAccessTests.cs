namespace ClickIt.Tests.Features.Labels.Inventory;

[TestClass]
public class InventoryDynamicAccessTests
{
    [DataTestMethod]
    [TestCategory("Regression")]
    [DataRow(false)]
    [DataRow(true)]
    public void FirstCollectionObject_StopsAfterFirstEntryAndDisposesEnumerator(bool firstIsNull)
    {
        object expected = new();
        bool disposed = false;
        IEnumerable<object?> Values()
        {
            try
            {
                yield return firstIsNull ? null : expected;
                throw new InvalidOperationException("The second entry must not be read.");
            }
            finally { disposed = true; }
        }

        (bool success, object? first) = InventoryDynamicAccess.TryGetFirstCollectionObject(Values());

        success.Should().Be(!firstIsNull);
        first.Should().BeSameAs(firstIsNull ? null : expected);
        disposed.Should().BeTrue();
    }

    [TestMethod]
    [TestCategory("Boundary")]
    public void FirstCollectionObject_EmptySequenceIsUnavailable()
    {
        IEnumerable<object?> Empty() { yield break; }

        InventoryDynamicAccess.TryGetFirstCollectionObject(Empty()).Should().Be((false, null));
    }
}
