using NUnit.Framework;
using Doom.Things;

namespace Doom.Things.Tests
{
    /// P_SpawnMapThing skill filter (doomdata.h MTF_* bits, skill_t).
    public class ThingSpawnRulesTests
    {
        [TestCase(Skill.Baby, ThingSpawnRules.SkillEasyBit)]
        [TestCase(Skill.Easy, ThingSpawnRules.SkillEasyBit)]
        [TestCase(Skill.Medium, ThingSpawnRules.SkillMediumBit)]
        [TestCase(Skill.Hard, ThingSpawnRules.SkillHardBit)]
        [TestCase(Skill.Nightmare, ThingSpawnRules.SkillHardBit)]
        public void Skill_bit_follows_P_SpawnMapThing(Skill skill, int expectedBit)
        {
            Assert.That(ThingSpawnRules.SkillBitFor(skill), Is.EqualTo(expectedBit));
        }

        [Test]
        public void Default_skill_is_ultra_violence()
        {
            // Editor auto-play and tests keep the roster the port always had.
            Assert.That(ThingSpawnRules.DefaultSkill, Is.EqualTo(Skill.Hard));
            Assert.That(ThingSpawnRules.DefaultSkillBit,
                Is.EqualTo(ThingSpawnRules.SkillBitFor(ThingSpawnRules.DefaultSkill)));
        }

        [Test]
        public void Thing_flagged_easy_only_spawns_on_baby_and_easy()
        {
            int flags = ThingSpawnRules.SkillEasyBit;
            Assert.That(ThingSpawnRules.ShouldSpawnSinglePlayer(flags, Skill.Baby), Is.True);
            Assert.That(ThingSpawnRules.ShouldSpawnSinglePlayer(flags, Skill.Easy), Is.True);
            Assert.That(ThingSpawnRules.ShouldSpawnSinglePlayer(flags, Skill.Medium), Is.False);
            Assert.That(ThingSpawnRules.ShouldSpawnSinglePlayer(flags, Skill.Hard), Is.False);
            Assert.That(ThingSpawnRules.ShouldSpawnSinglePlayer(flags, Skill.Nightmare), Is.False);
        }

        [Test]
        public void Thing_flagged_hard_only_spawns_on_hard_and_nightmare()
        {
            int flags = ThingSpawnRules.SkillHardBit | ThingSpawnRules.Ambush;
            Assert.That(ThingSpawnRules.ShouldSpawnSinglePlayer(flags, Skill.Easy), Is.False);
            Assert.That(ThingSpawnRules.ShouldSpawnSinglePlayer(flags, Skill.Medium), Is.False);
            Assert.That(ThingSpawnRules.ShouldSpawnSinglePlayer(flags, Skill.Hard), Is.True);
            Assert.That(ThingSpawnRules.ShouldSpawnSinglePlayer(flags, Skill.Nightmare), Is.True);
        }

        [Test]
        public void Not_single_never_spawns_on_any_skill()
        {
            int flags = ThingSpawnRules.SkillEasyBit | ThingSpawnRules.SkillMediumBit
                        | ThingSpawnRules.SkillHardBit | ThingSpawnRules.NotSingle;
            foreach (Skill skill in System.Enum.GetValues(typeof(Skill)))
                Assert.That(ThingSpawnRules.ShouldSpawnSinglePlayer(flags, skill), Is.False, skill.ToString());
        }
    }
}
