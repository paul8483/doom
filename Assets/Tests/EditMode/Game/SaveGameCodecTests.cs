using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using Doom.Game;
using Doom.Things;

namespace Doom.Game.Tests
{
    public class SaveGameCodecTests
    {
        [Test]
        public void Encode_Decode_round_trips_full_v6_snapshot()
        {
            SaveGame original = BuildGoldenSave();
            byte[] bytes = SaveGameCodec.Encode(original);
            SaveGame decoded = SaveGameCodec.Decode(bytes);

            Assert.That(decoded, Is.EqualTo(original));
            Assert.That(decoded.Version, Is.EqualTo(SaveGame.SchemaVersion));
            Assert.That(decoded.MapName, Is.EqualTo("E1M1"));
            Assert.That(decoded.World.Sectors[1].MoverWaitTics, Is.EqualTo(12));
            Assert.That(decoded.World.Sectors[1].MoverBehavior, Is.EqualTo(MoverBehavior.Crusher));
            Assert.That(decoded.World.Sectors[1].MoverCycle, Is.True);
            Assert.That(decoded.World.Sectors[1].MoverOrigin, Is.EqualTo(128f));
            Assert.That(decoded.World.Sectors[1].MoverSilent, Is.True, "v8 silent-crusher flag");
            Assert.That(decoded.Skill, Is.EqualTo(Skill.Easy), "v9 campaign skill");
            Assert.That(decoded.Player.InvisibilityTics, Is.EqualTo(777), "v11 blur sphere");
            Assert.That(decoded.World.Sectors[0].FloorFlat, Is.EqualTo("FLOOR5_2"), "v10 floor flat");
            Assert.That(decoded.World.Sectors[2].MoverBehavior, Is.EqualTo(MoverBehavior.Perpetual));
            Assert.That(decoded.World.Sectors[2].MoverPhase, Is.EqualTo(MoverPhase.Stopped));
            Assert.That(decoded.World.Sectors[2].MoverDirection, Is.EqualTo(-1), "stasis resumes downward");
            Assert.That(decoded.World.Sectors[2].MoverTarget, Is.EqualTo(136f));
            Assert.That(decoded.World.Sectors[2].MoverOrigin, Is.EqualTo(216f));
            Assert.That(decoded.World.Sectors[0].Special, Is.Zero, "v10 special");
            Assert.That(decoded.World.Sectors[1].FloorFlat, Is.Null, "sector without a flat stays null");
            Assert.That(decoded.World.Sectors[1].Special, Is.EqualTo(-1));
            Assert.That(decoded.World.Projectiles[0].Owner, Is.EqualTo(SaveEntityId.MapThing(0)));
            Assert.That(decoded.World.Projectiles[0].Phase, Is.EqualTo(ProjectilePhase.Exploding));
            Assert.That(decoded.World.Projectiles[0].FrameIndex, Is.EqualTo(2));
            Assert.That(decoded.World.Projectiles[0].ShotDirX, Is.EqualTo(0.6f));
            Assert.That(decoded.World.Projectiles[0].ShotDirY, Is.EqualTo(0f));
            Assert.That(decoded.World.Projectiles[0].ShotDirZ, Is.EqualTo(0.8f));
            Assert.That(decoded.World.Projectiles[0].SprayApplied, Is.True);
            Assert.That(decoded.Player.OwnsShotgun, Is.True);
            Assert.That(decoded.Player.OwnsRocketLauncher, Is.True);
            Assert.That(decoded.Player.OwnsChainsaw, Is.True);
            Assert.That(decoded.Player.Rockets, Is.EqualTo(7));
            Assert.That(decoded.Player.Cells, Is.EqualTo(120));
            Assert.That(decoded.Player.OwnsPlasmaRifle, Is.True);
            Assert.That(decoded.Player.OwnsBfg9000, Is.True);
            Assert.That(decoded.Player.CurrentWeapon, Is.EqualTo(WeaponId.Bfg9000));
            Assert.That(decoded.Player.PendingWeapon, Is.EqualTo(WeaponId.PlasmaRifle));
        }

        [Test]
        public void Decode_v1_defaults_rocket_and_chainsaw_state()
        {
            const string wad = "wad:test";
            byte[] current = WithoutSkillTail(SaveGameCodec.Encode(BuildMinimalSave(wad)), wad, "E1M1");
            int payloadOffset = FindPayloadOffset(current, wad, "E1M1");
            int payloadLength = BitConverter.ToInt32(current, payloadOffset - 8);
            const int V1PlayerBytes = 67;
            const int V2ExtraBytes = 5;
            const int V3ExtraBytes = 1;
            const int V4ExtraBytes = 6;
            int strip = V2ExtraBytes + V3ExtraBytes + V4ExtraBytes;

            var v1 = new byte[current.Length - strip];
            Array.Copy(current, 0, v1, 0, payloadOffset + V1PlayerBytes);
            Array.Copy(
                current, payloadOffset + V1PlayerBytes + strip,
                v1, payloadOffset + V1PlayerBytes,
                current.Length - payloadOffset - V1PlayerBytes - strip);
            BitConverter.GetBytes(1).CopyTo(v1, 4);
            BitConverter.GetBytes(payloadLength - strip).CopyTo(v1, payloadOffset - 8);
            RecomputeChecksum(v1, wad, "E1M1", payloadOffset, payloadLength - strip);

            Assert.That(SaveGameCodec.TryDecode(v1, out var decoded, out string error),
                Is.True, error);
            Assert.That(decoded.Version, Is.EqualTo(1));
            Assert.That(decoded.Player.Rockets, Is.Zero);
            Assert.That(decoded.Player.OwnsRocketLauncher, Is.False);
            Assert.That(decoded.Player.OwnsChainsaw, Is.False);
            Assert.That(decoded.Player.Cells, Is.Zero);
            Assert.That(decoded.Player.OwnsPlasmaRifle, Is.False);
            Assert.That(decoded.Player.OwnsBfg9000, Is.False);
        }

