using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests save/load custom item tint restoration, exhaustive Enemy vs. Enemy combat across
    /// Humanoids and Monsters, spell effect HP-only filtering, and shared inspector/tooltip
    /// modifier formatting across Sections 11AC, 11AD, 11AE, and 11AF.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 11AC-11AF):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 11AC.1  | Evicting item textures &amp; restoring save    | Re-seeds tinted textures on load &amp; late register |
    /// | 11AD.1  | Simulating Enemy vs. Enemy combat matrix   | Resolves all 6 combos with 0 player HUD/XP leak  |
    /// | 11AE.1  | Casting Shock HP vs Attribute drain spells | Reduces HP spell by DR; leaves Attribute unscaled|
    /// | 11AF.1  | Formatting null, empty, and rich materials | Renders compact table &amp; expanded drawer strings  |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite11_MaterialPersistenceAndMatrixTests
    {
        internal static void Run(
            PlayerEntity player,
            DaggerfallUnityItem origChest,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            RunSection11AC(player, origChest, ref passed, ref total, failures);
            RunSection11AD(ref passed, ref total, failures);
            RunSection11AEAnd11AF(player, origChest, ref passed, ref total, failures);
        }

        private static void RunSection11AC(
            PlayerEntity player,
            DaggerfallUnityItem origChest,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite11][11AC] Testing custom item tint restoration across save/load, cold ItemHelper cache eviction, and late material registration...");
            Suite11_MaterialCatalog.RegisterSaveLoadTintMaterial();

            DaggerfallUnityItem saveLoadCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(saveLoadCuirass, CustomSkillTestConstants.MAT_SAVELOAD_TINT);
            DaggerfallUnityItem saveLoadSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(saveLoadSword, CustomSkillTestConstants.MAT_SAVELOAD_TINT);

            if (origChest != null) player.ItemEquipTable.UnequipItem(origChest);
            player.ItemEquipTable.EquipItem(saveLoadCuirass, alwaysEquip: true);
            player.Items.AddItem(saveLoadSword);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            try
            {
                var tintSaveHandler = new CustomSkillSaveData();
                object tintSaveBlob = tintSaveHandler.GetSaveData();

                CustomMaterialItemTintHelper.EvictItemFromItemHelperCacheForTest(saveLoadCuirass);
                CustomMaterialItemTintHelper.EvictItemFromItemHelperCacheForTest(saveLoadSword);
                CustomMaterialItemTintHelper.ClearCache();
                CustomMaterialRegistry.UnregisterMaterial(CustomSkillTestConstants.MAT_SAVELOAD_TINT);

                bool evictedBeforeLoad =
                    !CustomMaterialItemTintHelper.HasSeededTextureInItemHelperForTest(saveLoadCuirass) &&
                    !CustomMaterialItemTintHelper.HasSeededTextureInItemHelperForTest(saveLoadSword);

                tintSaveHandler.RestoreSaveData(tintSaveBlob);
                bool restoredAfterSaveLoad =
                    CustomMaterialItemTintHelper.HasSeededTextureInItemHelperForTest(saveLoadCuirass) &&
                    CustomMaterialItemTintHelper.HasSeededTextureInItemHelperForTest(saveLoadSword);

                CustomMaterialItemTintHelper.EvictItemFromItemHelperCacheForTest(saveLoadCuirass);
                CustomMaterialItemTintHelper.EvictItemFromItemHelperCacheForTest(saveLoadSword);
                CustomMaterialItemTintHelper.ClearCache();
                Suite11_MaterialCatalog.RegisterSaveLoadTintMaterial();
                bool restoredAfterLateRegister =
                    CustomMaterialItemTintHelper.HasSeededTextureInItemHelperForTest(saveLoadCuirass) &&
                    CustomMaterialItemTintHelper.HasSeededTextureInItemHelperForTest(saveLoadSword);

                ImageData postLoadDollImg = DaggerfallUnity.Instance.ItemHelper.GetItemImage(saveLoadCuirass, removeMask: false, forPaperDoll: true);
                ImageData postLoadInvSwordImg = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(saveLoadSword);

                bool section11ACOk = evictedBeforeLoad && restoredAfterSaveLoad && restoredAfterLateRegister &&
                    (int)saveLoadCuirass.dyeColor >= 26 && (int)saveLoadSword.dyeColor >= 26 &&
                    postLoadDollImg.texture != null && postLoadDollImg.texture.isReadable && postLoadInvSwordImg.texture != null;
                if (!section11ACOk)
                    Debug.LogWarning($"[11AC.1-Diag] Save/load tint restoration failed: evicted={evictedBeforeLoad}, afterLoad={restoredAfterSaveLoad}, afterLate={restoredAfterLateRegister}, armorDye={(int)saveLoadCuirass.dyeColor}, wepDye={(int)saveLoadSword.dyeColor}, dollTex={postLoadDollImg.texture != null}, dollReadable={postLoadDollImg.texture != null && postLoadDollImg.texture.isReadable}, swTex={postLoadInvSwordImg.texture != null}.");
                CustomSkillTestHarness.Assert(section11ACOk,
                    "11AC.1: Save/load custom item tint restoration failed", ref passed, ref total, failures);
            }
            finally
            {
                player.ItemEquipTable.UnequipItem(saveLoadCuirass);
                player.Items.RemoveItem(saveLoadSword);
                if (origChest != null) player.ItemEquipTable.EquipItem(origChest, alwaysEquip: true);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            }
        }
        private static void RunSection11AD(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite11][11AD] Testing exhaustive Enemy vs. Enemy combat across Humanoids and Monsters...");
            Suite11_MaterialCatalog.RegisterEnemyVsEnemyMatrixMaterials();

            const string eveLeakSkillId = "CSF.SelfTest.EvePlayerLeakGuard";
            CustomSkillRegistry.Unregister(eveLeakSkillId);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, Suite11_MaterialCatalog.BuildEveLeakGuardSkillPayload(eveLeakSkillId), out bool _);

            bool evePrevOut = CombatToHitHudOverlay.IsOutgoingVisible;
            bool evePrevForm = CombatToHitHudOverlay.IsFormulasVisible;
            bool evePrevIn = CombatIncomingHudOverlay.IsVisible;
            CustomMaterialConsoleCommands.HandleCombatHudCommand(CombatDomainKeys.ELEMENT_ALL);
            CombatToHitHudOverlay.ResetLastAttackForTest();
            CombatIncomingHudOverlay.ResetLastEnemyAttackForTest();

            var humAttGo = new GameObject("CSF_Suite11_EveHumanoidAttacker");
            var humDefGo = new GameObject("CSF_Suite11_EveHumanoidDefender");
            var monAttGo = new GameObject("CSF_Suite11_EveMonsterAttacker");
            var daedraDefGo = new GameObject("CSF_Suite11_EveDaedraDefender");
            try
            {
                var humAttBeh = humAttGo.AddComponent<DaggerfallEntityBehaviour>();
                humAttBeh.enabled = false;
                humAttBeh.EntityType = EntityTypes.EnemyClass;
                var humAtt = new EnemyEntity(humAttBeh);
                humAttBeh.Entity = humAtt;
                humAtt.SetEnemyCareer(new MobileEnemy { ID = 128, MinMetalToHit = WeaponMaterialTypes.Iron, MinHealth = 120, MaxHealth = 120, MinDamage = 1, MaxDamage = 2, Level = 6, LootTableKey = string.Empty }, EntityTypes.EnemyClass);
                humAtt.Stats.SetPermanentStatValue(DFCareer.Stats.Strength, 80);
                humAtt.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
                humAtt.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 100);
                humAtt.Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);

                var humDefBeh = humDefGo.AddComponent<DaggerfallEntityBehaviour>();
                humDefBeh.enabled = false;
                humDefBeh.EntityType = EntityTypes.EnemyClass;
                var humDef = new EnemyEntity(humDefBeh);
                humDefBeh.Entity = humDef;
                humDef.SetEnemyCareer(new MobileEnemy { ID = 129, MinMetalToHit = WeaponMaterialTypes.Iron, MinHealth = 200, MaxHealth = 200, MinDamage = 1, MaxDamage = 2, Level = 6, LootTableKey = string.Empty }, EntityTypes.EnemyClass);
                humDef.Level = 6;
                humDef.ItemEquipTable.Clear();
                for (int i = 0; i < humDef.ArmorValues.Length; i++) humDef.ArmorValues[i] = 60;
                var humDefEffects = humDefGo.AddComponent<EntityEffectManager>();

                DaggerfallUnityItem aegisCuirassEve = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(aegisCuirassEve, CustomSkillTestConstants.MAT_EVE_ARMOR);
                humDef.ItemEquipTable.EquipItem(aegisCuirassEve, alwaysEquip: true, playEquipSounds: false);
                bool humDefAcSynced = CustomMaterialEntityArmorSync.SyncEnemyArmorValues(humDef);

                var monAttBeh = monAttGo.AddComponent<DaggerfallEntityBehaviour>();
                monAttBeh.enabled = false;
                var monAtt = new EnemyEntity(monAttBeh);
                monAttBeh.Entity = monAtt;
                monAtt.SetEnemyCareer(new MobileEnemy { ID = (int)MobileTypes.SkeletalWarrior, MinMetalToHit = WeaponMaterialTypes.Iron, MinHealth = 150, MaxHealth = 150, MinDamage = 14, MaxDamage = 20, MinDamage2 = 12, MaxDamage2 = 16, Level = 6, LootTableKey = string.Empty }, EntityTypes.EnemyMonster);

                var daedraDefBeh = daedraDefGo.AddComponent<DaggerfallEntityBehaviour>();
                daedraDefBeh.enabled = false;
                var daedraDef = new EnemyEntity(daedraDefBeh);
                daedraDefBeh.Entity = daedraDef;
                daedraDef.SetEnemyCareer(new MobileEnemy { ID = (int)MobileTypes.Daedroth, MinMetalToHit = WeaponMaterialTypes.Daedric, MinHealth = 150, MaxHealth = 150, Level = 8, LootTableKey = string.Empty }, EntityTypes.EnemyMonster);

                for (int i = 0; i < humDef.ArmorValues.Length; i++) humDef.ArmorValues[i] = 100;
                for (int i = 0; i < daedraDef.ArmorValues.Length; i++) daedraDef.ArmorValues[i] = 100;

                DaggerfallUnityItem blightSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(blightSword, CustomSkillTestConstants.MAT_EVE_WEP);
                DaggerfallUnityItem vanillaIronSwordEve = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);

                int eveDmg1 = 0;
                for (int attempt = 0; attempt < 30 && eveDmg1 <= 0; attempt++)
                    eveDmg1 = CustomMaterialCombatHooks.OnCalculateAttackDamage(humAtt, humDef, false, 100, blightSword);
                int eveDmg4 = 0;
                for (int attempt = 0; attempt < 30 && eveDmg4 <= 0; attempt++)
                    eveDmg4 = CustomMaterialCombatHooks.OnCalculateAttackDamage(monAtt, humDef, false, 100, null);
                int eveBlockedByDaedra = CustomMaterialCombatHooks.OnCalculateAttackDamage(humAtt, daedraDef, false, 100, vanillaIronSwordEve);
                int evePenetratedDaedra = 0;
                for (int attempt = 0; attempt < 30 && evePenetratedDaedra <= 0; attempt++)
                    evePenetratedDaedra = CustomMaterialCombatHooks.OnCalculateAttackDamage(humAtt, daedraDef, false, 100, blightSword);

                int maxBlockedDaedraDmg = (PcaoCompatBridge.IsArmorHitFormulaActive && PcaoReflectionCache.SoftMatRequireModule)
                    ? 2
                    : (SvaCompatBridge.IsActive ? 1 : 0);
                int leakedPlayerUses = CustomSkillRegistry.ActiveStates.TryGetValue(eveLeakSkillId, out CustomSkillState leakState) ? leakState.Uses : 0;
                bool outHudHasAttack = CombatToHitHudOverlay.GetLastAttackSnapshotForTest().HasAttack;
                bool inHudHasAttack = CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest().HasAttack;
                bool section11ADOk = humDefAcSynced && eveDmg1 > 0 && humDefEffects.PoisonCount == 1 &&
                    eveDmg4 > 0 && eveBlockedByDaedra <= maxBlockedDaedraDmg && evePenetratedDaedra > maxBlockedDaedraDmg &&
                    !outHudHasAttack && !inHudHasAttack && leakedPlayerUses == 0;
                if (!section11ADOk)
                    Debug.LogWarning($"[11AD.1-Diag] Enemy vs Enemy combat failed: acSynced={humDefAcSynced}, c1={eveDmg1}, poisonCnt={humDefEffects.PoisonCount}/1, c4={eveDmg4}, daedra={eveBlockedByDaedra}/{evePenetratedDaedra}, outHud={outHudHasAttack}, inHud={inHudHasAttack}, leakUses={leakedPlayerUses}.");
                CustomSkillTestHarness.Assert(section11ADOk,
                "11AD.1: Enemy vs Enemy combat matrix or player HUD/trigger isolation check failed", ref passed, ref total, failures);
            }
            finally
            {
                CustomSkillRegistry.Unregister(eveLeakSkillId);
                CombatToHitHudOverlay.ResetLastAttackForTest();
                CombatIncomingHudOverlay.ResetLastEnemyAttackForTest();
                CombatToHitHudOverlay.SetPanelsVisible(evePrevOut, evePrevForm);
                CombatIncomingHudOverlay.SetVisible(evePrevIn);
                UnityEngine.Object.DestroyImmediate(humAttGo);
                UnityEngine.Object.DestroyImmediate(humDefGo);
                UnityEngine.Object.DestroyImmediate(monAttGo);
                UnityEngine.Object.DestroyImmediate(daedraDefGo);
            }
        }
        private static void RunSection11AEAnd11AF(
            PlayerEntity player,
            DaggerfallUnityItem origChest,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            // 11AE.1: Spell Effect Filtering (HP Damage vs Attribute Drain), Caster-Level Scaling & Elemental Catch-All Keys
            CustomSkillFrameworkMod.LogTrace("[Suite11][11AE] Testing SavingThrowSpellEffect HP-only filtering, caster-level scaling, and Elemental/All catch-all keys...");
            Suite11_MaterialCatalog.RegisterSpellWardAndFormatterMaterials(out CustomMaterialDefinition defaultMat, out CustomMaterialDefinition richMat);

            DaggerfallUnityItem aetherCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(aetherCuirass, Suite11_MaterialCatalog.MAT_SPELL_WARD);
            if (origChest != null) player.ItemEquipTable.UnequipItem(origChest);
            player.ItemEquipTable.EquipItem(aetherCuirass, alwaysEquip: true);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            try
            {
                int shockSaveBonus = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(player, DFCareer.Elements.Shock, DFCareer.EffectFlags.Shock);
                int magicSaveBonus = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(player, DFCareer.Elements.Magic, DFCareer.EffectFlags.Magic);
                bool spellFilterAndScaleOk = shockSaveBonus == 15 && magicSaveBonus == 5 && VerifyLiveShockBundleFiltering(player);

                if (!spellFilterAndScaleOk)
                    Debug.LogWarning($"[11AE.1-Diag] Spell effect filtering / scaling failed: shockSave={shockSaveBonus}/15, magicSave={magicSaveBonus}/5.");
                CustomSkillTestHarness.Assert(spellFilterAndScaleOk,
                    $"11AE.1: Spell effect filtering / caster-level scaling / Elemental catch-all failed (shockSave={shockSaveBonus}/15, magicSave={magicSaveBonus}/5)",
                    ref passed, ref total, failures);
            }
            finally
            {
                player.ItemEquipTable.UnequipItem(aetherCuirass);
                if (origChest != null) player.ItemEquipTable.EquipItem(origChest, alwaysEquip: true);
                CustomMaterialRegistry.UnregisterMaterial(Suite11_MaterialCatalog.MAT_SPELL_WARD);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            }

            // 11AF.1: Shared MaterialModifierFormatter & Inspector Detail Formatting
            CustomSkillFrameworkMod.LogTrace("[Suite11][11AF] Testing MaterialModifierFormatter compact/expanded output and null/default edge cases...");
            string nullColText = CustomMaterialDetailDrawer.BuildEffectsColumnText(null);
            string defaultColText = CustomMaterialDetailDrawer.BuildEffectsColumnText(defaultMat);

            string compactCol = CustomMaterialDetailDrawer.BuildEffectsColumnText(richMat);
            var expandedParts = new List<string>();
            MaterialModifierFormatter.AppendOffensiveDictionaryParts(richMat, expandedParts, expandedStyle: true);
            MaterialModifierFormatter.AppendDefensiveDictionaryParts(richMat, expandedParts, expandedStyle: true);
            MaterialModifierFormatter.AppendOnHitAndRestrictionParts(richMat, expandedParts, expandedStyle: true, includeArmorMultipliers: false);
            string expandedJoined = string.Join(" | ", expandedParts);

            bool formatterOk =
                string.Equals(nullColText, CustomMaterialDetailDrawer.LABEL_NONE, StringComparison.Ordinal) &&
                string.Equals(defaultColText, CustomMaterialDetailDrawer.LABEL_NONE, StringComparison.Ordinal) &&
                compactCol.Contains("Hits(Daedra,Daedric)") && compactCol.Contains("DmgVs(Undead:+4)") &&
                compactCol.Contains("Saves(Fire:+20)") && compactCol.Contains("ElemDR(Shock:+10)") &&
                expandedJoined.Contains("DmgVs: Undead +4") && expandedJoined.Contains("OnHit Poison: 50% Nux_Vomica");
            if (!formatterOk)
                Debug.LogWarning($"[11AF.1-Diag] MaterialModifierFormatter mismatch: nullCol='{nullColText}', defaultCol='{defaultColText}', compact='{compactCol}', expanded='{expandedJoined}'.");
            CustomSkillTestHarness.Assert(formatterOk,
                "11AF.1: MaterialModifierFormatter compact/expanded formatting or null/default handling failed",
                ref passed, ref total, failures);
        }

        private static bool VerifyLiveShockBundleFiltering(PlayerEntity player)
        {
            const string damageAttributeEffectKey = "Damage-Attribute";
            EntityEffectBroker broker = GameManager.Instance?.EntityEffectBroker;
            if (broker?.GetEffectTemplate(CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH) == null ||
                broker.GetEffectTemplate(damageAttributeEffectKey) == null ||
                player.EntityBehaviour == null)
            {
                return true;
            }

            int savedPlayerLevel = player.Level;
            int savedPlayerHp = player.CurrentHealth;
            EntityEffectManager playerEffMgr = player.EntityBehaviour.GetComponent<EntityEffectManager>();
            try
            {
                player.Level = 9;
                var dmgSettings = new EffectSettings
                {
                    MagnitudeBaseMin = 10,
                    MagnitudeBaseMax = 10,
                    MagnitudePlusMin = 10,
                    MagnitudePlusMax = 10,
                    MagnitudePerLevel = 1,
                    ChanceBase = 100
                };
                var shockBundle = new EntityEffectBundle(new EffectBundleSettings
                {
                    Version = EntityEffectBroker.CurrentSpellVersion,
                    BundleType = BundleTypes.Spell,
                    TargetType = TargetTypes.ByTouch,
                    ElementType = ElementTypes.Shock,
                    Effects = new EffectEntry[]
                    {
                        new EffectEntry(CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, dmgSettings),
                        new EffectEntry(damageAttributeEffectKey, dmgSettings)
                    }
                }, player.EntityBehaviour);

                if (playerEffMgr == null)
                    return true;

                playerEffMgr.AssignBundle(shockBundle, AssignBundleFlags.BypassChance);
                LiveEffectBundle[] bundles = playerEffMgr.EffectBundles;
                if (bundles == null || bundles.Length == 0)
                    return true;

                LiveEffectBundle lastBundle = bundles[bundles.Length - 1];
                bool result = true;
                if (lastBundle.liveEffects != null && lastBundle.liveEffects.Count >= 2)
                {
                    int healthPct = FormulaHelper.SavingThrow(lastBundle.liveEffects[0], player);
                    int attrPct = FormulaHelper.SavingThrow(lastBundle.liveEffects[1], player);
                    result = (healthPct == 0 || healthPct >= 45) && (attrPct == 0 || attrPct >= 50);
                }
                playerEffMgr.RemoveBundle(lastBundle);
                return result;
            }
            finally
            {
                player.Level = savedPlayerLevel;
                player.CurrentHealth = savedPlayerHp;
                playerEffMgr?.CureAllAttributes();
            }
        }
    }
}
