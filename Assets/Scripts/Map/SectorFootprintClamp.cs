using System;

namespace Doom.Map
{
    /// Smallest horizontal shift that keeps an oriented rectangular footprint
    /// inside a sector's boundary lines.
    ///
    /// A lying 3D corpse occupies a slab on the floor (~50 × 47 DOOM units for
    /// a sergeant), while gameplay only knows the thing's centre point. A
    /// billboard hides the difference — it stands on its centre — but a slab
    /// whose centre sits on a sector edge hangs half over the neighbour, and
    /// as soon as that neighbour's floor moves (a lift, a lowering floor) the
    /// overhanging half is cut off by the step or floats in the air (E1M3 lift
    /// 47, 2026-09-02). The thing itself never moves; only the presentation
    /// pivot takes this shift, capped so it can never drift far from the
    /// gameplay origin.
    ///
    /// Boundary lines are those with the sector on exactly one side; the
    /// sector lies on the RIGHT of a front line's v1→v2 direction (DOOM
    /// convention), so the inward normal is (dy, −dx) for the front side and
    /// the opposite for the back side. Only lines the footprint can actually
    /// reach are considered, so the far arm of a concave sector does not push
    /// a corpse that is nowhere near it.
    ///
    /// A sector can be too narrow for the body although the floor simply goes
    /// on next door at the same height (E1M7's 16-unit strip between a ledge's
    /// edge and an inlay, 2027-01-01). Honouring both lines then bounced the
    /// body back and forth and left it hanging off the ledge. So when the
    /// sector alone has no room, only the real edges count: the sector merges
    /// with its level neighbours. The sector alone is still tried first — the
    /// level neighbour of a lowered lift is a shaft wall a moment later.
    public static class SectorFootprintClamp
    {
        public const int MaxIterations = 8;
        const double Epsilon = 1e-6;

        /// <param name="axisXx">Direction of the footprint's local X axis in
        /// map space (unnormalised is fine; the Z axis is its +90° CCW turn).</param>
        /// <param name="halfX">Half extent along local X, DOOM units.</param>
        /// <param name="halfZ">Half extent along local Z, DOOM units.</param>
        /// <param name="maxShift">Cap on the resulting shift length.</param>
        /// <param name="heights">Live heights; the WAD's own when null.</param>
        /// <returns>true when a non-zero shift was produced.</returns>
        public static bool TryClamp(
            MapData map, int sector,
            double centerX, double centerY,
            double axisXx, double axisXy,
            double halfX, double halfZ,
            double maxShift,
            out double shiftX, out double shiftY,
            ISectorHeights heights = null)
        {
            shiftX = 0; shiftY = 0;
            if (map == null || sector < 0 || sector >= map.Sectors.Length) return false;
            if (halfX < 0 || halfZ < 0 || maxShift <= 0) return false;

            double axisLen = Math.Sqrt(axisXx * axisXx + axisXy * axisXy);
            if (axisLen < Epsilon) { axisXx = 1; axisXy = 0; }
            else { axisXx /= axisLen; axisXy /= axisLen; }

            var slab = new Slab(axisXx, axisXy, halfX, halfZ);
            var inside = new bool[map.Sectors.Length];
            inside[sector] = true;
            bool fits = Settle(map, inside, slab, centerX, centerY, out shiftX, out shiftY)
                        && Math.Sqrt(shiftX * shiftX + shiftY * shiftY) <= maxShift + Epsilon;
            if (!fits && AddLevelNeighbours(
                    map, heights ?? new StaticSectorHeights(map), inside,
                    centerX, centerY, slab.Reach + maxShift))
                fits = Settle(map, inside, slab, centerX, centerY, out shiftX, out shiftY);

            double mag = Math.Sqrt(shiftX * shiftX + shiftY * shiftY);
            if (mag > maxShift)
            {
                shiftX *= maxShift / mag;
                shiftY *= maxShift / mag;
                fits = false;
            }
            // No room anywhere: a compromise may help, but never push the body
            // further over an edge than it already lies.
            if (mag <= Epsilon ||
                (!fits && Overhang(map, inside, slab, centerX + shiftX, centerY + shiftY)
                          >= Overhang(map, inside, slab, centerX, centerY)))
            {
                shiftX = 0; shiftY = 0;
                return false;
            }
            return true;
        }

        /// The body's rectangle: local X axis in map space and half extents.
        readonly struct Slab
        {
            readonly double ax, ay, halfX, halfZ;
            public double Reach => halfX + halfZ;

            public Slab(double ax, double ay, double halfX, double halfZ)
            {
                this.ax = ax; this.ay = ay; this.halfX = halfX; this.halfZ = halfZ;
            }

            /// Distance from the centre to the farthest corner along a normal.
            public double Extent(double nx, double ny) =>
                halfX * Math.Abs(ax * nx + ay * ny) + halfZ * Math.Abs(ax * ny - ay * nx);
        }

