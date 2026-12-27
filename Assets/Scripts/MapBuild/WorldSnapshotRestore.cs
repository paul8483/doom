using System;
using UnityEngine;
using Doom.Game;
using Doom.Map;
using Doom.Specials;
using Doom.Things;

namespace Doom.MapBuild
{
    /// Applies a <see cref="SaveGame"/> after MapLoader finishes the static WAD build.
    /// Order: sectors/lines → map things → spawned pickups → floor re-anchor →
    /// targets/projectiles → player → stats/spawn ids.
    public static class WorldSnapshotRestore
    {
        public static bool TryApply(
            SaveGame save,
            WorldStateRegistry registry,
            MapLoader loader,
            SpriteCache spriteCache,
            float worldScale,
            GameObject player,
            SoundSystem sound,
            out string error)
        {
            error = null;
            if (save == null) { error = "Save is required."; return false; }
            if (registry == null) { error = "Registry is required."; return false; }
            if (loader == null) { error = "MapLoader is required."; return false; }
            if (player == null) { error = "Player is required."; return false; }

            var world = save.World;
            var map = registry.Map;
            var heights = registry.Heights;
            var geometry = loader.Geometry;
            if (map == null || heights == null || geometry == null)
            {
                error = "Registry/loader not bound.";
                return false;
            }

            try
            {
                RestoreSectors(
                    world, save.Version, map, heights, geometry, player,
                    registry.Lines, loader.SectorLights, worldScale, sound);
                RestoreLines(world, map, registry.Lines);
                RestoreMapThings(world, registry);
                RestoreSpawnedPickups(world, registry, spriteCache, worldScale, player);
                // Saves captured before FloorAnchor existed recorded things hanging
                // over already-moved floors — settle everything onto restored heights.
                FloorAnchor.ReanchorAll(heights, worldScale);
                ResolveMonsterTargets(world, registry, player.transform);
                RestoreProjectiles(
                    world, save.Version, registry, spriteCache, worldScale, sound, player);
                RestorePlayer(save.Player, player);
                RestoreStats(world, registry);
                registry.SetNextSpawnId(world.NextSpawnId);
                return true;
            }
            catch (Exception ex)
            {
                error = "Restore failed: " + ex.Message;
                Debug.LogException(ex);
                return false;
            }
        }

