using System.Collections.Generic;
using UnityEngine;
using Doom.Game;
using Doom.MapBuild.Rendering;
using Doom.Things;

namespace Doom.MapBuild
{
    /// Experimental TRELLIS.2 presentation for allowlisted things (pickups,
    /// decorations, exploding barrels). Gameplay/collision remain on the
    /// original root; Enhanced swaps only the visible billboard for a textured
    /// 3D model from Resources.
    public sealed class ExperimentalPickupModel : EnhancedPresentationModel
    {
        const string ResourceRoot = "ExperimentalPickups/";

        GameObject modelRoot;
        Renderer[] modelRenderers;
        bool lockedToBillboard;
        bool gemBlink;
        PickupAnimation blinkAnimation;
        int brightFrame;
        int lastGemBlink = -1;
        // Corpse decorations are lying slabs: scale X to the patch width and
        // keep the mesh's own thickness (the monster-table flat-frame rule).
        bool normalizeByWidth;
        // Small pickups inherit the thing's WAD angle, which reads as random
        // for items; a slow spin makes the mesh readable from every approach.
        bool spinYaw;
        const float SpinDegreesPerSecond = 45f;

        // Blur sphere: one face on a plain ball. The sprite always shows it, so
        // the mesh turns after the player instead of spinning it out of sight.
        bool facesCamera;
        Transform viewer;

        // Computer map: one mesh, an albedo per sprite frame (screen + lights).
        Texture2D[] frameAlbedos;
        int lastFrame = -1;

        public Texture ShownAlbedoForTest =>
            ownedMaterials.Count > 0 ? ownedMaterials[0].mainTexture : null;
        public bool FacesCameraForTest => facesCamera;
        public bool SpinsForTest => spinYaw;

        public override bool HasModel => modelRoot != null;
        protected override bool AnimatedPresentation => false;
        protected override bool PresentationLocked => lockedToBillboard;
        public bool ModelVisible => HasModel && modelRoot.activeSelf;
        /// Set for corpse decorations: enables the sector footprint clamp.
        float footprintWorldScale;
        Vector3 corpseShift;
        /// World-space shift the corpse mesh took to stay inside its sector.
        public Vector3 CorpseShiftForTest => corpseShift;

