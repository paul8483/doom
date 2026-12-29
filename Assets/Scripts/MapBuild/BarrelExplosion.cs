using UnityEngine;
using Doom.Game;
using Doom.MapBuild.Rendering;
using Doom.Things;

namespace Doom.MapBuild
{
    /// Barrel death, wired by ThingSpawner for doomednum 2035; EnemyHealth calls
    /// Begin on the lethal hit. Classic runs info.c as is: BEXP A–E, DSBAREXP,
    /// P_RadiusAttack on frame D. Enhanced keeps the damage on the same tic but
    /// swells the intact barrel and bursts it faster: BEXP A/B are a whole barrel
    /// at sprite size, which reads as the bigger 3D barrel shrinking.
    public sealed class BarrelExplosion : MonoBehaviour
    {
        SpriteBillboard billboard;
        CapsuleCollider capsule;
        float worldScale;
        SoundSystem sound;
        ExperimentalPickupModel model;
        DamageSource blastSource;
        bool started, enhanced, screamed, exploded;
        float tics;
        int shown = -1;
        float sizeRatio = 1f; // 3D barrel height against the sprite's

        const float BarrelPatchHeight = 32f;

        public void Init(SpriteBillboard billboard, CapsuleCollider capsule,
                         SpriteCache cache, float worldScale, SoundSystem sound)
        {
            this.billboard = billboard;
            this.capsule = capsule;
            this.worldScale = worldScale;
            this.sound = sound;
            enabled = false;
        }

        /// Start explode sequence. <paramref name="source"/> is who shot the barrel
        /// (vanilla mo->target) for splash attribution / infighting.
        public void Begin(DamageSource source)
        {
            if (started) return;
            started = true;
            blastSource = source;

            if (capsule != null) capsule.enabled = false;

            var id = GetComponent<MapThingIdentity>();
            if (id != null)
                WorldStateRegistry.Instance?.UnregisterMapThing(id.MapThingIndex);

            var idle = GetComponent<PickupAnimator>();
            if (idle != null) Destroy(idle);

            model = GetComponent<ExperimentalPickupModel>();
            bool mesh = model != null && model.ModelVisible;
            var graphics = GraphicsModeController.Instance;
            enhanced = mesh || (graphics != null &&
                graphics.ActiveProfile.Mode == GraphicsMode.Enhanced);
            if (mesh)
                sizeRatio = model.ModelHeight / (BarrelPatchHeight * worldScale);

            enabled = true;
            Present();
        }

        void Update()
        {
            tics += Time.deltaTime * 35f;
            Present();
        }

        void Present()
        {
            int[] frames = enhanced ? BarrelRules.BurstFrames : BarrelRules.ExplodeFrames;
            int[] lengths = enhanced ? BarrelRules.BurstTics : BarrelRules.ExplodeTics;
            float t = enhanced ? tics - BarrelRules.SwellTics : tics;

            if (!screamed && (enhanced ? t >= 0f : tics >= BarrelRules.ScreamTic))
            {
                screamed = true;
                sound?.PlayAt(BarrelRules.ExplodeSound, transform.position);
            }
            // Fixed tic, so a chain of barrels ripples instead of detonating in
            // one frame and the player has the vanilla moment to step back.
            if (tics >= BarrelRules.BlastTic) Blast();

            if (t < 0f)
            {
                float k = tics / BarrelRules.SwellTics;
                float grow = k * k;
                model?.SetSwell(grow, grow);
                if (billboard != null) billboard.VisualScale = 1f + 0.22f * grow;
                return;
            }

            int i = 0;
            float into = t;
            while (i < frames.Length && into >= lengths[i]) into -= lengths[i++];
            if (i >= frames.Length)
            {
                Blast(); // never lose the blast if the sequence is cut short
                Destroy(gameObject);
                return;
            }
            Show(i, frames[i]);
            if (enhanced && billboard != null)
                billboard.VisualScale = sizeRatio * BurstScale(i, into / lengths[i]);
        }

        /// Each frame keeps growing, fast at first: C out of the swollen barrel,
        /// D the fireball, E thinning out.
        static float BurstScale(int i, float k)
        {
            float ease = 1f - (1f - k) * (1f - k);
            return i == 0 ? Mathf.Lerp(1.12f, 1.3f, ease)
                : i == 1 ? Mathf.Lerp(1.05f, 1.4f, ease)
                : Mathf.Lerp(1.36f, 1.55f, ease);
        }

        void Show(int i, int frame)
        {
            if (i == shown) return;
            bool first = shown < 0;
            shown = i;
            if (!first)
            {
                billboard?.SetStaticFrame(frame);
                return;
            }
            // The 3D presentation is the intact barrel only; BEXP is an effect
            // and renders through the generic sprite pipeline.
            model?.RevertToBillboard();
            if (billboard != null)
            {
                billboard.SetPickupUpscale(false);
                billboard.SetSprite(BarrelRules.ExplodeSprite, frame);
                if (enhanced) billboard.SetEmission(1f);
            }
            if (!enhanced) return;
            Vector3 centre = Centre();
            EnhancedLightSystem.Instance?.PulseBarrel(centre, worldScale);
            var particles = ParticleEffectPool.Instance;
            particles?.Pulse(EffectKind.BarrelSparks, centre, worldScale);
            particles?.Pulse(EffectKind.BarrelDebris, centre, worldScale);
        }

        // Mid-height (vanilla mobj z + height/2 approx).
        Vector3 Centre() => transform.position + Vector3.up *
            (capsule != null ? capsule.height * 0.5f : 20f * worldScale);

        void Blast()
        {
            if (exploded) return;
            exploded = true;
            RadiusDamageExecutor.ApplyBarrelBlast(
                Centre(), worldScale, transform, blastSource);
        }
    }
}
