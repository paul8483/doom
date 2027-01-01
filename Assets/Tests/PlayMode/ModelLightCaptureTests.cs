using System.Collections;
using System.IO;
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
    /// Gate capture for dynamic light on the 3D models: a real E1M2 zombieman
    /// beside a floor lamp, shot at several _DynamicLight strengths with time
    /// frozen, so only the light differs between the PNGs. Run by name.
    /// Output: Logs/model-light-gate/
    public class ModelLightCaptureTests
    {
        const float Scale = 1f / 32f;
        const string ModelShader = "Doom/ExperimentalPickupUnlit";
        static readonly float[] Strengths = { 0f, 1.5f };

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            Time.captureDeltaTime = 0f;
            LogAssert.ignoreFailingMessages = false;
            MapLoader.MapNameOverride = null;
        }

        [UnityTest, Explicit]
        public IEnumerator Capture_zombie_near_lamp()
        {
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = 1f / 60f;
            MapLoader.MapNameOverride = "E1M2";
            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            for (int i = 0; i < 90; i++) yield return null;
            yield return GraphicsApplyWait.Apply(
                GraphicsModeController.Ensure(), GraphicsMode.Enhanced);
            foreach (var model in Object.FindObjectsByType<EnhancedPresentationModel>(
                         FindObjectsSortMode.None))
                model.SetEnhancedForTest(true);
            yield return null;

            var spot = new Vector3(736f * Scale, 0f, 128f * Scale);
            MonsterController zombie = null;
            float best = 1.5f;
            foreach (var m in Object.FindObjectsByType<MonsterController>(
                         FindObjectsSortMode.None))
            {
                Vector3 d = m.transform.position - spot;
                d.y = 0f;
                if (d.magnitude < best) { best = d.magnitude; zombie = m; }
            }
            Assert.IsNotNull(zombie, "E1M2 zombie by the lamp");

            var pc = Object.FindFirstObjectByType<PlayerController>();
            if (pc != null) pc.enabled = false;
            Time.timeScale = 0f;

            var bounds = new Bounds();
            bool started = false;
            foreach (var r in zombie.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r.sharedMaterial == null ||
                    r.sharedMaterial.shader.name != ModelShader) continue;
                if (!started) { bounds = r.bounds; started = true; }
                else bounds.Encapsulate(r.bounds);
            }
            Assert.IsTrue(started, "the zombie must be on its 3D model");

            var lights = Object.FindFirstObjectByType<EnhancedLightSystem>();
            var cam = Camera.main;
            cam.fieldOfView = 50f;
            Vector3 c = bounds.center;

            var side = new Vector3(-2.2f, 0.25f, 0.9f);
            var level = new Vector3(-2.3f, 0.25f, -0.2f);
            yield return Shoot(cam, c, side, "lamp-side");
            // The lamp's own model carries its light inside: must not burn out.
            yield return Shoot(cam, new Vector3(728f * Scale, c.y, 184f * Scale),
                               new Vector3(-1.6f, 0.2f, -1.6f), "lamp-itself");

            // A real imp fireball in flight, first with its carried light
            // released (how it used to fly), then with it.
            var loader = Object.FindFirstObjectByType<MapLoader>();
            Assert.IsTrue(MonsterTable.TryGet(3001, out var imp));
            Vector3 ballAt = c + new Vector3(-0.7f, 0.3f, -0.9f);
            Projectile.Launch(loader.Sprites, imp, Scale, new DoomRandom(),
                              ballAt, ballAt + Vector3.left);
            var ball = Object.FindFirstObjectByType<Projectile>();
            ball.GetComponent<ExperimentalProjectileModel>()?.SetEnhancedForTest(true);
            yield return Shoot(cam, c, level, "flight-lit");
            lights.Release(ball.GetComponent<ProjectileLight>().HandleForTest);
            yield return Shoot(cam, c, level, "flight-dark");
            Object.Destroy(ball.gameObject);

            yield return null;
            PlayerRocketProjectile.Launch(loader.Sprites, Scale, new DoomRandom(),
                                          ballAt, Vector3.left, null);
            yield return Shoot(cam, c, level, "rocket");
            Object.Destroy(Object.FindFirstObjectByType<PlayerRocketProjectile>().gameObject);
            yield return null;
            PlayerPlasmaProjectile.Launch(loader.Sprites, Scale, new DoomRandom(),
                                          ballAt, Vector3.left, null);
            yield return Shoot(cam, c, level, "plasma");
            Object.Destroy(Object.FindFirstObjectByType<PlayerPlasmaProjectile>().gameObject);
            yield return null;
            PlayerBfgProjectile.Launch(loader.Sprites, Scale, new DoomRandom(),
                                       ballAt, Vector3.left, null);
            yield return Shoot(cam, c, level, "bfg");
            Object.Destroy(Object.FindFirstObjectByType<PlayerBfgProjectile>().gameObject);
            yield return null;

            lights.PulseProjectileImpact(c + new Vector3(-0.9f, 0.3f, -0.5f), Scale);
            yield return Shoot(cam, c, level, "fireball");

            // Let the fireball's pulse expire with the monsters held still.
            foreach (var m in Object.FindObjectsByType<MonsterController>(
                         FindObjectsSortMode.None))
                m.enabled = false;
            Time.timeScale = 1f;
            for (int i = 0; i < 40; i++) yield return null;
            Time.timeScale = 0f;

            lights.PulseExplosion(c + new Vector3(-1.8f, -0.4f, -0.6f), Scale);
            yield return Shoot(cam, c, level, "explosion");
        }

        /// The E1M2 candle at the player's distance, for its own gate.
        [UnityTest, Explicit]
        public IEnumerator Capture_candle()
        {
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = 1f / 60f;
            MapLoader.MapNameOverride = "E1M2";
            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            for (int i = 0; i < 90; i++) yield return null;
            yield return GraphicsApplyWait.Apply(
                GraphicsModeController.Ensure(), GraphicsMode.Enhanced);
            var candle = Object.FindFirstObjectByType<ExperimentalStaticFireModel>();
            candle.SetEnhancedForTest(true);
            var pc = Object.FindFirstObjectByType<PlayerController>();
            if (pc != null) pc.enabled = false;
            Time.timeScale = 0f;
            var cam = Camera.main;
            cam.fieldOfView = 40f;
            Vector3 at = candle.transform.position + Vector3.up * 0.3f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 back = Quaternion.Euler(0f, 45f + 90f * i, 0f) * Vector3.back;
                yield return Shoot(cam, at, back * 1.3f + Vector3.up * 0.8f, $"candle{i}");
            }
        }

        /// Every torch stand on E1M5, the one E1 map with all six.
        [UnityTest, Explicit]
        public IEnumerator Capture_torch_stands()
        {
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = 1f / 60f;
            MapLoader.MapNameOverride = "E1M5";
            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            for (int i = 0; i < 90; i++) yield return null;
            yield return GraphicsApplyWait.Apply(
                GraphicsModeController.Ensure(), GraphicsMode.Enhanced);
            var pc = Object.FindFirstObjectByType<PlayerController>();
            if (pc != null) pc.enabled = false;
            Time.timeScale = 0f;
            var cam = Camera.main;
            cam.fieldOfView = 40f;
            var torches = Object.FindObjectsByType<ExperimentalTorchModel>(
                FindObjectsSortMode.InstanceID);
            foreach (var torch in torches) torch.SetEnhancedForTest(true);
            foreach (var torch in torches)
            {
                // The short ones stand in a ring: hide the neighbours.
                foreach (var other in torches)
                    other.transform.localScale =
                        other == torch ? Vector3.one : Vector3.one * 0.001f;
                string name = null;
                Transform mesh = null;
                foreach (var f in torch.GetComponentsInChildren<MeshFilter>(true))
                {
                    var t = f.GetComponent<Renderer>().sharedMaterial.mainTexture;
                    if (t == null || !t.name.EndsWith("_stand_mesh_albedo")) continue;
                    name = t.name.Substring(0, 4);
                    mesh = f.transform;
                }
                Assert.IsNotNull(name, "torch without a generated stand");
                bool tall = name[0] == 'T';
                Vector3 at = torch.transform.position + Vector3.up * (tall ? 1.2f : 0.6f);
                Vector3 front = mesh.parent.rotation * Vector3.forward;
                front.y = 0f;
                for (int i = 0; i < 4; i++)
                    yield return Shoot(cam, at,
                        Quaternion.Euler(0f, 90f * i - 25f, 0f) * front.normalized
                        * (tall ? 2.2f : 1.8f) + Vector3.up * 0.4f, $"torch-{name}{i}");
            }
        }

        /// The E1M2 blue key: the sprite, then the mesh all round, lamp on/off.
        [UnityTest, Explicit]
        public IEnumerator Capture_blue_key()
        {
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = 1f / 60f;
            MapLoader.MapNameOverride = "E1M2";
            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            for (int i = 0; i < 90; i++) yield return null;
            yield return GraphicsApplyWait.Apply(
                GraphicsModeController.Ensure(), GraphicsMode.Enhanced);
            var spot = new Vector2(1504f * Scale, -960f * Scale);
            ExperimentalPickupModel key = null;
            foreach (var m in Object.FindObjectsByType<ExperimentalPickupModel>(
                         FindObjectsSortMode.None))
            {
                var p = new Vector2(m.transform.position.x, m.transform.position.z);
                if ((p - spot).magnitude < 0.1f) key = m;
            }
            Assert.IsNotNull(key, "E1M2 blue key");
            var pc = Object.FindFirstObjectByType<PlayerController>();
            if (pc != null) pc.enabled = false;
            Time.timeScale = 0f;
            var cam = Camera.main;
            cam.fieldOfView = 40f;
            Vector3 at = key.transform.position + Vector3.up * 0.33f;
            Transform mesh = key.transform.Find("Enhanced3DModel");
            var view = new Vector3(0f, 0.35f, 1.5f);
            key.SetEnhancedForTest(false);
            yield return Shoot(cam, at, view, "key-sprite");
            key.SetEnhancedForTest(true);
            mesh.rotation = Quaternion.identity;
            for (int i = 0; i < 4; i++)
            {
                yield return Shoot(cam, at,
                    Quaternion.Euler(0f, 90f * i - 25f, 0f) * view, $"key{i}");
            }
            foreach (var r in mesh.GetComponentsInChildren<Renderer>())
                foreach (var m in r.sharedMaterials)
                    m.SetFloat("_Blink", 1f - m.GetFloat("_Blink"));
            yield return Shoot(cam, at,
                Quaternion.Euler(0f, -25f, 0f) * view, "key-blink");

            // The other two on the same spot, by the same light.
            key.gameObject.SetActive(false);
            foreach (int num in new[] { 13, 6 })
            {
                var go = new GameObject("Key" + num, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.position = key.transform.position;
                var model = ExperimentalPickupModel.TryAttach(go, num, Scale, null);
                Transform root = go.transform.Find("Enhanced3DModel");
                yield return null; // its first Update applies the saved settings
                foreach (float dark in new[] { 0f, 1f })
                {
                    model.SetEnhancedForTest(true);
                    root.rotation = Quaternion.identity;
                    foreach (var r in root.GetComponentsInChildren<Renderer>())
                        foreach (var m in r.sharedMaterials)
                            m.SetFloat("_Blink", 1f - dark);
                    yield return Shoot(cam, at,
                        Quaternion.Euler(0f, -25f, 0f) * view, $"key{num}-{(dark > 0f ? "dark" : "lit")}");
                }
                yield return Shoot(cam, at,
                    Quaternion.Euler(0f, 155f, 0f) * view, $"key{num}-back");
                Object.Destroy(go);
            }
        }

        /// One pickup for its own gate: the sprite, then the mesh all round.
        [UnityTest, Explicit]
        public IEnumerator Capture_health_bonus() =>
            CapturePickup("E1M1", "BON1A0", "flask", 0.2f, new Vector3(0f, 0.45f, 0.95f));

        [UnityTest, Explicit]
        public IEnumerator Capture_soulsphere() =>
            CapturePickup("E1M2", "SOULA0", "soul", 0.39f, new Vector3(0f, 0.35f, 1.7f));

        [UnityTest, Explicit]
        public IEnumerator Capture_floor_lamp() =>
            CapturePickup("E1M2", "COLUA0", "lamp", 0.8f, new Vector3(0f, 0.35f, 2.6f));

        [UnityTest, Explicit]
        public IEnumerator Capture_cell() =>
            CapturePickup("E1M7", "CELLA0", "cell", 0.15f, new Vector3(0f, 0.45f, 1.0f));

        [UnityTest, Explicit]
        public IEnumerator Capture_backpack() =>
            CapturePickup("E1M5", "BPAKA0", "backpack", 0.47f, new Vector3(0f, 0.6f, 2f));

        [UnityTest, Explicit]
        public IEnumerator Capture_suit() =>
            CapturePickup("E1M9", "SUITA0", "suit", 0.8f, new Vector3(0f, 0.8f, 2.9f));

        [UnityTest, Explicit]
        public IEnumerator Capture_megaarmor() =>
            CapturePickup("E1M7", "ARM2A0", "arm2", 0.4f, new Vector3(0f, 0.6f, 1.9f));

        [UnityTest, Explicit]
        public IEnumerator Capture_blursphere() =>
            CapturePickup("E1M3", "PINSA0", "pins", 0.47f, new Vector3(0f, 0.35f, 2f));

        [UnityTest, Explicit]
        public IEnumerator Capture_berserk() =>
            CapturePickup("E1M6", "PSTRA0", "pstr", 0.3f, new Vector3(0f, 0.5f, 1.6f));

        [UnityTest, Explicit]
        public IEnumerator Capture_computer_map() =>
            CapturePickup("E1M2", "PMAPA0", "pmap", 0.44f, new Vector3(0f, 0.35f, 1.9f));

        [UnityTest, Explicit]
        public IEnumerator Capture_clip() =>
            CapturePickup("E1M1", "CLIPA0", "clip", 0.17f, new Vector3(0f, 0.35f, 0.9f));

        [UnityTest, Explicit]
        public IEnumerator Capture_ammo_box() =>
            CapturePickup("E1M3", "AMMOA0", "ammo", 0.24f, new Vector3(0f, 0.5f, 1.3f));

        [UnityTest, Explicit]
        public IEnumerator Capture_shells() =>
            CapturePickup("E1M1", "SHELA0", "shells", 0.15f, new Vector3(0f, 0.4f, 0.9f));

        [UnityTest, Explicit]
        public IEnumerator Capture_rocket() =>
            CapturePickup("E1M1", "ROCKA0", "rocket", 0.38f, new Vector3(0f, 0.45f, 1.6f));

        [UnityTest, Explicit]
        public IEnumerator Capture_saw() =>
            CapturePickup("E1M1", "CSAWA0", "saw", 0.2f, new Vector3(0f, 0.4f, 1.9f));

        [UnityTest, Explicit]
        public IEnumerator Capture_techno_pillar_low() =>
            CapturePickup("E1M2", "ELECA0", "eleclow", 1.0f, new Vector3(0f, 0.3f, 2.4f));

        [UnityTest, Explicit]
        public IEnumerator Capture_techno_pillar_high() =>
            CapturePickup("E1M2", "ELECA0", "elechigh", 2.6f, new Vector3(0f, -0.4f, 2.6f));

        static IEnumerator CapturePickup(
            string map, string lump, string label, float up, Vector3 view)
        {
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = 1f / 60f;
            MapLoader.MapNameOverride = map;
            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            for (int i = 0; i < 90; i++) yield return null;
            yield return GraphicsApplyWait.Apply(
                GraphicsModeController.Ensure(), GraphicsMode.Enhanced);
            ExperimentalPickupModel flask = null;
            foreach (var m in Object.FindObjectsByType<ExperimentalPickupModel>(
                         FindObjectsSortMode.InstanceID))
                foreach (var f in m.GetComponentsInChildren<MeshFilter>(true))
                    if (flask == null && f.gameObject != m.gameObject &&
                        f.GetComponent<Renderer>().sharedMaterial.mainTexture is Texture t &&
                        t.name == lump + "_albedo")
                        flask = m;
            Assert.IsNotNull(flask, map + " " + lump);
            var pc = Object.FindFirstObjectByType<PlayerController>();
            if (pc != null) pc.enabled = false;
            Time.timeScale = 0f;
            var cam = Camera.main;
            cam.fieldOfView = 40f;
            Vector3 at = flask.transform.position + Vector3.up * up;
            Transform mesh = flask.transform.Find("Enhanced3DModel");
            flask.SetEnhancedForTest(false);
            yield return Shoot(cam, at, view, label + "-sprite");
            flask.SetEnhancedForTest(true);
            mesh.rotation = Quaternion.identity;
            for (int i = 0; i < 4; i++)
                yield return Shoot(cam, at,
                    Quaternion.Euler(0f, 90f * i - 25f, 0f) * view, $"{label}{i}");
            yield return Shoot(cam, at, view * 2.5f, label + "-far");
        }

        /// The demon and the spectre side by side at the E1M5 start: every live
        /// frame from the front quarter, then frame A all round.
        [UnityTest, Explicit]
        public IEnumerator Capture_demon_and_spectre()
        {
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = 1f / 60f;
            MapLoader.MapNameOverride = "E1M5";
            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            for (int i = 0; i < 90; i++) yield return null;
            yield return GraphicsApplyWait.Apply(
                GraphicsModeController.Ensure(), GraphicsMode.Enhanced);
            var pc = Object.FindFirstObjectByType<PlayerController>();
            pc.enabled = false;
            Vector3 ahead = pc.transform.forward;
            Physics.Raycast(pc.transform.position + ahead * 2.5f, Vector3.down, out var floor);
            Vector3 at = floor.point;
            Vector3 right = Vector3.Cross(Vector3.up, ahead);
            var models = new ExperimentalMonsterModel[2];
            for (int k = 0; k < 2; k++)
            {
                var go = new GameObject("Demon" + k, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.position = at + right * (k == 0 ? -0.95f : 0.95f);
                models[k] = ExperimentalMonsterModel.TryAttach(
                    go, "SARG", Scale, go.AddComponent<SpriteBillboard>(), k == 1);
                Assert.IsNotNull(models[k]);
            }
            yield return null;
            foreach (var m in models) m.SetEnhancedForTest(true);
            Time.timeScale = 0f;
            var cam = Camera.main;
            cam.fieldOfView = 55f;
            float toCamera = Mathf.Atan2(-ahead.z, -ahead.x) * Mathf.Rad2Deg;
            Vector3 look = at + Vector3.up * 0.85f;
            Vector3 view = -ahead * 3.2f + Vector3.up * 0.5f;
            for (int f = 0; f < 8; f++)
            {
                foreach (var m in models)
                {
                    m.NotifyFrame(f);
                    m.ReseedPose(toCamera + 25f);
                }
                yield return Shoot(cam, look, view, $"sarg-frame{f}");
            }
            for (int i = 0; i < 4; i++)
            {
                foreach (var m in models)
                {
                    m.NotifyFrame(0);
                    m.ReseedPose(toCamera + 90f * i);
                }
                yield return Shoot(cam, look, view, $"sarg-yaw{i}");
            }
        }

        /// Every live frame of the other four monsters, front and back:
        /// the texture audit after the demon rebuild (2026-12-29).
        [UnityTest, Explicit]
        public IEnumerator Capture_monster_roster()
        {
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = 1f / 60f;
            MapLoader.MapNameOverride = "E1M5";
            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            for (int i = 0; i < 90; i++) yield return null;
            yield return GraphicsApplyWait.Apply(
                GraphicsModeController.Ensure(), GraphicsMode.Enhanced);
            var pc = Object.FindFirstObjectByType<PlayerController>();
            pc.enabled = false;
            Vector3 ahead = pc.transform.forward;
            Physics.Raycast(pc.transform.position + ahead * 2.5f, Vector3.down, out var floor);
            Vector3 at = floor.point;
            Time.timeScale = 0f;
            var cam = Camera.main;
            cam.fieldOfView = 45f;
            float toCamera = Mathf.Atan2(-ahead.z, -ahead.x) * Mathf.Rad2Deg;
            foreach (string sprite in new[] { "POSS", "SPOS", "TROO", "BOSS" })
            {
                var go = new GameObject(sprite, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.position = at;
                var model = ExperimentalMonsterModel.TryAttach(
                    go, sprite, Scale, go.AddComponent<SpriteBillboard>());
                Assert.IsNotNull(model);
                yield return null;
                model.SetEnhancedForTest(true);
                int live = sprite == "POSS" || sprite == "SPOS" ? 7 : 8;
                Vector3 look = at + Vector3.up * (sprite == "BOSS" ? 1.1f : 0.9f);
                Vector3 view = -ahead * (sprite == "BOSS" ? 3.4f : 2.8f) + Vector3.up * 0.4f;
                for (int f = 0; f < live; f++)
                    for (int back = 0; back < 2; back++)
                    {
                        model.NotifyFrame(f);
                        model.ReseedPose(toCamera + 180f * back);
                        yield return Shoot(cam, look, view, $"roster-{sprite}{f}{back}");
                    }
                Object.Destroy(go);
                yield return null;
            }
        }

        /// The sergeant's and baron's corpses from above, as the player sees
        /// them, from four sides.
        [UnityTest, Explicit]
        public IEnumerator Capture_corpses()
        {
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = 1f / 60f;
            MapLoader.MapNameOverride = "E1M5";
            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            for (int i = 0; i < 90; i++) yield return null;
            yield return GraphicsApplyWait.Apply(
                GraphicsModeController.Ensure(), GraphicsMode.Enhanced);
            var pc = Object.FindFirstObjectByType<PlayerController>();
            pc.enabled = false;
            Vector3 ahead = pc.transform.forward;
            Physics.Raycast(pc.transform.position + ahead * 2.5f, Vector3.down, out var floor);
            var cam = Camera.main;
            cam.fieldOfView = 55f;
            float toCamera = Mathf.Atan2(-ahead.z, -ahead.x) * Mathf.Rad2Deg;
            foreach (var (sprite, frame, back) in new[] { ("SPOS", 11, 1.3f), ("BOSS", 14, 2.4f) })
                for (int q = 0; q < 4; q++)
                {
                    var go = new GameObject(sprite, typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.position = floor.point;
                    var bb = go.AddComponent<SpriteBillboard>();
                    bb.SetDoomAngle(toCamera + 90f * q);
                    var model = ExperimentalMonsterModel.TryAttach(go, sprite, Scale, bb);
                    Assert.IsNotNull(model);
                    yield return null;
                    model.SetEnhancedForTest(true);
                    model.NotifyFrame(frame);
                    yield return null;
                    // The clamp may have slid the body off the thing's point.
                    Vector3 body = go.transform.Find("Enhanced3DMonster").position;
                    yield return Shoot(cam, body + Vector3.up * 0.15f,
                        -ahead * back + Vector3.up * (q % 2 == 0 ? 1.3f : 0.5f), $"corpse-{sprite}-{q}");
                    Object.Destroy(go);
                    yield return null;
                }
        }

        /// One E1M1 barrel from the hit to the last flame, a shot every 2 tics.
        [UnityTest, Explicit]
        public IEnumerator Capture_barrel_explosion()
        {
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = 1f / 60f;
            MapLoader.MapNameOverride = "E1M1";
            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            for (int i = 0; i < 90; i++) yield return null;
            yield return GraphicsApplyWait.Apply(
                GraphicsModeController.Ensure(), GraphicsMode.Enhanced);
            var pc = Object.FindFirstObjectByType<PlayerController>();
            if (pc != null) pc.enabled = false;
            var barrel = Object.FindFirstObjectByType<BarrelExplosion>();
            barrel.GetComponent<ExperimentalPickupModel>().SetEnhancedForTest(true);
            var cam = Camera.main;
            cam.fieldOfView = 50f;
            Vector3 look = barrel.transform.position + Vector3.up * 0.9f;
            Vector3 view = Vector3.zero;
            float best = 0f;
            for (int a = 0; a < 360; a += 30)
            {
                Vector3 dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                float free = Physics.Raycast(look + dir * 0.5f, dir, out var hit, 6f)
                    ? hit.distance : 6f;
                if (free > best) { best = free; view = dir * Mathf.Min(4.2f, free); }
            }
            cam.transform.position = look + view + Vector3.up * 0.2f;
            cam.transform.LookAt(look);
            string outDir = Path.GetFullPath(Path.Combine(
                Application.dataPath, "..", "Logs", "barrel-gate"));
            Directory.CreateDirectory(outDir);
            yield return null;
            Time.captureDeltaTime = 1f / 35f;
            barrel.Begin(DamageSource.Player());
            var shots = cam.gameObject.AddComponent<LateShots>();
            shots.Dir = outDir;
            for (int tic = 0; tic < 30; tic++) yield return null;
            Object.Destroy(shots);
        }

        /// Shoots after every other LateUpdate, so a sprite handed over in this
        /// frame's Update is already placed: what the player sees.
        [DefaultExecutionOrder(10000)]
        sealed class LateShots : MonoBehaviour
        {
            public string Dir;
            int tic;

            void LateUpdate()
            {
                var cam = GetComponent<Camera>();
                var rt = new RenderTexture(420, 420, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(420, 420, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 420, 420), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(Dir, $"tic{tic++:00}.png"), tex.EncodeToPNG());
                cam.targetTexture = null;
                RenderTexture.active = null;
                Destroy(tex);
                rt.Release();
                Destroy(rt);
            }
        }

        static IEnumerator Shoot(Camera cam, Vector3 target, Vector3 offset, string name)
        {
            cam.transform.position = target + offset;
            cam.transform.LookAt(target);
            yield return null;
            yield return null;
            string dir = Path.GetFullPath(Path.Combine(
                Application.dataPath, "..", "Logs", "model-light-gate"));
            Directory.CreateDirectory(dir);
            foreach (float s in Strengths)
            {
                foreach (var r in Object.FindObjectsByType<Renderer>(
                             FindObjectsSortMode.None))
                    foreach (var m in r.sharedMaterials)
                        if (m != null && m.shader.name == ModelShader)
                            m.SetFloat("_DynamicLight", s);
                var rt = new RenderTexture(560, 560, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(560, 560, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 560, 560), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(dir,
                    $"{name}-{Mathf.RoundToInt(s * 100f)}.png"), tex.EncodeToPNG());
                cam.targetTexture = null;
                RenderTexture.active = null;
                Object.Destroy(tex);
                rt.Release();
                Object.Destroy(rt);
            }
        }
    }
}