        public static ExperimentalPickupModel TryAttach(
            GameObject pickupRoot,
            int doomedNum,
            float worldScale,
            SpriteBillboard billboard)
        {
            if (pickupRoot == null)
                return null;

            // Map-placed dead monsters (18/19/20/21) reuse the death-chain
            // corpse meshes with the monster table's own normalization rule;
            // the visor mask glows steady like on a killed monster's corpse.
            if (ExperimentalMonsterModel.TryDescribeCorpse(
                    doomedNum, out string corpseResource, out float corpseSizePx,
                    out bool corpseByWidth, out string corpseMask))
            {
                var corpse = pickupRoot.AddComponent<ExperimentalPickupModel>();
                corpse.normalizeByWidth = corpseByWidth;
                corpse.footprintWorldScale = worldScale;
                corpse.Init(
                    corpseResource,
                    Mathf.Max(0.01f, corpseSizePx * worldScale),
                    emissionStrength: 0f,
                    pulseMaskResource: corpseMask,
                    enableGemBlink: true, // no animation => parked bright
                    sinePulseStrength: 1.2f,
                    sinePulseSpeed: 8f,
                    sourceBillboard: billboard);
                return corpse.HasModel ? corpse : null;
            }

            if (!TryGetResource(doomedNum, out string resource))
                return null;
            if (!ThingTable.TryGet(doomedNum, out var def))
                return null;

            var presentation = pickupRoot.AddComponent<ExperimentalPickupModel>();
            // Decoration meshes match the native sprite's visual height, not
            // the (shorter) mobjinfo collision height — TRE2's patch is 124 px
            // tall vs a 64-unit collision box, which dwarfed the 3D tree.
            float heightUnits = SpriteHeightPx(doomedNum, def.Height);
            // TRELLIS textures contain their own baked presentation; the
            // Resources-loaded unlit shader keeps them readable in dark
            // sectors (the URP Lit pass was stripped in standalone and is gone).
            // 2014 used a global 0.65 boost on the old voxel mesh; the
            // regenerated flask (2026-08-21) has real dark iron straps, so the
            // glow moved to a glass-only emission mask below.
            float emissionStrength = 0f;
            string pulseMaskResource = doomedNum switch
            {
                2012 => ResourceRoot + "MEDIA0/MEDIA0_emission",
                // Armor bonus: smooth sine pulse on white glint + yellow bar.
                2015 => ResourceRoot + "BON2A0/BON2A0_emission",
                // Green armor gem: vanilla ARM1 A/B blink (info.c, 6+6 tics).
                // Mask derived from the ARM1B0 albedo (red-dominant texels).
                2018 => ResourceRoot + "ARM1B0/ARM1B0_emission",
                // Barrel ring lamps + green band, zoned by mesh height so the
                // emblem's red stays dark; flashes on frame B (S_BAR1 6+6).
                2035 => ResourceRoot + "BAR1B0/BAR1B0_emission",
                // Floor lamp: amber cylinder + dome ports glow STEADY — the
                // lamp has no animation, so the blink path never leaves its
                // bright phase (blinkAnimation stays null).
                2028 => ResourceRoot + "COLUA0/COLUA0_emission",
                // Health bonus: only the green glass glows (steady); the star
                // glint animation stays billboard-only, so no blink animation
                // even though 2014 sits in PickupAnimationTable.
                2014 => ResourceRoot + "BON1A0/BON1A0_emission",
                // Techno pillar: recessed blue CRT screens glow STEADY on the
                // lamp path (no animation, blink parked bright); the thing's
                // dynamic tech light from EnhancedEmissionTable is unchanged.
                48 => ResourceRoot + "ELECA0/ELECA0_emission",
                // Soulsphere: the golden shell glows steady (skull recesses
                // dark); the laugh animation A-D stays billboard-only like
                // BON1's star glint, so no blink animation even though 2013
                // sits in PickupAnimationTable.
                2013 => ResourceRoot + "SOULA0/SOULA0_emission",
                // Invulnerability: the green glass glows steady, the pentagram
                // engraving stays dark; the A-D sheen animation is billboard-
                // only like the soulsphere's laugh.
                2022 => ResourceRoot + "PINVA0/PINVA0_emission",
                // Keycards: the corner lamp blinks with S_BKEY (10+10 tics).
                5 => ResourceRoot + "BKEYA0/BKEYA0_emission",
                13 => ResourceRoot + "RKEYA0/RKEYA0_emission",
                6 => ResourceRoot + "YKEYA0/YKEYA0_emission",
                _ => null,
            };
            bool keycard = doomedNum == 5 || doomedNum == 13 || doomedNum == 6;
            bool gemBlink = doomedNum == 2018 || doomedNum == 2035
                || doomedNum == 2028 || doomedNum == 2014 || doomedNum == 48
                || doomedNum == 2013 || doomedNum == 2022 || keycard;
            // Which animation frame is the mask's BRIGHT phase: the armor gem
            // shines on A (frame 0), the barrel's lamps flash on B (frame 1),
            // and so does the yellow key's, unlike the other two keycards'.
            int blinkBrightFrame = doomedNum == 2035 || doomedNum == 6 ? 1 : 0;
            // Sine pulse (MEDIA0 cross, BON2 glint) only; the gem-blink path
            // has its own fixed bright level. BON2: slower sine than MEDIA0
            // so the stripe flicker reads smooth.
            float sinePulseStrength = doomedNum == 2015 ? 1.0f : 1.2f;
            float sinePulseSpeed = doomedNum == 2015 ? 4f : 8f;
            // The blink phase source: pickups sit in PickupAnimationTable, but
            // the barrel's cadence lives in BarrelRules (ThingSpawner drives
            // its billboard from there too, so mesh and billboard stay in step).
            // Only the armor gem, the key lamp and the barrel BLINK; the lamp and
            // the health bonus glow steady, so their blinkAnimation stays null
            // even when the thing has a PickupAnimationTable entry (2014 does —
            // the billboard's star-glint frames are not a glow cadence).
            if (doomedNum == 2035)
                presentation.blinkAnimation = new PickupAnimation(
                    BarrelRules.IdleFrames, BarrelRules.IdleTics);
            else if ((doomedNum == 2018 || keycard) &&
                     PickupAnimationTable.TryGet(doomedNum, out var blinkAnim))
                presentation.blinkAnimation = blinkAnim;
            else if (doomedNum == 2026 &&
                     PickupAnimationTable.TryGet(doomedNum, out var mapAnim))
            {
                presentation.blinkAnimation = mapAnim;
                presentation.frameAlbedos = new Texture2D[4];
                for (int i = 0; i < 4; i++)
                    presentation.frameAlbedos[i] = Resources.Load<Texture2D>(
                        $"{ResourceRoot}PMAPA0/PMAP{(char)('A' + i)}0_albedo");
            }
            presentation.brightFrame = blinkBrightFrame;
            // Armor bonus and soulsphere: their facing comes from the thing's
            // WAD angle (random for items) — spin slowly instead of trying to
            // face the camera (the skull ball reads best in motion). A key's
            // mark sits on one side only, so it has to come round too, and so
            // does the computer map's screen.
            presentation.spinYaw = doomedNum == 2015 || doomedNum == 2013
                || doomedNum == 2026 || keycard;
            presentation.facesCamera = doomedNum == 2024;
            presentation.Init(
                resource,
                Mathf.Max(0.01f, heightUnits * worldScale),
                emissionStrength,
                pulseMaskResource,
                gemBlink,
                sinePulseStrength,
                sinePulseSpeed,
                billboard);
            return presentation.HasModel ? presentation : null;
        }

