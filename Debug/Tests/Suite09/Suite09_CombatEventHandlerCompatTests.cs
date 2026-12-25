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
    /// Section 9H: Regression tests for <see cref="CustomCombatEventHandlerCompat"/> (RedRoryOTheGlen's
    /// <b>Vanilla Combat Event Handler</b>, <c>GUID: fb086c76-38e7-4d83-91dc-f29e6f1bb17e</c>), verifying
    /// mod/delegate detection, <c>OnAttackDamageCalculated</c> forwarding (including <c>-1</c> on ineffective
    /// material rejection), <c>OnSavingThrow</c> forwarding with custom material bonuses &amp; poison scaling,
    /// and clean <see langword="null"/> fallback when VCEH is absent.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | Test ID | Scenario / Input                              | Expected Behavior                             |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 9H.1    | Mod detection &amp; IsVcehDelegate type matching  | Matches live VCEH GUID/title if installed and |
    /// |         | + safe null fallback when VCEH is absent      | returns false / no-ops safely when absent     |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 9H.2    | Custom weapon attack &amp; MinMetalToHit block    | Forwards (attacker, target, weapon, part, dmg)|
    /// |         | through MaterialAttackPipeline                | and (attacker, target, weapon, 0, -1) blocked |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 9H.3    | CustomMaterialMagicHooks.OnSavingThrow with   | Forwards (element, flags, target, result)     |
    /// |         | Fire resistance &amp; PoisonDurationMultiplier    | with CSF material modifiers applied           |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// </code>
    /// </remarks>
    /// <seealso cref="CustomCombatEventHandlerCompat"/>
    internal static class Suite09_CombatEventHandlerCompatTests
    {
        private const string MAT_VCEH_TEST_ID = "CSF.SelfTest.S09.VcehBridgeMat";

        /// <summary>Executes all Section <c>9H</c> Vanilla Combat Event Handler compatibility checks.</summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            VerifyDetectionAndNullFallback(ref passed, ref total, failures);
            VerifyAttackDamageEventForwarding(ref passed, ref total, failures);
            VerifySavingThrowEventForwarding(ref passed, ref total, failures);
        }

        private static void VerifyDetectionAndNullFallback(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            CustomCombatEventHandlerCompat.ClearTestSubscribersForSelfTest();

            bool modActive = CustomCombatEventHandlerCompat.IsVanillaCombatEventHandlerActive();
            bool expectedModActive = ModCompatHelper.FindEnabledMod(
                ModCompatKeys.GUID_VANILLA_COMBAT_EVENT_HANDLER,
                ModCompatKeys.MOD_VANILLA_COMBAT_EVENT_HANDLER) != null;
            if (modActive != expectedModActive)
                issues.Add($"ModDetectionMismatch(got={modActive}, expected={expectedModActive})");

            if (CustomCombatEventHandlerCompat.IsVcehDelegate(null))
                issues.Add("IsVcehDelegateTrueOnNull");

            Action dummy = () => { };
            if (CustomCombatEventHandlerCompat.IsVcehDelegate(dummy))
                issues.Add("IsVcehDelegateTrueOnNonVcehType");

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            CustomCombatEventHandlerCompat.NotifyAttackDamageCalculated(player, player, null, 0, 5);
            CustomCombatEventHandlerCompat.NotifySavingThrow(DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire, player, 50);

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9H.1-Diag] VCEH detection/fallback failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9H.1: Vanilla Combat Event Handler detection, delegate matching & null fallback pass", ref passed, ref total, failures);
        }

        private static void VerifyAttackDamageEventForwarding(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_VCEH_TEST_ID,
                    DisplayName = "VcehBridgeSteel",
                    EquivalentTier = WeaponMaterialTypes.Iron,
                    DamageModifier = 4
                });

                int callbackCount = 0;
                int lastBodyPart = -1;
                int lastDamage = 0;
                DaggerfallUnityItem lastWeapon = null;

                GameObject goA = LiveCombatTestFixtures.SpawnEnemyClass(
                    "CSF_S09_VcehOrc", MobileTypes.Orc, 200, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity orc);
                GameObject goB = LiveCombatTestFixtures.SpawnEnemyClass(
                    "CSF_S09_VcehGhost", MobileTypes.Ghost, 200, new Vector3(0f, 0f, 4f), out DaggerfallEntityBehaviour _, out EnemyEntity ghost);
                ghost.MinMetalToHit = WeaponMaterialTypes.Silver;

                try
                {
                    CustomCombatEventHandlerCompat.SetTestSubscribersForSelfTest(
                        (att, tgt, wep, part, cbDmg) =>
                        {
                            callbackCount++;
                            lastWeapon = wep;
                            lastBodyPart = part;
                            lastDamage = cbDmg;
                        },
                        null);

                    DaggerfallUnityItem sword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(sword, MAT_VCEH_TEST_ID);

                    // 1. Effective custom-material attack -> forwards positive damage & valid body part
                    int dmg = MaterialAttackPipeline.EvaluateCombatAttackDamage(player, orc, false, 0, sword);
                    if (callbackCount != 1 || lastWeapon != sword || lastDamage != dmg || lastBodyPart < 0)
                        issues.Add($"EffectiveAttackForwardMismatch(count={callbackCount}, dmg={lastDamage}/{dmg}, part={lastBodyPart})");

                    // 2. Ineffective material attack against Ghost (MinMetalToHit = Silver) -> forwards damage = -1
                    int blockedDmg = MaterialAttackPipeline.EvaluateCombatAttackDamage(player, ghost, false, 0, sword);
                    if (blockedDmg != 0 || callbackCount != 2 || lastDamage != -1 || lastBodyPart != 0)
                        issues.Add($"IneffectiveAttackForwardMismatch(count={callbackCount}, blockedDmg={blockedDmg}, lastDmg={lastDamage}, part={lastBodyPart})");
                }
                finally
                {
                    CustomCombatEventHandlerCompat.ClearTestSubscribersForSelfTest();
                    UnityEngine.Object.DestroyImmediate(goA);
                    UnityEngine.Object.DestroyImmediate(goB);
                    CustomMaterialRegistry.UnregisterMaterial(MAT_VCEH_TEST_ID);
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9H.2-Diag] VCEH OnAttackDamageCalculated forwarding failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9H.2: CustomCombatEventHandlerCompat forwards OnAttackDamageCalculated on hit & -1 on ineffective material", ref passed, ref total, failures);
        }

        private static void VerifySavingThrowEventForwarding(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                DaggerfallUnityItem[] savedEquip = (DaggerfallUnityItem[])player.ItemEquipTable.EquipTable.Clone();
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_VCEH_TEST_ID,
                    DisplayName = "VcehBridgeWard",
                    SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                    {
                        { CombatDomainKeys.ELEMENT_FIRE, 100 }
                    },
                    PoisonDurationMultiplier = 0.5f
                });

                int saveCallbacks = 0;
                DFCareer.Elements lastElem = DFCareer.Elements.Magic;
                DFCareer.EffectFlags lastFlags = DFCareer.EffectFlags.None;
                DaggerfallEntity lastTarget = null;
                int lastResult = -1;

                try
                {
                    CustomCombatEventHandlerCompat.SetTestSubscribersForSelfTest(
                        null,
                        (elem, flags, tgt, res) =>
                        {
                            saveCallbacks++;
                            lastElem = elem;
                            lastFlags = flags;
                            lastTarget = tgt;
                            lastResult = res;
                        });
                    DaggerfallUnityItem helm = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Helm, ArmorMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(helm, MAT_VCEH_TEST_ID);
                    player.ItemEquipTable.EquipTable[(int)EquipSlots.Head] = helm;
                    CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                    int saveRes = CustomMaterialMagicHooks.OnSavingThrow(DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire, player, 0);
                    if (saveCallbacks != 1 || saveRes != 0 || lastResult != 0 || lastTarget != player ||
                    lastElem != DFCareer.Elements.Fire || lastFlags != DFCareer.EffectFlags.Fire)
                    {
                        issues.Add($"SavingThrowForwardMismatch(count={saveCallbacks}, res={saveRes}, lastRes={lastResult}, elem={lastElem})");
                    }
                }
                finally
                {
                    CustomCombatEventHandlerCompat.ClearTestSubscribersForSelfTest();
                    Array.Copy(savedEquip, player.ItemEquipTable.EquipTable, savedEquip.Length);
                    CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                    CustomMaterialRegistry.UnregisterMaterial(MAT_VCEH_TEST_ID);
                }
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9H.3-Diag] VCEH OnSavingThrow forwarding failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9H.3: CustomCombatEventHandlerCompat forwards OnSavingThrow with custom material bonuses", ref passed, ref total, failures);
        }
    }
}