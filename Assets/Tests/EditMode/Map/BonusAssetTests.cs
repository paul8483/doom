using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Doom.Map.Tests
{
    /// The health bonus (2014) routes the BON1A0 TRELLIS.2 flask, rebuilt as one
    /// solid and painted by zones (2026-12-28, Tools/make_flask_model.py: the
    /// baked glass was ragged paint), with a steady glass-only glow via the
    /// emission mask. Pin the asset chain
    /// OBJ -> MTL -> albedo (the white-POSS-corpse trap) and the mask.
    public class BonusAssetTests
    {
        static string AssetDir => Path.Combine(
            Application.dataPath, "Resources", "ExperimentalPickups", "BON1A0");

        [Test]
        public void Bonus_resolves_its_material_albedo_and_emission()
        {
            string mtlRef = FirstToken(Path.Combine(AssetDir, "BON1A0.obj"), "mtllib ");
            Assert.That(mtlRef, Is.EqualTo("BON1A0.mtl"),
                "a dangling mtllib imports the flask with Unity's default " +
                "material, which renders pure white and trips nothing else");

            string mapRef = FirstToken(Path.Combine(AssetDir, mtlRef), "map_Kd ");
            Assert.That(mapRef, Is.EqualTo("BON1A0_albedo.png"));
            Assert.That(File.Exists(Path.Combine(AssetDir, mapRef)), Is.True);

            Assert.That(File.Exists(Path.Combine(AssetDir, "BON1A0_emission.png")),
                Is.True, "the steady glass glow samples this mask");
        }

        [Test]
        public void Bonus_mesh_and_mask_load_through_Resources()
        {
            Assert.That(
                Resources.Load<GameObject>("ExperimentalPickups/BON1A0/BON1A0"),
                Is.Not.Null, "BON1A0 does not load as a prefab");
            Assert.That(
                Resources.Load<Texture2D>("ExperimentalPickups/BON1A0/BON1A0_emission"),
                Is.Not.Null, "emission mask missing from Resources");
        }

        [TestCase("BON1A0")]
        [TestCase("SOULA0")] // Tools/make_soul_model.py, same method
        [TestCase("COLUA0")] // Tools/make_lamp_model.py
        public void Rebuilt_model_is_one_closed_solid(string lump)
        {
            // The TRELLIS mesh was nested shells with torn seams; a rebuild
            // that leaks brings back holes in the straps.
            var edges = new System.Collections.Generic.Dictionary<(int, int), int>();
            var weld = new System.Collections.Generic.Dictionary<string, int>();
            var ids = new System.Collections.Generic.List<int>();
            foreach (string line in File.ReadLines(
                         Path.Combine(AssetDir, "..", lump, lump + ".obj")))
            {
                if (line.StartsWith("v "))
                {
                    if (!weld.TryGetValue(line, out int id))
                        weld[line] = id = weld.Count;
                    ids.Add(id);
                }
                else if (line.StartsWith("f "))
                {
                    string[] t = line.Split(' ');
                    for (int k = 0; k < 3; k++)
                    {
                        int a = ids[int.Parse(t[1 + k].Split('/')[0]) - 1];
                        int b = ids[int.Parse(t[1 + (k + 1) % 3].Split('/')[0]) - 1];
                        var key = a < b ? (a, b) : (b, a);
                        edges.TryGetValue(key, out int n);
                        edges[key] = n + 1;
                    }
                }
            }
            int open = 0;
            foreach (int n in edges.Values)
                if (n == 1) open++;
            Assert.That(edges.Count, Is.GreaterThan(1000));
            Assert.That(open, Is.Zero, lump + " has open edges");
        }

        static string FirstToken(string file, string prefix)
        {
            Assert.That(File.Exists(file), Is.True, $"{file} missing");
            foreach (string line in File.ReadLines(file))
                if (line.StartsWith(prefix))
                    return line.Substring(prefix.Length).Trim();
            return null;
        }
    }
}
