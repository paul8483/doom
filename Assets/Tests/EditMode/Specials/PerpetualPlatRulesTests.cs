using System.IO;
using NUnit.Framework;
using UnityEngine;
using Doom.Map;
using Doom.Specials;
using Doom.Wad;

namespace Doom.Specials.Tests
{
    /// EV_DoPlat perpetualRaise bounds and the 53/87 ↔ 54/89 type split.
    public class PerpetualPlatRulesTests
    {
        [Test]
        public void Types_split_into_perpetual_and_stop()
        {
            Assert.That(PerpetualPlatRules.IsPerpetual(53), Is.True);
            Assert.That(PerpetualPlatRules.IsPerpetual(87), Is.True);
            Assert.That(PerpetualPlatRules.IsStop(54), Is.True);
            Assert.That(PerpetualPlatRules.IsStop(89), Is.True);
            foreach (int t in new[] { 62, 21, 88, 10, 120, 14, 20, 0 })
            {
                Assert.That(PerpetualPlatRules.IsPerpetual(t), Is.False, t.ToString());
                Assert.That(PerpetualPlatRules.IsStop(t), Is.False, t.ToString());
            }
        }

        [Test]
        public void Bounds_span_the_lowest_and_highest_surrounding_floors()
        {
            // Sector 0 at 64 next to sector 1 at 0: low is the neighbour, high is
            // its own floor (P_FindHighestFloorSurrounding below own → own).
            var map = SpecialsTestMaps.TwoAdjacentSectors(floor0: 64, ceil0: 256, floor1: 0, ceil1: 256);
            PerpetualPlatRules.Bounds(map, new StaticSectorHeights(map), 0, out int low, out int high);
            Assert.That(low, Is.EqualTo(0));
            Assert.That(high, Is.EqualTo(64));

            // Seen from the low sector the neighbour is the high end.
            PerpetualPlatRules.Bounds(map, new StaticSectorHeights(map), 1, out low, out high);
            Assert.That(low, Is.EqualTo(0));
            Assert.That(high, Is.EqualTo(64));
        }

        [Test]
        public void Bounds_follow_live_heights()
        {
            var map = SpecialsTestMaps.TwoAdjacentSectors(floor0: 64, ceil0: 256, floor1: 0, ceil1: 256);
            var live = new LiveHeights(map);
            live.Floors[1] = -96; // the neighbour has lowered since the build
            PerpetualPlatRules.Bounds(map, live, 0, out int low, out int high);
            Assert.That(low, Is.EqualTo(-96));
            Assert.That(high, Is.EqualTo(64));
        }

        [Test]
        public void Freedoom_E1M7_perpetual_plat_bobs_between_136_and_216()
        {
            string wadPath = Path.Combine(Application.streamingAssetsPath, "wads", "freedoom1.wad");
            using var wad = WadFile.Open(wadPath);
            var map = MapData.Load(wad, "E1M7");
            Assert.That(map.LineDefs[1225].Special, Is.EqualTo(53));
            Assert.That(map.LineDefs[1225].Tag, Is.EqualTo(42));
            Assert.That(map.Sectors[563].Tag, Is.EqualTo(42));
            PerpetualPlatRules.Bounds(map, new StaticSectorHeights(map), 563, out int low, out int high);
            Assert.That(low, Is.EqualTo(136));
            Assert.That(high, Is.EqualTo(216));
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
