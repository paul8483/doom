using System.Collections.Generic;
using UnityEngine;
using Doom.Game;
using Doom.Graphics;

namespace Doom.MapBuild.Rendering
{
    /// Cycles WAD flat/wall animation frames in BOTH modes, the way
    /// P_UpdateSpecials does every tic (hard cuts, 8 tics per frame, and a
    /// surface placed on frame i of a sequence runs i frames ahead of its
    /// neighbours — `basepic + (leveltime/speed + i) % numpics`). Enhanced
    /// additionally cross-fades fluids on the Doom/Fluid shader with a mild UV
    /// scroll; Classic keeps the native textures and the Unlit shader.
    /// Uses MaterialPropertyBlock so shared materials are not instanced per frame.
    public sealed class AnimatedSurfaceSystem : MonoBehaviour
    {
        public static AnimatedSurfaceSystem Instance { get; private set; }

        struct Tracked
        {
            public Renderer Renderer;
            public string[] FrameNames;
            public Texture2D[] Frames;
            public Texture2D Original;
            public string OriginalName;
            /// Index of the surface's own texture inside the sequence: the
            /// vanilla `i` term, so NUKAGE2 floors run one frame ahead of
            /// NUKAGE1 floors instead of all pools flipping in lockstep.
            public int StartOffset;
            public Shader OriginalShader;
            public int TicDuration;
            public bool IsFluid;
            public MaterialPropertyBlock Block;
            /// Frame index last written to the block; hard-cut sequences skip
            /// the MPB rewrite while it is unchanged (fluids blend every frame).
            public int LastIndex;
        }

        TextureAnimationCatalog catalog;
        TextureCache textures;
        readonly List<Tracked> tracked = new List<Tracked>(128);
        /// Enhanced fluid treatment (cross-fade, scroll, Doom/Fluid shader).
        bool enhancedFluids;
        float ticClock;

        static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        static readonly int MainTexBId = Shader.PropertyToID("_MainTexB");
        static readonly int MainTexStId = Shader.PropertyToID("_MainTex_ST");
        static readonly int FrameBlendId = Shader.PropertyToID("_FrameBlend");

        public int TrackedCount => tracked.Count;
        /// True while the Enhanced fluid profile (cross-fade / Doom/Fluid
        /// shader) is on. Frame cycling itself runs in every mode — see
        /// <see cref="IsAnimating"/>.
        public bool IsProfileEnabled => enhancedFluids;
        /// Frames cycle whenever the map has an animated surface; vanilla
        /// P_UpdateSpecials never depends on a video option.
        public bool IsAnimating => tracked.Count > 0;
        public TextureAnimationCatalog Catalog => catalog;
        /// Level tics elapsed since Init (leveltime for the animation clock).
        public int CurrentTics => Mathf.FloorToInt(ticClock);

        /// P_UpdateSpecials: `basepic + (leveltime / speed + i) % numpics`.
        public static int FrameIndex(int tics, int ticDuration, int startOffset, int frameCount)
        {
            if (frameCount <= 0) return 0;
            int duration = Mathf.Max(1, ticDuration);
            int idx = (tics / duration + startOffset) % frameCount;
            if (idx < 0) idx += frameCount;
            return idx;
        }

        /// Test seam: the frame name currently applied to tracked surface
        /// <paramref name="index"/>, plus the texture it was built with.
        public bool TryGetTrackedForTest(
            int index, out Renderer renderer, out string originalName, out string currentFrameName)
        {
            renderer = null;
            originalName = null;
            currentFrameName = null;
            if (index < 0 || index >= tracked.Count) return false;
            var t = tracked[index];
            renderer = t.Renderer;
            originalName = t.OriginalName;
            if (t.FrameNames != null && t.FrameNames.Length > 0 && t.LastIndex >= 0)
                currentFrameName = t.FrameNames[t.LastIndex % t.FrameNames.Length];
            return true;
        }

