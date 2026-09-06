using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Doom.Game;
using Doom.MapBuild;
using Doom.MapBuild.Rendering;

namespace Doom.Stage3.PlayTests
{
    /// EV_DoPlat raiseToNearestAndChange on the real E1M3: line 933 (S1 20,
    /// tag 16) raises the nukage pit 146 and rewrites its floorpic to the
    /// switch sector's FLOOR5_2 and its special to 0 ("NO MORE DAMAGE") — at
    /// activation, before the plane moves. Until this wave the port raised
    /// the floor but left it a damaging NUKAGE1 pool.
    public class FloorChangePlayTests
    {
        const int Line = 933;
        const int Pit = 146;

        string tempRoot;
        Doom.MapBuild.SaveSlotStore testStore;

        [SetUp]
        public void SetUp()
        {
            LogAssert.ignoreFailingMessages = true;
            GameSessionHost.ResetForTests();
            // Reset clears the override: set the map AFTER it or E1M1 builds.
            MapLoader.MapNameOverride = "E1M3";
            tempRoot = Path.Combine(Path.GetTempPath(), "doom-floorchange-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoot);
            testStore = new Doom.MapBuild.SaveSlotStore(tempRoot, new SystemSaveFileSystem());
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            LogAssert.ignoreFailingMessages = false;
            MapLoader.MapNameOverride = null;
            GameSessionHost.ResetForTests();
            try
            {
                if (!string.IsNullOrEmpty(tempRoot) && Directory.Exists(tempRoot))
                    Directory.Delete(tempRoot, recursive: true);
            }
            catch { /* best-effort */ }
        }

        static IEnumerator WaitForPlayer(string map)
        {
            float deadline = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < deadline)
            {
                var loader = Object.FindAnyObjectByType<MapLoader>();
                if (GameObject.Find("Player") != null && loader != null &&
                    string.Equals(loader.LoadedMapName, map, System.StringComparison.OrdinalIgnoreCase) &&
                    GameFlowController.Instance != null &&
                    GameFlowController.Instance.State == GameFlowState.Playing)
                    yield break;
                yield return new WaitForSecondsRealtime(0.01f);
            }
            Assert.Fail($"Timed out waiting for player on {map}");
        }

        static MeshRenderer FloorRendererOf(int sector)
        {
            var reference = Object.FindObjectsByType<SectorRef>(FindObjectsSortMode.None)
                .FirstOrDefault(r => r.SectorIndex == sector);
            Assert.That(reference, Is.Not.Null, $"sector {sector} floor");
            return reference.GetComponent<MeshRenderer>();
        }

        static bool IsTracked(AnimatedSurfaceSystem anim, Renderer r)
        {
            for (int i = 0; i < anim.TrackedCount; i++)
            {
                anim.TryGetTrackedForTest(i, out var tracked, out _, out _);
                if (tracked == r) return true;
            }
            return false;
        }

        [UnityTest]
        public IEnumerator Raise_to_nearest_and_change_swaps_the_pit_flat_and_special_then_survives_a_save()
        {
            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            yield return WaitForPlayer("E1M3");
            Time.captureDeltaTime = 1f / 35f;
            yield return null;

            var lines = Object.FindAnyObjectByType<LineActivator>();
            Assert.That(lines, Is.Not.Null);
            var before = lines.GetSectorForTest(Pit);
            Assert.That(before.FloorFlat, Is.EqualTo("NUKAGE1"));
            Assert.That(before.Special, Is.EqualTo(5));
            float floorBefore = lines.GetSectorFloorForTest(Pit);

            var floor = FloorRendererOf(Pit);
            Assert.That(floor.sharedMaterial.mainTexture.name, Is.EqualTo("NUKAGE1"));
            var anim = Object.FindAnyObjectByType<AnimatedSurfaceSystem>();
            Assert.That(anim, Is.Not.Null);
            Assert.That(IsTracked(anim, floor), Is.True, "the nukage pool animates before the switch");

            lines.ActivateLineForTest(Line);
            yield return null;

            // Rewritten at activation, before the plane reaches its target.
            var after = lines.GetSectorForTest(Pit);
            Assert.That(after.FloorFlat, Is.EqualTo("FLOOR5_2"));
            Assert.That(after.Special, Is.Zero, "NO MORE DAMAGE, IF APPLICABLE");
            Assert.That(floor.sharedMaterial.mainTexture.name, Is.EqualTo("FLOOR5_2"), "floor material follows");
            Assert.That(IsTracked(anim, floor), Is.False, "a plain flat no longer animates");
            var mpb = new MaterialPropertyBlock();
            floor.GetPropertyBlock(mpb);
            Assert.That(mpb.GetTexture("_MainTex"), Is.Null, "no stale nukage frame override");

            // The move itself is unchanged: the pit rises to the next higher floor.
            for (int i = 0; i < 35 * 20; i++)
            {
                if (lines.GetSectorFloorForTest(Pit) > floorBefore + 100f) break;
                yield return null;
            }
            Assert.That(lines.GetSectorFloorForTest(Pit), Is.GreaterThan(floorBefore + 100f));

            // Save / load: the rewritten flat and special come back (schema v10).
            var saves = SaveGameController.Ensure();
            saves.SetStoreForTests(testStore);
            var host = GameSessionHost.Ensure();
            host.EnsureWadIdentity(Path.Combine(Application.streamingAssetsPath, "wads", "freedoom1.wad"));
            var flow = GameFlowController.Ensure();
            flow.RequestPause();
            yield return null;
            Assert.That(saves.TrySave(3), Is.True, saves.LastError);
            Assert.That(testStore.TryRead("slot3", out SaveGame written, out string readErr), Is.True, readErr);
            var snap = written.World.Sectors.First(s => s.Index == Pit);
            Assert.That(snap.FloorFlat, Is.EqualTo("FLOOR5_2"));
            Assert.That(snap.Special, Is.Zero);

            Assert.That(saves.TryLoad(3), Is.True, saves.LastError);
            yield return WaitForPlayer("E1M3");
            yield return null;

            var lines2 = Object.FindAnyObjectByType<LineActivator>();
            var restored = lines2.GetSectorForTest(Pit);
            Assert.That(restored.FloorFlat, Is.EqualTo("FLOOR5_2"));
            Assert.That(restored.Special, Is.Zero);
            var floor2 = FloorRendererOf(Pit);
            Assert.That(floor2.sharedMaterial.mainTexture.name, Is.EqualTo("FLOOR5_2"));
            var anim2 = Object.FindAnyObjectByType<AnimatedSurfaceSystem>();
            Assert.That(IsTracked(anim2, floor2), Is.False);
        }
    }
}
