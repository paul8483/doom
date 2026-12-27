using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Doom.Game;
using Doom.MapBuild;
using Doom.MapBuild.Rendering;
using Doom.Things;

namespace Doom.Stage3.PlayTests
{
    public class EnhancedLightPlayTests
    {
        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            LogAssert.ignoreFailingMessages = false;
            MapLoader.MapNameOverride = null;
        }

        [UnityTest]
        public IEnumerator Classic_disables_all_pooled_lights()
        {
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = 1f / 60f;

            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            for (int i = 0; i < 90; i++) yield return null;

            var sys = Object.FindFirstObjectByType<EnhancedLightSystem>();
            Assert.IsNotNull(sys);

            var gfx = GraphicsModeController.Ensure();
            yield return GraphicsApplyWait.Apply(gfx, GraphicsMode.Enhanced);

            sys.PulseExplosion(Vector3.zero, 1f / 32f);
            yield return null;
            Assert.That(sys.ActiveLightCount, Is.GreaterThan(0));

            gfx.Apply(GraphicsMode.Classic);
            yield return null;
            Assert.IsFalse(sys.IsProfileEnabled);
            Assert.AreEqual(0, sys.ActiveLightCount);
            Assert.AreEqual(0, sys.ShadowCasterCount);
        }

        [UnityTest]
        public IEnumerator Enhanced_respects_pool_and_shadow_capacity_under_stress()
        {
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = 1f / 60f;

            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            for (int i = 0; i < 90; i++) yield return null;

            var sys = Object.FindFirstObjectByType<EnhancedLightSystem>();
            Assert.IsNotNull(sys);
            var gfx = GraphicsModeController.Ensure();
            yield return GraphicsApplyWait.Apply(gfx, GraphicsMode.Enhanced);

            int before = sys.RequestCount;
            for (int i = 0; i < 40; i++)
                sys.PulseExplosion(new Vector3(i * 0.5f, 1f, 0f), 1f / 32f);

            yield return null;

            Assert.That(sys.ActiveLightCount, Is.LessThanOrEqualTo(sys.PoolCapacity));
            Assert.That(sys.ShadowCasterCount, Is.LessThanOrEqualTo(sys.ShadowCapacity));
            Assert.That(sys.RequestCount, Is.GreaterThan(before));

            // After expiry, lights drop; pool slots stay fixed.
            for (int i = 0; i < 90; i++) yield return null;
            Assert.That(sys.ActiveLightCount, Is.LessThanOrEqualTo(sys.PoolCapacity));
        }

        static readonly ProjectileLightKind[] AllMissiles =
        {
            ProjectileLightKind.Fireball, ProjectileLightKind.Rocket,
            ProjectileLightKind.Plasma, ProjectileLightKind.Bfg,
        };

        static GameObject Fire(ProjectileLightKind kind, SpriteCache cache, Vector3 from)
        {
            const float scale = 1f / 32f;
            var rng = new DoomRandom();
            switch (kind)
            {
                case ProjectileLightKind.Rocket:
                    PlayerRocketProjectile.Launch(cache, scale, rng, from, Vector3.up, null);
                    break;
                case ProjectileLightKind.Plasma:
                    PlayerPlasmaProjectile.Launch(cache, scale, rng, from, Vector3.up, null);
                    break;
                case ProjectileLightKind.Bfg:
                    PlayerBfgProjectile.Launch(cache, scale, rng, from, Vector3.up, null);
                    break;
                default:
                    Assert.IsTrue(MonsterTable.TryGet(3001, out var imp));
                    Projectile.Launch(cache, imp, scale, rng, from, from + Vector3.up);
                    break;
            }
            var light = Object.FindFirstObjectByType<ProjectileLight>();
            Assert.IsNotNull(light, $"{kind} carries no light");
            return light.gameObject;
        }

        /// The fireball used to flash once at the muzzle and fly dark; the
        /// player's missiles had no light at all, in flight or on impact.
        [UnityTest]
        public IEnumerator Missiles_carry_their_light_and_flash_on_impact()
        {
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = 1f / 60f;

            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            for (int i = 0; i < 90; i++) yield return null;

            var sys = Object.FindFirstObjectByType<EnhancedLightSystem>();
            var cache = Object.FindFirstObjectByType<MapLoader>().Sprites;
            yield return GraphicsApplyWait.Apply(
                GraphicsModeController.Ensure(), GraphicsMode.Enhanced);
            var camGo = new GameObject("BallCam");
            sys.SetWorldCamera(camGo.AddComponent<Camera>());

            // Open air far above the map: nothing to hit on the way up.
            var from = new Vector3(0f, 200f, 0f);
            foreach (var kind in AllMissiles)
            {
                var missile = Fire(kind, cache, from);
                // Well past the fireball's old 0.12 s launch pulse.
                for (int i = 0; i < 30; i++)
                {
                    camGo.transform.position = missile.transform.position;
                    yield return null;
                }
                Vector3 last = missile.transform.position;
                Assert.That(last.y, Is.GreaterThan(from.y + 3f));
                Assert.IsTrue(LitNear(last), $"{kind}: the light must travel along");
                Object.Destroy(missile);
                yield return null;
                yield return null;
                Assert.IsFalse(LitNear(last), $"{kind}: destroyed, the light goes out");

                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.transform.position = from + Vector3.up * 5f;
                wall.transform.localScale = new Vector3(4f, 1f, 4f);
                Physics.SyncTransforms();
                camGo.transform.position = wall.transform.position;
                missile = Fire(kind, cache, from);
                var carried = missile.GetComponent<ProjectileLight>();
                for (int i = 0; i < 120 && carried.HandleForTest > 0; i++)
                    yield return null;
                Assert.AreEqual(0, carried.HandleForTest, $"{kind} must hit the wall");
                yield return null;
                Vector3 hit = missile.transform.position;
                Assert.IsTrue(LitNear(hit), $"{kind}: impact flash");
                for (int i = 0; i < 60; i++) yield return null;
                Assert.IsFalse(LitNear(hit), $"{kind}: the flash must expire");
                if (missile != null) Object.Destroy(missile);
                Object.Destroy(wall);
                yield return null;
            }
        }

        static bool LitNear(Vector3 position)
        {
            foreach (var light in Object.FindObjectsByType<Light>(
                         FindObjectsSortMode.None))
                if (light.enabled &&
                    Vector3.Distance(light.transform.position, position) < 1f)
                    return true;
            return false;
        }

        [UnityTest]
        public IEnumerator Muzzle_pulse_does_not_change_ammo_or_hp()
        {
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = 1f / 60f;

            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            for (int i = 0; i < 90; i++) yield return null;

            var player = GameObject.Find("Player");
            Assert.IsNotNull(player);
            var weapons = player.GetComponent<PlayerWeapons>();
            var health = player.GetComponent<PlayerHealth>();
            Assert.IsNotNull(weapons);
            Assert.IsNotNull(health);

            var gfx = GraphicsModeController.Ensure();
            yield return GraphicsApplyWait.Apply(gfx, GraphicsMode.Enhanced);

            int ammo = weapons.Ammo.Get(AmmoType.Bullets);
            int hp = health.Health;
            weapons.FireOnceForTest();
            yield return null;

            Assert.AreEqual(ammo - 1, weapons.Ammo.Get(AmmoType.Bullets));
            Assert.AreEqual(hp, health.Health);

            var sys = Object.FindFirstObjectByType<EnhancedLightSystem>();
            Assert.IsNotNull(sys);
            Assert.That(sys.RequestCount, Is.GreaterThan(0));
        }
    }
}
