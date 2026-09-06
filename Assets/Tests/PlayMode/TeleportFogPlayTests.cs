using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Doom.Game;
using Doom.Map;
using Doom.MapBuild;
using Doom.Specials;
using Doom.Wad;

namespace Doom.Stage3.PlayTests
{
    /// EV_Teleport on the real E1M2: MT_TFOG + sfx_telept at the spot the
    /// player left AND 20 units ahead of the landing, and the player's
    /// reactiontime of 18 tics. Until this wave only the destination cue
    /// played, no fog was spawned, and the player could move at once.
    public class TeleportFogPlayTests
    {
        [SetUp]
        public void SetUp()
        {
            LogAssert.ignoreFailingMessages = true;
            GameSessionHost.ResetForTests();
            MapLoader.MapNameOverride = "E1M2";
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
        public IEnumerator Teleport_spawns_fog_at_both_ends_and_freezes_the_player_for_18_tics()
        {
            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            for (int i = 0; i < 90; i++) yield return null;
            Time.captureDeltaTime = 1f / 35f;
            yield return null;

            var player = GameObject.Find("Player");
            var activator = player.GetComponent<LineActivator>();
            var look = player.GetComponent<PlayerController>();
            var sound = Object.FindAnyObjectByType<MapLoader>().Sound;
            Assert.That(activator, Is.Not.Null);
            Assert.That(look, Is.Not.Null);

            string wadPath = Path.Combine(Application.streamingAssetsPath, "wads", "freedoom1.wad");
            MapData map;
            using (var wad = WadFile.Open(wadPath)) map = MapData.Load(wad, "E1M2");

            int fogBefore = Object.FindObjectsByType<HitEffect>(FindObjectsSortMode.None)
                .Count(fx => fx.gameObject.name == "FX_TFOG");
            int cueBefore = sound.PlayCountForTest("DSTELEPT");
            Vector3 from = player.transform.position;

            bool moved = false;
            for (int i = 0; i < map.LineDefs.Length && !moved; i++)
            {
                if (!LineSpecialTable.TryGet(map.LineDefs[i].Special, out var sp)) continue;
                if (sp.Category != SpecialCategory.Teleport) continue;
                if (!TeleportRules.CanActorUse(map.LineDefs[i].Special, TeleportActorKind.Player)) continue;
                moved = activator.ActivateTeleportForTest(i);
            }
            Assert.That(moved, Is.True, "a player-usable teleport line on E1M2");
            Vector3 to = player.transform.position;

            var fogs = Object.FindObjectsByType<HitEffect>(FindObjectsSortMode.None)
                .Where(fx => fx.gameObject.name == "FX_TFOG").ToArray();
            Assert.That(fogs.Length, Is.EqualTo(fogBefore + 2), "fog at the source and at the landing");
            float fogOffset = 20f / 32f;
            Assert.That(fogs.Any(f => (f.transform.position - from).sqrMagnitude < 0.01f), Is.True,
                "one fog where the player stood");
            Assert.That(fogs.Any(f => Mathf.Abs(Vector3.Distance(f.transform.position, to) - fogOffset) < 0.05f), Is.True,
                "one fog 20 units ahead of the landing");
            Assert.That(sound.PlayCountForTest("DSTELEPT"), Is.EqualTo(cueBefore + 2), "sfx_telept at both ends");

            Assert.That(look.IsReacting, Is.True, "reactiontime = 18 on arrival");
            for (int i = 0; i < 12; i++) yield return null;
            Assert.That(look.IsReacting, Is.True, "still frozen after 12 tics");
            for (int i = 0; i < 12; i++) yield return null;
            Assert.That(look.IsReacting, Is.False, "released after 18 tics");
        }
    }
}
