namespace ClickIt.Tests.Shared.TestUtils
{
    internal static class EntityProbeFactory
    {
        internal static Entity Create(
            string path = "",
            string renderName = "",
            bool isValid = true,
            bool isHidden = false,
            long address = 0,
            bool isTargetable = true,
            EntityType type = EntityType.Monster,
            float distancePlayer = 0,
            float gridX = 0,
            float gridY = 0,
            float posX = 0,
            float posY = 0,
            float posZ = 0,
            bool isOpened = false)
        {
            var entity = (EntityProbe)RuntimeHelpers.GetUninitializedObject(typeof(EntityProbe));
            entity.Address = address;
            entity.Path = path;
#if CLICKIT_POE2
            // PoE2's base Path getter returns its cached path even for an uninitialized probe.
            RuntimeMemberAccessor.SetRequiredMember(entity, "<CachePath>k__BackingField", path);
#endif
            entity.RenderName = renderName;
            entity.IsValid = isValid;
            entity.IsHidden = isHidden;
            entity.IsTargetable = isTargetable;
            entity.Type = type;
            entity.DistancePlayer = distancePlayer;
            entity.GridPosNum = new System.Numerics.Vector2(gridX, gridY);
            entity.PosNum = new System.Numerics.Vector3(posX, posY, posZ);
            entity.IsOpened = isOpened;
            entity.Components = new Dictionary<Type, Component>();
            return entity;
        }

        internal static Entity WithComponent<T>(Entity entity, T component) where T : Component
        {
            if (entity is not EntityProbe probe)
                throw new InvalidOperationException($"Expected {typeof(EntityProbe).FullName}, got {entity.GetType().FullName}.");

            probe.Components[typeof(T)] = component;
            return probe;
        }
    }

    public sealed class EntityProbe : Entity
    {
        public new long Address { get; set; }

        public new bool IsValid { get; set; }

        public new bool IsHidden { get; set; }

        public new string Path { get; set; } = string.Empty;

        public new bool IsTargetable { get; set; }

        public new string RenderName { get; set; } = string.Empty;

        public new MonsterRarity? Rarity { get; set; }

        public new EntityType Type { get; set; }

        public new float DistancePlayer { get; set; }

#if CLICKIT_POE2
        public new System.Numerics.Vector2 GridPos { get; set; }
        public new System.Numerics.Vector3 Pos { get; set; }
        public new System.Numerics.Vector3 BoundsCenterPos { get; set; }
        public System.Numerics.Vector2 GridPosNum { get => GridPos; set => GridPos = value; }
        public System.Numerics.Vector3 PosNum { get => Pos; set => Pos = value; }
        public System.Numerics.Vector3 BoundsCenterPosNum { get => BoundsCenterPos; set => BoundsCenterPos = value; }
#else
        public new System.Numerics.Vector2 GridPosNum { get; set; }
        public new System.Numerics.Vector3 PosNum { get; set; }
        public new System.Numerics.Vector3 BoundsCenterPosNum { get; set; }
#endif

        public new bool IsOpened { get; set; }

        public new bool IsTransitioned { get; set; }

        public Dictionary<Type, Component> Components { get; set; } = new();

        public new T GetComponent<T>() where T : Component
            => Components.TryGetValue(typeof(T), out Component? component)
                ? (T)component
                : null!;

        public new bool HasComponent<T>() where T : Component
            => Components.ContainsKey(typeof(T));
    }

    // Chest-derived probe so DynamicAccess.GetComponent<Chest>() resolves it; the `new` IsLocked hides the base memory-read getter (read through DynamicAccess, like the classifier).
    public sealed class LockedChestProbe : Chest
    {
        public new bool IsLocked { get; set; }
        public new bool IsStrongbox { get; set; }
    }

    public sealed class MagneticProbe : Magnetic
    {
        public new int Force { get; set; }
    }
}