        /// Native patch heights (WAD pixels) when the accepted mesh should match
        /// the billboard silhouette rather than the (often different) mobjinfo
        /// collision height. Many pickups share height 16 in info.c while their
        /// Freedoom patches differ (STIM 10 / MEDI 20 / SBOX 13 / …).
        static float SpriteHeightPx(int doomedNum, float collisionHeight)
        {
            switch (doomedNum)
            {
                case 5:                // BKEYA0 (collision 16; patches are taller)
                case 13:               // RKEYA0
                case 6: return 21f;    // YKEYA0
                case 8: return 30f;    // BPAKA0
                case 2025: return 52f; // SUITA0
                case 2019: return 25f; // ARM2A0
                case 2007: return 12f; // CLIPA0
                case 2008: return 10f; // SHELA0
                case 2010: return 24f; // ROCKA0
                case 2011: return 10f; // STIMA0
                case 2012: return 20f; // MEDIA0
                case 2015: return 19f; // BON2A0
                case 2018: return 28f; // ARM1A0
                case 17: return 20f;   // CELPA0
                case 2047: return 12f; // CELLA0
                case 2048: return 16f; // AMMOA0 (matches collision height)
                case 2049: return 13f; // SBOXA0
                case 2046: return 20f; // BROKA0 (collision 16; patch is taller)
                case 30: return 56f;   // COL1A0 (collision 48; patch is taller)
                case 31: return 41f;   // COL2A0 (collision 36)
                case 32: return 55f;   // COL3A0 (collision 48)
                case 36: return 49f;   // COL5A0 (collision 36)
                case 43: return 70f;   // TRE1A0
                case 54: return 124f;  // TRE2A0
                case 47: return 69f;   // SMITA0
                case 2013: return 25f; // SOULA0 (collision 16; patch is taller)
                case 2024: return 30f; // PINSA0 (collision 16; patch is taller)
                case 2026: return 28f; // PMAPA0 (collision 16; patch is taller)
                case 2023: return 19f; // PSTRA0 (collision 16; patch is taller)
                case 2022: return 25f; // PINVA0 (collision 16; patch is taller)
                default: return collisionHeight;
            }
        }

