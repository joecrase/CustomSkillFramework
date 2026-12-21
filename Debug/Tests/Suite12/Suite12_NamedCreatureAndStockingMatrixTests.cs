using System;
using System.Collections.Generic;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 12L: Exhaustive 42-creature named vs. parent-group matrix, shop and loot
    /// stocking verification (<see cref="DaggerfallTradeWindow"/> &amp; <c>OnLootSpawned</c>),
    /// and overlapping intra-group named-creature combat math.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12L.1   | All 42 named vanilla creatures x parent group combos  | Standalone &amp; combined named+group math with 0 bleed
    /// 12L.2   | Shop vs Loot gating, TargetWeaponTags &amp; UID dedup     | AllowShops/AllowLoot/MinLevel/Tags &amp; UID dedup hold
    /// 12L.3   | Intra-group multiple named creatures + parent group   | Daedroth/FireDaedra/FrostDaedra resolve distinct sums
    /// </code>
    /// </remarks>
    internal static class Suite12_NamedCreatureAndStockingMatrixTests
    {
        private static readonly MethodInfo LootTableHookMethod =
            typeof(CustomMaterialLootHook).GetMethod("HandleLootSpawned", BindingFlags.Static | BindingFlags.NonPublic);
        private static readonly FieldInfo TradeMerchantItemsField =
            typeof(DaggerfallTradeWindow).GetField("merchantItems", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo TradeHookMethod =
            typeof(CustomMaterialLootHook).GetMethod("HandleTradeWindowPushed", BindingFlags.Static | BindingFlags.NonPublic);

        /// <summary>
        /// Executes all Section 12L named-creature, stocking, and intra-group overlap checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12L] Running 42-Creature Matrix, Shop/Loot Stocking & Intra-Group Named+Group Overlap tests...");

            Suite12_MaterialCatalog.RegisterEdgeMatrixMaterials();
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);

            bool namedCreatureMatrixOk = VerifyExhaustiveNamedCreatureMatrix(player, out string creatureDetail);
            if (!namedCreatureMatrixOk)
                Debug.LogWarning($"[12L.1-Diag] {creatureDetail}");
            CustomSkillTestHarness.Assert(namedCreatureMatrixOk, $"12L.1: Exhaustive named vanilla creature x group matrix failed ({creatureDetail})", ref passed, ref total, failures);

            bool shopAndLootOk = VerifyExhaustiveShopAndLootStocking(player, out string shopDetail);
            if (!shopAndLootOk)
                Debug.LogWarning($"[12L.2-Diag] {shopDetail}");
            CustomSkillTestHarness.Assert(shopAndLootOk, $"12L.2: Exhaustive shop & loot stocking matrix failed ({shopDetail})", ref passed, ref total, failures);

            bool overlapGroupNamedOk = VerifyOverlappingGroupAndNamedCombatMath(player, out string overlapDetail);
            if (!overlapGroupNamedOk)
                Debug.LogWarning($"[12L.3-Diag] {overlapDetail}");
            CustomSkillTestHarness.Assert(overlapGroupNamedOk, $"12L.3: Overlapping group + multiple named creatures math failed ({overlapDetail})", ref passed, ref total, failures);
        }

        private static bool VerifyExhaustiveNamedCreatureMatrix(PlayerEntity player, out string detail)
        {
            detail = "OK";
            MobileTypes[] monsters = CustomSkillTestConstants.AllVanillaMonsterTypes;
            int totalCreatures = monsters.Length + 1;
            var objects = new GameObject[totalCreatures];
            var behaviours = new DaggerfallEntityBehaviour[totalCreatures];
            var enemies = new EnemyEntity[totalCreatures];
            var names = new string[totalCreatures];
            var groups = new string[totalCreatures];
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            GameObject sharedProbeAGo = LiveCombatTestFixtures.SpawnEnemyMonster(
                "CSF_S12_M4_SharedCareerProbeA", MobileTypes.Rat, 2000, new Vector3(-4f, 0f, 3f), out _, out EnemyEntity sharedProbeA);
            GameObject sharedProbeBGo = LiveCombatTestFixtures.SpawnEnemyMonster(
                "CSF_S12_M4_SharedCareerProbeB", MobileTypes.Rat, 2000, new Vector3(-6f, 0f, 3f), out _, out EnemyEntity sharedProbeB);
            try
            {
                SpawnAllVanillaCreatures(monsters, objects, behaviours, enemies, names, groups, sharedProbeA);
                var poolB = new CreaturePoolContext { Objects = objects, Enemies = enemies, Monsters = monsters, Groups = groups, FallbackProbe = sharedProbeB };
                for (int c = 0; c != totalCreatures; c++)
                {
                    EnemyEntity targetEnemy = ResolveCreatureSlot(objects, enemies, monsters, c, sharedProbeA);
                    int otherIdx = FindUnrelatedCreatureIndex(targetEnemy, groups[c], poolB, (c + 7) % totalCreatures);
                    EnemyEntity otherEnemy = ResolveCreatureSlot(objects, enemies, monsters, otherIdx, sharedProbeB);

                    if (!VerifySingleNamedCreaturePair(targetEnemy, names[c], groups[c], otherEnemy, names[otherIdx], groups[otherIdx], out detail))
                        return false;
                }

                return VerifyLiveCreatureArchetypeSwings(player, monsters, objects, behaviours, enemies, out detail);
            }
            finally
            {
                if (sharedProbeAGo != null)
                    UnityEngine.Object.DestroyImmediate(sharedProbeAGo);
                if (sharedProbeBGo != null)
                    UnityEngine.Object.DestroyImmediate(sharedProbeBGo);
                for (int i = 0; i != totalCreatures; i++)
                {
                    if (objects[i] != null)
                        UnityEngine.Object.DestroyImmediate(objects[i]);
                }
            }
        }

        private static EnemyEntity ResolveCreatureSlot(GameObject[] objects, EnemyEntity[] enemies, MobileTypes[] monsters, int idx, EnemyEntity fallbackProbe)
        {
            if (objects[idx] != null)
                return enemies[idx];
            ConfigureCreatureCareer(fallbackProbe, monsters, idx);
            return fallbackProbe;
        }

        private struct CreaturePoolContext
        {
            public GameObject[] Objects;
            public EnemyEntity[] Enemies;
            public MobileTypes[] Monsters;
            public string[] Groups;
            public EnemyEntity FallbackProbe;
        }

        private static int FindUnrelatedCreatureIndex(
            EnemyEntity targetEnemy,
            string targetGroup,
            CreaturePoolContext pool,
            int startIdx)
        {
            int idx = startIdx;
            EnemyEntity candidate = ResolveCreatureSlot(pool.Objects, pool.Enemies, pool.Monsters, idx, pool.FallbackProbe);
            while (SharesAnyTargetGroup(targetEnemy, targetGroup, candidate, pool.Groups[idx]))
            {
                idx = (idx + 1) % pool.Groups.Length;
                candidate = ResolveCreatureSlot(pool.Objects, pool.Enemies, pool.Monsters, idx, pool.FallbackProbe);
            }
            return idx;
        }

        private static bool VerifyLiveCreatureArchetypeSwings(
            PlayerEntity player,
            MobileTypes[] monsters,
            GameObject[] objects,
            DaggerfallEntityBehaviour[] behaviours,
            EnemyEntity[] enemies,
            out string detail)
        {
            detail = "OK";
            for (int i = 0; i != objects.Length; i++)
            {
                if (objects[i] != null)
                {
                    objects[i].transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                    objects[i].SendMessage(DfuReflectionKeys.MSG_START, SendMessageOptions.DontRequireReceiver);
                }
                LiveCombatTestFixtures.SetEnemyAwareOfAttacker(objects[i], player.EntityBehaviour);
            }

            int idxDaedroth = Array.IndexOf(monsters, MobileTypes.Daedroth);
            int idxFireDaedra = Array.IndexOf(monsters, MobileTypes.FireDaedra);
            int idxKnight = monsters.Length;
            DaggerfallUnityItem comboSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite12_MaterialCatalog.MAT_M4_DAEDROTH_COMBO);
            int strMod = FormulaHelper.DamageModifier(player.Stats.LiveStrength);
            int peakDaedroth = MeasurePeakFrontalAttack(player, enemies[idxDaedroth], comboSword, 40);
            int peakFireDaedra = MeasurePeakFrontalAttack(player, enemies[idxFireDaedra], comboSword, 40);
            int peakKnight = MeasurePeakFrontalAttack(player, enemies[idxKnight], comboSword, 40);
            if (peakDaedroth < 1 + strMod + 35 || peakFireDaedra < 1 + strMod + 15 || peakKnight > peakDaedroth - 20)
            {
                LastPlayerAttackSnapshot snap = CombatToHitHudOverlay.GetLastAttackSnapshotForTest();
                string matId = CustomMaterialRegistry.GetMaterialForItem(comboSword)?.MaterialId ?? "null";
                detail = $"Live named+group swing check failed (Daedroth={peakDaedroth}, FireDaedra={peakFireDaedra}, Knight={peakKnight}, strMod={strMod}, mat='{matId}', vsDmg={snap.CustomMaterialVsDamage}, extDelta={snap.ExternalDamageDelta}, extProv='{snap.ExternalDamageProvider ?? "none"}')";
                return false;
            }

            MobileTypes[] extraArchetypes = { MobileTypes.Imp, MobileTypes.IronAtronach, MobileTypes.Lich, MobileTypes.Dragonling_Alternate };
            DaggerfallUnityItem baselineIronSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            for (int a = 0; a != extraArchetypes.Length; a++)
            {
                int archIdx = Array.IndexOf(monsters, extraArchetypes[a]);
                if (archIdx < 0 || behaviours[archIdx] == null)
                    continue;
                int archDmg = LiveCombatAssertionHelpers.MeasurePeakLiveSwing(player, behaviours[archIdx], enemies[archIdx], baselineIronSword, 6);
                if (archDmg <= 0)
                {
                    detail = $"Live 3D swing failed on archetype {extraArchetypes[a]} (dmg={archDmg})";
                    return false;
                }
            }
            return true;
        }

        private static bool NeedsLive3DArchetype(MobileTypes mob)
        {
            return mob == MobileTypes.Daedroth ||
                   mob == MobileTypes.FireDaedra ||
                   mob == MobileTypes.Knight ||
                   mob == MobileTypes.Imp ||
                   mob == MobileTypes.IronAtronach ||
                   mob == MobileTypes.Lich ||
                   mob == MobileTypes.Dragonling_Alternate;
        }

        private static void SpawnAllVanillaCreatures(
            MobileTypes[] monsters,
            GameObject[] objects,
            DaggerfallEntityBehaviour[] behaviours,
            EnemyEntity[] enemies,
            string[] names,
            string[] groups,
            EnemyEntity sharedProbeA)
        {
            for (int i = 0; i != objects.Length; i++)
            {
                bool isClass = i == monsters.Length;
                MobileTypes mob = isClass ? MobileTypes.Knight : monsters[i];
                EntityTypes entType = isClass ? EntityTypes.EnemyClass : EntityTypes.EnemyMonster;
                names[i] = mob.ToString();

                if (NeedsLive3DArchetype(mob))
                {
                    objects[i] = LiveCombatTestFixtures.CreateLiveEnemy(
                        new LiveCombatTestFixtures.LiveEnemySpawnRequest
                        {
                            Name = $"CSF_S12_M4_{names[i]}",
                            MobileType = mob,
                            EntityType = entType,
                            MinMetal = WeaponMaterialTypes.Iron,
                            MaxHealth = 2000,
                            Position = new Vector3((i % 8) * 1.5f, 0f, 3f + (i / 8) * 1.5f)
                        },
                        out behaviours[i], out enemies[i]);
                    ConfigureCreatureCareer(enemies[i], monsters, i);
                    groups[i] = ResolveExpectedGroupKey(enemies[i]);
                }
                else
                {
                    ConfigureCreatureCareer(sharedProbeA, monsters, i);
                    groups[i] = ResolveExpectedGroupKey(sharedProbeA);
                }
            }
        }

        private static void ConfigureCreatureCareer(EnemyEntity enemy, MobileTypes[] monsters, int index)
        {
            bool isClass = index == monsters.Length;
            MobileTypes mob = isClass ? MobileTypes.Knight : monsters[index];
            if (!isClass)
            {
                MobileEnemy mobCfg = ResolveVanillaMobileTemplate(mob);
                mobCfg.ID = (int)mob;
                mobCfg.MinMetalToHit = WeaponMaterialTypes.Iron;
                mobCfg.MinHealth = 2000;
                mobCfg.MaxHealth = 2000;
                mobCfg.MinDamage = 10;
                mobCfg.MaxDamage = 15;
                mobCfg.Level = 5;
                mobCfg.LootTableKey = string.Empty;
                enemy.SetEnemyCareer(mobCfg, EntityTypes.EnemyMonster);
            }
            else
            {
                enemy.ItemEquipTable.Clear();
            }
        }

        private static MobileEnemy ResolveVanillaMobileTemplate(MobileTypes mob)
        {
            MobileEnemy[] all = EnemyBasics.Enemies;
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].ID == (int)mob)
                        return all[i];
                }
            }
            return default;
        }

        private static int MeasurePeakFrontalAttack(PlayerEntity player, EnemyEntity target, DaggerfallUnityItem weapon, int swings)
        {
            int peak = 0;
            for (int i = 0; i != swings; i++)
            {
                target.MaxHealth = 2000;
                target.CurrentHealth = 2000;
                LiveCombatTestFixtures.SetPermissiveHitAc(target);
                int dmg = FormulaHelper.CalculateAttackDamage(player, target, isEnemyFacingAwayFromPlayer: false, weaponAnimTime: 1000, weapon: weapon);
                if (dmg > peak)
                    peak = dmg;
            }
            return peak;
        }

        private static bool VerifySingleNamedCreaturePair(
            EnemyEntity targetEnemy,
            string targetName,
            string ownGroup,
            EnemyEntity otherEnemy,
            string otherName,
            string otherGroup,
            out string detail)
        {
            detail = "OK";
            var soloWep = new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_m4_solo_wep",
                DisplayName = "SoloBane",
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { targetName, 25 } },
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { targetName, 40 } },
                CanHitTargets = new List<string> { targetName }
            };
            var soloArm = new CustomMaterialDefinition
            {
                MaterialId = "csf_s12_m4_solo_arm",
                DisplayName = "SoloWard",
                ArmorRating = 4,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { targetName, 14 } },
                DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { targetName, 35 } }
            };

            int soloDmg = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloWep.DamageVsTarget, targetEnemy);
            int soloHit = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloWep.ToHitVsTarget, targetEnemy);
            int soloDr = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloArm.DamageReductionVsTarget, targetEnemy);
            int soloDefHit = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloArm.DefenseToHitVsTarget, targetEnemy);
            int bleedDmg = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloWep.DamageVsTarget, otherEnemy);
            int bleedHit = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloWep.ToHitVsTarget, otherEnemy);
            int bleedDr = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloArm.DamageReductionVsTarget, otherEnemy);
            int bleedDefHit = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(soloArm.DefenseToHitVsTarget, otherEnemy);

            targetEnemy.MinMetalToHit = WeaponMaterialTypes.Daedric;
            otherEnemy.MinMetalToHit = WeaponMaterialTypes.Daedric;
            bool canHitMatch = CustomMaterialTargetResolver.CanMaterialHitTarget(soloWep, targetEnemy);
            bool canHitOther = CustomMaterialTargetResolver.CanMaterialHitTarget(soloWep, otherEnemy);
            targetEnemy.MinMetalToHit = WeaponMaterialTypes.Iron;
            otherEnemy.MinMetalToHit = WeaponMaterialTypes.Iron;

            if (soloDmg != 25 || soloHit != 40 || soloDr != 14 || soloDefHit != 35 ||
                bleedDmg != 0 || bleedHit != 0 || bleedDr != 0 || bleedDefHit != 0 || !canHitMatch || canHitOther)
            {
                detail = $"Solo named creature '{targetName}' (group={ownGroup}) vs '{otherName}' (group={otherGroup}) failed: dmg={soloDmg}/25, hit={soloHit}/40, dr={soloDr}/14, defHit={soloDefHit}/35, bleed=[{bleedDmg},{bleedHit},{bleedDr},{bleedDefHit}], canHit={canHitMatch}/true, bleedHit={canHitOther}/false";
                return false;
            }

            var comboDict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                { targetName, 20 }, { ownGroup, 15 }, { otherName, 50 }, { otherGroup, 30 }
            };
            int comboValTarget = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(comboDict, targetEnemy);
            int comboValOther = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(comboDict, otherEnemy);
            if (comboValTarget != 35 || comboValOther != 80)
            {
                detail = $"Combined named+group dict failed for '{targetName}'+{ownGroup} (got {comboValTarget}/35 and {comboValOther}/80)";
                return false;
            }
            return true;
        }

        private static bool VerifyExhaustiveShopAndLootStocking(PlayerEntity player, out string detail)
        {
            detail = "OK";
            int origLevel = player.Level;
            CustomMaterialLootHook.ClearProcessedCache();
            try
            {
                player.Level = 5;
                List<CustomMaterialDefinition> shopLv5 = CustomMaterialLootHook.GetEligibleMaterials(forShop: true, playerLevel: 5);
                List<CustomMaterialDefinition> lootLv5 = CustomMaterialLootHook.GetEligibleMaterials(forShop: false, playerLevel: 5);
                if (!shopLv5.Exists(m => m.MaterialId == Suite12_MaterialCatalog.MAT_M5_SHOP_ONLY) ||
                    lootLv5.Exists(m => m.MaterialId == Suite12_MaterialCatalog.MAT_M5_SHOP_ONLY) ||
                    !lootLv5.Exists(m => m.MaterialId == Suite12_MaterialCatalog.MAT_M5_LOOT_ONLY) ||
                    shopLv5.Exists(m => m.MaterialId == Suite12_MaterialCatalog.MAT_M5_LOOT_ONLY) ||
                    shopLv5.Exists(m => m.MaterialId == Suite12_MaterialCatalog.MAT_M5_HIGH_LVL_SHOP) ||
                    shopLv5.Exists(m => m.MaterialId == Suite12_MaterialCatalog.MAT_M5_ZERO_WEIGHT))
                {
                    detail = "GetEligibleMaterials shop/loot/level/weight gating failed";
                    return false;
                }

                List<CustomMaterialDefinition> shopLv25 = CustomMaterialLootHook.GetEligibleMaterials(forShop: true, playerLevel: 25);
                if (!shopLv25.Exists(m => m.MaterialId == Suite12_MaterialCatalog.MAT_M5_HIGH_LVL_SHOP))
                {
                    detail = "MinPlayerLevel=25 shop material failed to unlock at playerLevel=25";
                    return false;
                }

                DaggerfallUnityItem longsword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                DaggerfallUnityItem dagger = ItemBuilder.CreateWeapon(Weapons.Dagger, WeaponMaterialTypes.Iron);
                DaggerfallUnityItem cuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                DaggerfallUnityItem towerShield = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Tower_Shield, ArmorMaterialTypes.Iron);
                List<string> armorTags = CustomMaterialRegistry.GetById(Suite12_MaterialCatalog.MAT_M5_TAG_ARMOR).TargetWeaponTags;
                List<string> weaponTags = CustomMaterialRegistry.GetById(Suite12_MaterialCatalog.MAT_M5_TAG_WEAPON).TargetWeaponTags;
                List<string> shieldTags = CustomMaterialRegistry.GetById(Suite12_MaterialCatalog.MAT_M5_TAG_SHIELD).TargetWeaponTags;
                List<string> swordTags = CustomMaterialRegistry.GetById(Suite12_MaterialCatalog.MAT_M5_TAG_LONGSWORD).TargetWeaponTags;

                bool tagsOk =
                    CustomMaterialLootHook.ItemMatchesTargetTags(cuirass, armorTags) &&
                    !CustomMaterialLootHook.ItemMatchesTargetTags(longsword, armorTags) &&
                    !CustomMaterialLootHook.ItemMatchesTargetTags(towerShield, armorTags) &&
                    CustomMaterialLootHook.ItemMatchesTargetTags(longsword, weaponTags) &&
                    !CustomMaterialLootHook.ItemMatchesTargetTags(cuirass, weaponTags) &&
                    CustomMaterialLootHook.ItemMatchesTargetTags(towerShield, shieldTags) &&
                    !CustomMaterialLootHook.ItemMatchesTargetTags(cuirass, shieldTags) &&
                    CustomMaterialLootHook.ItemMatchesTargetTags(longsword, swordTags) &&
                    !CustomMaterialLootHook.ItemMatchesTargetTags(dagger, swordTags);
                if (!tagsOk)
                {
                    detail = "TargetWeaponTags tag isolation failed across Armor / Weapon / Shield / TemplateName";
                    return false;
                }

                if (!VerifyTradeWindowShelfStocking(out detail))
                    return false;

                var dungeonLoot = new ItemCollection();
                DaggerfallUnityItem lootSword = ItemBuilder.CreateWeapon(Weapons.Broadsword, WeaponMaterialTypes.Iron);
                dungeonLoot.AddItem(lootSword);
                LootTableHookMethod?.Invoke(null, new object[] { null, new TabledLootSpawnedEventArgs { Key = "CSF_TestChest", Items = dungeonLoot } });
                CustomMaterialDefinition lootedMat = CustomMaterialRegistry.GetMaterialForItem(lootSword);
                if (lootedMat == null || !lootedMat.AllowLoot)
                {
                    detail = $"LootTables.OnLootSpawned failed to convert chest item (mat={lootedMat?.MaterialId ?? "null"})";
                    return false;
                }
                return true;
            }
            finally
            {
                player.Level = origLevel;
                CustomMaterialLootHook.ClearProcessedCache();
            }
        }

        private static bool VerifyTradeWindowShelfStocking(out string detail)
        {
            detail = "OK";
            var merchantShelf = new ItemCollection();
            var shelfSwords = new List<DaggerfallUnityItem>(16);
            var shelfCuirasses = new List<DaggerfallUnityItem>(16);
            var shelfShields = new List<DaggerfallUnityItem>(16);

            for (int k = 0; k != 16; k++)
            {
                DaggerfallUnityItem sw = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                DaggerfallUnityItem cu = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                DaggerfallUnityItem sh = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Tower_Shield, ArmorMaterialTypes.Iron);
                shelfSwords.Add(sw);
                shelfCuirasses.Add(cu);
                shelfShields.Add(sh);
                merchantShelf.AddItem(sw);
                merchantShelf.AddItem(cu);
                merchantShelf.AddItem(sh);
            }

            DaggerfallUnityItem shelfArrows = ItemBuilder.CreateWeapon(Weapons.Arrow, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem shelfArtifact = ItemBuilder.CreateItem(ItemGroups.Artifacts, (int)ArtifactsSubTypes.Chrysamere);
            DaggerfallUnityItem shelfPreCustom = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Mace, Suite12_MaterialCatalog.MAT_M5_LOOT_ONLY);
            string preCustomName = shelfPreCustom.shortName;
            merchantShelf.AddItem(shelfArrows);
            merchantShelf.AddItem(shelfArtifact);
            merchantShelf.AddItem(shelfPreCustom);

            var tradeWindow = (DaggerfallTradeWindow)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(DaggerfallTradeWindow));
            TradeMerchantItemsField?.SetValue(tradeWindow, merchantShelf);
            TradeHookMethod?.Invoke(null, new object[] { tradeWindow });

            CustomMaterialDefinition swordMat = FindFirstCustomMaterial(shelfSwords);
            CustomMaterialDefinition cuirassMat = FindFirstCustomMaterial(shelfCuirasses);
            CustomMaterialDefinition shieldMat = FindFirstCustomMaterial(shelfShields);

            bool eligibleConverted = swordMat != null && swordMat.AllowShops && cuirassMat != null && cuirassMat.AllowShops && shieldMat != null && shieldMat.AllowShops;
            bool excludedUntouched = CustomMaterialRegistry.GetMaterialForItem(shelfArrows) == null && CustomMaterialRegistry.GetMaterialForItem(shelfArtifact) == null && shelfPreCustom.shortName == preCustomName;

            string swordNameAfterFirstPush = shelfSwords[0].shortName;
            TradeHookMethod?.Invoke(null, new object[] { tradeWindow });
            bool uidDedupOk = shelfSwords[0].shortName == swordNameAfterFirstPush;

            if (!eligibleConverted || !excludedUntouched || !uidDedupOk)
            {
                detail = $"DaggerfallTradeWindow shop stocking failed (eligible={eligibleConverted}, excluded={excludedUntouched}, dedup={uidDedupOk})";
                return false;
            }
            return true;
        }

        private static CustomMaterialDefinition FindFirstCustomMaterial(List<DaggerfallUnityItem> items)
        {
            for (int i = 0; i != items.Count; i++)
            {
                CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(items[i]);
                if (mat != null)
                    return mat;
            }
            return null;
        }

        private static bool VerifyOverlappingGroupAndNamedCombatMath(PlayerEntity player, out string detail)
        {
            detail = "OK";
            GameObject daedrothGo = LiveCombatTestFixtures.SpawnEnemyMonster(
                "CSF_S12_M6_Daedroth", MobileTypes.Daedroth, 2000, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour daedrothBeh, out EnemyEntity daedroth);
            GameObject fireDaedraGo = LiveCombatTestFixtures.SpawnEnemyMonster(
                "CSF_S12_M6_FireDaedra", MobileTypes.FireDaedra, 2000, new Vector3(2f, 0f, 3f), out DaggerfallEntityBehaviour fireDaedraBeh, out EnemyEntity fireDaedra);
            GameObject frostDaedraGo = LiveCombatTestFixtures.SpawnEnemyMonster(
                "CSF_S12_M6_FrostDaedra", MobileTypes.FrostDaedra, 2000, new Vector3(4f, 0f, 3f), out DaggerfallEntityBehaviour frostDaedraBeh, out EnemyEntity frostDaedra);
            try
            {
                daedrothGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                fireDaedraGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                frostDaedraGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                daedrothGo.SendMessage(DfuReflectionKeys.MSG_START, SendMessageOptions.DontRequireReceiver);
                fireDaedraGo.SendMessage(DfuReflectionKeys.MSG_START, SendMessageOptions.DontRequireReceiver);
                frostDaedraGo.SendMessage(DfuReflectionKeys.MSG_START, SendMessageOptions.DontRequireReceiver);
                LiveCombatTestFixtures.SetEnemyAwareOfAttacker(daedrothGo, player.EntityBehaviour);
                LiveCombatTestFixtures.SetEnemyAwareOfAttacker(fireDaedraGo, player.EntityBehaviour);
                LiveCombatTestFixtures.SetEnemyAwareOfAttacker(frostDaedraGo, player.EntityBehaviour);

                EnemyEntity[] siblings = { daedroth, fireDaedra, frostDaedra };
                MobileTypes[] siblingTypes = { MobileTypes.Daedroth, MobileTypes.FireDaedra, MobileTypes.FrostDaedra };
                for (int i = 0; i != siblings.Length; i++)
                {
                    MobileEnemy mobCfg = ResolveVanillaMobileTemplate(siblingTypes[i]);
                    mobCfg.ID = (int)siblingTypes[i];
                    mobCfg.MinMetalToHit = WeaponMaterialTypes.Iron;
                    mobCfg.MinHealth = 2000;
                    mobCfg.MaxHealth = 2000;
                    mobCfg.MinDamage = 30;
                    mobCfg.MaxDamage = 30;
                    mobCfg.Level = 5;
                    mobCfg.LootTableKey = string.Empty;
                    siblings[i].SetEnemyCareer(mobCfg, EntityTypes.EnemyMonster);
                    siblings[i].Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);
                }

                CustomMaterialDefinition intraOffWep = CustomMaterialRegistry.GetById(Suite12_MaterialCatalog.MAT_M6_INTRA_OFF_WEP);
                int offDaedroth = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(intraOffWep.DamageVsTarget, daedroth);
                int offFire = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(intraOffWep.DamageVsTarget, fireDaedra);
                int offFrost = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(intraOffWep.DamageVsTarget, frostDaedra);
                if (offDaedroth != 32 || offFire != -6 || offFrost != 12)
                {
                    detail = $"Intra-group offensive overlap mismatch (Daedroth={offDaedroth}/32, FireDaedra={offFire}/-6, FrostDaedra={offFrost}/12)";
                    return false;
                }

                player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
                DaggerfallUnityItem intraSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite12_MaterialCatalog.MAT_M6_INTRA_OFF_WEP);
                int peakDaedroth = MeasurePeakFrontalAttack(player, daedroth, intraSword, 40);
                int peakFrostDaedra = MeasurePeakFrontalAttack(player, frostDaedra, intraSword, 40);
                int peakFireDaedra = MeasurePeakFrontalAttack(player, fireDaedra, intraSword, 40);
                if (peakDaedroth <= peakFrostDaedra || peakFrostDaedra <= peakFireDaedra)
                {
                    LastPlayerAttackSnapshot snap = CombatToHitHudOverlay.GetLastAttackSnapshotForTest();
                    string matId = CustomMaterialRegistry.GetMaterialForItem(intraSword)?.MaterialId ?? "null";
                    detail = $"Live P->E intra-group swing ordering failed ({peakDaedroth} > {peakFrostDaedra} > {peakFireDaedra}, mat='{matId}', vsDmg={snap.CustomMaterialVsDamage}, extDelta={snap.ExternalDamageDelta}, extProv='{snap.ExternalDamageProvider ?? "none"}')";
                    return false;
                }

                CustomMaterialDefinition opposingDefArm = CustomMaterialRegistry.GetById(Suite12_MaterialCatalog.MAT_M6_OPPOSING_DEF);
                int defDaedroth = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(opposingDefArm.DamageReductionVsTarget, daedroth);
                int defFire = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(opposingDefArm.DamageReductionVsTarget, fireDaedra);
                int defFrost = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(opposingDefArm.DamageReductionVsTarget, frostDaedra);
                if (defDaedroth != -7 || defFire != 25 || defFrost != 15)
                {
                    detail = $"Opposing-sign defensive overlap failed (Daedroth={defDaedroth}/-7, FireDaedra={defFire}/25, FrostDaedra={defFrost}/15)";
                    return false;
                }

                var sibCtx = new DaedraSiblingContext { Daedroth = daedroth, DaedrothBeh = daedrothBeh, FireDaedra = fireDaedra, FireDaedraBeh = fireDaedraBeh, FrostDaedra = frostDaedra, FrostDaedraBeh = frostDaedraBeh };
                return VerifyDaedraSiblingDefensesAndEvE(player, sibCtx, out detail);
            }
            finally
            {
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                UnityEngine.Object.DestroyImmediate(daedrothGo);
                UnityEngine.Object.DestroyImmediate(fireDaedraGo);
                UnityEngine.Object.DestroyImmediate(frostDaedraGo);
            }
        }

        private static bool VerifyDaedraSiblingDefensesAndEvE(PlayerEntity player, DaedraSiblingContext sib, out string detail)
        {
            detail = "OK";
            CustomMaterialDefinition stackPieceDef = CustomMaterialRegistry.GetById(Suite12_MaterialCatalog.MAT_M6_STACK_PIECE);
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            DaggerfallUnityItem stackCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, Suite12_MaterialCatalog.MAT_M6_STACK_PIECE);
            DaggerfallUnityItem stackHelm = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Helm, Suite12_MaterialCatalog.MAT_M6_STACK_PIECE);
            player.Items.AddItem(stackCuirass);
            player.Items.AddItem(stackHelm);
            try
            {
                player.ItemEquipTable.EquipItem(stackCuirass, alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(stackHelm, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                stackPieceDef.DefenseStackMode = DefenseStackMode.PerPiece;
                int ppDaedroth = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, sib.Daedroth, (int)BodyParts.Chest);
                int ppFireDaedra = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, sib.FireDaedra, (int)BodyParts.Chest);
                int ppFrostDaedra = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, sib.FrostDaedra, (int)BodyParts.Chest);

                stackPieceDef.DefenseStackMode = DefenseStackMode.HighestOnly;
                int hoDaedroth = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, sib.Daedroth, (int)BodyParts.Chest);
                int hoFireDaedra = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, sib.FireDaedra, (int)BodyParts.Chest);
                int hoFrostDaedra = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, sib.FrostDaedra, (int)BodyParts.Chest);

                if (ppDaedroth != 44 || ppFireDaedra != -12 || ppFrostDaedra != 20 || hoDaedroth != 22 || hoFireDaedra != -6 || hoFrostDaedra != 10)
                {
                    detail = $"Multi-piece E->P group+named stacking failed (pp=[{ppDaedroth}/44,{ppFireDaedra}/-12,{ppFrostDaedra}/20], ho=[{hoDaedroth}/22,{hoFireDaedra}/-6,{hoFrostDaedra}/10])";
                    return false;
                }

                stackPieceDef.DefenseStackMode = DefenseStackMode.PerPiece;
                LiveCombatTestFixtures.SetPermissiveHitAc(player);
                int maxFromDaedroth = 0;
                int maxFromFireDaedra = 0;
                for (int s = 0; s != 25; s++)
                {
                    stackCuirass.currentCondition = stackCuirass.maxCondition;
                    stackHelm.currentCondition = stackHelm.maxCondition;
                    player.MaxHealth = 2000;
                    player.CurrentHealth = 2000;
                    int d1 = LiveCombatTestFixtures.ExecuteLiveSwing(sib.Daedroth, player.EntityBehaviour, null);
                    if (d1 > maxFromDaedroth) maxFromDaedroth = d1;

                    stackCuirass.currentCondition = stackCuirass.maxCondition;
                    stackHelm.currentCondition = stackHelm.maxCondition;
                    player.MaxHealth = 2000;
                    player.CurrentHealth = 2000;
                    int d2 = LiveCombatTestFixtures.ExecuteLiveSwing(sib.FireDaedra, player.EntityBehaviour, null);
                    if (d2 > maxFromFireDaedra) maxFromFireDaedra = d2;
                }
                if (maxFromFireDaedra <= maxFromDaedroth + 20)
                {
                    detail = $"Live E->P swings under PerPiece group+named armor failed (fireMax={maxFromFireDaedra} vs daedMax={maxFromDaedroth}, ppDr=[{ppDaedroth},{ppFireDaedra}], cuirassCond={stackCuirass.currentCondition}/{stackCuirass.maxCondition}, pcao={PcaoCompatBridge.IsArmorHitFormulaActive})";
                    return false;
                }

                CustomMaterialDefinition humComboDef = CustomMaterialRegistry.GetById(Suite12_MaterialCatalog.MAT_M6_HUM_COMBO_WEP);
                if (CustomMaterialTargetResolver.ResolveTargetDictionaryValue(humComboDef.DamageVsTarget, sib.Daedroth) != 0)
                {
                    detail = "Humanoid+Knight combo dict bled onto Daedroth";
                    return false;
                }
                return true;
            }
            finally
            {
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                player.Items.RemoveItem(stackCuirass);
                player.Items.RemoveItem(stackHelm);
            }
        }

        private static bool SharesAnyTargetGroup(EnemyEntity a, string groupA, EnemyEntity b, string groupB)
        {
            if (string.Equals(groupA, groupB, StringComparison.OrdinalIgnoreCase))
                return true;
            string dfuGroupA = a.EntityType == EntityTypes.EnemyClass ? DFCareer.EnemyGroups.Humanoid.ToString() : a.GetEnemyGroup().ToString();
            string dfuGroupB = b.EntityType == EntityTypes.EnemyClass ? DFCareer.EnemyGroups.Humanoid.ToString() : b.GetEnemyGroup().ToString();
            return string.Equals(dfuGroupA, groupB, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(dfuGroupB, groupA, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(dfuGroupA, dfuGroupB, StringComparison.OrdinalIgnoreCase);
        }

        private static string ResolveExpectedGroupKey(EnemyEntity enemy)
        {
            if (enemy.EntityType == EntityTypes.EnemyClass)
                return DFCareer.EnemyGroups.Humanoid.ToString();
            if (enemy.CareerIndex == (int)MonsterCareers.Imp || enemy.CareerIndex == (int)MonsterCareers.Spriggan || enemy.CareerIndex == (int)MonsterCareers.Nymph)
                return MonsterGroupNames.FEY;
            DFCareer.EnemyGroups grp = enemy.GetEnemyGroup();
            if (grp == DFCareer.EnemyGroups.None &&
                (enemy.CareerIndex == (int)MonsterCareers.FireAtronach || enemy.CareerIndex == (int)MonsterCareers.IronAtronach ||
                 enemy.CareerIndex == (int)MonsterCareers.FleshAtronach || enemy.CareerIndex == (int)MonsterCareers.IceAtronach))
                return MonsterGroupNames.ATRONACHS;
            return grp.ToString();
        }
    }
}
