using System.Collections.Generic;

namespace Doom.Map
{
    /// sector → the linedefs that have it on either side (P_GroupLines'
    /// `sector->lines`, in map order). Built once per map so a runtime wall
    /// rebuild walks a sector's own few lines instead of every linedef on the
    /// map for every sector it touches, every height step.
    public sealed class SectorLineIndex
    {
        readonly int[][] lines;

        SectorLineIndex(int[][] lines) => this.lines = lines;

        public int SectorCount => lines.Length;

        /// Linedef indices touching <paramref name="sector"/>, in map order.
        public IReadOnlyList<int> LinesOf(int sector) =>
            sector >= 0 && sector < lines.Length ? lines[sector] : System.Array.Empty<int>();

        public static SectorLineIndex Build(MapData map)
        {
            var lists = new List<int>[map.Sectors.Length];
            for (int s = 0; s < lists.Length; s++) lists[s] = new List<int>();

            for (int i = 0; i < map.LineDefs.Length; i++)
            {
                var ld = map.LineDefs[i];
                int front = SectorOf(map, ld.FrontSideIdx);
                int back = SectorOf(map, ld.BackSideIdx);
                if (front >= 0 && front < lists.Length) lists[front].Add(i);
                if (back >= 0 && back < lists.Length && back != front) lists[back].Add(i);
            }

            var result = new int[lists.Length][];
            for (int s = 0; s < lists.Length; s++) result[s] = lists[s].ToArray();
            return new SectorLineIndex(result);
        }

        static int SectorOf(MapData map, int sideIdx) =>
            sideIdx >= 0 && sideIdx < map.SideDefs.Length ? map.SideDefs[sideIdx].SectorIdx : -1;
    }
}
