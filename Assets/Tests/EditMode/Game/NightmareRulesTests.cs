using System.Linq;
using NUnit.Framework;
using Doom.Game;
using Doom.Things;

namespace Doom.Game.Tests
{
    /// Nightmare against linuxdoom-1.10: G_InitNew's faster tables, A_Chase's
    /// skill checks and P_MobjThinker's corpse branch.
    public class NightmareRulesTests
    {
        static MonsterBrain New(int ed, FakeMonsterWorld w, bool nightmare)
        {
            MonsterTable.TryGet(ed, nightmare ? Skill.Nightmare : Skill.Hard, out var def);
            return new MonsterBrain(def, new DoomRandom(0), w, ambush: false, nightmare: nightmare);
        }

        static FakeMonsterWorld Awake(float dist) =>
            new FakeMonsterWorld { SeesFront = true, Dist = dist, Dx = dist };

        static int TicsToFirst(MonsterBrain b, FakeMonsterWorld w, string entry, int limit)
        {
            for (int i = 0; i < limit; i++)
            {
                if (w.Log.Any(s => s.StartsWith(entry))) return i;
                b.Tick();
            }
            return limit;
        }

        static void KillToCorpse(MonsterBrain b)
        {
            b.NotifyKilled();
            for (int i = 0; i < 200 && b.State != MonsterState.Dead; i++) b.Tick();
            Assert.That(b.State, Is.EqualTo(MonsterState.Dead));
        }

        [Test]
        public void Tables_only_change_on_nightmare()
        {
            foreach (int ed in new[] { 3004, 9, 3001, 3002, 58, 3003 })
            {
                MonsterTable.TryGet(ed, out var normal);
                MonsterTable.TryGet(ed, Skill.Hard, out var hard);
                Assert.That(hard, Is.SameAs(normal), $"{ed}: UV uses the plain table");
                MonsterTable.TryGet(ed, Skill.Nightmare, out var fast);

                bool demon = ed == 3002 || ed == 58;
                int div = demon ? 2 : 1;
                Assert.That(fast.Run.Tics, Is.EqualTo(normal.Run.Tics.Select(t => t / div)), $"{ed} run");
                Assert.That(fast.Attack.Tics, Is.EqualTo(normal.Attack.Tics.Select(t => t / div)), $"{ed} attack");
                Assert.That(fast.Pain.Tics, Is.EqualTo(normal.Pain.Tics.Select(t => t / div)), $"{ed} pain");
                Assert.That(fast.Death.Tics, Is.EqualTo(normal.Death.Tics), $"{ed} death");
                Assert.That(fast.Stand.Tics, Is.EqualTo(normal.Stand.Tics), $"{ed} stand");
                Assert.That(fast.MissileSpeed, Is.EqualTo(normal.HasMissile ? 20 : 0), $"{ed} missile");
            }
            MonsterTable.TryGet(3001, out var imp);
            Assert.That(imp.MissileSpeed, Is.EqualTo(10), "the shared table is untouched");
        }

        [Test]
        public void Fires_sooner_and_more_often()
        {
            var wHard = Awake(100f);
            var wFast = Awake(100f);
            var hard = New(3004, wHard, nightmare: false);
            var fast = New(3004, wFast, nightmare: true);
            hard.NotifyNoise();
            fast.NotifyNoise();
            int first = TicsToFirst(fast, wFast, "hitscan", 2000);
            Assert.That(first, Is.LessThan(TicsToFirst(hard, wHard, "hitscan", 2000)));
            for (int i = 0; i < 35 * 60; i++) { hard.Tick(); fast.Tick(); }
            int nHard = wHard.Log.Count(s => s.StartsWith("hitscan"));
            int nFast = wFast.Log.Count(s => s.StartsWith("hitscan"));
            Assert.That(nFast, Is.GreaterThan(nHard * 3 / 2), $"nightmare {nFast} vs hard {nHard}");
        }

        [Test]
        public void Corpse_waits_twelve_seconds_then_rises_asleep_with_reaction_18()
        {
            var w = new FakeMonsterWorld();
            var b = New(3004, w, nightmare: true);
            KillToCorpse(b);
            for (int i = 1; i < SkillRules.RespawnMinTics; i++) b.Tick();
            Assert.That(w.Log, Has.None.StartsWith("respawn"), "not before 12 seconds");

            int waited = TicsToFirst(b, w, "respawn", 35 * 600);
            Assert.That(waited, Is.LessThan(35 * 600));
            Assert.That(b.State, Is.EqualTo(MonsterState.Sleep));
            b.Capture(out _, out _, out _, out _, out int moves, out int reaction, out _, out _);
            Assert.That(moves, Is.Zero);
            Assert.That(reaction, Is.EqualTo(18));
            b.NotifyNoise();
            b.Capture(out var state, out _, out _, out _, out _, out reaction, out _, out _);
            Assert.That(state, Is.EqualTo(MonsterState.Chase));
            Assert.That(reaction, Is.InRange(17, 18), "waking keeps the respawn delay");

            KillToCorpse(b);
        }

        [Test]
        public void Blocked_spot_keeps_the_corpse_and_retries()
        {
            var w = new FakeMonsterWorld { RespawnBlocked = true };
            var b = New(3004, w, nightmare: true);
            KillToCorpse(b);
            TicsToFirst(b, w, "respawn-blocked", 35 * 600);
            Assert.That(w.Log, Has.Some.EqualTo("respawn-blocked"));
            Assert.That(b.State, Is.EqualTo(MonsterState.Dead));
            w.RespawnBlocked = false;
            w.Log.Clear();
            Assert.That(TicsToFirst(b, w, "respawn", 35 * 600), Is.LessThan(35 * 600));
            Assert.That(b.State, Is.EqualTo(MonsterState.Sleep));
        }

        [Test]
        public void Other_skills_leave_corpses_alone()
        {
            var w = new FakeMonsterWorld();
            var b = New(3004, w, nightmare: false);
            KillToCorpse(b);
            for (int i = 0; i < 35 * 600; i++) b.Tick();
            Assert.That(b.State, Is.EqualTo(MonsterState.Dead));
            Assert.That(w.Log, Has.None.StartsWith("respawn"));
        }

        [Test]
        public void Repeat_kills_exceed_the_total_and_survive_a_restore()
        {
            var s = new LevelStats();
            s.SetTotals(2, 0, 0);
            Assert.That(s.TryRegisterRepeatKill(0), Is.False, "never killed yet");
            s.TryRegisterKill(0);
            s.TryRegisterKill(1);
            Assert.That(s.TryRegisterRepeatKill(0), Is.True);
            Assert.That(s.Kills, Is.EqualTo(3));
            var snap = s.Snapshot();
            Assert.That(snap.KillPercent, Is.EqualTo(150));

            var r = new LevelStats();
            r.RestoreIds(2, 0, 0, 0, s.CaptureKillIds(), null, null, snap.Kills);
            Assert.That(r.Kills, Is.EqualTo(3));
            r.Reset();
            Assert.That(r.Kills, Is.Zero);
        }
    }
}
