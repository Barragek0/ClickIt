namespace ClickIt.Core.Bootstrap;

internal static class EmbeddedDependencyLoader
{
    private static readonly Lock Gate = new();
    private static int _leases;
    private static bool _registered;

    [ModuleInitializer]
    internal static void Initialize()
    {
        lock (Gate)
            Register();
    }

    internal static void Acquire()
    {
        lock (Gate)
        {
            Register();
            _leases++;
        }
    }

    internal static void Release()
    {
        lock (Gate)
        {
            if (_leases == 0 || --_leases != 0)
                return;
            Assembly assembly = typeof(EmbeddedDependencyLoader).Assembly;
            System.Runtime.Loader.AssemblyLoadContext? context = System.Runtime.Loader.AssemblyLoadContext.GetLoadContext(assembly);
            if (context != null && _registered)
                context.Resolving -= Resolve;
            _registered = false;
        }
    }

    private static void Register()
    {
        if (_registered)
            return;
        Assembly assembly = typeof(EmbeddedDependencyLoader).Assembly;
        System.Runtime.Loader.AssemblyLoadContext? context = System.Runtime.Loader.AssemblyLoadContext.GetLoadContext(assembly);
        if (context != null)
        {
            context.Resolving += Resolve;
            _registered = true;
        }
    }

    private static Assembly? Resolve(System.Runtime.Loader.AssemblyLoadContext context, AssemblyName name)
    {
        if (!string.Equals(name.Name, "ZLinq", StringComparison.Ordinal))
            return null;

        using Stream? stream = typeof(EmbeddedDependencyLoader).Assembly.GetManifestResourceStream("ClickIt.Dependencies.ZLinq.dll");
        return stream == null ? null : context.LoadFromStream(stream);
    }
}