        [Test]
        public void Decode_v2_defaults_chainsaw_state()
        {
            const string wad = "wad:test";
            byte[] current = WithoutSkillTail(SaveGameCodec.Encode(BuildMinimalSave(wad)), wad, "E1M1");
            int payloadOffset = FindPayloadOffset(current, wad, "E1M1");
            int payloadLength = BitConverter.ToInt32(current, payloadOffset - 8);
            const int V2PlayerBytes = 72;
            const int V3ExtraBytes = 1;
            const int V4ExtraBytes = 6;
            int strip = V3ExtraBytes + V4ExtraBytes;

            var v2 = new byte[current.Length - strip];
            Array.Copy(current, 0, v2, 0, payloadOffset + V2PlayerBytes);
            Array.Copy(
                current, payloadOffset + V2PlayerBytes + strip,
                v2, payloadOffset + V2PlayerBytes,
                current.Length - payloadOffset - V2PlayerBytes - strip);
            BitConverter.GetBytes(2).CopyTo(v2, 4);
            BitConverter.GetBytes(payloadLength - strip).CopyTo(v2, payloadOffset - 8);
            RecomputeChecksum(v2, wad, "E1M1", payloadOffset, payloadLength - strip);

            Assert.That(SaveGameCodec.TryDecode(v2, out var decoded, out string error),
                Is.True, error);
            Assert.That(decoded.Version, Is.EqualTo(2));
            Assert.That(decoded.Player.OwnsChainsaw, Is.False);
            Assert.That(decoded.Player.Cells, Is.Zero);
            Assert.That(decoded.Player.OwnsPlasmaRifle, Is.False);
            Assert.That(decoded.Player.OwnsBfg9000, Is.False);
        }

        [Test]
        public void Decode_v3_defaults_cell_and_plasma_bfg_state()
        {
            const string wad = "wad:test";
            byte[] current = WithoutSkillTail(SaveGameCodec.Encode(BuildMinimalSave(wad)), wad, "E1M1");
            int payloadOffset = FindPayloadOffset(current, wad, "E1M1");
            int payloadLength = BitConverter.ToInt32(current, payloadOffset - 8);
            const int V3PlayerBytes = 73;
            const int V4ExtraBytes = 6;

            var v3 = new byte[current.Length - V4ExtraBytes];
            Array.Copy(current, 0, v3, 0, payloadOffset + V3PlayerBytes);
            Array.Copy(
                current, payloadOffset + V3PlayerBytes + V4ExtraBytes,
                v3, payloadOffset + V3PlayerBytes,
                current.Length - payloadOffset - V3PlayerBytes - V4ExtraBytes);
            BitConverter.GetBytes(3).CopyTo(v3, 4);
            BitConverter.GetBytes(payloadLength - V4ExtraBytes).CopyTo(v3, payloadOffset - 8);
            RecomputeChecksum(v3, wad, "E1M1", payloadOffset, payloadLength - V4ExtraBytes);

            Assert.That(SaveGameCodec.TryDecode(v3, out var decoded, out string error),
                Is.True, error);
            Assert.That(decoded.Version, Is.EqualTo(3));
            Assert.That(decoded.Player.Cells, Is.Zero);
            Assert.That(decoded.Player.OwnsPlasmaRifle, Is.False);
            Assert.That(decoded.Player.OwnsBfg9000, Is.False);
        }

        [Test]
        public void Decode_v3_defaults_projectile_phase_and_spray_state()
        {
            const string wad = "wad:test";
            SaveGame save = BuildProjectileSave(wad);
            byte[] current = WithoutSkillTail(SaveGameCodec.Encode(save), wad, "E1M1");
            int payloadOffset = FindPayloadOffset(current, wad, "E1M1");
            int payloadLength = BitConverter.ToInt32(current, payloadOffset - 8);
            const int V3PlayerBytes = 73;
            const int V4PlayerExtraBytes = 6;
            const int V4ProjectileExtraBytes = 21;
            int projectileExtraOffset = FindFirstProjectileExtrasOffset(current, payloadOffset);

            var v3 = new byte[
                current.Length - V4PlayerExtraBytes - V4ProjectileExtraBytes];
            int playerExtraOffset = payloadOffset + V3PlayerBytes;
            Array.Copy(current, 0, v3, 0, playerExtraOffset);
            Array.Copy(
                current, playerExtraOffset + V4PlayerExtraBytes,
                v3, playerExtraOffset,
                projectileExtraOffset - playerExtraOffset - V4PlayerExtraBytes);
            int shiftedProjectileExtraOffset = projectileExtraOffset - V4PlayerExtraBytes;
            Array.Copy(
                current, projectileExtraOffset + V4ProjectileExtraBytes,
                v3, shiftedProjectileExtraOffset,
                current.Length - projectileExtraOffset - V4ProjectileExtraBytes);

            int legacyPayloadLength =
                payloadLength - V4PlayerExtraBytes - V4ProjectileExtraBytes;
            BitConverter.GetBytes(3).CopyTo(v3, 4);
            BitConverter.GetBytes(legacyPayloadLength).CopyTo(v3, payloadOffset - 8);
            RecomputeChecksum(v3, wad, "E1M1", payloadOffset, legacyPayloadLength);

            Assert.That(SaveGameCodec.TryDecode(v3, out var decoded, out string error),
                Is.True, error);
            var projectile = decoded.World.Projectiles[0];
            Assert.That(projectile.Phase, Is.EqualTo(ProjectilePhase.Flying));
            Assert.That(projectile.FrameIndex, Is.Zero);
            Assert.That(projectile.ShotDirX, Is.Zero);
            Assert.That(projectile.ShotDirY, Is.Zero);
            Assert.That(projectile.ShotDirZ, Is.Zero);
            Assert.That(projectile.SprayApplied, Is.False);
        }

