using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests custom material combat offense and armor defense formulas across Sections 11D, 11E,
    /// 11F, 11G, 11I, 11J, 11M, 11Q, and 11U: tier penetration gates, target damage/evade bonuses,
    /// multi-piece stacking, weapon-only defense isolation, enemy armor sync, and weapon-type math.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 11D-11G, 11I-11J, 11M, 11Q, 11U):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 11D.1   | Hitting Daedric-tier monster with Silver   | Blocked until CanHitTargets/Tiers/Ignore added   |
    /// | 11E.1   | Attacking Daedroth with target bonuses     | Sums Daedra (+8) + Daedroth (+4) = +12; no poison|
    /// | 11F.1   | Equipping Wardplate cuirass on player      | Improves Chest AC, counts 1 equipped &amp; fires hook|
    /// | 11G.1   | Equipping 2 Wardplate pieces (MaxStack=11) | Clamps PerPiece DR at 11; HighestOnly yields 7   |
    /// | 11I.1   | Equipping weapon with defensive stats      | Weapon never leaks armor rating or DR to player  |
    /// | 11J.1   | Running repeated ReverifyOverrides &amp; rolls | Completes without recursion; clears temp buffers |
    /// | 11M.1   | Equipping Dreadplate (+15 AR) on enemy     | Syncs enemy Chest AC by -75 (-15 * 5) cleanly    |
    /// | 11Q.1   | Enemy swinging custom +6 DamageModifier wep| Connects and deals positive damage over 25 rolls |
    /// | 11U.1   | Testing Warhammer/Mace/Bow/Polearm/Unarmed | Specific weapon types override broad categories  |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite11_MaterialCombatDefenseTests
    {
        internal static void Run(
            PlayerEntity player,
            DaggerfallUnityItem origChest,
            DaggerfallUnityItem origLegs,
            DaggerfallUnityItem origRightHand,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            var dummyDaedra = Suite11_MaterialApiTests.CreateTestMonsterEntity(MobileTypes.Daedroth, DFCareer.EnemyGroups.Daedra, WeaponMaterialTypes.Daedric);
            var skeleton = Suite11_MaterialApiTests.CreateTestMonsterEntity(MobileTypes.SkeletalWarrior, DFCareer.EnemyGroups.Undead, WeaponMaterialTypes.Iron);

            RunSection11Dto11G(player, origChest, origLegs, dummyDaedra, skeleton, ref passed, ref total, failures);
            RunSection11Ito11Q(player, origRightHand, skeleton, ref passed, ref total, failures);
            RunSection11U(player, origChest, skeleton, ref passed, ref total, failures);
        }

        private static void RunSection11Dto11G(
            PlayerEntity player,
            DaggerfallUnityItem origChest,
            DaggerfallUnityItem origLegs,
            EnemyEntity dummyDaedra,
            EnemyEntity skeleton,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            // 11D.1: Material Tier Penetration & Target Immunity Gates
            CustomSkillFrameworkMod.LogTrace("[Suite11][11D] Testing EquivalentTier blocking and CanHitTargets/CanHitTiers/IgnoreMaterialCheck...");
            var silverEquiv = new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_DAEDRABANE,
                DisplayName = "Daedrabane",
                EquivalentTier = WeaponMaterialTypes.Silver
            };
            bool blockedByTier = !CustomMaterialTargetResolver.CanMaterialHitTarget(silverEquiv, dummyDaedra);
            silverEquiv.CanHitTargets.Add(MonsterGroupNames.DAEDRA);
            bool allowedByGroup = CustomMaterialTargetResolver.CanMaterialHitTarget(silverEquiv, dummyDaedra);
            silverEquiv.CanHitTargets.Clear();
            silverEquiv.CanHitTiers.Add(WeaponMaterialTypes.Daedric);
            bool allowedByTierList = CustomMaterialTargetResolver.CanMaterialHitTarget(silverEquiv, dummyDaedra);
            silverEquiv.CanHitTiers.Clear();
            silverEquiv.IgnoreMaterialCheck = true;
            bool allowedByIgnore = CustomMaterialTargetResolver.CanMaterialHitTarget(silverEquiv, dummyDaedra);
            if (!blockedByTier || !allowedByGroup || !allowedByTierList || !allowedByIgnore)
                Debug.LogWarning($"[11D.1-Diag] Tier penetration gate mismatch: blocked={blockedByTier}, group={allowedByGroup}, tier={allowedByTierList}, ignore={allowedByIgnore}.");
            CustomSkillTestHarness.Assert(blockedByTier && allowedByGroup && allowedByTierList && allowedByIgnore,
                "11D.1: EquivalentTier blocking or CanHitTargets/CanHitTiers/IgnoreMaterialCheck gate failed", ref passed, ref total, failures);

            // 11E.1: Weapon Offensive Target Bonuses & AllowPoison = false
            CustomSkillFrameworkMod.LogTrace("[Suite11][11E] Testing DamageVsTarget, ToHitVsTarget, and AllowPoison=false...");
            var offMat = new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_DAEDRABANE,
                DisplayName = "Daedrabane",
                EquivalentTier = WeaponMaterialTypes.Daedric,
                DamageModifier = 5,
                ToHitModifier = 25,
                AllowPoison = false,
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.DAEDRA, 8 }, { MonsterGroupNames.MONSTER_DAEDROTH, 4 } },
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.DAEDRA, 15 } }
            };
            CustomMaterialRegistry.RegisterMaterial(offMat);
            int dmgBonus = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(offMat.DamageVsTarget, dummyDaedra);
            int hitBonus = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(offMat.ToHitVsTarget, dummyDaedra);
            DaggerfallUnityItem poisonedSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            poisonedSword.poisonType = (Poisons)1;
            CustomMaterialRegistry.ApplyMaterial(poisonedSword, CustomSkillTestConstants.MAT_DAEDRABANE);
            if (dmgBonus != 12 || hitBonus != 15 || poisonedSword.poisonType != Poisons.None)
                Debug.LogWarning($"[11E.1-Diag] Offensive target bonus mismatch: dmg={dmgBonus}/12, hit={hitBonus}/15, poison={poisonedSword.poisonType}.");
            CustomSkillTestHarness.Assert(dmgBonus == 12 && hitBonus == 15 && poisonedSword.poisonType == Poisons.None,
                $"11E.1: Expected dmgBonus=12 (got {dmgBonus}), hitBonus=15 (got {hitBonus}), poisonType=None (got {poisonedSword.poisonType})",
                ref passed, ref total, failures);

            RunArmorStackingChecks(player, origChest, origLegs, skeleton, ref passed, ref total, failures);
        }

        private static void RunArmorStackingChecks(
            PlayerEntity player,
            DaggerfallUnityItem origChest,
            DaggerfallUnityItem origLegs,
            EnemyEntity skeleton,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            // 11F.1 & 11G.1: Armor Rating Sync, Stacking & Lifecycle Callbacks
            CustomSkillFrameworkMod.LogTrace("[Suite11][11F/11G] Testing ArmorValues AC sync, stacking, MaxStackBonus, and callbacks...");
            bool equipFired = false;
            bool unequipFired = false;
            var wardMat = new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_WARDPLATE,
                DisplayName = "Wardplate",
                ArmorRating = 12,
                FlatDamageReduction = 3,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 4 } },
                DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 10 } },
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 30 }, { CombatDomainKeys.ELEMENT_POISON, 20 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 10 } },
                PoisonDurationMultiplier = 0.5f,
                DefenseStackMode = DefenseStackMode.PerPiece,
                MaxStackBonus = 11,
                OnEquipCallback = _ => equipFired = true,
                OnUnequipCallback = _ => unequipFired = true
            };
            CustomMaterialRegistry.RegisterMaterial(wardMat);

            if (origChest != null) player.ItemEquipTable.UnequipItem(origChest);
            if (origLegs != null) player.ItemEquipTable.UnequipItem(origLegs);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            int unarmoredChestAc = player.ArmorValues[(int)BodyParts.Chest];

            DaggerfallUnityItem tempCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(tempCuirass, CustomSkillTestConstants.MAT_WARDPLATE);
            player.ItemEquipTable.EquipItem(tempCuirass, alwaysEquip: true);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            int equippedChestAc = player.ArmorValues[(int)BodyParts.Chest];

            int eqCount = 0;
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_EQUIPPED_CUSTOM_MATERIALS, null, out Dictionary<string, int> equippedCounts);
            bool hasWardplateCount = equippedCounts != null && equippedCounts.TryGetValue(CustomSkillTestConstants.MAT_WARDPLATE, out eqCount) && eqCount == 1;
            if (!equipFired || equippedChestAc >= unarmoredChestAc || !hasWardplateCount)
                Debug.LogWarning($"[11F.1-Diag] Equip sync failed: fired={equipFired}, ac={unarmoredChestAc}->{equippedChestAc}, count={eqCount}.");
            CustomSkillTestHarness.Assert(equipFired && equippedChestAc < unarmoredChestAc && hasWardplateCount,
                $"11F.1: Equip sync failed (equipFired={equipFired}, ac={unarmoredChestAc}->{equippedChestAc}, count={eqCount})",
                ref passed, ref total, failures);

            DaggerfallUnityItem tempGreaves = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Greaves, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(tempGreaves, CustomSkillTestConstants.MAT_WARDPLATE);
            player.ItemEquipTable.EquipItem(tempGreaves, alwaysEquip: true);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            int cappedDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest);
            int cappedToHitMod = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, skeleton, (int)BodyParts.Chest);
            int fireSaveBonus = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);
            int fireDr = CustomMaterialDefenseResolver.ComputeElementalDamageReduction(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);
            float poisonMult = CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(player);
            wardMat.DefenseStackMode = DefenseStackMode.HighestOnly;
            int singleDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest);

            player.ItemEquipTable.UnequipItem(tempCuirass);
            player.ItemEquipTable.UnequipItem(tempGreaves);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            int restoredChestAc = player.ArmorValues[(int)BodyParts.Chest];

            bool stackAndRestoreOk = cappedDr == 11 && cappedToHitMod == -11 && singleDr == 7 &&
                fireSaveBonus == 11 && fireDr == 11 && Mathf.Approximately(poisonMult, 0.25f) &&
                unequipFired && restoredChestAc == unarmoredChestAc;
            if (!stackAndRestoreOk)
                Debug.LogWarning($"[11G.1-Diag] Stacking/restoration mismatch: dr={cappedDr}/11, toHit={cappedToHitMod}/-11, single={singleDr}/7, fireSave={fireSaveBonus}/11, fireDr={fireDr}/11, poisonMult={poisonMult}/0.25, unequipFired={unequipFired}, restoredAc={restoredChestAc}/{unarmoredChestAc}.");

            CustomSkillTestHarness.Assert(stackAndRestoreOk,
                "11G.1: Multi-piece defensive stacking, elemental/poison modifiers, or unequip restoration failed",
                ref passed, ref total, failures);
        }

        private static void RunSection11Ito11Q(
            PlayerEntity player,
            DaggerfallUnityItem origRightHand,
            EnemyEntity skeleton,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            // 11I.1 & 11J.1: Weapon-Only Defensive Isolation & Re-Entrant Formula Non-Recursion
            CustomSkillFrameworkMod.LogTrace("[Suite11][11I/11J] Testing hybrid weapon defensive isolation and FormulaHelper override non-recursion...");
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_HYBRID_ISOLATION,
                DisplayName = "HybridTest",
                DamageModifier = 5,
                ArmorRating = 15,
                FlatDamageReduction = 6,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 25 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 10 } },
                PoisonDurationMultiplier = 0.5f,
                DefenseStackMode = DefenseStackMode.PerPiece
            });

            if (origRightHand != null) player.ItemEquipTable.UnequipItem(origRightHand);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            int acBeforeHybridWeapon = player.ArmorValues[(int)BodyParts.Chest];

            DaggerfallUnityItem tempHybridSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(tempHybridSword, CustomSkillTestConstants.MAT_HYBRID_ISOLATION);
            player.ItemEquipTable.EquipItem(tempHybridSword, alwaysEquip: true);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            int leakedDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest);
            int leakedHit = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, skeleton, (int)BodyParts.Chest);
            int leakedFireSave = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);
            int leakedFireDr = CustomMaterialDefenseResolver.ComputeElementalDamageReduction(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);
            float leakedPoisonMult = CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(player);
            int acWithHybridWeapon = player.ArmorValues[(int)BodyParts.Chest];
            bool weaponIsolated =
                leakedDr == 0 && leakedHit == 0 && leakedFireSave == 0 && leakedFireDr == 0 &&
                Mathf.Approximately(leakedPoisonMult, 1.0f) && acWithHybridWeapon == acBeforeHybridWeapon;

            player.ItemEquipTable.UnequipItem(tempHybridSword);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            if (!weaponIsolated)
                Debug.LogWarning($"[11I.1-Diag] Hybrid weapon leaked defensive stats: dr={leakedDr}/0, hit={leakedHit}/0, fireSave={leakedFireSave}/0, fireDr={leakedFireDr}/0, poisonMult={leakedPoisonMult}/1.0, ac={acWithHybridWeapon}/{acBeforeHybridWeapon}.");

            CustomSkillTestHarness.Assert(weaponIsolated,
                "11I.1: Hybrid weapon leaked defensive stats onto player", ref passed, ref total, failures);

            // 11J.1: Re-entrant non-recursion
            CustomMaterialFormulaHooks.ReverifyOverrides();
            CustomMaterialFormulaHooks.EnsureOverridesInstalledForHud();
            CustomMaterialFormulaHooks.ReverifyOverrides();
            DaggerfallUnityItem plainIronSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            FormulaHelper.CalculateSuccessfulHit(skeleton, player, 50, (int)BodyParts.Chest);
            FormulaHelper.CalculateAttackDamage(player, skeleton, false, 100, plainIronSword);
            int postReverifyDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest);
            bool nonRecursiveOk = CustomMaterialFormulaHooks.AreOverridesInstalled && postReverifyDr == 0;
            if (!nonRecursiveOk)
                Debug.LogWarning($"[11J.1-Diag] ReverifyOverrides / formula non-recursion check failed: installed={CustomMaterialFormulaHooks.AreOverridesInstalled}, dr={postReverifyDr}/0.");

            CustomSkillTestHarness.Assert(nonRecursiveOk,
                "11J.1: ReverifyOverrides and formula non-recursion check failed", ref passed, ref total, failures);
            // 11M.1 & 11Q.1: Enemy Armor Sync & Enemy Custom Weapon Damage
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_ENEMY_ARMOR,
                DisplayName = "Dreadplate",
                ArmorRating = 15,
                DamageModifier = 6,
                ToHitModifier = 100
            });
            var testEnemy = Suite11_MaterialApiTests.CreateTestMonsterEntity(MobileTypes.SkeletalWarrior, DFCareer.EnemyGroups.Undead, WeaponMaterialTypes.Iron);
            int enemyAcBefore = testEnemy.ArmorValues[(int)BodyParts.Chest];
            DaggerfallUnityItem enemyCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(enemyCuirass, CustomSkillTestConstants.MAT_ENEMY_ARMOR);
            testEnemy.ItemEquipTable.EquipItem(enemyCuirass, alwaysEquip: true, playEquipSounds: false);
            bool enemySynced = CustomMaterialEntityArmorSync.SyncEnemyArmorValues(testEnemy);
            if (!enemySynced || testEnemy.ArmorValues[(int)BodyParts.Chest] != Mathf.Clamp(enemyAcBefore - 75, sbyte.MinValue, sbyte.MaxValue))
                Debug.LogWarning($"[11M.1-Diag] Enemy armor sync failed: synced={enemySynced}, ac={enemyAcBefore}->{testEnemy.ArmorValues[(int)BodyParts.Chest]}.");
            CustomSkillTestHarness.Assert(enemySynced && testEnemy.ArmorValues[(int)BodyParts.Chest] == Mathf.Clamp(enemyAcBefore - 75, sbyte.MinValue, sbyte.MaxValue),
            "11M.1: Enemy armor sync failed", ref passed, ref total, failures);
            var helplessTarget = Suite11_MaterialApiTests.CreateTestMonsterEntity(MobileTypes.Rat, DFCareer.EnemyGroups.Animals, WeaponMaterialTypes.Iron);
            for (int i = 0; i < helplessTarget.ArmorValues.Length; i++) helplessTarget.ArmorValues[i] = 100;
            DaggerfallUnityItem customEnemyWep = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(customEnemyWep, CustomSkillTestConstants.MAT_ENEMY_ARMOR);
            int maxObservedEnemyDmg = 0;
            for (int attempt = 0; attempt < 25; attempt++)
            {
                int dmg = CustomMaterialCombatHooks.OnCalculateAttackDamage(testEnemy, helplessTarget, false, 100, customEnemyWep);
                if (dmg > maxObservedEnemyDmg) maxObservedEnemyDmg = dmg;
            }
            if (maxObservedEnemyDmg <= 0)
                Debug.LogWarning("[11Q.1-Diag] Enemy armed with custom weapon dealt 0 damage across 25 rolls.");
            CustomSkillTestHarness.Assert(maxObservedEnemyDmg > 0,
            "11Q.1: Enemy armed with custom-material weapon dealt 0 damage across 25 attempts", ref passed, ref total, failures);
        }
        private static void RunSection11U(
    PlayerEntity player,
    DaggerfallUnityItem origChest,
    EnemyEntity skeleton,
    ref int passed,
    ref int total,
    List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite11][11U] Testing DamageReductionVsWeaponType, DefenseToHitVsWeaponType, VsMaterial, and vanilla parity...");
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_MATERIAL, new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_WEAPONTYPE_VULN },
                { MaterialDefinitionKeys.DISPLAY_NAME, "Crystalglass" },
                { MaterialDefinitionKeys.ARMOR_RATING, 10 },
                { MaterialDefinitionKeys.DAMAGE_REDUCTION_VS_WEAPON_TYPE, new Dictionary<string, int>
                    {
                        { CombatDomainKeys.WEAPON_WARHAMMER, -6 },
                        { CombatDomainKeys.WEAPON_POLEARM, -4 },
                        { CombatDomainKeys.WEAPON_BLUNT, -3 },
                        { CombatDomainKeys.WEAPON_PIERCING, -1 },
                        { CombatDomainKeys.WEAPON_RANGED, 2 },
                        { CombatDomainKeys.WEAPON_EDGED, 1 }
                    }
                },
                { MaterialDefinitionKeys.DEFENSE_TO_HIT_VS_WEAPON_TYPE, new Dictionary<string, int>
                    {
                        { CombatDomainKeys.WEAPON_WARHAMMER, -15 },
                        { CombatDomainKeys.WEAPON_BLUNT, -5 },
                        { CombatDomainKeys.WEAPON_UNARMED, 8 }
                    }
                },
                { MaterialDefinitionKeys.DAMAGE_REDUCTION_VS_MATERIAL, new Dictionary<string, int>
                    {
                        { CombatDomainKeys.MATERIAL_SILVER, -2 },
                        { CustomSkillTestConstants.MAT_CUSTOM_ATTACKER_WEP, -5 }
                    }
                },
                { MaterialDefinitionKeys.DEFENSE_TO_HIT_VS_MATERIAL, new Dictionary<string, int>
                    {
                        { CombatDomainKeys.MATERIAL_DAEDRIC, 10 }
                    }
                }
            }, out bool wtRegOk);

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_CUSTOM_ATTACKER_WEP,
                DisplayName = "Voidglass",
                EquivalentTier = WeaponMaterialTypes.Silver,
                CustomProperties = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
                {
                    { "DamageTags", new List<string> { CombatDomainKeys.WEAPON_POLEARM } }
                }
            });

            DaggerfallUnityItem tempCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(tempCuirass, CustomSkillTestConstants.MAT_WEAPONTYPE_VULN);
            player.ItemEquipTable.EquipItem(tempCuirass, alwaysEquip: true);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            try
            {
                DaggerfallUnityItem ironWarhammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Iron);
                DaggerfallUnityItem silverMace = ItemBuilder.CreateWeapon(Weapons.Mace, WeaponMaterialTypes.Silver);
                DaggerfallUnityItem ironLongsword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                DaggerfallUnityItem daedricBow = ItemBuilder.CreateWeapon(Weapons.Long_Bow, WeaponMaterialTypes.Daedric);
                DaggerfallUnityItem customPolearm = ItemBuilder.CreateWeapon(Weapons.Staff, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(customPolearm, CustomSkillTestConstants.MAT_CUSTOM_ATTACKER_WEP);

                int drWarhammer = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest, ironWarhammer);
                int hitWarhammer = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, skeleton, (int)BodyParts.Chest, ironWarhammer);
                int drSilverMace = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest, silverMace);
                int hitSilverMace = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, skeleton, (int)BodyParts.Chest, silverMace);
                int drLongsword = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest, ironLongsword);
                int drDaedricBow = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest, daedricBow);
                int hitDaedricBow = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, skeleton, (int)BodyParts.Chest, daedricBow);
                int drCustomPolearm = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest, customPolearm);
                int drUnarmed = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest, null);
                int hitUnarmed = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, skeleton, (int)BodyParts.Chest, null);
                int drUnarmoredLegs = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Legs, ironWarhammer);

                bool weaponTypeDefenseOk = wtRegOk &&
                    drWarhammer == -6 && hitWarhammer == 15 &&
                    drSilverMace == -5 && hitSilverMace == 5 &&
                    drLongsword == 1 &&
                    drDaedricBow == -1 && hitDaedricBow == -10 &&
                    drCustomPolearm == -9 &&
                    drUnarmed == 0 && hitUnarmed == -8 &&
                    drUnarmoredLegs == 0;
                if (!weaponTypeDefenseOk)
                    Debug.LogWarning($"[11U.1-Diag] WeaponType/Material defense mismatch: reg={wtRegOk}, wh={drWarhammer}/-6|{hitWarhammer}/15, mace={drSilverMace}/-5|{hitSilverMace}/5, sword={drLongsword}/1, bow={drDaedricBow}/-1|{hitDaedricBow}/-10, polearm={drCustomPolearm}/-9, unarmed={drUnarmed}/0|{hitUnarmed}/-8, legs={drUnarmoredLegs}/0.");

                CustomSkillTestHarness.Assert(weaponTypeDefenseOk,
                    $"11U.1: WeaponType/Material defense mismatch (wh={drWarhammer}/{hitWarhammer}, mace={drSilverMace}/{hitSilverMace}, sword={drLongsword}, bow={drDaedricBow}/{hitDaedricBow}, polearm={drCustomPolearm}, unarmed={drUnarmed}/{hitUnarmed}, legs={drUnarmoredLegs})",
                    ref passed, ref total, failures);
            }
            finally
            {
                player.ItemEquipTable.UnequipItem(tempCuirass);
                if (origChest != null) player.ItemEquipTable.EquipItem(origChest, alwaysEquip: true);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            }
        }
    }
}
