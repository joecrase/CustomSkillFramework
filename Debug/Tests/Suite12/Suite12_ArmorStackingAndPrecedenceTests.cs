using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 12J: Live multi-piece armor stacking, mixed positive/negative piece math,
    /// dual-wield off-hand isolation, and specific weapon-type vs. category precedence checks.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12J.1   | 6-piece suit + Tower Shield &amp; mixed +/- armor pieces    | PerPiece uncapped/capped, HighestOnly &amp; mixed DR match
    /// 12J.2   | Off-hand weapon in LeftHand &amp; Warhammer vs Blunt DR   | Off-hand gives 0 DR; Warhammer (-15) overrides Blunt (+20)
    /// </code>
    /// </remarks>
    internal static class Suite12_ArmorStackingAndPrecedenceTests
    {
        /// <summary>
        /// Executes all Section 12J armor stacking, dual-wield isolation, and weapon precedence checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12J] Running 6-Piece Stacking, Mixed +/- Gear, Dual-Wield & Granular Weapon Precedence tests...");

            Suite12_MaterialCatalog.RegisterEdgeCaseMaterials();
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);

            VerifySixPieceSuitAndMixedStacking(player, ref passed, ref total, failures);
            VerifyDualWieldAndGranularWeaponPrecedence(player, ref passed, ref total, failures);
        }

        private static void VerifySixPieceSuitAndMixedStacking(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            Armor[] fullSuitTemplates = { Armor.Helm, Armor.Cuirass, Armor.Left_Pauldron, Armor.Right_Pauldron, Armor.Greaves, Armor.Boots };
            for (int i = 0; i != fullSuitTemplates.Length; i++)
            {
                DaggerfallUnityItem piece = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, fullSuitTemplates[i], Suite12_MaterialCatalog.MAT_EDGE_STACK_ARMOR);
                player.ItemEquipTable.EquipItem(piece, alwaysEquip: true, playEquipSounds: false);
            }
            DaggerfallUnityItem stackShield = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Tower_Shield, Suite12_MaterialCatalog.MAT_EDGE_STACK_SHIELD);
            player.ItemEquipTable.EquipItem(stackShield, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            CustomMaterialDefinition stackArmDef = CustomMaterialRegistry.GetById(Suite12_MaterialCatalog.MAT_EDGE_STACK_ARMOR);
            DaggerfallUnityItem probeSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);

            stackArmDef.DefenseStackMode = DefenseStackMode.PerPiece;
            stackArmDef.MaxStackBonus = -1;
            int uncappedPerPiece = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, null, (int)BodyParts.Chest, probeSword);
            stackArmDef.MaxStackBonus = 22;
            int cappedPerPiece = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, null, (int)BodyParts.Chest, probeSword);

            stackArmDef.DefenseStackMode = DefenseStackMode.HighestOnly;
            stackArmDef.MaxStackBonus = -1;
            int highestOnlyChest = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, null, (int)BodyParts.Chest, probeSword);
            int highestOnlyFeet = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, null, (int)BodyParts.Feet, probeSword);

            stackArmDef.DefenseStackMode = DefenseStackMode.VanillaParity;
            int vanillaParityChest = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, null, (int)BodyParts.Chest, probeSword);
            int vanillaParityFeet = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, null, (int)BodyParts.Feet, probeSword);

            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            DaggerfallUnityItem posCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, Suite12_MaterialCatalog.MAT_EDGE_POS_PIECE);
            DaggerfallUnityItem negHelm = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Helm, Suite12_MaterialCatalog.MAT_EDGE_CURSED_ARMOR);
            DaggerfallUnityItem negBoots = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Boots, Suite12_MaterialCatalog.MAT_EDGE_CURSED_ARMOR);
            player.ItemEquipTable.EquipItem(posCuirass, alwaysEquip: true, playEquipSounds: false);
            player.ItemEquipTable.EquipItem(negHelm, alwaysEquip: true, playEquipSounds: false);
            player.ItemEquipTable.EquipItem(negBoots, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            CustomMaterialDefinition posDef = CustomMaterialRegistry.GetById(Suite12_MaterialCatalog.MAT_EDGE_POS_PIECE);
            posDef.DefenseStackMode = DefenseStackMode.PerPiece;
            int mixedPerPieceDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, null, (int)BodyParts.Chest, probeSword);
            int stackedFireSave = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);

            bool stackingOk =
                uncappedPerPiece == 34 && cappedPerPiece == 26 &&
                highestOnlyChest == 9 && highestOnlyFeet == 9 &&
                vanillaParityChest == 9 && vanillaParityFeet == 9 &&
                mixedPerPieceDr == -4 && stackedFireSave == 10;

            if (!stackingOk)
                Debug.LogWarning($"[12J.1-Diag] uncap={uncappedPerPiece}/34, cap={cappedPerPiece}/26, hi={highestOnlyChest}/{highestOnlyFeet}, vp={vanillaParityChest}/{vanillaParityFeet}, mixDr={mixedPerPieceDr}/-4, fireSave={stackedFireSave}/10");

            CustomSkillTestHarness.Assert(
                stackingOk,
                $"12J.1: 6-piece + shield & mixed +/- stacking failed (uncap={uncappedPerPiece}/34, cap={cappedPerPiece}/26, mixDr={mixedPerPieceDr}/-4, fireSave={stackedFireSave}/10)",
                ref passed, ref total, failures);
        }

        private static void VerifyDualWieldAndGranularWeaponPrecedence(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            DaggerfallUnityItem probeSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem rightCustomSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite12_MaterialCatalog.MAT_EDGE_POS_PIECE);
            DaggerfallUnityItem leftCustomDagger = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Dagger, Suite12_MaterialCatalog.MAT_EDGE_CURSED_WEP);
            player.ItemEquipTable.EquipItem(rightCustomSword, alwaysEquip: true, playEquipSounds: false);
            player.ItemEquipTable.EquipItem(leftCustomDagger, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            int drWithLeftWeapon = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, null, (int)BodyParts.Chest, probeSword);
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);

            DaggerfallUnityItem precCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, Suite12_MaterialCatalog.MAT_EDGE_GRANULAR_PREC);
            player.ItemEquipTable.EquipItem(precCuirass, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            DaggerfallUnityItem warhammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem mace = ItemBuilder.CreateWeapon(Weapons.Mace, WeaponMaterialTypes.Iron);
            int drVsWarhammer = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, null, (int)BodyParts.Chest, warhammer);
            int drVsMace = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, null, (int)BodyParts.Chest, mace);
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);

            bool dualWieldAndPrecOk = drWithLeftWeapon == 0 && drVsWarhammer == -15 && drVsMace == 20;
            if (!dualWieldAndPrecOk)
                Debug.LogWarning($"[12J.2-Diag] leftWepDr={drWithLeftWeapon}/0, whDr={drVsWarhammer}/-15, maceDr={drVsMace}/20");

            CustomSkillTestHarness.Assert(
                dualWieldAndPrecOk,
                $"12J.2: Dual-wield left-hand isolation or Warhammer-vs-Blunt precedence failed (leftWepDr={drWithLeftWeapon}/0, whDr={drVsWarhammer}/-15, maceDr={drVsMace}/20)",
                ref passed, ref total, failures);
        }
    }
}
