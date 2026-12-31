namespace Doom.Game
{
    /// Timed / level-permanent powerups. Berserk (pw_strength) never ticks down;
    /// iron feet (radiation suit) and partial invisibility (blur sphere) count
    /// down in DOOM tics.
    public sealed class PlayerPowers
    {
        public bool Berserk { get; private set; }
        public int IronFeetTics { get; private set; }
        public int InvisibilityTics { get; private set; }

        /// MF_SHADOW on the player: monsters aim wide while it lasts.
        public bool Invisible => InvisibilityTics > 0;

        /// R_DrawPSprite: the weapon is a shadow, and blinks for the last 4*32 tics.
        public bool WeaponIsShadow =>
            InvisibilityTics > 4 * 32 || (InvisibilityTics & 8) != 0;

        public void GiveBerserk() => Berserk = true;

        public void GiveIronFeet(int durationTics)
        {
            if (durationTics > IronFeetTics)
                IronFeetTics = durationTics;
        }

        public void GiveInvisibility(int durationTics)
        {
            if (durationTics > InvisibilityTics)
                InvisibilityTics = durationTics;
        }

        public void Advance(int tics)
        {
            if (tics <= 0) return;
            IronFeetTics = System.Math.Max(0, IronFeetTics - tics);
            InvisibilityTics = System.Math.Max(0, InvisibilityTics - tics);
        }

        public void Reset()
        {
            Berserk = false;
            IronFeetTics = 0;
            InvisibilityTics = 0;
        }

        public void Capture(out bool berserk, out int ironFeetTics)
        {
            berserk = Berserk;
            ironFeetTics = IronFeetTics;
        }

        public void Restore(bool berserk, int ironFeetTics, int invisibilityTics = 0)
        {
            Berserk = berserk;
            IronFeetTics = ironFeetTics < 0 ? 0 : ironFeetTics;
            InvisibilityTics = invisibilityTics < 0 ? 0 : invisibilityTics;
        }
    }
}
