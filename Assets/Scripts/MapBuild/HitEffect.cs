using UnityEngine;
using Doom.Game;
using Doom.MapBuild.Rendering;

namespace Doom.MapBuild
{
    /// Short-lived billboard effect: a frame sequence of a single sprite
    /// (PUFF A->D, BLUD C->A), then Destroy. Frames/tics come from info.c.
    public sealed class HitEffect : MonoBehaviour
    {
        SpriteBillboard billboard;
        int[] frames;
        float[] secs;
        int idx;
        float left;

        public static void SpawnPuff(SpriteCache cache, float worldScale, Vector3 pos, Vector3 normal) =>
            SpawnPuff(cache, worldScale, pos, normal, melee: false);

        /// <paramref name="melee"/>: P_SpawnPuff at MELEERANGE starts on PUFF C (S_PUFF3).
        public static void SpawnPuff(SpriteCache cache, float worldScale, Vector3 pos, Vector3 normal, bool melee)
        {
            // Nudge slightly off the surface toward the shooter so it doesn't sink into the wall.
            Vector3 fxPos = pos + normal * 0.05f;
            int[] frames = HitEffectRules.PuffFrames(melee);
            var tics = new int[frames.Length];
            for (int i = 0; i < tics.Length; i++) tics[i] = 4;
            Spawn(cache, worldScale, fxPos, "PUFF", frames, tics);

            var profile = GraphicsModeController.Instance != null
                ? GraphicsModeController.Instance.ActiveProfile
                : GraphicsProfile.Classic;
            if (profile.Particles)
                ParticleEffectPool.Instance?.Pulse(EffectKind.Puff, fxPos, worldScale);
            if (profile.Decals)
            {
                Texture2D tex = null;
                if (cache != null)
                {
                    var sm = cache.Get("PUFF", 0, 0);
                    if (sm.IsValid) tex = sm.Material.mainTexture as Texture2D;
                }
                DecalEffectPool.Instance?.Spawn(EffectKind.Puff, pos, normal, tex, worldScale);
            }
        }

        public static void SpawnBlood(SpriteCache cache, float worldScale, Vector3 pos)
        {
            SpawnBlood(cache, worldScale, pos, normal: null);
        }

        /// <paramref name="damage"/>: P_SpawnBlood starts on B for 9–12 and on A below 9.
        public static void SpawnBlood(SpriteCache cache, float worldScale, Vector3 pos, int damage)
        {
            SpawnBlood(cache, worldScale, pos, normal: null, damage: damage);
        }

        public static void SpawnBlood(SpriteCache cache, float worldScale, Vector3 pos, Vector3? normal) =>
            SpawnBlood(cache, worldScale, pos, normal, damage: 13);

        public static void SpawnBlood(SpriteCache cache, float worldScale, Vector3 pos, Vector3? normal, int damage)
        {
            int[] frames = HitEffectRules.BloodFrames(damage);
            var tics = new int[frames.Length];
            for (int i = 0; i < tics.Length; i++) tics[i] = 8;
            Spawn(cache, worldScale, pos, "BLUD", frames, tics);

            var profile = GraphicsModeController.Instance != null
                ? GraphicsModeController.Instance.ActiveProfile
                : GraphicsProfile.Classic;
            if (profile.Particles)
                ParticleEffectPool.Instance?.Pulse(EffectKind.Blood, pos, worldScale);
            if (profile.Decals && normal.HasValue)
            {
                Texture2D tex = null;
                if (cache != null)
                {
                    var sm = cache.Get("BLUD", 2, 0);
                    if (sm.IsValid) tex = sm.Material.mainTexture as Texture2D;
                }
                DecalEffectPool.Instance?.Spawn(EffectKind.Blood, pos, normal.Value, tex, worldScale);
            }
        }

        /// EV_Teleport's MT_TFOG: TFOG A B A B C … J at 6 tics, at the spot the
        /// thing left and 20 units ahead of the landing.
        public static void SpawnTeleportFog(SpriteCache cache, float worldScale, Vector3 pos)
        {
            if (cache == null) return;
            int[] frames = HitEffectRules.TeleportFogFrames;
            var tics = new int[frames.Length];
            for (int i = 0; i < tics.Length; i++) tics[i] = HitEffectRules.TeleportFogTics;
            Spawn(cache, worldScale, pos, "TFOG", frames, tics);
        }

        static void Spawn(SpriteCache cache, float worldScale, Vector3 pos,
                          string sprite, int[] frames, int[] tics)
        {
            var go = new GameObject($"FX_{sprite}", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.position = pos;
            var bb = go.AddComponent<SpriteBillboard>();
            bb.Init(cache, sprite, frames[0], worldScale,
                    doomAngleDeg: 0f, spawnCeiling: false, ceilingY: 0f);
            bb.SetStaticFrame(frames[0]); // no rotation selection

            var fx = go.AddComponent<HitEffect>();
            fx.billboard = bb;
            fx.frames = frames;
            fx.secs = new float[tics.Length];
            for (int i = 0; i < tics.Length; i++) fx.secs[i] = tics[i] / 35f;
            fx.idx = 0;
            fx.left = fx.secs[0];
        }

        void Update()
        {
            left -= Time.deltaTime;
            if (left > 0f) return;
            idx++;
            if (idx >= frames.Length) { Destroy(gameObject); return; }
            billboard.SetStaticFrame(frames[idx]);
            left = secs[idx];
        }
    }
}
