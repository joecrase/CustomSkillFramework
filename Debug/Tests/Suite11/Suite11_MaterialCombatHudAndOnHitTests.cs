using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests on-hit poison/spell effects, emitted material hit/kill events, outgoing and
    /// incoming Combat HUD overlays, die-roll reconstruction, third-party combat overhaul
    /// override spying, and Magic HUD saving-throw breakdowns across Sections 11X–11AC.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 11X, 11Z, 11AA, 11AB &amp; 11AC):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 11X.1   | Hitting &amp; killing enemy with Venomhex sword| Applies poison + spell, fires hit/kill events    |
    /// | 11Z.1   | Scanning enemies &amp; swinging in Outgoing HUD| Retains crosshair lock &amp; reconstructs base rolls |
    /// | 11AA.1  | Receiving enemy attacks &amp; toggling HUD modes| Records incoming combos &amp; switches all/out/in/off|
    /// | 11AB.1  | Chaining mock third-party combat overrides | Attributes hit/damage deltas to MockCombatOverhaul|
    /// | 11AC.1  | Recording non-magnitude, native-immune, MM | Formats itemized save factors without durability |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite11_MaterialCombatHudAndOnHitTests
    {
        internal static void Run(
            PlayerEntity player,
            DaggerfallUnityItem origChest,
            DaggerfallUnityItem origLegs,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            CustomTomeOfBattleCompat.BeginTestSuiteIsolation();
            try
            {
                RunSection11X(player, ref passed, ref total, failures);
                RunSection11Z(player, ref passed, ref total, failures);
                RunSection11AA(player, origChest, origLegs, ref passed, ref total, failures);
                RunSection11AB(player, ref passed, ref total, failures);
                RunSection11AC(player, ref passed, ref total, failures);
            }
            finally
            {
                CustomTomeOfBattleCompat.EndTestSuiteIsolation();
            }
        }

        private static void RunSection11X(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite11][11X] Testing ApplyPoisonOnHit, ApplyEffectOnHit, OnMaterialHit/Kill events, and live CalculateAttackDamage...");
            Suite11_MaterialCatalog.RegisterOnHitVenomhexMaterial();

            const string matEventSkillId = "CSF.SelfTest.MaterialEventListener";
            CustomSkillRegistry.Unregister(matEventSkillId);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, matEventSkillId },
                { MaterialDefinitionKeys.DISPLAY_NAME, "CSF SelfTest Material Event Listener" },
                { SkillDefinitionKeys.GOVERNING_STAT, "Intelligence" },
                {
                    SkillDefinitionKeys.TRIGGERS, new List<Dictionary<string, object>>
                    {
                        new Dictionary<string, object> { { SkillDefinitionKeys.EVENT_KEY, CombatDomainKeys.EVENT_ON_MATERIAL_HIT }, { SkillDefinitionKeys.FLAT_AMOUNT, 2 } },
                        new Dictionary<string, object> { { SkillDefinitionKeys.EVENT_KEY, $"{CombatDomainKeys.EVENT_ON_MATERIAL_HIT}:{CustomSkillTestConstants.MAT_ONHIT_FX}" }, { SkillDefinitionKeys.FLAT_AMOUNT, 3 } },
                        new Dictionary<string, object> { { SkillDefinitionKeys.EVENT_KEY, CombatDomainKeys.EVENT_ON_MATERIAL_KILL }, { SkillDefinitionKeys.FLAT_AMOUNT, 4 } },
                        new Dictionary<string, object> { { SkillDefinitionKeys.EVENT_KEY, $"{CombatDomainKeys.EVENT_ON_MATERIAL_KILL}:{CustomSkillTestConstants.MAT_ONHIT_FX}" }, { SkillDefinitionKeys.FLAT_AMOUNT, 5 } }
                    }
                }
            }, out bool matListenerRegOk);

            DaggerfallUnityItem venomHexSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(venomHexSword, CustomSkillTestConstants.MAT_ONHIT_FX);

            var fxTargetGo = new GameObject("CSF_Suite11_FxTarget");
            try
            {
                var fxBeh = fxTargetGo.AddComponent<DaggerfallEntityBehaviour>();
                fxBeh.enabled = false;
                var fxEnemy = new EnemyEntity(fxBeh);
                fxBeh.Entity = fxEnemy;
                fxEnemy.SetEnemyCareer(new MobileEnemy
                {
                    ID = (int)MobileTypes.SkeletalWarrior,
                    MinMetalToHit = WeaponMaterialTypes.Iron,
                    MinHealth = 200,
                    MaxHealth = 200,
                    Level = 3,
                    LootTableKey = string.Empty
                }, EntityTypes.EnemyMonster);
                fxEnemy.CurrentHealth = 200;
                for (int i = 0; i < fxEnemy.ArmorValues.Length; i++) fxEnemy.ArmorValues[i] = 100;
                var fxEffectMgr = fxTargetGo.AddComponent<EntityEffectManager>();

                int observedHitDmg = 0;
                for (int attempt = 0; attempt < 25 && observedHitDmg <= 0; attempt++)
                    observedHitDmg = CustomMaterialCombatHooks.OnCalculateAttackDamage(player, fxEnemy, false, 100, venomHexSword);

                int usesAfterHit = CustomSkillRegistry.ActiveStates.TryGetValue(matEventSkillId, out CustomSkillState hitState) ? hitState.Uses : 0;
                bool hasPoisonAndEffectBundles = fxEffectMgr.PoisonCount == 1 && fxEffectMgr.EffectBundles != null && fxEffectMgr.EffectBundles.Length >= 2;
                string recordedKillMat = CustomMaterialHitEffects.ConsumeKillingMaterialIdForEnemy(fxBeh.GetInstanceID());
                if (!string.IsNullOrEmpty(recordedKillMat))
                {
                    SkillEventTriggerSystem.FireEvent(CombatDomainKeys.EVENT_ON_MATERIAL_KILL, 1);
                    SkillEventTriggerSystem.FireEvent($"OnMaterialKill:{recordedKillMat}", 1);
                }
                int usesAfterKill = CustomSkillRegistry.ActiveStates.TryGetValue(matEventSkillId, out CustomSkillState killState) ? killState.Uses : 0;

                CustomMaterialDefinition fxDef = CustomMaterialRegistry.GetById(CustomSkillTestConstants.MAT_ONHIT_FX);
                fxDef.PoisonChance = 0;
                fxDef.EffectChance = 0;
                int bundlesBeforeZero = fxEffectMgr.EffectBundles != null ? fxEffectMgr.EffectBundles.Length : 0;
                CustomMaterialHitEffects.HandleCustomMaterialWeaponHitEffects(player, fxEnemy, fxDef);
                int bundlesAfterZero = fxEffectMgr.EffectBundles != null ? fxEffectMgr.EffectBundles.Length : 0;

                bool section11XOk = matListenerRegOk && observedHitDmg > 0 && hasPoisonAndEffectBundles &&
                    usesAfterHit == 5 && string.Equals(recordedKillMat, CustomSkillTestConstants.MAT_ONHIT_FX, StringComparison.Ordinal) &&
                    usesAfterKill == 14 && bundlesAfterZero == bundlesBeforeZero;
                if (!section11XOk)
                    Debug.LogWarning($"[11X.1-Diag] On-hit effects or material events mismatch: reg={matListenerRegOk}, dmg={observedHitDmg}, poisonCnt={fxEffectMgr.PoisonCount}/1, bundles={fxEffectMgr.EffectBundles?.Length ?? -1}/>=2, hitUses={usesAfterHit}/5, killMat='{recordedKillMat}', killUses={usesAfterKill}/14, zeroBundles={bundlesBeforeZero}->{bundlesAfterZero}.");

                CustomSkillTestHarness.Assert(section11XOk,
                    "11X.1: On-hit poison/spell effects or OnMaterialHit/OnMaterialKill events failed", ref passed, ref total, failures);
            }
            finally
            {
                CustomSkillRegistry.Unregister(matEventSkillId);
                UnityEngine.Object.DestroyImmediate(fxTargetGo);
            }
        }
        private static void RunSection11Z(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite11][11Z] Testing CombatToHitHudOverlay crosshair persistence, signed AC RollMod, special effects breakdown, and die-roll reconstruction...");
            Suite11_MaterialCatalog.RegisterOutgoingHudMaterials();

            DaggerfallUnityItem sunsteelSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(sunsteelSword, CustomSkillTestConstants.MAT_HUD_WEP);

            var hudGoA = new GameObject("CSF_Suite11_HudEnemyA");
            var hudGoB = new GameObject("CSF_Suite11_HudEnemyB");
            hudGoA.transform.position = new Vector3(0f, 0f, 3f);
            hudGoB.transform.position = new Vector3(0f, 0f, 6f);
            bool prevHudState = CombatToHitHudOverlay.IsVisible;
            if (!prevHudState) CombatToHitHudOverlay.Toggle();
            try
            {
                var behA = hudGoA.AddComponent<DaggerfallEntityBehaviour>();
                behA.enabled = false;
                var enemyA = new EnemyEntity(behA);
                behA.Entity = enemyA;
                enemyA.SetEnemyCareer(new MobileEnemy { ID = (int)MobileTypes.SkeletalWarrior, MinMetalToHit = WeaponMaterialTypes.Iron, MinHealth = 200, MaxHealth = 200, Level = 1, LootTableKey = string.Empty }, EntityTypes.EnemyMonster);
                enemyA.CurrentHealth = 200;
                enemyA.ArmorValues[(int)BodyParts.Chest] = -15;

                var behB = hudGoB.AddComponent<DaggerfallEntityBehaviour>();
                behB.enabled = false;
                var enemyB = new EnemyEntity(behB);
                behB.Entity = enemyB;
                enemyB.SetEnemyCareer(new MobileEnemy { ID = (int)MobileTypes.Rat, MinMetalToHit = WeaponMaterialTypes.Iron, MinHealth = 50, MaxHealth = 50, Level = 1, LootTableKey = string.Empty }, EntityTypes.EnemyMonster);
                enemyB.CurrentHealth = 50;

                EnemyEntity step1 = CombatToHitHudOverlay.EvaluateCrosshairPersistenceStep(null, enemyA, 3.0f, Vector3.zero, out float dist1);
                hudGoA.transform.position = new Vector3(0f, 0f, 4.5f);
                EnemyEntity step2 = CombatToHitHudOverlay.EvaluateCrosshairPersistenceStep(step1, null, 0f, Vector3.zero, out float dist2);
                EnemyEntity step3 = CombatToHitHudOverlay.EvaluateCrosshairPersistenceStep(step2, enemyB, 6.0f, Vector3.zero, out float dist3);
                enemyB.CurrentHealth = 0;
                EnemyEntity step4 = CombatToHitHudOverlay.EvaluateCrosshairPersistenceStep(step3, null, 0f, Vector3.zero, out float dist4);
                EnemyEntity step5 = CombatToHitHudOverlay.EvaluateCrosshairPersistenceStep(step4, enemyA, 4.5f, Vector3.zero, out float dist5);
                bool crosshairPersistenceOk = ReferenceEquals(step1, enemyA) && Mathf.Approximately(dist1, 3.0f) &&
                    ReferenceEquals(step2, enemyA) && Mathf.Approximately(dist2, 4.5f) &&
                    ReferenceEquals(step3, enemyB) && Mathf.Approximately(dist3, 6.0f) &&
                    ReferenceEquals(step4, enemyB) && Mathf.Approximately(dist4, 6.0f) &&
                    ReferenceEquals(step5, enemyA) && Mathf.Approximately(dist5, 4.5f);

                var hudBaseMods = new CrosshairBaseModifiers { LiveSkill = 50, MaterialToHit = 100 };
                int targetModSum = CombatToHitHudOverlay.ComputeLiveCrosshairHitChance(
                    player, enemyA, sunsteelSword, CustomMaterialRegistry.GetById(CustomSkillTestConstants.MAT_HUD_WEP),
                    hudBaseMods, out string crosshairBreakdown);
                bool crosshairBreakdownOk = !crosshairBreakdown.Contains("Chest Armor") &&
                    crosshairBreakdown.Contains("Base/Monster") &&
                    crosshairBreakdown.Contains("MatVs +12% [Sunsteel]");

                DaggerfallUnityItem bonewardCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(bonewardCuirass, CustomSkillTestConstants.MAT_HUD_ARMOR);
                enemyA.ItemEquipTable.EquipItem(bonewardCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(enemyA);

                var chestMix = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(enemyA, player, (int)BodyParts.Chest, sunsteelSword);
                var legsMix = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(enemyA, player, (int)BodyParts.Legs, sunsteelSword);
                DaggerfallUnityItem silverMace = ItemBuilder.CreateWeapon(Weapons.Mace, WeaponMaterialTypes.Silver);
                silverMace.flags |= 0x10;
                var maceMix = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(enemyA, player, (int)BodyParts.Chest, silverMace);
                bool mixedOk = chestMix.TotalToHitMod == -12 && chestMix.TotalDamageReduction == 7 &&
                    legsMix.TotalToHitMod == 0 && legsMix.TotalDamageReduction == 0 &&
                    maceMix.TotalToHitMod == -9 && maceMix.TotalDamageReduction == 6;

                short savedLb = player.Skills.GetPermanentSkillValue(DFCareer.Skills.LongBlade);
                player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
                for (int i = 0; i < enemyA.ArmorValues.Length; i++) enemyA.ArmorValues[i] = 100;
                int observedDmg = 0;
                for (int attempt = 0; attempt < 25 && observedDmg <= 0; attempt++)
                    observedDmg = CustomMaterialCombatHooks.OnCalculateAttackDamage(player, enemyA, false, 100, sunsteelSword);
                player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, savedLb);

                LastPlayerAttackSnapshot hudSnap = CombatToHitHudOverlay.GetLastAttackSnapshotForTest();
                int reconstructedRoll = CombatHudFormatter.ReconstructWeaponBaseRoll(hudSnap);
                string accText = CombatHudFormatter.BuildAccuracySpecialEffectsText(hudSnap);
                string dmgText = CombatHudFormatter.BuildDamageSpecialEffectsText(hudSnap);

                bool overhaul11Z = SvaCompatBridge.IsActive || PcaoCompatBridge.IsArmorHitFormulaActive;
                int minRoll11Z = overhaul11Z ? 0 : 1;
                int maxRoll11Z = overhaul11Z ? 32 : 16;
                bool skelRuleOk = SvaCompatBridge.IsActive
                    ? (!hudSnap.IsSkeletonEdgedHalf && dmgText.Contains("MatVs +5"))
                    : (hudSnap.IsSkeletonEdgedHalf && dmgText.Contains("Edged vs Skeleton (÷2)"));
                bool section11ZOk = crosshairPersistenceOk && crosshairBreakdownOk && mixedOk &&
                    observedDmg > 0 && hudSnap.HasAttack && hudSnap.IsHit && skelRuleOk &&
                    reconstructedRoll >= minRoll11Z && reconstructedRoll <= maxRoll11Z &&
                    accText.Contains("MatVs +12%");
                if (!section11ZOk)
                    Debug.LogWarning($"[11Z.1-Diag] Outgoing Combat HUD check failed: persist={crosshairPersistenceOk}, breakdown={crosshairBreakdownOk} ('{crosshairBreakdown}'), mix={mixedOk} (chest={chestMix.TotalToHitMod}/{chestMix.TotalDamageReduction}, mace={maceMix.TotalToHitMod}/{maceMix.TotalDamageReduction}), dmg={observedDmg}, hasAtk={hudSnap.HasAttack}, isHit={hudSnap.IsHit}, skelHalf={hudSnap.IsSkeletonEdgedHalf}, roll={reconstructedRoll}, acc='{accText}', dmgText='{dmgText}'.");

                CustomSkillTestHarness.Assert(section11ZOk,
                    "11Z.1: Outgoing Combat HUD crosshair persistence, breakdown, or die-roll reconstruction failed", ref passed, ref total, failures);
            }
            finally
            {
                CombatToHitHudOverlay.ResetCrosshairTargetForTest();
                CombatToHitHudOverlay.ResetLastAttackForTest();
                if (!prevHudState && CombatToHitHudOverlay.IsAnyHudVisible) CombatToHitHudOverlay.Toggle();
                UnityEngine.Object.DestroyImmediate(hudGoA);
                UnityEngine.Object.DestroyImmediate(hudGoB);
            }
        }
        private static void RunSection11AA(
            PlayerEntity player,
            DaggerfallUnityItem origChest,
            DaggerfallUnityItem origLegs,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite11][11AA] Testing CombatIncomingHudOverlay across Enemy->Player combos and console modes...");
            Suite11_MaterialCatalog.RegisterIncomingHudMaterials();

            bool savedOutgoingVis = CombatToHitHudOverlay.IsOutgoingVisible;
            bool savedFormulasVis = CombatToHitHudOverlay.IsFormulasVisible;
            bool savedIncomingVis = CombatIncomingHudOverlay.IsVisible;
            var incGo = new GameObject("CSF_Suite11_IncomingEnemy");
            if (player.EntityBehaviour != null)
                incGo.transform.position = player.EntityBehaviour.transform.position + Vector3.forward;
            DaggerfallUnityItem runeguardCuirass = null;
            try
            {
                bool consoleModesOk = VerifyHudConsoleModes(out string failedModeDetail);


                CustomMaterialConsoleCommands.HandleCombatHudCommand("incoming");
                Suite11_MaterialApiTests.AttachStandardEnemyComponents(incGo, out DaggerfallEntityBehaviour incBeh);
                var incEnemy = new EnemyEntity(incBeh);
                incBeh.Entity = incEnemy;
                incEnemy.SetEnemyCareer(new MobileEnemy { ID = (int)MobileTypes.SkeletalWarrior, MinMetalToHit = WeaponMaterialTypes.Iron, MinHealth = 100, MaxHealth = 100, MinDamage = 1, MaxDamage = 2, Level = 5, LootTableKey = string.Empty }, EntityTypes.EnemyMonster);
                incEnemy.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);

                if (origChest != null) player.ItemEquipTable.UnequipItem(origChest);
                if (origLegs != null) player.ItemEquipTable.UnequipItem(origLegs);
                sbyte[] savedPlayerAc = (sbyte[])player.ArmorValues.Clone();
                runeguardCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(runeguardCuirass, CustomSkillTestConstants.MAT_INCOMING_ARMOR);
                player.ItemEquipTable.EquipItem(runeguardCuirass, alwaysEquip: true);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                for (int i = 0; i < player.ArmorValues.Length; i++) player.ArmorValues[i] = 100;

                DaggerfallUnityItem dreadClaymore = ItemBuilder.CreateWeapon(Weapons.Claymore, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(dreadClaymore, CustomSkillTestConstants.MAT_INCOMING_WEP);
                int dmgCombo1 = 0;
                for (int attempt = 0; attempt < 30 && dmgCombo1 <= 0; attempt++)
                    dmgCombo1 = CustomMaterialCombatHooks.OnCalculateAttackDamage(incEnemy, player, false, 100, dreadClaymore);

                LastEnemyAttackSnapshot snap1 = CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest();
                int rawRoll1 = CombatHudFormatter.ReconstructEnemyBaseRoll(snap1);
                string acc1 = CombatHudFormatter.BuildIncomingAccuracySpecialEffectsText(snap1);
                string dmgText1 = CombatHudFormatter.BuildIncomingDamageSpecialEffectsText(snap1);
                Array.Copy(savedPlayerAc, player.ArmorValues, savedPlayerAc.Length);

                bool overhaul11AA = SvaCompatBridge.IsActive || PcaoCompatBridge.IsArmorHitFormulaActive;
                int minRoll11AA = overhaul11AA ? 0 : dreadClaymore.GetBaseDamageMin();
                int maxRoll11AA = overhaul11AA ? (dreadClaymore.GetBaseDamageMax() + 25) : dreadClaymore.GetBaseDamageMax();
                bool section11AAOk = consoleModesOk && dmgCombo1 > 0 && snap1.HasAttack && snap1.IsHit &&
                    rawRoll1 >= minRoll11AA && rawRoll1 <= maxRoll11AA &&
                    acc1.Contains("EnemyMatVs +10%") && dmgText1.Contains("YourFlatDR -2");
                if (!section11AAOk)
                    Debug.LogWarning($"[11AA.1-Diag] Incoming HUD check failed: modes={consoleModesOk} ({failedModeDetail}), dmg={dmgCombo1}, hasAtk={snap1.HasAttack}, isHit={snap1.IsHit}, roll={rawRoll1}/{dreadClaymore.GetBaseDamageMin()}..{dreadClaymore.GetBaseDamageMax()}, acc='{acc1}', dmgText='{dmgText1}'.");

                CustomSkillTestHarness.Assert(section11AAOk,
                    "11AA.1: Incoming HUD / Enemy->Player combo or console mode switching failed", ref passed, ref total, failures);
            }
            finally
            {
                if (runeguardCuirass != null) player.ItemEquipTable.UnequipItem(runeguardCuirass);
                if (origChest != null) player.ItemEquipTable.EquipItem(origChest, alwaysEquip: true);
                if (origLegs != null) player.ItemEquipTable.EquipItem(origLegs, alwaysEquip: true);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                CombatIncomingHudOverlay.ResetLastEnemyAttackForTest();
                CombatToHitHudOverlay.SetPanelsVisible(savedOutgoingVis, savedFormulasVis);
                CombatIncomingHudOverlay.SetVisible(savedIncomingVis);
                UnityEngine.Object.DestroyImmediate(incGo);
            }
        }

        private static bool VerifyHudConsoleModes(out string failedDetail)
        {
            failedDetail = "OK";
            HudConsoleModeCase[] modes = Suite11_MaterialTablesAndContexts.HudConsoleModes;
            for (int i = 0; i != modes.Length; i++)
            {
                HudConsoleModeCase mc = modes[i];
                CustomMaterialConsoleCommands.HandleCombatHudCommand(mc.CommandArg);
                bool outOk = CombatToHitHudOverlay.IsOutgoingVisible == mc.ExpectOutgoing;
                bool formOk = CombatToHitHudOverlay.IsFormulasVisible == mc.ExpectFormulas;
                bool inOk = CombatIncomingHudOverlay.IsVisible == mc.ExpectIncoming;
                if (!outOk || !formOk || !inOk)
                {
                    failedDetail = $"mode={mc.CommandArg} out={CombatToHitHudOverlay.IsOutgoingVisible}/{mc.ExpectOutgoing}, form={CombatToHitHudOverlay.IsFormulasVisible}/{mc.ExpectFormulas}, in={CombatIncomingHudOverlay.IsVisible}/{mc.ExpectIncoming}";
                    return false;
                }
            }
            return true;
        }

        private static void RunSection11AB(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite11][11AB] Testing deterministic third-party AdjustWeaponHitChanceMod & AdjustWeaponAttackDamage spy...");
            FormulaOverrideSnapshot snap = CaptureFormulaOverrideSnapshot();

            bool abPrevOut = CombatToHitHudOverlay.IsOutgoingVisible;
            bool abPrevForm = CombatToHitHudOverlay.IsFormulasVisible;
            bool abPrevIn = CombatIncomingHudOverlay.IsVisible;
            var abEnemyGo = new GameObject("CSF_Suite11_MockOverhaulEnemy");
            try
            {
                string mockTitle = RegisterMockOverhaulHooks(snap.OverridesDict);
                CustomMaterialFormulaHooks.ReverifyOverrides();
                CustomMaterialConsoleCommands.HandleCombatHudCommand(CombatDomainKeys.ELEMENT_ALL);

                var abBeh = abEnemyGo.AddComponent<DaggerfallEntityBehaviour>();
                abBeh.enabled = false;
                var abEnemy = new EnemyEntity(abBeh);
                abBeh.Entity = abEnemy;
                abEnemy.SetEnemyCareer(new MobileEnemy { ID = (int)MobileTypes.Rat, MinMetalToHit = WeaponMaterialTypes.Iron, MinHealth = 100, MaxHealth = 100, MinDamage = 1, MaxDamage = 2, Level = 1, LootTableKey = string.Empty }, EntityTypes.EnemyMonster);
                abEnemy.CurrentHealth = 100;
                for (int i = 0; i != abEnemy.ArmorValues.Length; i++) abEnemy.ArmorValues[i] = 100;

                DaggerfallUnityItem mockSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(mockSword, CustomSkillTestConstants.MAT_HUD_WEP);
                int mockOutDmg = 0;
                for (int attempt = 0; attempt != 25 && mockOutDmg <= 0; attempt++)
                    mockOutDmg = CustomMaterialCombatHooks.OnCalculateAttackDamage(player, abEnemy, false, 100, mockSword);

                LastPlayerAttackSnapshot mockOutSnap = CombatToHitHudOverlay.GetLastAttackSnapshotForTest();
                int mockOutRoll = CombatHudFormatter.ReconstructWeaponBaseRoll(mockOutSnap);
                bool overhaul11AB = SvaCompatBridge.IsActive || PcaoCompatBridge.IsArmorHitFormulaActive;
                int minRoll11AB = overhaul11AB ? 0 : 1;
                int maxRoll11AB = overhaul11AB ? 28 : 16;
                bool spyOk = mockOutDmg > 0 && mockOutSnap.WeaponAdjHitDelta == -7 &&
                    mockOutSnap.ExternalDamageDelta == 5 &&
                    string.Equals(mockOutSnap.ExternalDamageProvider, mockTitle, StringComparison.Ordinal) &&
                    mockOutRoll >= minRoll11AB && mockOutRoll <= maxRoll11AB;
                if (!spyOk)
                    Debug.LogWarning($"[11AB.1-Diag] Third-party overhaul spy mismatch: dmg={mockOutDmg}, hitDelta={mockOutSnap.WeaponAdjHitDelta}/-7, dmgDelta={mockOutSnap.ExternalDamageDelta}/5, provider='{mockOutSnap.ExternalDamageProvider}'/'{mockTitle}', roll={mockOutRoll}.");

                CustomSkillTestHarness.Assert(spyOk,
                    "11AB.1: Third-party combat overhaul spy/attribution check failed", ref passed, ref total, failures);
            }
            finally
            {
                RestoreFormulaOverrideSnapshot(snap);
                CustomMaterialFormulaHooks.ReverifyOverrides();
                CombatToHitHudOverlay.ResetLastAttackForTest();
                CombatIncomingHudOverlay.ResetLastEnemyAttackForTest();
                CombatToHitHudOverlay.SetPanelsVisible(abPrevOut, abPrevForm);
                CombatIncomingHudOverlay.SetVisible(abPrevIn);
                UnityEngine.Object.DestroyImmediate(abEnemyGo);
            }
        }

        private static FormulaOverrideSnapshot CaptureFormulaOverrideSnapshot()
        {
            FieldInfo overridesField = typeof(FormulaHelper).GetField("overrides", BindingFlags.Static | BindingFlags.NonPublic);
            var overridesDict = overridesField?.GetValue(null) as IDictionary;
            bool hadPrevHit = overridesDict != null && overridesDict.Contains(FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD);
            bool hadPrevDmg = overridesDict != null && overridesDict.Contains(FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE);
            return new FormulaOverrideSnapshot
            {
                OverridesDict = overridesDict,
                HadPrevHit = hadPrevHit,
                PrevHit = hadPrevHit ? overridesDict[FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD] : null,
                HadPrevDmg = hadPrevDmg,
                PrevDmg = hadPrevDmg ? overridesDict[FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE] : null,
                SavedPrevDmgDel = CustomMaterialCombatHooks.prevAdjustWeaponAttackDamage,
                SavedPrevDmgProv = CustomMaterialCombatHooks.chainedAdjustWeaponAttackDamageProviderTitle
            };
        }

        private static string RegisterMockOverhaulHooks(IDictionary overridesDict)
        {
            if (overridesDict != null)
            {
                overridesDict.Remove(FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD);
                overridesDict.Remove(FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE);
            }
            CustomMaterialCombatHooks.prevAdjustWeaponAttackDamage = null;
            CustomMaterialCombatHooks.chainedAdjustWeaponAttackDamageProviderTitle = null;

            var mockMod = new Mod();
            PropertyInfo loadPriorityProp = typeof(Mod).GetProperty("LoadPriority", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            loadPriorityProp?.SetValue(mockMod, 5);
            FieldInfo[] modFields = typeof(Mod).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            for (int f = 0; f != modFields.Length; f++)
            {
                if (modFields[f].FieldType == typeof(ModInfo))
                {
                    modFields[f].SetValue(mockMod, new ModInfo { ModTitle = "MockCombatOverhaul" });
                    break;
                }
            }

            FormulaHelper.RegisterOverride(mockMod, FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD, (Func<DaggerfallEntity, DaggerfallEntity, int, int, DaggerfallUnityItem, int>)((a, t, h, tm, w) => h - 7));
            FormulaHelper.RegisterOverride(mockMod, FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE, (Func<DaggerfallEntity, DaggerfallEntity, int, int, DaggerfallUnityItem, int>)((a, t, d, tm, w) => d + 5));
            return !string.IsNullOrEmpty(mockMod.Title) ? mockMod.Title : "Mod";
        }

        private static void RestoreFormulaOverrideSnapshot(FormulaOverrideSnapshot snap)
        {
            if (snap.OverridesDict != null)
            {
                if (snap.HadPrevHit) snap.OverridesDict[FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD] = snap.PrevHit;
                else snap.OverridesDict.Remove(FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD);
                if (snap.HadPrevDmg) snap.OverridesDict[FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE] = snap.PrevDmg;
                else snap.OverridesDict.Remove(FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE);
            }
            CustomMaterialCombatHooks.prevAdjustWeaponAttackDamage = snap.SavedPrevDmgDel;
            CustomMaterialCombatHooks.chainedAdjustWeaponAttackDamageProviderTitle = snap.SavedPrevDmgProv;
        }

        private static void RunSection11AC(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite11][11AC] Testing Magic HUD saving-throw factor breakdown across non-magnitude, native-immune, and MightyMagick spells...");
            var targetGo = new GameObject("CSF_Suite11_MagicHudTarget");
            var failedChecks = new List<string>();
            try
            {
                var targetBeh = targetGo.AddComponent<DaggerfallEntityBehaviour>();
                targetBeh.enabled = false;
                var targetEnemy = new EnemyEntity(targetBeh);
                targetBeh.Entity = targetEnemy;
                targetEnemy.SetEnemyCareer(new MobileEnemy
                {
                    ID = (int)MobileTypes.SkeletalWarrior,
                    MinMetalToHit = WeaponMaterialTypes.Iron,
                    MinHealth = 100,
                    MaxHealth = 100,
                    Level = 3,
                    LootTableKey = string.Empty
                }, EntityTypes.EnemyMonster);
                targetEnemy.Career.Paralysis = DFCareer.Tolerance.Resistant;
                targetEnemy.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 100);
                int expectedMagicResist = targetEnemy.MagicResist;

                // 1. Non-magnitude spell (Paralyze) classic saving throw breakdown
                var paralyze = new DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects.Paralyze();
                paralyze.ParentBundle = new LiveEffectBundle
                {
                    caster = player.EntityBehaviour,
                    elementType = ElementTypes.None
                };
                paralyze.Settings = BaseEntityEffect.DefaultEffectSettings();
                _ = VanillaSavingThrowEvaluator.EvaluateVanillaSavingThrow(
                    DFCareer.Elements.None,
                    DFCareer.EffectFlags.Paralysis,
                    targetEnemy,
                    baseResistanceMod: 5,
                    matSaveBonus: 12);
                CombatMagicTelemetryTracker.RecordPlayerInvolvedSpellSave(
                    paralyze, targetEnemy, DFCareer.Elements.None,
                    upstreamPct: 100, postMatSavePct: 100, finalPct: 100, matSaveBonus: 12,
                    flatElemDr: 0, elemMult: 1.0f);

                LastSpellSaveSnapshot nonMagSnap = CombatMagicTelemetryTracker.LastSpellSave;
                var nonMagLines = new List<string>();
                CombatMagicHudFormatter.AppendSpellSaveBreakdownLines(nonMagLines, nonMagSnap);
                string joinedNonMag = string.Join(" | ", nonMagLines);

                if (nonMagSnap.SupportsMagnitude) failedChecks.Add("NonMag.SupportsMagnitude!=false");
                if (!nonMagSnap.ClassicBreakdown.HasClassicBreakdown) failedChecks.Add("NonMag.HasClassicBreakdown!=true");
                if (nonMagSnap.ClassicBreakdown.CareerToleranceMod != 25) failedChecks.Add($"NonMag.CareerMod={nonMagSnap.ClassicBreakdown.CareerToleranceMod}/25");
                if (nonMagSnap.ClassicBreakdown.MagicResistMod != expectedMagicResist) failedChecks.Add($"NonMag.MagicResist={nonMagSnap.ClassicBreakdown.MagicResistMod}/{expectedMagicResist}");
                if (nonMagSnap.ClassicBreakdown.MaterialSaveBonus != 12) failedChecks.Add($"NonMag.MatSave={nonMagSnap.ClassicBreakdown.MaterialSaveBonus}/12");
                if (!joinedNonMag.Contains("Non-Magnitude") || !joinedNonMag.Contains("Base 50") || !joinedNonMag.Contains("Career +25") ||
                    !joinedNonMag.Contains($"MagicRes {expectedMagicResist:+#;-#;0}") || !joinedNonMag.Contains("MatSave +12") || !joinedNonMag.Contains("(duration)"))
                    failedChecks.Add($"NonMag.LinesMismatch='{joinedNonMag}'");
                if (joinedNonMag.Contains("Durability") || joinedNonMag.Contains("Condition"))
                    failedChecks.Add("NonMag.UnexpectedDurabilityText");

                // 2. Native resistance flag instant immunity breakdown (100% Fire resist chance)
                targetEnemy.SetResistanceFlag(DFCareer.Elements.Fire, true);
                targetEnemy.RaiseResistanceChance(DFCareer.Elements.Fire, 100);
                var fireDmg = new DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects.DamageHealth();
                fireDmg.ParentBundle = new LiveEffectBundle
                {
                    caster = player.EntityBehaviour,
                    elementType = ElementTypes.Fire
                };
                fireDmg.Settings = BaseEntityEffect.DefaultEffectSettings();
                int immunePct = VanillaSavingThrowEvaluator.EvaluateVanillaSavingThrow(
                    DFCareer.Elements.Fire,
                    DFCareer.EffectFlags.Fire,
                    targetEnemy,
                    baseResistanceMod: 0,
                    matSaveBonus: 0);
                CombatMagicTelemetryTracker.RecordPlayerInvolvedSpellSave(
                    fireDmg, targetEnemy, DFCareer.Elements.Fire,
                    upstreamPct: immunePct, postMatSavePct: immunePct, finalPct: immunePct, matSaveBonus: 0,
                    flatElemDr: 3, elemMult: 0.5f, isDamageSpell: true, baseDamageEst: 20, finalDamageEst: 0);

                var immuneLines = new List<string>();
                CombatMagicHudFormatter.AppendSpellSaveBreakdownLines(immuneLines, CombatMagicTelemetryTracker.LastSpellSave);
                string joinedImmune = string.Join(" | ", immuneLines);
                if (immunePct != 0 || !joinedImmune.Contains("Native Resist Flag (100%)") || !joinedImmune.Contains("ElemDR +3") || !joinedImmune.Contains("Mult x0.50"))
                    failedChecks.Add($"Immune.LinesMismatch(pct={immunePct})='{joinedImmune}'");

                // 3. MightyMagick Willpower + MatSave + None resistance formatting
                var mmSnap = new LastSpellSaveSnapshot
                {
                    HasSnapshot = true,
                    SequenceNumber = 99,
                    IsPlayerCaster = true,
                    CasterName = "You",
                    TargetName = "Daedroth",
                    EffectKey = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH,
                    Element = DFCareer.Elements.Frost,
                    UpstreamPercent = 80,
                    PostMatSavePercent = 56,
                    FinalPercent = 40,
                    MaterialSaveBonus = 20,
                    FlatElementalDr = 2,
                    ElementalMultiplier = 0.75f,
                    IsDamageSpell = true,
                    BaseDamageEst = 30,
                    FinalDamageEst = 16,
                    SupportsMagnitude = true,
                    HandledByMightyMagickFormula = true,
                    HandlerLabel = "MM 1.00x + CSF",
                    CasterWillpower = 70,
                    TargetWillpower = 50,
                    MightyMagickMultiplier = 1.0f,
                    PoisonDurationMultiplier = 1.0f
                };
                var mmLines = new List<string>();
                CombatMagicHudFormatter.AppendSpellSaveBreakdownLines(mmLines, mmSnap);
                string joinedMm = string.Join(" | ", mmLines);
                if (!joinedMm.Contains("Willpower [MM]: 100 + 70 (Caster) - 50 (Target) = 120%") ||
                    !joinedMm.Contains("MatSave +20 (-24%)") ||
                    !joinedMm.Contains("Save%: 80% -> <b>56%</b>"))
                    failedChecks.Add($"MM.LinesMismatch='{joinedMm}'");

                mmSnap.MaterialSaveBonus = 0;
                mmSnap.PostMatSavePercent = 80;
                var mmNoResLines = new List<string>();
                CombatMagicHudFormatter.AppendSpellSaveBreakdownLines(mmNoResLines, mmSnap);
                string joinedMmNoRes = string.Join(" | ", mmNoResLines);
                if (!joinedMmNoRes.Contains("Resistance: None"))
                    failedChecks.Add($"MM.NoResMismatch='{joinedMmNoRes}'");

                // 4. External SavingThrow delegate ([VCEH]) verdict formatting (Partial Save vs Resisted)
                var vcehSnap = new LastSpellSaveSnapshot
                {
                    HasSnapshot = true,
                    SequenceNumber = 100,
                    IsPlayerCaster = true,
                    CasterName = "You",
                    TargetName = "Orc",
                    EffectKey = CombatDomainKeys.HIT_EFFECT_PARALYZE,
                    Element = DFCareer.Elements.Magic,
                    UpstreamPercent = 30,
                    PostMatSavePercent = 30,
                    FinalPercent = 30,
                    SupportsMagnitude = false,
                    HandledByMightyMagickFormula = false,
                    HandlerLabel = ModCompatKeys.LABEL_VCEH,
                    HasClassicRoll = false,
                    ClassicBreakdown = new SpellSaveBreakdown
                    {
                        HasClassicBreakdown = true,
                        BaseThreshold = 50,
                        MagicResistMod = 8,
                        ClampedThreshold = 58
                    },
                    PoisonDurationMultiplier = 1.0f
                };
                var vcehLines = new List<string>();
                CombatMagicHudFormatter.AppendSpellSaveBreakdownLines(vcehLines, vcehSnap);
                string joinedVceh = string.Join(" | ", vcehLines);
                if (!joinedVceh.Contains("Partial Save</color> [VCEH] => <b>30%</b>"))
                    failedChecks.Add($"VCEH.LinesMismatch='{joinedVceh}'");

                bool section11ACOk = failedChecks.Count == 0;

                if (!section11ACOk)
                    Debug.LogWarning($"[11AC.1-Diag] Magic HUD saving-throw breakdown failed: [{string.Join("; ", failedChecks)}].");

                CustomSkillTestHarness.Assert(section11ACOk,
                    "11AC.1: Magic HUD saving-throw factor breakdown or non-magnitude formatting failed", ref passed, ref total, failures);
            }
            finally
            {
                CombatMagicTelemetryTracker.ResetLastSpellSaveForTest();
                UnityEngine.Object.DestroyImmediate(targetGo);
            }
        }
    }
}