        static void RestoreSectors(
            WorldSnapshot world, int saveVersion, MapData map, RuntimeSectorHeights heights,
            SectorGeometry geometry, GameObject player, LineActivator lines,
            RuntimeSectorLights lights, float worldScale, SoundSystem sound)
        {
            if (world.Sectors == null) return;

            foreach (var s in world.Sectors)
            {
                if (s.Index < 0 || s.Index >= map.Sectors.Length) continue;

                float prevFloor = heights.FloorRaw(s.Index);
                float prevCeil = heights.CeilRaw(s.Index);
                heights.SetFloor(s.Index, s.FloorHeight);
                heights.SetCeil(s.Index, s.CeilingHeight);

                // Apply light before movers resume so Enhanced MPB / later ticks see it.
                lights?.RestoreFromSnapshot(s.Index, s.LightLevel, s.LightCount);

                // v10: a floor rewritten by an "…and change" special (flat and
                // special) comes back; pre-v10 saves carry null and keep the WAD's.
                if (s.FloorFlat != null)
                {
                    var cur = map.Sectors[s.Index];
                    ushort special = s.Special >= 0 ? (ushort)s.Special : cur.Special;
                    bool flatChanged = !string.Equals(cur.FloorFlat, s.FloorFlat, StringComparison.OrdinalIgnoreCase);
                    if (flatChanged || cur.Special != special)
                    {
                        map.Sectors[s.Index] = cur.WithFloor(s.FloorFlat, special);
                        if (flatChanged) geometry.SetFloorFlat(s.Index, s.FloorFlat);
                    }
                }

                bool changed = !Mathf.Approximately(prevFloor, s.FloorHeight)
                               || !Mathf.Approximately(prevCeil, s.CeilingHeight);
                if (changed || s.HasMover)
                    geometry.RebuildSectorAndNeighbors(s.Index);

                if (!s.HasMover) continue;

                var surface = s.MoverPlane == MoverPlane.Ceiling
                    ? SectorMover.Surface.Ceiling
                    : SectorMover.Surface.Floor;
                float returnOrigin = saveVersion >= 6 ? s.MoverOrigin
                    : s.MoverPlane == MoverPlane.Ceiling
                        ? map.Sectors[s.Index].CeilingHeight
                        : map.Sectors[s.Index].FloorHeight;
                // Pre-v6 saves carried no behavior: a mover caught waiting was
                // clearly a cycle, one caught MOVING used to come back one-shot
                // (a door restored mid-open never closed). Infer the cycle from
                // its geometry instead — a ceiling rising to the door-open
                // height, a floor sinking to the lowest neighbour.
                bool legacyCycle = saveVersion < 6 && (
                    s.MoverPhase == MoverPhase.Waiting
                    || LegacyMoverRules.InferCycle(
                        map, heights, s.Index, s.MoverPlane == MoverPlane.Ceiling,
                        s.MoverDirection, s.MoverTarget));
                var behavior = saveVersion >= 6 ? s.MoverBehavior
                    : legacyCycle ? MoverBehavior.Cycle : MoverBehavior.OneShot;
                bool cycle = saveVersion >= 6 ? s.MoverCycle : legacyCycle;

                int sectorIndex = s.Index;
                // Cue profile follows the mover kind, as StartMover assigns it:
                // a cycling ceiling that is not a crusher is a door (open /
                // close one-shots), a cycling floor is a lift (pstart / pstop),
                // everything else is a floor / ceiling motor (loop + stop);
                // a silent crusher (type 141, v8 MoverSilent) gets no cues.
                bool isDoor = surface == SectorMover.Surface.Ceiling && cycle
                              && behavior != MoverBehavior.Crusher;
                bool isLift = surface == SectorMover.Surface.Floor && cycle
                              && behavior != MoverBehavior.Crusher;
                bool silentCrusher = behavior == MoverBehavior.Crusher && s.MoverSilent;
                var profile = silentCrusher ? default
                    : isDoor ? MoverSoundProfile.Door
                    : isLift ? MoverSoundProfile.Lift
                    : MoverSoundProfile.FloorOrLift;
                float fullWait = !cycle ? 0f
                    : isDoor ? LineActivator.DoorWaitSeconds : LineActivator.LiftWaitSeconds;
                Vector3 soundOrigin = lines != null
                    ? lines.SectorSoundOrigin(sectorIndex) : Vector3.zero;

                var mover = player.AddComponent<SectorMover>();
                mover.BeginFromSnapshot(
                    heights, geometry, sectorIndex, surface,
                    s.MoverTarget, s.MoverSpeed,
                    s.MoverPhase, s.MoverWaitTics, returnOrigin,
                    behavior, cycle,
                    onDone: () => lines?.SetSectorMoving(sectorIndex, false),
                    worldScale: worldScale,
                    sound: sound, sfx: profile, soundOrigin: soundOrigin,
                    fullWaitSeconds: fullWait, silentCrusher: silentCrusher,
                    stasisDirection: s.MoverDirection);
                lines?.SetSectorMoving(sectorIndex, true);
            }
        }

        static void RestoreLines(WorldSnapshot world, MapData map, LineActivator lines)
        {
            if (lines == null || map == null) return;
            var fired = new bool[map.LineDefs.Length];
            if (world.Lines != null)
            {
                foreach (var line in world.Lines)
                {
                    if (line.Index < 0 || line.Index >= fired.Length) continue;
                    if (line.Fired) fired[line.Index] = true;
                }
            }
            lines.RestoreFired(fired);
        }

        static void RestoreMapThings(WorldSnapshot world, WorldStateRegistry registry)
        {
            if (world.Things == null) return;

            foreach (var thing in world.Things)
            {
                if (!thing.Present)
                {
                    if (registry.TryGetMapThing(thing.MapThingIndex, out var absent) &&
                        absent != null)
                    {
                        registry.UnregisterMapThing(thing.MapThingIndex);
                        UnityEngine.Object.Destroy(absent.gameObject);
                    }
                    continue;
                }

                if (!registry.TryGetMapThing(thing.MapThingIndex, out var identity) ||
                    identity == null)
                    continue;

                var go = identity.gameObject;
                go.transform.position = new Vector3(thing.X, thing.Y, thing.Z);

                var mc = go.GetComponent<MonsterController>();
                if (mc != null)
                {
                    mc.ApplySnapshotRestore(thing.Health, thing.Frame, thing.AngleDegrees,
                        dead: thing.Health <= 0, ai: thing.Ai);
                    continue;
                }

                var bb = go.GetComponent<SpriteBillboard>();
                if (bb != null)
                {
                    bb.SetDoomAngle(thing.AngleDegrees);
                    if (thing.Frame >= 0) bb.SetFrame(thing.Frame);
                }

                var eh = go.GetComponent<EnemyHealth>();
                if (eh != null)
                    eh.RestoreHealth(thing.Health);
            }
        }