        static bool TryGetResource(int doomedNum, out string resource)
        {
            switch (doomedNum)
            {
                case 2001:
                    resource = ResourceRoot + "SHOTA0/SHOTA0";
                    return true;
                case 2002:
                    resource = ResourceRoot + "MGUNA0/MGUNA0";
                    return true;
                case 2003:
                    resource = ResourceRoot + "LAUNA0/LAUNA0";
                    return true;
                case 2004:
                    resource = ResourceRoot + "PLASA0/PLASA0";
                    return true;
                case 2005:
                    resource = ResourceRoot + "CSAWA0/CSAWA0";
                    return true;
                case 2006:
                    resource = ResourceRoot + "BFUGA0/BFUGA0";
                    return true;
                case 2007:
                    resource = ResourceRoot + "CLIPA0/CLIPA0";
                    return true;
                case 2008:
                    resource = ResourceRoot + "SHELA0/SHELA0";
                    return true;
                case 2010:
                    resource = ResourceRoot + "ROCKA0/ROCKA0";
                    return true;
                case 2011:
                    resource = ResourceRoot + "STIMA0/STIMA0";
                    return true;
                case 2012:
                    resource = ResourceRoot + "MEDIA0/MEDIA0";
                    return true;
                case 2014:
                    resource = ResourceRoot + "BON1A0/BON1A0";
                    return true;
                case 2015:
                    // Armor bonus mesh; white/yellow stripes pulse via emission.
                    resource = ResourceRoot + "BON2A0/BON2A0";
                    return true;
                case 2018:
                    // Green armor: the ARM1B0-frame mesh was preferred at the
                    // 2026-08-13 gate; gem blinks A/B via emission mask synced
                    // to PickupAnimationTable (6+6 tics).
                    resource = ResourceRoot + "ARM1B0/ARM1B0";
                    return true;
                case 2047:
                    resource = ResourceRoot + "CELLA0/CELLA0";
                    return true;
                case 2048:
                    resource = ResourceRoot + "AMMOA0/AMMOA0";
                    return true;
                case 2049:
                    resource = ResourceRoot + "SBOXA0/SBOXA0";
                    return true;
                case 2046:
                    resource = ResourceRoot + "BROKA0/BROKA0";
                    return true;
                case 17:
                    resource = ResourceRoot + "CELPA0/CELPA0";
                    return true;
                case 2028:
                    resource = ResourceRoot + "COLUA0/COLUA0";
                    return true;
                case 30:
                    resource = ResourceRoot + "COL1A0/COL1A0";
                    return true;
                case 31:
                    resource = ResourceRoot + "COL2A0/COL2A0";
                    return true;
                case 32:
                    resource = ResourceRoot + "COL3A0/COL3A0";
                    return true;
                case 36:
                    // Freedoom's COL5 blinks A/B (eye glow) as a billboard; the
                    // mesh is a single frame A — the blink is a two-texel eye
                    // change, not worth a second TRELLIS generation.
                    resource = ResourceRoot + "COL5A0/COL5A0";
                    return true;
                case 2035:
                    // 2026-08-21 re-roll: the B0-frame mesh was preferred (ring
                    // lamps and green band read best); lamps/band flash via the
                    // emission mask on the barrel's own S_BAR1 cadence.
                    resource = ResourceRoot + "BAR1B0/BAR1B0";
                    return true;
                case 43:
                    resource = ResourceRoot + "TRE1A0/TRE1A0";
                    return true;
                case 54:
                    resource = ResourceRoot + "TRE2A0/TRE2A0";
                    return true;
                case 47:
                    resource = ResourceRoot + "SMITA0/SMITA0";
                    return true;
                case 48:
                    // Tall techno pillar; patch height (128) equals the mobjinfo
                    // collision height, so SpriteHeightPx needs no override.
                    resource = ResourceRoot + "ELECA0/ELECA0";
                    return true;
                case 5:
                    // Keycards: meshes and textures from Tools/make_key_model.py.
                    resource = ResourceRoot + "BKEYA0/BKEYA0";
                    return true;
                case 13:
                    resource = ResourceRoot + "RKEYA0/RKEYA0";
                    return true;
                case 6:
                    resource = ResourceRoot + "YKEYA0/YKEYA0";
                    return true;
                case 8:
                    // Backpack: mesh and paint from Tools/make_backpack_model.py.
                    resource = ResourceRoot + "BPAKA0/BPAKA0";
                    return true;
                case 2024:
                    // Blur sphere: Tools/make_blursphere_model.py. One frame-A
                    // mesh; the sprite's turning triangle stays billboard-only.
                    resource = ResourceRoot + "PINSA0/PINSA0";
                    return true;
                case 2026:
                    // Computer map: Tools/make_map_model.py, one mesh with an
                    // albedo per sprite frame.
                    resource = ResourceRoot + "PMAPA0/PMAPA0";
                    return true;
                case 2023:
                    // Berserk, a fist in a gauntlet: Tools/make_berserk_model.py.
                    resource = ResourceRoot + "PSTRA0/PSTRA0";
                    return true;
                case 2019:
                    // Megaarmor, red in Freedoom: Tools/make_megaarmor_model.py.
                    // Its two sprite frames are identical, so nothing blinks.
                    resource = ResourceRoot + "ARM2A0/ARM2A0";
                    return true;
                case 2025:
                    // Radiation suit: Tools/make_suit_model.py.
                    resource = ResourceRoot + "SUITA0/SUITA0";
                    return true;
                case 2013:
                    // Soulsphere: single frame-A mesh — the laugh morph A-D
                    // would need four TRELLIS runs and jitter (COL5/monster
                    // lesson), so the animation stays billboard-only.
                    resource = ResourceRoot + "SOULA0/SOULA0";
                    return true;
                case 2022:
                    // Invulnerability sphere: single frame-A mesh (frames A-D
                    // differ only in glass sheen); absent from E1 maps but the
                    // asset rides ahead of later episodes. Deliberately a flat
                    // medallion — user-accepted shape (2026-08-30).
                    resource = ResourceRoot + "PINVA0/PINVA0";
                    return true;
                default:
                    resource = null;
                    return false;
            }
        }

