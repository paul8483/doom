using NUnit.Framework;
using Doom.Game;
using Doom.Things;

namespace Doom.Game.Tests
{
    /// Vanilla skill modifiers: P_DamageMobj (baby halves player damage) and
    /// P_GiveAmmo (baby / nightmare double every ammo grant).
    public class SkillRulesTests
    {
        static PickupContext Fresh(Skill skill) => new PickupContext
        {
            Health = new HealthModel(),
            Ammo = new AmmoModel(),
            Loadout = new WeaponLoadout(),
            Keys = new KeyInventory(),
            Powers = new PlayerPowers(),
            Skill = skill,
        };

        [Test]
        public void Baby_halves_player_damage_with_integer_shift()
        {
            Assert.That(SkillRules.PlayerDamage(Skill.Baby, 20), Is.EqualTo(10));
            Assert.That(SkillRules.PlayerDamage(Skill.Baby, 5), Is.EqualTo(2));
            Assert.That(SkillRules.PlayerDamage(Skill.Baby, 1), Is.Zero, "damage >>= 1");
        }

        [TestCase(Skill.Easy)]
        [TestCase(Skill.Medium)]
        [TestCase(Skill.Hard)]
        [TestCase(Skill.Nightmare)]
        public void Other_skills_keep_player_damage(Skill skill)
        {
            Assert.That(SkillRules.PlayerDamage(skill, 20), Is.EqualTo(20));
            Assert.That(SkillRules.PlayerDamage(skill, 1), Is.EqualTo(1));
        }

        [TestCase(Skill.Baby, 10, 20)]
        [TestCase(Skill.Nightmare, 10, 20)]
        [TestCase(Skill.Easy, 10, 10)]
        [TestCase(Skill.Medium, 10, 10)]
        [TestCase(Skill.Hard, 10, 10)]
        public void Ammo_doubles_only_on_baby_and_nightmare(Skill skill, int given, int expected)
        {
            Assert.That(SkillRules.AmmoAmount(skill, given), Is.EqualTo(expected));
        }

        [Test]
        public void Clip_pickup_on_baby_gives_twenty_bullets()
        {
            var ctx = Fresh(Skill.Baby);
            Assert.That(ItemRules.TryPickup(2007, ctx), Is.True);
            Assert.That(ctx.Ammo.Get(AmmoType.Bullets), Is.EqualTo(AmmoModel.StartBullets + 20));
        }

        [Test]
        public void Dropped_clip_on_nightmare_halves_then_doubles()
        {
            // P_TouchSpecialThing halves clipammo for MF_DROPPED, P_GiveAmmo then
            // doubles it: 10 / 2 * 2 = 10 — same as a placed clip on UV.
            var ctx = Fresh(Skill.Nightmare);
            Assert.That(ItemRules.TryPickup(2007, ctx, dropped: true), Is.True);
            Assert.That(ctx.Ammo.Get(AmmoType.Bullets), Is.EqualTo(AmmoModel.StartBullets + 10));
        }

        [Test]
        public void Shotgun_pickup_on_baby_gives_sixteen_shells()
        {
            var ctx = Fresh(Skill.Baby);
            Assert.That(ItemRules.TryPickup(2001, ctx), Is.True);
            Assert.That(ctx.Loadout.Has(WeaponId.Shotgun), Is.True);
            Assert.That(ctx.Ammo.Get(AmmoType.Shells), Is.EqualTo(16));
        }

        [Test]
        public void Backpack_on_baby_hands_out_two_clips_of_each()
        {
            var ctx = Fresh(Skill.Baby);
            Assert.That(ItemRules.TryPickup(8, ctx), Is.True);
            Assert.That(ctx.Ammo.HasBackpack, Is.True);
            Assert.That(ctx.Ammo.Get(AmmoType.Bullets),
                Is.EqualTo(AmmoModel.StartBullets + 2 * AmmoModel.BackpackClipBullets));
            Assert.That(ctx.Ammo.Get(AmmoType.Shells), Is.EqualTo(2 * AmmoModel.BackpackClipShells));
            Assert.That(ctx.Ammo.Get(AmmoType.Rockets), Is.EqualTo(2 * AmmoModel.BackpackClipRockets));
            Assert.That(ctx.Ammo.Get(AmmoType.Cells), Is.EqualTo(2 * AmmoModel.BackpackClipCells));
        }

        [Test]
        public void Ultra_violence_pickups_are_unchanged()
        {
            var ctx = Fresh(Skill.Hard);
            Assert.That(ItemRules.TryPickup(2007, ctx), Is.True);
            Assert.That(ctx.Ammo.Get(AmmoType.Bullets), Is.EqualTo(AmmoModel.StartBullets + 10));
            Assert.That(ItemRules.TryPickup(8, ctx), Is.True);
            Assert.That(ctx.Ammo.Get(AmmoType.Shells), Is.EqualTo(AmmoModel.BackpackClipShells));
        }

        [Test]
        public void Pickup_context_defaults_to_the_port_skill()
        {
            Assert.That(new PickupContext().Skill, Is.EqualTo(ThingSpawnRules.DefaultSkill));
        }
    }
}
