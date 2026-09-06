using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Doom.Game;
using Doom.MapBuild;

namespace Doom.Stage3.PlayTests
{
    /// EV_DoPlat perpetualRaise on the real E1M7: line 1225 (W1 53, tag 42)
    /// sets sector 563 bobbing between its lowest neighbour (136) and its own
    /// floor (216) forever — pstart / pstop at every end, PLATWAIT dwell — until
    /// EV_StopPlat (54/89) freezes it, and a later 53/87 wakes it in place.
    /// Until this wave the port ran 53 as a single down-wait-up lift.
    public class PerpetualPlatPlayTests
    {
        const int Line = 1225;
        const int Plat = 563;
        const float Low = 136f, High = 216f;

        string tempRoot;
        Doom.MapBuild.SaveSlotStore testStore;

        [SetUp]
        public void SetUp()
        {
            LogAssert.ignoreFailingMessages = true;
            GameSessionHost.ResetForTests();
            MapLoader.MapNameOverride = "E1M7"; // after the reset, which clears it
            tempRoot = Path.Combine(Path.GetTempPath(), "doom-perpetual-" + System.Guid.NewGuid().ToString("N"));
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

        static LineActivator Activator() => GameObject.Find("Player").GetComponent<LineActivator>();

        [UnityTest]
        public IEnumerator Perpetual_plat_bobs_forever_then_stasis_survives_a_save_and_wakes()
        {
            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            yield return WaitForPlayer("E1M7");
            Time.captureDeltaTime = 1f / 35f;
            yield return null;

            var lines = Activator();
            var sound = Object.FindAnyObjectByType<MapLoader>().Sound;
            Assert.That(lines.GetSectorFloorForTest(Plat), Is.EqualTo(High));
            int pstart0 = sound.PlayCountForTest("DSPSTART");
            int pstop0 = sound.PlayCountForTest("DSPSTOP");

            lines.ActivateWalkLineForTest(Line);
            var plat = lines.FindPerpetualForTest(Plat);
            Assert.That(plat, Is.Not.Null, "a perpetual thinker on sector 563");
            Assert.That(plat.IsPerpetual, Is.True);
            Assert.That(plat.IsInStasis, Is.False);
            Assert.That(lines.IsSectorMovingForTest(Plat), Is.True);
            Assert.That(sound.PlayCountForTest("DSPSTART"), Is.EqualTo(pstart0 + 1), "pstart on activation");

            // ~16 s: one full trip down (80 u @ 35 u/s), the 3 s dwell, up, dwell.
            float min = High, max = Low;
            for (int i = 0; i < 35 * 16; i++)
            {
                yield return null;
                float f = lines.GetSectorFloorForTest(Plat);
                if (f < min) min = f;
                if (f > max) max = f;
                Assert.That(sound.ActiveLoopCount, Is.Zero, "a plat has no motor loop");
            }
            Assert.That(min, Is.EqualTo(Low).Within(0.5f), "reaches the lowest neighbour");
            Assert.That(max, Is.EqualTo(High).Within(0.5f), "comes back up to its own floor");
            Assert.That(lines.IsSectorMovingForTest(Plat), Is.True, "never finishes");
            Assert.That(lines.FindPerpetualForTest(Plat), Is.SameAs(plat), "the same thinker keeps running");
            Assert.That(sound.PlayCountForTest("DSPSTOP"), Is.GreaterThanOrEqualTo(pstop0 + 2), "pstop at both ends");
            Assert.That(sound.PlayCountForTest("DSPSTART"), Is.GreaterThanOrEqualTo(pstart0 + 2), "pstart after each dwell");

            // Catch it mid-travel, then EV_StopPlat (54): frozen in place.
            for (int i = 0; i < 35 * 8; i++)
            {
                float f = lines.GetSectorFloorForTest(Plat);
                if (f > Low + 20f && f < High - 20f) break;
                yield return null;
            }
            lines.StartMoverForTest(Plat, 54);
            Assert.That(plat.IsInStasis, Is.True);
            float frozen = lines.GetSectorFloorForTest(Plat);
            Assert.That(frozen, Is.GreaterThan(Low + 10f).And.LessThan(High - 10f), "stopped between the ends");
            for (int i = 0; i < 35 * 5; i++) yield return null;
            Assert.That(lines.GetSectorFloorForTest(Plat), Is.EqualTo(frozen), "stasis holds through the dwell time");
            Assert.That(lines.IsSectorMovingForTest(Plat), Is.True, "P_SectorActive: the thinker stays");

            // Save in stasis, load: still frozen at the same height, still perpetual.
            var saves = SaveGameController.Ensure();
            saves.SetStoreForTests(testStore);
            GameSessionHost.Ensure().EnsureWadIdentity(
                Path.Combine(Application.streamingAssetsPath, "wads", "freedoom1.wad"));
            var flow = GameFlowController.Ensure();
            flow.RequestPause();
            yield return null;
            Assert.That(saves.TrySave(4), Is.True, saves.LastError);
            Assert.That(testStore.TryRead("slot4", out SaveGame written, out string readErr), Is.True, readErr);
            var snap = written.World.Sectors.First(s => s.Index == Plat);
            Assert.That(snap.HasMover, Is.True);
            Assert.That(snap.MoverBehavior, Is.EqualTo(MoverBehavior.Perpetual));
            Assert.That(snap.MoverPhase, Is.EqualTo(MoverPhase.Stopped));
            Assert.That(snap.MoverTarget, Is.EqualTo(Low));
            Assert.That(snap.MoverOrigin, Is.EqualTo(High));
            Assert.That(snap.MoverDirection, Is.Not.Zero, "stasis remembers which way it was going");

            Assert.That(saves.TryLoad(4), Is.True, saves.LastError);
            yield return WaitForPlayer("E1M7");
            Time.captureDeltaTime = 1f / 35f;
            yield return null;

            var lines2 = Activator();
            var plat2 = lines2.FindPerpetualForTest(Plat);
            Assert.That(plat2, Is.Not.Null, "restored perpetual thinker");
            Assert.That(plat2.IsInStasis, Is.True);
            Assert.That(lines2.GetSectorFloorForTest(Plat), Is.EqualTo(frozen).Within(0.5f));
            for (int i = 0; i < 35 * 2; i++) yield return null;
            Assert.That(lines2.GetSectorFloorForTest(Plat), Is.EqualTo(frozen).Within(0.5f), "still frozen after the load");

            // A perpetual line again (53): P_ActivateInStasis wakes it in place —
            // one thinker, moving again, no second plat.
            lines2.StartMoverForTest(Plat, 53);
            Assert.That(plat2.IsInStasis, Is.False);
            Assert.That(lines2.FindPerpetualForTest(Plat), Is.SameAs(plat2));
            Assert.That(lines2.GetComponents<SectorMover>().Count(m => m.SectorIndex == Plat), Is.EqualTo(1));
            for (int i = 0; i < 35 * 2; i++) yield return null;
            Assert.That(lines2.GetSectorFloorForTest(Plat), Is.Not.EqualTo(frozen).Within(0.5f), "moving again");
        }
    }
}
