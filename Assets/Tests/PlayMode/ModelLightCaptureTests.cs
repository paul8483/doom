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
