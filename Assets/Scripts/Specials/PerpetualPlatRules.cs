using Doom.Map;

namespace Doom.Specials
{
    /// EV_DoPlat perpetualRaise (53 W1 / 87 WR) and EV_StopPlat (54 W1 /
    /// 89 WR): a plat that bobs between the lowest and highest surrounding
    /// floors forever, pausing PLATWAIT at each end, until a stop line puts it
    /// in stasis; a later perpetual line with the same tag wakes it
    /// (P_ActivateInStasis) instead of starting a second thinker.
    public static class PerpetualPlatRules
    {
        public static bool IsPerpetual(int type) => type == 53 || type == 87;
        public static bool IsStop(int type) => type == 54 || type == 89;

        /// EV_DoPlat perpetualRaise bounds: `low = P_FindLowestFloorSurrounding`
        /// (never above the sector's own floor), `high =
        /// P_FindHighestFloorSurrounding` (never below it). A sector with no
        /// neighbour at all just stays put (low == high == own floor).
        public static void Bounds(
            MapData map, ISectorHeights heights, int sector, out int low, out int high)
        {
            int own = heights.FloorHeight(sector);
            low = own;
            high = own;
            foreach (int n in Neighbors.OfSector(map, sector))
            {
                int f = heights.FloorHeight(n);
                if (f < low) low = f;
                if (f > high) high = f;
            }
        }
    }
}
