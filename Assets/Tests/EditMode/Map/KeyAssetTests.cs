using System.IO;
using NUnit.Framework;
using UnityEngine;
using Doom.Graphics;
using Doom.Things;
using Doom.Wad;

namespace Doom.Map.Tests
{
    /// The keycards (5 BKEY, 13 RKEY, 6 YKEY): TRELLIS.2 shapes rebuilt and shaded by
    /// Tools/make_key_model.py. Pin OBJ -> MTL -> albedo, the lamp mask and
    /// the WAD facts the runtime leans on.
    public class KeyAssetTests
    {
        static string AssetDir(string lump) => Path.Combine(
            Application.dataPath, "Resources", "ExperimentalPickups", lump);

        [TestCase("BKEYA0")]
        [TestCase("RKEYA0")]
        [TestCase("YKEYA0")]
        public void Key_resolves_material_albedo_and_emission_mask(string lump)
        {
            string mtlRef = FirstToken(Path.Combine(AssetDir(lump), lump + ".obj"), "mtllib ");
            Assert.That(mtlRef, Is.EqualTo(lump + ".mtl"),
                "a dangling mtllib imports the key with Unity's default " +
                "material, which renders pure white and trips nothing else");

            string mapRef = FirstToken(Path.Combine(AssetDir(lump), mtlRef), "map_Kd ");
            Assert.That(mapRef, Is.EqualTo(lump + "_albedo.png"));
            Assert.That(File.Exists(Path.Combine(AssetDir(lump), mapRef)), Is.True);

            var mask = Resources.Load<Texture2D>(
                "ExperimentalPickups/" + lump + "/" + lump + "_emission");
            Assert.That(mask, Is.Not.Null, "lamp emission mask does not load");

            // Only the small corner lamp may glow, never the body.
            var png = new Texture2D(2, 2);
            png.LoadImage(File.ReadAllBytes(
                Path.Combine(AssetDir(lump), lump + "_emission.png")));
            int lit = 0;
            var pixels = png.GetPixels32();
            foreach (var p in pixels)
                if (p.r > 127) lit++;
            Object.DestroyImmediate(png);
            Assert.That(lit / (float)pixels.Length, Is.InRange(0.001f, 0.02f));
        }

        [TestCase("BKEYA0")]
        [TestCase("RKEYA0")]
        [TestCase("YKEYA0")]
        public void Key_loads_through_Resources(string lump)
        {
            Assert.That(
                Resources.Load<GameObject>(
                    "ExperimentalPickups/" + lump + "/" + lump),
                Is.Not.Null, lump + " does not load as a prefab");
        }

        [TestCase(5, "BKEYA0")]
        [TestCase(13, "RKEYA0")]
        [TestCase(6, "YKEYA0")]
        public void Visual_height_and_lamp_blink_match_the_WAD(int thing, string lump)
        {
            string path = Path.Combine(
                Application.streamingAssetsPath, "wads", "freedoom1.wad");
            if (!File.Exists(path)) Assert.Ignore("freedoom1.wad missing");
            using var wad = WadFile.Open(path);

            Assert.That(ThingTable.TryGet(thing, out var def), Is.True);
            Assert.That(def.Sprite, Is.EqualTo(lump.Substring(0, 4)));
            Assert.That(Patch.ReadHeader(wad.ReadLump(lump)).Height, Is.EqualTo(21),
                "update the SpriteHeightPx cases for the keys in ExperimentalPickupModel");

            // The lamp follows S_BKEY / S_BKEY2 and kin: without the entry it would
            // silently stay parked bright.
            Assert.That(PickupAnimationTable.TryGet(thing, out var anim), Is.True);
            Assert.That(anim.Frames, Is.EqualTo(new[] { 0, 1 }));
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
