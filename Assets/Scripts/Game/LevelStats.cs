using System;
using System.Collections.Generic;

namespace Doom.Game
{
    /// Immutable end-of-level stats snapshot for intermission.
    public readonly struct LevelStatsSnapshot
    {
        public readonly int Kills;
        public readonly int KillTotal;
        public readonly int Items;
        public readonly int ItemTotal;
        public readonly int Secrets;
        public readonly int SecretTotal;
        public readonly int Tics;

        public LevelStatsSnapshot(
            int kills, int killTotal, int items, int itemTotal,
            int secrets, int secretTotal, int tics)
        {
            Kills = kills;
            KillTotal = killTotal;
            Items = items;
            ItemTotal = itemTotal;
            Secrets = secrets;
            SecretTotal = secretTotal;
            Tics = tics;
        }

        public int KillPercent => Percent(Kills, KillTotal);
        public int ItemPercent => Percent(Items, ItemTotal);
        public int SecretPercent => Percent(Secrets, SecretTotal);

        static int Percent(int n, int total)
        {
            if (total <= 0) return 0;
            return (n * 100) / total;
        }
    }

    /// Pure level statistics. Events are deduped by id and never exceed totals,
    /// except kills of nightmare-respawned monsters (vanilla shows over 100%).
    public sealed class LevelStats
    {
        readonly HashSet<int> killIds = new HashSet<int>();
        readonly HashSet<int> itemIds = new HashSet<int>();
        readonly HashSet<int> secretIds = new HashSet<int>();

        int repeatKills;

        public int Kills => killIds.Count + repeatKills;
        public int KillTotal { get; private set; }
        public int Items => itemIds.Count;
        public int ItemTotal { get; private set; }
        public int Secrets => secretIds.Count;
        public int SecretTotal { get; private set; }
        public int Tics { get; private set; }

        public void SetTotals(int killTotal, int itemTotal, int secretTotal)
        {
            if (killTotal < 0) killTotal = 0;
            if (itemTotal < 0) itemTotal = 0;
            if (secretTotal < 0) secretTotal = 0;
            KillTotal = killTotal;
            ItemTotal = itemTotal;
            SecretTotal = secretTotal;
        }

        public void Reset()
        {
            killIds.Clear();
            itemIds.Clear();
            secretIds.Clear();
            repeatKills = 0;
            KillTotal = ItemTotal = SecretTotal = 0;
            Tics = 0;
        }

        /// Returns true the first time this kill id is registered (and under total).
        public bool TryRegisterKill(int thingIndex)
        {
            if (thingIndex < 0) return false;
            if (killIds.Count >= KillTotal) return false;
            return killIds.Add(thingIndex);
        }

        /// P_KillMobj bumps killcount on every MF_COUNTKILL death, so a monster
        /// that came back on nightmare counts again. False for an id that was
        /// never killed before (use <see cref="TryRegisterKill"/>).
        public bool TryRegisterRepeatKill(int thingIndex)
        {
            if (!killIds.Contains(thingIndex)) return false;
            repeatKills++;
            return true;
        }

        public bool TryRegisterItem(int thingIndex)
        {
            if (thingIndex < 0) return false;
            if (itemIds.Count >= ItemTotal) return false;
            return itemIds.Add(thingIndex);
        }

        public bool TryRegisterSecret(int sectorIndex)
        {
            if (sectorIndex < 0) return false;
            if (secretIds.Count >= SecretTotal) return false;
            return secretIds.Add(sectorIndex);
        }

        public void AdvanceTics(int tics)
        {
            if (tics <= 0) return;
            if (Tics > int.MaxValue - tics) Tics = int.MaxValue;
            else Tics += tics;
        }

        public LevelStatsSnapshot Snapshot() =>
            new LevelStatsSnapshot(
                Kills, KillTotal, Items, ItemTotal, Secrets, SecretTotal, Tics);

        /// Sorted unique ids for save/load. Empty when nothing registered.
        public int[] CaptureKillIds() => ToSortedArray(killIds);
        public int[] CaptureItemIds() => ToSortedArray(itemIds);
        public int[] CaptureSecretIds() => ToSortedArray(secretIds);

        public void RestoreIds(
            int killTotal, int itemTotal, int secretTotal, int tics,
            int[] kills, int[] items, int[] secrets, int killCount = 0)
        {
            Reset();
            SetTotals(killTotal, itemTotal, secretTotal);
            if (tics > 0) AdvanceTics(tics);
            if (kills != null)
                foreach (int id in kills) TryRegisterKill(id);
            // The saved count exceeds the unique ids by the repeat kills.
            repeatKills = Math.Max(0, killCount - killIds.Count);
            if (items != null)
                foreach (int id in items) TryRegisterItem(id);
            if (secrets != null)
                foreach (int id in secrets) TryRegisterSecret(id);
        }

        static int[] ToSortedArray(HashSet<int> set)
        {
            if (set.Count == 0) return Array.Empty<int>();
            var arr = new int[set.Count];
            set.CopyTo(arr);
            Array.Sort(arr);
            return arr;
        }

        /// MF_COUNTITEM doomednums present in the E1 pickup set.
        public static bool IsCountItem(int doomedNum) => doomedNum switch
        {
            2014 => true, // health bonus
            2015 => true, // armor bonus
            2013 => true, // soulsphere
            2023 => true, // berserk
            2024 => true, // blur sphere
            2025 => true, // radiation suit
            2026 => true, // computer map
            _ => false,
        };
    }
}
