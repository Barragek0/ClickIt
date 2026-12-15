namespace ClickIt.Tests.Shared.TestUtils;

internal sealed class EnumeratorOnlyReadOnlyList<T>(params T[] values) : IReadOnlyList<T>
{
    public int Count => values.Length;
    public T this[int index] => throw new InvalidOperationException("The source must be enumerated.");
    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)values).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
