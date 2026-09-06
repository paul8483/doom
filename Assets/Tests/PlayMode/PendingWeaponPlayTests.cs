using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Doom.Game;
using Doom.MapBuild;

namespace Doom.Stage3.PlayTests
{
    /// A_WeaponReady: a pending weapon on an idle gun switches on the next
    /// tic. Only a restored save leaves one queued while idle; it used to sit
    /// there until the player fired once.
    public class PendingWeaponPlayTests
    {
        [SetUp]
        public void SetUp()
        {
            LogAssert.ignoreFailingMessages = true;
            MapLoader.MapNameOverride = null;
            GameSessionHost.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            LogAssert.ignoreFailingMessages = false;
            GameSessionHost.ResetForTests();
        }

        [UnityTest]
        public IEnumerator Pending_weapon_queued_while_idle_is_raised_on_the_next_tic()
        {
            Time.captureDeltaTime = 1f / 35f;
            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            yield return null; yield return null;
            for (int i = 0; i < 90; i++) yield return null;

            var weapons = GameObject.Find("Player").GetComponent<PlayerWeapons>();
            Assert.That(weapons, Is.Not.Null);
            Assert.That(weapons.Loadout.Current, Is.EqualTo(WeaponId.Pistol));
            Assert.That(weapons.Loadout.Give(WeaponId.Shotgun), Is.True);
            weapons.Ammo.Add(AmmoType.Shells, 8);
            // P_GiveWeapon brings the new gun up; go back to the pistol first.
            Assert.That(weapons.Loadout.TrySelect(WeaponId.Pistol), Is.True);
            weapons.Loadout.ClearPending();
            yield return null;
            Assert.That(weapons.Loadout.Current, Is.EqualTo(WeaponId.Pistol));

            // What a loaded save does: the gun is idle and a switch is queued.
            Assert.That(weapons.Loadout.TryQueuePending(WeaponId.Shotgun), Is.True);
            Assert.That(weapons.Loadout.HasPending, Is.True);
            Assert.That(weapons.Loadout.Current, Is.EqualTo(WeaponId.Pistol), "nothing until the tic runs");

            for (int i = 0; i < 3; i++) yield return null;
            Assert.That(weapons.Loadout.Current, Is.EqualTo(WeaponId.Shotgun), "switched without a shot");
            Assert.That(weapons.Loadout.HasPending, Is.False);
        }
    }
}
