using System;
using Doom.Things;

namespace Doom.Game
{
    /// Top-level full-world save: identity metadata + player + world snapshots.
    /// Binary encoding lives in <c>SaveGameCodec</c> (Task 12); this type is the
    /// in-memory contract.
    public sealed class SaveGame : IEquatable<SaveGame>
    {
        public const int FirstSupportedSchemaVersion = 1;
        /// v7 (2.1.0): live monster AI state (brain bookkeeping) and the
        /// MF_DROPPED flag on spawned pickups. v8: MoverSilent on sector
        /// movers (a silent crusher, type 141, stays silent after a load).
        /// v9: the campaign skill (pre-v9 saves were all played on
        /// Ultra-Violence, the port's only skill until the difficulty menu).
        /// v10: per-sector floor flat + special, so a floor changed by a
        /// "…and change" special stays changed after a load.
        /// v11: partial invisibility tics.
        public const int SchemaVersion = 11;
        /// ASCII 'D','S','A','V' — little-endian uint 0x56415344.
        public const uint Magic = 0x56415344;

        public int Version { get; }
        public string MapName { get; }
        /// Stable WAD identity string (length + content hash), computed at session start.
        public string WadIdentity { get; }
        public PlayerSnapshot Player { get; }
        public WorldSnapshot World { get; }
        /// Campaign skill restored into the session on load.
        public Skill Skill { get; }

        public SaveGame(
            int version,
            string mapName,
            string wadIdentity,
            PlayerSnapshot player,
            WorldSnapshot world)
            : this(version, mapName, wadIdentity, player, world, ThingSpawnRules.DefaultSkill)
        {
        }

        public SaveGame(
            int version,
            string mapName,
            string wadIdentity,
            PlayerSnapshot player,
            WorldSnapshot world,
            Skill skill)
        {
            Skill = skill;
            Version = version;
            MapName = mapName;
            WadIdentity = wadIdentity;
            Player = player;
            World = world;
        }

        public static bool TryCreate(
            string mapName,
            string wadIdentity,
            PlayerSnapshot player,
            WorldSnapshot world,
            out SaveGame save,
            out string error)
            => TryCreate(
                SchemaVersion, mapName, wadIdentity, player, world,
                ThingSpawnRules.DefaultSkill, out save, out error);

        public static bool TryCreate(
            string mapName,
            string wadIdentity,
            PlayerSnapshot player,
            WorldSnapshot world,
            Skill skill,
            out SaveGame save,
            out string error)
            => TryCreate(
                SchemaVersion, mapName, wadIdentity, player, world,
                skill, out save, out error);

        public static bool TryCreate(
            int version,
            string mapName,
            string wadIdentity,
            PlayerSnapshot player,
            WorldSnapshot world,
            out SaveGame save,
            out string error)
            => TryCreate(
                version, mapName, wadIdentity, player, world,
                ThingSpawnRules.DefaultSkill, out save, out error);

        public static bool TryCreate(
            int version,
            string mapName,
            string wadIdentity,
            PlayerSnapshot player,
            WorldSnapshot world,
            Skill skill,
            out SaveGame save,
            out string error)
        {
            save = null;
            error = null;

            if (version < FirstSupportedSchemaVersion || version > SchemaVersion)
            {
                error = "Unsupported save schema version: " + version;
                return false;
            }

            if (player == null)
            {
                error = "Player snapshot is required.";
                return false;
            }

            if (world == null)
            {
                error = "World snapshot is required.";
                return false;
            }

            if (string.IsNullOrEmpty(wadIdentity))
            {
                error = "WAD identity is required.";
                return false;
            }

            if (!CampaignRoute.TryNormalize(mapName, out string canonical))
            {
                error = "Invalid map name.";
                return false;
            }

            if (!SkillRules.IsDefined((int)skill))
            {
                error = "Invalid skill in save.";
                return false;
            }

            save = new SaveGame(version, canonical, wadIdentity, player, world, skill);
            return true;
        }

        public bool Equals(SaveGame other)
        {
            if (other is null) return false;
            return Version == other.Version
                   && string.Equals(MapName, other.MapName, StringComparison.Ordinal)
                   && string.Equals(WadIdentity, other.WadIdentity, StringComparison.Ordinal)
                   && Skill == other.Skill
                   && Equals(Player, other.Player)
                   && Equals(World, other.World);
        }

        public override bool Equals(object obj) => Equals(obj as SaveGame);

        public override int GetHashCode() =>
            HashCode.Combine(Version, MapName, WadIdentity, (int)Skill,
                Player?.GetHashCode() ?? 0, World?.GetHashCode() ?? 0);
    }
}
