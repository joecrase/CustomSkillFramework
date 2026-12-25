using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Runs Section 9N of Suite 09, verifying compatibility with <c>SphincterVision Battle of Wills</c>
    /// (<c>BoW</c>) standalone and in <c>Hybrid (BoW + MightyMagick)</c> mode.
    /// </summary>
    internal static class Suite09_BattleOfWillsCompatTests
    {
        private const int WARD_FIRE_BONUS = 40;

        /// <summary>Executes all Section 9N checks (9N.1 through 9N.3).</summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
            {
                CustomSkillTestHarness.Assert(true, "[9N-Diag] Skipped (no active PlayerEntity).", ref passed, ref total, failures);
                return;
            }

            RegisterTestMaterials();
            DaggerfallUnityItem[] savedEquip = player.ItemEquipTable != null
                ? (DaggerfallUnityItem[])player.ItemEquipTable.EquipTable.Clone()
                : null;

            try
            {
                RunSection9N1_StandaloneBoWNullCasterAndMatSave(player, ref passed, ref total, failures);
                RunSection9N2_HybridMagnitudeEnduranceLuckAndTraits(player, ref passed, ref total, failures);
                RunSection9N3_HybridNonMagnitudeAndToggleOffFallback(player, ref passed, ref total, failures);
                RunSection9N4_StandaloneBoWHudBreakdownAndRollReconstruction(player, ref passed, ref total, failures);
            }
            finally
            {
                BattleOfWillsCompat.ClearSelfTestOverrides();
                MightyMagickCompat.ClearSelfTestOverrides();
                CombatMagicTelemetryTracker.ResetLastSpellSaveForTest();
                if (savedEquip != null && player.ItemEquipTable != null)
                {
                    Array.Copy(savedEquip, player.ItemEquipTable.EquipTable, savedEquip.Length);
                    CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                }
                CustomMaterialRegistry.UnregisterMaterial(CustomSkillTestConstants.BOW_TEST_WARD_MAT);
            }
        }

        private static void RunSection9N1_StandaloneBoWNullCasterAndMatSave(
            PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            int receivedMod = -999;
            bool casterWasNull = false;
            BattleOfWillsCompat.SetSelfTestOverrides(
                installed: true,
                svDelegate: (elem, flags, targ, caster, mod) =>
                {
                    casterWasNull = caster == null;
                    receivedMod = mod;
                    return 35;
                });
            // Simulate MightyMagick installed with SavingThrowModule disabled -> Standalone BoW must still run
            MightyMagickCompat.SetSelfTestOverrides(installed: true, savingThrowEnabled: false);

            if (player.ItemEquipTable != null)
            {
                Array.Clear(player.ItemEquipTable.EquipTable, 0, player.ItemEquipTable.EquipTable.Length);
                DaggerfallUnityItem wardArmor = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Steel);
                CustomMaterialRegistry.ApplyMaterial(wardArmor, CustomSkillTestConstants.BOW_TEST_WARD_MAT);
                player.ItemEquipTable.EquipItem(wardArmor, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            }

            var fireEffect = new DamageHealth
            {
                ParentBundle = new LiveEffectBundle { elementType = ElementTypes.Fire, caster = null },
                Settings = BaseEntityEffect.DefaultEffectSettings()
            };

            bool threwNullRef = false;
            int pct = -1;
            try
            {
                pct = CustomMaterialMagicHooks.OnSavingThrowSpellEffect(fireEffect, player);
            }
            catch (NullReferenceException)
            {
                threwNullRef = true;
            }

            LastSpellSaveSnapshot snap = CombatMagicTelemetryTracker.LastSpellSave;
            bool ok = !threwNullRef && casterWasNull && receivedMod == WARD_FIRE_BONUS && pct == 35 &&
                snap.HasSnapshot && snap.HandlerLabel.Contains(ModCompatKeys.LABEL_BOW);

            if (!ok)
                Debug.LogWarning($"[9N.1-Diag] Standalone BoW check failed: threw={threwNullRef}, nullCaster={casterWasNull}, mod={receivedMod}/{WARD_FIRE_BONUS}, pct={pct}/35, handler='{snap.HandlerLabel}'.");

            CustomSkillTestHarness.Assert(ok,
                "9N.1: Standalone BoW null-caster guard, MM-disabled gate, or MatSave injection failed", ref passed, ref total, failures);
        }

        private static void RunSection9N2_HybridMagnitudeEnduranceLuckAndTraits(
            PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            var enemyGo = new GameObject("CSF_Suite09_BoWHybridEnemy");
            int savedWil = player.Stats.GetPermanentStatValue(DFCareer.Stats.Willpower);
            int savedLck = player.Stats.GetPermanentStatValue(DFCareer.Stats.Luck);
            int[] savedMods = CaptureStatMods(player.Stats);
            DFCareer.AttackModifier savedUndeadMod = player.Career.UndeadAttackModifier;

            try
            {
                BattleOfWillsCompat.SetSelfTestOverrides(installed: true, hybridEnabled: true);
                MightyMagickCompat.SetSelfTestOverrides(installed: true, savingThrowEnabled: true, savingThrowMultiplier: 1.0f);

                player.Stats.AssignMods(new int[DaggerfallStats.Count], new int[DaggerfallStats.Count]);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 70);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 70);
                player.Career.UndeadAttackModifier = DFCareer.AttackModifier.Bonus;

                var enemyBeh = enemyGo.AddComponent<DaggerfallEntityBehaviour>();
                enemyBeh.enabled = false;
                var zombie = new EnemyEntity(enemyBeh);
                enemyBeh.Entity = zombie;
                MobileEnemy zombieTemplate = FindMobileEnemyTemplate(MobileTypes.Zombie);
                zombieTemplate.Level = 5;
                zombieTemplate.LootTableKey = string.Empty;
                zombie.SetEnemyCareer(zombieTemplate, EntityTypes.EnemyMonster);
                zombie.Level = 5;
                if (zombie.ItemEquipTable != null)
                    Array.Clear(zombie.ItemEquipTable.EquipTable, 0, zombie.ItemEquipTable.EquipTable.Length);
                zombie.Stats.SetDefaults();
                zombie.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 30);
                zombie.Stats.SetPermanentStatValue(DFCareer.Stats.Endurance, 80);
                zombie.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 50);

                // Caster: WIL 70 (+20), LCK 70 (+2); Target Zombie (Undead, Lvl 5): WIL 30, END 80 (-30 vs Poison), LCK 50 (0)
                // Caster Bonus vs Undead (-25% resistance => 125% base dmg).
                // Poison statFactor = 100 + 20 (Caster WIL) - 30 (Target END) + 2 (Luck) = 92%.
                // Expected Hybrid % = Round(125 * 92 / 100) = 115%.
                var poisonDrain = new DrainStrength
                {
                    ParentBundle = new LiveEffectBundle { elementType = ElementTypes.Poison, caster = player.EntityBehaviour },
                    Settings = BaseEntityEffect.DefaultEffectSettings()
                };

                int hybridPct = CustomMaterialMagicHooks.OnSavingThrowSpellEffect(poisonDrain, zombie);
                LastSpellSaveSnapshot snap = CombatMagicTelemetryTracker.LastSpellSave;
                var hudLines = new List<string>();
                CombatMagicHudFormatter.AppendSpellSaveBreakdownLines(hudLines, snap);
                string joinedHud = string.Join(" | ", hudLines);

                var scaledDeltaSnap = snap;
                scaledDeltaSnap.EnemyTraitResistance = 0;
                scaledDeltaSnap.MaterialSaveBonus = 40;
                scaledDeltaSnap.UpstreamPercent = 72;
                scaledDeltaSnap.PostMatSavePercent = 43;
                var scaledDeltaLines = new List<string>();
                CombatMagicHudFormatter.AppendSpellSaveBreakdownLines(scaledDeltaLines, scaledDeltaSnap);
                string joinedScaledDeltaHud = string.Join(" | ", scaledDeltaLines);

                bool ok = hybridPct == 115 && snap.HasHybridBoWBreakdown && snap.UsesTargetEndurance &&
                    snap.TargetDefenseStatValue == 80 && snap.LuckDifferential == 2 &&
                    snap.EnemyTraitResistance == -25 &&
                    joinedHud.Contains("Target End") && joinedHud.Contains("Bonus -25% (x125%)") &&
                    joinedScaledDeltaHud.Contains("MatSave +40% (x60%)");

                if (!ok)
                    Debug.LogWarning($"[9N.2-Diag] Hybrid magnitude check failed: pct={hybridPct}/115, hasHybrid={snap.HasHybridBoWBreakdown}, useEnd={snap.UsesTargetEndurance}, casterWil={player.Stats.LiveWillpower}/70, casterLck={player.Stats.LiveLuck}/70, defStat={snap.TargetDefenseStatValue}/80, targetLck={zombie.Stats.LiveLuck}/50, luck={snap.LuckDifferential}/2, enemyGroup={zombie.GetEnemyGroup()}, undeadMod={player.Career.UndeadAttackModifier}, trait={snap.EnemyTraitResistance}/-25, hud='{joinedHud}'.");

                CustomSkillTestHarness.Assert(ok,
                    "9N.2: Hybrid BoW+MM Endurance substitution, Luck diff, or Bonus/Phobia trait math failed", ref passed, ref total, failures);
            }
            finally
            {
                player.Stats.AssignMods(savedMods, new int[DaggerfallStats.Count]);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, savedWil);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, savedLck);
                player.Career.UndeadAttackModifier = savedUndeadMod;
                UnityEngine.Object.DestroyImmediate(enemyGo);
            }
        }


        private static void RunSection9N3_HybridNonMagnitudeAndToggleOffFallback(
            PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            bool bowSvCalled = false;
            BattleOfWillsCompat.SetSelfTestOverrides(
                installed: true,
                hybridEnabled: true,
                svDelegate: (elem, flags, targ, caster, mod) =>
                {
                    bowSvCalled = true;
                    return 42;
                });
            MightyMagickCompat.SetSelfTestOverrides(installed: true, savingThrowEnabled: true);
            var paralyze = new Paralyze
            {
                ParentBundle = new LiveEffectBundle { elementType = ElementTypes.Magic, caster = player.EntityBehaviour },
                Settings = BaseEntityEffect.DefaultEffectSettings()
            };
            int hybridNonMagPct = CustomMaterialMagicHooks.OnSavingThrowSpellEffect(paralyze, player);
            // Now disable Hybrid toggle while MM SavingThrow is active -> BoW direct pipeline yields to MM/chained delegate
            bowSvCalled = false;
            BattleOfWillsCompat.SetSelfTestOverrides(
            installed: true,
            hybridEnabled: false,
            svDelegate: (elem, flags, targ, caster, mod) =>
            {
                bowSvCalled = true;
                return 42;
            });
            var savedPrev = CustomMaterialMagicHooks.prevSavingThrowSpellEffect;
            bool chainedCalled = false;
            int chainedPct = -1;
            try
            {
                CustomMaterialMagicHooks.prevSavingThrowSpellEffect = (fx, tgt) =>
                {
                    chainedCalled = true;
                    return 88;
                };
                chainedPct = CustomMaterialMagicHooks.OnSavingThrowSpellEffect(paralyze, player);
            }
            finally
            {
                CustomMaterialMagicHooks.prevSavingThrowSpellEffect = savedPrev;
            }
            bool ok = hybridNonMagPct == 42 && !bowSvCalled && chainedCalled && chainedPct == 88;
            if (!ok)
                Debug.LogWarning($"[9N.3-Diag] Hybrid non-magnitude / toggle-off check failed: hybridPct={hybridNonMagPct}/42, bowCalledOnToggleOff={bowSvCalled}, chainedCalled={chainedCalled}, chainedPct={chainedPct}/88.");
            CustomSkillTestHarness.Assert(ok,
                "9N.3: Hybrid non-magnitude BoW routing or EnableBoWMightyMagickHybrid=false fallback failed", ref passed, ref total, failures);
        }

        private static void RunSection9N4_StandaloneBoWHudBreakdownAndRollReconstruction(
            PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            var enemyGo = new GameObject("CSF_Suite09_BoWHudEnemy");
            int savedWil = player.Stats.GetPermanentStatValue(DFCareer.Stats.Willpower);
            int savedLck = player.Stats.GetPermanentStatValue(DFCareer.Stats.Luck);
            int[] savedMods = CaptureStatMods(player.Stats);
            DFCareer.AttackModifier savedUndeadMod = player.Career.UndeadAttackModifier;

            try
            {
                // Return 66% partial save from BoW svSavingThrow
                BattleOfWillsCompat.SetSelfTestOverrides(
                    installed: true,
                    svDelegate: (elem, flags, targ, caster, mod) => 66);
                MightyMagickCompat.SetSelfTestOverrides(installed: false);

                player.Stats.AssignMods(new int[DaggerfallStats.Count], new int[DaggerfallStats.Count]);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 70);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 60);
                player.Career.UndeadAttackModifier = DFCareer.AttackModifier.Phobia;

                var enemyBeh = enemyGo.AddComponent<DaggerfallEntityBehaviour>();
                enemyBeh.enabled = false;
                var zombie = new EnemyEntity(enemyBeh);
                enemyBeh.Entity = zombie;
                MobileEnemy zombieTemplate = FindMobileEnemyTemplate(MobileTypes.Zombie);
                zombieTemplate.Level = 4;
                zombieTemplate.LootTableKey = string.Empty;
                zombie.SetEnemyCareer(zombieTemplate, EntityTypes.EnemyMonster);
                zombie.Level = 4;
                if (zombie.ItemEquipTable != null)
                    Array.Clear(zombie.ItemEquipTable.EquipTable, 0, zombie.ItemEquipTable.EquipTable.Length);
                zombie.Stats.SetDefaults();
                zombie.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, 50);
                zombie.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 50);

                // Caster: WIL 70, LCK 60; Zombie (Undead, Lvl 4): WIL 50, LCK 50; Caster Phobia vs Undead (+28)
                // BoW threshold = 50 (Base) + 0 (Target WIL 50) - 10 (Opposed WIL) - 1 (Luck) + 28 (Phobia) = 67%
                // Returned 66% partial save => implied roll = 67 - (100 - 66)/2 = 50
                var drainEffect = new DrainStrength
                {
                    ParentBundle = new LiveEffectBundle { elementType = ElementTypes.Fire, caster = player.EntityBehaviour },
                    Settings = BaseEntityEffect.DefaultEffectSettings()
                };

                int expectedSelfMod = zombie.MagicResist;
                int expectedThreshold = Mathf.Clamp(50 + expectedSelfMod - 10 - 1 + 28, 5, 95);
                int expectedImpliedRoll = expectedThreshold - ((100 - 66) / 2);
                string expectedSelfModText = expectedSelfMod.ToString("+#;-#;+0");

                int pct = CustomMaterialMagicHooks.OnSavingThrowSpellEffect(drainEffect, zombie);
                LastSpellSaveSnapshot snap = CombatMagicTelemetryTracker.LastSpellSave;
                var hudLines = new List<string>();
                CombatMagicHudFormatter.AppendSpellSaveBreakdownLines(hudLines, snap);
                string joinedHud = string.Join(" | ", hudLines);

                bool ok = pct == 66 && snap.BoWBreakdown.HasBoWBreakdown &&
                    snap.BoWBreakdown.ClampedThreshold == expectedThreshold &&
                    snap.BoWBreakdown.EnemyTraitMod == 28 &&
                    joinedHud.Contains($"Stat [BoW]: TargetWil 50 ({expectedSelfModText}) | Opposed Wil vs Wil (50 - 70)/2 (-10) | Luck (50 - 60)/10 (-1)") &&
                    joinedHud.Contains("Phobia +28") &&
                    joinedHud.Contains($"Save Threshold: <b>{expectedThreshold}%</b>") &&
                    joinedHud.Contains($"Roll ~<b>{expectedImpliedRoll}</b> vs {expectedThreshold}");

                string diag = $"pct={pct}/66, hasBoW={snap.BoWBreakdown.HasBoWBreakdown}, selfMod={snap.BoWBreakdown.TargetStatSelfMod}/{expectedSelfMod}, thresh={snap.BoWBreakdown.ClampedThreshold}/{expectedThreshold}, trait={snap.BoWBreakdown.EnemyTraitMod}/28, hud='{joinedHud}'";
                if (!ok)
                    Debug.LogWarning($"[9N.4-Diag] Standalone BoW HUD breakdown failed: {diag}");

                CustomSkillTestHarness.Assert(ok,
                    $"9N.4: Standalone BoW HUD factor breakdown or partial-save roll reconstruction failed ({diag})", ref passed, ref total, failures);
            }
            finally
            {
                player.Stats.AssignMods(savedMods, new int[DaggerfallStats.Count]);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, savedWil);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, savedLck);
                player.Career.UndeadAttackModifier = savedUndeadMod;
                UnityEngine.Object.DestroyImmediate(enemyGo);
            }
        }

        private static MobileEnemy FindMobileEnemyTemplate(MobileTypes mobileType)
        {
            for (int i = 0; i < EnemyBasics.Enemies.Length; i++)
            {
                if (EnemyBasics.Enemies[i].ID == (int)mobileType)
                    return EnemyBasics.Enemies[i];
            }

            return new MobileEnemy { ID = (int)mobileType };
        }

        private static int[] CaptureStatMods(DaggerfallStats stats)
        {
            var mods = new int[DaggerfallStats.Count];
            for (int i = 0; i < DaggerfallStats.Count; i++)
                mods[i] = stats.GetLiveStatValue(i) - stats.GetPermanentStatValue(i);
            return mods;
        }


        private static void RegisterTestMaterials()

        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.BOW_TEST_WARD_MAT,
                DisplayName = "BoW Test Ward",
                SavingThrowModifiers = new Dictionary<string, int>
{
{ CombatDomainKeys.ELEMENT_FIRE, WARD_FIRE_BONUS }
}
            });
        }
    }
}