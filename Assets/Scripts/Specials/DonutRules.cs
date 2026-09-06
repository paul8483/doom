using Doom.Map;

namespace Doom.Specials
{
    /// EV_DoDonut (type 9): the tagged "hole" sector s1 lowers to the outer
    /// sector s3's floor while the "ring" s2 around it rises to the same
    /// height and takes s3's flat (special 0) when it arrives.
    public readonly struct DonutPlan
    {
        public readonly int Hole;      // s1: lowers (lowerFloor)
        public readonly int Ring;      // s2: rises (donutRaise), flat changes at the end
        public readonly int Outer;     // s3: supplies the target floor and the flat
        public readonly int TargetFloor;
        public readonly string RingFlat;

        public DonutPlan(int hole, int ring, int outer, int targetFloor, string ringFlat)
        {
            Hole = hole; Ring = ring; Outer = outer; TargetFloor = targetFloor; RingFlat = ringFlat;
        }
    }

    public static class DonutRules
    {
        public const int Type = 9;

        /// p_floor.c EV_DoDonut, ported literally: s2 = getNextSector(s1's
        /// FIRST line, s1) — null when that line is one-sided; then s3 is the
        /// BACK sector of the first line of s2 whose back sector is not s1.
        /// (Vanilla's `!s2->lines[i]->flags & ML_TWOSIDED` never rejects a
        /// line — operator precedence — so only the back-sector test counts;
        /// a one-sided line there would dereference NULL, which we skip.)
        public static bool TryPlan(MapData map, ISectorHeights heights, int hole, out DonutPlan plan)
        {
            plan = default;
            if (map == null || hole < 0 || hole >= map.Sectors.Length) return false;

            int firstLine = FirstLineOfSector(map, hole);
            if (firstLine < 0) return false;
            int ring = OtherSector(map, map.LineDefs[firstLine], hole);
            if (ring < 0) return false;

            for (int i = 0; i < map.LineDefs.Length; i++)
            {
                var ld = map.LineDefs[i];
                if (!TouchesSector(map, ld, ring)) continue;
                if (ld.BackSideIdx < 0) continue;
                int back = SectorOfSide(map, ld.BackSideIdx);
                if (back < 0 || back == hole) continue;

                int target = heights != null ? heights.FloorHeight(back) : map.Sectors[back].FloorHeight;
                plan = new DonutPlan(hole, ring, back, target, map.Sectors[back].FloorFlat);
                return true;
            }
            return false;
        }

        /// getNextSector: the far side of a two-sided line, or -1.
        static int OtherSector(MapData map, LineDef ld, int sector)
        {
            if ((ld.Flags & 0x0004) == 0 || ld.BackSideIdx < 0) return -1;
            int front = SectorOfSide(map, ld.FrontSideIdx);
            int back = SectorOfSide(map, ld.BackSideIdx);
            if (front == sector) return back;
            if (back == sector) return front;
            return -1;
        }

        static int FirstLineOfSector(MapData map, int sector)
        {
            for (int i = 0; i < map.LineDefs.Length; i++)
                if (TouchesSector(map, map.LineDefs[i], sector)) return i;
            return -1;
        }

        static bool TouchesSector(MapData map, LineDef ld, int sector) =>
            SectorOfSide(map, ld.FrontSideIdx) == sector || SectorOfSide(map, ld.BackSideIdx) == sector;

        static int SectorOfSide(MapData map, int sideIdx) =>
            sideIdx >= 0 && sideIdx < map.SideDefs.Length ? map.SideDefs[sideIdx].SectorIdx : -1;
    }
}
