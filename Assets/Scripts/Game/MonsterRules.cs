namespace Doom.Game
{
    /// Monster combat formulas (p_enemy.c, linuxdoom-1.10) over DoomRandom.
    public static class MonsterRules
    {
        public const float MeleeRangeDoom = 64f;   // MELEERANGE
        // Monster hitscan jitter: (P_Random()-P_Random())<<20 in BAM.
        const float SpreadUnitDeg = 360f / 4096f;

        /// Damage = ((P_Random() % mod) + 1) * mult.
        public static int RollDamage(DoomRandom r, int mod, int mult)
            => (r.Next() % mod + 1) * mult;

        public static float SpreadOffsetDeg(DoomRandom r)
            => (r.Next() - r.Next()) * SpreadUnitDeg;

        /// A_FaceTarget at an MF_SHADOW target: (P_Random()-P_Random())<<21, on
        /// top of the per-bullet spread. One roll per volley.
        public static float ShadowHitscanOffsetDeg(DoomRandom r)
            => (r.Next() - r.Next()) * 2f * SpreadUnitDeg;

        /// P_SpawnMissile at an MF_SHADOW target: (P_Random()-P_Random())<<20.
        public static float ShadowMissileOffsetDeg(DoomRandom r)
            => (r.Next() - r.Next()) * SpreadUnitDeg;

        /// P_CheckMeleeRange (distances in DOOM units, to target center).
        public static bool InMeleeRange(float dist, float targetRadius)
            => dist < MeleeRangeDoom - 20f + targetRadius;

        /// P_CheckMissileRange distance gate (sight/justHit/reaction are checked
        /// by the caller). Returns true when the monster decides to attack.
        public static bool CheckMissileRange(DoomRandom r, float dist, bool hasMelee)
        {
            dist -= 64f;
            if (!hasMelee) dist -= 128f;   // no melee attack -> keep shooting further out
            if (dist > 200f) dist = 200f;
            return r.Next() >= dist;
        }

        /// P_DamageMobj overkill gate: xdeathstate is used only when the health
        /// remaining after the hit is strictly below negative spawn health.
        public static bool ShouldUseExtremeDeath(
            int remainingHealth, int spawnHealth, bool hasSequence)
            => hasSequence && spawnHealth > 0 && remainingHealth < -spawnHealth;
    }
}