        static void RestoreSpawnedPickups(
            WorldSnapshot world, WorldStateRegistry registry,
            SpriteCache spriteCache, float worldScale, GameObject player)
        {
            if (world.SpawnedPickups == null || spriteCache == null) return;
            Transform parent = player.transform.parent;
            var thingsRoot = GameObject.Find("Things");
            if (thingsRoot != null) parent = thingsRoot.transform;

            foreach (var pickup in world.SpawnedPickups)
            {
                if (registry.TryGetSpawned(pickup.SpawnId, out _))
                    continue;
                PickupFactory.Spawn(
                    spriteCache, worldScale, pickup.DoomedNum,
                    new Vector3(pickup.X, pickup.Y, pickup.Z),
                    parent, forcedSpawnId: pickup.SpawnId, dropped: pickup.Dropped);
            }
        }

        static void ResolveMonsterTargets(
            WorldSnapshot world, WorldStateRegistry registry, Transform player)
        {
            if (world.Things == null) return;
            foreach (var thing in world.Things)
            {
                if (!thing.Present || thing.Health <= 0) continue;
                if (!registry.TryGetMapThing(thing.MapThingIndex, out var identity) ||
                    identity == null)
                    continue;
                var mc = identity.GetComponent<MonsterController>();
                if (mc == null) continue;

                Transform target = player;
                if (!thing.Target.IsNone &&
                    registry.TryResolve(thing.Target, out var resolved) &&
                    resolved != null)
                    target = resolved;
                mc.SetTarget(target);
            }
        }

        static void RestoreProjectiles(
            WorldSnapshot world, int saveVersion, WorldStateRegistry registry,
            SpriteCache spriteCache, float worldScale, SoundSystem sound,
            GameObject player)
        {
            if (world.Projectiles == null || spriteCache == null) return;
            var rng = player.GetComponent<PlayerWeapons>()?.Rng ?? new DoomRandom();

            foreach (var proj in world.Projectiles)
            {
                if (registry.TryGetSpawned(proj.SpawnId, out _)) continue;
                if (proj.Type == RocketRules.SnapshotType)
                {
                    PlayerRocketProjectile.LaunchFromSnapshot(
                        spriteCache, worldScale, rng, proj, player.transform, sound);
                    continue;
                }
                if (proj.Type == PlasmaRules.SnapshotType)
                {
                    PlayerPlasmaProjectile.LaunchFromSnapshot(
                        spriteCache, worldScale, rng, proj, player.transform, sound);
                    continue;
                }
                if (proj.Type == BfgRules.SnapshotType)
                {
                    PlayerBfgProjectile.LaunchFromSnapshot(
                        spriteCache, worldScale, rng, proj, player.transform, sound);
                    continue;
                }
                if (!MonsterTable.TryGet(proj.Type, out var def) || def == null
                    || string.IsNullOrEmpty(def.MissileSprite))
                {
                    if (saveVersion >= 4)
                        throw new InvalidOperationException(
                            "Unknown projectile type in save: " + proj.Type);
                    continue;
                }

                EnemyHealth owner = null;
                if (!proj.Owner.IsNone &&
                    registry.TryResolve(proj.Owner, out var ownerTf) &&
                    ownerTf != null)
                    owner = ownerTf.GetComponent<EnemyHealth>();

                Projectile.LaunchFromSnapshot(
                    spriteCache, def, worldScale, rng, proj, owner, sound);
            }
        }

        static void RestorePlayer(PlayerSnapshot snap, GameObject player)
        {
            if (snap == null) return;

            var cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.transform.position = new Vector3(snap.X, snap.Y, snap.Z);
            if (cc != null) cc.enabled = true;

            var pc = player.GetComponent<PlayerController>();
            pc?.SetView(snap.YawDegrees, snap.PitchDegrees);

            var health = player.GetComponent<PlayerHealth>();
            var weapons = player.GetComponent<PlayerWeapons>();
            var inventory = player.GetComponent<PlayerInventory>();
            if (health == null || weapons == null || inventory == null) return;

            snap.ApplyTo(
                health.Model, weapons.Ammo, weapons.Loadout,
                inventory.Keys, inventory.Powers, weapons.Rng);
            health.SyncDeathFlagFromModel();
        }

        static void RestoreStats(WorldSnapshot world, WorldStateRegistry registry)
        {
            var tracker = registry.StatsTracker;
            if (tracker == null) return;
            var s = world.Stats;
            tracker.Stats.RestoreIds(
                s.KillTotal, s.ItemTotal, s.SecretTotal, s.Tics,
                world.KillIds, world.ItemIds, world.SecretIds, s.Kills);
        }
    }
}
