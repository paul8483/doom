using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Doom.Game;
using Doom.MapBuild;
using Doom.Things;

namespace Doom.Stage3.PlayTests
{
    /// Nightmare on the real E1M1, started through the menu flow: a killed
    /// monster rises at its map spot, its corpse timer survives a save, and
    /// the next death counts as another kill.
    public class NightmarePlayTests
    {
        string tempRoot;

        [SetUp]
        public void SetUp()
        {
            LogAssert.ignoreFailingMessages = true;
            GameFlowController.ResetForTests();
            GameFlowController.AutoStartPlaying = false;
            tempRoot = Path.Combine(Path.GetTempPath(), "doom-nm-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoot);
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            GameSessionHost.ResetForTests();
            GameFlowController.ResetForTests();
            LogAssert.ignoreFailingMessages = false;
            try { Directory.Delete(tempRoot, recursive: true); } catch { /* best-effort */ }
        }

        static IEnumerator WaitFor(System.Func<bool> done, string what)
        {
            float deadline = Time.realtimeSinceStartup + 60f;
            while (!done())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("Timed out: " + what);
                yield return null;
            }
        }

        static bool Playing()
        {
            var loader = Object.FindAnyObjectByType<MapLoader>();
            return GameObject.Find("Player") != null && loader != null &&
                   loader.LoadedMapName == "E1M1" && loader.LastBuildSeconds > 0f &&
                   GameFlowController.Instance != null &&
                   GameFlowController.Instance.State == GameFlowState.Playing;
        }

        static IEnumerator StartGame(Skill skill)
        {
            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            yield return null; yield return null;
            yield return WaitFor(() => GameFlowController.Instance != null &&
                GameFlowController.Instance.State == GameFlowState.MainMenu, "main menu");
            GameFlowController.Instance.StartNewGame(skill);
            yield return null;
            yield return WaitFor(Playing, "E1M1");
            Time.captureDeltaTime = 1f / 35f;
        }

        static MonsterController Monster(int index) =>
            Object.FindObjectsByType<MonsterController>(FindObjectsSortMode.None)
                .First(m => m.GetComponent<EnemyHealth>().MapThingIndex == index);

        static int CorpseTics(MonsterController mc)
        {
            mc.Brain.Capture(out _, out _, out _, out _, out int moves, out _, out _, out _);
            return moves;
        }

        /// Skip the wait: put the corpse right before its first roll.
        static void AgeCorpse(MonsterController mc, int tics) =>
            mc.Brain.RestoreChaseBookkeeping(
                MonsterState.Dead, int.MaxValue, 0, Dir8.None, tics, 0, false, false);

