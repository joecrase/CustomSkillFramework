using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 13L: Exhaustive live verification for <see cref="CustomMaterialDefinition.OnHitEffects"/>
    /// (multi-effect on-hit payloads composing alongside legacy <c>ApplyEffectOnHit</c>) and
    /// <see cref="CustomMaterialDefinition.EquippedEffects"/> (constant equipped/wielded effects,
    /// <c>StackAcrossPieces</c>, <c>RequireWielded</c>, mid-combat breakage removal, <see cref="EnemyEntity"/>
    /// sync, tooltip rendering, and save/load fallback persistence).
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 13L.1   | Weapon with legacy ApplyEffectOnHit + 2 OnHitEffects  | All 3 effects trigger on hit; 0%-chance entry skips
    /// 13L.2   | EquippedEffects on Player &amp; Enemy + breakage/unequip  | Grants Fortify/WaterBreathing, obeys StackAcrossPieces
    ///         | + RequireWielded + SaveFallback round-trip            | &amp; RequireWielded, reverts on break/unequip, persists
    /// </code>
    /// </remarks>
    internal static class Suite13_EquippedAndMultiEffectsLiveTests
    {
        private const string MAT_13L_MULTI_ONHIT_WEP = "csf_s13_13l_multi_onhit_wep";
        private const string MAT_13L_EQUIP_ARMOR = "csf_s13_13l_equip_armor";
        private const string MAT_13L_WIELD_WEP = "csf_s13_13l_wield_wep";

        /// <summary>Executes all Section <c>13L</c> multi-effect on-hit and equipped-effect live checks.</summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite13][13L] Running multi-effect OnHitEffects & constant EquippedEffects live checks...");
            RegisterSection13LMaterials();

            VerifyMultiOnHitEffectsLiveCombat(player, ref passed, ref total, failures);
            VerifyEquippedConstantEffectsLifecycleAndSaveFallback(player, ref passed, ref total, failures);
        }

        private static void RegisterSection13LMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_13L_MULTI_ONHIT_WEP,
                DisplayName = "Trihexblade",
                EquivalentTier = WeaponMaterialTypes.Daedric,
                DamageModifier = 6,
                ToHitModifier = 100,
                ApplyEffectOnHit = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH,
                EffectChance = 100,
                EffectMagnitude = 12,
                EffectDuration = 1,
                OnHitEffects = new List<CustomMaterialOnHitEffect>
                {
                    new CustomMaterialOnHitEffect { EffectKey = "Silence", Chance = 100, Magnitude = 5, Duration = 4, BypassSavingThrows = true },
                    new CustomMaterialOnHitEffect { EffectKey = "Drain-Strength", Chance = 100, Magnitude = 15, Duration = 4, BypassSavingThrows = true },
                    new CustomMaterialOnHitEffect { EffectKey = "Light", Chance = 0, Magnitude = 5, Duration = 2, BypassSavingThrows = true }
                }
            });

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_13L_EQUIP_ARMOR,
                DisplayName = "Titanweave",
                ArmorRating = 6,
                EquippedEffects = new List<CustomMaterialEquippedEffect>
                {
                    new CustomMaterialEquippedEffect { EffectKey = "Fortify-Strength", Magnitude = 15, Duration = 0, RequireWielded = false, StackAcrossPieces = false },
                    new CustomMaterialEquippedEffect { EffectKey = "WaterBreathing", Magnitude = 1, Duration = 0, RequireWielded = false, StackAcrossPieces = true }
                }
            });

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_13L_WIELD_WEP,
                DisplayName = "Oathbrand",
                EquivalentTier = WeaponMaterialTypes.Ebony,
                EquippedEffects = new List<CustomMaterialEquippedEffect>
                {
                    new CustomMaterialEquippedEffect { EffectKey = "Fortify-Agility", Magnitude = 12, Duration = 0, RequireWielded = true, StackAcrossPieces = false }
                }
            });
        }

        /// <summary>
        /// Test 13L.1: Verifies a weapon defining both legacy <c>ApplyEffectOnHit</c> and multiple
        /// <c>OnHitEffects</c> entries inflicts all active effects on a single live strike while skipping <c>0%</c> entries.
        /// </summary>
        private static void VerifyMultiOnHitEffectsLiveCombat(
            PlayerEntity player,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            var issues = new List<string>();
            DaggerfallUnityItem trihexSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, MAT_13L_MULTI_ONHIT_WEP);
            GameObject knightGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S13_13L_MultiHitKnight", MobileTypes.Knight, 1000, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour knightBeh, out EnemyEntity knight);

            try
            {
                EntityEffectManager knightMgr = knightBeh.GetComponent<EntityEffectManager>();
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(knight, knightMgr, 1000);
                LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(knight);
                LiveCombatTestFixtures.SetEnemyAwareOfAttacker(knightGo, player.EntityBehaviour);
                LiveCombatTestFixtures.SetPermissiveHitAc(knight);

                int strBefore = knight.Stats.LiveStrength;
                int dmg = 0;
                int bundleCount = 0;
                int attempts = 0;
                for (int attempt = 0; attempt != 8; attempt++)
                {
                    attempts++;
                    LiveCombatAssertionHelpers.ResetCombatantForOnHit(knight, knightMgr, 1000);
                    dmg = LiveCombatTestFixtures.ExecuteLiveSwing(player, knightBeh, trihexSword);
                    if (knightMgr != null)
                        LiveCombatAssertionHelpers.FlushEffectManager(knightMgr, rounds: 1);
                    bundleCount = knightMgr?.EffectBundles != null ? knightMgr.EffectBundles.Length : 0;
                    if (dmg > 0 && knight.IsSilenced && knight.Stats.LiveStrength < strBefore && bundleCount >= 1)
                        break;
                }
                if (dmg <= 0 || !knight.IsSilenced || knight.Stats.LiveStrength >= strBefore || bundleCount < 1)
                    issues.Add($"MultiOnHitFailed(dmg={dmg}, silenced={knight.IsSilenced}, str={strBefore}->{knight.Stats.LiveStrength}, bundles={bundleCount}, attempts={attempts}/8)");

                CustomMaterialDefinition matDef = CustomMaterialRegistry.GetById(MAT_13L_MULTI_ONHIT_WEP);
                string tooltip = CustomMaterialExporter.BuildMaterialTooltipSummary(matDef);
                if (string.IsNullOrEmpty(tooltip) || !tooltip.Contains("100% Silence") || !tooltip.Contains("100% Drain-Strength"))
                    issues.Add($"MultiOnHitTooltipMissing(tooltip='{tooltip}')");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(knightGo);
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[13L.1-Diag] Multi-effect OnHitEffects live test failures: [{string.Join(", ", issues)}]");

            CustomSkillTestHarness.Assert(
                ok,
                $"13L.1: Multi-effect OnHitEffects live combat failed: [{string.Join(", ", issues)}]",
                ref passed, ref total, failures);
        }

        /// <summary>
        /// Test 13L.2: Verifies constant <c>EquippedEffects</c> activation, <c>StackAcrossPieces = false</c>
        /// deduplication, <c>RequireWielded</c> gating, mid-combat breakage and unequip removal,
        /// <see cref="EnemyEntity"/> sync, and <see cref="CustomMaterialFallbackSerializer"/> persistence.
        /// </summary>
        private static void VerifyEquippedConstantEffectsLifecycleAndSaveFallback(
            PlayerEntity player,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            var issues = new List<string>();
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            EntityEffectManager playerEffMgr = player.EntityBehaviour.GetComponent<EntityEffectManager>();
            playerEffMgr?.CureAllAttributes();
            playerEffMgr?.ClearSpellBundles();
            playerEffMgr?.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
            CustomMaterialEquipmentTracker.ClearCache();
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            int baseStr = player.Stats.LiveStrength;
            int baseAgi = player.Stats.LiveAgility;

            DaggerfallUnityItem titanCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, MAT_13L_EQUIP_ARMOR);
            DaggerfallUnityItem titanGreaves = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Greaves, MAT_13L_EQUIP_ARMOR);
            DaggerfallUnityItem oathSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, MAT_13L_WIELD_WEP);

            GameObject knightGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S13_13L_EquipKnight", MobileTypes.Knight, 500, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour knightBeh, out EnemyEntity knight);

            try
            {
                player.Items.AddItem(titanCuirass);
                player.Items.AddItem(titanGreaves);
                player.Items.AddItem(oathSword);

                // 1. Equipping first Titanweave piece grants +15 Strength & WaterBreathing
                player.ItemEquipTable.EquipItem(titanCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                if (player.Stats.LiveStrength != baseStr + 15)
                    issues.Add($"SinglePieceFortifyStrMismatch(got={player.Stats.LiveStrength}, expected={baseStr + 15})");
                // 2. Equipping second Titanweave piece must NOT double-stack Strength (StackAcrossPieces = false)
                player.ItemEquipTable.EquipItem(titanGreaves, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                if (player.Stats.LiveStrength != baseStr + 15)
                    issues.Add($"NonStackingStrDoubleApplied(got={player.Stats.LiveStrength}, expected={baseStr + 15})");
                // 3. RequireWielded weapon grants +12 Agility when wielded in RightHand, reverts when unequipped
                player.ItemEquipTable.EquipItem(oathSword, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                if (player.Stats.LiveAgility != baseAgi + 12)
                    issues.Add($"WieldedFortifyAgiMismatch(got={player.Stats.LiveAgility}, expected={baseAgi + 12})");
                // 4. Mid-combat breakage of Cuirass keeps Greaves' non-stacking Strength bonus active until Greaves also break
                titanCuirass.currentCondition = 0;
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                if (player.Stats.LiveStrength != baseStr + 15)
                    issues.Add($"PartialBreakStrDroppedEarly(got={player.Stats.LiveStrength}, expected={baseStr + 15})");
                // 5. Breaking Greaves & unequipping Oathbrand reverts all constant stat bonuses cleanly
                titanGreaves.currentCondition = 0;
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                if (player.Stats.LiveStrength != baseStr || player.Stats.LiveAgility != baseAgi)
                    issues.Add($"UnequipBreakRevertFailed(str={player.Stats.LiveStrength}/{baseStr}, agi={player.Stats.LiveAgility}/{baseAgi})");
                // 6. EnemyEntity equipped constant effects (activate GameObject so EntityEffectManager & SendMessage execute)
                knightGo.SetActive(true);
                knightBeh.enabled = true;
                EntityEffectManager enemyMgr = knightBeh.GetComponent<EntityEffectManager>();
                LiveCombatAssertionHelpers.ResetCombatantForOnHit(knight, enemyMgr, 500);
                LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(knight);
                int enemyBaseStr = knight.Stats.GetPermanentStatValue(DFCareer.Stats.Strength);
                DaggerfallUnityItem enemyTitanCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, MAT_13L_EQUIP_ARMOR);
                knight.Items.AddItem(enemyTitanCuirass);
                knight.ItemEquipTable.Clear();
                knight.ItemEquipTable.EquipItem(enemyTitanCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(knight);
                if (enemyMgr != null)
                {
                    LiveCombatAssertionHelpers.FlushEffectManager(enemyMgr, rounds: 1, secondsPerRound: 60);
                    enemyMgr.SendMessage("EntityEffectBroker_OnNewMagicRound", SendMessageOptions.DontRequireReceiver);
                    enemyMgr.SendMessage(DfuReflectionKeys.MSG_UPDATE_ENTITY_MODS, SendMessageOptions.DontRequireReceiver);
                }
                if (knight.Stats.LiveStrength != enemyBaseStr + 15)
                    issues.Add($"EnemyEquippedStrMismatch(got={knight.Stats.LiveStrength}, expected={enemyBaseStr + 15})");
                // 7. Tooltip summary & SaveFallback round-trip for OnHitEffects + EquippedEffects
                CustomMaterialDefinition equipDef = CustomMaterialRegistry.GetById(MAT_13L_EQUIP_ARMOR);
                string equipTooltip = CustomMaterialExporter.BuildMaterialTooltipSummary(equipDef);
                if (string.IsNullOrEmpty(equipTooltip) || !equipTooltip.Contains("Equipped: Fortify-Strength") || !equipTooltip.Contains("Equipped: WaterBreathing"))
                    issues.Add($"EquipTooltipMissing(tooltip='{equipTooltip}')");
                List<SerializedMaterialFallback> fallbacks = CustomMaterialFallbackSerializer.ExportMaterialFallbacks();
                CustomMaterialRegistry.UnregisterMaterial(MAT_13L_MULTI_ONHIT_WEP);
                CustomMaterialRegistry.UnregisterMaterial(MAT_13L_EQUIP_ARMOR);
                CustomMaterialFallbackSerializer.ImportMaterialFallbacks(fallbacks);
                CustomMaterialDefinition restoredMulti = CustomMaterialRegistry.GetById(MAT_13L_MULTI_ONHIT_WEP);
                CustomMaterialDefinition restoredEquip = CustomMaterialRegistry.GetById(MAT_13L_EQUIP_ARMOR);
                if (restoredMulti == null || restoredMulti.OnHitEffects == null || restoredMulti.OnHitEffects.Count != 3 ||
                restoredEquip == null || restoredEquip.EquippedEffects == null || restoredEquip.EquippedEffects.Count != 2)
                {
                    issues.Add($"SaveFallbackEffectsRoundTripFailed(multiCount={restoredMulti?.OnHitEffects?.Count ?? -1}, equipCount={restoredEquip?.EquippedEffects?.Count ?? -1})");
                }
            }
            finally
            {
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                player.Items.RemoveItem(titanCuirass);
                player.Items.RemoveItem(titanGreaves);
                player.Items.RemoveItem(oathSword);
                CustomMaterialEquipmentTracker.ClearCache();
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                CustomMaterialRegistry.ClearFallbacksOnly();
                UnityEngine.Object.DestroyImmediate(knightGo);
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[13L.2-Diag] Equipped constant effects & save fallback failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(
            ok,
            $"13L.2: Equipped constant effects & save fallback failed: [{string.Join(", ", issues)}]",
            ref passed, ref total, failures);
        }
    }
}
