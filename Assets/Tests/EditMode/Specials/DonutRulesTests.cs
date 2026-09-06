using System;
using System.Collections.Generic;
using NUnit.Framework;
using Doom.Map;
using Doom.Specials;

namespace Doom.Specials.Tests
{
    /// EV_DoDonut (9) sector selection and EV_DoFloor raiseToTexture (30/96).
    public class DonutRulesTests
    {
        const ushort TwoSided = 0x0004;

        /// Sectors: 0 hole, 1 ring, 2 outer. Lines in map order as given:
        /// (front, back, lowerFront, lowerBack).
        static MapData Build((int front, int back, string lf, string lb)[] links, params (int floor, string flat)[] sectors)
        {
            var verts = new[] { new Vertex(0, 0), new Vertex(64, 0) };
            var sides = new List<SideDef>();
            var lines = new List<LineDef>();
            foreach (var (front, back, lf, lb) in links)
            {
                int f = sides.Count; sides.Add(new SideDef(0, 0, "-", lf, "-", front));
                int b = -1;
                if (back >= 0) { b = sides.Count; sides.Add(new SideDef(0, 0, "-", lb, "-", back)); }
                lines.Add(new LineDef(0, 1, back >= 0 ? TwoSided : (ushort)0, 0, 0, f, b));
            }
            var secs = new Sector[sectors.Length];
            for (int i = 0; i < sectors.Length; i++)
                secs[i] = new Sector((short)sectors[i].floor, 256, sectors[i].flat, "CEIL", 160, 5, 0);
            return new MapData("TEST", verts, lines.ToArray(), sides.ToArray(), secs, Array.Empty<Thing>());
        }

        [Test]
        public void Ring_rises_and_hole_lowers_to_the_outer_floor_taking_its_flat()
        {
            // Hole|ring line first (ring in front, hole behind), then ring|outer
            // (ring in front, outer behind): s3 = outer.
            var map = Build(new[] { (1, 0, "-", "-"), (1, 2, "-", "-") },
                (0, "LAVA1"), (32, "LAVA1"), (64, "FLOOR5_2"));
            Assert.That(DonutRules.TryPlan(map, new StaticSectorHeights(map), 0, out var plan), Is.True);
            Assert.That(plan.Hole, Is.EqualTo(0));
            Assert.That(plan.Ring, Is.EqualTo(1));
            Assert.That(plan.Outer, Is.EqualTo(2));
            Assert.That(plan.TargetFloor, Is.EqualTo(64));
            Assert.That(plan.RingFlat, Is.EqualTo("FLOOR5_2"));
        }

        [Test]
        public void Vanilla_quirk_a_ring_line_drawn_with_the_ring_behind_picks_the_ring_itself()
        {
            // Only `backsector == s1` is tested (the ML_TWOSIDED test is dead
            // code): the ring|outer line here has OUTER in front, so s3 = ring.
            var map = Build(new[] { (1, 0, "-", "-"), (2, 1, "-", "-") },
                (0, "LAVA1"), (32, "LAVA1"), (64, "FLOOR5_2"));
            Assert.That(DonutRules.TryPlan(map, new StaticSectorHeights(map), 0, out var plan), Is.True);
            Assert.That(plan.Outer, Is.EqualTo(1));
            Assert.That(plan.TargetFloor, Is.EqualTo(32));
        }

        [Test]
        public void No_ring_when_the_holes_first_line_is_one_sided()
        {
            var map = Build(new[] { (0, -1, "-", "-"), (1, 0, "-", "-"), (1, 2, "-", "-") },
                (0, "LAVA1"), (32, "LAVA1"), (64, "FLOOR5_2"));
            Assert.That(DonutRules.TryPlan(map, new StaticSectorHeights(map), 0, out _), Is.False);
        }

        [Test]
        public void Lines_back_to_the_hole_are_skipped_when_looking_for_the_outer_sector()
        {
            // Two hole|ring lines, then the outer one.
            var map = Build(new[] { (1, 0, "-", "-"), (1, 0, "-", "-"), (1, 2, "-", "-") },
                (0, "LAVA1"), (32, "LAVA1"), (64, "FLOOR5_2"));
            Assert.That(DonutRules.TryPlan(map, new StaticSectorHeights(map), 0, out var plan), Is.True);
            Assert.That(plan.Outer, Is.EqualTo(2));
        }

        [Test]
        public void Shortest_lower_texture_counts_both_sides_and_the_no_texture_marker()
        {
            // Sector 1's two-sided lines carry lowers 72 / 128 / "-" (texture 0 = 40).
            var map = Build(new[] { (1, 0, "SUPPORT2", "BIGDOOR1"), (1, 2, "-", "BIGDOOR1") },
                (0, "F"), (32, "F"), (64, "F"));
            int Height(string n) => n == "-" ? 40 : n == "SUPPORT2" ? 72 : 128;
            Assert.That(SectorActions.ShortestLowerTexture(map, 1, Height), Is.EqualTo(40),
                "R_TextureNumForName(\"-\") is texture 0, whose height counts");

            int Height2(string n) => n == "-" ? 999 : n == "SUPPORT2" ? 72 : 128;
            Assert.That(SectorActions.ShortestLowerTexture(map, 1, Height2), Is.EqualTo(72));
            Assert.That(SectorActions.ShortestLowerTexture(map, 2, Height2), Is.EqualTo(128),
                "only the sector's own two-sided lines are scanned");
        }

        [Test]
        public void Shortest_lower_texture_is_zero_without_two_sided_lines()
        {
            var map = Build(new[] { (0, -1, "-", "-") }, (0, "F"));
            Assert.That(SectorActions.ShortestLowerTexture(map, 0, n => 64), Is.Zero);
        }
    }
}
