using System.Collections.Generic;

namespace Doom.Things
{
    /// doomednum -> MonsterDef for the E1 roster. Numbers from linuxdoom-1.10.
    public static class MonsterTable
    {
        static readonly Dictionary<int, MonsterDef> Defs = new Dictionary<int, MonsterDef>
        {
            [3004] = new MonsterDef // POSS, zombieman
            {
                Speed = 8, PainChance = 200, ReactionMoves = 8,
                MeleeMod = 0, MeleeMult = 0, HitscanCount = 1, HasMissile = false,
                Stand = new MonsterSeq(new[] { 0, 1 }, new[] { 10, 10 }),
                Run = new MonsterSeq(new[] { 0, 0, 1, 1, 2, 2, 3, 3 },
                                     new[] { 4, 4, 4, 4, 4, 4, 4, 4 }),
                Attack = new MonsterSeq(new[] { 4, 5, 4 }, new[] { 10, 8, 8 }),
                FireIndex = 1,
                Pain = new MonsterSeq(new[] { 6, 6 }, new[] { 3, 3 }),
                Death = new MonsterSeq(new[] { 7, 8, 9, 10 }, new[] { 5, 5, 5, 5 }),
                XDeath = new MonsterSeq(new[] { 12, 13, 14, 15, 16, 17, 18, 19 },
                                        new[] { 5, 5, 5, 5, 5, 5, 5, 5 }),
                XDeathCorpseFrame = 20,
                Sounds = new MonsterSoundSet
                {
                    Sight = new[] { "DSPOSIT1", "DSPOSIT2", "DSPOSIT3" },
                    Active = "DSPOSACT",
                    RangedAttack = "DSPISTOL",
                    MeleeAttack = null,
                    Pain = "DSPOPAIN",
                    Death = new[] { "DSPODTH1", "DSPODTH2", "DSPODTH3" },
                },
            },
            [9] = new MonsterDef // SPOS, shotgun guy
            {
                Speed = 8, PainChance = 170, ReactionMoves = 8,
                MeleeMod = 0, MeleeMult = 0, HitscanCount = 3, HasMissile = false,
                Stand = new MonsterSeq(new[] { 0, 1 }, new[] { 10, 10 }),
                Run = new MonsterSeq(new[] { 0, 0, 1, 1, 2, 2, 3, 3 },
                                     new[] { 3, 3, 3, 3, 3, 3, 3, 3 }),
                Attack = new MonsterSeq(new[] { 4, 5, 4 }, new[] { 10, 10, 10 }),
                FireIndex = 1,
                Pain = new MonsterSeq(new[] { 6, 6 }, new[] { 3, 3 }),
                Death = new MonsterSeq(new[] { 7, 8, 9, 10 }, new[] { 5, 5, 5, 5 }),
                XDeath = new MonsterSeq(new[] { 12, 13, 14, 15, 16, 17, 18, 19 },
                                        new[] { 5, 5, 5, 5, 5, 5, 5, 5 }),
                XDeathCorpseFrame = 20,
                Sounds = new MonsterSoundSet
                {
                    Sight = new[] { "DSPOSIT1", "DSPOSIT2", "DSPOSIT3" },
                    Active = "DSPOSACT",
                    RangedAttack = "DSSHOTGN",
                    MeleeAttack = null,
                    Pain = "DSPOPAIN",
                    Death = new[] { "DSPODTH1", "DSPODTH2", "DSPODTH3" },
                },
            },
            [3001] = new MonsterDef // TROO, imp
            {
                Speed = 8, PainChance = 200, ReactionMoves = 8,
                MeleeMod = 8, MeleeMult = 3, HitscanCount = 0, HasMissile = true,
                MissileSpeed = 10, MissileImpactMod = 8, MissileImpactMult = 3,
                MissileRadius = 6, MissileSpawnHeight = 32, MissileSprite = "BAL1",
                MissileFlyFrames = new[] { 0, 1 }, MissileFlyTics = new[] { 4, 4 },
                MissileExplodeFrames = new[] { 2, 3, 4 }, MissileExplodeTics = new[] { 6, 6, 6 },
                Stand = new MonsterSeq(new[] { 0, 1 }, new[] { 10, 10 }),
                Run = new MonsterSeq(new[] { 0, 0, 1, 1, 2, 2, 3, 3 },
                                     new[] { 3, 3, 3, 3, 3, 3, 3, 3 }),
                Attack = new MonsterSeq(new[] { 4, 5, 6 }, new[] { 8, 8, 6 }),
                FireIndex = 2,
                Pain = new MonsterSeq(new[] { 7, 7 }, new[] { 2, 2 }),
                Death = new MonsterSeq(new[] { 8, 9, 10, 11 }, new[] { 8, 8, 6, 6 }),
                XDeath = new MonsterSeq(new[] { 13, 14, 15, 16, 17, 18, 19 },
                                        new[] { 5, 5, 5, 5, 5, 5, 5 }),
                XDeathCorpseFrame = 20,
                Sounds = new MonsterSoundSet
                {
                    Sight = new[] { "DSBGSIT1", "DSBGSIT2" },
                    Active = "DSDMACT",
                    RangedAttack = "DSFIRSHT",
                    MeleeAttack = "DSCLAW",
                    Pain = "DSDMPAIN",
                    Death = new[] { "DSBGDTH1", "DSBGDTH2" },
                },
            },
            [3002] = new MonsterDef // SARG, demon
            {
                Speed = 10, PainChance = 180, ReactionMoves = 8,
                MeleeMod = 10, MeleeMult = 4, HitscanCount = 0, HasMissile = false,
                Stand = new MonsterSeq(new[] { 0, 1 }, new[] { 10, 10 }),
                Run = new MonsterSeq(new[] { 0, 0, 1, 1, 2, 2, 3, 3 },
                                     new[] { 2, 2, 2, 2, 2, 2, 2, 2 }),
                Attack = new MonsterSeq(new[] { 4, 5, 6 }, new[] { 8, 8, 8 }),
                FireIndex = 2,
                Pain = new MonsterSeq(new[] { 7, 7 }, new[] { 2, 2 }),
                Death = new MonsterSeq(new[] { 8, 9, 10, 11, 12 }, new[] { 8, 8, 4, 4, 4 }),
                Sounds = new MonsterSoundSet
                {
                    Sight = new[] { "DSSGTSIT" },
                    Active = "DSDMACT",
                    RangedAttack = null,
                    MeleeAttack = "DSSGTATK",
                    Pain = "DSDMPAIN",
                    Death = new[] { "DSSGTDTH" },
                },
            },
            // Spectre: same AI as demon (MF_SHADOW rendering deferred).
            [58] = new MonsterDef
            {
                Speed = 10, PainChance = 180, ReactionMoves = 8,
                MeleeMod = 10, MeleeMult = 4, HitscanCount = 0, HasMissile = false,
                Stand = new MonsterSeq(new[] { 0, 1 }, new[] { 10, 10 }),
                Run = new MonsterSeq(new[] { 0, 0, 1, 1, 2, 2, 3, 3 },
                                     new[] { 2, 2, 2, 2, 2, 2, 2, 2 }),
                Attack = new MonsterSeq(new[] { 4, 5, 6 }, new[] { 8, 8, 8 }),
                FireIndex = 2,
                Pain = new MonsterSeq(new[] { 7, 7 }, new[] { 2, 2 }),
                Death = new MonsterSeq(new[] { 8, 9, 10, 11, 12 }, new[] { 8, 8, 4, 4, 4 }),
                Sounds = new MonsterSoundSet
                {
                    Sight = new[] { "DSSGTSIT" },
                    Active = "DSDMACT",
                    RangedAttack = null,
                    MeleeAttack = "DSSGTATK",
                    Pain = "DSDMPAIN",
                    Death = new[] { "DSSGTDTH" },
                },
            },
            [3003] = new MonsterDef // BOSS, baron of hell
            {
                Speed = 8, PainChance = 50, ReactionMoves = 8,
                // A_BruisAttack: (P_Random()%8+1)*10 → 10..80
                MeleeMod = 8, MeleeMult = 10, HitscanCount = 0, HasMissile = true,
                MissileSpeed = 15, MissileImpactMod = 8, MissileImpactMult = 8,
                MissileRadius = 6, MissileSpawnHeight = 32, MissileSprite = "BAL7",
                MissileFlyFrames = new[] { 0, 1 }, MissileFlyTics = new[] { 4, 4 },
                MissileExplodeFrames = new[] { 2, 3, 4 }, MissileExplodeTics = new[] { 6, 6, 6 },
                Stand = new MonsterSeq(new[] { 0, 1 }, new[] { 10, 10 }),
                Run = new MonsterSeq(new[] { 0, 0, 1, 1, 2, 2, 3, 3 },
                                     new[] { 3, 3, 3, 3, 3, 3, 3, 3 }),
                Attack = new MonsterSeq(new[] { 4, 5, 6 }, new[] { 8, 8, 8 }),
                FireIndex = 2,
                Pain = new MonsterSeq(new[] { 7, 7 }, new[] { 2, 2 }),
                Death = new MonsterSeq(new[] { 8, 9, 10, 11, 12, 13, 14 },
                                       new[] { 8, 8, 8, 8, 8, 8, 8 }),
                Sounds = new MonsterSoundSet
                {
                    Sight = new[] { "DSBRSSIT" },
                    Active = "DSDMACT",
                    RangedAttack = "DSFIRSHT",
                    MeleeAttack = "DSCLAW",
                    Pain = "DSDMPAIN",
                    Death = new[] { "DSBRSDTH" },
                },
            },
        };

