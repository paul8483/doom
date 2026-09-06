namespace Doom.Game
{
    /// Frame choices of the short-lived hit sprites (p_mobj.c) and the
    /// teleport fog (info.c S_TFOG, p_telept.c).
    public static class HitEffectRules
    {
        /// P_SpawnPuff: `if (attackrange == MELEERANGE) th->state = S_PUFF3` —
        /// a punch or saw hit skips the first two frames of PUFF A–D.
        public static int[] PuffFrames(bool melee) =>
            melee ? new[] { 2, 3 } : new[] { 0, 1, 2, 3 };

        /// P_SpawnBlood: BLUD runs C → B → A; `damage <= 12 && damage >= 9`
        /// starts at S_BLOOD2 (B), `damage < 9` at S_BLOOD3 (A).
        public static int[] BloodFrames(int damage) =>
            damage > 12 ? new[] { 2, 1, 0 }
            : damage >= 9 ? new[] { 1, 0 }
            : new[] { 0 };

        /// S_TFOG: A B A B C D E F G H I J, 6 tics each.
        public static readonly int[] TeleportFogFrames = { 0, 1, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 };
        public const int TeleportFogTics = 6;

        /// EV_Teleport: the destination fog is spawned 20 units ahead of the
        /// landing along its angle; the source fog sits where the thing was.
        public const float TeleportFogOffsetDoom = 20f;

        /// EV_Teleport: `if (thing->player) thing->reactiontime = 18` — the
        /// player cannot move or turn for 18 tics after arriving.
        public const int PlayerTeleportReactionTics = 18;
    }
}
