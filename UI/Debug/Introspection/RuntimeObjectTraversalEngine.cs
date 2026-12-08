using System.Linq.Expressions;

namespace ClickIt.UI.Debug.Introspection
{
    internal sealed class RuntimeObjectTraversalEngine : IDisposable
    {
        private readonly Stack<RuntimeObjectTraversalPendingNode> _stack = new();
        private readonly HashSet<object> _visited = new(VisitKeyComparer.Instance);
        private readonly HashSet<string>? _skipMembers;
        private readonly Func<object, IReadOnlyList<(string Name, object? Value)>?>? _extraChildrenProvider;
        private readonly Stopwatch _elapsedStopwatch = new();

        public RuntimeObjectTraversalOptions Options { get; }
        public bool EnforceElapsedBudget { get; }
        public int TotalProcessedNodes { get; private set; }
        public bool IsFinished { get; private set; }

        public RuntimeObjectTraversalEngine(object root, RuntimeObjectTraversalOptions options, bool enforceElapsedBudget)
        {
            Options = options;
            EnforceElapsedBudget = enforceElapsedBudget;
            _skipMembers = options.SkipMemberNames is { Count: > 0 } names
                ? new HashSet<string>(names, StringComparer.OrdinalIgnoreCase)
                : null;
            _extraChildrenProvider = options.ExtraChildrenProvider;
            _stack.Push(new RuntimeObjectTraversalPendingNode("Root", root, 0));
        }

        public IReadOnlyList<RuntimeObjectTraversalEvent> ProcessNext()
        {
            _elapsedStopwatch.Start();
            try { return ProcessNextCore(); }
            finally { _elapsedStopwatch.Stop(); }
        }

