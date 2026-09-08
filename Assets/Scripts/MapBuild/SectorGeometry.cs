using UnityEngine;
using Unity.Profiling;
using Doom.Map;
using Doom.Graphics;
using Doom.MapBuild.Rendering;
using Doom.Specials;

namespace Doom.MapBuild
{
    /// Tracks each sector's floor/ceiling/wall GameObjects and rebuilds them in
    /// place when runtime heights change. Rebuild reuses MapLoader's shared mesh
    /// construction so rebuilt GameObjects match the initial build exactly.
    public sealed class SectorGeometry
    {
        static readonly ProfilerMarker RebuildMarker = new("Doom.SectorGeometry.Rebuild");
        static readonly ProfilerMarker BuildWallsMarker = new("Doom.SectorGeometry.BuildWallData");
        static readonly ProfilerMarker ApplyWallsMarker = new("Doom.SectorGeometry.ApplyWallMeshes");

        private readonly MapData map;
        private readonly SectorPolygon[] polys;
        private readonly RuntimeSectorHeights heights;
        private readonly float worldScale;
        private readonly TextureCache textures;
        private readonly ITextureSizeSource sizes;
        private readonly Transform[] sectorRoots;
        private readonly int[] lastFloor, lastCeil;
        // Runtime wall rebuilds walk only the sector's own lines (was every
        // linedef on the map per touched sector per height step).
        private readonly SectorLineIndex lineIndex;
        // Resolved once (was a scene scan per rebuilt sector per height step).
        private RuntimeSectorLights lights;

        public void BindLights(RuntimeSectorLights sectorLights) => lights = sectorLights;

        public float WorldScale => worldScale;
        /// Wall texture sizes (the TextureSet used for UV sizing).
        public ITextureSizeSource TextureSizes => sizes;

        public SectorGeometry(MapData map, SectorPolygon[] polys, RuntimeSectorHeights heights,
                              float worldScale, TextureCache textures, ITextureSizeSource sizes,
                              Transform[] sectorRoots)
        {
            this.map = map; this.polys = polys; this.heights = heights;
            this.worldScale = worldScale; this.textures = textures; this.sizes = sizes;
            this.sectorRoots = sectorRoots;
            lineIndex = SectorLineIndex.Build(map);
            lastFloor = new int[map.Sectors.Length];
            lastCeil = new int[map.Sectors.Length];
            for (int s = 0; s < map.Sectors.Length; s++)
            { lastFloor[s] = heights.FloorHeight(s); lastCeil[s] = heights.CeilingHeight(s); }
        }

        public Transform GetSectorRoot(int sector)
        {
            if (sector < 0 || sector >= sectorRoots.Length) return null;
            return sectorRoots[sector];
        }

        /// Rebuild sector s and every neighbor sharing a line (wall heights depend
        /// on both sides). The per-frame skip is applied by the CALLER (SectorMover
        /// only calls this when the moving sector's rounded height changed).
        public void RebuildSectorAndNeighbors(int s)
        {
            RebuildIfChanged(s);
            foreach (var n in Neighbors.OfSector(map, s)) RebuildIfChanged(n);
        }

        /// Swap the floor's material after a "…and change" special rewrote
        /// the sector's flat (the mesh / collider stay; only the material
        /// changes). Every candidate flat is one the map already uses, so it
        /// was warmed with the map and resolves after the WAD closed.
        public void SetFloorFlat(int s, string flat)
        {
            if (s < 0 || s >= sectorRoots.Length || string.IsNullOrEmpty(flat)) return;
            var root = sectorRoots[s];
            if (root == null) return;
            var floorChild = root.Find("Floor");
            if (floorChild == null) return;
            var mr = floorChild.GetComponent<MeshRenderer>();
            if (mr == null || textures == null) return;

            var mat = textures.GetMaterial(textures.FlatKey(flat), false);
            if (mat != null) mr.sharedMaterial = mat;
            AnimatedSurfaceSystem.Instance?.RetrackRenderer(mr);
            if (lights == null)
                lights = Object.FindFirstObjectByType<RuntimeSectorLights>();
            if (lights != null)
                lights.RefreshSectorVisual(s);
        }

        private void RebuildIfChanged(int s)
        {
            int f = heights.FloorHeight(s), c = heights.CeilingHeight(s);
            // Always rebuild when asked; the per-frame skip lives in the caller.
            // lastFloor/lastCeil are retained for a future finer-grained skip.
            Rebuild(s);
            bool floorMoved = f != lastFloor[s];
            lastFloor[s] = f; lastCeil[s] = c;
            if (floorMoved)
                FloorAnchor.OnSectorFloorMoved(
                    s, sectorRoots[s] != null ? sectorRoots[s].Find("Floor") : null,
                    heights.FloorRaw(s) * worldScale);
        }

        private void Rebuild(int s)
        {
            using (RebuildMarker.Auto())
            {
                var root = sectorRoots[s];
                if (root == null) return;

                // Floor and ceiling meshes don't change SHAPE when a sector moves, only
                // their Y. Translate their GameObjects so the floor MeshCollider persists.
                var floorChild = root.Find("Floor");
                if (floorChild != null)
                    floorChild.localPosition = new Vector3(
                        0f, (heights.FloorRaw(s) - map.Sectors[s].FloorHeight) * worldScale, 0f);

                var ceilChild = root.Find("Ceiling");
                if (ceilChild != null)
                    ceilChild.localPosition = new Vector3(
                        0f, (heights.CeilRaw(s) - map.Sectors[s].CeilingHeight) * worldScale, 0f);

                SectorMeshes sm;
                using (BuildWallsMarker.Auto())
                    sm = MapGeometryBuilder.RebuildSector(
                        map, s, polys[s], heights, worldScale, sizes, lineIndex.LinesOf(s));
                using (ApplyWallsMarker.Auto())
                    MapLoader.RebuildSectorWalls(root, sm, textures, worldScale);

                // Wall MeshRenderers are new — re-bind Enhanced ambient for this sector.
                if (lights == null)
                    lights = Object.FindFirstObjectByType<RuntimeSectorLights>();
                if (lights != null)
                    lights.RefreshSectorVisual(s);
            }
        }
    }
}
