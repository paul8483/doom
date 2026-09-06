using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Doom.Game;
using Doom.MapBuild;

namespace Doom.Stage3.PlayTests
{
    /// PIT_RadiusAttack measures the blast in Chebyshev distance with no Z
    /// term: a target at dx = dz = 100 units is 84 from a barrel's edge (hit
    /// for 44) although its Euclidean distance (141) is past the 128 radius —
    /// the old OverlapSphere never even offered it to the damage rule.
    public class RadiusBoxPlayTests
    {
        [SetUp]
        public void SetUp()
        {
            LogAssert.ignoreFailingMessages = true;
            MapLoader.MapNameOverride = null;
            GameSessionHost.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            LogAssert.ignoreFailingMessages = false;
            GameSessionHost.ResetForTests();
        }

        static GameObject SyntheticEnemy(string name, Vector3 feet, int hp)
        {
            var go = new GameObject(name);
            go.transform.position = feet;
            var col = go.AddComponent<CapsuleCollider>();
            col.height = 56f / 32f;
            col.radius = 16f / 32f;
            col.center = new Vector3(0f, col.height * 0.5f, 0f);
            var eh = go.AddComponent<EnemyHealth>();
            eh.Init(hp, corpseFrame: -1, billboard: null, capsule: col, countKill: false, noBlood: true);
            return go;
        }

        [UnityTest]
        public IEnumerator Blast_reaches_a_diagonal_target_inside_the_chebyshev_square()
        {
            Time.captureDeltaTime = 1f / 35f;
            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            yield return null; yield return null;
            for (int i = 0; i < 90; i++) yield return null;

            var player = GameObject.Find("Player");
            var cc = player.GetComponent<CharacterController>();
            for (int i = 0; i < 300 && !(cc != null && cc.isGrounded); i++) yield return null;

            const float ws = 1f / 32f;
            Vector3 center = player.transform.position + Vector3.up * 0.5f;

            // Pick a diagonal 100 units out with a clear line of sight and floor.
            Vector3 feet = Vector3.zero;
            bool placed = false;
            foreach (var d in new[] { new Vector3(1, 0, 1), new Vector3(-1, 0, 1), new Vector3(1, 0, -1), new Vector3(-1, 0, -1) })
            {
                Vector3 candidate = center + d * (100f * ws);
                // Line of sight from the blast, ignoring the player's own capsule
                // (the blast centre sits inside it).
                bool blocked = false;
                foreach (var h in Physics.RaycastAll(center, d.normalized, 100f * ws, ~0, QueryTriggerInteraction.Ignore))
                    if (!h.collider.transform.IsChildOf(player.transform) && h.collider.transform != player.transform)
                    { blocked = true; break; }
                if (blocked) continue;
                if (!Physics.Raycast(candidate + Vector3.up * 0.5f, Vector3.down, out var hit, 2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                feet = hit.point;
                placed = true;
                break;
            }
            Assert.That(placed, Is.True, "an open diagonal near the E1M1 start");

            var victim = SyntheticEnemy("DiagonalVictim", feet, 200);
            var eh = victim.GetComponent<EnemyHealth>();
            yield return null;

            int before = eh.Health;
            RadiusDamageExecutor.ApplyBarrelBlast(center, ws, self: player.transform, DamageSource.Player());
            Assert.That(eh.Health, Is.LessThan(before), "diagonal target inside the Chebyshev square takes damage");
            // 128 − (max(100,100) − 16) = 44.
            Assert.That(before - eh.Health, Is.EqualTo(44));

            // Straight out past the square: nothing.
            var far = SyntheticEnemy("FarVictim", center + Vector3.forward * (160f * ws) - Vector3.up * 0.5f, 200);
            yield return null;
            var farHealth = far.GetComponent<EnemyHealth>();
            int farBefore = farHealth.Health;
            RadiusDamageExecutor.ApplyBarrelBlast(center, ws, self: player.transform, DamageSource.Player());
            Assert.That(farHealth.Health, Is.EqualTo(farBefore), "160 units straight out is beyond the blast (144 from the edge >= 128)");

            Object.Destroy(victim);
            Object.Destroy(far);
        }
    }
}
