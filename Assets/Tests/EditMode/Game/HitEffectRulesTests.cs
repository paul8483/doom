using NUnit.Framework;
using Doom.Game;

namespace Doom.Game.Tests
{
    /// P_SpawnPuff / P_SpawnBlood start frames and the S_TFOG sequence.
    public class HitEffectRulesTests
    {
        [Test]
        public void Ranged_puff_runs_A_to_D_melee_puff_starts_on_C()
        {
            Assert.That(HitEffectRules.PuffFrames(false), Is.EqualTo(new[] { 0, 1, 2, 3 }));
            Assert.That(HitEffectRules.PuffFrames(true), Is.EqualTo(new[] { 2, 3 }), "S_PUFF3 at MELEERANGE");
        }

        [TestCase(13, new[] { 2, 1, 0 })]
        [TestCase(100, new[] { 2, 1, 0 })]
        [TestCase(12, new[] { 1, 0 })]
        [TestCase(9, new[] { 1, 0 })]
        [TestCase(8, new[] { 0 })]
        [TestCase(1, new[] { 0 })]
        public void Blood_starts_later_for_lighter_hits(int damage, int[] expected)
        {
            Assert.That(HitEffectRules.BloodFrames(damage), Is.EqualTo(expected));
        }

        [Test]
        public void Teleport_fog_is_S_TFOG_at_six_tics_with_player_reaction_of_eighteen()
        {
            Assert.That(HitEffectRules.TeleportFogFrames,
                Is.EqualTo(new[] { 0, 1, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 }));
            Assert.That(HitEffectRules.TeleportFogTics, Is.EqualTo(6));
            Assert.That(HitEffectRules.PlayerTeleportReactionTics, Is.EqualTo(18));
            Assert.That(HitEffectRules.TeleportFogOffsetDoom, Is.EqualTo(20f));
        }
    }
}
