using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Doom.Game;
using Doom.Graphics;
using Doom.Map;
using Doom.MapBuild;
using Doom.Specials;
using Doom.Things;
using Doom.Wad;

namespace Doom.Stage3.PlayTests
{
    public class PickupPlayTests
    {
        [SetUp]
        public void SetUp()
        {
            LogAssert.ignoreFailingMessages = true;
            MapLoader.MapNameOverride = null;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            LogAssert.ignoreFailingMessages = false;
            MapLoader.MapNameOverride = null;
        }

        static IEnumerator LoadLevel(string mapName = null)
        {
            MapLoader.MapNameOverride = mapName;
            SceneManager.LoadScene("Stage2_MapPreview", LoadSceneMode.Single);
            yield return null; yield return null;
            for (int i = 0; i < 90; i++) yield return null;
            Time.captureDeltaTime = 1f / 60f;
        }

        static IEnumerator SettleOnFloor(CharacterController cc)
        {
            for (int i = 0; i < 300; i++)
            {
                if (cc != null && cc.isGrounded) break;
                yield return null;
            }
        }

        static void TeleportOnto(GameObject player, CharacterController cc, Vector3 pos)
        {
            cc.enabled = false;
            player.transform.position = pos;
            cc.enabled = true;
        }

        [UnityTest]
        public IEnumerator Stim_heals_and_destroys()
        {
            yield return LoadLevel();
            var player = GameObject.Find("Player");
            var health = player.GetComponent<PlayerHealth>();
            var inv = player.GetComponent<PlayerInventory>();
            var cc = player.GetComponent<CharacterController>();
            yield return SettleOnFloor(cc);

            health.TakeDamage(50);
            Assert.That(health.Health, Is.EqualTo(50));

            var stim = new GameObject("Thing_2011_STIM");
            stim.transform.position = player.transform.position;
            stim.AddComponent<ThingPickup>().Init(2011, 1f / 32f);

            for (int i = 0; i < 10; i++) { cc.Move(new Vector3(0.01f, 0f, 0f)); yield return null; }

            Assert.That(health.Health, Is.EqualTo(60));
            Assert.That(stim == null || !stim, Is.True, "stim GO destroyed");

            // At full HP, stim is rejected and stays.
            health.GiveHealth(100, 100); // already 60; push toward 100 via damage undo
            while (health.Health < 100) health.GiveHealth(10, 100);

            var stim2 = new GameObject("Thing_2011_STIM2");
            stim2.transform.position = player.transform.position;
            stim2.AddComponent<ThingPickup>().Init(2011, 1f / 32f);
            for (int i = 0; i < 10; i++) { cc.Move(new Vector3(0.01f, 0f, 0f)); yield return null; }

            Assert.That(stim2 != null && stim2, Is.True, "stim remains at full HP");
            Assert.That(inv.TryPickup(2011), Is.False);
        }

        [UnityTest]
        public IEnumerator Green_armor_absorbs()
        {
            yield return LoadLevel();
            var player = GameObject.Find("Player");
            var health = player.GetComponent<PlayerHealth>();
            var inv = player.GetComponent<PlayerInventory>();

            Assert.That(inv.TryPickup(2018), Is.True);
            Assert.That(health.Armor, Is.EqualTo(100));
            Assert.That(health.ArmorType, Is.EqualTo(ArmorKind.Green));

            int hpBefore = health.Health;
            health.TakeDamage(30); // green saves 10 → HP -20
            Assert.That(health.Health, Is.EqualTo(hpBefore - 20));
            Assert.That(health.Armor, Is.EqualTo(90));
        }