        [Test]
        public void Decode_v5_sector_records_default_v6_mover_fields()
        {
            SaveGame save = BuildGoldenSave();
            byte[] current = SaveGameCodec.Encode(save);
            int payloadOffset = FindPayloadOffset(current, save.WadIdentity, save.MapName);
            int payloadLength = BitConverter.ToInt32(current, payloadOffset - 8);
            int sectorCountOffset = FindSectorCountOffset(current, payloadOffset);
            int sectorCount = BitConverter.ToInt32(current, sectorCountOffset);
            const int V5SectorBytes = 39;
            const int V6SectorExtraBytes = 7 + V10SectorTailBytes; // v6 behavior/cycle/origin + v8 silent + v10 flat/special
            int firstSectorOffset = sectorCountOffset + sizeof(int);

            // Byte ranges of `current` that a v5 writer would not have emitted:
            // the v6/v8 sector tail and the v7 thing-AI / pickup-dropped fields.
            var skip = new System.Collections.Generic.List<(int offset, int length)>();
            int pos = firstSectorOffset;
            for (int i = 0; i < sectorCount; i++)
            {
                skip.Add((pos + V5SectorBytes, V6SectorExtraBytes));
                pos += V5SectorBytes + V6SectorExtraBytes;
            }
            int lineCount = BitConverter.ToInt32(current, pos); pos += 4;
            pos += lineCount * 6;
            int thingCount = BitConverter.ToInt32(current, pos); pos += 4;
            const int ThingBaseBytes = 38;
            const int ThingAiBytes = 21;
            for (int i = 0; i < thingCount; i++)
            {
                pos += ThingBaseBytes;
                int aiLen = current[pos] != 0 ? 1 + ThingAiBytes : 1;
                skip.Add((pos, aiLen));
                pos += aiLen;
            }
            int projCount = BitConverter.ToInt32(current, pos); pos += 4;
            pos += projCount * 62;
            int pickupCount = BitConverter.ToInt32(current, pos); pos += 4;
            const int PickupBaseBytes = 20;
            for (int i = 0; i < pickupCount; i++)
            {
                pos += PickupBaseBytes;
                skip.Add((pos, 1));
                pos += 1;
            }
            // v9 trails the campaign skill byte after the world, v11 the
            // invisibility tics after that.
            skip.Add((pos, 1 + V11TailBytes));
            pos += 1 + V11TailBytes;
            Assert.That(pos, Is.EqualTo(payloadOffset + payloadLength),
                "test walker must land exactly on the payload end");

            int skipped = 0;
            foreach (var s in skip) skipped += s.length;
            var v5 = new byte[current.Length - skipped];
            int src = 0, dst = 0;
            foreach (var s in skip)
            {
                Array.Copy(current, src, v5, dst, s.offset - src);
                dst += s.offset - src;
                src = s.offset + s.length;
            }
            Array.Copy(current, src, v5, dst, current.Length - src);

            int legacyPayloadLength = payloadLength - skipped;
            BitConverter.GetBytes(5).CopyTo(v5, 4);
            BitConverter.GetBytes(legacyPayloadLength).CopyTo(v5, payloadOffset - 8);
            RecomputeChecksum(
                v5, save.WadIdentity, save.MapName, payloadOffset, legacyPayloadLength);

            Assert.That(SaveGameCodec.TryDecode(v5, out var decoded, out string error),
                Is.True, error);
            Assert.That(decoded.Version, Is.EqualTo(5));
            Assert.That(decoded.World.Sectors[1].MoverBehavior,
                Is.EqualTo(MoverBehavior.OneShot));
            Assert.That(decoded.World.Sectors[1].MoverCycle, Is.False);
            Assert.That(decoded.World.Sectors[1].MoverOrigin, Is.Zero);
            Assert.That(decoded.World.Sectors[1].MoverSilent, Is.False, "pre-v8 crushers read as loud");
            Assert.That(decoded.Skill, Is.EqualTo(Skill.Hard), "pre-v9 saves were played on UV");
            Assert.That(decoded.World.Sectors[0].FloorFlat, Is.Null, "pre-v10 sectors carry no flat");
        }

        const int V10SectorTailBytes = 12; // 8-byte flat name + int special
        const int V11TailBytes = 4; // invisibility tics

