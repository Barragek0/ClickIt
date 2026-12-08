namespace ClickIt.Shared.Game
{
    internal static class HostEntityPosition
    {
        internal static System.Numerics.Vector2 GetClickItGridPosition(this Entity entity)
        {
#if CLICKIT_POE2
            return entity.GridPos;
#else
            return entity.GridPosNum;
#endif
        }

        internal static System.Numerics.Vector3 GetClickItWorldPosition(this Entity entity)
        {
#if CLICKIT_POE2
            return entity.Pos;
#else
            return entity.PosNum;
#endif
        }
    }
}