        /// <paramref name="sinePulseStrength"/> / <paramref name="sinePulseSpeed"/>
        /// drive the sine emission pulse (MEDIA0, BON2); a gem-blink model
        /// (<paramref name="enableGemBlink"/>) uses <see cref="GemBlinkStrength"/>
        /// instead and ignores them.
        void Init(
            string resource,
            float targetHeight,
            float emissionStrength,
            string pulseMaskResource,
            bool enableGemBlink,
            float sinePulseStrength,
            float sinePulseSpeed,
            SpriteBillboard sourceBillboard)
        {
            billboard = sourceBillboard;
            billboardRenderer = GetComponent<MeshRenderer>();
            gemBlink = enableGemBlink;

            var prefab = Resources.Load<GameObject>(resource);
            if (prefab == null)
            {
                Debug.LogWarning($"ExperimentalPickupModel: missing Resources model '{resource}'.");
                Destroy(this);
                return;
            }

            modelRoot = Instantiate(prefab, transform);
            modelRoot.name = "Enhanced3DModel";
            modelRoot.transform.localPosition = Vector3.zero;
            modelRoot.transform.localRotation = Quaternion.identity;
            modelRoot.transform.localScale = Vector3.one;

            modelRenderers = modelRoot.GetComponentsInChildren<Renderer>(includeInactive: true);
            if (modelRenderers.Length == 0)
            {
                Debug.LogWarning($"ExperimentalPickupModel: '{resource}' has no renderers.");
                Destroy(modelRoot);
                modelRoot = null;
                Destroy(this);
                return;
            }

            NormalizeToPickup(targetHeight);
            ClampCorpseFootprint();
            ConfigureMaterials(emissionStrength, pulseMaskResource, sinePulseStrength, sinePulseSpeed);
            SubscribePresentation();
            RefreshVisibility(force: true);
            if (gemBlink)
                ApplyGemBlink(force: true);
            if (frameAlbedos != null)
                ApplyFrameAlbedo();
        }

        void NormalizeToPickup(float targetHeight)
        {
            Bounds bounds = CombinedBounds();
            float span = normalizeByWidth ? bounds.size.x : bounds.size.y;
            if (span <= 0.0001f) return;

            float scale = targetHeight / span;
            modelRoot.transform.localScale *= scale;
            bounds = CombinedBounds();

            Vector3 rootPosition = transform.position;
            modelRoot.transform.position += new Vector3(
                rootPosition.x - bounds.center.x,
                rootPosition.y - bounds.min.y,
                rootPosition.z - bounds.center.z);
        }