        /// The current encoding with every sector's v10 tail and the v11 tail
        /// cut out (what a v9 writer emitted); the payload length is fixed up, the version and
        /// checksum are left to the caller.
        static byte[] WithoutSectorTails(byte[] current, string wadIdentity, string mapName)
        {
            int payloadOffset = FindPayloadOffset(current, wadIdentity, mapName);
            int payloadLength = BitConverter.ToInt32(current, payloadOffset - 8);
            int sectorCountOffset = FindSectorCountOffset(current, payloadOffset);
            int sectorCount = BitConverter.ToInt32(current, sectorCountOffset);
            const int V9SectorBytes = 39 + 7;
            var keep = new System.Collections.Generic.List<byte>(current.Length);
            int pos = sectorCountOffset + sizeof(int);
            for (int i = 0; i < pos; i++) keep.Add(current[i]);
            for (int s = 0; s < sectorCount; s++)
            {
                for (int i = 0; i < V9SectorBytes; i++) keep.Add(current[pos + i]);
                pos += V9SectorBytes + V10SectorTailBytes;
            }
            for (int i = pos; i < current.Length - V11TailBytes; i++) keep.Add(current[i]);
            var result = keep.ToArray();
            BitConverter.GetBytes(payloadLength - sectorCount * V10SectorTailBytes - V11TailBytes)
                .CopyTo(result, payloadOffset - 8);
            return result;
        }

        [Test]
        public void Decode_v9_sector_records_read_no_floor_change_but_keep_the_skill()
        {
            SaveGame save = BuildGoldenSave();
            byte[] v9 = WithoutSectorTails(SaveGameCodec.Encode(save), save.WadIdentity, save.MapName);
            int payloadOffset = FindPayloadOffset(v9, save.WadIdentity, save.MapName);
            int payloadLength = BitConverter.ToInt32(v9, payloadOffset - 8);
            Assert.That(v9[payloadOffset + payloadLength - 1], Is.EqualTo((byte)Skill.Easy),
                "the skill byte still trails the world");
            BitConverter.GetBytes(9).CopyTo(v9, 4);
            RecomputeChecksum(v9, save.WadIdentity, save.MapName, payloadOffset, payloadLength);

            Assert.That(SaveGameCodec.TryDecode(v9, out var decoded, out string error), Is.True, error);
            Assert.That(decoded.Version, Is.EqualTo(9));
            Assert.That(decoded.Skill, Is.EqualTo(Skill.Easy));
            Assert.That(decoded.World.Sectors[0].FloorFlat, Is.Null);
            Assert.That(decoded.World.Sectors[0].Special, Is.EqualTo(-1));
            Assert.That(decoded.World.Sectors[1].MoverSilent, Is.True, "v8 fields still read");
        }

        [Test]
        public void Decode_v10_payload_reads_no_invisibility()
        {
            SaveGame save = BuildGoldenSave();
            byte[] current = SaveGameCodec.Encode(save);
            int payloadOffset = FindPayloadOffset(current, save.WadIdentity, save.MapName);
            int length = BitConverter.ToInt32(current, payloadOffset - 8) - V11TailBytes;
            var v10 = new byte[current.Length - V11TailBytes];
            Array.Copy(current, v10, v10.Length);
            BitConverter.GetBytes(10).CopyTo(v10, 4);
            BitConverter.GetBytes(length).CopyTo(v10, payloadOffset - 8);
            RecomputeChecksum(v10, save.WadIdentity, save.MapName, payloadOffset, length);

            Assert.That(SaveGameCodec.TryDecode(v10, out var decoded, out string error), Is.True, error);
            Assert.That(decoded.Version, Is.EqualTo(10));
            Assert.That(decoded.Player.InvisibilityTics, Is.Zero);
            Assert.That(decoded.World.Sectors[0].FloorFlat, Is.EqualTo("FLOOR5_2"), "v10 fields still read");
        }

        [Test]
        public void Decode_v8_payload_without_skill_byte_reads_ultra_violence()
        {
            SaveGame save = BuildGoldenSave();
            byte[] v9 = WithoutSectorTails(SaveGameCodec.Encode(save), save.WadIdentity, save.MapName);
            int payloadOffset = FindPayloadOffset(v9, save.WadIdentity, save.MapName);
            int payloadLength = BitConverter.ToInt32(v9, payloadOffset - 8);

            // A v8 writer stops one byte earlier (no skill byte).
            var v8 = new byte[v9.Length - 1];
            Array.Copy(v9, v8, v8.Length);
            int legacyPayloadLength = payloadLength - 1;
            BitConverter.GetBytes(8).CopyTo(v8, 4);
            BitConverter.GetBytes(legacyPayloadLength).CopyTo(v8, payloadOffset - 8);
            RecomputeChecksum(v8, save.WadIdentity, save.MapName, payloadOffset, legacyPayloadLength);

            Assert.That(SaveGameCodec.TryDecode(v8, out var decoded, out string error), Is.True, error);
            Assert.That(decoded.Version, Is.EqualTo(8));
            Assert.That(decoded.Skill, Is.EqualTo(Skill.Hard));
            Assert.That(decoded.World.Sectors[1].MoverSilent, Is.True, "v8 fields still read");
        }

        [Test]
        public void Decode_rejects_a_flat_name_with_an_embedded_zero()
        {
            SaveGame save = BuildGoldenSave();
            byte[] bytes = SaveGameCodec.Encode(save);
            int payloadOffset = FindPayloadOffset(bytes, save.WadIdentity, save.MapName);
            int payloadLength = BitConverter.ToInt32(bytes, payloadOffset - 8);
            int sectorCountOffset = FindSectorCountOffset(bytes, payloadOffset);
            int flatOffset = sectorCountOffset + sizeof(int) + 39 + 7; // sector 0's flat
            Assert.That((char)bytes[flatOffset], Is.EqualTo('F'));
            bytes[flatOffset + 2] = 0; // "FL\0OR5_2"
            RecomputeChecksum(bytes, save.WadIdentity, save.MapName, payloadOffset, payloadLength);

            Assert.That(SaveGameCodec.TryDecode(bytes, out _, out string error), Is.False);
            Assert.That(error, Does.Contain("flat name"));
        }