        public static bool TryGet(int doomEdNum, out MonsterDef def)
            => Defs.TryGetValue(doomEdNum, out def);

        /// G_InitNew missile speed on nightmare (BRUISERSHOT, TROOPSHOT):
        /// `mobjinfo[MT_TROOPSHOT].speed = 20*FRACUNIT`.
        public const int NightmareMissileSpeed = 20;

        static readonly Dictionary<int, MonsterDef> NightmareDefs = BuildNightmare();

        /// The roster as G_InitNew leaves it for the skill: nightmare halves
        /// the demon's S_SARG_RUN1..S_SARG_PAIN2 tics (run, attack, pain; the
        /// spectre shares those states) and speeds monster missiles up to 20.
        public static bool TryGet(int doomEdNum, Skill skill, out MonsterDef def)
            => (skill == Skill.Nightmare ? NightmareDefs : Defs).TryGetValue(doomEdNum, out def);

        static Dictionary<int, MonsterDef> BuildNightmare()
        {
            var fast = new Dictionary<int, MonsterDef>(Defs.Count);
            foreach (var entry in Defs)
            {
                var def = entry.Value;
                if (entry.Key == 3002 || entry.Key == 58)
                    def = def with
                    {
                        Run = HalveTics(def.Run),
                        Attack = HalveTics(def.Attack),
                        Pain = HalveTics(def.Pain),
                    };
                if (def.HasMissile)
                    def = def with { MissileSpeed = NightmareMissileSpeed };
                fast[entry.Key] = def;
            }
            return fast;
        }

        static MonsterSeq HalveTics(MonsterSeq seq)
        {
            var tics = new int[seq.Tics.Length];
            for (int i = 0; i < tics.Length; i++) tics[i] = seq.Tics[i] >> 1;
            return new MonsterSeq(seq.Frames, tics);
        }
    }
}