        /// Map-placed corpses (things 10/12/15/18-21) lie as slabs like a
        /// killed monster's corpse, so the same rule applies: the mesh slides
        /// inside the sector under the thing (capped), the thing stays put.
        /// The model root is unrotated for these, so yaw is 0.
        void ClampCorpseFootprint()
        {
            if (!normalizeByWidth || footprintWorldScale <= 0f) return;
            Bounds bounds = CombinedBounds();
            Vector3 shift = CorpseFootprintClamp.Resolve(
                transform.position, 0f,
                bounds.extents.x, bounds.extents.z, footprintWorldScale);
            modelRoot.transform.position += shift;
            corpseShift = shift;
        }

        Bounds CombinedBounds()
        {
            Bounds bounds = modelRenderers[0].bounds;
            for (int i = 1; i < modelRenderers.Length; i++)
                bounds.Encapsulate(modelRenderers[i].bounds);
            return bounds;
        }

        /// Bright level of the discrete gem / lamp blink (ARM1 A/B, barrel B).
        public const float GemBlinkStrength = 0.85f;

        void ConfigureMaterials(
            float emissionStrength,
            string pulseMaskResource,
            float sinePulseStrength,
            float sinePulseSpeed)
        {
            Shader shader = Resources.Load<Shader>(
                "ExperimentalPickups/DoomExperimentalPickupUnlit");
            if (shader == null) return;
            Texture2D pulseMask = string.IsNullOrEmpty(pulseMaskResource)
                ? null
                : Resources.Load<Texture2D>(pulseMaskResource);

            foreach (var renderer in modelRenderers)
            {
                var source = renderer.sharedMaterials;
                var upgraded = new Material[source.Length];
                for (int i = 0; i < source.Length; i++)
                {
                    var material = source[i] != null
                        ? new Material(source[i])
                        : new Material(shader);
                    Texture albedo = material.mainTexture;
                    material.shader = shader;
                    material.mainTexture = albedo;
                    material.SetFloat("_Exposure", 1f);
                    material.SetFloat("_EmissionStrength", emissionStrength);
                    material.SetColor("_ColorTint", Color.white);
                    if (pulseMask != null)
                    {
                        material.SetTexture("_EmissionMask", pulseMask);
                        if (gemBlink)
                        {
                            // Discrete ARM1 A/B gem blink (not MEDIA0 sine).
                            material.SetFloat("_BlinkMode", 1f);
                            material.SetFloat("_Blink", 1f);
                            material.SetFloat("_PulseStrength", GemBlinkStrength);
                            material.SetFloat("_PulseSpeed", 0f);
                        }
                        else
                        {
                            material.SetFloat("_BlinkMode", 0f);
                            material.SetFloat("_PulseStrength", sinePulseStrength);
                            material.SetFloat("_PulseSpeed", sinePulseSpeed);
                        }
                    }
                    upgraded[i] = material;
                    ownedMaterials.Add(material);
                }
                renderer.sharedMaterials = upgraded;
            }
        }

        /// SettingsApplied drives visibility once SettingsController is alive;
        /// per-frame polling remains only as a boot/tests fallback while the
        /// controller doesn't exist yet, plus one catch-up refresh on the
        /// frame it appears. Gem blink always tracks the shared level tic.
        void Update()
        {
            if (gemBlink && ModelVisible)
                ApplyGemBlink(force: false);
            if (frameAlbedos != null && ModelVisible)
                ApplyFrameAlbedo();

            // Spin around the vertical axis through the thing root: bounds were
            // centred on the root in NormalizeToPickup, so the mesh turns in
            // place. Time.deltaTime freezes on pause with the rest of the game.
            if (spinYaw && ModelVisible)
                modelRoot.transform.RotateAround(
                    transform.position, Vector3.up,
                    SpinDegreesPerSecond * Time.deltaTime);

            if (facesCamera && ModelVisible)
                FaceViewer();

            PollSettingsController();
        }