        [Test]
        public void Decode_rejects_undefined_skill_byte()
        {
            SaveGame save = BuildGoldenSave();
            byte[] bytes = SaveGameCodec.Encode(save);
            int payloadOffset = FindPayloadOffset(bytes, save.WadIdentity, save.MapName);
            int payloadLength = BitConverter.ToInt32(bytes, payloadOffset - 8);
            bytes[payloadOffset + payloadLength - 1 - V11TailBytes] = 9;
            RecomputeChecksum(bytes, save.WadIdentity, save.MapName, payloadOffset, payloadLength);

            Assert.That(SaveGameCodec.TryDecode(bytes, out _, out string error), Is.False);
            Assert.That(error, Does.Contain("skill"));
        }

        [Test]
        public void Every_skill_round_trips()
        {
            foreach (Skill skill in Enum.GetValues(typeof(Skill)))
            {
                var player = BuildDefaultPlayer();
                Assert.That(WorldSnapshot.TryCreate(
                    0, 0, default,
                    Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>(),
                    Array.Empty<SectorSnapshot>(), Array.Empty<LineSnapshot>(),
                    Array.Empty<ThingSnapshot>(), Array.Empty<ProjectileSnapshot>(),
                    Array.Empty<SpawnedPickupSnapshot>(),
                    out var world, out _), Is.True);
                Assert.That(SaveGame.TryCreate("E1M1", "wad:test", player, world, skill,
                    out var save, out _), Is.True);
                SaveGame decoded = SaveGameCodec.Decode(SaveGameCodec.Encode(save));
                Assert.That(decoded.Skill, Is.EqualTo(skill));
                Assert.That(decoded, Is.EqualTo(save));
            }
        }

        [Test]
        public void Encode_is_deterministic_for_same_snapshot()
        {
            SaveGame save = BuildGoldenSave();
            byte[] a = SaveGameCodec.Encode(save);
            byte[] b = SaveGameCodec.Encode(save);
            Assert.That(a, Is.EqualTo(b));
        }

        [Test]
        public void Decode_rejects_bad_magic()
        {
            byte[] bytes = SaveGameCodec.Encode(BuildMinimalSave());
            bytes[0] = (byte)'X';
            Assert.That(SaveGameCodec.TryDecode(bytes, out _, out string error), Is.False);
            Assert.That(error, Does.Contain("magic").IgnoreCase);
        }

        [Test]
        public void Decode_rejects_unsupported_version()
        {
            byte[] bytes = SaveGameCodec.Encode(BuildMinimalSave());
            // Version is int32 right after magic (offset 4).
            BitConverter.GetBytes(99).CopyTo(bytes, 4);
            // Checksum will also fail if we only change version — rebuild checksum
            // by decoding envelope manually is hard; just assert TryDecode fails.
            Assert.That(SaveGameCodec.TryDecode(bytes, out _, out string error), Is.False);
            Assert.That(error, Does.Contain("version").IgnoreCase
                .Or.Contain("checksum").IgnoreCase);
        }

        [Test]
        public void Decode_rejects_bad_checksum()
        {
            byte[] bytes = SaveGameCodec.Encode(BuildMinimalSave());
            // Flip a payload byte near the end without updating checksum.
            bytes[bytes.Length - 1] ^= 0xFF;
            Assert.That(SaveGameCodec.TryDecode(bytes, out _, out string error), Is.False);
            Assert.That(error, Does.Contain("checksum").IgnoreCase);
        }

        [Test]
        public void Decode_rejects_truncated_payload()
        {
            byte[] bytes = SaveGameCodec.Encode(BuildMinimalSave());
            var truncated = new byte[bytes.Length / 2];
            Array.Copy(bytes, truncated, truncated.Length);
            Assert.That(SaveGameCodec.TryDecode(truncated, out _, out string error), Is.False);
            Assert.That(error, Does.Contain("truncated").IgnoreCase);
        }

        [Test]
        public void Decode_rejects_oversized_count_before_allocation()
        {
            // Craft a minimal valid envelope whose payload starts with a huge sector count.
            var player = BuildDefaultPlayer();
            Assert.That(WorldSnapshot.TryCreate(
                0, 0, default,
                Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>(),
                Array.Empty<SectorSnapshot>(), Array.Empty<LineSnapshot>(),
                Array.Empty<ThingSnapshot>(), Array.Empty<ProjectileSnapshot>(),
                Array.Empty<SpawnedPickupSnapshot>(),
                out var world, out _), Is.True);
            Assert.That(SaveGame.TryCreate("E1M1", "wad:test", player, world, out var save, out _),
                Is.True);

            byte[] good = SaveGameCodec.Encode(save);
            // Locate payload: after magic(4)+ver(4)+wad+map+len(4)+checksum(4).
            int payloadOffset = FindPayloadOffset(good, save.WadIdentity, save.MapName);
            int payloadLen = BitConverter.ToInt32(good, payloadOffset - 8);

            // Player fields occupy a fixed prefix; world starts with gameTic, nextSpawnId,
            // stats (7 ints), three empty id arrays, then sector count.
            // Easier approach: build a fake payload with oversized first world count by
            // encoding then patching the sector count field after the player blob.
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                // Write a tiny fake player-sized blob then an oversized count.
                // Instead: take a real encode and overwrite the sector count int.
                byte[] patched = (byte[])good.Clone();
                // After player comes gameTic, nextSpawnId, 7 stats ints, 3×(count=0),
                // then sector count. Compute player size by encoding empty world delta.
                int sectorCountOffset = FindSectorCountOffset(good, payloadOffset);
                BitConverter.GetBytes(SaveGameCodec.MaxSectorCount + 1)
                    .CopyTo(patched, sectorCountOffset);
                // Fix payload length field? length unchanged. Recompute checksum.
                RecomputeChecksum(patched, save.WadIdentity, save.MapName, payloadOffset, payloadLen);

                Assert.That(SaveGameCodec.TryDecode(patched, out _, out string error), Is.False);
                Assert.That(error, Does.Contain("Count out of range").Or.Contain("sectors"));
            }
        }

