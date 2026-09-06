using System.Collections.Generic;
using Doom.Map;

namespace Doom.Specials
{
    /// Pure logic mapping a triggered line to the sectors it moves and the height
    /// each should reach. Reads CURRENT heights via ISectorHeights.
    public static class SectorActions
    {
        /// Sectors carrying the given tag (tag != 0).
        public static IEnumerable<int> FindTaggedSectors(MapData map, int tag)
        {
            if (tag == 0) yield break;
            for (int s = 0; s < map.Sectors.Length; s++)
                if (map.Sectors[s].Tag == tag) yield return s;
        }

        /// Manual door (tag 0, Push): the sector on the line's back side.
        public static IEnumerable<int> FindManualDoorTarget(MapData map, int lineIndex)
        {
            if (lineIndex < 0 || lineIndex >= map.LineDefs.Length) yield break;
            var ld = map.LineDefs[lineIndex];
            int back = (ld.BackSideIdx >= 0 && ld.BackSideIdx < map.SideDefs.Length)
                ? map.SideDefs[ld.BackSideIdx].SectorIdx : -1;
            if (back >= 0) yield return back;
        }

        public static int ComputeTargetHeight(MapData map, ISectorHeights h, int sectorIdx, TargetSpec spec)
        {
            switch (spec)
            {
                case TargetSpec.LowestNeighborCeilingMinus4:
                    return LowestNeighborCeiling(map, h, sectorIdx) - 4;
                case TargetSpec.LowestNeighborCeiling:
                    // EV_DoFloor raiseFloor: `if (dest > sec->ceilingheight) dest = ceilingheight`
                    return System.Math.Min(LowestNeighborCeiling(map, h, sectorIdx),
                                           h.CeilingHeight(sectorIdx));
                case TargetSpec.LowestNeighborCeilingMinus8:
                    // raiseFloorCrush: same clamp, then −8
                    return System.Math.Min(LowestNeighborCeiling(map, h, sectorIdx),
                                           h.CeilingHeight(sectorIdx)) - 8;
                case TargetSpec.LowestNeighborFloor:
                    return LowestNeighborFloor(map, h, sectorIdx);
                case TargetSpec.HighestNeighborFloor:
                    return HighestNeighborFloor(map, h, sectorIdx);
                case TargetSpec.HighestNeighborFloorPlus8:
                {
                    // turboLower: `if (dest != sec->floorheight) dest += 8*FRACUNIT`
                    int dest = HighestNeighborFloor(map, h, sectorIdx);
                    return dest != h.FloorHeight(sectorIdx) ? dest + 8 : dest;
                }
                case TargetSpec.NextHigherFloor:
                    return NextHigherFloor(map, h, sectorIdx);
                case TargetSpec.NextLowerFloor:
                    return NextLowerFloor(map, h, sectorIdx);
                case TargetSpec.ToFloor:
                    return h.FloorHeight(sectorIdx);
                case TargetSpec.FloorPlus8:
                    return h.FloorHeight(sectorIdx) + 8;
                case TargetSpec.FloorPlus24:
                    return h.FloorHeight(sectorIdx) + 24;
                case TargetSpec.FloorPlus32:
                    return h.FloorHeight(sectorIdx) + 32;
                case TargetSpec.FloorPlus512:
                    return h.FloorHeight(sectorIdx) + 512;
                case TargetSpec.HighestNeighborCeiling:
                    return HighestNeighborCeiling(map, h, sectorIdx);
                default:
                    return h.FloorHeight(sectorIdx);
            }
        }

        private static int LowestNeighborCeiling(MapData map, ISectorHeights h, int s)
        {
            int best = int.MaxValue; bool any = false;
            foreach (var n in Neighbors.OfSector(map, s)) { any = true; best = System.Math.Min(best, h.CeilingHeight(n)); }
            return any ? best : h.CeilingHeight(s);
        }
        /// P_FindHighestCeilingSurrounding (starts at 0, neighbours only).
        private static int HighestNeighborCeiling(MapData map, ISectorHeights h, int s)
        {
            int best = int.MinValue; bool any = false;
            foreach (var n in Neighbors.OfSector(map, s)) { any = true; best = System.Math.Max(best, h.CeilingHeight(n)); }
            return any ? best : h.CeilingHeight(s);
        }
        /// P_FindLowestFloorSurrounding starts at the sector's OWN floor, so a
        /// floor that is already the lowest stays put (plats clamp `low` to
        /// the current floor the same way) instead of "lowering" upward.
        private static int LowestNeighborFloor(MapData map, ISectorHeights h, int s)
        {
            int best = h.FloorHeight(s);
            foreach (var n in Neighbors.OfSector(map, s)) best = System.Math.Min(best, h.FloorHeight(n));
            return best;
        }
        private static int HighestNeighborFloor(MapData map, ISectorHeights h, int s)
        {
            int best = int.MinValue; bool any = false;
            foreach (var n in Neighbors.OfSector(map, s)) { any = true; best = System.Math.Max(best, h.FloorHeight(n)); }
            return any ? best : h.FloorHeight(s);
        }
        private static int NextHigherFloor(MapData map, ISectorHeights h, int s)
        {
            int cur = h.FloorHeight(s); int best = int.MaxValue; bool any = false;
            foreach (var n in Neighbors.OfSector(map, s)) { int f = h.FloorHeight(n); if (f > cur && f < best) { best = f; any = true; } }
            return any ? best : cur;
        }
        private static int NextLowerFloor(MapData map, ISectorHeights h, int s)
        {
            int cur = h.FloorHeight(s); int best = int.MinValue; bool any = false;
            foreach (var n in Neighbors.OfSector(map, s)) { int f = h.FloorHeight(n); if (f < cur && f > best) { best = f; any = true; } }
            return any ? best : cur;
        }

