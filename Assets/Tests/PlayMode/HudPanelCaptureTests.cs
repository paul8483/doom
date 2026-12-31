using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Doom.Graphics;
using Doom.MapBuild;
using Doom.MapBuild.Rendering;
using Doom.Wad;

namespace Doom.Stage3.PlayTests
{
    /// Status bar as the engine samples it: the real HudTextureCache textures
    /// through DoomHud's placement at common screen heights. IMGUI cannot be
    /// captured headless, so the patches are drawn with Graphics.DrawTexture
    /// (same sampler, same rects). Run by name. Output: Logs/hud-gate/
    public class HudPanelCaptureTests
    {
        [UnityTest, Explicit]
        public IEnumerator Capture_status_bar()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return null;
            string path = Path.Combine(Application.streamingAssetsPath, "wads", "freedoom1.wad");
            using var wad = WadFile.Open(path);
            var catalog = UiPatchCatalog.LoadStandard(wad, new Palette(wad.ReadLump("PLAYPAL")));
            var cache = new HudTextureCache(catalog, profile: GraphicsProfile.Enhanced);
            string dir = Path.Combine(Application.dataPath, "..", "Logs", "hud-gate");
            Directory.CreateDirectory(dir);

            foreach (int height in new[] { 720, 1080, 1440, 2160 })
            {
                int width = height * 16 / 9;
                var t = VirtualScreenRenderer.Compute(width, height);
                var rt = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.sRGB);
                RenderTexture.active = rt;
                GL.Clear(true, true, Color.black);
                GL.PushMatrix();
                GL.LoadPixelMatrix(0, width, height, 0);

                void Patch(string name, float x, float y)
                {
                    Assert.IsTrue(cache.TryGet(name, out var e), name);
                    UnityEngine.Graphics.DrawTexture(DoomHud.PlacementRect(t, e, x, y), e.Texture);
                }

                Patch("STBAR", 0, 168);
                Patch("STARMS", 104, 168);
                Patch("STTNUM3", 5, 171); Patch("STTNUM4", 18, 171); Patch("STTNUM7", 31, 171);
                Patch("STTNUM5", 64, 171); Patch("STTNUM6", 77, 171); Patch("STTPRCNT", 90, 171);
                Patch("STTNUM2", 195, 171); Patch("STTNUM0", 208, 171); Patch("STTPRCNT", 221, 171);
                for (int i = 0; i < 6; i++)
                    Patch((i < 3 ? "STYSNUM" : "STGNUM") + (i + 2), 111 + i % 3 * 12, 172 + i / 3 * 10);
                Patch("STKEYS0", 239, 171); Patch("STKEYS1", 239, 181); Patch("STKEYS5", 239, 191);
                for (int row = 0; row < 4; row++)
                    for (int col = 0; col < 3; col++)
                    {
                        Patch("STYSNUM" + (row * 3 + col) % 10, 276 + col * 4, 173 + row * 6);
                        Patch("STYSNUM" + (col == 0 ? 4 : 0), 302 + col * 4, 173 + row * 6);
                    }
                Patch("STFST00", 143, 168);
                GL.PopMatrix();

                var shot = new Texture2D(width, height, TextureFormat.RGBA32, false);
                shot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                shot.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, $"bar-{height}.png"), shot.EncodeToPNG());
                Object.Destroy(shot);
                Object.Destroy(rt);
            }
            cache.DestroyOwnerless();
        }
    }
}