        [UnityTest]
        public IEnumerator Key_gates_locked_door()
        {
            // E1M2 has locked doors; E1M1 often does not.
            yield return LoadLevel("E1M2");
            var activator = Object.FindAnyObjectByType<LineActivator>();
            var inv = Object.FindAnyObjectByType<PlayerInventory>();
            Assert.That(activator, Is.Not.Null);
            Assert.That(inv, Is.Not.Null);

            string path = Path.Combine(Application.streamingAssetsPath, "wads", "freedoom1.wad");
            using var wad = WadFile.Open(path);
            var map = MapData.Load(wad, "E1M2");

            int doorLine = -1, doorSector = -1;
            KeyKind need = KeyKind.None;
            for (int i = 0; i < map.LineDefs.Length; i++)
            {
                var ld = map.LineDefs[i];
                if (ld.Special == 0) continue;
                if (!LineSpecialTable.TryGet(ld.Special, out var sp)) continue;
                if (sp.Category != SpecialCategory.LockedDoor || sp.Key == KeyKind.None) continue;
                if (ld.Tag == 0)
                {
                    int back = ld.BackSideIdx >= 0 ? map.SideDefs[ld.BackSideIdx].SectorIdx : -1;
                    if (back < 0) continue;
                    doorLine = i; doorSector = back; need = sp.Key; break;
                }
                for (int s = 0; s < map.Sectors.Length; s++)
                {
                    if (map.Sectors[s].Tag != ld.Tag) continue;
                    doorLine = i; doorSector = s; need = sp.Key; break;
                }
                if (doorLine >= 0) break;
            }

            Assert.That(doorLine, Is.GreaterThanOrEqualTo(0), "E1M2 should have a locked door");
            float ceil0 = activator.GetSectorCeilForTest(doorSector);

            activator.ActivateLineForTest(doorLine);
            yield return null;
            Assert.That(activator.GetSectorCeilForTest(doorSector), Is.EqualTo(ceil0),
                "locked door must not move without key");

            Assert.That(KeyMapping.ToPlayerKey(need, out var pk), Is.True);
            inv.Keys.Give(pk);

            activator.ActivateLineForTest(doorLine);
            for (int i = 0; i < 30; i++) yield return null;
            Assert.That(activator.GetSectorCeilForTest(doorSector), Is.Not.EqualTo(ceil0),
                "locked door opens with key");
        }

        [UnityTest]
        public IEnumerator Poss_drops_clip()
        {
            yield return LoadLevel();
            var poss = Object.FindObjectsByType<MonsterController>(FindObjectsSortMode.None)
                .FirstOrDefault(m => m.gameObject.name.StartsWith("Thing_3004"));
            Assert.That(poss, Is.Not.Null, "E1M1 should have a zombie");

            var eh = poss.GetComponent<EnemyHealth>();
            Vector3 at = poss.transform.position;
            eh.TakeDamage(10_000);
            yield return null; yield return null;

            var clip = Object.FindObjectsByType<ThingPickup>(FindObjectsSortMode.None)
                .FirstOrDefault(p => p.DoomedNum == 2007 &&
                    (p.transform.position - at).sqrMagnitude < 1f);
            Assert.That(clip, Is.Not.Null, "POSS death should spawn CLIP pickup");
        }

        [UnityTest]
        public IEnumerator Animated_pickups_use_shared_wad_state_player()
        {
            yield return LoadLevel();
            var mapAnimator = Object.FindObjectsByType<PickupAnimator>(
                    FindObjectsSortMode.None)
                .FirstOrDefault();
            Assert.That(mapAnimator, Is.Not.Null,
                "map-spawned animated pickups should receive PickupAnimator");

            var go = new GameObject("RuntimeAnimatedPickup",
                typeof(MeshFilter), typeof(MeshRenderer));
            var billboard = go.AddComponent<SpriteBillboard>();
            billboard.Init(null, "BON1", 0, 1f / 32f, 0f, false, 0f);
            Assert.That(PickupAnimationTable.TryGet(2014, out var animation), Is.True);
            var runtimeAnimator = go.AddComponent<PickupAnimator>();
            runtimeAnimator.Init(billboard, animation);

            runtimeAnimator.AdvanceTicsForTest(animation.Tics[0]);
            Assert.That(runtimeAnimator.FrameForTest, Is.EqualTo(1));
            Assert.That(billboard.CurrentFrame, Is.EqualTo(1));
            Object.Destroy(go);
        }

