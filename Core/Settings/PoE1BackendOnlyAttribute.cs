namespace ClickIt.Core.Settings
{
    // PoE1 already ignores these backend properties; PoE2's parser needs its native IgnoreMenu attribute.
    [AttributeUsage(AttributeTargets.Property)]
    internal sealed class PoE1BackendOnlyAttribute : Attribute { }
}
