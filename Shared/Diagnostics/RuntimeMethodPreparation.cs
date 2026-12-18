namespace ClickIt.Shared.Diagnostics;

internal static class RuntimeMethodPreparation
{
    internal static void Prepare(Delegate method)
    {
        try
        {
            RuntimeHelpers.PrepareMethod(method.Method.MethodHandle);
        }
        catch (NotSupportedException)
        {
            // Runtimes without explicit preparation compile the method on first use.
        }
    }
}
