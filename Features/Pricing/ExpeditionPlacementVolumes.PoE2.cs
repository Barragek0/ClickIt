namespace ClickIt.Features.Pricing;

internal static class ExpeditionPlacementVolumes
{
    // AutoExpedition's 1.0 Volumes.cs and Offsets.cs document this tile and component layout.
    private const int TileSize = 23, TileBytes = 0x38, EntryBytes = 16;
    private const long LowestPointer = 0x10000;
    // The December 22 AutoExpedition site capture resolves the first key and finds a tagged volume.
    private const long CurrentVolumeDescriptorRva = 0x3A8025C, OriginalVolumeDescriptorRva = 0x3A711D0;
    private const ushort NoPlacementTag = 0x970C;

    internal static int? ReadDetonatorQuarterTurns(Vector2 grid)
    {
        foreach (Entity entity in EntityEventHub.Instance.ExpeditionDetonators.Snapshot())
        {
            try
            {
                if (entity.IsValid && entity.GridPos == grid && entity.GetComponent<Positioned>() is { } positioned
                    && float.IsFinite(positioned.Rotation))
                    return (int)MathF.Round(positioned.Rotation % MathF.Tau / (MathF.PI / 2f)) & 3;
            }
            catch { }
        }
        return null;
    }

    internal static bool InsideDetonatorFootprint(Vector2 offset, int? quarterTurns)
    {
        // ExpeditionIcons measures the footprint in grid units relative to the detonator anchor.
        static bool Inside(float x, float y) => x is >= -11.5f and <= 10.5f && y is >= -8.5f and <= 23.5f;
        float x = offset.X, y = offset.Y;
        return quarterTurns switch
        {
            0 => Inside(x, y),
            1 => Inside(y, -x),
            2 => Inside(-x, -y),
            3 => Inside(-y, x),
            _ => Inside(x, y) || Inside(y, -x) || Inside(-x, -y) || Inside(-y, x)
        };
    }

    internal static ImmutableArray<SystemDrawingRectangle> Read(GameController controller, long info, ExpeditionPriceOverlay.WireGrid wire)
    {
        try
        {
            byte[] ReadBytes(long address, int size)
                => address > LowestPointer && controller.Memory.ReadBytes(address, size) is { } bytes && bytes.Length == size
                    ? bytes : throw new InvalidOperationException();
            long Pointer(long address) => BitConverter.ToInt64(ReadBytes(address, sizeof(long)));
            byte[] Vector(long address, int maximumEntries)
            {
                byte[] bounds = ReadBytes(address, 16);
                long first = BitConverter.ToInt64(bounds), last = BitConverter.ToInt64(bounds, 8);
                if (first == last)
                    return [];
                if (first <= LowestPointer || last < first || last - first > maximumEntries * EntryBytes || (last - first) % EntryBytes != 0)
                    throw new InvalidOperationException();
                return ReadBytes(first, (int)(last - first));
            }

            long session = Pointer(Pointer(info + 0x48) + 0x2270);
            if (session <= LowestPointer || controller.Memory.AddressOfProcess <= LowestPointer)
                return default;
            long module = controller.Memory.AddressOfProcess;
            byte[] terrain = ReadBytes(session + 0x940 + 0x18, 24);
            long width = BitConverter.ToInt64(terrain), height = BitConverter.ToInt64(terrain, 8);
            long tiles = BitConverter.ToInt64(terrain, 16);
            if (width is < 1 or > 4096 || height is < 1 or > 4096 || tiles <= LowestPointer)
                return default;
            int left = SystemMath.Max(0, wire.OriginX - 1), top = SystemMath.Max(0, wire.OriginY - 1);
            int right = (int)SystemMath.Min(width - 1, wire.OriginX + (wire.Width + 1) / 2);
            int bottom = (int)SystemMath.Min(height - 1, wire.OriginY + (wire.Height + 1) / 2);
            if (left > right || top > bottom || (long)(right - left + 1) * (bottom - top + 1) > 16384)
                return default;

            HashSet<long> instances = [];
            Dictionary<long, int> slots = [];
            var zones = ImmutableArray.CreateBuilder<SystemDrawingRectangle>();
            for (int y = top; y <= bottom; y++)
            {
                byte[] row = ReadBytes(tiles + (y * width + left) * TileBytes, (right - left + 1) * TileBytes);
                for (int offset = 0; offset < row.Length; offset += TileBytes)
                {
                    long first = BitConverter.ToInt64(row, offset + 0x10), last = BitConverter.ToInt64(row, offset + 0x18);
                    if (first == last)
                        continue;
                    if (first <= LowestPointer || last < first || last - first > 4096 * EntryBytes || (last - first) % EntryBytes != 0)
                        return default;
                    byte[] objects = ReadBytes(first, (int)(last - first));
                    for (int entry = 0; entry < objects.Length; entry += EntryBytes)
                    {
                        long wrapper = BitConverter.ToInt64(objects, entry);
                        if (wrapper <= LowestPointer || (objects[entry + 8] & 0x7F) < 4)
                            continue;
                        long instance = Pointer(wrapper + 8);
                        if (instance <= LowestPointer || !instances.Add(instance))
                            continue;

                        long type = Pointer(instance + 8);
                        if (type <= LowestPointer)
                            continue;
                        if (!slots.TryGetValue(type, out int slot))
                        {
                            long registry = Pointer(type + 0x28);
                            slot = -1;
                            if (registry > LowestPointer)
                            {
                                byte[] entries = Vector(registry + 0x28, 32);
                                for (int i = 0; i < entries.Length; i += EntryBytes)
                                    if (BitConverter.ToInt64(entries, i) - module is CurrentVolumeDescriptorRva or OriginalVolumeDescriptorRva)
                                    {
                                        slot = BitConverter.ToInt32(entries, i + 8);
                                        break;
                                    }
                            }
                            slots[type] = slot;
                        }
                        if (slot is < 0 or > 64)
                            continue;
                        long parts = Pointer(instance + 0x10);
                        long part = parts > LowestPointer ? Pointer(parts + slot * sizeof(long)) : 0;
                        if (part <= LowestPointer)
                            continue;
                        byte[] volume = ReadBytes(part + 0x40, 10);
                        if (BitConverter.ToUInt16(volume, 8) != NoPlacementTag)
                            continue;
                        int w = BitConverter.ToInt32(volume), h = BitConverter.ToInt32(volume, 4);
                        long owner = Pointer(part + 8);
                        long position = owner > LowestPointer ? Pointer(owner + 0x98) : 0;
                        if (w is < 1 or > 4096 || h is < 1 or > 4096 || position <= LowestPointer)
                            return default;
                        byte[] center = ReadBytes(position + 0x44C, 8);
                        int x = BitConverter.ToInt32(center), cy = BitConverter.ToInt32(center, 4);
                        if (x < 0 || x >= width * TileSize || cy < 0 || cy >= height * TileSize)
                            return default;
                        zones.Add(new(x - w / 2, cy - h / 2, w, h));
                    }
                }
            }
            // A stale descriptor must not be mistaken for a successfully read site with no volumes.
            return instances.Count > 0 && !slots.Values.Any(static slot => slot is >= 0 and <= 64)
                ? default : zones.ToImmutable();
        }
        catch { return default; }
    }
}
