namespace ClickIt.Features.Blight;

internal static class BlightHelpers
{
    // Robust StateMachine-state value read: the obfuscated per-state Value can be an int/long/byte and can throw for an unrelated state, so convert defensively and treat an unreadable value as 0.
    internal static long TryReadStateValue(dynamic state)
    {
        try { return Convert.ToInt64(state.Value); }
        catch { return 0; }
    }

    internal static BlightTowerType? MapTowerIdToType(string towerId)
    {
        if (string.IsNullOrEmpty(towerId))
            return null;
        return BlightTowerData.MapTowerIdToType(towerId);
    }

    internal static bool IsSpecializationTowerId(string towerId)
        => BlightTowerData.IsSpecializationTowerId(towerId);

    internal static BlightTowerType DetectFoundationTypeFromPath(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return BlightTowerType.Chilling;

        int idx = path.LastIndexOf("BlightFoundation", StringComparison.OrdinalIgnoreCase);
        if (idx < 0)
            return BlightTowerType.Chilling;

        string suffix = path[(idx + "BlightFoundation".Length)..];
        return BlightTowerData.MapFoundationSuffix(suffix) ?? BlightTowerType.Chilling;
    }

    // Path-derived tower type from a retained/stale tower entity (e.g. "...BlightTowerFlameRank3@83"). The BlightTower component is unreadable once the entity streams out, so the path marker between "BlightTower" and "Rank" is the only signal — used to keep far-away towers in the coverage set.
    internal static BlightTowerType? DetectTowerTypeFromPath(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return null;
        int idx = path.LastIndexOf("BlightTower", StringComparison.OrdinalIgnoreCase);
        if (idx < 0)
            return null;
        int rankIdx = path.LastIndexOf("Rank", StringComparison.OrdinalIgnoreCase);
        if (rankIdx <= idx)
            return null;
        string marker = path[(idx + "BlightTower".Length)..rankIdx];
        return marker switch
        {
            "Flame" => BlightTowerType.Fireball,
            "Chilling" => BlightTowerType.Chilling,
            "Stunning" => BlightTowerType.Seismic,
            "Buff" => BlightTowerType.Empowering,
            "Shocking" => BlightTowerType.ShockNova,
            "Minion" => BlightTowerType.Summoning,
            _ => null,
        };
    }

    internal static string? DetectBaseTowerIdFromPath(string? path)
    {
        BlightTowerType? type = DetectTowerTypeFromPath(path);
        int rank = DetectUpgradeRankFromPath(path);
        if (!type.HasValue || rank is < 1 or > 3)
            return null;
        int rankIndex = path!.LastIndexOf("Rank", StringComparison.OrdinalIgnoreCase);
        if (rankIndex + 5 < path.Length && char.IsAsciiDigit(path[rankIndex + 5]))
            return null;

        foreach (BlightTowerInfo tower in BlightTowerData.Catalog)
            if (tower.Type == type.Value && tower.Specialization == TowerSpecialization.None
                && tower.Id != BlightTowerId.EmptyNode && ParseTowerIdLevel(tower.DatId) == rank)
                return tower.DatId;
        return null;
    }

    internal static int DetectUpgradeRankFromEntityPath(Entity? entity)
    {
        if (entity == null)
            return 0;
        try
        {
            return DetectUpgradeRankFromPath(entity.Path);
        }
        catch { }
        return 0;
    }

    // Path-based rank detection so callers can feed a CACHED path instead of re-reading entity.Path (a per-read process-memory access + string allocation) in hot per-tick loops.
    internal static int DetectUpgradeRankFromPath(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return 0;
        int rankIdx = path.LastIndexOf("Rank", StringComparison.OrdinalIgnoreCase);
        if (rankIdx < 0 || rankIdx + 4 >= path.Length)
            return 0;
        char rankChar = path[rankIdx + 4];
        if (char.IsDigit(rankChar))
            return rankChar - '0';
        return 0;
    }

    internal static int ParseTowerIdLevel(string towerId)
    {
        for (int i = towerId.Length - 1; i >= 0; i--)
        {
            if (char.IsDigit(towerId[i]))
            {
                int start = i;
                while (start > 0 && char.IsDigit(towerId[start - 1]))
                    start--;
                if (int.TryParse(towerId.AsSpan(start, i - start + 1), out int level))
                    return level;
            }
        }
        return 0;
    }

