using System.Collections;

namespace ClickIt.Core.Runtime.Scheduling
{
    /// <summary>
    /// Adapts an ordinary nested iterator to the explicit-pump task scheduler.
    /// Null means the next pump; TimeSpan is a delay; nested iterators are
    /// completed before their parent resumes. Other yield types are rejected.
    /// </summary>
    internal static class NestedPluginTask
    {
        internal static IEnumerator<TimeSpan> Flatten(IEnumerator root, Func<object, TimeSpan?>? convertYield = null, Func<bool>? shouldYield = null)
        {
            ArgumentNullException.ThrowIfNull(root);
            return Run(root, convertYield, shouldYield).GetEnumerator();
        }

        private static IEnumerable<TimeSpan> Run(IEnumerator root, Func<object, TimeSpan?>? convertYield, Func<bool>? shouldYield)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(root);
            try
            {
                int operations = 0;
                while (stack.Count != 0)
                {
                    // A nested step may pause its own task. Do not resume its parent
                    // until the owner explicitly resumes the task.
                    if (shouldYield?.Invoke() == true)
                        yield return TimeSpan.Zero;

                    // Even an iterator producing endless empty children must yield to the host.
                    if (++operations > 64)
                    {
                        operations = 0;
                        yield return TimeSpan.Zero;
                    }

                    IEnumerator current = stack.Peek();
                    if (!current.MoveNext())
                    {
                        stack.Pop();
                        (current as IDisposable)?.Dispose();
                        continue;
                    }

                    switch (current.Current)
                    {
                        case null:
                            yield return TimeSpan.Zero;
                            break;
                        case TimeSpan delay when delay >= TimeSpan.Zero:
                            yield return delay;
                            break;
                        case IEnumerator nested:
                            if (stack.Contains(nested))
                                throw new InvalidOperationException("A task cannot yield an active ancestor iterator.");
                            if (stack.Count >= 64)
                                throw new InvalidOperationException("Nested task depth exceeded the supported limit.");
                            stack.Push(nested);
                            break;
                        default:
                            TimeSpan? converted = convertYield?.Invoke(current.Current);
                            if (!converted.HasValue || converted.Value < TimeSpan.Zero)
                                throw new InvalidOperationException("Unsupported nested task yield value.");
                            yield return converted.Value;
                            break;
                    }
                }
            }
            finally
            {
                List<Exception>? failures = null;
                while (stack.Count != 0)
                {
                    try { (stack.Pop() as IDisposable)?.Dispose(); }
                    catch (Exception error) { (failures ??= []).Add(error); }
                }
                if (failures != null)
                    throw new AggregateException("Nested task cleanup failed.", failures);
            }
        }
    }
}
