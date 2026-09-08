using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Doom.Graphics;
using Doom.Map;
using Doom.Wad;

namespace Doom.Map.Tests
{
    /// The per-sector line index feeds runtime wall rebuilds; it must give the
    /// same walls as the full-map scan, for every sector of a real map.
    public class SectorLineIndexTests
    {
        static string WadPath =>
            Path.Combine(Application.streamingAssetsPath, "wads", "freedoom1.wad");

        [Test]
        public void Index_lists_exactly_the_lines_touching_each_sector_in_map_order()
        {
            using var wad = WadFile.Open(WadPath);
            var map = MapData.Load(wad, "E1M1");
            var index = SectorLineIndex.Build(map);
            Assert.That(index.SectorCount, Is.EqualTo(map.Sectors.Length));

            int total = 0;
            for (int s = 0; s < map.Sectors.Length; s++)
            {
                var lines = index.LinesOf(s);
                int prev = -1;
                foreach (int i in lines)
                {
                    Assert.That(i, Is.GreaterThan(prev), "map order, no duplicates");
                    prev = i;
                    var ld = map.LineDefs[i];
                    bool front = ld.FrontSideIdx >= 0 && map.SideDefs[ld.FrontSideIdx].SectorIdx == s;
                    bool back = ld.BackSideIdx >= 0 && map.SideDefs[ld.BackSideIdx].SectorIdx == s;
                    Assert.That(front || back, Is.True, $"line {i} listed for sector {s} touches it");
                }
                total += lines.Count;
            }

            // Every side of every line lands in exactly one sector's list.
            int sides = 0;
            foreach (var ld in map.LineDefs)
            {
                int f = ld.FrontSideIdx >= 0 ? map.SideDefs[ld.FrontSideIdx].SectorIdx : -1;
                int b = ld.BackSideIdx >= 0 ? map.SideDefs[ld.BackSideIdx].SectorIdx : -1;
                if (f >= 0) sides++;
                if (b >= 0 && b != f) sides++;
            }
            Assert.That(total, Is.EqualTo(sides));
            Assert.That(index.LinesOf(-1), Is.Empty);
            Assert.That(index.LinesOf(map.Sectors.Length), Is.Empty);
        }

        [Test]
        public void Indexed_wall_build_matches_the_full_scan_for_every_E1M1_sector()
        {
            using var wad = WadFile.Open(WadPath);
            var map = MapData.Load(wad, "E1M1");
            var sizes = TextureSet.Load(wad);
            var index = SectorLineIndex.Build(map);
            var heights = new StaticSectorHeights(map);

            for (int s = 0; s < map.Sectors.Length; s++)
            {
                var full = WallMeshBuilder.BuildForSector(map, s, sizes, 1f / 32f, heights);
                var fast = WallMeshBuilder.BuildForSector(map, s, sizes, 1f / 32f, heights, index.LinesOf(s));
                Assert.That(fast.Count, Is.EqualTo(full.Count), $"sector {s} section count");
                for (int k = 0; k < full.Count; k++)
                {
                    Assert.That(fast[k].Texture, Is.EqualTo(full[k].Texture), $"sector {s} section {k}");
                    Assert.That(fast[k].Masked, Is.EqualTo(full[k].Masked));
                    Assert.That(fast[k].Mesh.Vertices.Length, Is.EqualTo(full[k].Mesh.Vertices.Length));
                    Assert.That(fast[k].Mesh.Triangles.Length, Is.EqualTo(full[k].Mesh.Triangles.Length));
                    for (int v = 0; v < full[k].Mesh.Vertices.Length; v++)
                        Assert.That(fast[k].Mesh.Vertices[v], Is.EqualTo(full[k].Mesh.Vertices[v]));
                }
            }
        }
    }
}
