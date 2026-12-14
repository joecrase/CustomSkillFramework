using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    internal static class Suite12_EdgeCasesAndStackingTests
    {
        private const string MAT_EDGE_CURSED_WEP = "csf_s12_edge_cursed_wep";
        private const string MAT_EDGE_CURSED_ARMOR = "csf_s12_edge_cursed_armor";
        private const string MAT_EDGE_STACK_ARMOR = "csf_s12_edge_stack_armor";
        private const string MAT_EDGE_STACK_SHIELD = "csf_s12_edge_stack_shield";
        private const string MAT_EDGE_POS_PIECE = "csf_s12_edge_pos_piece";
        private const string MAT_EDGE_GRANULAR_PREC = "csf_s12_edge_granular_prec";
        private const string MAT_EDGE_POISON_NOBYPASS = "csf_s12_edge_poison_nobypass";
        private const string MAT_EDGE_POISON_BYPASS = "csf_s12_edge_poison_bypass";
        private const string MAT_EDGE_POISON_WARD_ARMOR = "csf_s12_edge_poison_ward_armor";
        private const string MAT_EDGE_EXTREME_WARD = "csf_s12_edge_extreme_ward";
        private const string MAT_EDGE_EXTREME_WEAK = "csf_s12_edge_extreme_weak";

        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12K] Running exhaustive Negative Modifiers, 6-Piece Stacking, Mixed +/- Gear, Dual-Wield, Poison Immunity, Granular Precedence, Extreme Clamping & Save/Load Live tests...");

            RegisterEdgeCaseMaterials();
            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);

            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.ShortBlade, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.Archery, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);
            player.MaxHealth = Math.Max(player.MaxHealth, 2000);
            player.CurrentHealth = 2000;

            // -------------------------------------------------------------
            // 12K.1: Cursed / Negative Weapon & Armor Modifiers (-DamageModifier, -ToHitModifier, -ArmorRating, -FlatDR, -Target Modifiers)
            // -------------------------------------------------------------
            DaggerfallUnityItem cursedSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(cursedSword, MAT_EDGE_CURSED_WEP);
            DaggerfallUnityItem vanillaSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);

            GameObject knightGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_EdgeKnight", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 2000, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour knightBeh, out EnemyEntity knight);

            try
            {
                knight.ItemEquipTable.Clear();
                for (int i = 0; i != knight.ArmorValues.Length; i++)
                    knight.ArmorValues[i] = 10;

                // Cursed Sword (-35 ToHitModifier -25 ToHitVsTarget Humanoid = -60 ToHit) lands far fewer hits than Vanilla Sword
                int vanillaHits = 0;
                int cursedHits = 0;
                for (int s = 0; s != 60; s++)
                {
                    if (FormulaHelper.CalculateAttackDamage(player, knight, false, 100, vanillaSword) != 0)
                        vanillaHits++;
                    if (FormulaHelper.CalculateAttackDamage(player, knight, false, 100, cursedSword) != 0)
                        cursedHits++;
                }

                // Equip Cursed Armor (-6 ArmorRating, -8 FlatDR, -10 DamageReductionVsTarget Humanoid, -35 DefenseToHitVsTarget Humanoid) on Knight
                DaggerfallUnityItem cursedCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(cursedCuirass, MAT_EDGE_CURSED_ARMOR);
                int preCursedAc = knight.ArmorValues[(int)BodyParts.Chest];
                knight.ItemEquipTable.EquipItem(cursedCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(knight);
                bool negativeAcWorsened = knight.ArmorValues[(int)BodyParts.Chest] == preCursedAc + 30; // -(-6 * 5) = +30 worse AC

                Suite12_CombatTestFixtures.SetPermissiveHitAc(knight);
                int strMod = FormulaHelper.DamageModifier(player.Stats.LiveStrength);
                // Vanilla Longsword vs Cursed Armor: FlatDR (-8) + Humanoid DR (-10) = -18 net DR (+18 extra damage!)
                int minExpectedVsCursed = 1 + strMod + vanillaSword.GetWeaponMaterialModifier() + 18;
                int dmgVsCursed = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, knightBeh, vanillaSword);

                bool negativeModifiersOk = cursedHits < vanillaHits &&
                                           negativeAcWorsened &&
                                           dmgVsCursed >= minExpectedVsCursed;
                if (!negativeModifiersOk)
                    Debug.LogWarning($"[12K.1-Diag] vanHits={vanillaHits}/60, cursedHits={cursedHits}/60, ac={preCursedAc}->{knight.ArmorValues[(int)BodyParts.Chest]}, dmgVsCursed={dmgVsCursed} (min={minExpectedVsCursed})");

                CustomSkillTestHarness.Assert(
                    negativeModifiersOk,
                    $"12K.1: Negative modifiers/AC/DR live check failed (vanHits={vanillaHits}/60, cursedHits={cursedHits}/60, ac={preCursedAc}->{knight.ArmorValues[(int)BodyParts.Chest]}, dmgVsCursed={dmgVsCursed} [min={minExpectedVsCursed}])",
                    ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(knightGo);
            }

            // -------------------------------------------------------------
            // 12K.2: Full 6-Piece Suit + Shield Stacking (PerPiece, MaxStackBonus, HighestOnly, VanillaParity) & Mixed +/- Armor Pieces
            // -------------------------------------------------------------
            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
            Armor[] fullSuitTemplates = { Armor.Helm, Armor.Cuirass, Armor.Left_Pauldron, Armor.Right_Pauldron, Armor.Greaves, Armor.Boots };
            var suitItems = new DaggerfallUnityItem[fullSuitTemplates.Length];
            for (int i = 0; i != fullSuitTemplates.Length; i++)
            {
                suitItems[i] = ItemBuilder.CreateArmor(player.Gender, player.Race, fullSuitTemplates[i], ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(suitItems[i], MAT_EDGE_STACK_ARMOR);
                player.ItemEquipTable.EquipItem(suitItems[i], alwaysEquip: true, playEquipSounds: false);
            }
            DaggerfallUnityItem stackShield = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Tower_Shield, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(stackShield, MAT_EDGE_STACK_SHIELD);
            player.ItemEquipTable.EquipItem(stackShield, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            CustomMaterialDefinition stackArmDef = CustomMaterialRegistry.GetById(MAT_EDGE_STACK_ARMOR);
            DaggerfallUnityItem probeSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);

            // 6 pieces x 5 DR + Shield (4 DR, protects Chest) = 34 uncapped
            stackArmDef.DefenseStackMode = DefenseStackMode.PerPiece;
            stackArmDef.MaxStackBonus = -1;
            int uncappedPerPiece = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, null, (int)BodyParts.Chest, probeSword);

            stackArmDef.MaxStackBonus = 22;
            int cappedPerPiece = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, null, (int)BodyParts.Chest, probeSword);

            // HighestOnly: max armor piece (5) + shield protecting Chest (4) = 9; Feet (not protected by shield) = 5
            stackArmDef.DefenseStackMode = DefenseStackMode.HighestOnly;
            stackArmDef.MaxStackBonus = -1;
            int highestOnlyChest = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, null, (int)BodyParts.Chest, probeSword);
            int highestOnlyFeet = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, null, (int)BodyParts.Feet, probeSword);

            // VanillaParity: Chest piece (5) + shield protecting Chest (4) = 9; Feet piece (5, no shield) = 5
            stackArmDef.DefenseStackMode = DefenseStackMode.VanillaParity;
            int vanillaParityChest = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, null, (int)BodyParts.Chest, probeSword);
            int vanillaParityFeet = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, null, (int)BodyParts.Feet, probeSword);

            // Mixed Positive (+12 Cuirass) + Negative (-8 Cursed Helm, -8 Cursed Boots) + Multi-Piece Saving Throw & PoisonDuration Stacking
            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
            DaggerfallUnityItem posCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(posCuirass, MAT_EDGE_POS_PIECE);
            DaggerfallUnityItem negHelm = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Helm, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(negHelm, MAT_EDGE_CURSED_ARMOR);
            DaggerfallUnityItem negBoots = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Boots, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(negBoots, MAT_EDGE_CURSED_ARMOR);

            player.ItemEquipTable.EquipItem(posCuirass, alwaysEquip: true, playEquipSounds: false);
            player.ItemEquipTable.EquipItem(negHelm, alwaysEquip: true, playEquipSounds: false);
            player.ItemEquipTable.EquipItem(negBoots, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            CustomMaterialDefinition posDef = CustomMaterialRegistry.GetById(MAT_EDGE_POS_PIECE);
            posDef.DefenseStackMode = DefenseStackMode.PerPiece;
            // +12 (Cuirass) - 8 (Helm) - 8 (Boots) = -4 net DR
            int mixedPerPieceDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, null, (int)BodyParts.Chest, probeSword);
            // Multi-piece SavingThrowModifiers: +30 (Cuirass) - 10 (Helm) - 10 (Boots) = +10 net Fire Save
            int stackedFireSave = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);
            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
            // 6 pieces of stack_armor capped at 22 + separate stack_shield (+4) = 26; Tower_Shield covers both Chest and Feet in DFU
            bool stackingOk =
                uncappedPerPiece == 34 &&
                cappedPerPiece == 26 &&
                highestOnlyChest == 9 &&
                highestOnlyFeet == 9 &&
                vanillaParityChest == 9 &&
                vanillaParityFeet == 9 &&
                mixedPerPieceDr == -4 &&
                stackedFireSave == 10;
            if (!stackingOk)
                Debug.LogWarning($"[12K.2-Diag] uncap={uncappedPerPiece}/34, cap={cappedPerPiece}/26, hi={highestOnlyChest}/{highestOnlyFeet}, vp={vanillaParityChest}/{vanillaParityFeet}, mixDr={mixedPerPieceDr}/-4, fireSave={stackedFireSave}/10");
            CustomSkillTestHarness.Assert(
                stackingOk,
                $"12K.2: 6-piece + shield & mixed +/- stacking failed (uncap={uncappedPerPiece}/34, cap={cappedPerPiece}/26, hi={highestOnlyChest}/{highestOnlyFeet}, vp={vanillaParityChest}/{vanillaParityFeet}, mixDr={mixedPerPieceDr}/-4, fireSave={stackedFireSave}/10)",
                ref passed, ref total, failures);
            // -------------------------------------------------------------
            // 12K.3: Dual-Wielding (RightHand + LeftHand Weapons) & Granular Weapon-Type Precedence (Warhammer vs Blunt)
            // -------------------------------------------------------------
            DaggerfallUnityItem rightCustomSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(rightCustomSword, MAT_EDGE_POS_PIECE);
            DaggerfallUnityItem leftCustomDagger = ItemBuilder.CreateWeapon(Weapons.Dagger, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(leftCustomDagger, MAT_EDGE_CURSED_WEP);
            player.ItemEquipTable.EquipItem(rightCustomSword, alwaysEquip: true, playEquipSounds: false);
            player.ItemEquipTable.EquipItem(leftCustomDagger, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            // LeftHand weapon must NOT be treated as a Shield in physical DR calculation
            int drWithLeftWeapon = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, null, (int)BodyParts.Chest, probeSword);
            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
            // Granular WeaponType Precedence: Armor defines Blunt (+20 DR) AND Warhammer (-15 DR)
            // Warhammer must match -15 DR (specific beats broad Blunt +20), while Mace matches +20 DR!
            DaggerfallUnityItem precCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(precCuirass, MAT_EDGE_GRANULAR_PREC);
            player.ItemEquipTable.EquipItem(precCuirass, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            DaggerfallUnityItem warhammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem mace = ItemBuilder.CreateWeapon(Weapons.Mace, WeaponMaterialTypes.Iron);
            int drVsWarhammer = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, null, (int)BodyParts.Chest, warhammer);
            int drVsMace = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, null, (int)BodyParts.Chest, mace);
            Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
            bool dualWieldAndPrecOk = drWithLeftWeapon == 0 && drVsWarhammer == -15 && drVsMace == 20;
            if (!dualWieldAndPrecOk)
                Debug.LogWarning($"[12K.3-Diag] leftWepDr={drWithLeftWeapon}/0, whDr={drVsWarhammer}/-15, maceDr={drVsMace}/20");
            CustomSkillTestHarness.Assert(
                dualWieldAndPrecOk,
                $"12K.3: Dual-wield left-hand isolation or Warhammer-vs-Blunt precedence failed (leftWepDr={drWithLeftWeapon}/0, whDr={drVsWarhammer}/-15, maceDr={drVsMace}/20)",
                ref passed, ref total, failures);
            // -------------------------------------------------------------
            // 12K.4: BypassPoisonResistance = false vs true Against 100% Poison-Resistant Target
            // (DFU InflictPoison bypasses SavingThrow when bypassResistance=true; Career.Poison=Immune is an unconditional early return in DFU)
            // -------------------------------------------------------------
            DaggerfallUnityItem nonBypassDagger = ItemBuilder.CreateWeapon(Weapons.Dagger, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(nonBypassDagger, MAT_EDGE_POISON_NOBYPASS);
            DaggerfallUnityItem bypassDagger = ItemBuilder.CreateWeapon(Weapons.Dagger, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(bypassDagger, MAT_EDGE_POISON_BYPASS);
            GameObject skelGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
                "CSF_S12_PoisonResistTarget", MobileTypes.Knight, EntityTypes.EnemyClass, WeaponMaterialTypes.Iron, 500, new Vector3(0f, 0f, 3f),
                out DaggerfallEntityBehaviour skelBeh, out EnemyEntity skel);
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EDGE_POISON_WARD_ARMOR,
                DisplayName = "AntitoxinPlate",
                ArmorRating = 4,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_POISON, 100 } }
            });
            DaggerfallUnityItem poisonWardCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(poisonWardCuirass, MAT_EDGE_POISON_WARD_ARMOR);

            try
            {
                skel.Level = 5;
                skel.Career.Poison = DFCareer.Tolerance.Normal;
                skel.ItemEquipTable.Clear();
                skel.ItemEquipTable.EquipItem(poisonWardCuirass, alwaysEquip: true, playEquipSounds: false);
                Suite12_CombatTestFixtures.SetPermissiveHitAc(skel);
                EntityEffectManager skelEffMgr = (EntityEffectManager)skelGo.GetComponent(typeof(EntityEffectManager));
                int dmgNoBypass = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, skelBeh, nonBypassDagger);
                int countWithoutBypass = skelEffMgr.PoisonCount;
                int dmgBypass = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, skelBeh, bypassDagger);
                int countWithBypass = skelEffMgr.PoisonCount;
                bool bypassPoisonOk = countWithoutBypass == 0 && countWithBypass == 1;
                if (!bypassPoisonOk)
                    Debug.LogWarning($"[12K.4-Diag] dmgNoBypass={dmgNoBypass}, noBypass={countWithoutBypass}/0, dmgBypass={dmgBypass}, bypass={countWithBypass}/1, poisonTol={skel.Career.Poison}");
                CustomSkillTestHarness.Assert(
                    bypassPoisonOk,
                    $"12K.4: BypassPoisonResistance false vs true failed on 100% Poison-Resistant target (noBypass={countWithoutBypass}/0, bypass={countWithBypass}/1)",
                    ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(skelGo);
            }
            // -------------------------------------------------------------
            // 12K.5: Extreme Value Clamping (+500 Elemental DR never heals; -50 DamageModifier never heals) & Save/Load Live Combat Round-Trip
            // -------------------------------------------------------------
            DaggerfallUnityItem megaWardCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(megaWardCuirass, MAT_EDGE_EXTREME_WARD);
            player.ItemEquipTable.EquipItem(megaWardCuirass, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            EntityEffectManager playerEffMgr = (EntityEffectManager)player.EntityBehaviour.GetComponent(typeof(EntityEffectManager));
            player.CurrentHealth = 1000;
            Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Fire, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 50);
            bool extremeElemDrClampedAtZero = player.CurrentHealth == 1000; // Must take 0 damage, NEVER heal above 1000!
            playerEffMgr?.ClearSpellBundles();
            DaggerfallUnityItem wetNoodleSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(wetNoodleSword, MAT_EDGE_EXTREME_WEAK);
            GameObject ratGo = Suite12_CombatTestFixtures.CreateLiveEnemy(
            "CSF_S12_ExtremeRat", MobileTypes.Rat, EntityTypes.EnemyMonster, WeaponMaterialTypes.Iron, 300, new Vector3(0f, 0f, 3f),
            out DaggerfallEntityBehaviour ratBeh, out EnemyEntity rat);
            try
            {
                Suite12_CombatTestFixtures.SetPermissiveHitAc(rat);
                int dealtWeak = Suite12_CombatTestFixtures.ExecuteLiveSwing(player, ratBeh, wetNoodleSword);
                bool extremeWeakNeverHeals = dealtWeak >= 0 && rat.CurrentHealth <= 300 && rat.CurrentHealth == 300 - dealtWeak;
                // Save/Load Round-Trip Mid-Combat: export CustomSkillSaveData, restore, re-sync, verify live Fire immunity persists
                var saveInterface = new CustomSkillSaveData();
                object saveBlob = saveInterface.GetSaveData();
                saveInterface.RestoreSaveData(saveBlob);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                player.CurrentHealth = 1000;
                Suite12_CombatTestFixtures.CastLiveSpellByTargetType(player.EntityBehaviour, player.EntityBehaviour, TargetTypes.ByTouch, ElementTypes.Fire, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 50);
                bool postLoadWardPreserved = player.CurrentHealth == 1000;
                playerEffMgr?.ClearSpellBundles();
                bool extremeAndSaveOk = extremeElemDrClampedAtZero && extremeWeakNeverHeals && postLoadWardPreserved;
                if (!extremeAndSaveOk)
                    Debug.LogWarning($"[12K.5-Diag] elemClamp={extremeElemDrClampedAtZero}, weakClamp={extremeWeakNeverHeals} (dealtWeak={dealtWeak}), postLoad={postLoadWardPreserved}");
                CustomSkillTestHarness.Assert(
                    extremeAndSaveOk,
                    $"12K.5: Extreme clamping or save/load live round-trip failed (elemClamp={extremeElemDrClampedAtZero}, weakClamp={extremeWeakNeverHeals}, postLoad={postLoadWardPreserved})",
                    ref passed, ref total, failures);
            }
            finally
            {
                Suite12_CombatTestFixtures.UnequipAllPlayerGear(player);
                UnityEngine.Object.DestroyImmediate(ratGo);
            }
        }
        private static void RegisterEdgeCaseMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EDGE_CURSED_WEP,
                DisplayName = "Blightiron",
                DamageModifier = -6,
                ToHitModifier = -35,
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, -25 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EDGE_CURSED_ARMOR,
                DisplayName = "Fragileglass",
                ArmorRating = -6,
                FlatDamageReduction = -8,
                DefenseStackMode = DefenseStackMode.PerPiece,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, -10 } },
                DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, -35 } },
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, -10 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EDGE_STACK_ARMOR,
                DisplayName = "Stackplate",
                ArmorRating = 4,
                FlatDamageReduction = 5,
                DefenseStackMode = DefenseStackMode.PerPiece
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EDGE_STACK_SHIELD,
                DisplayName = "Stackshield",
                ArmorRating = 4,
                FlatDamageReduction = 4,
                DefenseStackMode = DefenseStackMode.PerPiece
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EDGE_POS_PIECE,
                DisplayName = "Wardplate",
                ArmorRating = 8,
                FlatDamageReduction = 12,
                DamageModifier = 6,
                DefenseStackMode = DefenseStackMode.PerPiece,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 30 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EDGE_GRANULAR_PREC,
                DisplayName = "Hammerbane",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                DamageReductionVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.WEAPON_BLUNT, 20 },
                    { CombatDomainKeys.WEAPON_WARHAMMER, -15 }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EDGE_POISON_NOBYPASS,
                DisplayName = "Mildfang",
                DamageModifier = 4,
                ToHitModifier = 100,
                ApplyPoisonOnHit = Poisons.Nux_Vomica,
                PoisonChance = 100,
                BypassPoisonResistance = false
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EDGE_POISON_BYPASS,
                DisplayName = "Soulfang",
                DamageModifier = 4,
                ToHitModifier = 100,
                ApplyPoisonOnHit = Poisons.Nux_Vomica,
                PoisonChance = 100,
                BypassPoisonResistance = true
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EDGE_POISON_WARD_ARMOR,
                DisplayName = "AntitoxinPlate",
                ArmorRating = 4,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_POISON, 100 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EDGE_EXTREME_WARD,
                DisplayName = "Omegaward",
                ArmorRating = 15,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, -100 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 500 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EDGE_EXTREME_WEAK,
                DisplayName = "Foamblade",
                DamageModifier = -50,
                ToHitModifier = 100
            });
        }
    }
}