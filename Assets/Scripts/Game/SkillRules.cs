using Doom.Things;

namespace Doom.Game
{
    /// Skill-dependent gameplay rules from the vanilla source. Thing spawning
    /// (the skill bits) lives in <see cref="ThingSpawnRules"/>. Nightmare's
    /// fast monsters and respawning are NOT ported (see CLAUDE.md).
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

        public static bool IsDefined(int raw) =>
            raw >= (int)Skill.Baby && raw <= (int)Skill.Nightmare;
    }
}
