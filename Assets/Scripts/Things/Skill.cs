namespace Doom.Things
{
    /// Game skill (skill_t in doomdef.h): sk_baby .. sk_nightmare. The value
    /// order is the vanilla one, so it doubles as the save-file byte.
    public enum Skill
    {
        Baby = 0,      // I'm too young to die
        Easy = 1,      // Hey, not too rough
        Medium = 2,    // Hurt me plenty
        Hard = 3,      // Ultra-Violence
        Nightmare = 4, // Nightmare!
    }
}
