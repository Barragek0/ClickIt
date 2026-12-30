namespace ClickIt.Features.Area
{
    internal static class AreaUiNodeTraversal
    {
        internal static RectangleF? ResolveKnownVisibleRectangleFromNodePath(object? root, params int[] childPath)
            => ResolveKnownVisibleRectangleFromNodePath(root, out _, childPath);

        internal static RectangleF? ResolveKnownVisibleRectangleFromNodePath(object? root, out bool visibleWithoutRectangle, params int[] childPath)
            => ResolveKnownVisibleRectangleFromNodePath(root, out visibleWithoutRectangle, false, childPath);

        internal static RectangleF? ResolveKnownVisibleRectangleFromNodePath(object? root, out bool visibleWithoutRectangle, bool useParentRectangle, params int[] childPath)
        {
            visibleWithoutRectangle = true;
            try
            {
                object? current = root;
                object? parent = null;
                foreach (int index in childPath)
                {
                    parent = current;
                    if (!TryGetKnownChild(current, index, out current, out bool absent))
                    {
                        if (!absent)
                            return null;
                        visibleWithoutRectangle = false;
                        return RectangleF.Empty;
                    }
                }
                if (!TryReadVisibility(current, out bool valid, out bool visible) || !valid)
                    return null;
                if (!visible)
                {
                    visibleWithoutRectangle = false;
                    return RectangleF.Empty;
                }
                object? rectangleElement = useParentRectangle ? parent : current;
                if (useParentRectangle && (!TryReadVisibility(rectangleElement, out bool parentValid, out _) || !parentValid))
                    return null;
                if (!TryGetClientRect(rectangleElement!, out RectangleF rect)
                    || !float.IsFinite(rect.X) || !float.IsFinite(rect.Y)
                    || !float.IsFinite(rect.Width) || !float.IsFinite(rect.Height))
                    return null;
                if (useParentRectangle && (rect.Width <= 1f || rect.Height <= 1f))
                    return null;
                visibleWithoutRectangle = false;
                if (rect.Width <= 1f || rect.Height <= 1f)
                    return RectangleF.Empty;
                return rect;
            }
            catch
            {
                return null;
            }
        }

        internal static bool TryGetKnownChild(object? source, int index, out object? child, out bool absent)
        {
            child = null;
            absent = false;
            if (source == null || index < 0)
                return false;
            if (source is Element element)
            {
                IList<Element> children = element.Children;
                if (children == null)
                    return false;
                if (index >= children.Count)
                {
                    absent = true;
                    return false;
                }
                child = children[index];
                return child != null;
            }
            object? value = source is IList ? source
                : TryReadMemberValue(source, "Children", out object? raw) ? raw : null;
            if (value is not IList list)
                return false;
            if (index >= list.Count)
            {
                absent = true;
                return false;
            }
            child = list[index];
            return child != null;
        }

        internal static RectangleF ResolveVisibleRectangleFromNodePath(object? root, params int[] childPath)
        {
            return TryResolveRectangleFromNodePath(root, requireVisibleElement: true, childPath: childPath, out RectangleF rect)
                ? rect
                : RectangleF.Empty;
        }

        internal static RectangleF ResolveRectangleFromNodePath(object? root, params int[] childPath)
        {
            return TryResolveRectangleFromNodePath(root, requireVisibleElement: false, childPath: childPath, out RectangleF rect)
                ? rect
                : RectangleF.Empty;
        }

        internal static bool TryResolveRectangleFromNodePath(object? root, bool requireVisibleElement, int[]? childPath, out RectangleF rect)
        {
            rect = RectangleF.Empty;
            if (root == null || childPath == null || childPath.Length == 0)
                return false;

            object? current = root;
            for (int i = 0; i < childPath.Length; i++)
                if (!TryGetChildNode(current, childPath[i], out current) || current == null)
                    return false;


            if (requireVisibleElement)
            {
                if (!TryReadVisibility(current, out bool elementIsValid, out bool elementIsVisible))
                    return false;

                if (!AreaVisibilityRules.ShouldUseVisibleUiBlockedRectangle(elementIsValid, elementIsVisible))
                    return false;
            }

            if (!TryGetClientRect(current, out RectangleF resolvedRect))
                return false;

            if (resolvedRect.Width <= 1f || resolvedRect.Height <= 1f)
                return false;

            rect = resolvedRect;
            return true;
        }

        internal static bool TryReadVisibility(object? source, out bool isValid, out bool isVisible)
        {
            isVisible = false;

            if (source is Element element)
            {
                return DynamicAccess.TryReadBool(element, DynamicAccessProfiles.IsValid, out isValid)
                    && DynamicAccess.TryReadBool(element, DynamicAccessProfiles.IsVisible, out isVisible);
            }

            if (!TryReadBoolMember(source, "IsValid", out isValid))
                return false;

            return TryReadBoolMember(source, "IsVisible", out isVisible);
        }

        internal static List<object?> ResolveChildNodes(object source)
        {
            List<object?> children = [];
            for (int i = 0; i < 256; i++)
            {
                if (!TryGetChildNode(source, i, out object? child) || child == null)
                    break;

                children.Add(child);
            }

            return children;
        }

        internal static bool TryResolveChildNodes(object source, out List<object?> children)
        {
            children = [];
            try
            {
                if (source is Element element)
                {
                    IList<Element> elementChildren = element.Children;
                    if (elementChildren == null || elementChildren.Count > 256)
                        return false;
                    int elementCount = elementChildren.Count;
                    for (int i = 0; i < elementCount; i++)
                    {
                        Element? child = elementChildren[i];
                        if (child == null)
                            return false;
                        children.Add(child);
                    }
                    return elementChildren.Count == elementCount;
                }
                object? raw = TryReadMemberValue(source, "Children", out object? value) ? value : null;
                if (raw is not IList list || list.Count > 256)
                    return false;
                int count = list.Count;
                for (int i = 0; i < count; i++)
                {
                    object? child = list[i];
                    if (child == null)
                        return false;
                    children.Add(child);
                }
                return list.Count == count;
            }
            catch
            {
                return false;
            }
        }

        internal static bool TryGetClientRect(object source, out RectangleF rect)
        {
            rect = RectangleF.Empty;
            if (source is Element element)
            {
                return DynamicAccess.TryGetDynamicValue(element, DynamicAccessProfiles.ClientRect, out object? rawElementRect)
                    && rawElementRect is RectangleF elementRect
                    && (rect = elementRect) == elementRect;
            }

            if (TryReadMemberValue(source, "ClientRect", out object? rawRect) && rawRect is RectangleF rectangle)
            {
                rect = rectangle;
                return true;
            }

            return false;
        }

        internal static bool TryGetChildNode(object? source, int index, out object? child)
        {
            child = null;
            if (index < 0)
                return false;

            if (source is Element element)
            {
                IList<Element> elementChildren = element.Children;
                if (elementChildren != null && index < elementChildren.Count)
                {
                    child = elementChildren[index];
                    return child != null;
                }

                _ = DynamicAccess.TryGetChildAtIndex(element, index, out child);
                return child != null;
            }

            if (source is IList list)
            {
                if (index >= list.Count)
                    return false;

                child = list[index];
                return child != null;
            }

            if (!TryReadMemberValue(source, "Children", out object? rawChildren) || rawChildren is not IEnumerable children)
                return false;

            int currentIndex = 0;
            foreach (object? candidate in children)
            {
                if (currentIndex == index)
                {
                    child = candidate;
                    return child != null;
                }

                currentIndex++;
            }

            return false;
        }

        private static bool TryReadBoolMember(object? source, string memberName, out bool value)
        {
            value = false;
            return TryReadMemberValue(source, memberName, out object? rawValue)
                && rawValue is bool boolValue
                && (value = boolValue) == boolValue;
        }

        private static bool TryReadMemberValue(object? source, string memberName, out object? value)
        {
            value = null;
            if (source == null || string.IsNullOrWhiteSpace(memberName))
                return false;

            Type? currentType = source.GetType();
            while (currentType != null)
            {
                PropertyInfo? property = currentType.GetProperty(memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (property?.GetMethod != null)
                {
                    value = property.GetValue(source);
                    return true;
                }

                FieldInfo? field = currentType.GetField(memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                    ?? currentType.GetField($"<{memberName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                    ?? currentType.GetField($"_{char.ToLowerInvariant(memberName[0])}{memberName[1..]}", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field != null)
                {
                    value = field.GetValue(source);
                    return true;
                }

                currentType = currentType.BaseType;
            }

            return false;
        }
    }
}
