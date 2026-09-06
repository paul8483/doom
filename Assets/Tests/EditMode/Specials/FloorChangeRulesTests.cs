using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Doom.Map;
using Doom.Specials;
using Doom.Wad;

namespace Doom.Specials.Tests
{
    /// p_plats.c / p_floor.c "…and change" specials: which flat / special the
    /// target sector receives, and whether at activation or when the move ends.
    public class FloorChangeRulesTests
    {
        /// Two 64-unit squares side by side sharing the line x=64. Sector 0
        /// (west) is the activating line's front sector; sector 1 (east) is
        /// tagged 7 and starts as a nukage pit.
        static MapData TwoSectors(
            int type, ushort frontSpecial = 0, string frontFlat = "FLOOR5_2",
            int eastFloor = -32, int westFloor = 0, string eastFlat = "NUKAGE1", ushort eastSpecial = 5)
        {
            var verts = new[]
            {
                new Vertex(0, 0), new Vertex(64, 0), new Vertex(128, 0),
                new Vertex(128, 64), new Vertex(64, 64), new Vertex(0, 64),
            };
            // Sides 0..3 belong to sector 0, 4..7 to sector 1; the shared line is
            // two-sided with front side 3 (sector 0) and back side 7 (sector 1).
            var sides = new[]
            {
                new SideDef(0, 0, "-", "-", "W", 0), new SideDef(0, 0, "-", "-", "W", 0),
                new SideDef(0, 0, "-", "-", "W", 0), new SideDef(0, 0, "-", "-", "-", 0),
                new SideDef(0, 0, "-", "-", "W", 1), new SideDef(0, 0, "-", "-", "W", 1),
                new SideDef(0, 0, "-", "-", "W", 1), new SideDef(0, 0, "-", "-", "-", 1),
            };
            var lines = new[]
            {
                // Line 0 carries the special, tag 7, one-sided on sector 0's south wall.
                new LineDef(0, 1, 0, (ushort)type, 7, 0, -1),
                new LineDef(5, 0, 0, 0, 0, 1, -1),
                new LineDef(4, 5, 0, 0, 0, 2, -1),
                new LineDef(1, 4, 4, 0, 0, 3, 7), // shared, two-sided
                new LineDef(1, 2, 0, 0, 0, 4, -1),
                new LineDef(2, 3, 0, 0, 0, 5, -1),
                new LineDef(3, 4, 0, 0, 0, 6, -1),
            };
            var sectors = new[]
            {
                new Sector((short)westFloor, 128, frontFlat, "CEIL", 160, frontSpecial, 0),
                new Sector((short)eastFloor, 128, eastFlat, "CEIL", 160, eastSpecial, 7),
            };
            return new MapData("TEST", verts, lines, sides, sectors, Array.Empty<Thing>());
        }

        [TestCase(14)] [TestCase(15)] [TestCase(66)] [TestCase(67)]
        [TestCase(20)] [TestCase(22)] [TestCase(47)] [TestCase(68)] [TestCase(95)]
        [TestCase(59)] [TestCase(93)] [TestCase(37)] [TestCase(84)]
        public void Change_types_are_recognized(int type)
        {
            Assert.That(FloorChangeRules.IsChangeType(type), Is.True);
        }

        [TestCase(58)] [TestCase(92)] [TestCase(18)] [TestCase(62)] [TestCase(1)] [TestCase(0)]
        public void Plain_floor_and_lift_types_do_not_change(int type)
        {
            Assert.That(FloorChangeRules.IsChangeType(type), Is.False);
            var map = TwoSectors(type);
            Assert.That(FloorChangeRules.Resolve(map, null, 0, 1, 0).IsNone, Is.True);
        }

        [TestCase(14)] [TestCase(15)] [TestCase(66)] [TestCase(67)]
        public void RaiseAndChange_takes_front_flat_and_keeps_own_special(int type)
        {
            var map = TwoSectors(type, frontSpecial: 9);
            var c = FloorChangeRules.Resolve(map, null, 0, 1, destFloor: 0);
            Assert.That(c.Timing, Is.EqualTo(FloorChangeTiming.AtStart));
            Assert.That(c.FloorFlat, Is.EqualTo("FLOOR5_2"));
            Assert.That(c.Special, Is.EqualTo(5), "raiseAndChange leaves sec->special alone");
        }

        [TestCase(20)] [TestCase(22)] [TestCase(47)] [TestCase(68)] [TestCase(95)]
        public void RaiseToNearestAndChange_takes_front_flat_and_clears_special(int type)
        {
            var map = TwoSectors(type, frontSpecial: 9);
            var c = FloorChangeRules.Resolve(map, null, 0, 1, destFloor: 0);
            Assert.That(c.Timing, Is.EqualTo(FloorChangeTiming.AtStart));
            Assert.That(c.FloorFlat, Is.EqualTo("FLOOR5_2"));
            Assert.That(c.Special, Is.Zero, "NO MORE DAMAGE, IF APPLICABLE");
        }