        /// EV_BuildStairs: from `startSector`, walk the sector's lines in map
        /// order and take the first two-sided one whose FRONT is the current
        /// sector and whose back sector shares the floor flat; every matching
        /// back sector counts a step of height even when it is already moving
        /// (`tsec->specialdata` → `continue` AFTER `height += stairsize`), it
        /// just gets no new thinker and the scan goes on from the same sector.
        /// Returns the sectors to start, in order, with their target floors;
        /// <paramref name="isActive"/> reports sectors that already have a
        /// mover. The neighbour walk used to be side-agnostic and stopped at
        /// the first same-flat neighbour regardless of which side it was on.
        public static List<(int sector, int targetFloor)> BuildStairChain(
            MapData map, ISectorHeights h, int startSector, int stepUnits,
            System.Func<int, bool> isActive = null)
        {
            var result = new List<(int, int)>();
            if (startSector < 0 || startSector >= map.Sectors.Length) return result;

            var started = new HashSet<int> { startSector };
            int sec = startSector;
            string flat = map.Sectors[sec].FloorFlat;
            int height = h.FloorHeight(sec) + stepUnits;
            result.Add((sec, height));

            bool ok;
            do
            {
                ok = false;
                for (int i = 0; i < map.LineDefs.Length; i++)
                {
                    var ld = map.LineDefs[i];
                    if ((ld.Flags & LineFlagTwoSided) == 0 || ld.BackSideIdx < 0) continue;
                    if (SectorOfSide(map, ld.FrontSideIdx) != sec) continue;
                    int back = SectorOfSide(map, ld.BackSideIdx);
                    if (back < 0 || back == sec) continue;
                    if (map.Sectors[back].FloorFlat != flat) continue;

                    height += stepUnits;
                    if (started.Contains(back) || (isActive != null && isActive(back))) continue;

                    sec = back;
                    started.Add(sec);
                    result.Add((sec, height));
                    ok = true;
                    break;
                }
            } while (ok);
            return result;
        }

        /// EV_DoFloor raiseToTexture (30/96): the floor rises by the height of
        /// the SHORTEST lower texture on the sector's two-sided lines, both
        /// sides. <paramref name="lowerTextureHeight"/> maps a sidedef's lower
        /// texture name to its height — including "-": R_TextureNumForName
        /// returns texture 0 for the no-texture marker, so vanilla counts the
        /// height of texture 0 (AASTINKY / AASHITTY) for a missing lower.
        /// Returns 0 when the sector has no two-sided line (MAXINT in vanilla,
        /// i.e. an absurd rise; nothing on the maps relies on it).
        public static int ShortestLowerTexture(
            MapData map, int sector, System.Func<string, int> lowerTextureHeight)
        {
            int min = int.MaxValue;
            for (int i = 0; i < map.LineDefs.Length; i++)
            {
                var ld = map.LineDefs[i];
                if ((ld.Flags & LineFlagTwoSided) == 0 || ld.BackSideIdx < 0) continue;
                if (SectorOfSide(map, ld.FrontSideIdx) != sector && SectorOfSide(map, ld.BackSideIdx) != sector)
                    continue;
                int h0 = lowerTextureHeight(map.SideDefs[ld.FrontSideIdx].LowerTexture);
                int h1 = lowerTextureHeight(map.SideDefs[ld.BackSideIdx].LowerTexture);
                if (h0 < min) min = h0;
                if (h1 < min) min = h1;
            }
            return min == int.MaxValue ? 0 : min;
        }

        const int LineFlagTwoSided = 0x0004; // ML_TWOSIDED

        static int SectorOfSide(MapData map, int sideIdx) =>
            sideIdx >= 0 && sideIdx < map.SideDefs.Length ? map.SideDefs[sideIdx].SectorIdx : -1;
    }
}