        [UnityTest]
        public IEnumerator Killed_monster_rises_at_its_spot_and_counts_twice()
        {
            yield return StartGame(Skill.Nightmare);
            var player = GameObject.Find("Player").transform;
            // Farthest zombie: nobody fights it while it lies there.
            var mc = Object.FindObjectsByType<MonsterController>(FindObjectsSortMode.None)
                .Where(m => m.DoomEdNum == 3004)
                .OrderByDescending(m => (m.transform.position - player.position).sqrMagnitude)
                .First();
            var eh = mc.GetComponent<EnemyHealth>();
            var model = mc.GetComponent<ExperimentalMonsterModel>();
            int index = eh.MapThingIndex;
            int fullHealth = eh.Health;
            Vector3 home = mc.transform.position;
            float homeAngle = mc.GetComponent<SpriteBillboard>().DoomAngleDegrees;
            var stats = Object.FindAnyObjectByType<LevelStatsTracker>().Stats;

            // Overkill: gibs run every one-way presentation step.
            if (model != null) model.SetEnhancedForTest(true);
            eh.TakeDamage(10_000);
            yield return WaitFor(() => mc.Brain.State == MonsterState.Dead, "corpse");
            Assert.That(stats.Kills, Is.EqualTo(1));
            Assert.That(mc.GetComponent<CapsuleCollider>().enabled, Is.False);

            // Corpse pushed away from home; the spot is occupied by the player.
            mc.transform.position = home + new Vector3(0.5f, 0f, 0f);
            var cc = player.GetComponent<CharacterController>();
            Vector3 playerHome = player.position;
            cc.enabled = false;
            player.position = home;
            cc.enabled = true;
            Physics.SyncTransforms();
            Assert.That(((System.Func<bool>)(() =>
                (bool)typeof(MonsterController).GetMethod("SpawnSpotBlocked",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .Invoke(mc, null)))(), Is.True, "the player blocks the spot");
            cc.enabled = false;
            player.position = playerHome;
            cc.enabled = true;
            Physics.SyncTransforms();

            AgeCorpse(mc, SkillRules.RespawnMinTics);
            yield return WaitFor(() => mc.Brain.State != MonsterState.Dead, "respawn");

            Assert.That(GameObject.Find("FX_TFOG"), Is.Not.Null, "teleport fog");
            Assert.That(eh.Health, Is.EqualTo(fullHealth));
            Assert.That(mc.GetComponent<CapsuleCollider>().enabled, Is.True);
            Assert.That(Vector3.Distance(mc.transform.position, home), Is.LessThan(0.4f));
            if (mc.Brain.State == MonsterState.Sleep)
                Assert.That(mc.GetComponent<SpriteBillboard>().DoomAngleDegrees,
                    Is.EqualTo(homeAngle).Within(0.01f));
            if (model != null)
            {
                Assert.That(model.RevertedForTest, Is.False);
                Assert.That(model.GibInterludeForTest, Is.False);
                Assert.That(model.XdeathCorpseShownForTest, Is.False);
                Assert.That(model.CurrentFrameForTest, Is.LessThan(7), "live frame again");
            }

            eh.TakeDamage(10_000);
            Assert.That(stats.Kills, Is.EqualTo(2), "the second death counts");
            Assert.That(stats.CaptureKillIds(), Is.EqualTo(new[] { index }));
            yield return WaitFor(() => mc.Brain.State == MonsterState.Dead, "second corpse");
        }

        [UnityTest]
        public IEnumerator Corpse_timer_and_repeat_kills_survive_a_save()
        {
            yield return StartGame(Skill.Nightmare);
            var saves = SaveGameController.Ensure();
            var store = new Doom.MapBuild.SaveSlotStore(tempRoot, new SystemSaveFileSystem());
            saves.SetStoreForTests(store);
            GameSessionHost.Ensure().EnsureWadIdentity(
                Path.Combine(Application.streamingAssetsPath, "wads", "freedoom1.wad"));

            var mc = Object.FindObjectsByType<MonsterController>(FindObjectsSortMode.None)
                .First(m => m.DoomEdNum == 3004);
            int index = mc.GetComponent<EnemyHealth>().MapThingIndex;
            Vector3 home = mc.transform.position;
            mc.GetComponent<EnemyHealth>().TakeDamage(20);
            yield return WaitFor(() => mc.Brain.State == MonsterState.Dead, "corpse");
            var tracker = Object.FindAnyObjectByType<LevelStatsTracker>();
            tracker.RegisterKill(index); // as if it had already risen once
            Assert.That(tracker.Stats.Kills, Is.EqualTo(2));
            AgeCorpse(mc, 300);

            GameFlowController.Instance.RequestPause();
            yield return null;
            int saved = CorpseTics(mc);
            Assert.That(saves.TrySave(0), Is.True, saves.LastError);
            Assert.That(saves.TryLoad(0), Is.True, saves.LastError);
            yield return null;
            yield return WaitFor(() => mc == null && Playing(), "loaded E1M1");

            var loaded = Monster(index);
            Assert.That(loaded.Brain.State, Is.EqualTo(MonsterState.Dead));
            Assert.That(CorpseTics(loaded), Is.InRange(saved, saved + 60), "the timer resumes");
            Assert.That(Object.FindAnyObjectByType<LevelStatsTracker>().Stats.Kills, Is.EqualTo(2));

            AgeCorpse(loaded, SkillRules.RespawnMinTics);
            yield return WaitFor(() => loaded.Brain.State != MonsterState.Dead, "respawn after load");
            Assert.That(Vector3.Distance(loaded.transform.position, home), Is.LessThan(0.4f),
                "home is the THINGS spot, not the saved corpse position");
        }

        [UnityTest]
        public IEnumerator Ultra_violence_corpses_stay_down()
        {
            yield return StartGame(Skill.Hard);
            var mc = Object.FindObjectsByType<MonsterController>(FindObjectsSortMode.None)
                .First(m => m.DoomEdNum == 3004);
            mc.GetComponent<EnemyHealth>().TakeDamage(10_000);
            yield return WaitFor(() => mc.Brain.State == MonsterState.Dead, "corpse");
            AgeCorpse(mc, SkillRules.RespawnMinTics);
            for (int i = 0; i < 200; i++) yield return null;
            Assert.That(CorpseTics(mc), Is.EqualTo(SkillRules.RespawnMinTics));
            Assert.That(mc.Brain.State, Is.EqualTo(MonsterState.Dead));
        }
    }
}
