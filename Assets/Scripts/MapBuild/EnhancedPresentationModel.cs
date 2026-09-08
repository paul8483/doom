using System.Collections.Generic;
using UnityEngine;
using Doom.Game;
using Doom.MapBuild.Rendering;

namespace Doom.MapBuild
{
    /// Shared presentation cascade of the Enhanced 3D models (pickups,
    /// monsters, projectiles, torches, static fires): Classic → native
    /// billboard, Enhanced + 3D On → mesh, Enhanced + 3D Off → billboard;
    /// re-resolved on every settings apply and once when the settings
    /// controller first appears (boot / tests). Owns the billboard hand-off
    /// and the per-instance materials; the derived model only says whether it
    /// has a mesh and how to show or hide it.
    public abstract class EnhancedPresentationModel : MonoBehaviour
    {
        protected SpriteBillboard billboard;
        protected MeshRenderer billboardRenderer;
        protected readonly List<Material> ownedMaterials = new List<Material>();
        protected bool lastUseMesh;
        bool settingsControllerSeen;

        /// A mesh is loaded and could be shown.
        public abstract bool HasModel { get; }

        /// ObjectPresentationResolver's `isAnimated` (animated things need
        /// every frame covered before a redraw or mesh may replace the sprite).
        protected abstract bool AnimatedPresentation { get; }

        /// A one-way hand-back to the billboard (barrel BEXP, a corpse that
        /// outran its meshes): the cascade stops applying for good.
        protected virtual bool PresentationLocked => false;

        /// Extra veto on the mesh while the billboard must show (monster gib
        /// interlude).
        protected virtual bool MeshAllowed => true;

        /// Listen for settings applies (hot-switch, 3D toggle).
        protected void SubscribePresentation() =>
            SettingsController.SettingsApplied += OnSettingsApplied;

        void OnSettingsApplied(GameSettingsData _) => RefreshVisibility(force: true);

        /// Per-frame fallback while SettingsController does not exist yet plus
        /// one catch-up refresh on the frame it appears.
        protected void PollSettingsController()
        {
            bool hasSettings = SettingsController.Instance != null;
            if (hasSettings && settingsControllerSeen) return;
            settingsControllerSeen = hasSettings;
            RefreshVisibility(force: false);
        }

        protected void RefreshVisibility(bool force)
        {
            if (PresentationLocked) return;
            bool useMesh = ResolveUseMesh() && MeshAllowed;
            if (!force && useMesh == lastUseMesh) return;
            ApplyPresentation(useMesh);
        }

        /// Prefer SettingsController (user intent / hot-toggle):
        /// GraphicsModeController may still report Classic while the Enhanced
        /// warm coroutine runs.
        protected bool ResolveUseMesh()
        {
            GraphicsMode mode;
            if (SettingsController.Instance != null)
                mode = SettingsController.Instance.Current.GraphicsMode;
            else if (GraphicsModeController.Instance != null)
                mode = GraphicsModeController.Instance.Current;
            else
                return false;

            return ObjectPresentationResolver.Resolve(
                       mode,
                       hasMesh: HasModel,
                       hasDisplayRedraw: false, // the mesh path ignores redraws
                       isAnimated: AnimatedPresentation) == ObjectPresentation.Mesh;
        }

        protected void ApplyPresentation(bool useMesh)
        {
            lastUseMesh = useMesh;
            OnApplyPresentation(useMesh);
        }

        /// Show or hide the model; finish with <see cref="PresentBillboard"/>.
        protected abstract void OnApplyPresentation(bool useMesh);

        /// The billboard side of the hand-off. The billboard yaws the shared
        /// ROOT toward the camera while the mesh hangs under that root
        /// unrotated; coming from the billboard side the root keeps its last
        /// camera-facing yaw, so models that do not yaw themselves pin it back
        /// to the spawn orientation (<paramref name="resetRootYaw"/>).
        protected void PresentBillboard(bool useMesh, bool resetRootYaw)
        {
            if (useMesh && resetRootYaw)
                transform.rotation = Quaternion.identity;
            if (billboardRenderer != null)
                billboardRenderer.enabled = !useMesh;
            if (billboard != null)
                billboard.enabled = !useMesh;
        }

        /// Test seam: force mesh on/off without going through settings.
        public void SetEnhancedForTest(bool enhanced)
        {
            if (PresentationLocked) return;
            ApplyPresentation(enhanced);
        }

        protected virtual void OnDestroy()
        {
            SettingsController.SettingsApplied -= OnSettingsApplied;
            for (int i = 0; i < ownedMaterials.Count; i++)
                if (ownedMaterials[i] != null)
                    Destroy(ownedMaterials[i]);
            ownedMaterials.Clear();
        }
    }
}
