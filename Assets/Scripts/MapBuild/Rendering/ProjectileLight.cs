using UnityEngine;

namespace Doom.MapBuild.Rendering
{
    public enum ProjectileLightKind { Fireball, Rocket, Plasma, Bfg }

    /// The light a missile carries from launch to impact, and the flash that
    /// takes over there. Presentation only: Enhanced shows it through the
    /// bounded light pool, Classic keeps the pool dark.
    public sealed class ProjectileLight : MonoBehaviour
    {
        // The system the handle belongs to: a reload replaces Instance, and an
        // old handle must not release a light of the new one.
        EnhancedLightSystem lights;
        ProjectileLightKind kind;
        float worldScale;
        int handle;

        public int HandleForTest => handle;

        public static ProjectileLight Attach(
            GameObject missile, ProjectileLightKind kind, float worldScale)
        {
            var light = missile.AddComponent<ProjectileLight>();
            light.lights = EnhancedLightSystem.Instance;
            light.kind = kind;
            light.worldScale = worldScale;
            if (light.lights != null)
                light.handle = light.lights.RegisterFollowing(
                    missile.transform, FlightDef(kind), worldScale);
            return light;
        }

        public void Impact()
        {
            Extinguish();
            if (lights == null) return;
            Vector3 at = transform.position;
            switch (kind)
            {
                case ProjectileLightKind.Rocket:
                    lights.PulseExplosion(at, worldScale);
                    break;
                case ProjectileLightKind.Plasma:
                    lights.Pulse(at, new Color(0.35f, 0.55f, 1f), 1.8f,
                                 96f * worldScale, 0.15f, 0.5f, wantsShadow: false);
                    break;
                case ProjectileLightKind.Bfg:
                    lights.Pulse(at, new Color(0.4f, 0.5f, 1f), 4.5f,
                                 256f * worldScale, 0.5f, 1.5f, wantsShadow: true);
                    break;
                default:
                    lights.PulseProjectileImpact(at, worldScale);
                    break;
            }
        }

        void Extinguish()
        {
            if (lights != null && handle > 0) lights.Release(handle);
            handle = 0;
        }

        void OnDestroy() => Extinguish();

        static Doom.Things.EnhancedEmissionDef FlightDef(ProjectileLightKind kind)
        {
            switch (kind)
            {
                case ProjectileLightKind.Rocket:
                    return new(2.2f, 144f, 1f, 0.7f, 0.35f, 1.2f);
                case ProjectileLightKind.Plasma:
                    // Fired in bursts: low importance keeps the room's lamps
                    // ahead of a stream of bolts in the 16-light pool.
                    return new(1.4f, 96f, 0.35f, 0.55f, 1f, 0.35f);
                case ProjectileLightKind.Bfg:
                    // Freedoom draws the BFG ball and blast blue, not green.
                    return new(3.2f, 208f, 0.4f, 0.5f, 1f, 1.4f);
                default:
                    return new(2.2f, 144f, 1f, 0.55f, 0.2f, 1.2f);
            }
        }
    }
}
