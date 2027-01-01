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
        [TestCase("CELLA0")] // Tools/make_cell_model.py
        [TestCase("CLIPA0")] // Tools/make_ammo_model.py
        [TestCase("AMMOA0")]
        [TestCase("SHELA0")] // Tools/make_shell_rocket_model.py
        [TestCase("ROCKA0")]
        [TestCase("BPAKA0")] // Tools/make_backpack_model.py
        [TestCase("SUITA0")] // Tools/make_suit_model.py
        [TestCase("PMAPA0")] // Tools/make_map_model.py
        [TestCase("PSTRA0")] // Tools/make_berserk_model.py
        [TestCase("PINSA0")] // Tools/make_blursphere_model.py
        [TestCase("ARM2A0")] // Tools/make_megaarmor_model.py
        [TestCase("SARGA1")] // Tools/make_demon_model.py, all live frames
        [TestCase("SARGB1")]
        [TestCase("SARGC1")]
        [TestCase("SARGD1")]
        [TestCase("SARGE1")]
        [TestCase("SARGF1")]
        [TestCase("SARGG1")]
        [TestCase("SARGH1")]
        [TestCase("TROOA1")] // Tools/make_imp_model.py, all live frames
        [TestCase("TROOB1")]
        [TestCase("TROOC1")]
        [TestCase("TROOD1")]
        [TestCase("TROOE1")]
        [TestCase("TROOF1")]
        [TestCase("TROOG1")]
        [TestCase("TROOH1")]
        [TestCase("BOSSA1")] // Tools/make_baron_model.py, all live frames
        [TestCase("BOSSB1")]
        [TestCase("BOSSC1")]
        [TestCase("BOSSD1")]
        [TestCase("BOSSE1")]
        [TestCase("BOSSF1")]
        [TestCase("BOSSG1")]
        [TestCase("BOSSH1")]
        [TestCase("SPOSL0")] // Tools/make_sergeant_corpse.py
        public void Rebuilt_model_is_one_closed_solid(string lump)
        {
            // The TRELLIS mesh was nested shells with torn seams; a rebuild
            // that leaks brings back holes in the straps.
            var edges = new System.Collections.Generic.Dictionary<(int, int), int>();
            var weld = new System.Collections.Generic.Dictionary<string, int>();
            var ids = new System.Collections.Generic.List<int>();
            string pickups = Path.Combine(AssetDir, "..");
            string dir = lump.StartsWith("SARG") || lump.StartsWith("TROO")
                    || lump.StartsWith("BOSS") || lump.StartsWith("SPOS")
                ? Path.Combine(pickups, "..", "ExperimentalMonsters", lump.Substring(0, 4))
                : Path.Combine(pickups, lump);
            foreach (string line in File.ReadLines(Path.Combine(dir, lump + ".obj")))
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

        /// The corpse came back with bent knees and hung its boots in the air
        /// (2027-01-01): every stretch of the body must reach the floor.
        [Test]
        public void Sergeant_corpse_lies_on_the_floor_from_head_to_boots()
        {
            string obj = Path.Combine(AssetDir, "..", "..", "ExperimentalMonsters",
                "SPOS", "SPOSL0.obj");
            var low = new float[10];
            for (int i = 0; i < low.Length; i++) low[i] = float.MaxValue;
            float floor = float.MaxValue;
            foreach (string line in File.ReadLines(obj))
            {
                if (!line.StartsWith("v ")) continue;
                string[] t = line.Split(' ');
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                float y = float.Parse(t[2], inv), z = float.Parse(t[3], inv);
                int band = Mathf.Clamp((int)((z + 0.47f) / 0.094f), 0, low.Length - 1);
                low[band] = Mathf.Min(low[band], y);
                floor = Mathf.Min(floor, y);
            }
            for (int i = 0; i < low.Length; i++)
                Assert.That(low[i] - floor, Is.LessThan(0.04f), "band " + i);
        }

        /// The sergeant's and baron's death frames were once imported bilinear
        /// and compressed, which smeared the corpse up close (2027-01-01).
        [Test]
        public void Monster_textures_keep_hard_texels()
        {
            string root = Path.Combine(AssetDir, "..", "..", "ExperimentalMonsters");
            string[] metas = Directory.GetFiles(
                root, "*_albedo.png.meta", SearchOption.AllDirectories);
            Assert.That(metas.Length, Is.GreaterThan(60));
            foreach (string meta in metas)
            {
                string text = File.ReadAllText(meta);
                StringAssert.Contains("filterMode: 0", text, meta);
                StringAssert.DoesNotContain("textureCompression: 1", text, meta);
            }
        }

        [Test]
        public void Spectre_ripples_its_body_not_its_atlas()
        {
            // A UV shift walks off the atlas islands into dark padding: the
            // spectre was covered in black cracks (2026-12-29).
            string shader = File.ReadAllText(Path.Combine(
                AssetDir, "..", "..", "ExperimentalMonsters",
                "DoomExperimentalSpectre.shader"));
            Assert.That(shader, Does.Contain("_MainTex, sampler_MainTex, input.uv)"));
            // Definition plus one use per pass: ZTest Equal needs both alike.
            Assert.That(shader.Split(new[] { "Ripple(" },
                System.StringSplitOptions.None).Length - 1, Is.EqualTo(4));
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
