using System;
using System.Collections.Generic;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 9I: Exhaustive end-to-end regression tests for <see cref="CustomTomeOfBattleCompat"/>
    /// (RedRoryOTheGlen's <b>Tome of Battle</b>, <c>GUID: a166c215-0a5a-4582-8bf3-8be8df80d5e5</c>),
    /// covering mod detection, Power Attack Mode 1/2 custom material bonus scaling, custom-material
    /// bow &amp; War Magic <see cref="EventTriggerKeys.ON_MISSILE_IMPACT"/> forwarding, rising-edge
    /// off-hand and polearm <see cref="EventTriggerKeys.ON_WEAPON_ATTACK"/> triggers, live dual-wield
    /// off-hand &amp; polearm follow-up attacks via <see cref="WeaponManager.WeaponDamage"/>,
    /// multi-target cleave custom material/spell/poison/kill cascades, VCEH parry abort forwarding,
    /// live <c>WeaponFeatures</c> <c>PoleWeapon</c>/<c>OffHandRenderer</c>/<c>LineRenderer</c> sync,
    /// and clean inventory/registry restoration for <c>csf_test_tob_kit</c>.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | Test ID | Scenario / Input                              | Expected Behavior                             |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 9I.1    | TOB detection, settings read &amp; absent fallback| Matches live TOB GUID/title if active and     |
    /// |         |                                               | safely no-ops without altering bonuses absent |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 9I.2    | Power Attack Mode 1 scaling (1.5x, 0.5x, 0x,  | Scales custom material DamageModifier +       |
    /// |         | -0.25x) vs Mode 2 &amp; non-player isolation      | DamageVsTarget only for player in Mode 1      |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 9I.3    | Custom bow WeaponDamage(isArrow: true) &amp; TOB  | Applies custom bow damage/on-hit &amp; fires      |
    /// |         | onMissileHit / player onSpellHit events       | OnMissileImpact; ignores enemy spell casters  |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 9I.4    | Rising-edge off-hand &amp; polearm attack tracker | Fires OnWeaponAttack once on false-&gt;true edge;|
    /// |         | (EvaluateOffHandAttackEdge)                   | does not re-fire while held true; re-arms     |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 9I.5    | Live dual-wield off-hand strike via           | Fires OnWeaponAttack, OnWeaponHit, OnMaterial |
    /// |         | WeaponManager.WeaponDamage(offHand, ...)      | Hit, ApplyEffectOnHit, poison &amp; VCEH callback |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 9I.6    | Live 2H Warhammer polearm follow-up &amp; live    | Seeds custom PoleWeapon without crash, syncs  |
    /// |         | WeaponFeatures OffHandRenderer/LineRenderer   | standalone atlas/shader &amp; fires all hit events|
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 9I.7    | Live multi-target Cleave across 3 enemies via | Every cleaved enemy receives custom damage,   |
    /// |         | WeaponManager.WeaponDamage (incl. lethal kill)| ApplyEffectOnHit, OnWeaponHit &amp; OnEnemyKilled |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 9I.8    | VCEH cleave parry abort &amp; material-ineffective| Forwards damage &lt;= 0 to VCEH subscribers so   |
    /// |         | custom strike forwarding                      | TOB abortCleave &amp; dodge/pause reactions fire  |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 9I.9    | Standalone atlas null-safety &amp; live test kit  | csf_test_tob_kit spawns 5 weapons + arrows &amp;  |
    /// |         | (SpawnLiveTestKit) with full state cleanup    | restores pre-existing inventory &amp; materials   |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 9I.10   | Enchanted custom-material 2H Warhammer        | PoleWeapon inherits matching nativeMaterial   |
    /// |         | PoleWeapon seeding (CastWhenStrikes copy)     | Value &amp; CastWhenStrikes IsEnchanted == true   |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 9I.11   | Live OffHandRenderer (FPSWeaponStandalone)    | Injects blade-tinted WeaponAtlas without      |
    /// |         | custom atlas sync &amp; vanilla reset             | mutating currentMetalType; clears on reset    |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 9I.12   | Unarmed/hand-to-hand TOB cleave vs custom     | Custom armor DamageReduction applies &amp;        |
    /// |         | armor + lethal kill attribution               | unarmed cleave kill fires OnEnemyKilled       |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 9I.13   | War Magic custom-material Staff/weapon held + | Null-safe on null bundle/caster; fires        |
    /// |         | null-bundle / null-caster edge cases          | OnMissileImpact cleanly for player caster     |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 9I.14   | Tier-bypass custom material in off-hand /     | Pierces Silver+ immunity, deals positive dmg, |
    /// |         | cleave against Silver-immune enemy            | forwards callbackDmg &gt; 0 (no false parry)   |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 9I.15   | Off-hand custom weapon durability &amp; repair    | ConditionLossMultiplier=0 preserves condition;|
    /// |         | rules during live WeaponDamage                | fragile weapon degrades &amp; blocks repair     |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 9I.16   | Combat HUD outgoing telemetry on off-hand     | CombatToHitHudOverlay records off-hand weapon |
    /// |         | custom-material strike                        | name, custom material name &amp; positive damage  |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 9I.17   | Multi-target Cleave + Auto-Pacify rule with   | Cleaved enemy is marked attacked by player so |
    /// |         | RequirePlayerNotAttacked = true               | Auto-Pacify does not falsely calm cleaved foe |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 9I.18   | Save/Load round-trip while dual-wielding    | CustomSkillSaveData preserves both main-hand  |
    /// |         | custom-material weapons in both hands         | &amp; off-hand materials and SyncOffHand succeeds |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// </code>
    /// </remarks>
    /// <seealso cref="CustomTomeOfBattleCompat"/>
    /// <seealso cref="Suite09_TomeOfBattleCleaveAndVcehTests"/>
    /// <seealso cref="Suite09_TomeOfBattleEdgeAndPersistenceTests"/>
    internal static class Suite09_TomeOfBattleCompatTests
    {
        private const string MAT_TOB_BOW_ID = Suite09_TomeOfBattleTestHelpers.MAT_TOB_BOW_ID;
        private const string MAT_TOB_OFFHAND_ID = Suite09_TomeOfBattleTestHelpers.MAT_TOB_OFFHAND_ID;
        private const string MAT_TOB_POLE_ID = Suite09_TomeOfBattleTestHelpers.MAT_TOB_POLE_ID;

        private const string SKILL_TOB_MISSILE_ID = Suite09_TomeOfBattleTestHelpers.SKILL_TOB_MISSILE_ID;
        private const string SKILL_TOB_ATTACK_ID = Suite09_TomeOfBattleTestHelpers.SKILL_TOB_ATTACK_ID;
        private const string SKILL_TOB_HIT_ID = Suite09_TomeOfBattleTestHelpers.SKILL_TOB_HIT_ID;
        private const string SKILL_TOB_MAT_HIT_ID = Suite09_TomeOfBattleTestHelpers.SKILL_TOB_MAT_HIT_ID;

        /// <summary>Executes all Section <c>9I</c> Tome of Battle compatibility checks (<c>9I.1–9I.18</c>).</summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            bool wasIsolated = CustomCombatEventHandlerCompat.IsTestSuiteIsolated;
            if (wasIsolated)
                CustomCombatEventHandlerCompat.EndTestSuiteIsolation();

            try
            {
                VerifyDetectionAndAbsentFallback(ref passed, ref total, failures);
                VerifyPowerAttackCustomMaterialScaling(ref passed, ref total, failures);
                VerifyBowAndWarMagicEndToEnd(ref passed, ref total, failures);
                VerifyOffHandAttackEdgeTrigger(ref passed, ref total, failures);
                VerifyLiveDualWieldOffHandEndToEnd(ref passed, ref total, failures);
                VerifyLivePolearmAndRendererSyncEndToEnd(ref passed, ref total, failures);
                Suite09_TomeOfBattleCleaveAndVcehTests.Run(ref passed, ref total, failures);
                Suite09_TomeOfBattleEdgeAndPersistenceTests.Run(ref passed, ref total, failures);
            }
            finally
            {
                if (wasIsolated)
                    CustomCombatEventHandlerCompat.BeginTestSuiteIsolation();
            }
        }

        private static void VerifyDetectionAndAbsentFallback(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            CustomTomeOfBattleCompat.ClearSelfTestOverrides();

            try
            {
                bool active = CustomTomeOfBattleCompat.IsTomeOfBattleActive();
                bool expected = ModCompatHelper.FindEnabledMod(
                    ModCompatKeys.GUID_TOME_OF_BATTLE,
                    ModCompatKeys.MOD_TOME_OF_BATTLE) != null;
                if (active != expected)
                    issues.Add($"DetectionMismatch(got={active}, expected={expected})");

                CustomTomeOfBattleCompat.SetSelfTestOverrides(isActive: false, powerEnabled: true, powerDamageMode: 1, lastPower: 2.0f);
                PlayerEntity player = GameManager.Instance?.PlayerEntity;
                int unscaled = CustomTomeOfBattleCompat.ApplyScaledPowerToCustomMaterialBonus(player, 10);
                if (unscaled != 10)
                    issues.Add($"AbsentFallbackModifiedBonus(got={unscaled}, expected=10)");

                CustomTomeOfBattleCompat.SyncOffHandWeaponVisuals();
            }
            finally
            {
                CustomTomeOfBattleCompat.ClearSelfTestOverrides();
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9I.1-Diag] TOB detection/fallback failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9I.1: Tome of Battle detection & absent fallback pass", ref passed, ref total, failures);
        }

        private static void VerifyPowerAttackCustomMaterialScaling(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                GameObject npcGo = LiveCombatTestFixtures.SpawnEnemyClass(
                    "CSF_S09_TobScaleDummy", MobileTypes.Orc, 200, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity orc);

                try
                {
                    CustomTomeOfBattleCompat.SetSelfTestOverrides(isActive: true, powerEnabled: true, powerDamageMode: 1, lastPower: 1.5f);
                    int boosted = CustomTomeOfBattleCompat.ApplyScaledPowerToCustomMaterialBonus(player, 7);
                    if (boosted != 11)
                        issues.Add($"Mode1BoostMismatch(got={boosted}, expected=11)");

                    CustomTomeOfBattleCompat.SetSelfTestOverrides(isActive: true, powerEnabled: true, powerDamageMode: 1, lastPower: 0.5f);
                    int half = CustomTomeOfBattleCompat.ApplyScaledPowerToCustomMaterialBonus(player, 7);
                    if (half != 4)
                        issues.Add($"Mode1HalfMismatch(got={half}, expected=4)");
                    CustomTomeOfBattleCompat.SetSelfTestOverrides(isActive: true, powerEnabled: true, powerDamageMode: 1, lastPower: 0f);
                    int zero = CustomTomeOfBattleCompat.ApplyScaledPowerToCustomMaterialBonus(player, 7);
                    CustomTomeOfBattleCompat.SetSelfTestOverrides(isActive: true, powerEnabled: true, powerDamageMode: 1, lastPower: -0.25f);
                    int neg = CustomTomeOfBattleCompat.ApplyScaledPowerToCustomMaterialBonus(player, 7);
                    if (zero != 0 || neg != 0)
                        issues.Add($"Mode1NonPositivePowerMismatch(zero={zero}, neg={neg})");
                    CustomTomeOfBattleCompat.SetSelfTestOverrides(isActive: true, powerEnabled: true, powerDamageMode: 1, lastPower: 2.0f);
                    int npcBonus = CustomTomeOfBattleCompat.ApplyScaledPowerToCustomMaterialBonus(orc, 7);
                    if (npcBonus != 7)
                        issues.Add($"NpcAttackerScaledMismatch(got={npcBonus}, expected=7)");
                    CustomTomeOfBattleCompat.SetSelfTestOverrides(isActive: true, powerEnabled: true, powerDamageMode: 2, lastPower: 2.0f);
                    int mode2Bonus = CustomTomeOfBattleCompat.ApplyScaledPowerToCustomMaterialBonus(player, 7);
                    if (mode2Bonus != 7)
                        issues.Add($"Mode2PassThroughMismatch(got={mode2Bonus}, expected=7)");
                }
                finally
                {
                    CustomTomeOfBattleCompat.ClearSelfTestOverrides();
                    UnityEngine.Object.DestroyImmediate(npcGo);
                }
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9I.2-Diag] TOB Power Attack scaling failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9I.2: Tome of Battle Power Attack Mode 1/2 custom material scaling passes", ref passed, ref total, failures);
        }
        private static void VerifyBowAndWarMagicEndToEnd(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            DaggerfallEntityBehaviour playerBeh = GameManager.Instance?.PlayerEntityBehaviour;
            WeaponManager wm = GameManager.Instance?.WeaponManager;
            if (player != null && playerBeh != null && wm != null)
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_TOB_BOW_ID,
                    DisplayName = "TobBowCrimson",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    DamageModifier = 8,
                    ToHitModifier = 100,
                    SvaToHitModifier = 100,
                    ApplyEffectOnHit = "Damage-Health",
                    EffectChance = 100,
                    EffectMagnitude = 6,
                    EffectDuration = 1
                });
                GameObject enemyGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S09_TobBowTarget", MobileTypes.Orc, 400, new Vector3(0f, 0f, 4f), out DaggerfallEntityBehaviour enemyBeh, out EnemyEntity orc);
                try
                {
                    RegisterProbeSkill(SKILL_TOB_MISSILE_ID, EventTriggerKeys.ON_MISSILE_IMPACT);
                    RegisterProbeSkill(SKILL_TOB_MAT_HIT_ID, $"{EventTriggerKeys.ON_MATERIAL_HIT}:{MAT_TOB_BOW_ID}");
                    LiveCombatTestFixtures.SetPermissiveHitAc(orc);
                    DaggerfallUnityItem customBow = ItemBuilder.CreateWeapon(Weapons.Long_Bow, WeaponMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(customBow, MAT_TOB_BOW_ID);

                    // 1. Live custom-material bow arrow hit via WeaponManager.WeaponDamage(..., arrowHit: true)
                    var svaSnap = SvaLiveSettingsSnapshot.Capture();
                    SvaLiveSettingsSnapshot.Apply(SvaTestSettingsPreset.CreateAlwaysHit());
                    int hpBefore = orc.CurrentHealth;
                    bool bowHit = false;
                    try
                    {
                        for (int attempt = 0; attempt < 5 && orc.CurrentHealth >= hpBefore; attempt++)
                            bowHit = wm.WeaponDamage(customBow, arrowHit: true, arrowSummoned: false, enemyGo.transform, enemyGo.transform.position, Vector3.forward);
                    }
                    finally
                    {
                        svaSnap.Restore();
                    }
                    if (!bowHit || orc.CurrentHealth >= hpBefore)
                        issues.Add($"CustomBowWeaponDamageFailed(hit={bowHit}, hpBefore={hpBefore}, hpAfter={orc.CurrentHealth})");
                    if (!CustomMaterialHitEffects.lastRolledEffectSucceeded)
                        issues.Add("CustomBowOnHitEffectDidNotTrigger");
                    if (GetRegisteredSkillUses(SKILL_TOB_MAT_HIT_ID) != 1)
                        issues.Add($"CustomBowMatHitMismatch(got={GetRegisteredSkillUses(SKILL_TOB_MAT_HIT_ID)}, expected=1)");
                    // 2. TOB onMissileHit & player onSpellHit -> OnMissileImpact (+1 each)
                    short beforeUses = GetRegisteredSkillUses(SKILL_TOB_MISSILE_ID);
                    CustomTomeOfBattleCompat.HandleTobMissileHit(null, customBow, enemyGo, Vector3.zero);
                    short afterArrowUses = GetRegisteredSkillUses(SKILL_TOB_MISSILE_ID);
                    if (afterArrowUses != beforeUses + 1)
                        issues.Add($"MissileHitTallyMismatch(before={beforeUses}, after={afterArrowUses})");
                    var playerBundle = new EntityEffectBundle(new EffectBundleSettings { Name = "TOBPlayerBolt" }, playerBeh);
                    CustomTomeOfBattleCompat.HandleTobSpellHit(null, playerBundle, enemyGo, Vector3.zero);
                    short afterPlayerSpellUses = GetRegisteredSkillUses(SKILL_TOB_MISSILE_ID);
                    if (afterPlayerSpellUses != afterArrowUses + 1)
                        issues.Add($"PlayerSpellHitTallyMismatch(before={afterArrowUses}, after={afterPlayerSpellUses})");
                    // 3. Enemy-cast spell -> ignored
                    var enemyBundle = new EntityEffectBundle(new EffectBundleSettings { Name = "TOBEnemyBolt" }, enemyBeh);
                    CustomTomeOfBattleCompat.HandleTobSpellHit(null, enemyBundle, playerBeh.gameObject, Vector3.zero);
                    short afterEnemySpellUses = GetRegisteredSkillUses(SKILL_TOB_MISSILE_ID);
                    if (afterEnemySpellUses != afterPlayerSpellUses)
                        issues.Add($"EnemySpellHitShouldNotTally(before={afterPlayerSpellUses}, after={afterEnemySpellUses})");
                }
                finally
                {
                    UnregisterProbeSkill(SKILL_TOB_MISSILE_ID);
                    UnregisterProbeSkill(SKILL_TOB_MAT_HIT_ID);
                    UnityEngine.Object.DestroyImmediate(enemyGo);
                    CustomMaterialRegistry.UnregisterMaterial(MAT_TOB_BOW_ID);
                }
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9I.3-Diag] TOB bow & War Magic failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9I.3: Custom bow WeaponDamage, OnHit effect & TOB missile/spell OnMissileImpact pass", ref passed, ref total, failures);
        }
        private static void VerifyOffHandAttackEdgeTrigger(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            try
            {
                CustomTomeOfBattleCompat.ResetOffHandAttackTracker();
                RegisterProbeSkill(SKILL_TOB_ATTACK_ID, EventTriggerKeys.ON_WEAPON_ATTACK);

                short u0 = GetRegisteredSkillUses(SKILL_TOB_ATTACK_ID);
                CustomTomeOfBattleCompat.EvaluateOffHandAttackEdge(false);
                if (GetRegisteredSkillUses(SKILL_TOB_ATTACK_ID) != u0)
                    issues.Add("IdleFiredAttack");

                CustomTomeOfBattleCompat.EvaluateOffHandAttackEdge(true);
                short u1 = GetRegisteredSkillUses(SKILL_TOB_ATTACK_ID);
                if (u1 != u0 + 1)
                    issues.Add($"RisingEdgeDidNotFireOnce(u0={u0}, u1={u1})");

                CustomTomeOfBattleCompat.EvaluateOffHandAttackEdge(true);
                if (GetRegisteredSkillUses(SKILL_TOB_ATTACK_ID) != u1)
                    issues.Add("SustainedTrueDoubleFired");

                CustomTomeOfBattleCompat.EvaluateOffHandAttackEdge(false);
                CustomTomeOfBattleCompat.EvaluateOffHandAttackEdge(true);
                short u2 = GetRegisteredSkillUses(SKILL_TOB_ATTACK_ID);
                if (u2 != u1 + 1)
                    issues.Add($"SecondSwingDidNotReArm(u1={u1}, u2={u2})");
            }
            finally
            {
                CustomTomeOfBattleCompat.ResetOffHandAttackTracker();
                UnregisterProbeSkill(SKILL_TOB_ATTACK_ID);
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9I.4-Diag] TOB off-hand/polearm OnWeaponAttack edge failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9I.4: Off-hand & polearm rising-edge OnWeaponAttack trigger fires once per swing", ref passed, ref total, failures);
        }

        private static void VerifyLiveDualWieldOffHandEndToEnd(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            WeaponManager wm = GameManager.Instance?.WeaponManager;
            if (player != null && wm != null)
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_TOB_OFFHAND_ID,
                    DisplayName = "TobOffHandAzure",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    DamageModifier = 8,
                    ToHitModifier = 100,
                    DamageVsTarget = new Dictionary<string, int> { { "Orc", 6 } },
                    ApplyEffectOnHit = "Damage-Health",
                    EffectChance = 100,
                    EffectMagnitude = 5,
                    EffectDuration = 1,
                    ApplyPoisonOnHit = Poisons.Nux_Vomica,
                    PoisonChance = 100,
                    BypassPoisonResistance = true,
                    WeaponTintColor = "#2266CC"
                });

                GameObject orcGo = LiveCombatTestFixtures.SpawnEnemyClass(
                    "CSF_S09_TobDualWieldOrc", MobileTypes.Orc, 400, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity orc);
                DaggerfallUnityItem callbackWeapon = null;
                int callbackCount = 0;

                try
                {
                    CustomTomeOfBattleCompat.ResetOffHandAttackTracker();
                    RegisterProbeSkill(SKILL_TOB_ATTACK_ID, EventTriggerKeys.ON_WEAPON_ATTACK);
                    RegisterProbeSkill(SKILL_TOB_HIT_ID, EventTriggerKeys.ON_WEAPON_HIT);
                    RegisterProbeSkill(SKILL_TOB_MAT_HIT_ID, $"{EventTriggerKeys.ON_MATERIAL_HIT}:{MAT_TOB_OFFHAND_ID}");

                    CustomCombatEventHandlerCompat.SetTestSubscribersForSelfTest(
                        (att, tgt, wep, part, callbackDmg) =>
                        {
                            callbackCount++;
                            callbackWeapon = wep;
                        },
                        null);

                    LiveCombatTestFixtures.SetPermissiveHitAc(orc);
                    DaggerfallUnityItem offDagger = ItemBuilder.CreateWeapon(Weapons.Dagger, WeaponMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(offDagger, MAT_TOB_OFFHAND_ID);

                    // 1. Off-hand swing start -> OnWeaponAttack fires
                    CustomTomeOfBattleCompat.EvaluateOffHandAttackEdge(true);
                    if (GetRegisteredSkillUses(SKILL_TOB_ATTACK_ID) != 1)
                        issues.Add($"OffHandAttackEventCountMismatch(got={GetRegisteredSkillUses(SKILL_TOB_ATTACK_ID)}, expected=1)");

                    // 2. Full WeaponManager.WeaponDamage(offDagger, ...) + TOB CriticalStrike tally -> ProgressionAndInventoryTicker -> OnWeaponHit
                    var svaSnap = SvaLiveSettingsSnapshot.Capture();
                    SvaLiveSettingsSnapshot.Apply(SvaTestSettingsPreset.CreateAlwaysHit());
                    int hpBefore = orc.CurrentHealth;
                    bool hit = false;
                    try
                    {
                        for (int attempt = 0; attempt < 5 && orc.CurrentHealth >= hpBefore; attempt++)
                        {
                            callbackCount = 0;
                            ProgressionAndInventoryTicker.TickFixedUpdate();
                            hit = wm.WeaponDamage(offDagger, arrowHit: false, arrowSummoned: false, orcGo.transform, orcGo.transform.position, Vector3.forward);
                            if (hit && orc.CurrentHealth < hpBefore)
                                player.TallySkill(DFCareer.Skills.CriticalStrike, 1);
                            ProgressionAndInventoryTicker.TickFixedUpdate();
                        }
                    }
                    finally
                    {
                        svaSnap.Restore();
                    }
                    CustomTomeOfBattleCompat.EvaluateOffHandAttackEdge(false);

                    if (!hit || orc.CurrentHealth >= hpBefore)
                        issues.Add($"OffHandWeaponDamageFailed(hit={hit}, hpBefore={hpBefore}, hpAfter={orc.CurrentHealth})");
                    if (!CustomMaterialHitEffects.lastRolledEffectSucceeded)
                        issues.Add("OffHandOnHitSpellEffectDidNotTrigger");
                    if (!CustomMaterialHitEffects.lastRolledPoisonSucceeded)
                        issues.Add("OffHandOnHitPoisonDidNotTrigger");
                    if (callbackCount != 1 || callbackWeapon != offDagger)
                        issues.Add($"OffHandVcehMismatch(count={callbackCount}, weaponMatch={callbackWeapon == offDagger})");
                    if (GetRegisteredSkillUses(SKILL_TOB_HIT_ID) != 1)
                        issues.Add($"OffHandWeaponHitMismatch(got={GetRegisteredSkillUses(SKILL_TOB_HIT_ID)}, expected=1)");
                    if (GetRegisteredSkillUses(SKILL_TOB_MAT_HIT_ID) != 1)
                        issues.Add($"OffHandMatHitMismatch(got={GetRegisteredSkillUses(SKILL_TOB_MAT_HIT_ID)}, expected=1)");
                }
                finally
                {
                    CustomTomeOfBattleCompat.ResetOffHandAttackTracker();
                    CustomCombatEventHandlerCompat.ClearTestSubscribersForSelfTest();
                    UnregisterProbeSkill(SKILL_TOB_ATTACK_ID);
                    UnregisterProbeSkill(SKILL_TOB_HIT_ID);
                    UnregisterProbeSkill(SKILL_TOB_MAT_HIT_ID);
                    UnityEngine.Object.DestroyImmediate(orcGo);
                    CustomMaterialRegistry.UnregisterMaterial(MAT_TOB_OFFHAND_ID);
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9I.5-Diag] TOB live dual-wield off-hand failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9I.5: Live dual-wield off-hand WeaponDamage triggers OnWeaponAttack, OnWeaponHit, OnMaterialHit & on-hit effects", ref passed, ref total, failures);
        }

        private static void VerifyLivePolearmAndRendererSyncEndToEnd(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            WeaponManager wm = GameManager.Instance?.WeaponManager;
            if (player != null && wm != null)
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_TOB_POLE_ID,
                    DisplayName = "TobPoleCrimson",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    DamageModifier = 7,
                    ToHitModifier = 100,
                    SvaToHitModifier = 100,
                    ApplyEffectOnHit = "Damage-Health",
                    EffectChance = 100,
                    EffectMagnitude = 5,
                    EffectDuration = 1,
                    WeaponTintColor = "#E02424"
                });

                GameObject orcGo = LiveCombatTestFixtures.SpawnEnemyClass(
                    "CSF_S09_TobPoleOrc", MobileTypes.Orc, 400, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity orc);

                DaggerfallUnityItem prevRight = player.ItemEquipTable?.GetItem(EquipSlots.RightHand);
                DaggerfallUnityItem warhammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(warhammer, MAT_TOB_POLE_ID);

                try
                {
                    CustomTomeOfBattleCompat.ResetOffHandAttackTracker();
                    RegisterProbeSkill(SKILL_TOB_ATTACK_ID, EventTriggerKeys.ON_WEAPON_ATTACK);
                    RegisterProbeSkill(SKILL_TOB_HIT_ID, EventTriggerKeys.ON_WEAPON_HIT);
                    RegisterProbeSkill(SKILL_TOB_MAT_HIT_ID, $"{EventTriggerKeys.ON_MATERIAL_HIT}:{MAT_TOB_POLE_ID}");

                    // Equip 2H Warhammer and exercise live WeaponFeatures PoleWeapon seeding + LineRenderer shader check
                    player.Items.AddItem(warhammer);
                    player.ItemEquipTable?.EquipItem(warhammer, alwaysEquip: true, playEquipSounds: false);
                    if (wm.ScreenWeapon != null)
                        wm.ScreenWeapon.SpecificWeapon = warhammer;

                    CustomTomeOfBattleCompat.SyncOffHandWeaponVisuals();

                    DaggerfallUnityItem poleStaff = ResolveLiveTobPoleWeaponOrFallback(warhammer);
                    if (poleStaff == null || poleStaff.NativeMaterialValue != warhammer.NativeMaterialValue)
                        issues.Add($"PoleWeaponSeedMismatch(poleNull={poleStaff == null}, poleMat={poleStaff?.NativeMaterialValue ?? -1}, hammerMat={warhammer.NativeMaterialValue})");
                    VerifyLiveTobLineRendererShader(issues);
                    // Execute polearm haft follow-up swing via WeaponManager.WeaponDamage(poleStaff, ...) + TOB CriticalStrike tally
                    LiveCombatTestFixtures.SetPermissiveHitAc(orc);
                    var svaSnap = SvaLiveSettingsSnapshot.Capture();
                    SvaLiveSettingsSnapshot.Apply(SvaTestSettingsPreset.CreateAlwaysHit());
                    int hpBefore = orc.CurrentHealth;
                    bool hit;
                    try
                    {
                        CustomTomeOfBattleCompat.EvaluateOffHandAttackEdge(true);
                        hit = wm.WeaponDamage(poleStaff, arrowHit: false, arrowSummoned: false, orcGo.transform, orcGo.transform.position, Vector3.forward);
                        if (hit)
                            player.TallySkill(DFCareer.Skills.CriticalStrike, 1);
                        ProgressionAndInventoryTicker.TickFixedUpdate();
                        CustomTomeOfBattleCompat.EvaluateOffHandAttackEdge(false);
                    }
                    finally
                    {
                        svaSnap.Restore();
                    }
                    if (!hit || orc.CurrentHealth >= hpBefore)
                        issues.Add($"PoleFollowUpWeaponDamageFailed(hit={hit}, hpBefore={hpBefore}, hpAfter={orc.CurrentHealth})");
                    if (!CustomMaterialHitEffects.lastRolledEffectSucceeded)
                        issues.Add("PoleFollowUpOnHitEffectDidNotTrigger");
                    if (GetRegisteredSkillUses(SKILL_TOB_ATTACK_ID) != 1)
                        issues.Add($"PoleAttackEventMismatch(got={GetRegisteredSkillUses(SKILL_TOB_ATTACK_ID)}, expected=1)");
                    if (GetRegisteredSkillUses(SKILL_TOB_HIT_ID) != 1)
                        issues.Add($"PoleWeaponHitMismatch(got={GetRegisteredSkillUses(SKILL_TOB_HIT_ID)}, expected=1)");
                    if (GetRegisteredSkillUses(SKILL_TOB_MAT_HIT_ID) != 1)
                        issues.Add($"PoleMatHitMismatch(got={GetRegisteredSkillUses(SKILL_TOB_MAT_HIT_ID)}, expected=1)");
                }
                finally
                {
                    if (prevRight != null)
                        player.ItemEquipTable?.EquipItem(prevRight, alwaysEquip: true, playEquipSounds: false);
                    else
                        player.ItemEquipTable?.UnequipItem(EquipSlots.RightHand);
                    player.Items.RemoveItem(warhammer);
                    TomeOfBattlePoleWeaponSeeder.ResetCache();
                    CustomTomeOfBattleCompat.ResetOffHandAttackTracker();
                    UnregisterProbeSkill(SKILL_TOB_ATTACK_ID);
                    UnregisterProbeSkill(SKILL_TOB_HIT_ID);
                    UnregisterProbeSkill(SKILL_TOB_MAT_HIT_ID);
                    UnityEngine.Object.DestroyImmediate(orcGo);
                    CustomMaterialRegistry.UnregisterMaterial(MAT_TOB_POLE_ID);
                }
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9I.6-Diag] TOB live polearm & renderer sync failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9I.6: Live 2H Warhammer PoleWeapon seeding, LineRenderer shader & polearm WeaponDamage pass", ref passed, ref total, failures);
        }

        private static DaggerfallUnityItem ResolveLiveTobPoleWeaponOrFallback(DaggerfallUnityItem warhammer)
            => Suite09_TomeOfBattleTestHelpers.ResolveLiveTobPoleWeaponOrFallback(MAT_TOB_POLE_ID);

        private static void VerifyLiveTobLineRendererShader(List<string> issues)
            => Suite09_TomeOfBattleTestHelpers.VerifyLiveTobLineRendererShader(issues);

        private static void RegisterProbeSkill(string skillId, string eventKey)
            => Suite09_TomeOfBattleTestHelpers.RegisterProbeSkill(skillId, eventKey);

        private static void UnregisterProbeSkill(string skillId)
            => Suite09_TomeOfBattleTestHelpers.UnregisterProbeSkill(skillId);

        private static short GetRegisteredSkillUses(string skillId)
            => Suite09_TomeOfBattleTestHelpers.GetRegisteredSkillUses(skillId);
    }
}
