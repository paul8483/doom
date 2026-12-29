using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Doom.Game;
using Doom.MapBuild;
using Doom.Things;

namespace Doom.Stage3.PlayTests
{
    /// A monster walks on sector floors only. Until 2026-12-29 the chase step
    /// took any collider under it for ground, so an imp stepped off a ledge onto
    /// the head of a monster below and hung in the air once that one was shot.
    /// E1M6 line 157 is such a ledge: sector 14 (64) over sector 13 (16).
    public class MonsterLedgePlayTests
    {
        const float WS = 1f / 32f;

        [SetUp]
        public void SetUp()
        {
            LogAssert.ignoreFailingMessages = true;
            GameFlowController.ResetForTests();
            GameFlowController.AutoStartPlaying = true;
            MapLoader.MapNameOverride = "E1M6";
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            MapLoader.MapNameOverride = null;
            GameSessionHost.ResetForTests();
            GameFlowController.ResetForTests();
            LogAssert.ignoreFailingMessages = false;
        }

        IEnumerator LoadLevel()
        {
            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            yield return null;
            for (int i = 0; i < 900; i++)
            {
                var flow = GameFlowController.Instance;
                var loader = Object.FindAnyObjectByType<MapLoader>();
                if (flow != null && flow.State == GameFlowState.Playing &&
                    loader != null && loader.LoadedMapName == "E1M6" &&
                    loader.LastBuildSeconds > 0f && loader.Sprites != null &&
                    GameObject.Find("Player") != null)
                    yield break;
                yield return null;
            }
            Assert.Fail("Stage2_MapPreview did not finish loading E1M6");
        }

        static Vector3 Doom(float x, float y, float floorDoom) =>
            new Vector3(x * WS, floorDoom * WS, y * WS);

        [UnityTest]
        public IEnumerator A_monster_does_not_step_off_a_ledge_onto_another_ones_head()
        {
            yield return LoadLevel();
            MonsterController upper = null, lower = null;
            foreach (var mc in Object.FindObjectsByType<MonsterController>(FindObjectsSortMode.None))
            {
                var id = mc.GetComponent<MapThingIdentity>();
                if (id == null || id.DoomEdNum != 3001) continue;
                if (upper == null) upper = mc;
                else if (lower == null) lower = mc;
                mc.enabled = false;
                // Clear the ledge of everyone else's bodies.
                if (mc != upper && mc != lower) mc.gameObject.SetActive(false);
            }
            Assert.That(lower, Is.Not.Null, "E1M6 must have two imps");

            upper.transform.position = Doom(-316, 836, 64);
            lower.transform.position = Doom(-328, 836, 16);
            Physics.SyncTransforms();

            // Along the ledge the way is free; over the edge it is not.
            Assert.That(upper.StepForTest(Dir8.North), Is.True, "the ledge itself must be walkable");
            Assert.That(upper.transform.position.y, Is.EqualTo(64f * WS).Within(0.01f));
            upper.transform.position = Doom(-316, 836, 64);
            Physics.SyncTransforms();
            Assert.That(upper.StepForTest(Dir8.West), Is.False,
                "a head below the ledge is not a floor to step on");
            Assert.That(upper.transform.position.y, Is.EqualTo(64f * WS).Within(0.01f));
        }
    }
}
