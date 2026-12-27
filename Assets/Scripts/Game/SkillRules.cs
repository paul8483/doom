using Doom.Things;

namespace Doom.Game
{
    /// Skill-dependent gameplay rules from the vanilla source. Thing spawning
    /// (the skill bits) lives in <see cref="ThingSpawnRules"/>, nightmare's
    /// faster tables in <see cref="MonsterTable"/>, its AI in MonsterBrain.
    public static class SkillRules
    {
        /// P_DamageMobj: `if (player && gameskill == sk_baby) damage >>= 1;`
        /// applied before armor, to every damage source (floors and crushers
        /// included). Integer halving, so 1 point of damage becomes none.
        public static int PlayerDamage(Skill skill, int damage) =>
            skill == Skill.Baby ? damage >> 1 : damage;

        /// P_GiveAmmo: `if (gameskill == sk_baby || gameskill == sk_nightmare)
        /// num <<= 1;` every ammo grant, including weapon and backpack clips.
        public static int AmmoAmount(Skill skill, int amount) =>
            skill == Skill.Baby || skill == Skill.Nightmare ? amount << 1 : amount;

        /// G_InitNew: `respawnmonsters = (skill == sk_nightmare || respawnparm)`.
        public static bool RespawnsMonsters(Skill skill) => skill == Skill.Nightmare;

        /// P_MobjThinker: a corpse lies at least 12 seconds…
        public const int RespawnMinTics = 12 * 35;
        /// …then rolls once per 32 tics (`if (leveltime & 31) return`)…
        public const int RespawnRollMask = 31;
        /// …and stays down when `P_Random () > 4`.
        public const int RespawnRollMax = 4;
        /// P_NightmareRespawn: `mo->reactiontime = 18`.
        public const int RespawnReactionMoves = 18;

        public static bool IsDefined(int raw) =>
            raw >= (int)Skill.Baby && raw <= (int)Skill.Nightmare;
    }
}
