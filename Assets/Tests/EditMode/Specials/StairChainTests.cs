using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Doom.Map;
using Doom.Specials;
using Doom.Wad;

namespace Doom.Specials.Tests
{
    /// EV_BuildStairs: the chain follows two-sided lines whose FRONT is the
    /// current sector (line order), matching the floor flat; a step that is
    /// already moving still counts its height but gets no thinker.
    public class StairChainTests
    {
        const ushort TwoSided = 0x0004;

        /// Sectors 0..n-1 all on "STEP" (unless overridden); each entry in
        /// <paramref name="links"/> is a two-sided line (front sector, back sector).
        static MapData Chain(int sectors, (int front, int back)[] links, string[] flats = null)
        {
            var verts = new[] { new Vertex(0, 0), new Vertex(64, 0) };
            var sides = new List<SideDef>();
            var lines = new List<LineDef>();
            foreach (var (front, back) in links)
            {
                int f = sides.Count; sides.Add(new SideDef(0, 0, "-", "-", "-", front));
                int b = sides.Count; sides.Add(new SideDef(0, 0, "-", "-", "-", back));
                lines.Add(new LineDef(0, 1, TwoSided, 0, 0, f, b));
            }
            var secs = new Sector[sectors];
            for (int i = 0; i < sectors; i++)
                secs[i] = new Sector(0, 128, flats != null ? flats[i] : "STEP", "CEIL", 160, 0, 0);
            return new MapData("TEST", verts, lines.ToArray(), sides.ToArray(), secs, Array.Empty<Thing>());
        }

        [Test]
        public void Chain_follows_lines_whose_front_is_the_current_sector()
        {
            // 0 → 1 (front 0), 1 → 2 (front 1): all three climb 8, 16, 24.
            var map = Chain(3, new[] { (0, 1), (1, 2) });
            var chain = SectorActions.BuildStairChain(map, new StaticSectorHeights(map), 0, 8);
            Assert.That(chain, Is.EqualTo(new List<(int, int)> { (0, 8), (1, 16), (2, 24) }));
        }

        [Test]
        public void A_line_whose_back_is_the_current_sector_does_not_continue_the_chain()
        {
            // The 1|2 line is drawn with sector 2 in FRONT: from 1 it does not
            // lead on (vanilla `tsec = frontsector; if (secnum != newsecnum) continue`).
            var map = Chain(3, new[] { (0, 1), (2, 1) });
            var chain = SectorActions.BuildStairChain(map, new StaticSectorHeights(map), 0, 8);
            Assert.That(chain, Is.EqualTo(new List<(int, int)> { (0, 8), (1, 16) }));
        }

        [Test]
        public void Different_flat_ends_the_chain_and_lines_are_scanned_in_map_order()
        {
            // From 0, the first line leads to a FLAT5 sector (skipped), the
            // second to a STEP sector (taken); from 2 nothing continues.
            var map = Chain(3, new[] { (0, 1), (0, 2) }, new[] { "STEP", "FLAT5", "STEP" });
            var chain = SectorActions.BuildStairChain(map, new StaticSectorHeights(map), 0, 8);
            Assert.That(chain, Is.EqualTo(new List<(int, int)> { (0, 8), (2, 16) }));
        }

        [Test]
        public void A_moving_step_counts_its_height_but_gets_no_mover()
        {
            // 0 → 1 (already moving) and 0 → 2: vanilla adds stairsize for 1
            // before skipping it, so 2 lands on the THIRD step.
            var map = Chain(3, new[] { (0, 1), (0, 2) });
            var chain = SectorActions.BuildStairChain(
                map, new StaticSectorHeights(map), 0, 8, isActive: s => s == 1);
            Assert.That(chain, Is.EqualTo(new List<(int, int)> { (0, 8), (2, 24) }));
        }

        [Test]
        public void Turbo_stairs_climb_sixteen_and_a_loop_terminates()
        {
            // 0 → 1 → 0 would loop; a sector already started is skipped.
            var map = Chain(2, new[] { (0, 1), (1, 0) });
            var chain = SectorActions.BuildStairChain(map, new StaticSectorHeights(map), 0, 16);
            Assert.That(chain, Is.EqualTo(new List<(int, int)> { (0, 16), (1, 32) }));
        }

        [Test]
        public void One_sided_lines_and_flag_less_lines_are_ignored()
        {
            var verts = new[] { new Vertex(0, 0), new Vertex(64, 0) };
            var sides = new[]
            {
                new SideDef(0, 0, "-", "-", "-", 0), new SideDef(0, 0, "-", "-", "-", 1),
            };
            // Two sides exist but ML_TWOSIDED is not set: vanilla never looks past the flag.
            var lines = new[] { new LineDef(0, 1, 0, 0, 0, 0, 1) };
            var secs = new[]
            {
                new Sector(0, 128, "STEP", "CEIL", 160, 0, 0),
                new Sector(0, 128, "STEP", "CEIL", 160, 0, 0),
            };
            var map = new MapData("TEST", verts, lines, sides, secs, Array.Empty<Thing>());
            var chain = SectorActions.BuildStairChain(map, new StaticSectorHeights(map), 0, 8);
            Assert.That(chain, Is.EqualTo(new List<(int, int)> { (0, 8) }));
        }

        [Test]
        public void Freedoom_E1M3_stair_climbs_five_steps_from_96()
        {
            string wadPath = Path.Combine(Application.streamingAssetsPath, "wads", "freedoom1.wad");
            using var wad = WadFile.Open(wadPath);
            var map = MapData.Load(wad, "E1M3");
            Assert.That(map.LineDefs[614].Special, Is.EqualTo(7));
            Assert.That(map.LineDefs[614].Tag, Is.EqualTo(18));
            Assert.That(map.Sectors[208].Tag, Is.EqualTo(18));
            var chain = SectorActions.BuildStairChain(map, new StaticSectorHeights(map), 208, 8);
            Assert.That(chain, Is.EqualTo(new List<(int, int)>
            {
                (208, 104), (207, 112), (206, 120), (205, 128), (204, 136),
            }));
        }
    }
}