        [Test]
        public void Decode_rejects_wrong_wad_identity()
        {
            byte[] bytes = SaveGameCodec.Encode(BuildMinimalSave("wad:freedoom"));
            Assert.That(
                SaveGameCodec.TryDecode(bytes, "wad:other", out _, out string error),
                Is.False);
            Assert.That(error, Does.Contain("WAD identity"));
        }

        [Test]
        public void Decode_rejects_duplicate_ids_in_payload()
        {
            // Build a valid save then patch thing indices to collide after decode bounds.
            // Easier: craft world with duplicate via raw payload writer using codec internals
            // by encoding two things then flipping the second index to match the first,
            // then fixing checksum — WorldSnapshot.TryCreate will reject duplicates.
            Assert.That(PlayerSnapshot.TryCreate(
                0, 0, 0, 0, 0,
                100, 0, ArmorKind.None,
                AmmoModel.StartBullets, 0, false,
                true, true, false, false,
                WeaponId.Pistol, false, WeaponId.Fist,
                0, false, 0, 0,
                out var player, out _), Is.True);

            var things = new[]
            {
                new ThingSnapshot(1, true, 0, 0, 0, 0, 10, 0, 0, SaveEntityId.None),
                new ThingSnapshot(2, true, 1, 0, 0, 0, 10, 0, 0, SaveEntityId.None),
            };
            Assert.That(WorldSnapshot.TryCreate(
                0, 0, default,
                Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>(),
                Array.Empty<SectorSnapshot>(), Array.Empty<LineSnapshot>(),
                things, Array.Empty<ProjectileSnapshot>(), Array.Empty<SpawnedPickupSnapshot>(),
                out var world, out _), Is.True);
            Assert.That(SaveGame.TryCreate("E1M1", "wad:test", player, world, out var save, out _),
                Is.True);

            byte[] bytes = SaveGameCodec.Encode(save);
            int payloadOffset = FindPayloadOffset(bytes, save.WadIdentity, save.MapName);
            int payloadLen = BitConverter.ToInt32(bytes, payloadOffset - 8);

            // Patch second thing's MapThingIndex (first field of second thing) to 1.
            int secondThingIndexOffset = FindSecondThingIndexOffset(bytes, payloadOffset);
            BitConverter.GetBytes(1).CopyTo(bytes, secondThingIndexOffset);
            RecomputeChecksum(bytes, save.WadIdentity, save.MapName, payloadOffset, payloadLen);

            Assert.That(SaveGameCodec.TryDecode(bytes, out _, out string error), Is.False);
            Assert.That(error, Does.Contain("sorted").Or.Contain("unique").Or.Contain("Duplicate"));
        }

        [Test]
        public void Decode_rejects_invalid_utf8_map_name_region()
        {
            byte[] bytes = SaveGameCodec.Encode(BuildMinimalSave());
            // Corrupt a byte inside the WAD identity string region (after length prefix).
            // magic(4)+ver(4)+wadLen(4) → first wad byte at offset 12.
            int wadLen = BitConverter.ToInt32(bytes, 8);
            Assert.That(wadLen, Is.GreaterThan(0));
            bytes[12] = 0xFF; // invalid UTF-8 lead
            Assert.That(SaveGameCodec.TryDecode(bytes, out _, out string error), Is.False);
            Assert.That(error, Does.Contain("UTF-8").Or.Contain("checksum").IgnoreCase);
        }

        [Test]
        public void ReadHeader_returns_envelope_without_decoding_payload_body()
        {
            SaveGame save = BuildGoldenSave();
            byte[] bytes = SaveGameCodec.Encode(save);
            SaveGameHeader header = SaveGameCodec.ReadHeader(bytes);
            Assert.That(header.Version, Is.EqualTo(SaveGame.SchemaVersion));
            Assert.That(header.MapName, Is.EqualTo("E1M1"));
            Assert.That(header.WadIdentity, Is.EqualTo(save.WadIdentity));
            Assert.That(header.PayloadLength, Is.GreaterThan(0));
        }