    internal static NumericsVector2 GetGridPosition(Entity entity)
    {
        try { return entity.GetClickItGridPosition(); }
        catch { return NumericsVector2.Zero; }
    }

    internal static bool SameGridPosition(NumericsVector2 a, NumericsVector2 b)
        => MathF.Abs(a.X - b.X) < 1f && MathF.Abs(a.Y - b.Y) < 1f;

    internal static int FindTowerIndexAt(IReadOnlyList<BlightCachedTower> towers, NumericsVector2 pos)
    {
        for (int i = 0; i < towers.Count; i++)
            if (SameGridPosition(towers[i].WorldPosition, pos))
                return i;
        return -1;
    }

    internal static BlightCachedTower? FindTowerAt(IReadOnlyList<BlightCachedTower> towers, NumericsVector2 pos)
    {
        int index = FindTowerIndexAt(towers, pos);
        return index >= 0 ? towers[index] : null;
    }

    internal static bool TryGetTowerId(Entity entity, string? path, out string towerId)
    {
#if CLICKIT_POE2
        // The shared Blight cache still compiles in PoE2, which has no native tower component.
        towerId = DetectBaseTowerIdFromPath(path) ?? string.Empty;
        return towerId.Length != 0;
#else
        towerId = string.Empty;
        if (!DynamicAccess.TryGetComponent(entity, out BlightTower? component) || component == null)
            return false;
        towerId = GetBlightTowerId(component);
        return true;
#endif
    }

    internal static string GetBlightTowerId(object tower)
    {
        try
        {
            dynamic? dynTower = tower;
            dynamic? info = dynTower?.Info;
            return info?.Id as string ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    // World (PosNum) space is grid * scale; Camera.WorldToScreen takes WORLD positions.
    internal static NumericsVector3 GridToWorld(NumericsVector2 grid)
    {
        float scale = 1f / PoeMapExtension.WorldToGridConversion;
        return new NumericsVector3(grid.X * scale, grid.Y * scale, 0f);
    }

    internal static float GridToWorldRadius(float gridRadius)
        => gridRadius / PoeMapExtension.WorldToGridConversion;

    // World (beam) coordinates -> grid. Beams are stored in world space; the coverage/geometry pipeline works in grid space, so each beam's start becomes the segment's grid anchor.
    internal static NumericsVector2 WorldToGrid(NumericsVector3 world)
        => new(world.X * PoeMapExtension.WorldToGridConversion, world.Y * PoeMapExtension.WorldToGridConversion);

    // The beam is the true lane geometry; fall back to the icon's dot position when the beam could not be read (a zero start).
    internal static NumericsVector2 BeamAnchorToGrid(NumericsVector2 gridPos, NumericsVector3 beamStart)
        => (beamStart.X == 0f && beamStart.Y == 0f && beamStart.Z == 0f) ? gridPos : WorldToGrid(beamStart);

    // The beam's world start carries the terrain Z that lane labels and arrows project against.
    internal static NumericsVector3 BeamWorld(NumericsVector2 gridPos, NumericsVector3 beamStart)
        => (beamStart.X == 0f && beamStart.Y == 0f && beamStart.Z == 0f) ? GridToWorld(gridPos) : beamStart;

    internal static bool IsScreenPosInWindow(NumericsVector2 screenPos, Size2F windowSize, float allowance)
        => screenPos.X >= -allowance && screenPos.X <= windowSize.Width + allowance
            && screenPos.Y >= -allowance && screenPos.Y <= windowSize.Height + allowance;

    internal static bool IsWorldPosOnScreen(Camera camera, Size2F windowSize, NumericsVector3 worldPos, float allowance = 24f)
    {
        try
        {
            return IsScreenPosInWindow(camera.WorldToScreen(worldPos), windowSize, allowance);
        }
        catch { return false; }
    }

    internal static bool IsGridPosOnScreen(Camera camera, Size2F windowSize, NumericsVector2 gridPos, float allowance = 24f)
        => IsWorldPosOnScreen(camera, windowSize, GridToWorld(gridPos), allowance);

    internal static bool IsGridPosOffScreen(Camera camera, Size2F windowSize, NumericsVector2 gridPos)
    {
        try
        {
            return !IsScreenPosInWindow(camera.WorldToScreen(GridToWorld(gridPos)), windowSize, 0f);
        }
        catch { return false; }
    }
}
