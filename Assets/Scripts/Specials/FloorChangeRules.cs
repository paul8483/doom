using Doom.Map;

namespace Doom.Specials
{
    /// When a "…and change" floor special swaps the sector's flat / special.
    public enum FloorChangeTiming
    {
        None,
        /// EV_DoPlat raiseAndChange / raiseToNearestAndChange, EV_DoFloor
        /// raiseFloor24AndChange: the swap happens at activation, before the
        /// plane moves.
        AtStart,
        /// EV_DoFloor lowerAndChange: the new flat / special are resolved at
        /// activation but written when T_MoveFloor finishes.
        AtEnd,
    }

    public readonly struct FloorChange
    {
        public readonly FloorChangeTiming Timing;
        public readonly string FloorFlat;
        public readonly int Special;

        public FloorChange(FloorChangeTiming timing, string floorFlat, int special)
        {
            Timing = timing;
            FloorFlat = floorFlat;
            Special = special;
        }

        public bool IsNone => Timing == FloorChangeTiming.None;
    }

    /// The flat / special swap of the "…and change" floor specials (p_plats.c,
    /// p_floor.c). Heights are handled by the regular mover; this only says
    /// what the sector's floorpic and special become, and when.
    public static class FloorChangeRules
    {
        /// Whether <paramref name="type"/> changes the floor flat at all.
        public static bool IsChangeType(int type)
        {
            switch (type)
            {
                case 14: case 15: case 66: case 67:      // raiseAndChange 32 / 24
                case 20: case 22: case 47: case 68: case 95: // raiseToNearestAndChange
                case 59: case 93:                        // raiseFloor24AndChange
                case 37: case 84:                        // lowerAndChange
                    return true;
                default:
                    return false;
            }
        }

        /// Resolve the change for <paramref name="sector"/> activated by
        /// <paramref name="lineIndex"/>. <paramref name="destFloor"/> is the
        /// mover's target height (only lowerAndChange looks at it).
        public static FloorChange Resolve(
            MapData map, ISectorHeights heights, int lineIndex, int sector, int destFloor)
        {
            if (map == null || lineIndex < 0 || lineIndex >= map.LineDefs.Length
                || sector < 0 || sector >= map.Sectors.Length)
                return default;

            var line = map.LineDefs[lineIndex];
            int type = line.Special;
            if (!IsChangeType(type)) return default;

            int frontSector = line.FrontSideIdx >= 0 && line.FrontSideIdx < map.SideDefs.Length
                ? map.SideDefs[line.FrontSideIdx].SectorIdx
                : -1;
            if (frontSector < 0 || frontSector >= map.Sectors.Length) return default;
            var front = map.Sectors[frontSector];
            var own = map.Sectors[sector];

            switch (type)
            {
                case 14: case 15: case 66: case 67:
                    // raiseAndChange: sec->floorpic = front floorpic; special untouched.
                    return new FloorChange(FloorChangeTiming.AtStart, front.FloorFlat, own.Special);
                case 20: case 22: case 47: case 68: case 95:
                    // raiseToNearestAndChange: front floorpic, "NO MORE DAMAGE" — special 0.
                    return new FloorChange(FloorChangeTiming.AtStart, front.FloorFlat, 0);
                case 59: case 93:
                    // raiseFloor24AndChange: front floorpic AND front special.
                    return new FloorChange(FloorChangeTiming.AtStart, front.FloorFlat, front.Special);
                case 37: case 84:
                {
                    // lowerAndChange: texture / special of the first two-sided
                    // neighbour (line order) whose floor sits at the destination;
                    // own values when none does. Applied when the move ends.
                    string flat = own.FloorFlat;
                    int special = own.Special;
                    if (TryFindNeighborAtHeight(map, heights, sector, destFloor, out int other))
                    {
                        flat = map.Sectors[other].FloorFlat;
                        special = map.Sectors[other].Special;
                    }
                    return new FloorChange(FloorChangeTiming.AtEnd, flat, special);
                }
                default:
                    return default;
            }
        }

        /// EV_DoFloor lowerAndChange's neighbour scan: walk the sector's lines
        /// in order, take the first two-sided one whose far sector's floor is
        /// exactly at <paramref name="height"/>.
        public static bool TryFindNeighborAtHeight(
            MapData map, ISectorHeights heights, int sector, int height, out int neighbor)
        {
            neighbor = -1;
            for (int i = 0; i < map.LineDefs.Length; i++)
            {
                var ld = map.LineDefs[i];
                if (!ld.IsTwoSided) continue;
                int frontSec = SectorOf(map, ld.FrontSideIdx);
                int backSec = SectorOf(map, ld.BackSideIdx);
                int other;
                if (frontSec == sector) other = backSec;
                else if (backSec == sector) other = frontSec;
                else continue;
                if (other < 0 || other >= map.Sectors.Length) continue;
                int floor = heights != null ? heights.FloorHeight(other) : map.Sectors[other].FloorHeight;
                if (floor == height)
                {
                    neighbor = other;
                    return true;
                }
            }
            return false;
        }

        static int SectorOf(MapData map, int sideIdx) =>
            sideIdx >= 0 && sideIdx < map.SideDefs.Length ? map.SideDefs[sideIdx].SectorIdx : -1;
    }
}