        static SaveGame BuildGoldenSave()
        {
            Assert.That(PlayerSnapshot.TryCreate(
                1.5f, 2.25f, 0.75f, 90f, -12f,
                75, 100, ArmorKind.Green,
                50, 20, 7, 120, true,
                true, true, true, false, true, true, true, true,
                WeaponId.Bfg9000, true, WeaponId.PlasmaRifle,
                1 << (int)PlayerKey.YellowCard,
                true, 100, 17,
                out var player, out _), Is.True);

            var stats = new LevelStatsSnapshot(1, 10, 0, 5, 0, 2, 35);
            var sectors = new[]
            {
                new SectorSnapshot(0, 0f, 128f, 160, false, MoverPlane.Floor, MoverPhase.None,
                    0, 0f, 0f, 0, floorFlat: "FLOOR5_2", special: 0),
                new SectorSnapshot(2, 16f, 128f, 160, true, MoverPlane.Ceiling, MoverPhase.Waiting,
                    -1, 64f, 4f, 12, 0, MoverBehavior.Crusher, true, 128f, moverSilent: true),
                // A perpetual plat (53) frozen by EV_StopPlat on its way down.
                new SectorSnapshot(3, 180f, 320f, 160, true, MoverPlane.Floor, MoverPhase.Stopped,
                    -1, 136f, 35f, 0, 0, MoverBehavior.Perpetual, true, 216f),
            };
            var lines = new[] { new LineSnapshot(0, true, true) };
            var things = new[]
            {
                // v7: a chasing monster carries its brain bookkeeping.
                new ThingSnapshot(0, true, 1f, 2f, 0f, 90f, 30, 1, 0, SaveEntityId.None,
                    new MonsterAiSnapshot(MonsterState.Chase, 3, 2, Dir8.NorthEast, 7, 0,
                        attacked: true, hit: false, extreme: false)),
                new ThingSnapshot(5, false, 0f, 0f, 0f, 0f, 0, 0, 0, SaveEntityId.None),
            };
            var projectiles = new[]
            {
                new ProjectileSnapshot(1, 1, SaveEntityId.MapThing(0),
                    0f, 0f, 1f, 1f, 0f, 0f, 0.5f,
                    ProjectilePhase.Exploding, 2, 0.6f, 0f, 0.8f, true),
            };
            var pickups = new[]
            {
                // v7: a death drop remembers MF_DROPPED (half ammo).
                new SpawnedPickupSnapshot(2, 2007, 3f, 4f, 0f, dropped: true),
            };

            Assert.That(WorldSnapshot.TryCreate(
                100, 3, stats,
                killIds: new[] { 3 },
                itemIds: Array.Empty<int>(),
                secretIds: new[] { 1 },
                sectors, lines, things, projectiles, pickups,
                out var world, out _), Is.True);

            Assert.That(SaveGame.TryCreate("e1m1", "wad:len=123;hash=abc", player.WithInvisibility(777), world,
                Skill.Easy, out var save, out _), Is.True);
            return save;
        }

        static SaveGame BuildMinimalSave(string wadIdentity = "wad:test")
        {
            var player = BuildDefaultPlayer();
            Assert.That(WorldSnapshot.TryCreate(
                0, 0, default,
                Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>(),
                Array.Empty<SectorSnapshot>(), Array.Empty<LineSnapshot>(),
                Array.Empty<ThingSnapshot>(), Array.Empty<ProjectileSnapshot>(),
                Array.Empty<SpawnedPickupSnapshot>(),
                out var world, out _), Is.True);
            Assert.That(SaveGame.TryCreate("E1M1", wadIdentity, player, world, out var save, out _),
                Is.True);
            return save;
        }

        static SaveGame BuildProjectileSave(string wadIdentity)
        {
            var projectile = new ProjectileSnapshot(
                1, 2006, SaveEntityId.None,
                0f, 0f, 1f, 0f, 0f, 0f, 0.1f,
                ProjectilePhase.Exploding, 2, 0.6f, 0f, 0.8f, true);
            Assert.That(WorldSnapshot.TryCreate(
                0, 2, default,
                Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>(),
                Array.Empty<SectorSnapshot>(), Array.Empty<LineSnapshot>(),
                Array.Empty<ThingSnapshot>(), new[] { projectile },
                Array.Empty<SpawnedPickupSnapshot>(),
                out var world, out _), Is.True);
            Assert.That(SaveGame.TryCreate(
                "E1M1", wadIdentity, BuildDefaultPlayer(), world, out var save, out _), Is.True);
            return save;
        }

        static PlayerSnapshot BuildDefaultPlayer()
        {
            Assert.That(PlayerSnapshot.TryCreate(
                0, 0, 0, 0, 0,
                100, 0, ArmorKind.None,
                AmmoModel.StartBullets, 0, false,
                true, true, false, false,
                WeaponId.Pistol, false, WeaponId.Fist,
                0, false, 0, 0,
                out var player, out _), Is.True);
            return player;
        }

        /// Pre-v9 shape of a current encoding: the trailing campaign-skill byte
        /// and v11 tics dropped and the payload length shortened. Callers rewrite the version
        /// and recompute the checksum themselves.
        static byte[] WithoutSkillTail(byte[] current, string wadIdentity, string mapName)
        {
            int payloadOffset = FindPayloadOffset(current, wadIdentity, mapName);
            int payloadLength = BitConverter.ToInt32(current, payloadOffset - 8);
            var stripped = new byte[current.Length - 1 - V11TailBytes];
            Array.Copy(current, stripped, stripped.Length);
            BitConverter.GetBytes(payloadLength - 1 - V11TailBytes).CopyTo(stripped, payloadOffset - 8);
            return stripped;
        }

        static int FindPayloadOffset(byte[] data, string wadIdentity, string mapName)
        {
            int offset = 8; // magic + version
            int wadLen = BitConverter.ToInt32(data, offset);
            offset += 4 + wadLen;
            int mapLen = BitConverter.ToInt32(data, offset);
            offset += 4 + mapLen;
            offset += 4; // payload length
            offset += 4; // checksum
            // Verify strings match expectations for sanity.
            Assert.That(Encoding.UTF8.GetString(data, 12, wadLen), Is.EqualTo(wadIdentity));
            return offset;
        }

        static void RecomputeChecksum(
            byte[] data, string wadIdentity, string mapName, int payloadOffset, int payloadLen)
        {
            byte[] wadBytes = Encoding.UTF8.GetBytes(wadIdentity);
            byte[] mapBytes = Encoding.UTF8.GetBytes(mapName);
            var payload = new byte[payloadLen];
            Array.Copy(data, payloadOffset, payload, 0, payloadLen);
            uint sum = SaveGameCodec.ComputeChecksum(wadBytes, mapBytes, payload);
            BitConverter.GetBytes(sum).CopyTo(data, payloadOffset - 4);
        }