        /// Push the slab off every boundary line in turn until none is crossed.
        /// False when it still crosses one after the last round.
        static bool Settle(
            MapData map, bool[] inside, Slab slab, double centerX, double centerY,
            out double shiftX, out double shiftY)
        {
            double cx = centerX, cy = centerY;
            bool moved = true;
            for (int iter = 0; iter < MaxIterations && moved; iter++)
            {
                moved = false;
                for (int i = 0; i < map.LineDefs.Length; i++)
                {
                    double over = LineOverhang(
                        map, i, inside, slab, cx, cy, out double nx, out double ny);
                    if (over <= Epsilon) continue;
                    cx += over * nx;
                    cy += over * ny;
                    moved = true;
                }
            }
            shiftX = cx - centerX;
            shiftY = cy - centerY;
            return !moved || Overhang(map, inside, slab, cx, cy) <= Epsilon;
        }

        static double Overhang(MapData map, bool[] inside, Slab slab, double cx, double cy)
        {
            double worst = 0;
            for (int i = 0; i < map.LineDefs.Length; i++)
                worst = Math.Max(worst,
                    LineOverhang(map, i, inside, slab, cx, cy, out _, out _));
            return worst;
        }

        /// How far the slab sticks out over one line; 0 when the line is not a
        /// boundary of the area or is out of reach. (nx, ny) points inward.
        static double LineOverhang(
            MapData map, int lineIdx, bool[] inside, Slab slab, double cx, double cy,
            out double nx, out double ny)
        {
            nx = 0; ny = 0;
            var line = map.LineDefs[lineIdx];
            bool front = IsInside(inside, SectorOf(map.SideDefs, line.FrontSideIdx));
            bool back = IsInside(inside, SectorOf(map.SideDefs, line.BackSideIdx));
            if (front == back) return 0;

            var v1 = map.Vertexes[line.V1];
            var v2 = map.Vertexes[line.V2];
            double dx = v2.X - v1.X, dy = v2.Y - v1.Y;
            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len < Epsilon) return 0;
            // Segment proximity: a line the footprint cannot touch has no say
            // (concave sectors).
            if (DistanceTo(v1, v2, cx, cy) > slab.Reach + Epsilon) return 0;

            nx = front ? dy / len : -dy / len;
            ny = front ? -dx / len : dx / len;
            double over = slab.Extent(nx, ny) - ((cx - v1.X) * nx + (cy - v1.Y) * ny);
            return over > 0 ? over : 0;
        }

        /// Grow the area across nearby lines whose two floors are level and
        /// not shut off by a ceiling. False when nothing was added.
        static bool AddLevelNeighbours(
            MapData map, ISectorHeights heights, bool[] inside,
            double cx, double cy, double range)
        {
            bool any = false, grew = true;
            while (grew)
            {
                grew = false;
                foreach (var line in map.LineDefs)
                {
                    int a = SectorOf(map.SideDefs, line.FrontSideIdx);
                    int b = SectorOf(map.SideDefs, line.BackSideIdx);
                    if (a < 0 || b < 0 || IsInside(inside, a) == IsInside(inside, b)) continue;
                    int floor = heights.FloorHeight(a);
                    if (floor != heights.FloorHeight(b)) continue;
                    if (Math.Min(heights.CeilingHeight(a), heights.CeilingHeight(b)) <= floor)
                        continue;
                    if (DistanceTo(map.Vertexes[line.V1], map.Vertexes[line.V2], cx, cy) > range)
                        continue;
                    inside[a] = inside[b] = true;
                    any = grew = true;
                }
            }
            return any;
        }

        static double DistanceTo(Vertex v1, Vertex v2, double x, double y)
        {
            double dx = v2.X - v1.X, dy = v2.Y - v1.Y;
            double len2 = dx * dx + dy * dy;
            double t = len2 < Epsilon ? 0 : ((x - v1.X) * dx + (y - v1.Y) * dy) / len2;
            if (t < 0) t = 0; else if (t > 1) t = 1;
            double ex = x - v1.X - t * dx, ey = y - v1.Y - t * dy;
            return Math.Sqrt(ex * ex + ey * ey);
        }

        static bool IsInside(bool[] inside, int sector) =>
            sector >= 0 && sector < inside.Length && inside[sector];

        static int SectorOf(SideDef[] sides, int sideIdx) =>
            sideIdx >= 0 && sideIdx < sides.Length ? sides[sideIdx].SectorIdx : -1;
    }
}
