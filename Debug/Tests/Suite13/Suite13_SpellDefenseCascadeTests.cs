using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 13K (Part 2): Multi-effect hybrid bundle cascades, partial 50% roll fall-throughs,
    /// full 4-layer cascades, AoE target types, and <c>E -&gt; P</c> / <c>P -&gt; E</c> symmetry.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 13K.5   | Hybrid bundle [Damage-Health + Silence] on L1+L2      | L1 absorbs Damage-Health; Silence reflects bundle
    /// 13K.6   | Partial 50% L2/L3 rolls falling through to L3/L4      | Reflected/resisted intercept; remainder hits L3/L4
    /// 13K.7   | Full 4-layer cascade (L1 full MP -&gt; L2 50% -&gt; L3 50%) | L1 skips, L2/L3 gate ~50% each, remainder hits L4
    /// 13K.8   | E -&gt; P 5-element symmetry, AoE &amp; self-AoE guard       | Player L1-L4 matches Enemy; self-AoE skips L2 bounce
    /// </code>
    /// </remarks>
    internal static class Suite13_SpellDefenseCascadeTests
    {
        internal static void Run(
            PlayerEntity player,
            DaggerfallEntityBehaviour atkBeh, EnemyEntity atkEnt, EntityEffectManager atkMgr,
            DaggerfallEntityBehaviour defBeh, EnemyEntity defEnt, EntityEffectManager defMgr,
            ref int passed, ref int total, List<string> failures)
        {
            VerifyHybridMultiEffectBundle(atkBeh, atkEnt, atkMgr, defBeh, defEnt, defMgr, ref passed, ref total, failures);
            VerifyPartialRollFallThroughs(atkBeh, atkEnt, atkMgr, defBeh, defEnt, defMgr, ref passed, ref total, failures);
            VerifyFullFourLayerCascade(atkBeh, atkEnt, atkMgr, defBeh, defEnt, defMgr, ref passed, ref total, failures);
            VerifyDirectionSymmetryAndAoe(player, atkBeh, atkEnt, atkMgr, defBeh, defEnt, defMgr, ref passed, ref total, failures);
        }

        private static void VerifyHybridMultiEffectBundle(
            DaggerfallEntityBehaviour atkBeh, EnemyEntity atkEnt, EntityEffectManager atkMgr,
            DaggerfallEntityBehaviour defBeh, EnemyEntity defEnt, EntityEffectManager defMgr,
            ref int passed, ref int total, List<string> failures)
        {
            var failed = new List<string>();
            LiveCombatAssertionHelpers.ResetCombatantForOnHit(atkEnt, atkMgr, 1000);
            Suite13_SpellDefenseOrderTests.ResetDefenderWithBuffs(defEnt, defMgr, 500, 100, absorbChance: 100, reflectChance: 100);

            var dmgSettings = new EffectSettings { MagnitudeBaseMin = 40, MagnitudeBaseMax = 40, MagnitudePerLevel = 1, ChanceBase = 100, ChancePerLevel = 1 };
            var silSettings = new EffectSettings { MagnitudeBaseMin = 20, MagnitudeBaseMax = 20, MagnitudePerLevel = 1, DurationBase = 2, DurationPerLevel = 1, ChanceBase = 100, ChancePerLevel = 1 };
            var bundleSettings = new EffectBundleSettings
            {
                Version = EntityEffectBroker.CurrentSpellVersion,
                Name = CustomSkillTestConstants.LIVE_TEST_SPELL_NAME,
                BundleType = BundleTypes.Spell,
                TargetType = TargetTypes.SingleTargetAtRange,
                ElementType = ElementTypes.Shock,
                Effects = new EffectEntry[]
                {
                    new EffectEntry(CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, dmgSettings),
                    new EffectEntry(CombatDomainKeys.HIT_EFFECT_SILENCE, silSettings)
                }
            };
            defMgr.AssignBundle(new EntityEffectBundle(bundleSettings, atkBeh), AssignBundleFlags.BypassChance);
            defMgr.SendMessage("DoConstantEffects");
            atkMgr.SendMessage("DoConstantEffects");

            if (defEnt.CurrentMagicka <= 100 || defEnt.CurrentHealth != 1000)
                failed.Add($"defenderState:mp={defEnt.CurrentMagicka}/100,hp={defEnt.CurrentHealth}/1000");
            if (atkEnt.CurrentHealth >= 1000 || !atkEnt.IsSilenced)
                failed.Add($"reflectedCasterState:hp={atkEnt.CurrentHealth}/<1000,sil={atkEnt.IsSilenced}");


            if (failed.Count != 0)
                UnityEngine.Debug.LogWarning($"[13K.5-Diag] Hybrid multi-effect bundle failed: [{string.Join(", ", failed)}]");
            CustomSkillTestHarness.Assert(failed.Count == 0, $"13K.5: Hybrid multi-effect bundle (L1 absorb + L2 reflect) failed: [{string.Join(", ", failed)}]", ref passed, ref total, failures);
        }

        private static void VerifyPartialRollFallThroughs(
            DaggerfallEntityBehaviour atkBeh, EnemyEntity atkEnt, EntityEffectManager atkMgr,
            DaggerfallEntityBehaviour defBeh, EnemyEntity defEnt, EntityEffectManager defMgr,
            ref int passed, ref int total, List<string> failures)
        {
            var failed = new List<string>();
            try
            {
                Suite13_SpellDefenseOrderTests.EquipEnemyArmor(defEnt, Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_DR_WARD);
                int passAReflect = 0;
                for (int t = 0; t != 40; t++)
                {
                    LiveCombatAssertionHelpers.ResetCombatantForOnHit(atkEnt, atkMgr, 1000);
                    Suite13_SpellDefenseOrderTests.ResetDefenderWithBuffs(defEnt, defMgr, 500, 100, reflectChance: 50);
                    Suite13_SpellDefenseOrderTests.CastSpellForDefenseOrder(atkBeh, defBeh, TargetTypes.SingleTargetAtRange, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                    int atkLoss = 1000 - atkEnt.CurrentHealth;
                    int defLoss = 1000 - defEnt.CurrentHealth;
                    if (atkLoss > 0 && defLoss == 0) passAReflect++;
                    else if (atkLoss != 0 || defLoss < 15 || defLoss > 30) failed.Add($"passA_t{t}:atkLoss={atkLoss},defLoss={defLoss}/15..30");
                }
                if (passAReflect < 8 || passAReflect > 32) failed.Add($"passAReflectCount={passAReflect}/8..32");

                Suite13_SpellDefenseOrderTests.EquipEnemyArmor(defEnt, Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_VULN);
                int passBReflect = 0;
                for (int t = 0; t != 40; t++)
                {
                    LiveCombatAssertionHelpers.ResetCombatantForOnHit(atkEnt, atkMgr, 1000);
                    Suite13_SpellDefenseOrderTests.ResetDefenderWithBuffs(defEnt, defMgr, 500, 100, reflectChance: 50);
                    Suite13_SpellDefenseOrderTests.CastSpellForDefenseOrder(atkBeh, defBeh, TargetTypes.SingleTargetAtRange, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                    int atkLoss = 1000 - atkEnt.CurrentHealth;
                    int defLoss = 1000 - defEnt.CurrentHealth;
                    if (atkLoss > 0 && defLoss == 0) passBReflect++;
                    else if (atkLoss != 0 || defLoss < 45 || defLoss > 60) failed.Add($"passB_t{t}:atkLoss={atkLoss},defLoss={defLoss}/45..60");
                }
                if (passBReflect < 8 || passBReflect > 32) failed.Add($"passBReflectCount={passBReflect}/8..32");

                int passCReflect = 0;
                for (int t = 0; t != 40; t++)
                {
                    LiveCombatAssertionHelpers.ResetCombatantForOnHit(atkEnt, atkMgr, 1000);
                    Suite13_SpellDefenseOrderTests.ResetDefenderWithBuffs(defEnt, defMgr, 500, 100, reflectChance: 50, resistChance: 100);
                    Suite13_SpellDefenseOrderTests.CastSpellForDefenseOrder(atkBeh, defBeh, TargetTypes.SingleTargetAtRange, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                    if (atkEnt.CurrentHealth < 1000) passCReflect++;
                    if (defEnt.CurrentHealth != 1000) failed.Add($"passC_t{t}:defHp={defEnt.CurrentHealth}/1000");
                }
                if (passCReflect < 8 || passCReflect > 32) failed.Add($"passCReflectCount={passCReflect}/8..32");

                int passDResist = 0;
                for (int t = 0; t != 40; t++)
                {
                    Suite13_SpellDefenseOrderTests.ResetDefenderWithBuffs(defEnt, defMgr, 500, 100, resistChance: 50);
                    Suite13_SpellDefenseOrderTests.CastSpellForDefenseOrder(atkBeh, defBeh, TargetTypes.ByTouch, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                    int defLoss = 1000 - defEnt.CurrentHealth;
                    if (defLoss == 0) passDResist++;
                    else if (defLoss < 45 || defLoss > 60) failed.Add($"passD_t{t}:defLoss={defLoss}/45..60");
                }
                if (passDResist < 8 || passDResist > 32) failed.Add($"passDResistCount={passDResist}/8..32");
            }
            finally
            {
                defEnt.ItemEquipTable.Clear();
            }

            if (failed.Count != 0)
                UnityEngine.Debug.LogWarning($"[13K.6-Diag] Partial 50% roll fall-throughs failed: [{string.Join(", ", failed)}]");
            CustomSkillTestHarness.Assert(failed.Count == 0, $"13K.6: Partial 50% roll fall-throughs (L2/L3 -> L3/L4) failed: [{string.Join(", ", failed)}]", ref passed, ref total, failures);
        }
        private static void VerifyFullFourLayerCascade(
            DaggerfallEntityBehaviour atkBeh, EnemyEntity atkEnt, EntityEffectManager atkMgr,
            DaggerfallEntityBehaviour defBeh, EnemyEntity defEnt, EntityEffectManager defMgr,
            ref int passed, ref int total, List<string> failures)
        {
            var failed = new List<string>();
            int reflectCount = 0;
            int resistCount = 0;
            int layer4HitCount = 0;
            try
            {
                Suite13_SpellDefenseOrderTests.EquipEnemyArmor(defEnt, Suite13_MaterialCatalog.MAT_SDO_MIXED_POS_NEG);
                for (int t = 0; t != 60; t++)
                {
                    LiveCombatAssertionHelpers.ResetCombatantForOnHit(atkEnt, atkMgr, 1000);
                    Suite13_SpellDefenseOrderTests.ResetDefenderWithBuffs(defEnt, defMgr, 500, 500, absorbChance: 100, reflectChance: 50, resistChance: 50);
                    Suite13_SpellDefenseOrderTests.CastSpellForDefenseOrder(atkBeh, defBeh, TargetTypes.SingleTargetAtRange, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                    int atkLoss = 1000 - atkEnt.CurrentHealth;
                    int defLoss = 1000 - defEnt.CurrentHealth;
                    if (defEnt.CurrentMagicka != 500) failed.Add($"t{t}:mpChanged={defEnt.CurrentMagicka}");
                    if (atkLoss > 0 && defLoss == 0) reflectCount++;
                    else if (atkLoss == 0 && defLoss == 0) resistCount++;
                    else if (atkLoss == 0 && defLoss >= 45 && defLoss <= 60) layer4HitCount++;
                    else failed.Add($"t{t}:unexpectedOutcome(atkLoss={atkLoss},defLoss={defLoss})");
                }
                if (reflectCount < 12 || resistCount < 5 || layer4HitCount < 5)
                    failed.Add($"cascadeDistribution(reflect={reflectCount},resist={resistCount},l4={layer4HitCount}/60)");
            }
            finally
            {
                defEnt.ItemEquipTable.Clear();
            }

            if (failed.Count != 0)
                UnityEngine.Debug.LogWarning($"[13K.7-Diag] Full 4-layer cascade failed: [{string.Join(", ", failed)}]");
            CustomSkillTestHarness.Assert(failed.Count == 0, $"13K.7: Full 4-layer cascade (L1 full MP -> L2 50% -> L3 50% -> L4) failed: [{string.Join(", ", failed)}]", ref passed, ref total, failures);
        }

        private static void VerifyDirectionSymmetryAndAoe(
            PlayerEntity player,
            DaggerfallEntityBehaviour atkBeh, EnemyEntity atkEnt, EntityEffectManager atkMgr,
            DaggerfallEntityBehaviour defBeh, EnemyEntity defEnt, EntityEffectManager defMgr,
            ref int passed, ref int total, List<string> failures)
        {
            var failed = new List<string>();
            DaggerfallEntityBehaviour playerBeh = player.EntityBehaviour;
            EntityEffectManager playerMgr = playerBeh.GetComponent<EntityEffectManager>();
            int savedInt = player.Stats.GetPermanentStatValue(DFCareer.Stats.Intelligence);
            int savedWill = player.Stats.GetPermanentStatValue(DFCareer.Stats.Willpower);
            int savedLuck = player.Stats.GetPermanentStatValue(DFCareer.Stats.Luck);
            float savedSpMult = player.Career.SpellPointMultiplierValue;
            DFCareer.Tolerance[] savedTolerances = { player.Career.Magic, player.Career.Fire, player.Career.Frost, player.Career.Shock, player.Career.Poison };
            try
            {
                LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(player, includeElements: true);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Intelligence, 100);
                player.Career.SpellPointMultiplierValue = 10.0f;
                DaggerfallUnityItem playerVuln = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_VULN);
                player.ItemEquipTable.Clear();
                player.ItemEquipTable.EquipItem(playerVuln, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                for (int i = 0; i != CombatDomainKeys.ALL_FIVE_SPELL_ELEMENTS.Length; i++)
                {
                    ElementTypes elem = CombatDomainKeys.ALL_FIVE_SPELL_ELEMENTS[i];
                    LiveCombatAssertionHelpers.ResetCombatantForOnHit(atkEnt, atkMgr, 1000);
                    Suite13_SpellDefenseOrderTests.ResetDefenderWithBuffs(player, playerMgr, 500, 100, absorbChance: 100, reflectChance: 100, resistChance: 100);
                    player.CurrentMagicka = 100;
                    Suite13_SpellDefenseOrderTests.CastSpellForDefenseOrder(atkBeh, playerBeh, TargetTypes.SingleTargetAtRange, elem, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                    if (player.CurrentHealth != 1000 || atkEnt.CurrentHealth != 1000 || player.CurrentMagicka <= 100)
                        failed.Add($"eToP_L1Wins({elem}):pHp={player.CurrentHealth},eHp={atkEnt.CurrentHealth},pMp={player.CurrentMagicka}");

                    LiveCombatAssertionHelpers.ResetCombatantForOnHit(atkEnt, atkMgr, 1000);
                    Suite13_SpellDefenseOrderTests.ResetDefenderWithBuffs(player, playerMgr, 500, 500, reflectChance: 100);
                    player.CurrentMagicka = player.MaxMagicka;
                    Suite13_SpellDefenseOrderTests.CastSpellForDefenseOrder(atkBeh, playerBeh, TargetTypes.SingleTargetAtRange, elem, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                    int enemyReflectLoss = 1000 - atkEnt.CurrentHealth;
                    if (player.CurrentHealth != 1000 || enemyReflectLoss < 30 || enemyReflectLoss > 40)
                        failed.Add($"eToP_L2Reflect({elem}):pHp={player.CurrentHealth},eLoss={enemyReflectLoss}/30..40");

                    Suite13_SpellDefenseOrderTests.ResetDefenderWithBuffs(player, playerMgr, 500, 100);
                    player.CurrentMagicka = 100;
                    Suite13_SpellDefenseOrderTests.CastSpellForDefenseOrder(atkBeh, playerBeh, TargetTypes.ByTouch, elem, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                    int playerVulnLoss = 1000 - player.CurrentHealth;
                    if (playerVulnLoss < 45 || playerVulnLoss > 60)
                        failed.Add($"eToP_L4Vuln({elem}):pLoss={playerVulnLoss}/45..60");
                }

                Suite13_SpellDefenseOrderTests.EquipEnemyArmor(defEnt, Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_VULN);
                Suite13_SpellDefenseOrderTests.ResetDefenderWithBuffs(atkEnt, atkMgr, 500, 100, absorbChance: 100);
                Suite13_SpellDefenseOrderTests.ResetDefenderWithBuffs(defEnt, defMgr, 500, 100);
                Suite13_SpellDefenseOrderTests.CastSpellForDefenseOrder(playerBeh, atkBeh, TargetTypes.AreaAtRange, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                Suite13_SpellDefenseOrderTests.CastSpellForDefenseOrder(playerBeh, defBeh, TargetTypes.AreaAtRange, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                int defBShockLoss = 1000 - defEnt.CurrentHealth;
                if (atkEnt.CurrentHealth != 1000 || atkEnt.CurrentMagicka <= 100 || defBShockLoss < 45 || defBShockLoss > 60)
                    failed.Add($"aoeSplitTargets:atkHp={atkEnt.CurrentHealth},atkMp={atkEnt.CurrentMagicka},defBLoss={defBShockLoss}/45..60");

                Suite13_SpellDefenseOrderTests.ResetDefenderWithBuffs(atkEnt, atkMgr, 500, 100, reflectChance: 100, resistChance: 100);
                Suite13_SpellDefenseOrderTests.CastSpellForDefenseOrder(atkBeh, atkBeh, TargetTypes.AreaAtRange, ElementTypes.Shock, CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, 40);
                if (atkEnt.CurrentHealth != 1000)
                    failed.Add($"selfAoeNoBounce:atkHp={atkEnt.CurrentHealth}/1000");
            }
            finally
            {
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                defEnt.ItemEquipTable.Clear();
                player.Career.SpellPointMultiplierValue = savedSpMult;
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Intelligence, savedInt);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Willpower, savedWill);
                player.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, savedLuck);
                player.Career.Magic = savedTolerances[0];
                player.Career.Fire = savedTolerances[1];
                player.Career.Frost = savedTolerances[2];
                player.Career.Shock = savedTolerances[3];
                player.Career.Poison = savedTolerances[4];
            }

            if (failed.Count != 0)
                UnityEngine.Debug.LogWarning($"[13K.8-Diag] Direction symmetry & AoE failed: [{string.Join(", ", failed)}]");
            CustomSkillTestHarness.Assert(failed.Count == 0, $"13K.8: E->P 5-element symmetry, AoE & self-AoE guard failed: [{string.Join(", ", failed)}]", ref passed, ref total, failures);
        }
    }
}
