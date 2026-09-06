using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Doom.Game;
using Doom.MapBuild;
using Doom.MapBuild.Rendering;

namespace Doom.Stage3.PlayTests
{
    /// Vanilla P_UpdateSpecials runs in every video mode: Classic hard-cuts
    /// NUKAGE / FWATER / SFALL frames every 8 tics on the native textures and
    /// the Classic shaders, with no fluid cross-fade. Before this fix the port
    /// froze every animated texture in Classic (animatedFluids gated the whole
    /// system, not just the Enhanced fluid treatment).
    public class ClassicTextureAnimationPlayTests
    {
        [SetUp]
        public void SetUp()
        {
            MapLoader.MapNameOverride = null;
            GameSessionHost.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            LogAssert.ignoreFailingMessages = false;
            MapLoader.MapNameOverride = null;
            GameSessionHost.ResetForTests();
        }

        [UnityTest]
        public IEnumerator Classic_cycles_animated_textures_every_eight_tics_on_native_shaders()
        {
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            for (int i = 0; i < 90; i++) yield return null;

            var gfx = GraphicsModeController.Ensure();
            Assert.That(gfx.Current, Is.EqualTo(GraphicsMode.Classic), "default profile is Classic");

            var anim = Object.FindFirstObjectByType<AnimatedSurfaceSystem>();
            Assert.IsNotNull(anim);
            Assert.IsFalse(anim.IsProfileEnabled, "no Enhanced fluid treatment in Classic");
            Assert.IsTrue(anim.IsAnimating, "E1M1 has NUKAGE1 / FWATER1 / SFALL1 surfaces");
            Assert.That(anim.TrackedCount, Is.GreaterThan(0));

            // Freeze to whole tics so the frame arithmetic is exact.
            Time.captureDeltaTime = 1f / 35f;
            yield return null;

            int checkedSurfaces = 0;
            var fluidShader = Shader.Find(DoomMaterialFactory.FluidName);
            for (int i = 0; i < anim.TrackedCount; i++)
            {
                Assert.IsTrue(anim.TryGetTrackedForTest(i, out var renderer, out string original, out string current));
                Assert.IsNotNull(renderer);
                Assert.IsNotNull(current, $"surface {original} never received a frame");
                Assert.That(renderer.sharedMaterial.shader, Is.Not.EqualTo(fluidShader),
                    $"{original}: Classic keeps its own shader");

                var mpb = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(mpb);
                var applied = mpb.GetTexture("_MainTex");
                Assert.IsNotNull(applied, $"{original}: frame is applied through the property block");
                Assert.That(applied.name, Is.EqualTo(current));
                checkedSurfaces++;
            }
            Assert.That(checkedSurfaces, Is.EqualTo(anim.TrackedCount));

            // Advance a full 8-tic period: every surface must land on its next
            // frame, and stay on it in between.
            anim.TryGetTrackedForTest(0, out var probe, out string probeOriginal, out string before);
            int startTics = anim.CurrentTics;
            int target = (startTics / 8 + 1) * 8;
            while (anim.CurrentTics < target) yield return null;
            yield return null;

            anim.TryGetTrackedForTest(0, out _, out _, out string after);
            Assert.That(after, Is.Not.EqualTo(before), $"{probeOriginal} must hard-cut to the next frame");

            var block = new MaterialPropertyBlock();
            probe.GetPropertyBlock(block);
            Assert.That(block.GetTexture("_MainTex").name, Is.EqualTo(after));

            // Hot-switch through Enhanced and back: Classic keeps animating.
            yield return GraphicsApplyWait.Apply(gfx, GraphicsMode.Enhanced);
            Assert.IsTrue(anim.IsProfileEnabled);
            gfx.Apply(GraphicsMode.Classic);
            yield return null;
            Assert.IsFalse(anim.IsProfileEnabled);
            Assert.IsTrue(anim.IsAnimating);

            anim.TryGetTrackedForTest(0, out _, out _, out string resumedFrom);
            target = (anim.CurrentTics / 8 + 1) * 8;
            while (anim.CurrentTics < target) yield return null;
            yield return null;
            anim.TryGetTrackedForTest(0, out _, out _, out string resumedTo);
            Assert.That(resumedTo, Is.Not.EqualTo(resumedFrom), "animation survives the round trip");
            Assert.That(probe.sharedMaterial.shader, Is.Not.EqualTo(fluidShader));
        }

        [UnityTest]
        public IEnumerator Surfaces_built_on_a_later_frame_run_ahead_of_the_base_frame()
        {
            LogAssert.ignoreFailingMessages = true;
            // E1M9 places one SFALL4 sidedef among SFALL1 walls.
            MapLoader.MapNameOverride = "E1M9";
            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            for (int i = 0; i < 90; i++) yield return null;

            var anim = Object.FindFirstObjectByType<AnimatedSurfaceSystem>();
            Assert.IsNotNull(anim);
            Time.captureDeltaTime = 1f / 35f;
            yield return null;

            string baseFrame = null, aheadFrame = null;
            for (int i = 0; i < anim.TrackedCount; i++)
            {
                anim.TryGetTrackedForTest(i, out _, out string original, out string current);
                if (original == "SFALL1" && baseFrame == null) baseFrame = current;
                if (original == "SFALL4") aheadFrame = current;
            }
            Assert.IsNotNull(baseFrame, "E1M9 SFALL1 wall tracked");
            Assert.IsNotNull(aheadFrame, "E1M9 SFALL4 wall tracked");

            int period = anim.CurrentTics / 8;
            Assert.That(baseFrame, Is.EqualTo("SFALL" + (period % 4 + 1)));
            Assert.That(aheadFrame, Is.EqualTo("SFALL" + ((period + 3) % 4 + 1)),
                "vanilla: basepic + (leveltime/8 + i) % numpics with i = 3");
        }
    }
}