        [UnityTest]
        public IEnumerator Experimental_models_load_scale_and_swap_presentation()
        {
            string wadPath = Path.Combine(
                Application.streamingAssetsPath, "wads", "freedoom1.wad");
            using var wad = WadFile.Open(wadPath);
            foreach (int doomedNum in new[]
                     {
                         2001, // shotgun
                         2002, // chaingun
                         2003, // rocket launcher
                         2004, // plasma rifle
                         2005, // chainsaw
                         2006, // BFG9000
                         2011, // stimpack
                         2012, // medikit
                         2014, // health bonus
                         2015, // armor bonus (mesh from BON2A0)
                         2018, // green armor (mesh from ARM1A0)
                         2007, // bullet clip
                         2008, // shells
                         2010, // rocket
                         2047, // cell
                         17,   // cell pack
                         2048, // bullet box
                         2049, // shell box
                         2046, // rocket box
                         2028, // COLU floor lamp
                         30,   // COL1 tall green pillar
                         31,   // COL2 short green pillar
                         32,   // COL3 tall red pillar
                         36,   // COL5 heart pillar (Freedoom: blood altar)
                         2035, // exploding barrel
                         43,   // TRE1 burnt tree
                         54,   // TRE2 large brown tree
                         47,   // SMIT stalagmite / leafy tree
                         48,   // ELEC tall techno pillar
                         2013, // soulsphere (single frame-A mesh)
                         2022, // invulnerability sphere (absent from E1 maps)
                         5,    // blue key
                         13,   // red key
                         6,    // yellow key
                         8,    // backpack
                         2025, // radiation suit
                         2019, // megaarmor
                         2024, // blur sphere
                         2023, // berserk
                         2026, // computer map
                     })
            {
                Assert.That(ThingTable.TryGet(doomedNum, out var def), Is.True);
                float worldScale = 1f / 32f;
                // Some meshes normalize to the native sprite's visual height
                // (patch px), not mobjinfo collision height. Read the expected
                // height from the WAD so ExperimentalPickupModel constants stay
                // pinned against the real patch (ammo/health; trees).
                string patchLump = doomedNum switch
                {
                    2007 => "CLIPA0",
                    2008 => "SHELA0",
                    2010 => "ROCKA0",
                    2011 => "STIMA0",
                    2012 => "MEDIA0",
                    2015 => "BON2A0",
                    2018 => "ARM1A0",
                    17 => "CELPA0",
                    2047 => "CELLA0",
                    2048 => "AMMOA0",
                    2049 => "SBOXA0",
                    2046 => "BROKA0",
                    30 => "COL1A0",
                    31 => "COL2A0",
                    32 => "COL3A0",
                    36 => "COL5A0",
                    43 => "TRE1A0",
                    54 => "TRE2A0",
                    47 => "SMITA0",
                    2013 => "SOULA0",
                    2022 => "PINVA0",
                    5 => "BKEYA0",
                    13 => "RKEYA0",
                    6 => "YKEYA0",
                    8 => "BPAKA0",
                    2025 => "SUITA0",
                    2019 => "ARM2A0",
                    2024 => "PINSA0",
                    2023 => "PSTRA0",
                    2026 => "PMAPA0",
                    _ => null,
                };
                float heightUnits = def.Height;
                if (patchLump != null)
                {
                    int lumpIdx = wad.FindLump(patchLump);
                    Assert.That(lumpIdx, Is.GreaterThanOrEqualTo(0),
                        $"{patchLump} missing from freedoom1.wad");
                    heightUnits = Patch.ReadHeader(wad.ReadLump(lumpIdx)).Height;
                }
                float expectedHeight = heightUnits * worldScale;

                var go = new GameObject($"Experimental_{doomedNum}",
                    typeof(MeshFilter), typeof(MeshRenderer));
                var presentation = ExperimentalPickupModel.TryAttach(
                    go, doomedNum, worldScale, billboard: null);

                Assert.That(presentation, Is.Not.Null, $"model for thing {doomedNum}");
                Assert.That(presentation.HasModel, Is.True);

                presentation.SetEnhancedForTest(true);
                Assert.That(presentation.ModelVisible, Is.True);
                Assert.That(go.GetComponent<MeshRenderer>().enabled, Is.False);

                var modelRenderers = go.GetComponentsInChildren<Renderer>();
                Assert.That(modelRenderers.Length, Is.GreaterThan(0));
                var bounds = modelRenderers[0].bounds;
                for (int i = 1; i < modelRenderers.Length; i++)
                    bounds.Encapsulate(modelRenderers[i].bounds);
                Assert.That(bounds.size.y, Is.EqualTo(expectedHeight).Within(0.02f));
                Assert.That(bounds.min.y, Is.EqualTo(go.transform.position.y).Within(0.02f));

                presentation.SetEnhancedForTest(false);
                Assert.That(presentation.ModelVisible, Is.False);
                Assert.That(go.GetComponent<MeshRenderer>().enabled, Is.True);
                Object.Destroy(go);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator Armor_bonus_mesh_spins_green_armor_does_not()
        {
            float worldScale = 1f / 32f;

            var bonusGo = new GameObject("Spin_2015",
                typeof(MeshFilter), typeof(MeshRenderer));
            var bonus = ExperimentalPickupModel.TryAttach(
                bonusGo, 2015, worldScale, billboard: null);
            Assert.That(bonus, Is.Not.Null);
            Assert.That(bonus.SpinsForTest, Is.True,
                "armor bonus should spin (WAD thing angle is random for items)");
            bonus.SetEnhancedForTest(true);

            var armorGo = new GameObject("Spin_2018",
                typeof(MeshFilter), typeof(MeshRenderer));
            var armor = ExperimentalPickupModel.TryAttach(
                armorGo, 2018, worldScale, billboard: null);
            Assert.That(armor, Is.Not.Null);
            Assert.That(armor.SpinsForTest, Is.False,
                "green armor keeps its static facing");
            armor.SetEnhancedForTest(true);

            var soulGo = new GameObject("Spin_2013",
                typeof(MeshFilter), typeof(MeshRenderer));
            var soul = ExperimentalPickupModel.TryAttach(
                soulGo, 2013, worldScale, billboard: null);
            Assert.That(soul, Is.Not.Null);
            Assert.That(soul.SpinsForTest, Is.True,
                "soulsphere skull ball should spin like the armor bonus");
            Object.Destroy(soulGo);

            foreach (int keyNum in new[] { 5, 13, 6, 2024, 2026 })
            {
                var keyGo = new GameObject("Spin_" + keyNum,
                    typeof(MeshFilter), typeof(MeshRenderer));
                var key = ExperimentalPickupModel.TryAttach(
                    keyGo, keyNum, worldScale, billboard: null);
                Assert.That(key, Is.Not.Null);
                Assert.That(key.SpinsForTest, Is.True,
                    "the mark or screen is on one side only, so it has to come round");
                Object.Destroy(keyGo);
            }

            Quaternion bonusBefore =
                bonusGo.transform.Find("Enhanced3DModel").rotation;
            Quaternion armorBefore =
                armorGo.transform.Find("Enhanced3DModel").rotation;
            // Without a real Enhanced settings state, Update re-hides the mesh
            // every frame (RefreshVisibility) — re-force the test presentation
            // each frame so the spin path sees a visible model, as in-game.
            float elapsed = 0f;
            while (elapsed < 0.25f)
            {
                bonus.SetEnhancedForTest(true);
                armor.SetEnhancedForTest(true);
                yield return null;
                elapsed += Time.deltaTime;
            }

            Assert.That(
                Quaternion.Angle(
                    bonusBefore,
                    bonusGo.transform.Find("Enhanced3DModel").rotation),
                Is.GreaterThan(1f), "armor bonus mesh should rotate over time");
            Assert.That(
                Quaternion.Angle(
                    armorBefore,
                    armorGo.transform.Find("Enhanced3DModel").rotation),
                Is.LessThan(0.01f), "green armor mesh should stay put");

            Object.Destroy(bonusGo);
            Object.Destroy(armorGo);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Computer_map_mesh_runs_through_the_four_screens()
        {
            yield return LoadLevel("E1M2");
            yield return null;
            ExperimentalPickupModel map = null;
            foreach (var m in Object.FindObjectsByType<ExperimentalPickupModel>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (m.ShownAlbedoForTest != null &&
                    m.ShownAlbedoForTest.name.StartsWith("PMAP"))
                    map = m;
            Assert.That(map, Is.Not.Null, "E1M2 has one computer map");

            var seen = new System.Collections.Generic.HashSet<string>();
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                map.SetEnhancedForTest(true);
                yield return null;
                seen.Add(map.ShownAlbedoForTest.name);
            }
            Assert.That(seen, Is.EquivalentTo(new[]
            {
                "PMAPA0_albedo", "PMAPB0_albedo", "PMAPC0_albedo", "PMAPD0_albedo",
            }));

            // It was a decoration until 2026-12-31: the player walked through it.
            Assert.That(map.GetComponent<ThingPickup>(), Is.Not.Null);
            int items = LevelStatsTracker.Instance.Stats.Items;
            map.transform.position = GameObject.Find("Player").transform.position;
            for (int i = 0; i < 5 && map != null; i++) yield return null;
            Assert.That(map == null, Is.True, "touching the map takes it");
            Assert.That(LevelStatsTracker.Instance.Stats.Items, Is.EqualTo(items + 1));
        }

        /// The E1M3 blur sphere was a decoration: the player walked through it.
        [UnityTest]
        public IEnumerator Blur_sphere_on_E1M3_is_taken_and_spoils_monster_aim()
        {
            yield return LoadLevel("E1M3");
            var player = GameObject.Find("Player");
            var inv = player.GetComponent<PlayerInventory>();
            var view = Object.FindFirstObjectByType<WeaponView>();
            yield return SettleOnFloor(player.GetComponent<CharacterController>());

            ThingPickup sphere = null;
            foreach (var p in Object.FindObjectsByType<ThingPickup>(FindObjectsSortMode.None))
                if (p.DoomedNum == 2024) sphere = p;
            Assert.That(sphere, Is.Not.Null, "the sphere on E1M3 must be a pickup");
            Assert.That(view.DrawsShadow, Is.False);

            MonsterController imp = null;
            foreach (var m in Object.FindObjectsByType<MonsterController>(FindObjectsSortMode.None))
                if (m.DoomEdNum == 3001) imp = m;
            Assert.That(imp, Is.Not.Null);
            foreach (var m in Object.FindObjectsByType<MonsterController>(FindObjectsSortMode.None))
                m.enabled = false;
            Assert.That(MissileSpread(imp, player.transform), Is.LessThan(0.01f),
                "a visible player is aimed at exactly");

            sphere.transform.position = player.transform.position;
            for (int i = 0; i < 5 && sphere != null; i++) yield return null;
            Assert.That(sphere == null, Is.True, "touching the sphere takes it");
            Assert.That(inv.Powers.InvisibilityTics, Is.GreaterThan(2000));
            Assert.That(view.DrawsShadow, Is.True);
            Assert.That(MissileSpread(imp, player.transform), Is.GreaterThan(3f),
                "monsters aim wide at an invisible player");
        }

        /// Widest horizontal angle between 24 fireballs thrown at one spot.
        static float MissileSpread(MonsterController imp, Transform at)
        {
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < 24; i++)
            {
                imp.ShootForTest(at);
                var p = Object.FindFirstObjectByType<Projectile>();
                Vector3 dir = p.VelocityForTest;
                Vector3 straight = at.position - imp.transform.position;
                float a = Vector3.SignedAngle(
                    new Vector3(straight.x, 0f, straight.z),
                    new Vector3(dir.x, 0f, dir.z), Vector3.up);
                min = Mathf.Min(min, a);
                max = Mathf.Max(max, a);
                Object.DestroyImmediate(p.gameObject);
            }
            return max - min;
        }

        [UnityTest]
        public IEnumerator IronFeet_blocks_floor_damage()
        {
            yield return LoadLevel();
            var player = GameObject.Find("Player");
            var health = player.GetComponent<PlayerHealth>();
            var inv = player.GetComponent<PlayerInventory>();
            var floor = player.GetComponent<FloorDamageSystem>();
            var cc = player.GetComponent<CharacterController>();
            yield return SettleOnFloor(cc);

            string path = Path.Combine(Application.streamingAssetsPath, "wads", "freedoom1.wad");
            using var wad = WadFile.Open(path);
            var map = MapData.Load(wad, "E1M1");

            // Find a damaging floor SectorRef and stand on its collider surface.
            SectorRef hurtFloor = null;
            Collider hurtCol = null;
            foreach (var sref in Object.FindObjectsByType<SectorRef>(FindObjectsSortMode.None))
            {
                if (sref.SectorIndex < 0 || sref.SectorIndex >= map.Sectors.Length) continue;
                if (SectorDamageTable.DamagePerTick(map.Sectors[sref.SectorIndex].Special) <= 0)
                    continue;
                if (sref.gameObject.name != "Floor") continue;
                var col = sref.GetComponent<Collider>();
                if (col == null) continue;
                hurtFloor = sref;
                hurtCol = col;
                break;
            }
            Assert.That(hurtFloor, Is.Not.Null, "E1M1 should have a damaging floor");

            // Drop onto the mesh from above its bounds center so the feet land on
            // that Floor collider (transform.position alone can miss thin floors).
            Vector3 above = hurtCol.bounds.center + Vector3.up * 2f;
            Assert.That(Physics.Raycast(above, Vector3.down, out var hit, 10f,
                    ~0, QueryTriggerInteraction.Ignore), Is.True);
            TeleportOnto(player, cc, hit.point + Vector3.up * 0.02f);
            for (int i = 0; i < 120; i++)
            {
                cc.Move(Vector3.down * 0.05f);
                yield return null;
                if (cc.isGrounded &&
                    SectorDamageTable.DamagePerTick(floor.SectorSpecialUnderPlayer()) > 0)
                    break;
            }
            Assert.That(cc.isGrounded, Is.True, "player should be grounded on nukage");
            Assert.That(SectorDamageTable.DamagePerTick(floor.SectorSpecialUnderPlayer()),
                Is.GreaterThan(0), "raycast should see the damaging sector");

            int before = health.Health;
            int applied = floor.TryApplyFloorDamageOnce();
            Assert.That(applied, Is.GreaterThan(0), "nukage should damage without suit");
            Assert.That(health.Health, Is.LessThan(before));

            inv.Powers.GiveIronFeet(2100);
            before = health.Health;
            applied = floor.TryApplyFloorDamageOnce();
            Assert.That(applied, Is.EqualTo(0), "suit blocks floor damage");
            Assert.That(health.Health, Is.EqualTo(before));
        }
    }
}