        private IReadOnlyList<RuntimeObjectTraversalEvent> ProcessNextCore()
        {
            if (IsFinished)
                return [];

            if (EnforceElapsedBudget && _elapsedStopwatch.ElapsedMilliseconds >= Options.MaxElapsedMs)
            {
                Dispose();
                return [new RuntimeObjectTraversalEvent(RuntimeObjectTraversalEventKind.TraversalStoppedTimeBudget, string.Empty, Count: Options.MaxElapsedMs)];
            }

            if (TotalProcessedNodes >= Options.MaxTotalNodes)
            {
                Dispose();
                return [new RuntimeObjectTraversalEvent(RuntimeObjectTraversalEventKind.TraversalStoppedNodeBudget, string.Empty, Count: Options.MaxTotalNodes)];
            }

            if (_stack.Count == 0)
            {
                Dispose();
                return [new RuntimeObjectTraversalEvent(RuntimeObjectTraversalEventKind.TraversalCompleted, string.Empty, Count: TotalProcessedNodes)];
            }

            RuntimeObjectTraversalPendingNode pending = _stack.Pop();
            TotalProcessedNodes++;

            List<RuntimeObjectTraversalEvent> events = [];
            try
            {
                object? value = pending.Value;
                if (value == null)
                {
                    events.Add(new RuntimeObjectTraversalEvent(RuntimeObjectTraversalEventKind.NodeNull, pending.Path));
                    return events;
                }

                Type type = value.GetType();
                if (RuntimeObjectTraversalSupport.IsSimpleType(type) || Options.IsLeafType?.Invoke(type) == true)
                {
                    events.Add(new RuntimeObjectTraversalEvent(RuntimeObjectTraversalEventKind.NodeSimple, pending.Path, RuntimeType: type, Value: value));
                    return events;
                }

                if (!type.IsValueType)
                {
                    Options.ReadObserver?.Invoke($"Reading identity: {pending.Path} ({type.FullName})");
                    object visitKey = GetVisitKey(value);
                    Options.ReadObserver?.Invoke($"Tracking identity: {pending.Path} ({type.FullName})");
                    if (!_visited.Add(visitKey))
                    {
                        events.Add(new RuntimeObjectTraversalEvent(RuntimeObjectTraversalEventKind.NodeCycle, pending.Path, RuntimeType: type));
                        return events;
                    }
                }

                if (value is IEnumerable enumerable and not string)
                {
                    Options.ReadObserver?.Invoke($"Enumerating: {pending.Path} ({type.FullName})");
                    events.Add(new RuntimeObjectTraversalEvent(RuntimeObjectTraversalEventKind.EnumerableType, pending.Path, RuntimeType: type));

                    List<RuntimeObjectTraversalPendingNode> stagedEntries = [];
                    int previewCount = 0;
                    bool hasMore = false;
                    int collectionLimit = Options.GetCollectionLimit?.Invoke(pending.Path) ?? Options.MaxCollectionItems;
                    collectionLimit = SystemMath.Clamp(collectionLimit, 1, SystemMath.Max(1, Options.MaxTotalNodes - TotalProcessedNodes - _stack.Count));
                    foreach (object? entry in enumerable)
                    {
                        if (previewCount < collectionLimit)
                        {
                            stagedEntries.Add(new RuntimeObjectTraversalPendingNode($"{pending.Path}[{previewCount}]", entry, pending.Depth + 1));
                            previewCount++;
                            continue;
                        }

                        hasMore = true;
                        break;
                    }

                    events.Add(new RuntimeObjectTraversalEvent(RuntimeObjectTraversalEventKind.EnumerablePreviewCount, pending.Path, Count: previewCount));
                    if (hasMore)
                        events.Add(new RuntimeObjectTraversalEvent(RuntimeObjectTraversalEventKind.EnumerableTruncated, pending.Path));

                    for (int i = stagedEntries.Count - 1; i >= 0; i--)
                        _stack.Push(stagedEntries[i]);

                    return events;
                }

                events.Add(new RuntimeObjectTraversalEvent(RuntimeObjectTraversalEventKind.NodeType, pending.Path, RuntimeType: type));
                if (pending.Depth >= Options.MaxDepth)
                {
                    events.Add(new RuntimeObjectTraversalEvent(RuntimeObjectTraversalEventKind.NodeMaxDepth, pending.Path));
                    return events;
                }

                Options.ReadObserver?.Invoke($"Reading metadata: {pending.Path} ({type.FullName})");
                IReadOnlyList<MemberInfo> members = RuntimeObjectTraversalSupport.GetReadableMembers(type, Options.PriorityMembers, Options.IncludeNonPublicMembers);
                Options.ReadObserver?.Invoke($"Read metadata: {pending.Path} ({type.FullName})");
                if (members.Count == 0)
                {
                    events.Add(new RuntimeObjectTraversalEvent(RuntimeObjectTraversalEventKind.NodeNoReadableMembers, pending.Path));
                    return events;
                }

                int memberCount = SystemMath.Min(members.Count, Options.MaxMembersPerObject);
                if (members.Count > Options.MaxMembersPerObject)
                    events.Add(new RuntimeObjectTraversalEvent(RuntimeObjectTraversalEventKind.MemberOutputTruncated, pending.Path, Count: members.Count - Options.MaxMembersPerObject));

                List<RuntimeObjectTraversalPendingNode> stagedMembers = [];
                for (int i = 0; i < memberCount; i++)
                {
                    MemberInfo member = members[i];
                    string memberPath = $"{pending.Path}.{member.Name}";

                    if (_skipMembers != null && _skipMembers.Contains(member.Name))
                    {
                        events.Add(new RuntimeObjectTraversalEvent(RuntimeObjectTraversalEventKind.MemberSkipped, memberPath));
                        continue;
                    }

                    Options.ReadObserver?.Invoke($"Reading member: {memberPath} ({member.DeclaringType?.FullName})");
                    if (!RuntimeObjectTraversalSupport.TryGetMemberValue(value, member, out object? memberValue))
                    {
                        events.Add(new RuntimeObjectTraversalEvent(RuntimeObjectTraversalEventKind.MemberUnavailable, memberPath));
                        continue;
                    }

                    if (memberValue == null)
                    {
                        events.Add(new RuntimeObjectTraversalEvent(RuntimeObjectTraversalEventKind.MemberNull, memberPath));
                        continue;
                    }

                    string? summary = Options.SummarizeMember?.Invoke(type, member.Name, memberValue);
                    if (summary != null)
                    {
                        events.Add(new RuntimeObjectTraversalEvent(RuntimeObjectTraversalEventKind.MemberSimple, memberPath, Value: summary));
                        continue;
                    }

                    Type memberType = memberValue.GetType();
                    if (RuntimeObjectTraversalSupport.IsSimpleType(memberType) || Options.IsLeafType?.Invoke(memberType) == true)
                    {
                        events.Add(new RuntimeObjectTraversalEvent(RuntimeObjectTraversalEventKind.MemberSimple, memberPath, Value: memberValue));
                        continue;
                    }

                    if (TotalProcessedNodes + _stack.Count + stagedMembers.Count >= Options.MaxTotalNodes)
                    {
                        events.Add(new RuntimeObjectTraversalEvent(RuntimeObjectTraversalEventKind.NodeBudgetReachedWhileSchedulingMembers, pending.Path));
                        break;
                    }

                    stagedMembers.Add(new RuntimeObjectTraversalPendingNode(memberPath, memberValue, pending.Depth + 1));
                }

                if (_extraChildrenProvider != null)
                {
                    Options.ReadObserver?.Invoke($"Reading extra children: {pending.Path} ({type.FullName})");
                    IReadOnlyList<(string Name, object? Value)>? extras = null;
                    try
                    {
                        extras = _extraChildrenProvider(value);
                    }
                    catch
                    {
                    }
                    if (extras != null)
                    {
                        for (int i = extras.Count - 1; i >= 0; i--)
                            _stack.Push(new RuntimeObjectTraversalPendingNode($"{pending.Path}.{extras[i].Name}", extras[i].Value, pending.Depth + 1));
                    }
                }

                for (int i = stagedMembers.Count - 1; i >= 0; i--)
                    _stack.Push(stagedMembers[i]);
            }
            catch (Exception ex)
            {
                events.Add(new RuntimeObjectTraversalEvent(RuntimeObjectTraversalEventKind.NodeProcessingError, pending.Path, Message: $"{ex.GetType().Name}: {ex.Message}"));
            }

            return events;
        }

