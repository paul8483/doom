using Doom.Map;

namespace Doom.Specials
{
    /// Save schemas before v6 stored a mover's plane, direction and target but
    /// not whether it cycles. A mover captured while WAITING is obviously a
    /// door or lift; one captured mid-move used to be restored as a one-shot,
    /// so a 1.x save taken while a door opened left that door open forever.
    /// The geometry says what it was: a ceiling rising to the door-open
    /// height is a door, a floor sinking to the lowest neighbour is a lift.
    public static class LegacyMoverRules
    {
        public static bool InferCycle(
            MapData map, ISectorHeights heights, int sector,
            bool ceilingPlane, int direction, float target)
        {
            if (map == null || sector < 0 || sector >= map.Sectors.Length) return false;
            heights ??= new StaticSectorHeights(map);

            if (ceilingPlane && direction > 0)
            {
                // EV_VerticalDoor: open to the lowest neighbouring ceiling − 4.
                int doorOpen = SectorActions.ComputeTargetHeight(
                    map, heights, sector, TargetSpec.LowestNeighborCeilingMinus4);
                return Near(target, doorOpen);
            }

            if (!ceilingPlane && direction < 0)
            {
                // EV_DoPlat downWaitUpStay: down to the lowest neighbouring floor,
                // which must lie below the WAD rest height (a floor merely
                // lowering to a neighbour at its own level is a one-shot).
                int lowest = SectorActions.ComputeTargetHeight(
                    map, heights, sector, TargetSpec.LowestNeighborFloor);
                return Near(target, lowest) && lowest < map.Sectors[sector].FloorHeight;
            }

            return false;
        }

        static bool Near(float a, int b) => System.Math.Abs(a - b) < 0.5f;
    }
}