        void FaceViewer()
        {
            if (viewer == null)
            {
                var cam = Camera.main;
                if (cam == null) return;
                viewer = cam.transform;
            }
            Vector3 to = viewer.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 1e-6f) return;
            var model = modelRoot.transform;
            model.RotateAround(transform.position, Vector3.up,
                Vector3.SignedAngle(model.forward, to, Vector3.up));
        }

        /// Same phase as PickupAnimator for the thing's own info.c cadence
        /// (ARM1 S_ARM1/S_ARM1A 6+6; barrel S_BAR1 6+6, bright on frame B).
        void ApplyGemBlink(bool force)
        {
            // ARM1: frame 0 (A) bright; barrel: frame 1 (B) is the flash.
            int frame = AnimationFrame();
            int blink = frame < 0 || frame == brightFrame ? 1 : 0;

            if (!force && blink == lastGemBlink) return;
            lastGemBlink = blink;
            for (int i = 0; i < ownedMaterials.Count; i++)
            {
                var mat = ownedMaterials[i];
                if (mat != null)
                    mat.SetFloat("_Blink", blink);
            }
        }

        void ApplyFrameAlbedo()
        {
            int frame = Mathf.Max(0, AnimationFrame());
            if (frame == lastFrame || frameAlbedos[frame] == null) return;
            lastFrame = frame;
            foreach (var mat in ownedMaterials)
                if (mat != null) mat.mainTexture = frameAlbedos[frame];
        }

        /// The sprite frame the shared level clock is on; -1 without an animation.
        int AnimationFrame()
        {
            int gameTic = LevelStatsTracker.Instance != null
                ? LevelStatsTracker.Instance.Stats.Tics
                : 0;
            var animation = blinkAnimation;
            if (animation != null &&
                animation.Frames != null && animation.Tics != null &&
                animation.Frames.Length == animation.Tics.Length &&
                animation.Frames.Length > 0)
            {
                int cycle = 0;
                for (int i = 0; i < animation.Tics.Length; i++)
                    cycle += System.Math.Max(1, animation.Tics[i]);
                int phase = cycle > 0 ? ((gameTic % cycle) + cycle) % cycle : 0;
                int next = 0;
                while (next + 1 < animation.Frames.Length)
                {
                    int duration = System.Math.Max(1, animation.Tics[next]);
                    if (phase < duration) break;
                    phase -= duration;
                    next++;
                }
                return animation.Frames[next];
            }
            return -1;
        }

        Vector3 swellBaseScale, swellBasePosition;
        bool swelling;

        /// Barrel about to burst: grow about the thing's feet, sideways more
        /// than up, and heat the albedo. grow and heat run 0..1.
        public void SetSwell(float grow, float heat)
        {
            if (modelRoot == null) return;
            var t = modelRoot.transform;
            if (!swelling)
            {
                swelling = true;
                swellBaseScale = t.localScale;
                swellBasePosition = t.localPosition;
            }
            var size = new Vector3(1f + 0.32f * grow, 1f + 0.18f * grow, 1f + 0.32f * grow);
            t.localScale = Vector3.Scale(swellBaseScale, size);
            t.localPosition = Vector3.Scale(swellBasePosition, size);
            var tint = Color.Lerp(Color.white, new Color(4f, 1.5f, 0.6f), heat);
            foreach (var mat in ownedMaterials)
                if (mat != null) mat.SetVector("_ColorTint", tint);
        }

        /// World height of the mesh; the burst sprites are sized to it.
        public float ModelHeight => HasModel ? CombinedBounds().size.y : 0f;

        /// Barrel explode (and similar one-shots): drop the static 3D mesh and
        /// keep the billboard so BEXP / death frames stay visible in Enhanced.
        public void RevertToBillboard()
        {
            lockedToBillboard = true;
            if (modelRoot != null)
                modelRoot.SetActive(false);
            if (billboardRenderer != null)
                billboardRenderer.enabled = true;
            if (billboard != null)
                billboard.enabled = true;
        }

        protected override void OnApplyPresentation(bool useMesh)
        {
            if (modelRoot != null)
                modelRoot.SetActive(useMesh);
            PresentBillboard(useMesh, resetRootYaw: true);
        }

    }
}