        public void Dispose()
        {
            if (IsFinished)
                return;

            IsFinished = true;
            _elapsedStopwatch.Stop();
            _stack.Clear();
            _visited.Clear();
        }

        // RemoteMemoryObject wrappers are re-created per memory read, so key cycles by the underlying memory address (value equality on the boxed long) instead of reference identity.
        private static object GetVisitKey(object value)
        {
            if (value is RemoteMemoryObject remote)
            {
                try
                {
                    long address = remote.Address;
                    if (address != 0)
                        return address;
                }
                catch
                {
                }
            }
            return value;
        }

        private sealed class VisitKeyComparer : IEqualityComparer<object>
        {
            public static readonly VisitKeyComparer Instance = new();

            public new bool Equals(object? x, object? y)
                => x is long lx && y is long ly ? lx == ly : ReferenceEquals(x, y);

            public int GetHashCode(object obj)
                => obj is long l ? l.GetHashCode() : RuntimeHelpers.GetHashCode(obj);
        }
    }

    internal readonly record struct RuntimeObjectTraversalPendingNode(string Path, object? Value, int Depth);

    internal readonly record struct RuntimeObjectTraversalOptions(
        string Title,
        int MaxDepth,
        int MaxCollectionItems,
        IReadOnlyList<string> PriorityMembers,
        int MaxMembersPerObject,
        bool IncludeNonPublicMembers,
        int MaxValueChars,
        int MaxTotalNodes,
        int MaxElapsedMs,
        int ProgressNodeTotal,
        IReadOnlyList<string> SkipMemberNames,
        Func<object, IReadOnlyList<(string Name, object? Value)>?>? ExtraChildrenProvider,
        Action<string>? ReadObserver,
        Func<Type, bool>? IsLeafType,
        Func<Type, string, object, string?>? SummarizeMember,
        Func<string, int>? GetCollectionLimit);

    internal static class RuntimeObjectTraversalSupport
    {
        private readonly record struct MemberCacheKey(bool IncludeNonPublicMembers, string PriorityKey);
        private static readonly ConditionalWeakTable<Type, ConcurrentDictionary<MemberCacheKey, MemberInfo[]>> ReadableMembersCache = new();

        public static IReadOnlyList<MemberInfo> GetReadableMembers(Type type, IReadOnlyList<string> priorityMembers, bool includeNonPublicMembers)
        {
            string priorityKey = priorityMembers.Count == 0
                ? string.Empty
                : string.Join("|", priorityMembers);
            MemberCacheKey cacheKey = new(includeNonPublicMembers, priorityKey);
            var typeCache = ReadableMembersCache.GetValue(type, static _ => new());
            return typeCache.GetOrAdd(cacheKey, static (key, state) => BuildReadableMembers(state.Type, state.Priority, key.IncludeNonPublicMembers),
                (Type: type, Priority: priorityMembers));
        }

