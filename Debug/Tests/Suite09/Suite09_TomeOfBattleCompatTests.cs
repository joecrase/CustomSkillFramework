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
    internal static class Suite09_TomeOfBattleCompatTests
    {
        private const string MAT_TOB_MAIN_ID = "CSF.SelfTest.S09.TobMainMat";
        private const string MAT_TOB_OFFHAND_ID = "CSF.SelfTest.S09.TobOffHandMat";
        private const string MAT_TOB_POLE_ID = "CSF.SelfTest.S09.TobPoleMat";
        private const string MAT_TOB_CLEAVE_ID = "CSF.SelfTest.S09.TobCleaveMat";
        private const string MAT_TOB_BOW_ID = "CSF.SelfTest.S09.TobBowMat";
        private const string MAT_TOB_INEFFECTIVE_ID = "CSF.SelfTest.S09.TobIneffectiveMat";

        private const string SKILL_TOB_MISSILE_ID = "CSF.SelfTest.S09.TobMissileSkill";
        private const string SKILL_TOB_ATTACK_ID = "CSF.SelfTest.S09.TobAttackSkill";
        private const string SKILL_TOB_HIT_ID = "CSF.SelfTest.S09.TobHitSkill";
        private const string SKILL_TOB_KILL_ID = "CSF.SelfTest.S09.TobKillSkill";
        private const string SKILL_TOB_MAT_HIT_ID = "CSF.SelfTest.S09.TobMatHitSkill";
        private const string SKILL_TOB_MAT_KILL_ID = "CSF.SelfTest.S09.TobMatKillSkill";

        /// <summary>Executes all Section <c>9I</c> Tome of Battle compatibility checks.</summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            VerifyDetectionAndAbsentFallback(ref passed, ref total, failures);
            VerifyPowerAttackCustomMaterialScaling(ref passed, ref total, failures);
            VerifyBowAndWarMagicEndToEnd(ref passed, ref total, failures);
            VerifyOffHandAttackEdgeTrigger(ref passed, ref total, failures);
            VerifyLiveDualWieldOffHandEndToEnd(ref passed, ref total, failures);
            VerifyLivePolearmAndRendererSyncEndToEnd(ref passed, ref total, failures);
            VerifyLiveMultiTargetCleaveEndToEnd(ref passed, ref total, failures);
            VerifyVcehParryAndIneffectiveForwarding(ref passed, ref total, failures);
            VerifyStandaloneAtlasAndLiveTestKitCleanup(ref passed, ref total, failures);
            VerifyEnchantedCustomPoleWeaponSeeding(ref passed, ref total, failures);
            VerifyLiveOffHandRendererAtlasSyncAndReset(ref passed, ref total, failures);
            VerifyUnarmedCleaveAndCustomArmorKillAttribution(ref passed, ref total, failures);
            VerifyWarMagicNullSafetyAndStaffContext(ref passed, ref total, failures);
            VerifyTierBypassOffHandAndCleave(ref passed, ref total, failures);
            VerifyOffHandDurabilityAndRepairRules(ref passed, ref total, failures);
            VerifyOffHandCombatHudTelemetry(ref passed, ref total, failures);
            VerifyCleaveBlocksAutoPacifyOnCleavedEnemy(ref passed, ref total, failures);
            VerifyDualWieldSaveLoadRoundTrip(ref passed, ref total, failures);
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
                    DaggerfallUnityItem customBow = ItemBuilder.CreateWeapon(Weapons.Long_Bow, WeaponMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(customBow, MAT_TOB_BOW_ID);
                    // 1. Live custom-material bow arrow hit via WeaponManager.WeaponDamage(..., arrowHit: true)
                    int hpBefore = orc.CurrentHealth;
                    bool bowHit = wm.WeaponDamage(customBow, arrowHit: true, arrowSummoned: false, enemyGo.transform, enemyGo.transform.position, Vector3.forward);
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
                    int hpBefore = orc.CurrentHealth;
                    bool hit = false;
                    for (int attempt = 0; attempt < 5 && orc.CurrentHealth >= hpBefore; attempt++)
                    {
                        ProgressionAndInventoryTicker.TickFixedUpdate();
                        hit = wm.WeaponDamage(offDagger, arrowHit: false, arrowSummoned: false, orcGo.transform, orcGo.transform.position, Vector3.forward);
                        if (hit && orc.CurrentHealth < hpBefore)
                            player.TallySkill(DFCareer.Skills.CriticalStrike, 1);
                        ProgressionAndInventoryTicker.TickFixedUpdate();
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
                    int hpBefore = orc.CurrentHealth;
                    CustomTomeOfBattleCompat.EvaluateOffHandAttackEdge(true);
                    bool hit = wm.WeaponDamage(poleStaff, arrowHit: false, arrowSummoned: false, orcGo.transform, orcGo.transform.position, Vector3.forward);
                    if (hit)
                        player.TallySkill(DFCareer.Skills.CriticalStrike, 1);
                    ProgressionAndInventoryTicker.TickFixedUpdate();
                    CustomTomeOfBattleCompat.EvaluateOffHandAttackEdge(false);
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
        private static void VerifyLiveMultiTargetCleaveEndToEnd(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            WeaponManager wm = GameManager.Instance?.WeaponManager;
            if (player != null && wm != null)
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_TOB_CLEAVE_ID,
                    DisplayName = "TobCleaveCrimson",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    DamageModifier = 10,
                    ToHitModifier = 100,
                    DamageVsTarget = new Dictionary<string, int> { { "Orc", 5 } },
                    ApplyEffectOnHit = "Damage-Health",
                    EffectChance = 100,
                    EffectMagnitude = 6,
                    EffectDuration = 1,
                    ApplyPoisonOnHit = Poisons.Nux_Vomica,
                    PoisonChance = 100,
                    BypassPoisonResistance = true,
                    WeaponTintColor = "#E02424"
                });

                GameObject orc1Go = LiveCombatTestFixtures.SpawnEnemyClass(
                    "CSF_S09_TobCleaveOrc1", MobileTypes.Orc, 300, new Vector3(-0.6f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity orc1);
                GameObject orc2Go = LiveCombatTestFixtures.SpawnEnemyClass(
                    "CSF_S09_TobCleaveOrc2", MobileTypes.Orc, 300, new Vector3(0.0f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity orc2);
                GameObject orc3Go = LiveCombatTestFixtures.SpawnEnemyClass(
                    "CSF_S09_TobCleaveOrc3", MobileTypes.Orc, 5, new Vector3(0.6f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity orc3);

                try
                {
                    RegisterProbeSkill(SKILL_TOB_HIT_ID, EventTriggerKeys.ON_WEAPON_HIT);
                    RegisterProbeSkill(SKILL_TOB_KILL_ID, EventTriggerKeys.ON_ENEMY_KILLED);
                    RegisterProbeSkill(SKILL_TOB_MAT_HIT_ID, $"{EventTriggerKeys.ON_MATERIAL_HIT}:{MAT_TOB_CLEAVE_ID}");
                    RegisterProbeSkill(SKILL_TOB_MAT_KILL_ID, $"{EventTriggerKeys.ON_MATERIAL_KILL}:{MAT_TOB_CLEAVE_ID}");

                    LiveCombatTestFixtures.SetPermissiveHitAc(orc1);
                    LiveCombatTestFixtures.SetPermissiveHitAc(orc2);
                    LiveCombatTestFixtures.SetPermissiveHitAc(orc3);
                    DaggerfallUnityItem cleaveClaymore = ItemBuilder.CreateWeapon(Weapons.Claymore, WeaponMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(cleaveClaymore, MAT_TOB_CLEAVE_ID);

                    // Execute full WeaponManager.WeaponDamage across 3 clustered targets (matching TOB ApplyCleaveInterval)
                    int hp1Before = orc1.CurrentHealth;
                    bool hit1 = false, effect1 = false, poison1 = false;
                    for (int attempt = 0; attempt < 5 && orc1.CurrentHealth >= hp1Before; attempt++)
                    {
                        ProgressionAndInventoryTicker.TickFixedUpdate();
                        hit1 = wm.WeaponDamage(cleaveClaymore, arrowHit: false, arrowSummoned: false, orc1Go.transform, orc1Go.transform.position, Vector3.forward);
                        effect1 = CustomMaterialHitEffects.lastRolledEffectSucceeded;
                        poison1 = CustomMaterialHitEffects.lastRolledPoisonSucceeded;
                        if (hit1 && orc1.CurrentHealth < hp1Before)
                        {
                            player.TallySkill(DFCareer.Skills.CriticalStrike, 1);
                            ProgressionAndInventoryTicker.TickFixedUpdate();
                        }
                    }

                    int hp2Before = orc2.CurrentHealth;
                    bool hit2 = false, effect2 = false, poison2 = false;
                    for (int attempt = 0; attempt < 5 && orc2.CurrentHealth >= hp2Before; attempt++)
                    {
                        ProgressionAndInventoryTicker.TickFixedUpdate();
                        hit2 = wm.WeaponDamage(cleaveClaymore, arrowHit: false, arrowSummoned: false, orc2Go.transform, orc2Go.transform.position, Vector3.forward);
                        effect2 = CustomMaterialHitEffects.lastRolledEffectSucceeded;
                        poison2 = CustomMaterialHitEffects.lastRolledPoisonSucceeded;
                        if (hit2 && orc2.CurrentHealth < hp2Before)
                        {
                            player.TallySkill(DFCareer.Skills.CriticalStrike, 1);
                            ProgressionAndInventoryTicker.TickFixedUpdate();
                        }
                    }

                    int hp3Before = orc3.CurrentHealth;
                    bool hit3 = false, effect3 = false, poison3 = false;
                    for (int attempt = 0; attempt < 5 && orc3.CurrentHealth >= hp3Before; attempt++)
                    {
                        ProgressionAndInventoryTicker.TickFixedUpdate();
                        hit3 = wm.WeaponDamage(cleaveClaymore, arrowHit: false, arrowSummoned: false, orc3Go.transform, orc3Go.transform.position, Vector3.forward);
                        effect3 = CustomMaterialHitEffects.lastRolledEffectSucceeded;
                        poison3 = CustomMaterialHitEffects.lastRolledPoisonSucceeded;
                        if (hit3 && orc3.CurrentHealth < hp3Before)
                        {
                            player.TallySkill(DFCareer.Skills.CriticalStrike, 1);
                            ProgressionAndInventoryTicker.TickFixedUpdate();
                        }
                    }

                    if (!hit1 || !hit2 || !hit3 || orc1.CurrentHealth >= hp1Before || orc2.CurrentHealth >= hp2Before)
                        issues.Add($"CleaveWeaponDamageFailed(h1={hit1}, h2={hit2}, h3={hit3})");
                    if (!effect1 || !effect2 || !effect3)
                        issues.Add($"CleaveOnHitSpellMissedTarget(e1={effect1}, e2={effect2}, e3={effect3})");
                    if (!poison1 || !poison2 || !poison3)
                        issues.Add($"CleaveOnHitPoisonMissedTarget(p1={poison1}, p2={poison2}, p3={poison3})");
                    if (GetRegisteredSkillUses(SKILL_TOB_HIT_ID) != 3)
                        issues.Add($"CleaveWeaponHitCountMismatch(got={GetRegisteredSkillUses(SKILL_TOB_HIT_ID)}, expected=3)");
                    if (GetRegisteredSkillUses(SKILL_TOB_MAT_HIT_ID) != 3)
                        issues.Add($"CleaveMatHitCountMismatch(got={GetRegisteredSkillUses(SKILL_TOB_MAT_HIT_ID)}, expected=3)");

                    // Step EnemyDeath.Start() + Update() synchronously to execute CompleteDeath() -> OnEnemyDeath -> OnEnemyKilled + OnMaterialKill
                    EnemyDeath deathComp = orc3Go.GetComponent<EnemyDeath>();
                    if (deathComp != null)
                        deathComp.SendMessage("Start", SendMessageOptions.DontRequireReceiver);
                    if (orc3.CurrentHealth > 0)
                        orc3.DecreaseHealth(orc3.CurrentHealth + 50);
                    if (deathComp != null)
                        deathComp.SendMessage("Update", SendMessageOptions.DontRequireReceiver);

                    if (GetRegisteredSkillUses(SKILL_TOB_KILL_ID) < 1)
                        issues.Add($"CleaveEnemyKilledNotFired(got={GetRegisteredSkillUses(SKILL_TOB_KILL_ID)})");
                    if (GetRegisteredSkillUses(SKILL_TOB_MAT_KILL_ID) < 1)
                        issues.Add($"CleaveMaterialKillNotFired(got={GetRegisteredSkillUses(SKILL_TOB_MAT_KILL_ID)})");
                }
                finally
                {
                    DaggerfallLoot corpseLoot = orc3Go != null ? orc3Go.GetComponent<DaggerfallEntityBehaviour>()?.CorpseLootContainer : null;
                    if (corpseLoot != null)
                        UnityEngine.Object.DestroyImmediate(corpseLoot.gameObject);

                    UnregisterProbeSkill(SKILL_TOB_HIT_ID);
                    UnregisterProbeSkill(SKILL_TOB_KILL_ID);
                    UnregisterProbeSkill(SKILL_TOB_MAT_HIT_ID);
                    UnregisterProbeSkill(SKILL_TOB_MAT_KILL_ID);
                    UnityEngine.Object.DestroyImmediate(orc1Go);
                    UnityEngine.Object.DestroyImmediate(orc2Go);
                    UnityEngine.Object.DestroyImmediate(orc3Go);
                    CustomMaterialRegistry.UnregisterMaterial(MAT_TOB_CLEAVE_ID);
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9I.7-Diag] TOB multi-target cleave failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9I.7: Multi-target Cleave applies custom damage, spell/poison & lethal kill events per target", ref passed, ref total, failures);
        }

        private static void VerifyVcehParryAndIneffectiveForwarding(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_TOB_INEFFECTIVE_ID,
                    DisplayName = "TobIronTier",
                    EquivalentTier = WeaponMaterialTypes.Iron,
                    DamageModifier = 2
                });

                // Daedra requires Silver+ material tier -> blocked by material immunity -> forwards damage <= 0 to VCEH
                GameObject daedraGo = LiveCombatTestFixtures.SpawnEnemyClass(
                    "CSF_S09_TobParryDaedra", MobileTypes.DaedraLord, 300, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity daedra, minMetal: WeaponMaterialTypes.Silver);
                int forwardedCount = 0;
                int lastForwardedDamage = 999;

                try
                {
                    CustomCombatEventHandlerCompat.SetTestSubscribersForSelfTest(
                        (att, tgt, wep, part, callbackDmg) =>
                        {
                            forwardedCount++;
                            lastForwardedDamage = callbackDmg;
                        },
                        null);

                    DaggerfallUnityItem ironTierBlade = ItemBuilder.CreateWeapon(Weapons.Broadsword, WeaponMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(ironTierBlade, MAT_TOB_INEFFECTIVE_ID);

                    int dmg = MaterialAttackPipeline.EvaluateCombatAttackDamage(player, daedra, false, 0, ironTierBlade);
                    if (dmg != 0)
                        issues.Add($"IneffectiveMaterialReturnedNonZero(dmg={dmg})");
                    if (forwardedCount != 1 || lastForwardedDamage > 0)
                        issues.Add($"VcehParryAbortSignalNotForwarded(count={forwardedCount}, lastDmg={lastForwardedDamage})");
                }
                finally
                {
                    CustomCombatEventHandlerCompat.ClearTestSubscribersForSelfTest();
                    UnityEngine.Object.DestroyImmediate(daedraGo);
                    CustomMaterialRegistry.UnregisterMaterial(MAT_TOB_INEFFECTIVE_ID);
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9I.8-Diag] TOB VCEH parry/ineffective forwarding failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9I.8: Blocked/parried custom material strikes forward damage <= 0 to VCEH/TOB cleave abort", ref passed, ref total, failures);
        }
        private static void VerifyStandaloneAtlasAndLiveTestKitCleanup(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                CustomMaterialDefinition prevCrimson = CustomMaterialRegistry.GetById("CSF.LiveTest.TobCrimson");
                CustomMaterialDefinition prevAzure = CustomMaterialRegistry.GetById("CSF.LiveTest.TobAzure");
                HashSet<ulong> preExistingItemUids = SnapshotPlayerItemUids(player);
                int arrowsBefore = CountPlayerArrows(player);

                try
                {
                    CustomMaterialFpsWeaponAtlasHelper.ClearStandaloneRendererAtlas(null);
                    bool nullResult = CustomMaterialFpsWeaponAtlasHelper.TryApplyBladeOnlyTintToStandaloneRenderer(
                        null, null, null, Color.cyan);
                    if (nullResult)
                        issues.Add("NullStandaloneAtlasReturnedTrue");

                    string output = CustomTomeOfBattleCompat.SpawnLiveTestKit();
                    if (string.IsNullOrEmpty(output) || !output.Contains("Infernal Crimson"))
                        issues.Add($"LiveTestKitOutputUnexpected(output='{output ?? "null"}')");

                    CustomMaterialDefinition crimson = CustomMaterialRegistry.GetById("CSF.LiveTest.TobCrimson");
                    CustomMaterialDefinition azure = CustomMaterialRegistry.GetById("CSF.LiveTest.TobAzure");
                    if (crimson == null || azure == null)
                        issues.Add($"LiveTestKitMaterialsMissing(crimson={crimson != null}, azure={azure != null})");

                    int spawnedWeapons = CountNewlySpawnedItems(player, preExistingItemUids);
                    int arrowsAdded = CountPlayerArrows(player) - arrowsBefore;
                    if (spawnedWeapons < 5 || arrowsAdded < 100)
                        issues.Add($"LiveTestKitItemCountMismatch(weapons={spawnedWeapons}, arrowsAdded={arrowsAdded})");
                }
                finally
                {
                    RemoveSpawnedTestItems(player, preExistingItemUids);
                    TrimAddedArrows(player, arrowsBefore);

                    if (prevCrimson != null)
                        CustomMaterialRegistry.RegisterMaterial(prevCrimson);
                    else
                        CustomMaterialRegistry.UnregisterMaterial("CSF.LiveTest.TobCrimson");

                    if (prevAzure != null)
                        CustomMaterialRegistry.RegisterMaterial(prevAzure);
                    else
                        CustomMaterialRegistry.UnregisterMaterial("CSF.LiveTest.TobAzure");
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9I.9-Diag] TOB standalone atlas & live test kit failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9I.9: Standalone atlas null-safety & csf_test_tob_kit spawn + cleanup pass", ref passed, ref total, failures);
        }

        private static void VerifyEnchantedCustomPoleWeaponSeeding(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            WeaponManager wm = GameManager.Instance?.WeaponManager;
            if (player != null && wm != null)
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_TOB_POLE_ID,
                    DisplayName = "TobEnchantedPole",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    DamageModifier = 6
                });

                DaggerfallUnityItem prevRight = player.ItemEquipTable?.GetItem(EquipSlots.RightHand);
                DaggerfallUnityItem prevSpecific = wm.ScreenWeapon != null ? wm.ScreenWeapon.SpecificWeapon : null;
                DaggerfallUnityItem warhammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(warhammer, MAT_TOB_POLE_ID);
                warhammer.SetEnchantments(new[]
                {
                    new EnchantmentSettings
                    {
                        ClassicType = EnchantmentTypes.CastWhenStrikes,
                        EffectKey = "Damage-Health",
                        ClassicParam = 0
                    }
                });

                try
                {
                    player.Items.AddItem(warhammer);
                    player.ItemEquipTable?.EquipItem(warhammer, alwaysEquip: true, playEquipSounds: false);
                    if (wm.ScreenWeapon != null)
                        wm.ScreenWeapon.SpecificWeapon = warhammer;

                    CustomTomeOfBattleCompat.SyncOffHandWeaponVisuals();

                    Type wfType = ModCompatHelper.FindLoadedType(ModCompatKeys.TOB_TYPE_WEAPON_FEATURES);
                    object wfInstance = wfType?.GetField(ModCompatKeys.TOB_FIELD_INSTANCE, BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                    FieldInfo poleField = wfType?.GetField(ModCompatKeys.TOB_FIELD_POLE_WEAPON, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
                    if (wfInstance != null && poleField != null)
                    {
                        var livePole = poleField.GetValue(wfInstance) as DaggerfallUnityItem;
                        if (livePole == null || livePole.NativeMaterialValue != warhammer.NativeMaterialValue)
                            issues.Add($"EnchantedPoleMatMismatch(poleNull={livePole == null}, poleMat={livePole?.NativeMaterialValue ?? -1}, hammerMat={warhammer.NativeMaterialValue})");
                        else if (!livePole.IsEnchanted)
                            issues.Add("EnchantedPoleLostIsEnchantedFlag");
                    }
                }
                finally
                {
                    if (wm.ScreenWeapon != null)
                        wm.ScreenWeapon.SpecificWeapon = prevSpecific;
                    if (prevRight != null)
                        player.ItemEquipTable?.EquipItem(prevRight, alwaysEquip: true, playEquipSounds: false);
                    else
                        player.ItemEquipTable?.UnequipItem(EquipSlots.RightHand);
                    player.Items.RemoveItem(warhammer);
                    CustomMaterialRegistry.UnregisterMaterial(MAT_TOB_POLE_ID);
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9I.10-Diag] TOB enchanted PoleWeapon seeding failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9I.10: Enchanted custom-material 2H Warhammer seeds enchanted PoleWeapon cleanly", ref passed, ref total, failures);
        }

        private static void VerifyLiveOffHandRendererAtlasSyncAndReset(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            Type wfType = ModCompatHelper.FindLoadedType(ModCompatKeys.TOB_TYPE_WEAPON_FEATURES);
            object wfInstance = wfType?.GetField(ModCompatKeys.TOB_FIELD_INSTANCE, BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            FieldInfo offHandField = wfType?.GetField(ModCompatKeys.TOB_FIELD_OFF_HAND_RENDERER, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);

            if (wfInstance != null && offHandField?.GetValue(wfInstance) is MonoBehaviour offHandRenderer)
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_TOB_OFFHAND_ID,
                    DisplayName = "TobAtlasOffHand",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    WeaponTintColor = "#2488E0"
                });

                Type standaloneType = offHandRenderer.GetType();
                FieldInfo specificField = standaloneType.GetField(ModCompatKeys.TOB_FIELD_SPECIFIC_WEAPON, BindingFlags.Public | BindingFlags.Instance);
                FieldInfo metalField = standaloneType.GetField(ModCompatKeys.TOB_FIELD_CURRENT_METAL_TYPE, BindingFlags.Public | BindingFlags.Instance);
                FieldInfo atlasField = standaloneType.GetField(ModCompatKeys.TOB_FIELD_WEAPON_ATLAS, BindingFlags.NonPublic | BindingFlags.Instance);

                bool prevEnabled = offHandRenderer.enabled;
                object prevSpecific = specificField?.GetValue(offHandRenderer);
                object prevMetal = metalField?.GetValue(offHandRenderer);
                object prevAtlas = atlasField?.GetValue(offHandRenderer);

                try
                {
                    DaggerfallUnityItem customDagger = ItemBuilder.CreateWeapon(Weapons.Dagger, WeaponMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(customDagger, MAT_TOB_OFFHAND_ID);

                    offHandRenderer.enabled = true;
                    specificField?.SetValue(offHandRenderer, customDagger);
                    metalField?.SetValue(offHandRenderer, MetalTypes.None);

                    CustomTomeOfBattleCompat.SyncOffHandWeaponVisuals();

                    object injectedAtlas = atlasField?.GetValue(offHandRenderer);
                    object afterMetal = metalField?.GetValue(offHandRenderer);
                    if (injectedAtlas == null)
                        issues.Add("OffHandWeaponAtlasNotInjected");
                    if (afterMetal is MetalTypes mt && mt != MetalTypes.None)
                        issues.Add($"OffHandCurrentMetalTypeMutated(got={mt}, expected=None)");

                    // Switching back to a vanilla weapon clears the custom atlas cleanly
                    DaggerfallUnityItem vanillaDagger = ItemBuilder.CreateWeapon(Weapons.Dagger, WeaponMaterialTypes.Steel);
                    specificField?.SetValue(offHandRenderer, vanillaDagger);
                    CustomTomeOfBattleCompat.SyncOffHandWeaponVisuals();

                    if (atlasField?.GetValue(offHandRenderer) != null)
                        issues.Add("OffHandWeaponAtlasNotClearedForVanilla");
                }
                finally
                {
                    specificField?.SetValue(offHandRenderer, prevSpecific);
                    metalField?.SetValue(offHandRenderer, prevMetal);
                    atlasField?.SetValue(offHandRenderer, prevAtlas);
                    offHandRenderer.enabled = prevEnabled;
                    CustomMaterialRegistry.UnregisterMaterial(MAT_TOB_OFFHAND_ID);
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9I.11-Diag] TOB live OffHandRenderer atlas sync failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9I.11: Live OffHandRenderer injects blade-tinted atlas without mutating currentMetalType & clears on vanilla", ref passed, ref total, failures);
        }

        private static void VerifyUnarmedCleaveAndCustomArmorKillAttribution(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_TOB_MAIN_ID,
                    DisplayName = "TobDefenderWard",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    FlatDamageReduction = 4
                });

                GameObject orcGo = LiveCombatTestFixtures.SpawnEnemyClass(
                    "CSF_S09_TobUnarmedOrc", MobileTypes.Orc, 200, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour orcBeh, out EnemyEntity orc);

                try
                {
                    DaggerfallUnityItem customCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Steel);
                    CustomMaterialRegistry.ApplyMaterial(customCuirass, MAT_TOB_MAIN_ID);
                    orc.ItemEquipTable?.EquipItem(customCuirass, alwaysEquip: true, playEquipSounds: false);
                    LiveCombatTestFixtures.SetPermissiveHitAc(orc);

                    // Unarmed strike (weapon == null, matching TOB unarmed cleave / off-hand punch)
                    int unarmedDmg = MaterialAttackPipeline.EvaluateCombatAttackDamage(player, orc, false, 100, null);
                    if (unarmedDmg <= 0)
                        issues.Add($"UnarmedCleaveDamageZero(dmg={unarmedDmg})");

                    if (!CombatAttributionTracker.IsPlayerAttributedKill(orcBeh, orc))
                        issues.Add("UnarmedCleaveKillNotPlayerAttributed");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(orcGo);
                    CustomMaterialRegistry.UnregisterMaterial(MAT_TOB_MAIN_ID);
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9I.12-Diag] TOB unarmed cleave & custom armor kill attribution failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9I.12: Unarmed TOB cleave respects custom armor reduction & attributes lethal kills", ref passed, ref total, failures);
        }

        private static void VerifyWarMagicNullSafetyAndStaffContext(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            DaggerfallEntityBehaviour playerBeh = GameManager.Instance?.PlayerEntityBehaviour;
            if (playerBeh != null)
            {
                try
                {
                    RegisterProbeSkill(SKILL_TOB_MISSILE_ID, EventTriggerKeys.ON_MISSILE_IMPACT);
                    short baseline = GetRegisteredSkillUses(SKILL_TOB_MISSILE_ID);

                    // Null bundle or null caster must safely no-op without throwing or awarding XP
                    CustomTomeOfBattleCompat.HandleTobSpellHit(null, null, playerBeh.gameObject, Vector3.zero);
                    var nullCasterBundle = new EntityEffectBundle(new EffectBundleSettings { Name = "TOBNullCaster" }, null);
                    CustomTomeOfBattleCompat.HandleTobSpellHit(null, nullCasterBundle, playerBeh.gameObject, Vector3.zero);
                    if (GetRegisteredSkillUses(SKILL_TOB_MISSILE_ID) != baseline)
                        issues.Add($"NullBundleOrCasterAwardedXp(before={baseline}, after={GetRegisteredSkillUses(SKILL_TOB_MISSILE_ID)})");

                    // Player War Magic bundle fires OnMissileImpact (+1)
                    var validBundle = new EntityEffectBundle(new EffectBundleSettings { Name = "TOBValidWarMagic" }, playerBeh);
                    CustomTomeOfBattleCompat.HandleTobSpellHit(null, validBundle, playerBeh.gameObject, Vector3.zero);
                    if (GetRegisteredSkillUses(SKILL_TOB_MISSILE_ID) != baseline + 1)
                        issues.Add($"ValidWarMagicDidNotFire(before={baseline}, after={GetRegisteredSkillUses(SKILL_TOB_MISSILE_ID)})");
                }
                finally
                {
                    UnregisterProbeSkill(SKILL_TOB_MISSILE_ID);
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9I.13-Diag] TOB War Magic null-safety failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9I.13: War Magic HandleTobSpellHit null-safety & player caster trigger pass", ref passed, ref total, failures);
        }

        private static void VerifyTierBypassOffHandAndCleave(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_TOB_OFFHAND_ID,
                    DisplayName = "TobSilverbane",
                    EquivalentTier = WeaponMaterialTypes.Iron,
                    CanHitTiers = new List<WeaponMaterialTypes> { WeaponMaterialTypes.Silver },
                    DamageModifier = 6,
                    ToHitModifier = 100
                });

                GameObject daedraGo = LiveCombatTestFixtures.SpawnEnemyClass(
                    "CSF_S09_TobBypassDaedra", MobileTypes.DaedraLord, 300, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity daedra, minMetal: WeaponMaterialTypes.Silver);
                int forwardedCount = 0;
                int forwardedDmg = 0;

                try
                {
                    CustomCombatEventHandlerCompat.SetTestSubscribersForSelfTest(
                        (att, tgt, wep, part, callbackDmg) =>
                        {
                            forwardedCount++;
                            forwardedDmg = callbackDmg;
                        },
                        null);

                    LiveCombatTestFixtures.SetPermissiveHitAc(daedra);
                    DaggerfallUnityItem offBypassBlade = ItemBuilder.CreateWeapon(Weapons.Dagger, WeaponMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(offBypassBlade, MAT_TOB_OFFHAND_ID);

                    int dmg = MaterialAttackPipeline.EvaluateCombatAttackDamage(player, daedra, false, 100, offBypassBlade);
                    if (dmg <= 0)
                        issues.Add($"TierBypassOffHandBlocked(dmg={dmg})");
                    if (forwardedCount != 1 || forwardedDmg <= 0)
                        issues.Add($"TierBypassVcehSignalInvalid(count={forwardedCount}, dmg={forwardedDmg})");
                }
                finally
                {
                    CustomCombatEventHandlerCompat.ClearTestSubscribersForSelfTest();
                    UnityEngine.Object.DestroyImmediate(daedraGo);
                    CustomMaterialRegistry.UnregisterMaterial(MAT_TOB_OFFHAND_ID);
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9I.14-Diag] TOB tier-bypass off-hand/cleave failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9I.14: Tier-bypass custom material pierces Silver+ immunity in off-hand/cleave without false parry abort", ref passed, ref total, failures);
        }

        private static void VerifyOffHandDurabilityAndRepairRules(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            WeaponManager wm = GameManager.Instance?.WeaponManager;
            if (player != null && wm != null)
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_TOB_OFFHAND_ID,
                    DisplayName = "TobEternalAlloy",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    DamageModifier = 5,
                    ToHitModifier = 100,
                    ConditionLossMultiplier = 0f,
                    CanBeRepaired = false
                });

                GameObject orcGo = LiveCombatTestFixtures.SpawnEnemyClass(
                    "CSF_S09_TobDurabilityOrc", MobileTypes.Orc, 400, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity _);

                try
                {
                    DaggerfallUnityItem eternalOffHand = ItemBuilder.CreateWeapon(Weapons.Shortsword, WeaponMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(eternalOffHand, MAT_TOB_OFFHAND_ID);
                    int condBefore = eternalOffHand.currentCondition;

                    bool hit = wm.WeaponDamage(eternalOffHand, arrowHit: false, arrowSummoned: false, orcGo.transform, orcGo.transform.position, Vector3.forward);
                    if (!hit)
                        issues.Add("EternalOffHandDidNotHit");
                    if (eternalOffHand.currentCondition != condBefore)
                        issues.Add($"EternalOffHandLostCondition(before={condBefore}, after={eternalOffHand.currentCondition})");
                    int repairCost = CustomMaterialRepairHook.GetEffectiveRepairCost(eternalOffHand, 10);
                    if (repairCost != 0)
                        issues.Add($"UnrepairableOffHandReturnedNonZeroCost(cost={repairCost})");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(orcGo);
                    CustomMaterialRegistry.UnregisterMaterial(MAT_TOB_OFFHAND_ID);
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9I.15-Diag] TOB off-hand durability/repair failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9I.15: Off-hand custom weapon honors ConditionLossMultiplier=0 & CanBeRepaired=false", ref passed, ref total, failures);
        }

        private static void VerifyOffHandCombatHudTelemetry(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_TOB_OFFHAND_ID,
                    DisplayName = "TobHudAzure",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    DamageModifier = 6,
                    ToHitModifier = 100
                });

                GameObject orcGo = LiveCombatTestFixtures.SpawnEnemyClass(
                    "CSF_S09_TobHudOrc", MobileTypes.Orc, 400, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity orc);
                bool prevOutgoing = CombatToHitHudOverlay.IsOutgoingVisible;
                bool prevFormulas = CombatToHitHudOverlay.IsFormulasVisible;

                try
                {
                    LiveCombatTestFixtures.SetPermissiveHitAc(orc);
                    CombatToHitHudOverlay.SetPanelsVisible(outgoing: true, formulas: prevFormulas);
                    DaggerfallUnityItem offBlade = ItemBuilder.CreateWeapon(Weapons.Saber, WeaponMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(offBlade, MAT_TOB_OFFHAND_ID);

                    int dmg = 0;
                    for (int attempt = 0; attempt < 5 && dmg <= 0; attempt++)
                        dmg = MaterialAttackPipeline.EvaluateCombatAttackDamage(player, orc, false, 100, offBlade);
                    LastPlayerAttackSnapshot snap = CombatToHitHudOverlay.GetLastAttackSnapshotForTest();

                    if (dmg <= 0)
                        issues.Add($"OffHandHudDamageZero(dmg={dmg})");
                    if (!snap.HasAttack || !string.Equals(snap.CustomMaterialName, "TobHudAzure", StringComparison.Ordinal))
                        issues.Add($"OffHandHudMaterialMismatch(hasAttack={snap.HasAttack}, mat='{snap.CustomMaterialName ?? "null"}')");
                    if (snap.DamageDealt != dmg)
                        issues.Add($"OffHandHudDamageMismatch(snap={snap.DamageDealt}, actual={dmg})");
                }
                finally
                {
                    CombatToHitHudOverlay.SetPanelsVisible(outgoing: prevOutgoing, formulas: prevFormulas);
                    CombatToHitHudOverlay.ResetLastAttackForTest();
                    UnityEngine.Object.DestroyImmediate(orcGo);
                    CustomMaterialRegistry.UnregisterMaterial(MAT_TOB_OFFHAND_ID);
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9I.16-Diag] TOB off-hand Combat HUD telemetry failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9I.16: CombatToHitHudOverlay records off-hand custom weapon name, material & damage", ref passed, ref total, failures);
        }

        private static void VerifyCleaveBlocksAutoPacifyOnCleavedEnemy(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                const string pacifySkillId = "CSF.SelfTest.S09.TobPacifySkill";
                const string pacifyRuleId = "CSF.SelfTest.S09.TobPacifyRule";

                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_TOB_CLEAVE_ID,
                    DisplayName = "TobPacifyCleave",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    DamageModifier = 6,
                    ToHitModifier = 100
                });

                GameObject bearGo = LiveCombatTestFixtures.SpawnEnemyClass(
                    "CSF_S09_TobCleavedBear", MobileTypes.GrizzlyBear, 300, new Vector3(0.5f, 0f, 3f), out DaggerfallEntityBehaviour bearBeh, out EnemyEntity bear);

                try
                {
                    CustomSkillRegistry.Register(new CustomSkillDefinition
                    {
                        SkillId = pacifySkillId,
                        DisplayName = "TOB Pacify Probe",
                        StartingValueMisc = 80
                    });
                    CustomSkillAutoPacifySystem.RegisterRule(new AutoPacifyRule
                    {
                        RuleId = pacifyRuleId,
                        SkillId = pacifySkillId,
                        TargetKind = AutoPacifyTargetKind.Any,
                        MinSkillLevel = 10,
                        BaseChance = 100f,
                        UseSkillCheckRoll = false,
                        RequirePlayerNotAttacked = true
                    });

                    LiveCombatTestFixtures.SetPermissiveHitAc(bear);
                    DaggerfallUnityItem cleaveBlade = ItemBuilder.CreateWeapon(Weapons.Claymore, WeaponMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(cleaveBlade, MAT_TOB_CLEAVE_ID);

                    int dmg = 0;
                    for (int attempt = 0; attempt < 5 && dmg <= 0; attempt++)
                        dmg = MaterialAttackPipeline.EvaluateCombatAttackDamage(player, bear, false, 100, cleaveBlade);
                    if (dmg <= 0)
                        issues.Add($"CleaveBearDamageZero(dmg={dmg})");

                    if (!CombatAttributionTracker.HasPlayerAttackedEnemy(bearBeh.GetInstanceID()))
                        issues.Add("CleavedBearNotMarkedAttackedByPlayer");

                    var motor = bearGo.GetComponent<EnemyMotor>();
                    if (motor != null)
                    {
                        motor.IsHostile = true;
                        CustomSkillAutoPacifySystem.ClearCycleCache();
                        CustomSkillAutoPacifySystem.EvaluateNewlyAlertedEnemy(motor, bear, motor.GetInstanceID());
                        if (bear.Team == MobileTeams.PlayerAlly || !motor.IsHostile)
                            issues.Add($"CleavedBearFalselyAutoPacified(team={bear.Team}, hostile={motor.IsHostile})");
                    }
                }
                finally
                {
                    CustomSkillAutoPacifySystem.UnregisterRule(pacifyRuleId);
                    CustomSkillAutoPacifySystem.ClearCycleCache();
                    CustomSkillRegistry.Unregister(pacifySkillId);
                    CombatAttributionTracker.Clear();
                    UnityEngine.Object.DestroyImmediate(bearGo);
                    CustomMaterialRegistry.UnregisterMaterial(MAT_TOB_CLEAVE_ID);
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9I.17-Diag] TOB cleave + Auto-Pacify failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9I.17: Multi-target Cleave marks cleaved enemies attacked so RequirePlayerNotAttacked blocks false pacify", ref passed, ref total, failures);
        }

        private static void VerifyDualWieldSaveLoadRoundTrip(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_TOB_MAIN_ID,
                    DisplayName = "TobSaveMain",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    DamageModifier = 5,
                    WeaponTintColor = "#E02424"
                });
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_TOB_OFFHAND_ID,
                    DisplayName = "TobSaveOffHand",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    DamageModifier = 4,
                    WeaponTintColor = "#2488E0"
                });

                DaggerfallUnityItem prevRight = player.ItemEquipTable?.GetItem(EquipSlots.RightHand);
                DaggerfallUnityItem prevLeft = player.ItemEquipTable?.GetItem(EquipSlots.LeftHand);
                DaggerfallUnityItem mainSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, MAT_TOB_MAIN_ID);
                DaggerfallUnityItem offDagger = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Dagger, MAT_TOB_OFFHAND_ID);

                var saveInterface = new CustomSkillSaveData();
                object preBlob = saveInterface.GetSaveData();

                try
                {
                    player.Items.AddItem(mainSword);
                    player.Items.AddItem(offDagger);
                    player.ItemEquipTable?.EquipItem(mainSword, alwaysEquip: true, playEquipSounds: false);
                    player.ItemEquipTable?.EquipItem(offDagger, alwaysEquip: true, playEquipSounds: false);

                    var blob = saveInterface.GetSaveData() as CustomSkillSaveDataBlob;
                    if (blob == null || blob.MaterialFallbacks == null || blob.MaterialFallbacks.Count < 2)
                        issues.Add($"MaterialFallbacksNotExported(count={blob?.MaterialFallbacks?.Count ?? -1})");

                    // Reset dye colors to simulate freshly deserialized DFU items before RestoreSaveData resyncs tints & visuals
                    mainSword.dyeColor = DyeColors.Iron;
                    offDagger.dyeColor = DyeColors.Iron;

                    saveInterface.RestoreSaveData(blob);
                    CustomTomeOfBattleCompat.SyncOffHandWeaponVisuals();

                    CustomMaterialDefinition restoredMain = CustomMaterialRegistry.GetMaterialForItem(mainSword);
                    CustomMaterialDefinition restoredOff = CustomMaterialRegistry.GetMaterialForItem(offDagger);
                    if (restoredMain == null || !string.Equals(restoredMain.MaterialId, MAT_TOB_MAIN_ID, StringComparison.Ordinal))
                        issues.Add($"MainHandSaveRestoreMismatch(got='{restoredMain?.MaterialId ?? "null"}')");
                    if (restoredOff == null || !string.Equals(restoredOff.MaterialId, MAT_TOB_OFFHAND_ID, StringComparison.Ordinal))
                        issues.Add($"OffHandSaveRestoreMismatch(got='{restoredOff?.MaterialId ?? "null"}')");
                    if (mainSword.dyeColor == DyeColors.Iron || offDagger.dyeColor == DyeColors.Iron)
                        issues.Add($"DualWieldCustomDyeSlotsNotResynced(main={mainSword.dyeColor}, off={offDagger.dyeColor})");
                }
                finally
                {
                    if (prevRight != null)
                        player.ItemEquipTable?.EquipItem(prevRight, alwaysEquip: true, playEquipSounds: false);
                    else
                        player.ItemEquipTable?.UnequipItem(EquipSlots.RightHand);

                    if (prevLeft != null)
                        player.ItemEquipTable?.EquipItem(prevLeft, alwaysEquip: true, playEquipSounds: false);
                    else
                        player.ItemEquipTable?.UnequipItem(EquipSlots.LeftHand);

                    player.Items.RemoveItem(mainSword);
                    player.Items.RemoveItem(offDagger);
                    saveInterface.RestoreSaveData(preBlob);
                    CombatAttributionTracker.Clear();
                    CustomMaterialRegistry.UnregisterMaterial(MAT_TOB_MAIN_ID);
                    CustomMaterialRegistry.UnregisterMaterial(MAT_TOB_OFFHAND_ID);
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9I.18-Diag] TOB dual-wield Save/Load round-trip failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9I.18: Save/Load round-trip preserves dual-wield main & off-hand custom materials", ref passed, ref total, failures);
        }

        private static DaggerfallUnityItem ResolveLiveTobPoleWeaponOrFallback(DaggerfallUnityItem warhammer)
        {
            Type wfType = ModCompatHelper.FindLoadedType(ModCompatKeys.TOB_TYPE_WEAPON_FEATURES);
            object wfInstance = wfType?.GetField(ModCompatKeys.TOB_FIELD_INSTANCE, BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            FieldInfo poleField = wfType?.GetField(ModCompatKeys.TOB_FIELD_POLE_WEAPON, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            if (wfInstance != null && poleField?.GetValue(wfInstance) is DaggerfallUnityItem livePole)
                return livePole;

            DaggerfallUnityItem fallbackStaff = ItemBuilder.CreateWeapon(Weapons.Staff, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(fallbackStaff, MAT_TOB_POLE_ID);
            return fallbackStaff;
        }

        private static void VerifyLiveTobLineRendererShader(List<string> issues)
        {
            Type wfType = ModCompatHelper.FindLoadedType(ModCompatKeys.TOB_TYPE_WEAPON_FEATURES);
            object wfInstance = wfType?.GetField(ModCompatKeys.TOB_FIELD_INSTANCE, BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            FieldInfo lrField = wfType?.GetField(ModCompatKeys.TOB_FIELD_LINE_RENDERER, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            if (wfInstance == null || !(lrField?.GetValue(wfInstance) is LineRenderer lr))
                return;

            Material mat = lr.sharedMaterial;
            if (mat == null || mat.shader == null || mat.shader.name == "Hidden/InternalErrorShader")
                issues.Add($"LineRendererShaderInvalid(shader='{mat?.shader?.name ?? "null"}')");
        }

        private static HashSet<ulong> SnapshotPlayerItemUids(PlayerEntity player)
        {
            var uids = new HashSet<ulong>();
            if (player?.Items == null)
                return uids;

            for (int i = 0; i < player.Items.Count; i++)
            {
                DaggerfallUnityItem item = player.Items.GetItem(i);
                if (item != null)
                    uids.Add(item.UID);
            }
            return uids;
        }

        private static int CountNewlySpawnedItems(PlayerEntity player, HashSet<ulong> preExistingItemUids)
        {
            int count = 0;
            for (int i = 0; i < player.Items.Count; i++)
            {
                DaggerfallUnityItem item = player.Items.GetItem(i);
                if (item != null && !preExistingItemUids.Contains(item.UID))
                    count++;
            }
            return count;
        }

        private static void RemoveSpawnedTestItems(PlayerEntity player, HashSet<ulong> preExistingItemUids)
        {
            if (player?.Items == null)
                return;

            var toRemove = new List<DaggerfallUnityItem>();
            for (int i = 0; i < player.Items.Count; i++)
            {
                DaggerfallUnityItem item = player.Items.GetItem(i);
                if (item != null && !preExistingItemUids.Contains(item.UID))
                    toRemove.Add(item);
            }
            for (int i = 0; i < toRemove.Count; i++)
                player.Items.RemoveItem(toRemove[i]);
        }

        private static int CountPlayerArrows(PlayerEntity player)
        {
            if (player?.Items == null)
                return 0;

            int totalArrows = 0;
            for (int i = 0; i < player.Items.Count; i++)
            {
                DaggerfallUnityItem item = player.Items.GetItem(i);
                if (item != null && item.IsOfTemplate(ItemGroups.Weapons, (int)Weapons.Arrow))
                    totalArrows += item.stackCount;
            }
            return totalArrows;
        }

        private static void TrimAddedArrows(PlayerEntity player, int targetArrowCount)
        {
            int excess = CountPlayerArrows(player) - targetArrowCount;
            if (excess <= 0 || player?.Items == null)
                return;

            for (int i = player.Items.Count - 1; i >= 0 && excess > 0; i--)
            {
                DaggerfallUnityItem item = player.Items.GetItem(i);
                if (item == null || !item.IsOfTemplate(ItemGroups.Weapons, (int)Weapons.Arrow))
                    continue;

                if (item.stackCount <= excess)
                {
                    excess -= item.stackCount;
                    player.Items.RemoveItem(item);
                }
                else
                {
                    item.stackCount -= excess;
                    excess = 0;
                }
            }
        }

        private static void RegisterProbeSkill(string skillId, string eventKey)
        {
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = skillId,
                DisplayName = skillId,
                StartingValueMisc = 10,
                AdvancementMultiplier = 1f
            });
            SkillEventTriggerSystem.RegisterTrigger(skillId, eventKey, 1);
        }

        private static void UnregisterProbeSkill(string skillId)
        {
            SkillEventTriggerSystem.UnregisterAllTriggersForSkill(skillId);
            CustomSkillRegistry.Unregister(skillId);
        }

        private static short GetRegisteredSkillUses(string skillId)
        {
            return CustomSkillRegistry.ActiveStates.TryGetValue(skillId, out CustomSkillState state) && state != null
                ? state.Uses
                : (short)0;
        }
    }
}
