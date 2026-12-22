using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 12O: Exhaustive shield combat verification across all four DFU shield types
    /// (<see cref="Armor.Buckler"/>, <see cref="Armor.Round_Shield"/>, <see cref="Armor.Kite_Shield"/>,
    /// <see cref="Armor.Tower_Shield"/>), body-part protection boundaries, custom-material AC scaling,
    /// physical to-hit evasion, elemental/saving-throw/poison-duration bonuses, and equip/wear lifecycles.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | Test ID | Scenario / Input                              | Expected Behavior                             |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 12O.1   | All 4 shield types x all 7 BodyParts          | VanillaParity DR &amp; OnArmorHitType:Shield /    |
    /// |         | (Buckler, Round, Kite, Tower)                 | OnArmorMitigatedType:Shield match exact parts |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 12O.2   | Custom-material Kite Shield ArmorRating       | Player ArmorValues improve on LeftArm/Chest/  |
    /// |         | equip &amp; unequip AC delta check                | Legs only and restore cleanly on unequip      |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 12O.3   | Shield DefenseToHit*, SavingThrowModifiers,   | Physical evasion applies on covered slots     |
    /// |         | ElementalDamageReduction &amp; PoisonMultiplier   | (0 when broken); spell/poison bonuses apply   |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 12O.4   | Shield OnMaterialEquip / OnMaterialUnequip    | Fires equip/unequip events and reduces shield |
    /// |         | &amp; FormulaHelper.DamageEquipment wear          | currentCondition when struck                  |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite12_ShieldCombatMatrixTests
    {
        private const string MAT_SHIELD_MATRIX = "CSF.SelfTest.S12.ShieldMatrixMat";
        private const string SKILL_SHIELD_HIT_PROBE = "CSF.SelfTest.S12.ShieldHitProbe";
        private const string SKILL_SHIELD_MIT_PROBE = "CSF.SelfTest.S12.ShieldMitProbe";
        private const string SHIELD_TYPE_LABEL = "Shield";

        private static readonly BodyParts[] AllBodyParts = new[]
        {
            BodyParts.Head, BodyParts.RightArm, BodyParts.LeftArm,
            BodyParts.Chest, BodyParts.Hands, BodyParts.Legs, BodyParts.Feet
        };

        /// <summary>
        /// Executes all Section 12C shield combat matrix checks.
        /// </summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12O] Running Shield Combat Matrix...");
            RegisterShieldMatrixMaterial();
            DaggerfallUnityItem enemySword = ItemBuilder.CreateWeapon(Weapons.Claymore, WeaponMaterialTypes.Daedric);
            GameObject knightGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S12_ShieldMatrixKnight", MobileTypes.Knight, 300, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity knight);
            try
            {
                VerifyAllFourShieldTypesBodyPartCoverage(player, knight, enemySword, ref passed, ref total, failures);
                VerifyShieldArmorRatingAcSync(player, ref passed, ref total, failures);
                VerifyShieldEvasionAndElementalDefenses(player, knight, enemySword, ref passed, ref total, failures);
                VerifyShieldEquipEventsAndConditionWear(player, knight, enemySword, ref passed, ref total, failures);
            }
            finally
            {
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                UnityEngine.Object.DestroyImmediate(knightGo);
                CustomMaterialRegistry.UnregisterMaterial(MAT_SHIELD_MATRIX);
            }
        }


        private static void RegisterShieldMatrixMaterial()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_SHIELD_MATRIX,
                DisplayName = "AegisShield",
                ArmorRating = 14,
                ShieldArmorRating = 4,
                FlatDamageReduction = 5,
                DefenseStackMode = DefenseStackMode.VanillaParity,
                DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 9 } },
                DefenseToHitVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.WEAPON_SLASHING, 4 } },
                DefenseToHitVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.MATERIAL_DAEDRIC, 6 } },
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 25 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 8 } },
                PoisonDurationMultiplier = 0.5f
            });
        }

        private static void VerifyAllFourShieldTypesBodyPartCoverage(
            PlayerEntity player,
            EnemyEntity knight,
            DaggerfallUnityItem enemySword,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            var issues = new List<string>();
            Armor[] shieldTypes = new[] { Armor.Buckler, Armor.Round_Shield, Armor.Kite_Shield, Armor.Tower_Shield };

            CustomSkillRegistry.Register(new CustomSkillDefinition { SkillId = SKILL_SHIELD_HIT_PROBE, DisplayName = "Shield Hit Probe" });
            CustomSkillRegistry.Register(new CustomSkillDefinition { SkillId = SKILL_SHIELD_MIT_PROBE, DisplayName = "Shield Mit Probe" });
            SkillEventTriggerSystem.RegisterTrigger(SKILL_SHIELD_HIT_PROBE, $"{EventTriggerKeys.ON_ARMOR_HIT_TYPE}:{SHIELD_TYPE_LABEL}", flatAmount: 1, multiplier: 0.0f);
            SkillEventTriggerSystem.RegisterTrigger(SKILL_SHIELD_MIT_PROBE, $"{EventTriggerKeys.ON_ARMOR_MITIGATED_TYPE}:{SHIELD_TYPE_LABEL}", flatAmount: 1, multiplier: 0.0f);

            try
            {
                for (int s = 0; s < shieldTypes.Length; s++)
                {
                    Armor shieldType = shieldTypes[s];
                    DaggerfallUnityItem shield = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, shieldType, MAT_SHIELD_MATRIX);
                    LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                    player.ItemEquipTable.EquipTable[(int)EquipSlots.LeftHand] = shield;
                    CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                    var protectedSet = new HashSet<BodyParts>(SvaImprovedShieldsHelper.ResolveEffectiveShieldBodyParts(shield));
                    for (int p = 0; p < AllBodyParts.Length; p++)
                    {
                        BodyParts part = AllBodyParts[p];
                        bool expectedCovered = protectedSet.Contains(part);
                        int dr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, knight, (int)part, enemySword);
                        int expectedDr = expectedCovered ? 5 : 0;
                        if (dr != expectedDr)
                            issues.Add($"{shieldType}.{part}:DR={dr}/{expectedDr}");

                        CustomSkillRegistry.ActiveStates[SKILL_SHIELD_HIT_PROBE].Uses = 0;
                        CustomSkillRegistry.ActiveStates[SKILL_SHIELD_MIT_PROBE].Uses = 0;
                        PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(player, knight, enemySword, (int)part, finalDamageTaken: 10);

                        short hitUses = CustomSkillRegistry.ActiveStates[SKILL_SHIELD_HIT_PROBE].Uses;
                        short mitUses = CustomSkillRegistry.ActiveStates[SKILL_SHIELD_MIT_PROBE].Uses;
                        short expectedUses = expectedCovered ? (short)1 : (short)0;
                        if (hitUses != expectedUses || mitUses != expectedUses)
                            issues.Add($"{shieldType}.{part}:Evt(hit={hitUses}/{expectedUses}, mit={mitUses}/{expectedUses})");
                    }
                }
            }
            finally
            {
                SkillEventTriggerSystem.UnregisterAllTriggersForSkill(SKILL_SHIELD_HIT_PROBE);
                SkillEventTriggerSystem.UnregisterAllTriggersForSkill(SKILL_SHIELD_MIT_PROBE);
                CustomSkillRegistry.Unregister(SKILL_SHIELD_HIT_PROBE);
                CustomSkillRegistry.Unregister(SKILL_SHIELD_MIT_PROBE);
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[12O.1-Diag] Shield body-part coverage failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "12O.1: All 4 shield types enforce exact DFU body-part DR and Shield hit/mitigation events", ref passed, ref total, failures);
        }

        private static void VerifyShieldArmorRatingAcSync(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            sbyte[] baselineAc = (sbyte[])player.ArmorValues.Clone();
            CustomMaterialDefinition mat = CustomMaterialRegistry.GetById(MAT_SHIELD_MATRIX);

            // 1. Default ShieldArmorRating = 0 applies only Improved Shields tier scaling (0 delta in vanilla)
            mat.ShieldArmorRating = 0;
            DaggerfallUnityItem kiteShield = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Kite_Shield, MAT_SHIELD_MATRIX);
            var protectedSet = new HashSet<BodyParts>(SvaImprovedShieldsHelper.ResolveEffectiveShieldBodyParts(kiteShield));
            int expectedZeroDelta = (SvaImprovedShieldsHelper.ResolveEffectiveShieldArmorValue(kiteShield, mat) - kiteShield.GetShieldArmorValue()) * 5;
            player.ItemEquipTable.EquipTable[(int)EquipSlots.LeftHand] = kiteShield;
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            for (int p = 0; p < AllBodyParts.Length; p++)
            {
                BodyParts part = AllBodyParts[p];
                int idx = (int)part;
                int delta = baselineAc[idx] - player.ArmorValues[idx];
                int expected = protectedSet.Contains(part) ? expectedZeroDelta : 0;
                if (delta != expected)
                    issues.Add($"DefaultZeroShieldAcMismatch({part}:{delta}/{expected})");
            }

            // 2. Non-zero ShieldArmorRating = 4 adds net delta * 5 to covered parts (0 when PCAO AC sync skipped) and patches Info panel
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            mat.ShieldArmorRating = 4;
            int expectedTotalShieldAr = SvaImprovedShieldsHelper.ResolveEffectiveShieldArmorValue(kiteShield, mat);
            int expectedBonusDelta = PcaoCompatBridge.IsArmorHitFormulaActive
                ? 0
                : (expectedTotalShieldAr - kiteShield.GetShieldArmorValue()) * 5;
            player.ItemEquipTable.EquipTable[(int)EquipSlots.LeftHand] = kiteShield;
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            for (int p = 0; p < AllBodyParts.Length; p++)
            {
                BodyParts part = AllBodyParts[p];
                int idx = (int)part;
                int delta = baselineAc[idx] - player.ArmorValues[idx];
                if (protectedSet.Contains(part) && delta != expectedBonusDelta)
                    issues.Add($"CoveredSlotAcDelta({part}, delta={delta}/{expectedBonusDelta})");
                else if (!protectedSet.Contains(part) && delta != 0)
                    issues.Add($"UncoveredSlotAcChanged({part}, delta={delta}/0)");
            }

            if (DaggerfallUnity.Instance != null)
            {
                var testLabel = new DaggerfallWorkshop.Game.UserInterface.MultiFormatTextLabel();
                CustomMaterialInventoryUiHook.ApplyCustomMaterialInfoPanelTokens(testLabel, kiteShield, mat);
                string expectedBonusText = $"{expectedTotalShieldAr:+0;-0;0} to armor";
                bool foundCombinedBonus = false;
                if (testLabel.TextLabels != null)
                {
                    for (int i = 0; i < testLabel.TextLabels.Count; i++)
                    {
                        string row = testLabel.TextLabels[i]?.Text;
                        if (row != null && row.IndexOf(expectedBonusText, StringComparison.Ordinal) >= 0)
                            foundCombinedBonus = true;
                    }
                }
                if (!foundCombinedBonus)
                    issues.Add($"InfoPanelMissingCombinedShieldBonus({expectedBonusText})");
            }


            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            for (int p = 0; p < AllBodyParts.Length; p++)
            {
                int idx = (int)AllBodyParts[p];
                if (player.ArmorValues[idx] != baselineAc[idx])
                    issues.Add($"UnequipDidNotRestoreAc({AllBodyParts[p]}:{player.ArmorValues[idx]}/{baselineAc[idx]})");
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[12O.2-Diag] Shield AC sync failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "12O.2: ShieldArmorRating updates covered PlayerEntity ArmorValues, Info panel text, and restores cleanly on unequip", ref passed, ref total, failures);
        }

        private static void VerifyShieldEvasionAndElementalDefenses(
            PlayerEntity player,
            EnemyEntity knight,
            DaggerfallUnityItem enemySword,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            var issues = new List<string>();
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            DaggerfallUnityItem roundShield = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Round_Shield, MAT_SHIELD_MATRIX);
            player.ItemEquipTable.EquipTable[(int)EquipSlots.LeftHand] = roundShield;
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            int leftArmToHitMod = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, knight, (int)BodyParts.LeftArm, enemySword);
            int headToHitMod = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, knight, (int)BodyParts.Head, enemySword);
            if (leftArmToHitMod != -19)
                issues.Add($"CoveredLeftArmToHitMod={leftArmToHitMod} (expected -19)");
            if (headToHitMod != 0)
                issues.Add($"UncoveredHeadToHitMod={headToHitMod} (expected 0)");

            int fireSave = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);
            int fireDr = CustomMaterialDefenseResolver.ComputeElementalDamageReduction(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);
            float poisonMult = CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(player);
            if (fireSave != 25 || fireDr != 8 || !Mathf.Approximately(poisonMult, 0.5f))
                issues.Add($"SpellOrPoisonDefenseMismatch(save={fireSave}/25, dr={fireDr}/8, poison={poisonMult}/0.5)");

            roundShield.currentCondition = 0;
            int brokenToHitMod = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, knight, (int)BodyParts.LeftArm, enemySword);
            if (brokenToHitMod != 0)
                issues.Add($"BrokenShieldStillEvaded(mod={brokenToHitMod})");

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[12O.3-Diag] Shield evasion & elemental defense failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "12O.3: Shield physical evasion, broken-shield suspension, and elemental/poison bonuses pass", ref passed, ref total, failures);
        }

        private static void VerifyShieldEquipEventsAndConditionWear(
            PlayerEntity player,
            EnemyEntity knight,
            DaggerfallUnityItem enemySword,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            var issues = new List<string>();
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            const string skillEquipProbe = "CSF.SelfTest.S12.ShieldEquipEvt";
            CustomSkillRegistry.Register(new CustomSkillDefinition { SkillId = skillEquipProbe, DisplayName = "Shield Equip Probe" });
            SkillEventTriggerSystem.RegisterTrigger(skillEquipProbe, $"{EventTriggerKeys.ON_MATERIAL_EQUIP}:{MAT_SHIELD_MATRIX}", flatAmount: 2, multiplier: 0.0f);
            SkillEventTriggerSystem.RegisterTrigger(skillEquipProbe, $"{EventTriggerKeys.ON_MATERIAL_UNEQUIP}:{MAT_SHIELD_MATRIX}", flatAmount: 3, multiplier: 0.0f);
            try
            {
                DaggerfallUnityItem towerShield = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Tower_Shield, MAT_SHIELD_MATRIX);
                player.ItemEquipTable.EquipTable[(int)EquipSlots.LeftHand] = towerShield;
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                if (CustomSkillRegistry.ActiveStates[skillEquipProbe].Uses != 2)
                    issues.Add($"ShieldEquipEventUses={CustomSkillRegistry.ActiveStates[skillEquipProbe].Uses} (expected 2)");
                int condBefore = towerShield.currentCondition;
                for (int i = 0; i < 40 && towerShield.currentCondition == condBefore; i++)
                {
                    if (PcaoCompatBridge.IsEquipmentDamageEnhancedActive)
                        PcaoDefenseAndArmorHelper.ApplyEquipmentWear(knight, player, 25, enemySword, (int)BodyParts.LeftArm, shieldBlocked: true);
                    else
                        FormulaHelper.DamageEquipment(knight, player, 25, enemySword, (int)BodyParts.LeftArm);
                }
                if (towerShield.currentCondition >= condBefore)
                    issues.Add($"ShieldConditionDidNotWear(before={condBefore}, after={towerShield.currentCondition}, pcaoWear={PcaoCompatBridge.IsEquipmentDamageEnhancedActive}, hasPrevDmgEquip={CustomMaterialItemHooks.prevDamageEquipment != null}, coveredParts={SvaImprovedShieldsHelper.ResolveEffectiveShieldBodyParts(towerShield).Length})");
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                if (CustomSkillRegistry.ActiveStates[skillEquipProbe].Uses != 5)
                    issues.Add($"ShieldUnequipEventUses={CustomSkillRegistry.ActiveStates[skillEquipProbe].Uses} (expected 5)");
            }
            finally
            {
                SkillEventTriggerSystem.UnregisterAllTriggersForSkill(skillEquipProbe);
                CustomSkillRegistry.Unregister(skillEquipProbe);
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[12O.4-Diag] Shield equip event & condition wear failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "12O.4: Shield OnMaterialEquip/OnMaterialUnequip events and combat condition wear pass", ref passed, ref total, failures);
        }
    }
}