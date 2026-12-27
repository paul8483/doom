using System.IO;
using NUnit.Framework;
using UnityEngine;
using Doom.Graphics;
using Doom.Things;
using Doom.Wad;

namespace Doom.Map.Tests
{
    /// The blue key (5 `BKEY`): a TRELLIS.2 shape rebuilt and shaded by
    /// Tools/make_key_model.py. Pin OBJ -> MTL -> albedo, the lamp mask and
    /// the WAD facts the runtime leans on.
    public class KeyAssetTests
    {
        const string Lump = "BKEYA0";

        static string AssetDir => Path.Combine(
            Application.dataPath, "Resources", "ExperimentalPickups", Lump);

        [Test]
        public void Blue_key_resolves_material_albedo_and_emission_mask()
        {
            string mtlRef = FirstToken(Path.Combine(AssetDir, Lump + ".obj"), "mtllib ");
            Assert.That(mtlRef, Is.EqualTo(Lump + ".mtl"),
                "a dangling mtllib imports the key with Unity's default " +
                "material, which renders pure white and trips nothing else");

            string mapRef = FirstToken(Path.Combine(AssetDir, mtlRef), "map_Kd ");
            Assert.That(mapRef, Is.EqualTo(Lump + "_albedo.png"));
            Assert.That(File.Exists(Path.Combine(AssetDir, mapRef)), Is.True);

            var mask = Resources.Load<Texture2D>(
                "ExperimentalPickups/" + Lump + "/" + Lump + "_emission");
            Assert.That(mask, Is.Not.Null, "lamp emission mask does not load");

            // Only the small corner lamp may glow, never the body.
            var png = new Texture2D(2, 2);
            png.LoadImage(File.ReadAllBytes(
                Path.Combine(AssetDir, Lump + "_emission.png")));
            int lit = 0;
            var pixels = png.GetPixels32();
            foreach (var p in pixels)
                if (p.r > 127) lit++;
            Object.DestroyImmediate(png);
            Assert.That(lit / (float)pixels.Length, Is.InRange(0.002f, 0.02f));
        }

        [Test]
        public void Blue_key_loads_through_Resources()
        {
            Assert.That(
                Resources.Load<GameObject>(
                    "ExperimentalPickups/" + Lump + "/" + Lump),
                Is.Not.Null, Lump + " does not load as a prefab");
        }

        [Test]
        public void Visual_height_and_lamp_blink_match_the_WAD()
        {
            string path = Path.Combine(
                Application.streamingAssetsPath, "wads", "freedoom1.wad");
            if (!File.Exists(path)) Assert.Ignore("freedoom1.wad missing");
            using var wad = WadFile.Open(path);

            Assert.That(ThingTable.TryGet(5, out var def), Is.True);
            Assert.That(def.Sprite, Is.EqualTo("BKEY"));
            Assert.That(Patch.ReadHeader(wad.ReadLump(Lump)).Height, Is.EqualTo(21),
                "update the SpriteHeightPx case for 5 in ExperimentalPickupModel");

            // The lamp follows S_BKEY / S_BKEY2: without the entry it would
            // silently stay parked bright.
            Assert.That(PickupAnimationTable.TryGet(5, out var anim), Is.True);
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
