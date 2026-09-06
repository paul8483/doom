using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Doom.MapBuild;

namespace Doom.Stage3.PlayTests
{
    /// EV_BuildStairs on the real E1M3: the S1 stair switch (line 614, tag 18)
    /// raises sectors 208 → 204 to 104/112/120/128/136 following the lines
    /// whose front is the current step, all at once at FLOORSPEED/4.
    public class StairBuildPlayTests
    {
        const int SwitchLine = 614;
        static readonly (int sector, float target)[] Steps =
        {
            (208, 104f), (207, 112f), (206, 120f), (205, 128f), (204, 136f),
        };

        [SetUp]
        public void SetUp()
        {
            LogAssert.ignoreFailingMessages = true;
            GameSessionHost.ResetForTests();
            MapLoader.MapNameOverride = "E1M3"; // after the reset, which clears it
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            LogAssert.ignoreFailingMessages = false;
            MapLoader.MapNameOverride = null;
            GameSessionHost.ResetForTests();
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

        [UnityTest]
        public IEnumerator Stair_switch_raises_the_whole_chain_to_its_step_heights()
        {
            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            yield return WaitForPlayer("E1M3");
            Time.captureDeltaTime = 1f / 35f;
            yield return null;

            var lines = GameObject.Find("Player").GetComponent<LineActivator>();
            foreach (var (sector, _) in Steps)
                Assert.That(lines.GetSectorFloorForTest(sector), Is.EqualTo(96f), $"sector {sector} starts flat");

            lines.ActivateLineForTest(SwitchLine);
            foreach (var (sector, _) in Steps)
                Assert.That(lines.IsSectorMovingForTest(sector), Is.True, $"sector {sector} starts moving at once");

            // Crawl speed (FLOORSPEED/4 = 8.75 u/s): the top step needs 40 u ≈ 4.6 s.
            for (int i = 0; i < 35 * 12; i++)
            {
                bool done = true;
                foreach (var (sector, _) in Steps)
                    if (lines.IsSectorMovingForTest(sector)) { done = false; break; }
                if (done) break;
                yield return null;
            }

            foreach (var (sector, target) in Steps)
            {
                Assert.That(lines.IsSectorMovingForTest(sector), Is.False, $"sector {sector} finished");
                Assert.That(lines.GetSectorFloorForTest(sector), Is.EqualTo(target).Within(0.01f), $"sector {sector}");
            }
        }
    }
}
