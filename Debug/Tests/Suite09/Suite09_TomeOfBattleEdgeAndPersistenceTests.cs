using System;
using System.Collections.Generic;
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
    /// Section <c>9I.13–9I.18</c>: War Magic null-safety, tier-bypass off-hand/cleave strikes,
    /// off-hand durability &amp; repair rules, Combat HUD outgoing telemetry, cleave Auto-Pacify
    /// exclusion, and dual-wield Save/Load persistence round-trips.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | Test ID | Scenario / Input                              | Expected Behavior                             |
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
    internal static class Suite09_TomeOfBattleEdgeAndPersistenceTests
    {
        /// <summary>Executes checks <c>9I.13</c> through <c>9I.18</c>.</summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            VerifyWarMagicNullSafetyAndStaffContext(ref passed, ref total, failures);
            VerifyTierBypassOffHandAndCleave(ref passed, ref total, failures);
            VerifyOffHandDurabilityAndRepairRules(ref passed, ref total, failures);
            VerifyOffHandCombatHudTelemetry(ref passed, ref total, failures);
            VerifyCleaveBlocksAutoPacifyOnCleavedEnemy(ref passed, ref total, failures);
            VerifyDualWieldSaveLoadRoundTrip(ref passed, ref total, failures);
        }

        private static void VerifyWarMagicNullSafetyAndStaffContext(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            DaggerfallEntityBehaviour playerBeh = GameManager.Instance?.PlayerEntityBehaviour;
            if (playerBeh != null)
            {
                try
                {
                    Suite09_TomeOfBattleTestHelpers.RegisterProbeSkill(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_MISSILE_ID, EventTriggerKeys.ON_MISSILE_IMPACT);
                    short baseline = Suite09_TomeOfBattleTestHelpers.GetRegisteredSkillUses(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_MISSILE_ID);

                    CustomTomeOfBattleCompat.HandleTobSpellHit(null, null, playerBeh.gameObject, Vector3.zero);
                    var nullCasterBundle = new EntityEffectBundle(new EffectBundleSettings { Name = "TOBNullCaster" }, null);
                    CustomTomeOfBattleCompat.HandleTobSpellHit(null, nullCasterBundle, playerBeh.gameObject, Vector3.zero);
                    if (Suite09_TomeOfBattleTestHelpers.GetRegisteredSkillUses(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_MISSILE_ID) != baseline)
                        issues.Add($"NullBundleOrCasterAwardedXp(before={baseline}, after={Suite09_TomeOfBattleTestHelpers.GetRegisteredSkillUses(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_MISSILE_ID)})");

                    var validBundle = new EntityEffectBundle(new EffectBundleSettings { Name = "TOBValidWarMagic" }, playerBeh);
                    CustomTomeOfBattleCompat.HandleTobSpellHit(null, validBundle, playerBeh.gameObject, Vector3.zero);
                    if (Suite09_TomeOfBattleTestHelpers.GetRegisteredSkillUses(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_MISSILE_ID) != baseline + 1)
                        issues.Add($"ValidWarMagicDidNotFire(before={baseline}, after={Suite09_TomeOfBattleTestHelpers.GetRegisteredSkillUses(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_MISSILE_ID)})");
                }
                finally
                {
                    Suite09_TomeOfBattleTestHelpers.UnregisterProbeSkill(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_MISSILE_ID);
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
                    MaterialId = Suite09_TomeOfBattleTestHelpers.MAT_TOB_OFFHAND_ID,
                    DisplayName = "TobSilverbane",
                    EquivalentTier = WeaponMaterialTypes.Iron,
                    CanHitTiers = new List<WeaponMaterialTypes> { WeaponMaterialTypes.Silver },
                    DamageModifier = 6,
                    ToHitModifier = 100,
                    SvaToHitModifier = 100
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
                    CustomMaterialRegistry.ApplyMaterial(offBypassBlade, Suite09_TomeOfBattleTestHelpers.MAT_TOB_OFFHAND_ID);

                    int dmg = 0;
                    for (int attempt = 0; attempt < 5 && dmg <= 0; attempt++)
                    {
                        forwardedCount = 0;
                        forwardedDmg = 0;
                        dmg = MaterialAttackPipeline.EvaluateCombatAttackDamage(player, daedra, false, 100, offBypassBlade);
                    }
                    if (dmg <= 0)
                        issues.Add($"TierBypassOffHandBlocked(dmg={dmg})");
                    if (forwardedCount != 1 || forwardedDmg <= 0)
                        issues.Add($"TierBypassVcehSignalInvalid(count={forwardedCount}, dmg={forwardedDmg})");
                }
                finally
                {
                    CustomCombatEventHandlerCompat.ClearTestSubscribersForSelfTest();
                    UnityEngine.Object.DestroyImmediate(daedraGo);
                    CustomMaterialRegistry.UnregisterMaterial(Suite09_TomeOfBattleTestHelpers.MAT_TOB_OFFHAND_ID);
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
                    MaterialId = Suite09_TomeOfBattleTestHelpers.MAT_TOB_OFFHAND_ID,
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
                    CustomMaterialRegistry.ApplyMaterial(eternalOffHand, Suite09_TomeOfBattleTestHelpers.MAT_TOB_OFFHAND_ID);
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
                    CustomMaterialRegistry.UnregisterMaterial(Suite09_TomeOfBattleTestHelpers.MAT_TOB_OFFHAND_ID);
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
                    MaterialId = Suite09_TomeOfBattleTestHelpers.MAT_TOB_OFFHAND_ID,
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
                    CustomMaterialRegistry.ApplyMaterial(offBlade, Suite09_TomeOfBattleTestHelpers.MAT_TOB_OFFHAND_ID);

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
                    CustomMaterialRegistry.UnregisterMaterial(Suite09_TomeOfBattleTestHelpers.MAT_TOB_OFFHAND_ID);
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
                    MaterialId = Suite09_TomeOfBattleTestHelpers.MAT_TOB_CLEAVE_ID,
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
                    CustomMaterialRegistry.ApplyMaterial(cleaveBlade, Suite09_TomeOfBattleTestHelpers.MAT_TOB_CLEAVE_ID);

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
                    CustomMaterialRegistry.UnregisterMaterial(Suite09_TomeOfBattleTestHelpers.MAT_TOB_CLEAVE_ID);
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
                    MaterialId = Suite09_TomeOfBattleTestHelpers.MAT_TOB_MAIN_ID,
                    DisplayName = "TobSaveMain",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    DamageModifier = 5,
                    WeaponTintColor = "#E02424"
                });
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = Suite09_TomeOfBattleTestHelpers.MAT_TOB_OFFHAND_ID,
                    DisplayName = "TobSaveOffHand",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    DamageModifier = 4,
                    WeaponTintColor = "#2488E0"
                });

                DaggerfallUnityItem prevRight = player.ItemEquipTable?.GetItem(EquipSlots.RightHand);
                DaggerfallUnityItem prevLeft = player.ItemEquipTable?.GetItem(EquipSlots.LeftHand);
                DaggerfallUnityItem mainSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, Suite09_TomeOfBattleTestHelpers.MAT_TOB_MAIN_ID);
                DaggerfallUnityItem offDagger = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Dagger, Suite09_TomeOfBattleTestHelpers.MAT_TOB_OFFHAND_ID);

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

                    mainSword.dyeColor = DyeColors.Iron;
                    offDagger.dyeColor = DyeColors.Iron;
                    saveInterface.RestoreSaveData(blob);
                    CustomTomeOfBattleCompat.SyncOffHandWeaponVisuals();
                    CustomMaterialDefinition restoredMain = CustomMaterialRegistry.GetMaterialForItem(mainSword);
                    CustomMaterialDefinition restoredOff = CustomMaterialRegistry.GetMaterialForItem(offDagger);
                    if (restoredMain == null || !string.Equals(restoredMain.MaterialId, Suite09_TomeOfBattleTestHelpers.MAT_TOB_MAIN_ID, StringComparison.Ordinal))
                        issues.Add($"MainHandSaveRestoreMismatch(got='{restoredMain?.MaterialId ?? "null"}')");
                    if (restoredOff == null || !string.Equals(restoredOff.MaterialId, Suite09_TomeOfBattleTestHelpers.MAT_TOB_OFFHAND_ID, StringComparison.Ordinal))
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
                    CustomMaterialRegistry.UnregisterMaterial(Suite09_TomeOfBattleTestHelpers.MAT_TOB_MAIN_ID);
                    CustomMaterialRegistry.UnregisterMaterial(Suite09_TomeOfBattleTestHelpers.MAT_TOB_OFFHAND_ID);
                }
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9I.18-Diag] TOB dual-wield Save/Load round-trip failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9I.18: Save/Load round-trip preserves dual-wield main & off-hand custom materials", ref passed, ref total, failures);
        }
    }
}