        private static MemberInfo[] BuildReadableMembers(Type type, IReadOnlyList<string> priorityMembers, bool includeNonPublicMembers)
        {
            List<MemberInfo> members = [];
            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;
            if (includeNonPublicMembers)
                flags |= BindingFlags.NonPublic;

            PropertyInfo[] properties = type.GetProperties(flags);
            for (int i = 0; i < properties.Length; i++)
            {
                PropertyInfo property = properties[i];
                if (!property.CanRead || property.GetIndexParameters().Length > 0)
                    continue;

                MethodInfo? getter = property.GetGetMethod(nonPublic: includeNonPublicMembers);
                if (getter == null)
                    continue;

                members.Add(property);
            }

            FieldInfo[] fields = type.GetFields(flags);
            for (int i = 0; i < fields.Length; i++)
                members.Add(fields[i]);

            if (members.Count > 1)
            {
                Dictionary<string, int> priorityIndex = new(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < priorityMembers.Count; i++)
                {
                    if (!priorityIndex.ContainsKey(priorityMembers[i]))
                        priorityIndex[priorityMembers[i]] = i;
                }

                members.Sort((a, b) =>
                {
                    int aPriority = priorityIndex.TryGetValue(a.Name, out int ai) ? ai : int.MaxValue;
                    int bPriority = priorityIndex.TryGetValue(b.Name, out int bi) ? bi : int.MaxValue;

                    int byPriority = aPriority.CompareTo(bPriority);
                    if (byPriority != 0)
                        return byPriority;

                    return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                });
            }

            return [.. members];
        }

        private static readonly ConditionalWeakTable<Type, ConcurrentDictionary<MemberInfo, Func<object, object?>>> AccessorCache = new();

        public static bool TryGetMemberValue(object source, MemberInfo member, out object? value)
        {
            value = null;
            if (source == null || member == null)
                return false;

            Func<object, object?> accessor = GetAccessor(member, source.GetType());
            try
            {
                value = accessor(source);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static Func<object, object?> GetAccessor(MemberInfo member, Type sourceType)
        {
            var typeCache = AccessorCache.GetValue(sourceType, static _ => new());
            return typeCache.GetOrAdd(member, static (key, type) => TryCompileAccessor(key, type), sourceType);
        }

        // Compiled getter delegates are far faster than reflection GetValue per member; any member that cannot be compiled (non-public, indexer, exotic shape) falls back to reflection.
        private static Func<object, object?> TryCompileAccessor(MemberInfo member, Type sourceType)
        {
            try
            {
                if (member is PropertyInfo property)
                {
                    if (property.GetGetMethod(nonPublic: true) is not { IsPublic: true } || property.GetIndexParameters().Length > 0)
                        return GetValueAccessor(member);
                }
                else if (member is not FieldInfo)
                {
                    return GetValueAccessor(member);
                }

                ParameterExpression instance = Expression.Parameter(typeof(object), "instance");
                Expression cast = Expression.Convert(instance, sourceType);
                Expression body = member switch
                {
                    PropertyInfo p => Expression.Convert(Expression.Property(cast, p), typeof(object)),
                    FieldInfo field => Expression.Convert(Expression.Field(cast, field), typeof(object)),
                    _ => Expression.Constant(null, typeof(object)),
                };
                return Expression.Lambda<Func<object, object?>>(body, instance).Compile();
            }
            catch
            {
                return GetValueAccessor(member);
            }
        }

        private static Func<object, object?> GetValueAccessor(MemberInfo member)
            => source => InvokeGetValue(member, source);

        private static object? InvokeGetValue(MemberInfo member, object source)
            => member switch
            {
                PropertyInfo property => property.GetValue(source),
                FieldInfo field => field.GetValue(source),
                _ => null,
            };

        public static bool IsSimpleType(Type type)
        {
            Type underlying = Nullable.GetUnderlyingType(type) ?? type;
            if (underlying.IsPrimitive || underlying.IsEnum)
                return true;

            return underlying == typeof(string)
                || underlying == typeof(decimal)
                || underlying == typeof(DateTime)
                || underlying == typeof(DateTimeOffset)
                || underlying == typeof(TimeSpan)
                || underlying == typeof(Guid);
        }
    }
}
