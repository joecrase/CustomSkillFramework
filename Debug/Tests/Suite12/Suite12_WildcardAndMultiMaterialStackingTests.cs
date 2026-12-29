using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Player;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 12K: Live verification of the <c>"All"</c> elemental wildcard key, simultaneous
    /// 4-material 7-slot armor stacking (<see cref="DefenseStackMode.HighestOnly"/> +
    /// <see cref="DefenseStackMode.PerPiece"/> + negative piece + shield), and multi-piece
    /// <c>PoisonDurationMultiplier</c> product vs. extreme selection.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12K.1   | "All" wildcard element (+100, -15 &amp; Fire override)    | Blocks all 5 elements or lets specific Fire override
    /// 12K.2   | 4 materials across 7 slots (HighestOnly+PerPiece+Shield)| Chest DR=14, Legs DR=24, Fire DR=23 &amp; live spell match
    /// 12K.3   | PoisonDurationMult PerPiece (0.5x0.5), Highest &amp; Mixed| Products stack to 0.25x / 0.75x; HighestOnly picks 0.5x
    /// </code>
    /// </remarks>
    internal static class Suite12_WildcardAndMultiMaterialStackingTests
    {
        /// <summary>
        /// Executes all Section 12K wildcard and multi-material stacking checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12K] Running 'All' Wildcard, Multi-Material 7-Slot Stacking & PoisonDurationMultiplier tests...");

            Suite12_MaterialCatalog.RegisterEdgeMatrixMaterials();
            CustomMaterialFormulaHooks.ReverifyOverrides();
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);

            bool allWildcardOk = VerifyAllWildcardElementMatrix(player, out string wildcardDetail);
            if (!allWildcardOk)
                Debug.LogWarning($"[12K.1-Diag] {wildcardDetail}");
            CustomSkillTestHarness.Assert(allWildcardOk, $"12K.1: 'All' wildcard element matrix failed ({wildcardDetail})", ref passed, ref total, failures);

            bool multiMatStackOk = VerifyMixedMultiMaterialArmorStacking(player, out string stackDetail);
            if (!multiMatStackOk)
                Debug.LogWarning($"[12K.2-Diag] {stackDetail}");
            CustomSkillTestHarness.Assert(multiMatStackOk, $"12K.2: Mixed-mode multi-material armor stacking failed ({stackDetail})", ref passed, ref total, failures);

            bool poisonStackOk = VerifyPoisonDurationStackingMatrix(player, out string poisonDetail);
            if (!poisonStackOk)
                Debug.LogWarning($"[12K.3-Diag] {poisonDetail}");
            CustomSkillTestHarness.Assert(poisonStackOk, $"12K.3: Multi-piece PoisonDurationMultiplier stacking failed ({poisonDetail})", ref passed, ref total, failures);
        }

        private static bool VerifyAllWildcardElementMatrix(PlayerEntity player, out string detail)
        {
            detail = "OK";
            GameObject enemyGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S12_M1_WildcardEnemy", MobileTypes.Knight, 3000, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour enemyBeh, out EnemyEntity enemy);
            try
            {
                LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(enemy, includeElements: true);
                if (enemy.Career != null)
                {
                    enemy.Career.Paralysis = DFCareer.Tolerance.Normal;
                    enemy.Career.Disease = DFCareer.Tolerance.Normal;
                }

                ElementTypes[] elements = { ElementTypes.Fire, ElementTypes.Cold, ElementTypes.Shock, ElementTypes.Poison, ElementTypes.Magic };
                const int saveTrials = 40;
                if (!VerifyAllPositiveWildcardBlocks(player.EntityBehaviour, enemyBeh, enemy, elements, saveTrials, out detail))
                    return false;

                Suite13_SpellDefenseOrderTests.ScaleExpectedSpellLossRange(42, 58, out int vulnMin, out int vulnMax);
                DaggerfallUnityItem allNegCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite12_MaterialCatalog.MAT_M1_ALL_NEG);
                enemy.ItemEquipTable.Clear();
                enemy.ItemEquipTable.EquipItem(allNegCuirass, alwaysEquip: true, playEquipSounds: false);
                for (int i = 0; i != elements.Length; i++)
                {
                    int loss = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, elements[i], 40);
                    if (loss < vulnMin || loss > vulnMax)
                    {
                        detail = $"All-Negative 'All'=-15 DR failed to amplify {elements[i]} (loss={loss}/{vulnMin}..{vulnMax})";
                        return false;
                    }
                }

                DaggerfallUnityItem mixedCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite12_MaterialCatalog.MAT_M1_ALL_MIXED);
                enemy.ItemEquipTable.Clear();
                enemy.ItemEquipTable.EquipItem(mixedCuirass, alwaysEquip: true, playEquipSounds: false);
                int fireLoss = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Fire, 40);
                int coldBlocks = CountBlockedTouchCasts(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Cold, 40, saveTrials);
                int shockBlocks = CountBlockedTouchCasts(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Shock, 40, saveTrials);
                int poisonBlocks = CountBlockedTouchCasts(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Poison, 40, saveTrials);
                int magicBlocks = CountBlockedTouchCasts(player.EntityBehaviour, enemyBeh, enemy, ElementTypes.Magic, 40, saveTrials);
                if (fireLoss < vulnMin || fireLoss > vulnMax || coldBlocks < 30 || shockBlocks < 30 || poisonBlocks < 30 || magicBlocks < 30)
                {
                    detail = $"Mixed 'All'+100 with 'Fire'-200/-15 failed (FireLoss={fireLoss}/{vulnMin}..{vulnMax}, Blocks=[C:{coldBlocks}, S:{shockBlocks}, P:{poisonBlocks}, M:{magicBlocks}]/{saveTrials})";
                    return false;
                }
                return true;

            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(enemyGo);
            }
        }

        private static bool VerifyMixedMultiMaterialArmorStacking(PlayerEntity player, out string detail)
        {
            detail = "OK";
            GameObject attackerGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S12_M2_Attacker", MobileTypes.Knight, 1000, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour attackerBeh, out EnemyEntity attacker);
            try
            {
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                player.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, Suite12_MaterialCatalog.MAT_M2_MAT_A_HIGH), alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Helm, Suite12_MaterialCatalog.MAT_M2_MAT_A_HIGH), alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Greaves, Suite12_MaterialCatalog.MAT_M2_MAT_B_CAP), alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Boots, Suite12_MaterialCatalog.MAT_M2_MAT_B_CAP), alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Gauntlets, Suite12_MaterialCatalog.MAT_M2_MAT_B_CAP), alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Left_Pauldron, Suite12_MaterialCatalog.MAT_M2_MAT_C_CURSED), alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Tower_Shield, Suite12_MaterialCatalog.MAT_M2_MAT_D_SHIELD), alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                int physChestDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, attacker, (int)BodyParts.Chest);
                int physLegsDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, attacker, (int)BodyParts.Legs);
                int fireElemDr = CustomMaterialDefenseResolver.ComputeElementalDamageReduction(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);
                RaceTemplate savedBirthRace = player.BirthRaceTemplate;
                int savedPlayerWil = player.Stats.GetPermanentStatValue(DFCareer.Stats.Willpower);
                int savedAttackerWil = attacker.Stats.GetPermanentStatValue(DFCareer.Stats.Willpower);
                DFCareer.Tolerance savedFireTol = player.Career != null ? player.Career.Fire : DFCareer.Tolerance.Normal;
                if (MightyMagickCompat.IsSavingThrowActive)
                {
                    player.BirthRaceTemplate = CharacterDocument.GetRaceTemplate(Races.Redguard);
                    player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 50);
                    attacker.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 50);
                    if (player.Career != null)
                        player.Career.Fire = DFCareer.Tolerance.Normal;
                }
                else if (player.Career != null)
                {
                    player.Career.Fire = DFCareer.Tolerance.CriticalWeakness;
                }
                int liveFireLoss;
                try
                {
                    liveFireLoss = LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(attackerBeh, player.EntityBehaviour, player, ElementTypes.Fire, 60);
                }
                finally
                {
                    player.BirthRaceTemplate = savedBirthRace;
                    player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, (short)savedPlayerWil);
                    attacker.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, (short)savedAttackerWil);
                    if (player.Career != null)
                        player.Career.Fire = savedFireTol;
                }
                Suite13_SpellDefenseOrderTests.ScaleExpectedSpellLossRange(28, 42, out int fireMin, out int fireMax);
                int expectedChestDr = SvaCompatBridge.IsImprovedShieldsActive ? 24 : 14;
                if (physChestDr != expectedChestDr || physLegsDr != 24 || fireElemDr != 23 || liveFireLoss < fireMin || liveFireLoss > fireMax)
                {
                    detail = $"Multi-material mixed stack mismatch (physChestDr={physChestDr}/{expectedChestDr}, physLegsDr={physLegsDr}/24, fireElemDr={fireElemDr}/23, liveFireLoss={liveFireLoss}/{fireMin}..{fireMax}, pWil={player.Stats.LiveWillpower}, aWil={attacker.Stats.LiveWillpower}, mmMult={MightyMagickCompat.SavingThrowMultiplier})";
                    return false;
                }
                return true;
            }
            finally
            {
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                UnityEngine.Object.DestroyImmediate(attackerGo);
            }
        }
        private static bool VerifyPoisonDurationStackingMatrix(PlayerEntity player, out string detail)
        {
            detail = "OK";
            try
            {
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                DaggerfallUnityItem p1 = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, Suite12_MaterialCatalog.MAT_M3_POIS_HALF_PERPIECE);
                DaggerfallUnityItem p2 = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Helm, Suite12_MaterialCatalog.MAT_M3_POIS_HALF_PERPIECE);
                player.ItemEquipTable.EquipItem(p1, alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(p2, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                float multPerPiece = CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(player);
                // Sample across 40 rolls so a 5% natural critical save (returning 0) does not mask the 0.25x duration scale
                int maxSavePctPerPiece = 0;
                for (int r = 0; r != 40; r++)
                {
                    int pct = FormulaHelper.SavingThrow(DFCareer.Elements.DiseaseOrPoison, DFCareer.EffectFlags.Poison, player, -200);
                    if (pct > maxSavePctPerPiece)
                        maxSavePctPerPiece = pct;
                }
                if (!Mathf.Approximately(multPerPiece, 0.25f) || maxSavePctPerPiece < 20 || maxSavePctPerPiece > 25)
                {
                    detail = $"PerPiece 0.5x0.5 poison duration failed (mult={multPerPiece}/0.25, maxSavePct={maxSavePctPerPiece}/20..25)";
                    return false;
                }
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                player.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, Suite12_MaterialCatalog.MAT_M3_POIS_HALF_HIGHEST), alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Helm, Suite12_MaterialCatalog.MAT_M3_POIS_HALF_HIGHEST), alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                float multHighest = CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(player);
                if (!Mathf.Approximately(multHighest, 0.50f))
                {
                    detail = $"HighestOnly 0.5+0.5 poison duration failed (mult={multHighest}/0.50)";
                    return false;
                }
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                DaggerfallUnityItem cursePois = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Greaves, Suite12_MaterialCatalog.MAT_M3_POIS_CURSE_PERPIECE);
                player.ItemEquipTable.EquipItem(p1, alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(cursePois, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                float multMixed = CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(player);
                if (!Mathf.Approximately(multMixed, 0.75f))
                {
                    detail = $"Mixed 0.5x1.5 poison duration failed (mult={multMixed}/0.75)";
                    return false;
                }
                return true;
            }
            finally
            {
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            }
        }
        private static bool VerifyAllPositiveWildcardBlocks(
            DaggerfallEntityBehaviour casterBeh,
            DaggerfallEntityBehaviour enemyBeh,
            EnemyEntity enemy,
            ElementTypes[] elements,
            int saveTrials,
            out string detail)
        {
            detail = "OK";
            DaggerfallUnityItem allPosCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite12_MaterialCatalog.MAT_M1_ALL_POS);
            enemy.ItemEquipTable.Clear();
            enemy.ItemEquipTable.EquipItem(allPosCuirass, alwaysEquip: true, playEquipSounds: false);

            for (int i = 0; i != elements.Length; i++)
            {
                int blockedCount = CountBlockedTouchCasts(casterBeh, enemyBeh, enemy, elements[i], 40, saveTrials);
                if (blockedCount < 30)
                {
                    detail = $"All-Positive 'All'=100 failed to block {elements[i]} ({blockedCount}/{saveTrials} blocks, expected >=30)";
                    return false;
                }
            }

            int paraSaves = 0;
            int disSaves = 0;
            for (int t = 0; t != saveTrials; t++)
            {
                if (FormulaHelper.SavingThrow(DFCareer.Elements.Magic, DFCareer.EffectFlags.Paralysis, enemy, 0) == 0)
                    paraSaves++;
                if (FormulaHelper.SavingThrow(DFCareer.Elements.DiseaseOrPoison, DFCareer.EffectFlags.Disease, enemy, 0) == 0)
                    disSaves++;
            }
            if (paraSaves < 30 || disSaves < 30)
            {
                detail = $"All-Positive 'All'=100 failed Paralysis/Disease save (para={paraSaves}/{saveTrials}, dis={disSaves}/{saveTrials})";
                return false;
            }
            return true;
        }

        /// <summary>
        /// Counts how many out of <paramref name="trials"/> touch damage casts deal 0 damage
        /// under DFU's 95% saving-throw ceiling clamp.
        /// </summary>
        private static int CountBlockedTouchCasts(

            DaggerfallEntityBehaviour casterBeh,
            DaggerfallEntityBehaviour targetBeh,
            EnemyEntity target,
            ElementTypes element,
            int magnitude,
            int trials)
        {
            int blocked = 0;
            for (int t = 0; t != trials; t++)
            {
                if (LiveCombatAssertionHelpers.CastTouchDamageAndMeasure(casterBeh, targetBeh, target, element, magnitude) == 0)
                    blocked++;
            }
            return blocked;
        }
    }
}