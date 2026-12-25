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
    /// <summary>
    /// Section 13J: Live &amp; formula-level verification of <see cref="FormulaHelper.SavingThrowSpellEffect"/>
    /// (<see cref="CustomMaterialMagicHooks.OnSavingThrowSpellEffect"/>), covering null guards,
    /// all 34 saving-throw spell effect keys, flat <c>ElementalDamageReduction</c> percentage
    /// conversion, live <see cref="EntityEffectManager.AssignBundle"/> without <c>BypassSavingThrows</c>
    /// across <c>P-&gt;E</c>, <c>E-&gt;P</c>, and <c>E-&gt;E</c>, multi-piece stacking/breakage, and
    /// upstream mod delegate chaining (<see cref="CustomMaterialMagicHooks.prevSavingThrowSpellEffect"/>).
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 13J.1   | Null guards &amp; all 34 saving-throw effects vs wards     | Null returns 100; Paralysis/Magic/All wards block 0%
    /// 13J.2   | +15, -15 &amp; +500 Fire DR on HP vs non-HP spell effects  | Scales to ~63%, ~138%, 0%; non-HP effects unaffected
    /// 13J.3   | Live AssignBundle without BypassSavingThrows (P/E/E)   | Warded Enemy &amp; Player block/mitigate live spells
    /// 13J.4   | PerPiece vs HighestOnly vs 0-condition broken armor    | PerPiece 20 DR (~50%), Highest/Broken 10 DR (~75%)
    /// 13J.5   | Upstream prevSavingThrowSpellEffect delegate chaining  | Preserves upstream 0/75; overrides 100 with +100 save
    /// </code>
    /// </remarks>
    internal static class Suite13_SavingThrowSpellEffectTests
    {
        /// <summary>
        /// Executes all Section 13J <c>SavingThrowSpellEffect</c> checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite13][13J] Running SavingThrowSpellEffect (34-Effect Sweep, HP DR %, Live AssignBundle P/E/E, Stacking & Upstream Chaining)...");

            Suite13_MaterialCatalog.RegisterSavingThrowSpellEffectMaterials();
            CustomMaterialFormulaHooks.ReverifyOverrides();
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);

            GameObject sharedTargetGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S13_13J_SharedTarget", MobileTypes.Knight, 3000, new Vector3(0f, 0f, 3f), out _, out EnemyEntity sharedTarget);
            try
            {
                VerifyNullGuardsAndAllThirtyFourEffects(player, sharedTargetGo, sharedTarget, ref passed, ref total, failures);
                VerifyDirectHpDamageDrScalingAndClamping(player, sharedTargetGo, sharedTarget, ref passed, ref total, failures);
                VerifyLiveAssignBundleWithoutBypassAcrossDirections(player, ref passed, ref total, failures);
                VerifyMultiPieceStackingAndBreakageOnSpellEffects(player, sharedTargetGo, sharedTarget, ref passed, ref total, failures);
                VerifyUpstreamSavingThrowSpellEffectChaining(player, sharedTargetGo, sharedTarget, ref passed, ref total, failures);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(sharedTargetGo);
            }
        }

        private static void VerifyNullGuardsAndAllThirtyFourEffects(PlayerEntity player, GameObject targetGo, EnemyEntity target, ref int passed, ref int total, List<string> failures)
        {
            target.Level = 5;

            target.MaxMagicka = 500;
            target.CurrentMagicka = 500;
            player.MaxMagicka = Math.Max(player.MaxMagicka, 500);
            player.CurrentMagicka = 10;
            LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(target, includeElements: true);

            EntityEffectManager targetEffMgr = targetGo.GetComponent<EntityEffectManager>();
            int nullEffectPct = CustomMaterialMagicHooks.OnSavingThrowSpellEffect(null, target);

            // 1. Paralysis Immunity Ward: Paralyze -> 95% DFU-clamped save rate, Silence (Magic) -> > 0% (no cross-flag bleed)
            const int saveTrials = 20;
            target.ItemEquipTable.Clear();
            target.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_STSE_PARALYSIS_IMM), alwaysEquip: true, playEquipSounds: false);
            IEntityEffect paraEffect = CreateBoundEffect(player.EntityBehaviour, targetEffMgr, ElementTypes.Magic, CombatDomainKeys.HIT_EFFECT_PARALYZE, 20, 2);
            IEntityEffect silenceEffect = CreateBoundEffect(player.EntityBehaviour, targetEffMgr, ElementTypes.Magic, CombatDomainKeys.HIT_EFFECT_SILENCE, 20, 2);
            int paraSavesUnderParaWard = CountFullEffectSaves(paraEffect, target, saveTrials);
            int silenceUnderParaWard = 0;
            for (int t = 0; t != saveTrials; t++)
            {
                int pct = CustomMaterialMagicHooks.OnSavingThrowSpellEffect(silenceEffect, target);
                if (pct > silenceUnderParaWard)
                    silenceUnderParaWard = pct;
            }
            targetEffMgr.ClearSpellBundles();

            // 2. "All" Immunity Ward across all 34 saving-throw spell effect keys (>= 14/20 full saves each under DFU's 95% clamp)
            target.ItemEquipTable.Clear();
            target.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_STSE_ALL_IMM), alwaysEquip: true, playEquipSounds: false);
            string[] allKeys = CombatDomainKeys.ALL_SAVING_THROW_SPELL_EFFECT_KEYS;
            int allBlockedCount = 0;
            var failedAllKeys = new List<string>();
            for (int i = 0; i != allKeys.Length; i++)
            {
                string key = allKeys[i];
                IEntityEffect fx = CreateBoundEffect(player.EntityBehaviour, targetEffMgr, ElementTypes.Magic, key, 20, 2);
                int saves = CountFullEffectSaves(fx, target, saveTrials);
                targetEffMgr.ClearSpellBundles();
                if (saves >= 14)
                    allBlockedCount++;
                else
                {
                    DFCareer.Elements diagElem = fx != null ? FormulaHelper.GetElementType(fx) : DFCareer.Elements.Magic;
                    DFCareer.EffectFlags diagFlags = fx != null ? FormulaHelper.GetEffectFlags(fx) : DFCareer.EffectFlags.None;
                    int diagMatBonus = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(target, diagElem, diagFlags);
                    Debug.LogWarning($"[13J.1-FxDiag] key='{key}' saves={saves}/{saveTrials} fxNull={fx == null} bundleNull={fx?.ParentBundle == null} elem={diagElem} flags={diagFlags} matBonus={diagMatBonus}");
                    failedAllKeys.Add($"{key}={saves}/{saveTrials}(fxNull={fx == null},e={diagElem},f={diagFlags},b={diagMatBonus})");
                }
            }

            bool paraFlagMatched = (FormulaHelper.GetEffectFlags(paraEffect) & DFCareer.EffectFlags.Paralysis) != 0 ? paraSavesUnderParaWard >= 14 : paraSavesUnderParaWard == 0;
            bool sweepOk = nullEffectPct == 100 && paraFlagMatched && silenceUnderParaWard > 0 && allBlockedCount == allKeys.Length;
            if (!sweepOk)
                Debug.LogWarning($"[13J.1-Diag] SavingThrowSpellEffect sweep failed: null={nullEffectPct}/100, paraSaves={paraSavesUnderParaWard}/{saveTrials}, sil={silenceUnderParaWard}/>0, all={allBlockedCount}/{allKeys.Length} [{string.Join(", ", failedAllKeys)}]");

            CustomSkillTestHarness.Assert(sweepOk, $"13J.1: SavingThrowSpellEffect null guards & 34-effect sweep failed (null={nullEffectPct}/100, paraSaves={paraSavesUnderParaWard}/{saveTrials}, sil={silenceUnderParaWard}/>0, all={allBlockedCount}/{allKeys.Length} [{string.Join(", ", failedAllKeys)}])", ref passed, ref total, failures);
        }

        private static void VerifyDirectHpDamageDrScalingAndClamping(PlayerEntity player, GameObject targetGo, EnemyEntity target, ref int passed, ref int total, List<string> failures)
        {
            target.Level = 5;


            LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(target, includeElements: true);

            EntityEffectManager targetEffMgr = targetGo.GetComponent<EntityEffectManager>();

            // +15 Fire DR on 40-magnitude Fire Damage-Health -> ~63% (25 / 40)
            target.ItemEquipTable.Clear();
            target.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_STSE_FIRE_DR15), alwaysEquip: true, playEquipSounds: false);
            IEntityEffect fireDmgFx = CreateBoundEffect(player.EntityBehaviour, targetEffMgr, ElementTypes.Fire, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40, 1);
            IEntityEffect fireDotFx = CreateBoundEffect(player.EntityBehaviour, targetEffMgr, ElementTypes.Fire, CombatDomainKeys.SPELL_EFFECT_CONTINUOUS_DAMAGE_HEALTH, 40, 2);
            IEntityEffect fireParaFx = CreateBoundEffect(player.EntityBehaviour, targetEffMgr, ElementTypes.Fire, CombatDomainKeys.HIT_EFFECT_PARALYZE, 20, 2);
            int pctDr15 = CustomMaterialMagicHooks.OnSavingThrowSpellEffect(fireDmgFx, target);
            int pctDotDr15 = CustomMaterialMagicHooks.OnSavingThrowSpellEffect(fireDotFx, target);
            int savedWilForPara = target.Stats.GetPermanentStatValue(DFCareer.Stats.Willpower);
            DFCareer.Tolerance savedParaTol = target.Career.Paralysis;
            target.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 1);
            target.Career.Paralysis = DFCareer.Tolerance.CriticalWeakness;
            int pctNonHpUnderFireDr = 0;
            var paraSamplePcts = new List<int>(20);
            for (int t = 0; t != 20; t++)
            {
                int pct = CustomMaterialMagicHooks.OnSavingThrowSpellEffect(fireParaFx, target);
                paraSamplePcts.Add(pct);
                if (pct > pctNonHpUnderFireDr)
                    pctNonHpUnderFireDr = pct;
            }
            target.Career.Paralysis = savedParaTol;
            target.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, (short)savedWilForPara);

            // -15 Fire Vulnerability on 40-magnitude Fire Damage-Health -> ~138% (55 / 40)
            target.ItemEquipTable.Clear();
            target.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_STSE_FIRE_VULN15), alwaysEquip: true, playEquipSounds: false);
            int pctVuln15 = CustomMaterialMagicHooks.OnSavingThrowSpellEffect(fireDmgFx, target);

            // +500 Extreme Fire DR -> clamped cleanly at 0%
            target.ItemEquipTable.Clear();
            target.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_STSE_FIRE_EXTREME), alwaysEquip: true, playEquipSounds: false);
            int pctExtreme500 = CustomMaterialMagicHooks.OnSavingThrowSpellEffect(fireDmgFx, target);
            targetEffMgr.ClearSpellBundles();

            bool drScaleOk =
                pctDr15 >= 42 && pctDr15 <= 70 &&
                pctDotDr15 >= 42 && pctDotDr15 <= 70 &&
                pctNonHpUnderFireDr >= 80 &&
                pctVuln15 >= 115 && pctVuln15 <= 145 &&
                pctExtreme500 == 0;

            if (!drScaleOk)
            {
                DFCareer.Elements paraElem = FormulaHelper.GetElementType(fireParaFx);
                DFCareer.EffectFlags paraFlags = FormulaHelper.GetEffectFlags(fireParaFx);
                int paraMatBonus = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(target, paraElem, paraFlags);
                Debug.LogWarning($"[13J.2-Diag] HP DR% scaling failed: dr15={pctDr15}%, dotDr15={pctDotDr15}%, nonHp={pctNonHpUnderFireDr}%, vuln15={pctVuln15}%, ext500={pctExtreme500}%, paraElem={paraElem}, paraFlags={paraFlags}, paraMatBonus={paraMatBonus}, mmSaveActive={MightyMagickCompat.IsSavingThrowActive}, mmMult={MightyMagickCompat.SavingThrowMultiplier}, paraSamples=[{string.Join(",", paraSamplePcts)}]");
            }
            CustomSkillTestHarness.Assert(drScaleOk, $"13J.2: SavingThrowSpellEffect HP DR% scaling & clamping failed (dr15={pctDr15}%, dotDr15={pctDotDr15}%, nonHp={pctNonHpUnderFireDr}%, vuln15={pctVuln15}%, ext500={pctExtreme500}%)", ref passed, ref total, failures);
        }




        private static void VerifyLiveAssignBundleWithoutBypassAcrossDirections(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            int savedPlayerLevel = player.Level;
            DFCareer.Tolerance savedPlayerMagicTol = player.Career != null ? player.Career.Magic : DFCareer.Tolerance.Normal;
            EntityEffectManager playerEffMgr = player.EntityBehaviour.GetComponent<EntityEffectManager>();

            GameObject casterEnemyGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S13_13J_CasterEnemy", MobileTypes.Knight, 3000, new Vector3(1.5f, 0f, 3f), out DaggerfallEntityBehaviour casterEnemyBeh, out EnemyEntity casterEnemy);
            GameObject targetEnemyGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S13_13J_TargetEnemy", MobileTypes.Knight, 3000, new Vector3(0f, 0f, 3f), out _, out EnemyEntity targetEnemy);

            try
            {
                player.Level = Math.Max(player.Level, 5);
                casterEnemy.Level = 5;
                targetEnemy.Level = 5;
                LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(player, includeElements: true);
                LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(targetEnemy, includeElements: true);
                LiveCombatAssertionHelpers.SetUniformPermanentStats(player, 50);
                LiveCombatAssertionHelpers.SetUniformPermanentStats(targetEnemy, 50);

                EntityEffectManager targetEnemyEffMgr = targetEnemyGo.GetComponent<EntityEffectManager>();

                // Equip +100 Magic Immunity ward on TargetEnemy and Player
                targetEnemy.ItemEquipTable.Clear();
                targetEnemy.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_STSE_MAGIC_IMM), alwaysEquip: true, playEquipSounds: false);

                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                player.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, Suite13_MaterialCatalog.MAT_STSE_MAGIC_IMM), alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                // P -> E, E -> E, E -> P AssignBundle WITHOUT BypassSavingThrows
                bool p2eBlocked = AssignBundleWithoutBypassAndVerifyBlocked(player.EntityBehaviour, targetEnemy, targetEnemyEffMgr);
                bool e2eBlocked = AssignBundleWithoutBypassAndVerifyBlocked(casterEnemyBeh, targetEnemy, targetEnemyEffMgr);
                bool e2pBlocked = AssignBundleWithoutBypassAndVerifyBlocked(casterEnemyBeh, player, playerEffMgr);

                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                bool allDirsOk = p2eBlocked && e2eBlocked && e2pBlocked;
                if (!allDirsOk)
                    Debug.LogWarning($"[13J.3-Diag] Live AssignBundle without BypassSavingThrows failed: P->E={p2eBlocked}, E->E={e2eBlocked}, E->P={e2pBlocked}");

                CustomSkillTestHarness.Assert(allDirsOk, $"13J.3: Live AssignBundle without BypassSavingThrows failed (P->E={p2eBlocked}, E->E={e2eBlocked}, E->P={e2pBlocked})", ref passed, ref total, failures);
            }
            finally
            {
                if (player.Career != null)
                    player.Career.Magic = savedPlayerMagicTol;
                player.Level = savedPlayerLevel;
                player.IsParalyzed = false;
                player.IsSilenced = false;
                playerEffMgr?.CureAllAttributes();
                playerEffMgr?.ClearSpellBundles();
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                UnityEngine.Object.DestroyImmediate(casterEnemyGo);
                UnityEngine.Object.DestroyImmediate(targetEnemyGo);
            }
        }

        private static bool AssignBundleWithoutBypassAndVerifyBlocked(DaggerfallEntityBehaviour casterBeh, DaggerfallEntity targetEnt, EntityEffectManager targetEffMgr)
        {
            // DFU clamps +100 Magic SavingThrow at 95%, so verify across 16 trials (>= 11/16 blocks per effect)
            const int trials = 16;
            int silenceBlockedCount = 0;
            int drainBlockedCount = 0;
            for (int t = 0; t != trials; t++)
            {
                targetEnt.IsParalyzed = false;
                targetEnt.IsSilenced = false;
                targetEffMgr.CureAllAttributes();
                targetEffMgr.ClearSpellBundles();

                EntityEffectBundle silenceBundle = BuildSingleEffectBundle(casterBeh, ElementTypes.Magic, CombatDomainKeys.HIT_EFFECT_SILENCE, 20, 2);
                EntityEffectBundle drainBundle = BuildSingleEffectBundle(casterBeh, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_DRAIN_STRENGTH, 30, 2);
                targetEffMgr.AssignBundle(silenceBundle, AssignBundleFlags.None);
                targetEffMgr.AssignBundle(drainBundle, AssignBundleFlags.None);
                LiveCombatAssertionHelpers.FlushEffectManager(targetEffMgr, rounds: 1, secondsPerRound: 5);

                if (!targetEnt.IsSilenced)
                    silenceBlockedCount++;
                if (targetEnt.Stats.GetLiveStatValue(DFCareer.Stats.Strength) == 50)
                    drainBlockedCount++;
            }

            targetEnt.IsParalyzed = false;
            targetEnt.IsSilenced = false;
            targetEffMgr.CureAllAttributes();
            targetEffMgr.ClearSpellBundles();
            return silenceBlockedCount >= 11 && drainBlockedCount >= 11;
        }

        private static void VerifyMultiPieceStackingAndBreakageOnSpellEffects(PlayerEntity player, GameObject targetGo, EnemyEntity target, ref int passed, ref int total, List<string> failures)
        {
            target.Level = 5;

            LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(target, includeElements: true);

            DaggerfallUnityItem ppCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_STSE_STACK_PIECE);
            DaggerfallUnityItem ppHelm = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Helm, Suite13_MaterialCatalog.MAT_STSE_STACK_PIECE);
            DaggerfallUnityItem hiCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_STSE_HIGHEST_PIECE);
            DaggerfallUnityItem hiHelm = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Helm, Suite13_MaterialCatalog.MAT_STSE_HIGHEST_PIECE);

            EntityEffectManager targetEffMgr = targetGo.GetComponent<EntityEffectManager>();
            IEntityEffect magicDmg40 = CreateBoundEffect(player.EntityBehaviour, targetEffMgr, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40, 1);

            // PerPiece: 2 pieces x 10 Magic DR = 20 DR -> ~50%
            target.ItemEquipTable.Clear();
            target.ItemEquipTable.EquipItem(ppCuirass, alwaysEquip: true, playEquipSounds: false);
            target.ItemEquipTable.EquipItem(ppHelm, alwaysEquip: true, playEquipSounds: false);
            int pctPerPiece = CustomMaterialMagicHooks.OnSavingThrowSpellEffect(magicDmg40, target);

            // HighestOnly: max(10, 10) = 10 DR -> ~75%
            target.ItemEquipTable.Clear();
            target.ItemEquipTable.EquipItem(hiCuirass, alwaysEquip: true, playEquipSounds: false);
            target.ItemEquipTable.EquipItem(hiHelm, alwaysEquip: true, playEquipSounds: false);
            int pctHighest = CustomMaterialMagicHooks.OnSavingThrowSpellEffect(magicDmg40, target);

            // Broken piece (currentCondition = 0) contributes 0 DR -> ~75%
            target.ItemEquipTable.Clear();
            ppHelm.currentCondition = 0;
            target.ItemEquipTable.EquipItem(ppCuirass, alwaysEquip: true, playEquipSounds: false);
            target.ItemEquipTable.EquipItem(ppHelm, alwaysEquip: true, playEquipSounds: false);
            int pctBroken = CustomMaterialMagicHooks.OnSavingThrowSpellEffect(magicDmg40, target);
            ppHelm.currentCondition = ppHelm.maxCondition;
            targetEffMgr.ClearSpellBundles();

            bool stackOk = pctPerPiece >= 35 && pctPerPiece <= 60 && pctPerPiece < pctHighest && pctHighest >= 55 && pctHighest <= 85 && pctBroken >= 55 && pctBroken <= 85;
            if (!stackOk)
                Debug.LogWarning($"[13J.4-Diag] SavingThrowSpellEffect stacking/breakage failed: pp={pctPerPiece}%, hi={pctHighest}%, broken={pctBroken}%");


            CustomSkillTestHarness.Assert(stackOk, $"13J.4: SavingThrowSpellEffect PerPiece/HighestOnly/Broken check failed (pp={pctPerPiece}%, hi={pctHighest}%, broken={pctBroken}%)", ref passed, ref total, failures);
        }

        private static void VerifyUpstreamSavingThrowSpellEffectChaining(PlayerEntity player, GameObject targetGo, EnemyEntity target, ref int passed, ref int total, List<string> failures)
        {
            EntityEffectManager targetEffMgr = targetGo.GetComponent<EntityEffectManager>();


            Func<IEntityEffect, DaggerfallEntity, int> savedPrev = CustomMaterialMagicHooks.prevSavingThrowSpellEffect;
            int simulatedUpstreamReturn = 0;

            try
            {
                BattleOfWillsCompat.SetSelfTestOverrides(installed: false);
                MightyMagickCompat.SetSelfTestOverrides(installed: false);
                target.Level = 5;
                LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(target, includeElements: true);
                CustomMaterialMagicHooks.prevSavingThrowSpellEffect = (fx, tgt) => simulatedUpstreamReturn;

                IEntityEffect magicDmgFx = CreateBoundEffect(player.EntityBehaviour, targetEffMgr, ElementTypes.Magic, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 20, 1);

                // 1. Upstream returns 0 (nullified) -> CSF preserves 0 even with negative Fire/Magic vulnerability
                target.ItemEquipTable.Clear();
                target.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_STSE_FIRE_VULN15), alwaysEquip: true, playEquipSounds: false);
                simulatedUpstreamReturn = 0;
                int whenUpstreamZero = CustomMaterialMagicHooks.OnSavingThrowSpellEffect(magicDmgFx, target);
                // 2. Upstream returns 75 and equipped armor has 0 Magic save bonus -> CSF preserves upstream's 75%
                simulatedUpstreamReturn = 75;
                int whenMatBonusZero = CustomMaterialMagicHooks.OnSavingThrowSpellEffect(magicDmgFx, target);
                // 3. Upstream returns 100 and equipped armor has +100 Magic save -> CSF overrides to full saves (>= 30/40)
                target.ItemEquipTable.Clear();
                target.ItemEquipTable.EquipItem(LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite13_MaterialCatalog.MAT_STSE_MAGIC_IMM), alwaysEquip: true, playEquipSounds: false);
                simulatedUpstreamReturn = 100;
                const int overrideTrials = 40;
                int overrideFullSaves = CountFullEffectSaves(magicDmgFx, target, overrideTrials);
                bool chainOk = whenUpstreamZero == 0 && whenMatBonusZero == 75 && overrideFullSaves >= 30;
                if (!chainOk)
                    Debug.LogWarning($"[13J.5-Diag] Upstream chaining failed: up0={whenUpstreamZero}/0, mat0={whenMatBonusZero}/75, overrideSaves={overrideFullSaves}/{overrideTrials}");
                CustomSkillTestHarness.Assert(chainOk, $"13J.5: Upstream SavingThrowSpellEffect delegate chaining failed (up0={whenUpstreamZero}/0, mat0={whenMatBonusZero}/75, overrideSaves={overrideFullSaves}/{overrideTrials})", ref passed, ref total, failures);
            }
            finally
            {
                MightyMagickCompat.ClearSelfTestOverrides();
                BattleOfWillsCompat.ClearSelfTestOverrides();
                CustomMaterialMagicHooks.prevSavingThrowSpellEffect = savedPrev;
                targetEffMgr?.ClearSpellBundles();
            }
        }
        /// <summary>
        /// Evaluates <see cref="CustomMaterialMagicHooks.OnSavingThrowSpellEffect"/> across
        /// <paramref name="trials"/> rolls and counts full saves (return value <c>0</c>) under
        /// DFU's 95% saving-throw ceiling clamp.
        /// </summary>
        private static int CountFullEffectSaves(IEntityEffect effect, DaggerfallEntity target, int trials)
        {
            int fullSaves = 0;
            for (int t = 0; t != trials; t++)
            {
                if (CustomMaterialMagicHooks.OnSavingThrowSpellEffect(effect, target) == 0)
                    fullSaves++;
            }
            return fullSaves;
        }


        private static IEntityEffect CreateBoundEffect(DaggerfallEntityBehaviour casterBeh, EntityEffectManager targetEffMgr, ElementTypes elementType, string effectKey, int magnitude, int durationRounds)
        {
            targetEffMgr.ClearSpellBundles();
            EntityEffectBundle bundle = BuildSingleEffectBundle(casterBeh, elementType, effectKey, magnitude, durationRounds);
            targetEffMgr.AssignBundle(bundle, AssignBundleFlags.BypassSavingThrows);
            LiveEffectBundle[] bundles = targetEffMgr.EffectBundles;
            if (bundles != null)
            {
                for (int i = bundles.Length - 1; i >= 0; i--)
                {
                    if (bundles[i].bundleType == BundleTypes.Spell &&
                        string.Equals(bundles[i].name, CustomSkillTestConstants.LIVE_TEST_SPELL_NAME, StringComparison.Ordinal) &&
                        bundles[i].liveEffects != null && bundles[i].liveEffects.Count > 0)
                    {
                        return bundles[i].liveEffects[0];
                    }
                }
            }

            IEntityEffect fallbackEffect = GameManager.Instance.EntityEffectBroker.InstantiateEffect(bundle.Settings.Effects[0]);
            if (fallbackEffect != null)
            {
                fallbackEffect.ParentBundle = new LiveEffectBundle
                {
                    version = EntityEffectBroker.CurrentSpellVersion,
                    bundleType = BundleTypes.Spell,
                    targetType = TargetTypes.ByTouch,
                    elementType = elementType,
                    caster = casterBeh
                };
            }
            return fallbackEffect;
        }

        private static EntityEffectBundle BuildSingleEffectBundle(DaggerfallEntityBehaviour casterBeh, ElementTypes elementType, string effectKey, int magnitude, int durationRounds)
        {
            var settings = new EffectBundleSettings
            {
                Version = EntityEffectBroker.CurrentSpellVersion,
                Name = CustomSkillTestConstants.LIVE_TEST_SPELL_NAME,
                BundleType = BundleTypes.Spell,
                TargetType = TargetTypes.ByTouch,
                ElementType = elementType,
                Effects = new EffectEntry[]
                {
                    new EffectEntry(effectKey, new EffectSettings
                    {
                        MagnitudeBaseMin = magnitude,
                        MagnitudeBaseMax = magnitude,
                        MagnitudePlusMin = 0,
                        MagnitudePlusMax = 0,
                        MagnitudePerLevel = 1,
                        DurationBase = durationRounds,
                        DurationPlus = 0,
                        DurationPerLevel = 1,
                        ChanceBase = 100,
                        ChancePlus = 0,
                        ChancePerLevel = 1
                    })
                }
            };
            return new EntityEffectBundle(settings, casterBeh);
        }
    }
}