        public void Init(TextureCache textureCache, TextureAnimationCatalog animationCatalog)
        {
            Instance = this;
            textures = textureCache;
            catalog = animationCatalog;
            tracked.Clear();
            ticClock = 0f;

            if (textures == null || catalog == null) return;

            // Pre-warm every frame texture (native decode) while the WAD-backed cache is valid.
            foreach (var seq in catalog.Sequences)
            {
                for (int i = 0; i < seq.Frames.Length; i++)
                    textures.GetTexture(seq.Frames[i]);
            }

            var renderers = FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            for (int i = 0; i < renderers.Length; i++)
                TryTrack(renderers[i]);

            var profile = GraphicsModeController.Instance != null
                ? GraphicsModeController.Instance.ActiveProfile
                : GraphicsProfile.Classic;
            ApplyProfile(profile);
        }

        /// Track <paramref name="r"/> when its material's main texture belongs
        /// to an animation sequence. Returns the new entry's index or -1.
        int TryTrack(Renderer r)
        {
            if (r == null || r.sharedMaterial == null || catalog == null || textures == null) return -1;
            var main = r.sharedMaterial.mainTexture as Texture2D;
            if (main == null || string.IsNullOrEmpty(main.name)) return -1;
            if (!catalog.TryGet(main.name, out var seq) || !seq.IsValid) return -1;

            var frameNames = new string[seq.Frames.Length];
            var frames = new Texture2D[seq.Frames.Length];
            int startOffset = 0;
            for (int f = 0; f < seq.Frames.Length; f++)
            {
                frameNames[f] = seq.Frames[f];
                frames[f] = textures.GetTexture(seq.Frames[f]);
                if (string.Equals(seq.Frames[f], main.name, System.StringComparison.OrdinalIgnoreCase))
                    startOffset = f;
            }

            bool fluid = MaterialSurfaceClassifier.Classify(seq.BaseName, !seq.IsWall)
                         == MaterialSurfaceCategory.Fluid;

            tracked.Add(new Tracked
            {
                Renderer = r,
                FrameNames = frameNames,
                Frames = frames,
                Original = main,
                OriginalName = main.name,
                StartOffset = startOffset,
                OriginalShader = r.sharedMaterial.shader,
                TicDuration = Mathf.Max(1, seq.TicDuration),
                IsFluid = fluid,
                Block = new MaterialPropertyBlock(),
                LastIndex = -1,
            });
            return tracked.Count - 1;
        }

        /// A surface's material changed at runtime ("…and change" floor
        /// specials): drop its old sequence, clear the frame override, and
        /// track the new texture if that one animates too.
        public void RetrackRenderer(Renderer r)
        {
            if (r == null) return;
            for (int i = tracked.Count - 1; i >= 0; i--)
            {
                if (tracked[i].Renderer != r) continue;
                r.SetPropertyBlock(null);
                tracked.RemoveAt(i);
            }

            int idx = TryTrack(r);
            if (idx < 0) return;
            var t = tracked[idx];
            var variant = GraphicsModeController.Instance != null
                ? GraphicsModeController.Instance.ActiveProfile.WorldTextureVariant
                : WorldTextureVariant.Native;
            for (int f = 0; f < t.FrameNames.Length; f++)
                t.Frames[f] = textures.GetTexture(t.FrameNames[f], variant);
            tracked[idx] = t;
            if (enhancedFluids) PromoteFluidShaders();
            ApplyCurrentFrame();
        }

        public void ApplyProfile(GraphicsProfile profile)
        {
            enhancedFluids = profile.Mode == GraphicsMode.Enhanced && profile.AnimatedFluids;
            ResolveFrames(profile.WorldTextureVariant);
            if (enhancedFluids)
                PromoteFluidShaders();
            else
                RestoreShaders();
            ApplyCurrentFrame();
        }

        void ResolveFrames(WorldTextureVariant variant)
        {
            if (textures == null) return;
            for (int i = 0; i < tracked.Count; i++)
            {
                var t = tracked[i];
                if (t.FrameNames == null || t.FrameNames.Length == 0) continue;
                if (t.Frames == null || t.Frames.Length != t.FrameNames.Length)
                    t.Frames = new Texture2D[t.FrameNames.Length];

                for (int f = 0; f < t.FrameNames.Length; f++)
                    t.Frames[f] = textures.GetTexture(t.FrameNames[f], variant);

                if (!string.IsNullOrEmpty(t.OriginalName))
                    t.Original = textures.GetTexture(t.OriginalName, WorldTextureVariant.Native);

                t.LastIndex = -1; // textures may have changed variant: rewrite once
                tracked[i] = t;
            }
        }

