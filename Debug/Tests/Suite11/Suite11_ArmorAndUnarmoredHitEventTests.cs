using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 11AI: Verifies all 11 incoming armor, armor-type (including <c>Shield</c> and R&amp;R
    /// <c>Mail</c>), custom armor-material, per-slot/per-type damage mitigation, mixed-slot,
    /// zero-damage, and unarmored-slot hit events emitted by <see cref="PlayerArmorHitEventEmitter"/>.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | Test ID | Scenario / Input                              | Expected Behavior                             |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 11AI.1  | All 11 incoming armor/type/material/mitigation| Awards exact damageTaken / mitigated uses on  |
    /// |         | &amp; unarmored hit events + 0-damage/0-mit guards| matching slots and blocks 0-damage/0-mit hits |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite11_ArmorAndUnarmoredHitEventTests
    {
        private const string MAT_RRI_TEST_ID = Suite11_MaterialCatalog.MAT_RRI_TEST_ID;
        private const string SHIELD_TYPE_LABEL = "Shield";
        private const string SKILL_EVT_UNARMORED_BASE = "CSF.SelfTest.ArmorEvt.UnarmoredBase";
        private const string SKILL_EVT_UNARMORED_SLOT = "CSF.SelfTest.ArmorEvt.UnarmoredSlot";
        private const string SKILL_EVT_ARMOR_BASE = "CSF.SelfTest.ArmorEvt.ArmorBase";
        private const string SKILL_EVT_ARMOR_SLOT = "CSF.SelfTest.ArmorEvt.ArmorSlot";
        private const string SKILL_EVT_ARMOR_MIT_BASE = "CSF.SelfTest.ArmorEvt.MitBase";
        private const string SKILL_EVT_ARMOR_MIT_TYPE = "CSF.SelfTest.ArmorEvt.MitType";
        private const string SKILL_EVT_MAT_HIT_ANY = "CSF.SelfTest.ArmorEvt.MatHitAny";
        private const string SKILL_EVT_MAT_HIT_SCOPED = "CSF.SelfTest.ArmorEvt.MatHitScoped";
        private const string SKILL_EVT_MAT_MIT_ANY = "CSF.SelfTest.ArmorEvt.MatMitAny";
        private const string SKILL_EVT_MAT_MIT_SCOPED = "CSF.SelfTest.ArmorEvt.MatMitScoped";
        private const string SKILL_EVT_RRI_TYPE = "CSF.SelfTest.ArmorEvt.RriType";
        private const string SKILL_EVT_SHIELD_TYPE = "CSF.SelfTest.ArmorEvt.ShieldType";
        private const string SKILL_EVT_VANILLA_STEEL_HIT = "CSF.SelfTest.ArmorEvt.VanillaSteelHit";
        private const string SKILL_EVT_VANILLA_STEEL_MIT = "CSF.SelfTest.ArmorEvt.VanillaSteelMit";
        private const string SKILL_EVT_VANILLA_LEATHER_HIT = "CSF.SelfTest.ArmorEvt.VanillaLeatherHit";
        private const string SKILL_EVT_VANILLA_LEATHER_MIT = "CSF.SelfTest.ArmorEvt.VanillaLeatherMit";

        private static readonly string[] ArmorEventProbeSkills = new[]
        {
            SKILL_EVT_UNARMORED_BASE, SKILL_EVT_UNARMORED_SLOT, SKILL_EVT_ARMOR_BASE, SKILL_EVT_ARMOR_SLOT,
            SKILL_EVT_ARMOR_MIT_BASE, SKILL_EVT_ARMOR_MIT_TYPE, SKILL_EVT_MAT_HIT_ANY, SKILL_EVT_MAT_HIT_SCOPED,
            SKILL_EVT_MAT_MIT_ANY, SKILL_EVT_MAT_MIT_SCOPED, SKILL_EVT_RRI_TYPE, SKILL_EVT_SHIELD_TYPE,
            SKILL_EVT_VANILLA_STEEL_HIT, SKILL_EVT_VANILLA_STEEL_MIT, SKILL_EVT_VANILLA_LEATHER_HIT, SKILL_EVT_VANILLA_LEATHER_MIT
        };

        /// <summary>Executes all <c>11AI</c> incoming armor and unarmored hit event checks.</summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                DaggerfallUnityItem[] savedEquip = (DaggerfallUnityItem[])player.ItemEquipTable.EquipTable.Clone();
                sbyte[] savedAc = (sbyte[])player.ArmorValues.Clone();
                Suite11_MaterialCatalog.RegisterRriCompatMaterials();
                try
                {
                    RegisterArmorEventProbeSkills();
                    RunUnarmoredAndPlateHitChecks(player, issues);
                    RunRriShieldAndZeroMitigationChecks(player, issues);
                }
                finally
                {
                    Array.Copy(savedEquip, player.ItemEquipTable.EquipTable, savedEquip.Length);
                    Array.Copy(savedAc, player.ArmorValues, savedAc.Length);
                    CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                    for (int i = 0; i < ArmorEventProbeSkills.Length; i++)
                    {
                        SkillEventTriggerSystem.UnregisterAllTriggersForSkill(ArmorEventProbeSkills[i]);
                        CustomSkillRegistry.Unregister(ArmorEventProbeSkills[i]);
                    }
                    Suite11_MaterialCatalog.UnregisterRriCompatMaterials();
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[11AI.1-Diag] Incoming armor/unarmored hit event failures: [{string.Join(", ", issues)}]");

            CustomSkillTestHarness.Assert(ok, "11AI.1: All 11 incoming armor/type/material/mitigation/shield and unarmored hit events pass", ref passed, ref total, failures);
        }

        private static void RegisterArmorEventProbeSkills()
        {
            for (int i = 0; i < ArmorEventProbeSkills.Length; i++)
                CustomSkillRegistry.Register(new CustomSkillDefinition { SkillId = ArmorEventProbeSkills[i], DisplayName = ArmorEventProbeSkills[i] });

            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_UNARMORED_BASE, EventTriggerKeys.ON_UNARMORED_HIT, flatAmount: 0, multiplier: 1.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_UNARMORED_SLOT, $"{EventTriggerKeys.ON_UNARMORED_HIT_SLOT}:{BodyParts.Head}", flatAmount: 0, multiplier: 1.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_ARMOR_BASE, EventTriggerKeys.ON_ARMOR_HIT, flatAmount: 0, multiplier: 1.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_ARMOR_SLOT, $"{EventTriggerKeys.ON_ARMOR_HIT_SLOT}:{BodyParts.Chest}", flatAmount: 0, multiplier: 1.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_ARMOR_MIT_BASE, EventTriggerKeys.ON_ARMOR_MITIGATED, flatAmount: 0, multiplier: 1.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_ARMOR_MIT_TYPE, $"{EventTriggerKeys.ON_ARMOR_MITIGATED_TYPE}:{CombatDomainKeys.ARMOR_VISUAL_PLATE}", flatAmount: 0, multiplier: 1.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_MAT_HIT_ANY, EventTriggerKeys.ON_ARMOR_MATERIAL_HIT, flatAmount: 1, multiplier: 0.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_MAT_HIT_SCOPED, $"{EventTriggerKeys.ON_ARMOR_MATERIAL_HIT}:{MAT_RRI_TEST_ID}", flatAmount: 2, multiplier: 0.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_MAT_MIT_ANY, EventTriggerKeys.ON_ARMOR_MATERIAL_MITIGATED, flatAmount: 0, multiplier: 1.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_MAT_MIT_SCOPED, $"{EventTriggerKeys.ON_ARMOR_MATERIAL_MITIGATED}:{MAT_RRI_TEST_ID}", flatAmount: 0, multiplier: 1.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_RRI_TYPE, $"{EventTriggerKeys.ON_ARMOR_HIT_TYPE}:{CombatDomainKeys.ARMOR_VISUAL_MAIL}", flatAmount: 3, multiplier: 0.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_SHIELD_TYPE, $"{EventTriggerKeys.ON_ARMOR_HIT_TYPE}:{SHIELD_TYPE_LABEL}", flatAmount: 4, multiplier: 0.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_VANILLA_STEEL_HIT, $"{EventTriggerKeys.ON_ARMOR_MATERIAL_HIT}:{CombatDomainKeys.MATERIAL_STEEL}", flatAmount: 0, multiplier: 1.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_VANILLA_STEEL_MIT, $"{EventTriggerKeys.ON_ARMOR_MATERIAL_MITIGATED}:{CombatDomainKeys.MATERIAL_STEEL}", flatAmount: 0, multiplier: 1.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_VANILLA_LEATHER_HIT, $"{EventTriggerKeys.ON_ARMOR_MATERIAL_HIT}:{CombatDomainKeys.ARMOR_VISUAL_LEATHER}", flatAmount: 0, multiplier: 1.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_EVT_VANILLA_LEATHER_MIT, $"{EventTriggerKeys.ON_ARMOR_MATERIAL_MITIGATED}:{CombatDomainKeys.ARMOR_VISUAL_LEATHER}", flatAmount: 0, multiplier: 1.0f);
        }

        private static void RunUnarmoredAndPlateHitChecks(PlayerEntity player, List<string> issues)
        {
            Array.Clear(player.ItemEquipTable.EquipTable, 0, player.ItemEquipTable.EquipTable.Length);

            PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(player, null, null, (int)BodyParts.Head, finalDamageTaken: 0);
            if (GetRecordedSkillUses(SKILL_EVT_UNARMORED_BASE) != 0)
                issues.Add($"ZeroDamageFiredUnarmored({GetRecordedSkillUses(SKILL_EVT_UNARMORED_BASE)})");

            PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(player, null, null, (int)BodyParts.Head, finalDamageTaken: 10);
            if (GetRecordedSkillUses(SKILL_EVT_UNARMORED_BASE) != 10 || GetRecordedSkillUses(SKILL_EVT_UNARMORED_SLOT) != 10)
            {
                bool hasState = CustomSkillRegistry.ActiveStates.TryGetValue(SKILL_EVT_UNARMORED_BASE, out CustomSkillState st);
                int defCount = CustomMaterialDefenseResolver.GetPhysicalDefenseItemsForBodyPart(player, (int)BodyParts.Head)?.Count ?? -1;
                issues.Add($"UnarmoredHeadMismatch(base={GetRecordedSkillUses(SKILL_EVT_UNARMORED_BASE)}/10, slot={GetRecordedSkillUses(SKILL_EVT_UNARMORED_SLOT)}/10, hasState={hasState}, unlocked={st?.IsUnlocked ?? false}, headDefItems={defCount})");
            }
            if (GetRecordedSkillUses(SKILL_EVT_ARMOR_BASE) != 0 || GetRecordedSkillUses(SKILL_EVT_ARMOR_SLOT) != 0)
                issues.Add($"ArmorHitFiredOnUnarmoredHead(base={GetRecordedSkillUses(SKILL_EVT_ARMOR_BASE)}, slot={GetRecordedSkillUses(SKILL_EVT_ARMOR_SLOT)})");

            DaggerfallUnityItem cuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(cuirass, MAT_RRI_TEST_ID);
            player.ItemEquipTable.EquipItem(cuirass, alwaysEquip: true);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(player, null, null, (int)BodyParts.Chest, finalDamageTaken: 12);
            if (GetRecordedSkillUses(SKILL_EVT_ARMOR_BASE) != 12 || GetRecordedSkillUses(SKILL_EVT_ARMOR_SLOT) != 12)
                issues.Add($"ArmorHitChestMismatch(base={GetRecordedSkillUses(SKILL_EVT_ARMOR_BASE)}/12, slot={GetRecordedSkillUses(SKILL_EVT_ARMOR_SLOT)}/12)");
            if (GetRecordedSkillUses(SKILL_EVT_MAT_HIT_ANY) != 1 || GetRecordedSkillUses(SKILL_EVT_MAT_HIT_SCOPED) != 2)
                issues.Add($"ArmorMaterialHitMismatch(any={GetRecordedSkillUses(SKILL_EVT_MAT_HIT_ANY)}/1, scoped={GetRecordedSkillUses(SKILL_EVT_MAT_HIT_SCOPED)}/2)");
            if (GetRecordedSkillUses(SKILL_EVT_ARMOR_MIT_BASE) <= 0 || GetRecordedSkillUses(SKILL_EVT_ARMOR_MIT_TYPE) <= 0 ||
                GetRecordedSkillUses(SKILL_EVT_MAT_MIT_ANY) <= 0 || GetRecordedSkillUses(SKILL_EVT_MAT_MIT_SCOPED) <= 0)
            {
                issues.Add($"ArmorMitigationMissing(base={GetRecordedSkillUses(SKILL_EVT_ARMOR_MIT_BASE)}, plate={GetRecordedSkillUses(SKILL_EVT_ARMOR_MIT_TYPE)}, matAny={GetRecordedSkillUses(SKILL_EVT_MAT_MIT_ANY)}, matScoped={GetRecordedSkillUses(SKILL_EVT_MAT_MIT_SCOPED)})");
            }
            PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(player, null, null, (int)BodyParts.Head, finalDamageTaken: 5);
            if (GetRecordedSkillUses(SKILL_EVT_UNARMORED_BASE) != 15 || GetRecordedSkillUses(SKILL_EVT_UNARMORED_SLOT) != 15)
                issues.Add($"MixedLoadoutUnarmoredHeadMismatch(base={GetRecordedSkillUses(SKILL_EVT_UNARMORED_BASE)}/15, slot={GetRecordedSkillUses(SKILL_EVT_UNARMORED_SLOT)}/15)");
        }

        private static void RunRriShieldAndZeroMitigationChecks(PlayerEntity player, List<string> issues)
        {
            Array.Clear(player.ItemEquipTable.EquipTable, 0, player.ItemEquipTable.EquipTable.Length);
            var rriHauberk = new SimulatedMailProbeItem(515);
            DaggerfallUnityItem towerShield = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Tower_Shield, ArmorMaterialTypes.Iron);
            player.ItemEquipTable.EquipItem(rriHauberk, alwaysEquip: true);
            player.ItemEquipTable.EquipItem(towerShield, alwaysEquip: true);
            PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(player, null, null, (int)BodyParts.Chest, finalDamageTaken: 8);
            PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(player, null, null, (int)BodyParts.LeftArm, finalDamageTaken: 8);
            short expectedShieldUses = (short)(SvaCompatBridge.IsImprovedShieldsActive ? 8 : 4);
            if (GetRecordedSkillUses(SKILL_EVT_RRI_TYPE) != 3 || GetRecordedSkillUses(SKILL_EVT_SHIELD_TYPE) != expectedShieldUses)
                issues.Add($"RriMailOrShieldTypeMismatch(mail={GetRecordedSkillUses(SKILL_EVT_RRI_TYPE)}/3, shield={GetRecordedSkillUses(SKILL_EVT_SHIELD_TYPE)}/{expectedShieldUses})");
            // Vanilla Steel plate hit & mitigation (must fire OnArmorMaterialHit:Steel / OnArmorMaterialMitigated:Steel,
            // while keeping un-suffixed custom-material counters unchanged)
            Array.Clear(player.ItemEquipTable.EquipTable, 0, player.ItemEquipTable.EquipTable.Length);
            DaggerfallUnityItem vanillaSteel = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Steel);
            player.ItemEquipTable.EquipItem(vanillaSteel, alwaysEquip: true);
            player.ArmorValues[(int)BodyParts.Chest] = 60;
            short customHitBeforeVanilla = GetRecordedSkillUses(SKILL_EVT_MAT_HIT_ANY);
            short customMitBeforeVanilla = GetRecordedSkillUses(SKILL_EVT_MAT_MIT_ANY);
            PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(player, null, null, (int)BodyParts.Chest, finalDamageTaken: 10);
            if (GetRecordedSkillUses(SKILL_EVT_VANILLA_STEEL_HIT) != 10 || GetRecordedSkillUses(SKILL_EVT_VANILLA_STEEL_MIT) <= 0)
                issues.Add($"VanillaSteelMaterialEventMismatch(hit={GetRecordedSkillUses(SKILL_EVT_VANILLA_STEEL_HIT)}/10, mit={GetRecordedSkillUses(SKILL_EVT_VANILLA_STEEL_MIT)})");
            if (GetRecordedSkillUses(SKILL_EVT_MAT_HIT_ANY) != customHitBeforeVanilla || GetRecordedSkillUses(SKILL_EVT_MAT_MIT_ANY) != customMitBeforeVanilla)
                issues.Add($"VanillaArmorLeakedUnsuffixedCustomMatEvent(hit={GetRecordedSkillUses(SKILL_EVT_MAT_HIT_ANY)}/{customHitBeforeVanilla}, mit={GetRecordedSkillUses(SKILL_EVT_MAT_MIT_ANY)}/{customMitBeforeVanilla})");

            // Vanilla Leather zero-mitigation guard (snapshot prior Leather counters so earlier shield hits do not skew baseline)
            Array.Clear(player.ItemEquipTable.EquipTable, 0, player.ItemEquipTable.EquipTable.Length);
            DaggerfallUnityItem vanillaLeather = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Leather);
            player.ItemEquipTable.EquipItem(vanillaLeather, alwaysEquip: true);
            player.ArmorValues[(int)BodyParts.Chest] = 100;
            short mitBeforeZero = GetRecordedSkillUses(SKILL_EVT_ARMOR_MIT_BASE);
            short armorHitBeforeZero = GetRecordedSkillUses(SKILL_EVT_ARMOR_BASE);
            short leatherHitBeforeZero = GetRecordedSkillUses(SKILL_EVT_VANILLA_LEATHER_HIT);
            short leatherMitBeforeZero = GetRecordedSkillUses(SKILL_EVT_VANILLA_LEATHER_MIT);
            PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(player, null, null, (int)BodyParts.Chest, finalDamageTaken: 6);
            if (GetRecordedSkillUses(SKILL_EVT_ARMOR_BASE) != armorHitBeforeZero + 6 ||
                GetRecordedSkillUses(SKILL_EVT_ARMOR_MIT_BASE) != mitBeforeZero ||
                GetRecordedSkillUses(SKILL_EVT_VANILLA_LEATHER_HIT) != leatherHitBeforeZero + 6 ||
                GetRecordedSkillUses(SKILL_EVT_VANILLA_LEATHER_MIT) != leatherMitBeforeZero)
            {
                issues.Add($"ZeroMitigationGuardFailed(armorHit={GetRecordedSkillUses(SKILL_EVT_ARMOR_BASE)}/{armorHitBeforeZero + 6}, mit={GetRecordedSkillUses(SKILL_EVT_ARMOR_MIT_BASE)}/{mitBeforeZero}, leatherHit={GetRecordedSkillUses(SKILL_EVT_VANILLA_LEATHER_HIT)}/{leatherHitBeforeZero + 6}, leatherMit={GetRecordedSkillUses(SKILL_EVT_VANILLA_LEATHER_MIT)}/{leatherMitBeforeZero})");
            }
        }
        private static short GetRecordedSkillUses(string skillId)
        {
            return CustomSkillRegistry.ActiveStates.TryGetValue(skillId, out CustomSkillState state)
            ? state.Uses
            : (short)0;
        }
        private sealed class SimulatedMailProbeItem : DaggerfallUnityItem
        {
            public SimulatedMailProbeItem(int templateIndex) : base(ItemGroups.Armor, templateIndex) { }
            public override int NativeMaterialValue => nativeMaterialValue >= (int)ArmorMaterialTypes.Iron ? nativeMaterialValue - 0x0100 : nativeMaterialValue;
            public override EquipSlots GetEquipSlot() => CustomMaterialRriClassifier.RriTemplateTable[TemplateIndex].EquipSlot;
            public override int GetMaterialArmorValue() => 0;
        }
    }
}