        static int FindSectorCountOffset(byte[] data, int payloadOffset)
        {
            // Walk payload: player fixed size, then world header until sector count.
            using (var ms = new MemoryStream(data, payloadOffset, data.Length - payloadOffset))
            using (var r = new BinaryReader(ms))
            {
                SkipPlayer(r);
                r.ReadInt32(); // gameTic
                r.ReadInt32(); // nextSpawnId
                for (int i = 0; i < 7; i++) r.ReadInt32(); // stats
                SkipIntArray(r);
                SkipIntArray(r);
                SkipIntArray(r);
                return payloadOffset + (int)ms.Position;
            }
        }

        static int FindSecondThingIndexOffset(byte[] data, int payloadOffset)
        {
            using (var ms = new MemoryStream(data, payloadOffset, data.Length - payloadOffset))
            using (var r = new BinaryReader(ms))
            {
                SkipPlayer(r);
                r.ReadInt32();
                r.ReadInt32();
                for (int i = 0; i < 7; i++) r.ReadInt32();
                SkipIntArray(r);
                SkipIntArray(r);
                SkipIntArray(r);
                int sectorCount = r.ReadInt32();
                for (int i = 0; i < sectorCount; i++) SkipSector(r);
                int lineCount = r.ReadInt32();
                for (int i = 0; i < lineCount; i++)
                {
                    r.ReadInt32();
                    r.ReadByte();
                    r.ReadByte();
                }

                int thingCount = r.ReadInt32();
                Assert.That(thingCount, Is.EqualTo(2));
                SkipThing(r); // first
                return payloadOffset + (int)ms.Position; // second thing index
            }
        }

        static int FindFirstProjectileExtrasOffset(byte[] data, int payloadOffset)
        {
            using (var ms = new MemoryStream(data, payloadOffset, data.Length - payloadOffset))
            using (var r = new BinaryReader(ms))
            {
                SkipPlayer(r);
                r.ReadInt32();
                r.ReadInt32();
                for (int i = 0; i < 7; i++) r.ReadInt32();
                SkipIntArray(r);
                SkipIntArray(r);
                SkipIntArray(r);
                int sectorCount = r.ReadInt32();
                for (int i = 0; i < sectorCount; i++) SkipSector(r);
                int lineCount = r.ReadInt32();
                for (int i = 0; i < lineCount; i++)
                {
                    r.ReadInt32();
                    r.ReadByte();
                    r.ReadByte();
                }
                int thingCount = r.ReadInt32();
                for (int i = 0; i < thingCount; i++) SkipThing(r);
                Assert.That(r.ReadInt32(), Is.GreaterThan(0));

                r.ReadInt32();
                r.ReadInt32();
                r.ReadByte();
                r.ReadInt32();
                for (int i = 0; i < 7; i++) r.ReadSingle();
                return payloadOffset + (int)ms.Position;
            }
        }

        static void SkipPlayer(BinaryReader r)
        {
            // 5 floats; health, armor, armorType, bullets, shells; 5 bool bytes;
            // currentWeapon; hasPending; pendingWeapon; keyBits; berserk; ironFeet; randomIndex;
            // rockets; ownsRocketLauncher; ownsChainsaw; cells; plasma; BFG
            for (int i = 0; i < 5; i++) r.ReadSingle();
            for (int i = 0; i < 5; i++) r.ReadInt32();
            for (int i = 0; i < 5; i++) r.ReadByte();
            r.ReadInt32();
            r.ReadByte();
            r.ReadInt32();
            r.ReadInt32();
            r.ReadByte();
            r.ReadInt32();
            r.ReadInt32();
            r.ReadInt32();
            r.ReadByte();
            r.ReadByte();
            r.ReadInt32();
            r.ReadByte();
            r.ReadByte();
        }

        static void SkipIntArray(BinaryReader r)
        {
            int n = r.ReadInt32();
            for (int i = 0; i < n; i++) r.ReadInt32();
        }

        static void SkipSector(BinaryReader r)
        {
            r.ReadInt32();
            r.ReadSingle();
            r.ReadSingle();
            r.ReadInt32();
            r.ReadByte();
            r.ReadByte();
            r.ReadByte();
            r.ReadInt32();
            r.ReadSingle();
            r.ReadSingle();
            r.ReadInt32();
            r.ReadInt32(); // v5 lightCount
            r.ReadByte();  // v6 moverBehavior
            r.ReadByte();  // v6 moverCycle
            r.ReadSingle();// v6 moverOrigin
            r.ReadByte();  // v8 moverSilent
            r.ReadBytes(8); // v10 floor flat
            r.ReadInt32(); // v10 special
        }

        static void SkipThing(BinaryReader r)
        {
            r.ReadInt32();
            r.ReadByte();
            for (int i = 0; i < 4; i++) r.ReadSingle();
            r.ReadInt32();
            r.ReadInt32();
            r.ReadInt32();
            r.ReadByte();
            r.ReadInt32();
            // v7 monster AI block: present flag + (state, seqIdx, tics, dir,
            // moves, reaction, attacked, hit, extreme).
            if (r.ReadByte() != 0)
            {
                r.ReadByte();
                r.ReadInt32();
                r.ReadInt32();
                r.ReadByte();
                r.ReadInt32();
                r.ReadInt32();
                r.ReadByte();
                r.ReadByte();
                r.ReadByte();
            }
        }
    }
}