        void PromoteFluidShaders()
        {
            var fluid = Shader.Find(DoomMaterialFactory.FluidName);
            if (fluid == null) return;
            for (int i = 0; i < tracked.Count; i++)
            {
                var t = tracked[i];
                if (!t.IsFluid || t.Renderer == null || t.Renderer.sharedMaterial == null)
                    continue;
                if (t.Renderer.sharedMaterial.shader != fluid)
                    t.Renderer.sharedMaterial.shader = fluid;
            }
        }

        /// Classic / fluids-off: back to the shader the surface was built with;
        /// the frame cycle keeps running on it.
        void RestoreShaders()
        {
            for (int i = 0; i < tracked.Count; i++)
            {
                var t = tracked[i];
                if (t.Renderer == null || t.Renderer.sharedMaterial == null || t.OriginalShader == null)
                    continue;
                if (t.Renderer.sharedMaterial.shader != t.OriginalShader)
                    t.Renderer.sharedMaterial.shader = t.OriginalShader;
            }
        }

        void Update()
        {
            if (tracked.Count == 0) return;
            ticClock += Time.deltaTime * 35f;
            ApplyCurrentFrame();
        }

        void ApplyCurrentFrame()
        {
            int tics = CurrentTics;
            for (int i = 0; i < tracked.Count; i++)
            {
                var t = tracked[i];
                if (t.Renderer == null || t.Frames == null || t.Frames.Length == 0)
                    continue;

                bool blend = enhancedFluids && t.IsFluid && t.Frames.Length > 1;
                int idx;
                float frac = 0f;
                if (blend)
                {
                    // Enhanced fluids: slower, continuous phase for the cross-fade.
                    float duration = Mathf.Max(1f, t.TicDuration * 1.35f);
                    float phase = ticClock / duration + t.StartOffset;
                    idx = Mathf.FloorToInt(phase) % t.Frames.Length;
                    if (idx < 0) idx += t.Frames.Length;
                    frac = phase - Mathf.Floor(phase);
                }
                else
                {
                    idx = FrameIndex(tics, t.TicDuration, t.StartOffset, t.Frames.Length);
                }

                var tex = t.Frames[idx];
                if (tex == null) continue;
                if (!blend && idx == t.LastIndex) continue;
                t.LastIndex = idx;

                t.Renderer.GetPropertyBlock(t.Block);
                t.Block.SetTexture(MainTexId, tex);

                if (blend)
                {
                    int next = (idx + 1) % t.Frames.Length;
                    var nextTex = t.Frames[next] != null ? t.Frames[next] : tex;
                    t.Block.SetTexture(MainTexBId, nextTex);
                    t.Block.SetFloat(FrameBlendId, frac * frac * (3f - 2f * frac));

                    float scroll = (Time.time * 0.02f) % 1f;
                    t.Block.SetVector(MainTexStId, new Vector4(1f, 1f, scroll, scroll * 0.35f));
                }
                else
                {
                    t.Block.SetFloat(FrameBlendId, 0f);
                    t.Block.SetVector(MainTexStId, new Vector4(1f, 1f, 0f, 0f));
                }

                t.Renderer.SetPropertyBlock(t.Block);
                tracked[i] = t;
            }
        }

        void RestoreOriginals()
        {
            for (int i = 0; i < tracked.Count; i++)
            {
                var t = tracked[i];
                if (t.Renderer == null) continue;

                if (t.Renderer.sharedMaterial != null && t.OriginalShader != null &&
                    t.Renderer.sharedMaterial.shader != t.OriginalShader)
                    t.Renderer.sharedMaterial.shader = t.OriginalShader;

                if (t.Block == null) t.Block = new MaterialPropertyBlock();
                t.Renderer.GetPropertyBlock(t.Block);
                if (t.Original != null)
                    t.Block.SetTexture(MainTexId, t.Original);
                t.Block.SetFloat(FrameBlendId, 0f);
                t.Block.SetVector(MainTexStId, new Vector4(1f, 1f, 0f, 0f));
                t.Renderer.SetPropertyBlock(null);
                tracked[i] = t;
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            RestoreOriginals();
            tracked.Clear();
        }
    }
}