        [TestCase(59)] [TestCase(93)]
        public void RaiseFloor24AndChange_takes_front_flat_and_front_special(int type)
        {
            var map = TwoSectors(type, frontSpecial: 7);
            var c = FloorChangeRules.Resolve(map, null, 0, 1, destFloor: -8);
            Assert.That(c.Timing, Is.EqualTo(FloorChangeTiming.AtStart));
            Assert.That(c.FloorFlat, Is.EqualTo("FLOOR5_2"));
            Assert.That(c.Special, Is.EqualTo(7));
        }

        [TestCase(37)] [TestCase(84)]
        public void LowerAndChange_takes_the_neighbour_at_the_destination_when_the_move_ends(int type)
        {
            // Pit above its neighbour: lowering to the west floor (0) picks the
            // west sector's flat and special.
            var map = TwoSectors(type, frontSpecial: 3, eastFloor: 32);
            var c = FloorChangeRules.Resolve(map, null, 0, 1, destFloor: 0);
            Assert.That(c.Timing, Is.EqualTo(FloorChangeTiming.AtEnd));
            Assert.That(c.FloorFlat, Is.EqualTo("FLOOR5_2"));
            Assert.That(c.Special, Is.EqualTo(3));
        }

        [Test]
        public void LowerAndChange_keeps_own_flat_when_no_neighbour_sits_at_the_destination()
        {
            var map = TwoSectors(37, eastFloor: 32);
            var c = FloorChangeRules.Resolve(map, null, 0, 1, destFloor: -64);
            Assert.That(c.Timing, Is.EqualTo(FloorChangeTiming.AtEnd));
            Assert.That(c.FloorFlat, Is.EqualTo("NUKAGE1"));
            Assert.That(c.Special, Is.EqualTo(5));
        }

        [Test]
        public void LowerAndChange_compares_live_heights_not_wad_heights()
        {
            var map = TwoSectors(37, eastFloor: 32);
            var live = new LiveHeights(map);
            live.Floors[0] = -64; // the west floor has moved since the map was built
            var c = FloorChangeRules.Resolve(map, live, 0, 1, destFloor: -64);
            Assert.That(c.FloorFlat, Is.EqualTo("FLOOR5_2"));
        }

        [Test]
        public void Invalid_line_or_sector_resolves_to_none()
        {
            var map = TwoSectors(20);
            Assert.That(FloorChangeRules.Resolve(map, null, -1, 1, 0).IsNone, Is.True);
            Assert.That(FloorChangeRules.Resolve(map, null, 0, 9, 0).IsNone, Is.True);
            Assert.That(FloorChangeRules.Resolve(null, null, 0, 1, 0).IsNone, Is.True);
        }

        [Test]
        public void Freedoom_E1_pits_become_the_switch_sectors_floor_and_stop_hurting()
        {
            string wadPath = Path.Combine(Application.streamingAssetsPath, "wads", "freedoom1.wad");
            using var wad = WadFile.Open(wadPath);

            // E1M3 line 933 (S1 20, tag 16): nukage pit 146 → FLOOR5_2, no damage.
            var e1m3 = MapData.Load(wad, "E1M3");
            Assert.That(e1m3.LineDefs[933].Special, Is.EqualTo(20));
            Assert.That(e1m3.Sectors[146].FloorFlat, Is.EqualTo("NUKAGE1"));
            Assert.That(e1m3.Sectors[146].Special, Is.EqualTo(5));
            var c = FloorChangeRules.Resolve(e1m3, null, 933, 146, destFloor: -96);
            Assert.That(c.Timing, Is.EqualTo(FloorChangeTiming.AtStart));
            Assert.That(c.FloorFlat, Is.EqualTo("FLOOR5_2"));
            Assert.That(c.Special, Is.Zero);

            // E1M6 lines 295 (W1 22) and 1530 (S1 20), tag 1: pit 142 → FLAT5_4.
            var e1m6 = MapData.Load(wad, "E1M6");
            foreach (int line in new[] { 295, 1530 })
            {
                var d = FloorChangeRules.Resolve(e1m6, null, line, 142, destFloor: 0);
                Assert.That(d.FloorFlat, Is.EqualTo("FLAT5_4"), $"line {line}");
                Assert.That(d.Special, Is.Zero, $"line {line}");
            }
        }

        sealed class LiveHeights : ISectorHeights
        {
            public readonly int[] Floors, Ceilings;
            public LiveHeights(MapData map)
            {
                Floors = new int[map.Sectors.Length];
                Ceilings = new int[map.Sectors.Length];
                for (int i = 0; i < map.Sectors.Length; i++)
                {
                    Floors[i] = map.Sectors[i].FloorHeight;
                    Ceilings[i] = map.Sectors[i].CeilingHeight;
                }
            }
            public int FloorHeight(int s) => Floors[s];
            public int CeilingHeight(int s) => Ceilings[s];
        }
    }
}
