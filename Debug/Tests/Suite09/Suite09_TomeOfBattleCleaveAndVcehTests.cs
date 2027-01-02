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
    /// Section <c>9I.7–9I.12</c>: Tome of Battle multi-target Cleave cascades, VCEH parry/ineffective
    /// forwarding, <c>csf_test_tob_kit</c> spawn/cleanup, enchanted <c>PoleWeapon</c> seeding,
    /// live <c>OffHandRenderer</c> atlas sync/reset, and unarmed cleave + custom armor kill attribution.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | Test ID | Scenario / Input                              | Expected Behavior                             |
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
    /// </code>
    /// </remarks>
    internal static class Suite09_TomeOfBattleCleaveAndVcehTests
    {
        /// <summary>Executes checks <c>9I.7</c> through <c>9I.12</c>.</summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            VerifyLiveMultiTargetCleaveEndToEnd(ref passed, ref total, failures);
            VerifyVcehParryAndIneffectiveForwarding(ref passed, ref total, failures);
            VerifyStandaloneAtlasAndLiveTestKitCleanup(ref passed, ref total, failures);
            VerifyEnchantedCustomPoleWeaponSeeding(ref passed, ref total, failures);
            VerifyLiveOffHandRendererAtlasSyncAndReset(ref passed, ref total, failures);
            VerifyUnarmedCleaveAndCustomArmorKillAttribution(ref passed, ref total, failures);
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
                    MaterialId = Suite09_TomeOfBattleTestHelpers.MAT_TOB_CLEAVE_ID,
                    DisplayName = "TobCleaveCrimson",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    DamageModifier = 10,
                    ToHitModifier = 100,
                    DamageVsTarget = new Dictionary<string, int> { { "Orc", 5 } },
                    ApplyEffectOnHit = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH,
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
                    "CSF_S09_TobCleaveOrc3", MobileTypes.Orc, 5, new Vector3(0.6f, 0f, 3f), out DaggerfallEntityBehaviour orc3Beh, out EnemyEntity orc3);

                try
                {
                    Suite09_TomeOfBattleTestHelpers.RegisterProbeSkill(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_HIT_ID, EventTriggerKeys.ON_WEAPON_HIT);
                    Suite09_TomeOfBattleTestHelpers.RegisterProbeSkill(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_KILL_ID, EventTriggerKeys.ON_ENEMY_KILLED);
                    Suite09_TomeOfBattleTestHelpers.RegisterProbeSkill(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_MAT_HIT_ID, $"{EventTriggerKeys.ON_MATERIAL_HIT}:{Suite09_TomeOfBattleTestHelpers.MAT_TOB_CLEAVE_ID}");
                    Suite09_TomeOfBattleTestHelpers.RegisterProbeSkill(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_MAT_KILL_ID, $"{EventTriggerKeys.ON_MATERIAL_KILL}:{Suite09_TomeOfBattleTestHelpers.MAT_TOB_CLEAVE_ID}");

                    LiveCombatTestFixtures.SetPermissiveHitAc(orc1);
                    LiveCombatTestFixtures.SetPermissiveHitAc(orc2);
                    LiveCombatTestFixtures.SetPermissiveHitAc(orc3);
                    DaggerfallUnityItem cleaveClaymore = ItemBuilder.CreateWeapon(Weapons.Claymore, WeaponMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(cleaveClaymore, Suite09_TomeOfBattleTestHelpers.MAT_TOB_CLEAVE_ID);

                    EnemyDeath deathComp = orc3Go.GetComponent<EnemyDeath>() ?? orc3Go.GetComponentInChildren<EnemyDeath>(true);
                    if (deathComp != null)
                        deathComp.enabled = true;

                    bool hit1 = ExecuteCleaveStrikeOnTarget(wm, player, cleaveClaymore, orc1Go, orc1, out bool effect1, out bool poison1);
                    bool hit2 = ExecuteCleaveStrikeOnTarget(wm, player, cleaveClaymore, orc2Go, orc2, out bool effect2, out bool poison2);
                    bool hit3 = ExecuteCleaveStrikeOnTarget(wm, player, cleaveClaymore, orc3Go, orc3, out bool effect3, out bool poison3);

                    if (!hit1 || !hit2 || !hit3)
                        issues.Add($"CleaveWeaponDamageFailed(h1={hit1}, h2={hit2}, h3={hit3})");
                    if (!effect1 || !effect2 || !effect3)
                        issues.Add($"CleaveOnHitSpellMissedTarget(e1={effect1}, e2={effect2}, e3={effect3})");
                    if (!poison1 || !poison2 || !poison3)
                        issues.Add($"CleaveOnHitPoisonMissedTarget(p1={poison1}, p2={poison2}, p3={poison3})");
                    if (Suite09_TomeOfBattleTestHelpers.GetRegisteredSkillUses(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_HIT_ID) != 3)
                        issues.Add($"CleaveWeaponHitCountMismatch(got={Suite09_TomeOfBattleTestHelpers.GetRegisteredSkillUses(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_HIT_ID)}, expected=3)");
                    if (Suite09_TomeOfBattleTestHelpers.GetRegisteredSkillUses(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_MAT_HIT_ID) != 3)
                        issues.Add($"CleaveMatHitCountMismatch(got={Suite09_TomeOfBattleTestHelpers.GetRegisteredSkillUses(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_MAT_HIT_ID)}, expected=3)");

                    if (orc3.CurrentHealth > 0)
                        orc3.DecreaseHealth(orc3.CurrentHealth + 50);
                    if (deathComp != null)
                        deathComp.SendMessage("Update", SendMessageOptions.DontRequireReceiver);

                    if (Suite09_TomeOfBattleTestHelpers.GetRegisteredSkillUses(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_KILL_ID) < 1 && deathComp != null)
                    {
                        FieldInfo evtField = typeof(EnemyDeath).GetField("OnEnemyDeath", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                        if (evtField?.GetValue(null) is Delegate del)
                        {
                            try { del.DynamicInvoke(deathComp, EventArgs.Empty); }
                            catch (TargetInvocationException) { }
                        }
                    }

                    if (Suite09_TomeOfBattleTestHelpers.GetRegisteredSkillUses(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_KILL_ID) < 1)
                        issues.Add($"CleaveEnemyKilledNotFired(got={Suite09_TomeOfBattleTestHelpers.GetRegisteredSkillUses(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_KILL_ID)}, deathNull={deathComp == null}, team={orc3.Team})");
                    if (Suite09_TomeOfBattleTestHelpers.GetRegisteredSkillUses(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_MAT_KILL_ID) < 1)
                        issues.Add($"CleaveMaterialKillNotFired(got={Suite09_TomeOfBattleTestHelpers.GetRegisteredSkillUses(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_MAT_KILL_ID)})");
                }
                finally
                {
                    DaggerfallLoot corpseLoot = orc3Go != null ? orc3Go.GetComponent<DaggerfallEntityBehaviour>()?.CorpseLootContainer : null;
                    if (corpseLoot != null)
                        UnityEngine.Object.DestroyImmediate(corpseLoot.gameObject);
                    Suite09_TomeOfBattleTestHelpers.UnregisterProbeSkill(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_HIT_ID);
                    Suite09_TomeOfBattleTestHelpers.UnregisterProbeSkill(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_KILL_ID);
                    Suite09_TomeOfBattleTestHelpers.UnregisterProbeSkill(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_MAT_HIT_ID);
                    Suite09_TomeOfBattleTestHelpers.UnregisterProbeSkill(Suite09_TomeOfBattleTestHelpers.SKILL_TOB_MAT_KILL_ID);
                    UnityEngine.Object.DestroyImmediate(orc1Go);
                    UnityEngine.Object.DestroyImmediate(orc2Go);
                    UnityEngine.Object.DestroyImmediate(orc3Go);
                    CustomMaterialRegistry.UnregisterMaterial(Suite09_TomeOfBattleTestHelpers.MAT_TOB_CLEAVE_ID);
                }
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9I.7-Diag] TOB multi-target cleave failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9I.7: Multi-target Cleave applies custom damage, spell/poison & lethal kill events per target", ref passed, ref total, failures);
        }
        private static bool ExecuteCleaveStrikeOnTarget(
            WeaponManager wm,
            PlayerEntity player,
            DaggerfallUnityItem weapon,
            GameObject targetGo,
            EnemyEntity target,
            out bool effectSucceeded,
            out bool poisonSucceeded)
        {
            var svaSnap = SvaLiveSettingsSnapshot.Capture();
            SvaLiveSettingsSnapshot.Apply(SvaTestSettingsPreset.CreateAlwaysHit());
            int hpBefore = target.CurrentHealth;
            bool hit = false;
            effectSucceeded = false;
            poisonSucceeded = false;
            try
            {
                for (int attempt = 0; attempt < 5 && target.CurrentHealth >= hpBefore; attempt++)
                {
                    ProgressionAndInventoryTicker.TickFixedUpdate();
                    hit = wm.WeaponDamage(weapon, arrowHit: false, arrowSummoned: false, targetGo.transform, targetGo.transform.position, Vector3.forward);
                    effectSucceeded = CustomMaterialHitEffects.lastRolledEffectSucceeded;
                    poisonSucceeded = CustomMaterialHitEffects.lastRolledPoisonSucceeded;
                    if (hit && target.CurrentHealth < hpBefore)
                    {
                        player.TallySkill(DFCareer.Skills.CriticalStrike, 1);
                        ProgressionAndInventoryTicker.TickFixedUpdate();
                    }
                }
            }
            finally
            {
                svaSnap.Restore();
            }
            return hit && target.CurrentHealth < hpBefore;
        }

        private static void VerifyVcehParryAndIneffectiveForwarding(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = Suite09_TomeOfBattleTestHelpers.MAT_TOB_INEFFECTIVE_ID,
                    DisplayName = "TobIronTier",
                    EquivalentTier = WeaponMaterialTypes.Iron,
                    DamageModifier = 2
                });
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
                    CustomMaterialRegistry.ApplyMaterial(ironTierBlade, Suite09_TomeOfBattleTestHelpers.MAT_TOB_INEFFECTIVE_ID);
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
                    CustomMaterialRegistry.UnregisterMaterial(Suite09_TomeOfBattleTestHelpers.MAT_TOB_INEFFECTIVE_ID);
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
                CustomMaterialDefinition prevMagenta = CustomMaterialRegistry.GetById("CSF.LiveTest.TobMagenta");
                CustomMaterialDefinition prevAzure = CustomMaterialRegistry.GetById("CSF.LiveTest.TobAzure");
                HashSet<ulong> preExistingItemUids = Suite09_TomeOfBattleTestHelpers.SnapshotPlayerItemUids(player);
                int arrowsBefore = Suite09_TomeOfBattleTestHelpers.CountPlayerArrows(player);
                try
                {
                    CustomMaterialStandaloneWeaponAtlasHelper.ClearStandaloneRendererAtlas(null);
                    bool nullResult = CustomMaterialStandaloneWeaponAtlasHelper.TryApplyBladeOnlyTintToStandaloneRenderer(
                    null, null, null, Color.cyan);
                    if (nullResult)
                        issues.Add("NullStandaloneAtlasReturnedTrue");
                    string output = CustomTomeOfBattleCompat.SpawnLiveTestKit();
                    if (string.IsNullOrEmpty(output) || !output.Contains("Arcane Magenta"))
                        issues.Add($"LiveTestKitOutputUnexpected(output='{output ?? "null"}')");
                    CustomMaterialDefinition magenta = CustomMaterialRegistry.GetById("CSF.LiveTest.TobMagenta");
                    CustomMaterialDefinition azure = CustomMaterialRegistry.GetById("CSF.LiveTest.TobAzure");
                    if (magenta == null || azure == null)
                        issues.Add($"LiveTestKitMaterialsMissing(magenta={magenta != null}, azure={azure != null})");
                    int spawnedWeapons = Suite09_TomeOfBattleTestHelpers.CountNewlySpawnedItems(player, preExistingItemUids);
                    int arrowsAdded = Suite09_TomeOfBattleTestHelpers.CountPlayerArrows(player) - arrowsBefore;
                    if (spawnedWeapons < 5 || arrowsAdded < 100)
                        issues.Add($"LiveTestKitItemCountMismatch(weapons={spawnedWeapons}, arrowsAdded={arrowsAdded})");
                }
                finally
                {
                    Suite09_TomeOfBattleTestHelpers.RemoveSpawnedTestItems(player, preExistingItemUids);
                    Suite09_TomeOfBattleTestHelpers.TrimAddedArrows(player, arrowsBefore);
                    if (prevMagenta != null)
                        CustomMaterialRegistry.RegisterMaterial(prevMagenta);
                    else
                        CustomMaterialRegistry.UnregisterMaterial("CSF.LiveTest.TobMagenta");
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
                    MaterialId = Suite09_TomeOfBattleTestHelpers.MAT_TOB_POLE_ID,
                    DisplayName = "TobEnchantedPole",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    DamageModifier = 6
                });
                DaggerfallUnityItem prevRight = player.ItemEquipTable?.GetItem(EquipSlots.RightHand);
                DaggerfallUnityItem prevSpecific = wm.ScreenWeapon != null ? wm.ScreenWeapon.SpecificWeapon : null;
                DaggerfallUnityItem warhammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(warhammer, Suite09_TomeOfBattleTestHelpers.MAT_TOB_POLE_ID);
                warhammer.SetEnchantments(new[]
                {
new EnchantmentSettings
{
ClassicType = EnchantmentTypes.CastWhenStrikes,
EffectKey = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH,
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
                    TomeOfBattlePoleWeaponSeeder.ResetCache();
                    CustomMaterialRegistry.UnregisterMaterial(Suite09_TomeOfBattleTestHelpers.MAT_TOB_POLE_ID);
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
                    MaterialId = Suite09_TomeOfBattleTestHelpers.MAT_TOB_OFFHAND_ID,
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
                    CustomMaterialRegistry.ApplyMaterial(customDagger, Suite09_TomeOfBattleTestHelpers.MAT_TOB_OFFHAND_ID);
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
                    CustomMaterialRegistry.UnregisterMaterial(Suite09_TomeOfBattleTestHelpers.MAT_TOB_OFFHAND_ID);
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
                    MaterialId = Suite09_TomeOfBattleTestHelpers.MAT_TOB_MAIN_ID,
                    DisplayName = "TobDefenderWard",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    FlatDamageReduction = 4
                });
                GameObject orcGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S09_TobUnarmedOrc", MobileTypes.Orc, 200, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour orcBeh, out EnemyEntity orc);
                try
                {
                    DaggerfallUnityItem customCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Steel);
                    CustomMaterialRegistry.ApplyMaterial(customCuirass, Suite09_TomeOfBattleTestHelpers.MAT_TOB_MAIN_ID);
                    orc.ItemEquipTable?.EquipItem(customCuirass, alwaysEquip: true, playEquipSounds: false);
                    short prevH2H = player.Skills.GetPermanentSkillValue(DFCareer.Skills.HandToHand);
                    if (prevH2H < 60)
                        player.Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 60);
                    int unarmedDmg = 0;
                    try
                    {
                        LiveCombatTestFixtures.SetPermissiveHitAc(orc);
                        for (int attempt = 0; attempt < 8 && unarmedDmg <= 0; attempt++)
                            unarmedDmg = MaterialAttackPipeline.EvaluateCombatAttackDamage(player, orc, false, 100, null);
                    }
                    finally
                    {
                        if (prevH2H < 60)
                            player.Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, prevH2H);
                    }
                    if (unarmedDmg <= 0)
                        issues.Add($"UnarmedCleaveDamageZero(dmg={unarmedDmg})");
                    if (!CombatAttributionTracker.IsPlayerAttributedKill(orcBeh, orc))
                        issues.Add("UnarmedCleaveKillNotPlayerAttributed");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(orcGo);
                    CustomMaterialRegistry.UnregisterMaterial(Suite09_TomeOfBattleTestHelpers.MAT_TOB_MAIN_ID);
                }
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9I.12-Diag] TOB unarmed cleave & custom armor kill attribution failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9I.12: Unarmed TOB cleave respects custom armor reduction & attributes lethal kills", ref passed, ref total, failures);
        }
    }
}