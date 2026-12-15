using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests custom material registration, CRUD operations, idempotent item application,
    /// save-file fallback persistence, cross-mod query messages, schema field mapping, and
    /// material replacement across Sections 11A, 11B, 11C, 11K, 11P, 11T, and 11Y.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 11A-11C, 11K, 11P, 11T, 11Y):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 11A.1   | Registering material with MaterialValue=5  | Rejected because values 0..9 are vanilla-reserved|
    /// | 11A.2   | Registering Silver-equiv custom material   | Generates FNV-1a ID &gt;=1000 &amp; derives +40 ToHit  |
    /// | 11B.1   | Updating, querying &amp; unregistering material| Updates DamageModifier=6, lists &amp; removes cleanly|
    /// | 11C.1   | Applying same material to sword twice      | Applies 2x price, 0.5x weight, 1.5x HP once only |
    /// | 11K.1   | Restoring save after material unregistered | Restores fallback material; live reg supersedes  |
    /// | 11P.1   | Querying material by item, tag &amp; value     | Returns matching item, tag list &amp; hit capability |
    /// | 11T.1   | Mapping schema aliases &amp; clamped fields    | Preserves non-empty name, clamps 0..100 &amp; saves  |
    /// | 11Y.1   | Testing artifact AC, SavingThrow &amp; aliases | Halves artifact AC, blocks Fire &amp; swaps cleanly  |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite11_MaterialRegistryAndSchemaTests
    {
        internal static void Run(PlayerEntity player, DaggerfallUnityItem origChest, ref int passed, ref int total, List<string> failures)
        {
            RunSection11Ato11C(ref passed, ref total, failures);
            RunSection11KAnd11P(ref passed, ref total, failures);
            RunSection11TAnd11Y(player, origChest, ref passed, ref total, failures);
        }

        private static void RunSection11Ato11C(ref int passed, ref int total, List<string> failures)
        {
            // 11A.1: Reject MaterialValue < 10
            CustomSkillFrameworkMod.LogTrace("[Suite11][11A] Testing registration guards, deterministic FNV-1a hash, and defaults...");
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_MATERIAL, new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_INVALID_LOW },
                { MaterialDefinitionKeys.MATERIAL_VALUE, 5 },
                { MaterialDefinitionKeys.DISPLAY_NAME, "Invalid Low" }
            }, out bool invalidLowOk);
            if (invalidLowOk)
                Debug.LogWarning("[11A.1-Diag] RegisterMaterial unexpectedly accepted MaterialValue=5.");
            CustomSkillTestHarness.Assert(!invalidLowOk,
                "11A.1: RegisterMaterial should reject MaterialValue < 10 (vanilla 0..9 reserved)", ref passed, ref total, failures);

            // 11A.2: Auto-hash and default derivation
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_MATERIAL, new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_DAEDRABANE },
                { MaterialDefinitionKeys.DISPLAY_NAME, "Daedrabane" },
                { MaterialDefinitionKeys.EQUIVALENT_TIER, WeaponMaterialTypes.Silver },
                { MaterialDefinitionKeys.DAMAGE_MODIFIER, 4 },
                { MaterialDefinitionKeys.WEAPON_ENCHANTMENT_MULTIPLIER, 0.75f }
            }, out bool regOk);

            CustomMaterialDefinition def = CustomMaterialRegistry.GetById(CustomSkillTestConstants.MAT_DAEDRABANE);
            int expectedHash = CustomMaterialRegistry.ComputeDeterministicMaterialValue(CustomSkillTestConstants.MAT_DAEDRABANE);
            bool defaultsOk = regOk && def != null &&
                def.MaterialValue >= CustomMaterialRegistry.AutoHashBaseOffset &&
                def.MaterialValue == expectedHash &&
                def.EffectiveToHitModifier == 40 &&
                Mathf.Approximately(def.EffectiveArmorEnchantmentMultiplier, 0.75f);
            if (!defaultsOk)
                Debug.LogWarning($"[11A.2-Diag] Registration hash/defaults mismatch: val={def?.MaterialValue ?? -1}/{expectedHash}, toHit={def?.EffectiveToHitModifier ?? 0}/40.");
            CustomSkillTestHarness.Assert(defaultsOk,
                $"11A.2: Expected MaterialValue={expectedHash}, EffectiveToHitModifier=40, EffectiveArmorEnchantmentMultiplier=0.75",
                ref passed, ref total, failures);

            // 11B.1: UpdateMaterial, GetMaterial, GetRegisteredMaterials & UnregisterMaterial
            CustomSkillFrameworkMod.LogTrace("[Suite11][11B] Testing UpdateMaterial, GetMaterial, GetRegisteredMaterials, and UnregisterMaterial...");
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UPDATE_MATERIAL, new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_DAEDRABANE },
                { MaterialDefinitionKeys.DAMAGE_MODIFIER, 6 },
                { MaterialDefinitionKeys.TOOLTIP_DESCRIPTION, "Bane of Oblivion." }
            }, out bool updateOk);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_MATERIAL, CustomSkillTestConstants.MAT_DAEDRABANE, out Dictionary<string, object> queriedMat);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_REGISTERED_MATERIALS, null, out List<Dictionary<string, object>> allMats);
            bool crudBeforeUnregOk = updateOk && queriedMat != null && Convert.ToInt32(queriedMat[MaterialDefinitionKeys.DAMAGE_MODIFIER]) == 6 &&
                allMats != null && allMats.Exists(m => string.Equals(m[MaterialDefinitionKeys.MATERIAL_ID] as string, CustomSkillTestConstants.MAT_DAEDRABANE, StringComparison.OrdinalIgnoreCase));
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_MATERIAL, CustomSkillTestConstants.MAT_DAEDRABANE, out bool unregOk);
            bool stillExistsAfterUnreg = CustomMaterialRegistry.GetById(CustomSkillTestConstants.MAT_DAEDRABANE) != null;
            if (!crudBeforeUnregOk || !unregOk || stillExistsAfterUnreg)
                Debug.LogWarning($"[11B.1-Diag] Material CRUD/Unregister mismatch: update={updateOk}, queriedNull={queriedMat == null}, listNull={allMats == null}, unreg={unregOk}, stillExists={stillExistsAfterUnreg}.");

            CustomSkillTestHarness.Assert(crudBeforeUnregOk && unregOk && CustomMaterialRegistry.GetById(CustomSkillTestConstants.MAT_DAEDRABANE) == null,
                "11B.1: UpdateMaterial, GetMaterial, GetRegisteredMaterials, or UnregisterMaterial failed", ref passed, ref total, failures);

            // 11C.1: Idempotent ApplyMaterial & Baseline Stat Scaling
            CustomSkillFrameworkMod.LogTrace("[Suite11][11C] Testing idempotent ApplyMaterial and baseline item multipliers...");
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_DAEDRABANE,
                DisplayName = "Daedrabane",
                EquivalentTier = WeaponMaterialTypes.Silver,
                DyeColor = DyeColors.Red,
                ValueMultiplier = 2.0f,
                WeightMultiplier = 0.5f,
                ConditionMultiplier = 1.5f
            });

            DaggerfallUnityItem sword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            int expectedPrice = Mathf.Max(1, Mathf.RoundToInt(sword.ItemTemplate.basePrice * 2.0f));
            float expectedWeight = Mathf.Max(0.01f, sword.ItemTemplate.baseWeight * 0.5f);
            int expectedHp = Mathf.Max(1, Mathf.RoundToInt(sword.ItemTemplate.hitPoints * 1.5f));

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.APPLY_MATERIAL, new Dictionary<string, object>
            {
                { ModPayloadKeys.ITEM, sword },
                { MaterialDefinitionKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_DAEDRABANE }
            }, out bool apply1Ok);
            bool apply2Ok = CustomMaterialRegistry.ApplyMaterial(sword, CustomSkillTestConstants.MAT_DAEDRABANE);
            bool idempotentOk = apply1Ok && apply2Ok &&
                string.Equals(sword.LongName, "Daedrabane Longsword", StringComparison.Ordinal) &&
                sword.value == expectedPrice &&
                Mathf.Approximately(sword.weightInKg, expectedWeight) &&
                sword.maxCondition == expectedHp &&
                sword.dyeColor == DyeColors.Red;
            if (!idempotentOk)
                Debug.LogWarning($"[11C.1-Diag] Idempotent ApplyMaterial mismatch: name='{sword.LongName}', val={sword.value}/{expectedPrice}.");
            CustomSkillTestHarness.Assert(idempotentOk,
                $"11C.1: Idempotent ApplyMaterial mismatch (name='{sword.LongName}', val={sword.value}/{expectedPrice}, wt={sword.weightInKg}/{expectedWeight}, hp={sword.maxCondition}/{expectedHp})",
                ref passed, ref total, failures);
        }
        private static void RunSection11KAnd11P(ref int passed, ref int total, List<string> failures)
        {
            // 11K.1: Save-File Safety & Graceful Fallback for Unregistered Materials
            CustomSkillFrameworkMod.LogTrace("[Suite11][11K] Testing MaterialFallbacks save/load restoration and live-registration precedence...");
            var saveHandler = new CustomSkillSaveData();
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_FALLBACK_SAVE,
                DisplayName = "Voidforged",
                TooltipDescription = "Forged beyond Mundus.",
                EquivalentTier = WeaponMaterialTypes.Ebony,
                DamageModifier = 7,
                ArmorRating = 9,
                FlatDamageReduction = 2
            });
            int savedMatValue = CustomMaterialRegistry.GetById(CustomSkillTestConstants.MAT_FALLBACK_SAVE).MaterialValue;
            var exportedBlob = saveHandler.GetSaveData() as CustomSkillSaveDataBlob;

            CustomMaterialRegistry.UnregisterMaterial(CustomSkillTestConstants.MAT_FALLBACK_SAVE);
            saveHandler.RestoreSaveData(exportedBlob);
            CustomMaterialDefinition restoredFallback = CustomMaterialRegistry.GetById(CustomSkillTestConstants.MAT_FALLBACK_SAVE);

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_FALLBACK_SAVE,
                DisplayName = "Voidforged Live",
                DamageModifier = 11
            });
            CustomMaterialDefinition liveAfterFallback = CustomMaterialRegistry.GetById(CustomSkillTestConstants.MAT_FALLBACK_SAVE);

            bool fallbackOk = restoredFallback != null && restoredFallback.IsFallback &&
                restoredFallback.MaterialValue == savedMatValue && restoredFallback.DamageModifier == 7 && restoredFallback.ArmorRating == 9 &&
                !restoredFallback.AllowLoot && !restoredFallback.AllowShops &&
                liveAfterFallback != null && !liveAfterFallback.IsFallback && liveAfterFallback.DamageModifier == 11;
            if (!fallbackOk)
                Debug.LogWarning($"[11K.1-Diag] Fallback material save/load or live override failed: fbNull={restoredFallback == null}, isFb={restoredFallback?.IsFallback}, val={restoredFallback?.MaterialValue}/{savedMatValue}, dmg={restoredFallback?.DamageModifier}/7, ar={restoredFallback?.ArmorRating}/9, loot={restoredFallback?.AllowLoot}, shops={restoredFallback?.AllowShops}, liveIsFb={liveAfterFallback?.IsFallback}, liveDmg={liveAfterFallback?.DamageModifier}/11.");

            CustomSkillTestHarness.Assert(fallbackOk,
                "11K.1: Fallback material save/load restoration or live-registration precedence failed", ref passed, ref total, failures);

            // 11P.1: Cross-Mod Discovery & Helper ModMessages
            CustomSkillFrameworkMod.LogTrace("[Suite11][11P] Testing cross-mod discovery and item creation ModMessages...");
            var dummyDaedra = Suite11_MaterialApiTests.CreateTestMonsterEntity(MobileTypes.Daedroth, DFCareer.EnemyGroups.Daedra, WeaponMaterialTypes.Daedric);
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_CROSSMOD_TAG,
                DisplayName = "Hallowed",
                EquivalentTier = WeaponMaterialTypes.Silver,
                DamageModifier = 6,
                CanHitTargets = new List<string> { MonsterGroupNames.DAEDRA },
                Tags = new List<string> { "holy_alloy", "undead_bane" }
            });

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CREATE_CUSTOM_MATERIAL_ITEM, new Dictionary<string, object>
            {
                { ModPayloadKeys.ITEM_GROUP, ItemGroups.Weapons },
                { ModPayloadKeys.TEMPLATE_INDEX, (int)Weapons.Longsword },
                { MaterialDefinitionKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_CROSSMOD_TAG }
            }, out DaggerfallUnityItem createdViaMsg);

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_ITEM_MATERIAL, createdViaMsg, out Dictionary<string, object> queriedItemMat);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_MATERIALS_BY_TAG, "holy_alloy", out List<Dictionary<string, object>> taggedMats);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.HAS_MATERIAL, createdViaMsg, out bool hasMatByItem);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CAN_MATERIAL_HIT_TARGET, new Dictionary<string, object>
            {
                { ModPayloadKeys.ITEM, createdViaMsg },
                { ModPayloadKeys.TARGET, dummyDaedra }
            }, out bool canHitDaedraViaMsg);

            CustomMaterialDefinition crossModDef = CustomMaterialRegistry.GetById(CustomSkillTestConstants.MAT_CROSSMOD_TAG);
            int crossModVal = crossModDef != null ? crossModDef.MaterialValue : 0;
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_MATERIAL, crossModVal, out Dictionary<string, object> queriedByVal);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_MATERIALS_BY_TAG, new Dictionary<string, object> { { ModPayloadKeys.TAG, "undead_bane" } }, out List<Dictionary<string, object>> taggedByDict);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.HAS_MATERIAL, new Dictionary<string, object> { { ModPayloadKeys.MATERIAL_VALUE, crossModVal } }, out bool hasMatByDictVal);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CAN_MATERIAL_HIT_TARGET, new Dictionary<string, object> { { ModPayloadKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_CROSSMOD_TAG }, { ModPayloadKeys.TARGET, dummyDaedra } }, out bool canHitByMatId);

            DaggerfallUnityItem plainIronCheckSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CAN_MATERIAL_HIT_TARGET, new Dictionary<string, object> { { ModPayloadKeys.ITEM, plainIronCheckSword }, { ModPayloadKeys.TARGET, dummyDaedra } }, out bool ironCanHitDaedra);

            bool crossModMsgOk = createdViaMsg != null && queriedItemMat != null &&
                string.Equals(queriedItemMat[MaterialDefinitionKeys.MATERIAL_ID] as string, CustomSkillTestConstants.MAT_CROSSMOD_TAG, StringComparison.OrdinalIgnoreCase) &&
                queriedByVal != null && taggedMats != null && taggedMats.Count == 1 && taggedByDict != null && taggedByDict.Count == 1 &&
                hasMatByItem && hasMatByDictVal && canHitDaedraViaMsg && canHitByMatId && !ironCanHitDaedra;
            if (!crossModMsgOk)
                Debug.LogWarning($"[11P.1-Diag] Cross-mod ModMessage mismatch: created={createdViaMsg != null}, tagCount={taggedMats?.Count ?? -1}, hit={canHitDaedraViaMsg}/{canHitByMatId}/{!ironCanHitDaedra}.");
            CustomSkillTestHarness.Assert(crossModMsgOk,
                $"11P.1: Cross-mod ModMessage check failed (created={createdViaMsg != null}, itemMat={queriedItemMat != null}, tagCount={taggedMats?.Count ?? -1}, hasMat={hasMatByItem}, canHit={canHitDaedraViaMsg})",
                ref passed, ref total, failures);
        }
        private static void RunSection11TAnd11Y(PlayerEntity player, DaggerfallUnityItem origChest, ref int passed, ref int total, List<string> failures)
        {
            // 11T.1: Single-Source-of-Truth DefinitionFieldMapper Round-Trip
            CustomSkillFrameworkMod.LogTrace("[Suite11][11T] Testing DefinitionFieldMapper parse, alias, clamping, export, and fallback round-trip...");
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_MATERIAL, new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_SCHEMA_ROUNDTRIP },
                { MaterialDefinitionKeys.DISPLAY_NAME, "SchemaAlloy" },
                { MaterialDefinitionKeys.CAN_BE_REPAIRED, false },
                { MaterialDefinitionKeys.UNREPAIRABLE_MESSAGE, "Cannot hammer SchemaAlloy." },
                { MaterialDefinitionKeys.ALIAS_DAMAGE_VS_GROUP, new Dictionary<string, int> { { MonsterGroupNames.UNDEAD, 9 } } },
                { MaterialDefinitionKeys.TAGS, new List<string> { "schema_tag" } }
            }, out bool schemaRegOk);

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UPDATE_MATERIAL, new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_SCHEMA_ROUNDTRIP },
                { MaterialDefinitionKeys.DISPLAY_NAME, "" },
                { MaterialDefinitionKeys.POISON_CHANCE, 250 },
                { MaterialDefinitionKeys.VALUE_MULTIPLIER, -5.0f }
            }, out bool schemaUpdOk);

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_MATERIAL, CustomSkillTestConstants.MAT_SCHEMA_ROUNDTRIP, out Dictionary<string, object> schemaExported);
            var schemaSave = new CustomSkillSaveData();
            object schemaBlob = schemaSave.GetSaveData();
            CustomMaterialRegistry.UnregisterMaterial(CustomSkillTestConstants.MAT_SCHEMA_ROUNDTRIP);
            schemaSave.RestoreSaveData(schemaBlob);
            CustomMaterialDefinition schemaRestored = CustomMaterialRegistry.GetById(CustomSkillTestConstants.MAT_SCHEMA_ROUNDTRIP);

            Dictionary<string, object> directExport = CustomMaterialExporter.ExportMaterialDictionary(schemaRestored);
            var exportedDmgVsTarget = schemaExported != null && schemaExported.TryGetValue("DamageVsTarget", out object dmgObj) ? dmgObj as Dictionary<string, int> : null;
            bool schemaOk = schemaRegOk && schemaUpdOk && schemaExported != null && directExport != null &&
                exportedDmgVsTarget != null && exportedDmgVsTarget.TryGetValue(MonsterGroupNames.UNDEAD, out int aliasUndeadDmg) && aliasUndeadDmg == 9 &&
                string.Equals(schemaExported[MaterialDefinitionKeys.DISPLAY_NAME] as string, "SchemaAlloy", StringComparison.Ordinal) &&
                Convert.ToInt32(schemaExported[MaterialDefinitionKeys.POISON_CHANCE]) == 100 &&
                Mathf.Approximately(Convert.ToSingle(schemaExported[MaterialDefinitionKeys.VALUE_MULTIPLIER]), 0.0001f) &&
                schemaRestored != null && schemaRestored.IsFallback && !schemaRestored.CanBeRepaired &&
                string.Equals(schemaRestored.UnrepairableMessage, "Cannot hammer SchemaAlloy.", StringComparison.Ordinal);
            if (!schemaOk)
                Debug.LogWarning($"[11T.1-Diag] DefinitionFieldMapper round-trip failed: reg={schemaRegOk}, upd={schemaUpdOk}, exportedNull={schemaExported == null}, directNull={directExport == null}, name='{schemaExported?[MaterialDefinitionKeys.DISPLAY_NAME]}', poison={schemaExported?[MaterialDefinitionKeys.POISON_CHANCE]}/100, valMult={schemaExported?[MaterialDefinitionKeys.VALUE_MULTIPLIER]}/0.0001, fbNull={schemaRestored == null}, isFb={schemaRestored?.IsFallback}, canRep={schemaRestored?.CanBeRepaired}.");

            CustomSkillTestHarness.Assert(schemaOk,
                "11T.1: DefinitionFieldMapper round-trip parse/clamp/export failed", ref passed, ref total, failures);

            // 11Y.1: Armor Enchantment Multiplier, Artifact AC Halving, SavingThrow Hook, Re-Apply & Aliases
            CustomSkillFrameworkMod.LogTrace("[Suite11][11Y] Testing ArmorEnchantmentMultiplier, Artifact AC halving, SavingThrow hook, re-apply, and aliases...");
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_MATERIAL, new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_ARMOR_ENCH_ART },
                { MaterialDefinitionKeys.DISPLAY_NAME, "Aegisite" },
                { MaterialDefinitionKeys.ARMOR_RATING, 16 },
                { MaterialDefinitionKeys.ARMOR_ENCHANTMENT_MULTIPLIER, 1.5f },
                { MaterialDefinitionKeys.SAVING_THROW_MODIFIERS, new Dictionary<string, int> { { CombatDomainKeys.ELEMENT_FIRE, 100 }, { CombatDomainKeys.ELEMENT_POISON, -100 } } },
                { MaterialDefinitionKeys.POISON_DURATION_MULTIPLIER, 0.5f }
            }, out bool aegisRegOk);

            DaggerfallUnityItem aegisCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            int expectedArmorEnchPower = aegisCuirass.ItemTemplate.enchantmentPoints + Mathf.FloorToInt(aegisCuirass.ItemTemplate.enchantmentPoints * 1.5f);
            CustomMaterialRegistry.ApplyMaterial(aegisCuirass, CustomSkillTestConstants.MAT_ARMOR_ENCH_ART);
            int scaledArmorEnchPower = FormulaHelper.GetItemEnchantmentPower(aegisCuirass);

            DaggerfallUnityItem artifactCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            artifactCuirass.flags |= 0x800;
            CustomMaterialRegistry.ApplyMaterial(artifactCuirass, CustomSkillTestConstants.MAT_ARMOR_ENCH_ART);
            int acBeforeArtifact = player.ArmorValues[(int)BodyParts.Chest];
            player.ItemEquipTable.EquipItem(artifactCuirass, alwaysEquip: true);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            int acWithArtifact = player.ArmorValues[(int)BodyParts.Chest];

            // Verify exact resolved saving-throw bonuses + multi-trial roll behavior under DFU's 5%..95% clamp
            int resolvedFireBonus = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);
            int resolvedPoisonBonus = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(player, DFCareer.Elements.DiseaseOrPoison, DFCareer.EffectFlags.Poison);
            int fireFullSaves = 0;
            int poisonScaledCount = 0;
            for (int r = 0; r < 40; r++)
            {
                if (FormulaHelper.SavingThrow(DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire, player, 0) == 0)
                    fireFullSaves++;
                if (FormulaHelper.SavingThrow(DFCareer.Elements.DiseaseOrPoison, DFCareer.EffectFlags.Poison, player, -100) <= 50)
                    poisonScaledCount++;
            }

            player.ItemEquipTable.UnequipItem(artifactCuirass);
            if (origChest != null) player.ItemEquipTable.EquipItem(origChest, alwaysEquip: true);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = CustomSkillTestConstants.MAT_REAPPLY_A, DisplayName = "FirstAlloy", ValueMultiplier = 2.0f });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = CustomSkillTestConstants.MAT_REAPPLY_B, DisplayName = "SecondAlloy", ValueMultiplier = 3.0f });
            DaggerfallUnityItem swapSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            int rawSwordPrice = swapSword.ItemTemplate.basePrice;
            CustomMaterialRegistry.ApplyMaterial(swapSword, CustomSkillTestConstants.MAT_REAPPLY_A);
            CustomMaterialRegistry.ApplyMaterial(swapSword, CustomSkillTestConstants.MAT_REAPPLY_B);
            bool swapOk = string.Equals(swapSword.LongName, "SecondAlloy Longsword", StringComparison.Ordinal) &&
                swapSword.value == Mathf.Max(1, Mathf.RoundToInt(rawSwordPrice * 3.0f));

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CREATE_CUSTOM_MATERIAL_ITEM, new Dictionary<string, object>
            {
                { ModPayloadKeys.ITEM_GROUP, ItemGroups.Weapons }, { ModPayloadKeys.TEMPLATE_INDEX, (int)Weapons.Arrow },
                { MaterialDefinitionKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_REAPPLY_B }, { ModPayloadKeys.COUNT, 25 }
            }, out DaggerfallUnityItem customArrows);

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_MATERIAL, new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_ALIASES_ALL },
                { MaterialDefinitionKeys.DISPLAY_NAME, "AliasAlloy" },
                { MaterialDefinitionKeys.ARMOR_TINT_COLOR, "#336699" },
                { MaterialDefinitionKeys.ALIAS_ARMOR_VARIANT_LIST, "1, 3" }
            }, out bool aliasRegOk);
            CustomMaterialDefinition aliasDef = CustomMaterialRegistry.GetById(CustomSkillTestConstants.MAT_ALIASES_ALL);

            bool section11YOk = aegisRegOk && scaledArmorEnchPower == expectedArmorEnchPower &&
                acWithArtifact == Mathf.Clamp(acBeforeArtifact - (8 * 5), sbyte.MinValue, sbyte.MaxValue) &&
                resolvedFireBonus == 100 && resolvedPoisonBonus == -100 &&
                fireFullSaves >= 30 && poisonScaledCount == 40 && swapOk &&
                customArrows != null && customArrows.stackCount == 25 &&
                aliasRegOk && aliasDef != null && aliasDef.ArmorVariants.Count == 2;
            if (!section11YOk)
                Debug.LogWarning($"[11Y.1-Diag] Armor/Artifact/SavingThrow/ReApply/Alias check failed: reg={aegisRegOk}, ench={scaledArmorEnchPower}/{expectedArmorEnchPower}, artAc={acWithArtifact}/{Mathf.Clamp(acBeforeArtifact - 40, sbyte.MinValue, sbyte.MaxValue)}, fireBonus={resolvedFireBonus}/100 (saves={fireFullSaves}/40), poisonBonus={resolvedPoisonBonus}/-100 (scaled={poisonScaledCount}/40), swapOk={swapOk} ('{swapSword.LongName}', val={swapSword.value}), arrows={customArrows?.stackCount ?? -1}/25, aliasReg={aliasRegOk}, aliasVars={aliasDef?.ArmorVariants.Count ?? -1}/2.");

            CustomSkillTestHarness.Assert(section11YOk,
                "11Y.1: Armor enchantment multiplier, Artifact AC halving, SavingThrow, re-apply, or aliases failed", ref passed, ref total, failures);
        }
    }
}
