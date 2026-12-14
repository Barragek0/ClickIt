namespace ClickIt.Core.Bootstrap;

internal static class EmbeddedDependencyLoader
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        Assembly assembly = typeof(EmbeddedDependencyLoader).Assembly;
        System.Runtime.Loader.AssemblyLoadContext? context = System.Runtime.Loader.AssemblyLoadContext.GetLoadContext(assembly);
        if (context != null)
            context.Resolving += Resolve;
    }

    private static Assembly? Resolve(System.Runtime.Loader.AssemblyLoadContext context, AssemblyName name)
    {
        if (!string.Equals(name.Name, "ZLinq", StringComparison.Ordinal))
            return null;

        using Stream? stream = typeof(EmbeddedDependencyLoader).Assembly.GetManifestResourceStream("ClickIt.Dependencies.ZLinq.dll");
        return stream == null ? null : context.LoadFromStream(stream);
    }
}
