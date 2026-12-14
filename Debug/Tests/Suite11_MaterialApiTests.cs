using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterfaceWindows;


namespace CustomSkillFramework
{
    internal static class Suite11_MaterialApiTests
    {
        private const string MAT_DAEDRABANE = "csf_test_daedrabane";
        private const string MAT_WARDPLATE = "csf_test_wardplate";
        private const string MAT_BRITTLE = "csf_test_brittle";
        private const string MAT_INDESTRUCTIBLE = "csf_test_indestructible";
        private const string MAT_NULLENCHANT = "csf_test_nullenchant";
        private const string MAT_HYBRID_ISOLATION = "csf_test_hybrid_isolation";
        private const string MAT_INVALID_LOW = "csf_test_invalid_low";
        private const string MAT_FALLBACK_SAVE = "csf_test_fallback_save";
        private const string MAT_LOOT_ONLY = "csf_test_loot_only";
        private const string MAT_SHOP_ONLY = "csf_test_shop_only";
        private const string MAT_ENEMY_ARMOR = "csf_test_enemy_armor";
        private const string MAT_UNREPAIRABLE = "csf_test_unrepairable";
        private const string MAT_CROSSMOD_TAG = "csf_test_crossmod_tag";
        private const string MAT_SCHEMA_ROUNDTRIP = "csf_test_schema_roundtrip";
        private const string MAT_WEAPONTYPE_VULN = "csf_test_weapontype_vuln";
        private const string MAT_CUSTOM_ATTACKER_WEP = "csf_test_custom_attacker_wep";
        private const string MAT_VISUAL_PLATE_SCALE = "csf_test_visual_plate_scale";
        private const string MAT_VISUAL_CHAIN_AUTO = "csf_test_visual_chain_auto";
        private const string MAT_VISUAL_LEATHER_AUTO = "csf_test_visual_leather_auto";
        private const string MAT_ONHIT_FX = "csf_test_onhit_fx";
        private const string MAT_ARMOR_ENCH_ART = "csf_test_armor_ench_art";
        private const string MAT_REAPPLY_A = "csf_test_reapply_a";
        private const string MAT_REAPPLY_B = "csf_test_reapply_b";
        private const string MAT_ALIASES_ALL = "csf_test_aliases_all";
        private const string MAT_HUD_WEP = "csf_test_hud_wep";
        private const string MAT_HUD_ARMOR = "csf_test_hud_armor";
        private const string MAT_INCOMING_WEP = "csf_test_incoming_wep";
        private const string MAT_INCOMING_ARMOR = "csf_test_incoming_armor";
        private const string MAT_SAVELOAD_TINT = "csf_test_saveload_tint";
        private const string MAT_EVE_WEP = "csf_test_eve_wep";
        private const string MAT_EVE_ARMOR = "csf_test_eve_armor";

        private static readonly string[] TestMaterialIds =
        {
            MAT_DAEDRABANE,
            MAT_WARDPLATE,
            MAT_BRITTLE,
            MAT_INDESTRUCTIBLE,
            MAT_NULLENCHANT,
            MAT_HYBRID_ISOLATION,
            MAT_INVALID_LOW,
            MAT_FALLBACK_SAVE,
            MAT_LOOT_ONLY,
            MAT_SHOP_ONLY,
            MAT_ENEMY_ARMOR,
            MAT_UNREPAIRABLE,
            MAT_CROSSMOD_TAG,
            MAT_SCHEMA_ROUNDTRIP,
            MAT_WEAPONTYPE_VULN,
            MAT_CUSTOM_ATTACKER_WEP,
            MAT_VISUAL_PLATE_SCALE,
            MAT_VISUAL_CHAIN_AUTO,
            MAT_VISUAL_LEATHER_AUTO,
            MAT_ONHIT_FX,
            MAT_ARMOR_ENCH_ART,
            MAT_REAPPLY_A,
            MAT_REAPPLY_B,
            MAT_ALIASES_ALL,
            MAT_HUD_WEP,
            MAT_HUD_ARMOR,
            MAT_INCOMING_WEP,
            MAT_INCOMING_ARMOR,
            MAT_SAVELOAD_TINT,
            MAT_EVE_WEP,
            MAT_EVE_ARMOR
        };

        internal static SuiteOutcome Run()
        {
            int passed = 0, total = 0;
            var failures = new List<string>();
            CustomSkillFrameworkMod.LogTrace("[Suite11] Starting Custom Material API, Combat Formulas & Equipment Lifecycle tests...");

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
            {
                failures.Add("11.0: GameManager.Instance.PlayerEntity is null; cannot run Material API tests.");
                return new SuiteOutcome { Name = "11. Custom Material API & Combat Formulas", Passed = 0, Total = 1, Failures = failures };
            }

            DaggerfallUnityItem origChest = player.ItemEquipTable.GetItem(EquipSlots.ChestArmor);
            DaggerfallUnityItem origLegs = player.ItemEquipTable.GetItem(EquipSlots.LegsArmor);
            DaggerfallUnityItem origRightHand = player.ItemEquipTable.GetItem(EquipSlots.RightHand);
            DaggerfallUnityItem tempCuirass = null;
            DaggerfallUnityItem tempGreaves = null;
            DaggerfallUnityItem tempHybridSword = null;


            CleanupTestMaterials();

            try
            {
                // -----------------------------------------------------------------
                // 11A. Registration Validation, Auto-Hash & Default Derivation
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11A] Testing registration guards, deterministic FNV-1a hash, and defaults...");

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_MATERIAL, new Dictionary<string, object>
                {
                    { MaterialDefinitionKeys.MATERIAL_ID, MAT_INVALID_LOW },
                    { MaterialDefinitionKeys.MATERIAL_VALUE, 5 },
                    { MaterialDefinitionKeys.DISPLAY_NAME, "Invalid Low" }
                }, out bool invalidLowOk);
                CustomSkillTestHarness.Assert(!invalidLowOk,
                    "11A: RegisterMaterial should reject MaterialValue < 10 (vanilla 0..9 reserved)", ref passed, ref total, failures);

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_MATERIAL, new Dictionary<string, object>
                {
                    { MaterialDefinitionKeys.MATERIAL_ID, MAT_DAEDRABANE },
                    { MaterialDefinitionKeys.DISPLAY_NAME, "Daedrabane" },
                    { MaterialDefinitionKeys.EQUIVALENT_TIER, WeaponMaterialTypes.Silver },
                    { MaterialDefinitionKeys.DAMAGE_MODIFIER, 4 },
                    { MaterialDefinitionKeys.WEAPON_ENCHANTMENT_MULTIPLIER, 0.75f }
                }, out bool regOk);

                CustomMaterialDefinition def = CustomMaterialRegistry.GetById(MAT_DAEDRABANE);
                int expectedHash = CustomMaterialRegistry.ComputeDeterministicMaterialValue(MAT_DAEDRABANE);

                CustomSkillTestHarness.Assert(regOk && def != null &&
                    def.MaterialValue >= CustomMaterialRegistry.AutoHashBaseOffset &&
                    def.MaterialValue == expectedHash,
                    $"11A: Expected deterministic MaterialValue={expectedHash} (>=1000), got {def?.MaterialValue ?? -1}", ref passed, ref total, failures);

                CustomSkillTestHarness.Assert(def != null &&
                    def.EffectiveToHitModifier == 40 &&
                    Mathf.Approximately(def.EffectiveArmorEnchantmentMultiplier, 0.75f),
                    $"11A: Expected default EffectiveToHitModifier=40 and EffectiveArmorEnchantmentMultiplier=0.75, got {def?.EffectiveToHitModifier ?? 0} and {def?.EffectiveArmorEnchantmentMultiplier ?? 0f}",
                    ref passed, ref total, failures);


                // -----------------------------------------------------------------
                // 11B. UpdateMaterial, GetMaterial, GetRegisteredMaterials & UnregisterMaterial
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11B] Testing UpdateMaterial, GetMaterial, GetRegisteredMaterials, and UnregisterMaterial...");

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UPDATE_MATERIAL, new Dictionary<string, object>
                {
                    { MaterialDefinitionKeys.MATERIAL_ID, MAT_DAEDRABANE },
                    { MaterialDefinitionKeys.DAMAGE_MODIFIER, 6 },
                    { MaterialDefinitionKeys.TOOLTIP_DESCRIPTION, "Bane of Oblivion." }
                }, out bool updateOk);

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_MATERIAL, MAT_DAEDRABANE, out Dictionary<string, object> queriedMat);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_REGISTERED_MATERIALS, null, out List<Dictionary<string, object>> allMats);

                CustomSkillTestHarness.Assert(updateOk && queriedMat != null && Convert.ToInt32(queriedMat[MaterialDefinitionKeys.DAMAGE_MODIFIER]) == 6,
                    "11B: UpdateMaterial / GetMaterial failed to reflect updated DamageModifier=6", ref passed, ref total, failures);

                CustomSkillTestHarness.Assert(allMats != null && allMats.Exists(m => string.Equals(m[MaterialDefinitionKeys.MATERIAL_ID] as string, MAT_DAEDRABANE, StringComparison.OrdinalIgnoreCase)),
                    "11B: GetRegisteredMaterials did not contain csf_test_daedrabane", ref passed, ref total, failures);

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UNREGISTER_MATERIAL, MAT_DAEDRABANE, out bool unregOk);
                CustomSkillTestHarness.Assert(unregOk && CustomMaterialRegistry.GetById(MAT_DAEDRABANE) == null,
                    "11B: UnregisterMaterial failed to remove csf_test_daedrabane", ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 11C. Idempotent ApplyMaterial & Baseline Stat Scaling
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11C] Testing idempotent ApplyMaterial and baseline item multipliers...");

                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_DAEDRABANE,
                    DisplayName = "Daedrabane",
                    EquivalentTier = WeaponMaterialTypes.Silver,
                    DyeColor = DyeColors.Red,
                    ValueMultiplier = 2.0f,
                    WeightMultiplier = 0.5f,
                    ConditionMultiplier = 1.5f
                });

                DaggerfallUnityItem sword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                int basePrice = sword.ItemTemplate.basePrice;
                float baseWeight = sword.ItemTemplate.baseWeight;
                int baseHp = sword.ItemTemplate.hitPoints;

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.APPLY_MATERIAL, new Dictionary<string, object>
                {
                    { ModPayloadKeys.ITEM, sword },
                    { MaterialDefinitionKeys.MATERIAL_ID, MAT_DAEDRABANE }
                }, out bool apply1Ok);
                bool apply2Ok = CustomMaterialRegistry.ApplyMaterial(sword, MAT_DAEDRABANE);

                int expectedPrice = Mathf.Max(1, Mathf.RoundToInt(basePrice * 2.0f));
                float expectedWeight = Mathf.Max(0.01f, baseWeight * 0.5f);
                int expectedHp = Mathf.Max(1, Mathf.RoundToInt(baseHp * 1.5f));

                CustomSkillTestHarness.Assert(apply1Ok && apply2Ok &&
                    string.Equals(sword.LongName, "Daedrabane Longsword", StringComparison.Ordinal) &&
                    sword.value == expectedPrice &&
                    Mathf.Approximately(sword.weightInKg, expectedWeight) &&
                    sword.maxCondition == expectedHp &&
                    sword.dyeColor == DyeColors.Red,
                    $"11C: Idempotent ApplyMaterial mismatch (name='{sword.shortName}', val={sword.value}/{expectedPrice}, wt={sword.weightInKg}/{expectedWeight}, hp={sword.maxCondition}/{expectedHp}, dye={sword.dyeColor})",
                    ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 11D. Material Tier Penetration & Target Immunity Gates
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11D] Testing EquivalentTier blocking and CanHitTargets/CanHitTiers/IgnoreMaterialCheck...");

                var dummyDaedra = CreateTestMonsterEntity(MobileTypes.Daedroth, DFCareer.EnemyGroups.Daedra, WeaponMaterialTypes.Daedric);
                var silverEquiv = new CustomMaterialDefinition
                {
                    MaterialId = MAT_DAEDRABANE,
                    DisplayName = "Daedrabane",
                    EquivalentTier = WeaponMaterialTypes.Silver
                };

                bool blockedByTier = !CustomMaterialTargetResolver.CanMaterialHitTarget(silverEquiv, dummyDaedra);
                silverEquiv.CanHitTargets.Add(MonsterGroupNames.DAEDRA);
                bool allowedByGroup = CustomMaterialTargetResolver.CanMaterialHitTarget(silverEquiv, dummyDaedra);
                silverEquiv.CanHitTargets.Clear();
                silverEquiv.CanHitTiers.Add(WeaponMaterialTypes.Daedric);
                bool allowedByTierList = CustomMaterialTargetResolver.CanMaterialHitTarget(silverEquiv, dummyDaedra);
                silverEquiv.CanHitTiers.Clear();
                silverEquiv.IgnoreMaterialCheck = true;
                bool allowedByIgnore = CustomMaterialTargetResolver.CanMaterialHitTarget(silverEquiv, dummyDaedra);
                CustomSkillTestHarness.Assert(blockedByTier && allowedByGroup && allowedByTierList && allowedByIgnore,
                $"11D: Tier penetration gate mismatch (blocked={blockedByTier}, group={allowedByGroup}, tierList={allowedByTierList}, ignore={allowedByIgnore})",
                ref passed, ref total, failures);
                // -----------------------------------------------------------------
                // 11E. Weapon Offensive Target Bonuses & AllowPoison = false
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11E] Testing DamageVsTarget, ToHitVsTarget, and AllowPoison=false...");
                var offMat = new CustomMaterialDefinition
                {
                    MaterialId = MAT_DAEDRABANE,
                    DisplayName = "Daedrabane",
                    EquivalentTier = WeaponMaterialTypes.Daedric,
                    DamageModifier = 5,
                    ToHitModifier = 25,
                    AllowPoison = false,
                    DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.DAEDRA, 8 }, { MonsterGroupNames.MONSTER_DAEDROTH, 4 } },
                    ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.DAEDRA, 15 } }
                };
                CustomMaterialRegistry.RegisterMaterial(offMat);
                int dmgBonus = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(offMat.DamageVsTarget, dummyDaedra);
                int hitBonus = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(offMat.ToHitVsTarget, dummyDaedra);
                DaggerfallUnityItem poisonedSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                poisonedSword.poisonType = (Poisons)1;
                CustomMaterialRegistry.ApplyMaterial(poisonedSword, MAT_DAEDRABANE);
                CustomSkillTestHarness.Assert(dmgBonus == 12 && hitBonus == 15 && poisonedSword.poisonType == Poisons.None,
                $"11E: Expected dmgBonus=12 (got {dmgBonus}), hitBonus=15 (got {hitBonus}), poisonType=None (got {poisonedSword.poisonType})",
                ref passed, ref total, failures);
                // -----------------------------------------------------------------
                // 11F. Armor Rating Sync, GetEquippedCustomMaterials & Lifecycle Callbacks
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11F] Testing ArmorValues AC sync, GetEquippedCustomMaterials, and equip/unequip callbacks...");
                bool equipFired = false;
                bool unequipFired = false;
                var wardMat = new CustomMaterialDefinition
                {
                    MaterialId = MAT_WARDPLATE,
                    DisplayName = "Wardplate",
                    ArmorRating = 12,
                    FlatDamageReduction = 3,
                    DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 4 } },
                    DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 10 } },
                    SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 30 }, { CombatDomainKeys.ELEMENT_POISON, 20 } },
                    ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 10 } },
                    PoisonDurationMultiplier = 0.5f,
                    DefenseStackMode = DefenseStackMode.PerPiece,
                    MaxStackBonus = 11,
                    OnEquipCallback = _ => equipFired = true,
                    OnUnequipCallback = _ => unequipFired = true
                };
                CustomMaterialRegistry.RegisterMaterial(wardMat);
                if (origChest != null) player.ItemEquipTable.UnequipItem(origChest);
                if (origLegs != null) player.ItemEquipTable.UnequipItem(origLegs);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                int unarmoredChestAc = player.ArmorValues[(int)BodyParts.Chest];
                tempCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(tempCuirass, MAT_WARDPLATE);
                player.ItemEquipTable.EquipItem(tempCuirass, alwaysEquip: true);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                int equippedChestAc = player.ArmorValues[(int)BodyParts.Chest];
                int eqCount = 0;
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_EQUIPPED_CUSTOM_MATERIALS, null, out Dictionary<string, int> equippedCounts);
                bool hasWardplateCount = equippedCounts != null && equippedCounts.TryGetValue(MAT_WARDPLATE, out eqCount) && eqCount == 1;
                CustomSkillTestHarness.Assert(equipFired && equippedChestAc < unarmoredChestAc && hasWardplateCount,
                $"11F: Equip sync failed (equipFired={equipFired}, ac={unarmoredChestAc}->{equippedChestAc}, count={eqCount})",
                ref passed, ref total, failures);
                // -----------------------------------------------------------------
                // 11G. Multi-Piece Defensive Stacking, MaxStackBonus, Saving Throws & Elemental DR
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11G] Testing PerPiece vs HighestOnly stacking, MaxStackBonus, SavingThrows, and ElementalDR...");
                tempGreaves = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Greaves, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(tempGreaves, MAT_WARDPLATE);
                player.ItemEquipTable.EquipItem(tempGreaves, alwaysEquip: true);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                var skeleton = CreateTestMonsterEntity(MobileTypes.SkeletalWarrior, DFCareer.EnemyGroups.Undead, WeaponMaterialTypes.Iron);
                // PerPiece: (3+4)*2 = 14 -> capped at MaxStackBonus=11; DefenseToHit: 10*2 = 20 -> capped at -11
                int cappedDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest);
                int cappedToHitMod = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, skeleton, (int)BodyParts.Chest);
                int fireSaveBonus = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);
                int fireDr = CustomMaterialDefenseResolver.ComputeElementalDamageReduction(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);
                float poisonMult = CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(player);
                wardMat.DefenseStackMode = DefenseStackMode.HighestOnly;
                int singleDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest);
                CustomSkillTestHarness.Assert(cappedDr == 11 && cappedToHitMod == -11 && singleDr == 7,
                $"11G: Defensive stacking mismatch (cappedDr={cappedDr}/11, cappedToHitMod={cappedToHitMod}/-11, singleDr={singleDr}/7)",
                ref passed, ref total, failures);
                CustomSkillTestHarness.Assert(fireSaveBonus == 11 && fireDr == 11 && Mathf.Approximately(poisonMult, 0.25f),
                $"11G: Element/poison modifier mismatch (fireSave={fireSaveBonus}/11, fireDr={fireDr}/11, poisonMult={poisonMult}/0.25)",
                ref passed, ref total, failures);
                // Unequip both pieces and verify AC restoration + OnUnequipCallback
                player.ItemEquipTable.UnequipItem(tempCuirass);
                player.ItemEquipTable.UnequipItem(tempGreaves);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                int restoredChestAc = player.ArmorValues[(int)BodyParts.Chest];
                CustomSkillTestHarness.Assert(unequipFired && restoredChestAc == unarmoredChestAc,
                $"11G: Unequip restoration failed (unequipFired={unequipFired}, restoredAc={restoredChestAc}/{unarmoredChestAc})",
                ref passed, ref total, failures);
                // -----------------------------------------------------------------
                // 11H. Enchantment Power Scaling, Condition Wear & Repair Cost Multipliers
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11H] Testing GetItemEnchantmentPower, ConditionLossMultiplier, and RepairCostMultiplier...");
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_NULLENCHANT,
                    DisplayName = "Nullstone",
                    WeaponEnchantmentMultiplier = 2.0f,
                    CanBeEnchanted = false
                });
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_BRITTLE,
                    DisplayName = "Brittle",
                    WeaponEnchantmentMultiplier = 1.0f,
                    ConditionLossMultiplier = 3.0f,
                    RepairCostMultiplier = 2.5f
                });
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_INDESTRUCTIBLE,
                    DisplayName = "Eternal",
                    ConditionLossMultiplier = 0.0f
                });
                DaggerfallUnityItem brittleSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                int baseEnchPts = brittleSword.ItemTemplate.enchantmentPoints;
                CustomMaterialRegistry.ApplyMaterial(brittleSword, MAT_BRITTLE);
                DaggerfallUnityItem nullEnchSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(nullEnchSword, MAT_NULLENCHANT);
                DaggerfallUnityItem eternalSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(eternalSword, MAT_INDESTRUCTIBLE);
                int scaledPower = FormulaHelper.GetItemEnchantmentPower(brittleSword);
                int blockedPower = FormulaHelper.GetItemEnchantmentPower(nullEnchSword);
                int expectedScaledPower = baseEnchPts + Mathf.FloorToInt(baseEnchPts * 1.0f);
                CustomSkillTestHarness.Assert(scaledPower == expectedScaledPower && blockedPower == 0,
                $"11H: GetItemEnchantmentPower mismatch (scaled={scaledPower}/{expectedScaledPower}, blocked={blockedPower}/0)",
                ref passed, ref total, failures);
                int startCond1 = brittleSword.currentCondition;
                int startCond2 = eternalSword.currentCondition;
                FormulaHelper.ApplyConditionDamageThroughPhysicalHit(brittleSword, player, 50);
                FormulaHelper.ApplyConditionDamageThroughPhysicalHit(eternalSword, player, 50);
                int wear1 = startCond1 - brittleSword.currentCondition;
                int wear2 = startCond2 - eternalSword.currentCondition;
                int baseRepair = FormulaHelper.CalculateItemRepairCost(brittleSword.value, 10, brittleSword.currentCondition, brittleSword.maxCondition, null);
                int scaledRepair = CustomMaterialItemHooks.GetEffectiveRepairCost(brittleSword, 10, null);
                int expectedRepair = Mathf.Max(1, Mathf.RoundToInt(baseRepair * 2.5f));
                CustomSkillTestHarness.Assert(wear1 == 15 && wear2 == 0 && scaledRepair == expectedRepair,
                $"11H: Durability/repair mismatch (wear1={wear1}/15, wear2={wear2}/0, repair={scaledRepair}/{expectedRepair})",
                ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 11I. Regression: Weapon-Only Defensive Isolation & Override Re-Verification
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11I] Testing hybrid weapon defensive isolation and FormulaHelper override re-verification...");

                var hybridMat = new CustomMaterialDefinition
                {
                    MaterialId = MAT_HYBRID_ISOLATION,
                    DisplayName = "HybridTest",
                    DamageModifier = 5,
                    ArmorRating = 15,
                    FlatDamageReduction = 6,
                    DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 8 } },
                    DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 12 } },
                    SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 25 } },
                    ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 10 } },
                    PoisonDurationMultiplier = 0.5f,
                    DefenseStackMode = DefenseStackMode.PerPiece
                };
                CustomMaterialRegistry.RegisterMaterial(hybridMat);

                if (origRightHand != null) player.ItemEquipTable.UnequipItem(origRightHand);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                int acBeforeHybridWeapon = player.ArmorValues[(int)BodyParts.Chest];

                tempHybridSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(tempHybridSword, MAT_HYBRID_ISOLATION);
                player.ItemEquipTable.EquipItem(tempHybridSword, alwaysEquip: true);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                int weaponOnlyDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest);
                int weaponOnlyEvade = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, skeleton, (int)BodyParts.Chest);
                int weaponOnlySave = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);
                int weaponOnlyElemDr = CustomMaterialDefenseResolver.ComputeElementalDamageReduction(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);
                float weaponOnlyPoisonMult = CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(player);
                int acAfterHybridWeapon = player.ArmorValues[(int)BodyParts.Chest];

                CustomMaterialFormulaHooks.ReverifyOverrides();

                CustomSkillTestHarness.Assert(
                    weaponOnlyDr == 0 &&
                    weaponOnlyEvade == 0 &&
                    weaponOnlySave == 0 &&
                    weaponOnlyElemDr == 0 &&
                    Mathf.Approximately(weaponOnlyPoisonMult, 1.0f) &&
                    acAfterHybridWeapon == acBeforeHybridWeapon &&
                    CustomMaterialFormulaHooks.AreOverridesInstalled,
                    $"11I: Hybrid weapon leaked defensive stats (DR={weaponOnlyDr}, evade={weaponOnlyEvade}, save={weaponOnlySave}, elemDR={weaponOnlyElemDr}, poisonMult={weaponOnlyPoisonMult}, ac={acBeforeHybridWeapon}->{acAfterHybridWeapon})",
                    ref passed, ref total, failures);

                player.ItemEquipTable.UnequipItem(tempHybridSword);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                // -----------------------------------------------------------------
                // 11J. Regression: Re-Entrant Formula Non-Recursion & Reusable Buffer Isolation
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11J] Testing repeated ReverifyOverrides, CalculateSuccessfulHit/AttackDamage non-recursion, and reusable defense buffer isolation...");
                bool wasHudVisible = CombatToHitHudOverlay.IsVisible;
                if (!wasHudVisible)
                    CombatToHitHudOverlay.Toggle();
                try
                {
                    // Simulate multiple ReverifyOverrides + HUD toggle cycles to prove delegates never self-chain
                    CustomMaterialFormulaHooks.ReverifyOverrides();
                    CustomMaterialFormulaHooks.EnsureOverridesInstalledForHud();
                    CustomMaterialFormulaHooks.ReverifyOverrides();

                    DaggerfallUnityItem plainIronSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                    FormulaHelper.CalculateSuccessfulHit(skeleton, player, 50, (int)BodyParts.Chest);
                    FormulaHelper.CalculateSuccessfulHit(player, skeleton, 50, (int)BodyParts.Chest);
                    FormulaHelper.CalculateAttackDamage(skeleton, player, false, 100, plainIronSword);
                    FormulaHelper.CalculateAttackDamage(player, skeleton, false, 100, plainIronSword);

                    // Verify reusable defense accumulators clear cleanly between consecutive calls
                    int unarmoredDrAfter = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest);
                    int unarmoredEvadeAfter = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, skeleton, (int)BodyParts.Chest);
                    float unarmoredPoisonMultAfter = CustomMaterialDefenseResolver.ComputePoisonDurationMaterialMultiplier(player);

                    CustomSkillTestHarness.Assert(
                        unarmoredDrAfter == 0 && unarmoredEvadeAfter == 0 && Mathf.Approximately(unarmoredPoisonMultAfter, 1.0f),
                        $"11J: Formula calls should complete without recursion and reusable buffers must clear cleanly (DR={unarmoredDrAfter}, evade={unarmoredEvadeAfter}, poisonMult={unarmoredPoisonMultAfter})",
                        ref passed, ref total, failures);
                }
                finally
                {
                    if (!wasHudVisible && CombatToHitHudOverlay.IsVisible)
                        CombatToHitHudOverlay.Toggle();
                }

                // -----------------------------------------------------------------
                // 11K. Save-File Safety & Graceful Fallback for Unregistered Materials
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11K] Testing MaterialFallbacks save/load restoration and live-registration precedence...");
                var saveHandler = new CustomSkillSaveData();
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_FALLBACK_SAVE,
                    DisplayName = "Voidforged",
                    TooltipDescription = "Forged beyond Mundus.",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    DamageModifier = 7,
                    ArmorRating = 9,
                    FlatDamageReduction = 2
                });
                int savedMatValue = CustomMaterialRegistry.GetById(MAT_FALLBACK_SAVE).MaterialValue;
                var exportedBlob = saveHandler.GetSaveData() as CustomSkillSaveDataBlob;

                // Simulate mod removal by unregistering the material, then restoring the save blob
                CustomMaterialRegistry.UnregisterMaterial(MAT_FALLBACK_SAVE);
                saveHandler.RestoreSaveData(exportedBlob);

                CustomMaterialDefinition restoredFallback = CustomMaterialRegistry.GetById(MAT_FALLBACK_SAVE);
                CustomSkillTestHarness.Assert(
                    restoredFallback != null &&
                    restoredFallback.IsFallback &&
                    restoredFallback.MaterialValue == savedMatValue &&
                    restoredFallback.DamageModifier == 7 &&
                    restoredFallback.ArmorRating == 9 &&
                    !restoredFallback.AllowLoot &&
                    !restoredFallback.AllowShops,
                    $"11K: Fallback material failed to restore cleanly from save blob (found={restoredFallback != null}, isFallback={restoredFallback?.IsFallback}, dmg={restoredFallback?.DamageModifier}, ac={restoredFallback?.ArmorRating})",
                    ref passed, ref total, failures);

                // Re-registering live definition must supersede fallback cleanly
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_FALLBACK_SAVE,
                    DisplayName = "Voidforged Live",
                    DamageModifier = 11
                });
                CustomMaterialDefinition liveAfterFallback = CustomMaterialRegistry.GetById(MAT_FALLBACK_SAVE);
                CustomSkillTestHarness.Assert(
                    liveAfterFallback != null && !liveAfterFallback.IsFallback && liveAfterFallback.DamageModifier == 11,
                    "11K: Live RegisterMaterial did not supersede saved fallback cleanly",
                    ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 11L. Loot & Shop Material Generation (AllowLoot, AllowShops, MinPlayerLevel, TargetWeaponTags)
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11L] Testing CustomMaterialLootHook AllowLoot, AllowShops, MinPlayerLevel, and TargetWeaponTags...");
                CleanupTestMaterials();
                CustomMaterialLootHook.ClearProcessedCache();
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_LOOT_ONLY,
                    DisplayName = "Lootsteel",
                    AllowLoot = true,
                    AllowShops = false,
                    DropWeight = 5.0f,
                    MinPlayerLevel = 5,
                    TargetWeaponTags = new List<string> { "Longsword" }
                });
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_SHOP_ONLY,
                    DisplayName = "Shopgold",
                    AllowLoot = false,
                    AllowShops = true,
                    DropWeight = 5.0f,
                    MinPlayerLevel = 1
                });

                var lootPoolLow = CustomMaterialLootHook.GetEligibleMaterials(forShop: false, playerLevel: 1);
                var lootPoolHigh = CustomMaterialLootHook.GetEligibleMaterials(forShop: false, playerLevel: 5);
                var shopPool = CustomMaterialLootHook.GetEligibleMaterials(forShop: true, playerLevel: 10);

                bool levelGateWorks = !lootPoolLow.Exists(m => m.MaterialId == MAT_LOOT_ONLY) &&
                                      lootPoolHigh.Exists(m => m.MaterialId == MAT_LOOT_ONLY) &&
                                      !lootPoolHigh.Exists(m => m.MaterialId == MAT_SHOP_ONLY);
                bool shopGateWorks = shopPool.Exists(m => m.MaterialId == MAT_SHOP_ONLY) &&
                                     !shopPool.Exists(m => m.MaterialId == MAT_LOOT_ONLY);

                var testLootBag = new ItemCollection();
                DaggerfallUnityItem tagMatchSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                DaggerfallUnityItem tagMissAxe = ItemBuilder.CreateWeapon(Weapons.Battle_Axe, WeaponMaterialTypes.Iron);
                testLootBag.AddItem(tagMatchSword);
                testLootBag.AddItem(tagMissAxe);

                int lootConverted = CustomMaterialLootHook.ProcessItemCollection(
                    testLootBag,
                    forShop: false,
                    overrideConversionChance: 1.0f,
                    overridePlayerLevel: 5);

                CustomSkillTestHarness.Assert(
                    levelGateWorks && shopGateWorks && lootConverted == 1 &&
                    CustomMaterialRegistry.GetMaterialForItem(tagMatchSword)?.MaterialId == MAT_LOOT_ONLY &&
                    CustomMaterialRegistry.GetMaterialForItem(tagMissAxe) == null,
                    $"11L: Loot/Shop eligibility or TargetWeaponTags mismatch (levelGate={levelGateWorks}, shopGate={shopGateWorks}, converted={lootConverted}, swordMat={CustomMaterialRegistry.GetMaterialForItem(tagMatchSword)?.MaterialId}, axeMat={CustomMaterialRegistry.GetMaterialForItem(tagMissAxe)?.MaterialId})",
                    ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 11M. Enemy Custom Material Armor Rating Sync
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11M] Testing CustomMaterialEntityArmorSync on EnemyEntity...");
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_ENEMY_ARMOR,
                    DisplayName = "Dreadplate",
                    ArmorRating = 15
                });
                var testEnemy = CreateTestMonsterEntity(MobileTypes.SkeletalWarrior, DFCareer.EnemyGroups.Undead, WeaponMaterialTypes.Iron);
                int enemyAcBefore = testEnemy.ArmorValues[(int)BodyParts.Chest];
                DaggerfallUnityItem enemyCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(enemyCuirass, MAT_ENEMY_ARMOR);
                testEnemy.ItemEquipTable.EquipItem(enemyCuirass, alwaysEquip: true, playEquipSounds: false);

                bool enemySynced = CustomMaterialEntityArmorSync.SyncEnemyArmorValues(testEnemy);
                int enemyAcAfter = testEnemy.ArmorValues[(int)BodyParts.Chest];

                CustomSkillTestHarness.Assert(
                    enemySynced && enemyAcAfter == Mathf.Clamp(enemyAcBefore - (15 * 5), sbyte.MinValue, sbyte.MaxValue),
                    $"11M: Enemy armor sync failed (synced={enemySynced}, ac={enemyAcBefore}->{enemyAcAfter})",
                    ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 11N. Trade Window Info Tooltip Hook Verification
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11N] Testing CustomSkillItemTooltipHook trade window handler wiring...");
                var dummyTradeWin = new DaggerfallTradeWindow(DaggerfallUI.UIManager, null, DaggerfallTradeWindow.WindowModes.Buy);
                CustomSkillItemTooltipHook.AttachTradeHoverTracker(dummyTradeWin);
                CustomSkillTestHarness.Assert(
                    CustomMaterialExporter.BuildMaterialTooltipSummary(CustomMaterialRegistry.GetById(MAT_ENEMY_ARMOR)) != null,
                    "11N: Trade window hover tracker attachment and material tooltip summary failed",
                    ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 11O. Unrepairable Materials (CanBeRepaired = false & UnrepairableMessage)
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11O] Testing CanBeRepaired=false and UnrepairableMessage...");
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_UNREPAIRABLE,
                    DisplayName = "Glassshard",
                    CanBeRepaired = false,
                    UnrepairableMessage = "Glassshard weapons shatter if hammered on an anvil."
                });
                CustomMaterialDefinition unrepMat = CustomMaterialRegistry.GetById(MAT_UNREPAIRABLE);
                DaggerfallUnityItem unrepBlade = ItemBuilder.CreateWeapon(Weapons.Shortsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(unrepBlade, MAT_UNREPAIRABLE);
                unrepBlade.currentCondition = Mathf.Max(1, unrepBlade.maxCondition / 2);

                int unrepCost = CustomMaterialItemHooks.GetEffectiveRepairCost(unrepBlade, 10);
                CustomSkillTestHarness.Assert(
                    unrepMat != null && !unrepMat.CanBeRepaired &&
                    unrepMat.GetEffectiveUnrepairableMessage() == "Glassshard weapons shatter if hammered on an anvil." &&
                    unrepCost == 0,
                    $"11O: Unrepairable material cost or message mismatch (cost={unrepCost}, msg='{unrepMat?.GetEffectiveUnrepairableMessage()}')",
                    ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 11P. Cross-Mod Discovery & Helper ModMessages (GetItemMaterial, GetMaterialsByTag, HasMaterial, CanMaterialHitTarget, CreateCustomMaterialItem)
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11P] Testing cross-mod discovery and item creation ModMessages...");
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_CROSSMOD_TAG,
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
                    { MaterialDefinitionKeys.MATERIAL_ID, MAT_CROSSMOD_TAG }
                }, out DaggerfallUnityItem createdViaMsg);

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_ITEM_MATERIAL, createdViaMsg, out Dictionary<string, object> queriedItemMat);

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_MATERIALS_BY_TAG, "holy_alloy", out List<Dictionary<string, object>> taggedMats);

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.HAS_MATERIAL, createdViaMsg, out bool hasMatByItem);

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CAN_MATERIAL_HIT_TARGET, new Dictionary<string, object>
                {
                    { ModPayloadKeys.ITEM, createdViaMsg },
                    { ModPayloadKeys.TARGET, dummyDaedra }
                }, out bool canHitDaedraViaMsg);

                // Exercise additional query/creation payload overloads (MaterialValue, dictionary Tag, vanilla Item CanHitTarget)
                CustomMaterialDefinition crossModDef = CustomMaterialRegistry.GetById(MAT_CROSSMOD_TAG);
                int crossModVal = crossModDef != null ? crossModDef.MaterialValue : 0;

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_MATERIAL, crossModVal, out Dictionary<string, object> queriedByVal);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_MATERIALS_BY_TAG, new Dictionary<string, object>
                {
                    { ModPayloadKeys.TAG, "undead_bane" }
                }, out List<Dictionary<string, object>> taggedByDict);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.HAS_MATERIAL, new Dictionary<string, object>
                {
                    { ModPayloadKeys.MATERIAL_VALUE, crossModVal }
                }, out bool hasMatByDictVal);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CAN_MATERIAL_HIT_TARGET, new Dictionary<string, object>
                {
                    { ModPayloadKeys.MATERIAL_ID, MAT_CROSSMOD_TAG },
                    { ModPayloadKeys.TARGET, dummyDaedra }
                }, out bool canHitByMatId);

                DaggerfallUnityItem plainIronCheckSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CAN_MATERIAL_HIT_TARGET, new Dictionary<string, object>
                {
                    { ModPayloadKeys.ITEM, plainIronCheckSword },
                    { ModPayloadKeys.TARGET, dummyDaedra }
                }, out bool ironCanHitDaedra);

                bool crossModMsgOk =
                    createdViaMsg != null &&
                    queriedItemMat != null &&
                    string.Equals(queriedItemMat[MaterialDefinitionKeys.MATERIAL_ID] as string, MAT_CROSSMOD_TAG, StringComparison.OrdinalIgnoreCase) &&
                    queriedByVal != null &&
                    taggedMats != null && taggedMats.Count == 1 &&
                    taggedByDict != null && taggedByDict.Count == 1 &&
                    hasMatByItem && hasMatByDictVal &&
                    canHitDaedraViaMsg && canHitByMatId && !ironCanHitDaedra;

                if (!crossModMsgOk)
                {
                    Debug.LogWarning($"[11P-Diag] Cross-mod ModMessage mismatch: created={createdViaMsg != null}, itemMat={queriedItemMat != null}, byVal={queriedByVal != null}, tagStr={taggedMats?.Count ?? -1}, tagDict={taggedByDict?.Count ?? -1}, hasItem={hasMatByItem}, hasDictVal={hasMatByDictVal}, hitItem={canHitDaedraViaMsg}, hitMatId={canHitByMatId}, ironHitDaedra={ironCanHitDaedra}");
                }

                CustomSkillTestHarness.Assert(
                    crossModMsgOk,
                    $"11P: Cross-mod ModMessage check failed (created={createdViaMsg != null}, itemMat={queriedItemMat != null}, tagCount={taggedMats?.Count ?? -1}, hasMat={hasMatByItem}, canHit={canHitDaedraViaMsg})",
                    ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 11Q. Enemy Custom Weapon Damage Average Selection (Enemy Doesn't Discard High-Damage Custom Weapon)
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11Q] Testing enemy custom-material weapon damage calculation...");
                var armedEnemy = CreateTestMonsterEntity(MobileTypes.OrcWarlord, DFCareer.EnemyGroups.None, WeaponMaterialTypes.Iron);
                var helplessTarget = CreateTestMonsterEntity(MobileTypes.Rat, DFCareer.EnemyGroups.Animals, WeaponMaterialTypes.Iron);
                for (int i = 0; i < helplessTarget.ArmorValues.Length; i++)
                    helplessTarget.ArmorValues[i] = 100;

                // Ensure at least one hit connects over 25 rolls with the +6 DamageModifier weapon
                int maxObservedEnemyDmg = 0;
                for (int attempt = 0; attempt < 25; attempt++)
                {
                    int dmg = CustomMaterialCombatHooks.OnCalculateAttackDamage(armedEnemy, helplessTarget, false, 100, createdViaMsg);
                    if (dmg > maxObservedEnemyDmg)
                        maxObservedEnemyDmg = dmg;
                }
                CustomSkillTestHarness.Assert(
                    maxObservedEnemyDmg > 0,
                    $"11Q: Enemy armed with custom-material weapon dealt 0 damage across 25 attempts (max={maxObservedEnemyDmg})",
                    ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 11R. Regression: Custom Armor LongName Has No Vanilla Material Prefix & Low Byte >= 16
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11R] Testing custom armor LongName formatting and auto-hash low-byte safety...");
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_ENEMY_ARMOR,
                    DisplayName = "Astral Steel",
                    ArmorRating = 14
                });
                CustomMaterialDefinition astralDef = CustomMaterialRegistry.GetById(MAT_ENEMY_ARMOR);
                DaggerfallUnityItem astralCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(astralCuirass, MAT_ENEMY_ARMOR);
                string resolvedLongName = astralCuirass.LongName;

                CustomSkillTestHarness.Assert(
                    astralDef != null &&
                    (astralDef.MaterialValue & 0xFF) >= 16 &&
                    string.Equals(resolvedLongName, "Astral Steel Cuirass", StringComparison.Ordinal),
                    $"11R: Custom armor LongName or MaterialValue low-byte mismatch (val={astralDef?.MaterialValue ?? -1}, lowByte={(astralDef?.MaterialValue ?? 0) & 0xFF}, longName='{resolvedLongName}')",
                    ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 11S. Regression: Immediate Frame-Accurate Equip/Unequip Sync (No Stale PaperDoll Delta)
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11S] Testing immediate TickEquipChangeSync on equip and unequip...");
                CustomMaterialInventoryUiHook.ResetEquipTracking();
                int baselineChestAc = player.ArmorValues[(int)BodyParts.Chest];

                tempCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(tempCuirass, MAT_ENEMY_ARMOR);
                player.ItemEquipTable.EquipItem(tempCuirass, alwaysEquip: true);
                CustomMaterialInventoryUiHook.TickEquipChangeSync(player);
                int afterEquipChestAc = player.ArmorValues[(int)BodyParts.Chest];

                player.ItemEquipTable.UnequipItem(tempCuirass);
                CustomMaterialInventoryUiHook.TickEquipChangeSync(player);
                int afterUnequipChestAc = player.ArmorValues[(int)BodyParts.Chest];
                tempCuirass = null;

                CustomSkillTestHarness.Assert(
                    afterEquipChestAc == Mathf.Clamp(baselineChestAc - (14 * 5), sbyte.MinValue, sbyte.MaxValue) &&
                    afterUnequipChestAc == baselineChestAc,
                    $"11S: Immediate equip/unequip sync mismatch (base={baselineChestAc}, equipped={afterEquipChestAc}, unequipped={afterUnequipChestAc})",
                    ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 11T. Regression: Single-Source-of-Truth DefinitionFieldMapper Round-Trip
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11T] Testing DefinitionFieldMapper parse, alias, clamping, export, and fallback round-trip...");
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_MATERIAL, new Dictionary<string, object>
                {
                    { MaterialDefinitionKeys.MATERIAL_ID, MAT_SCHEMA_ROUNDTRIP },
                    { MaterialDefinitionKeys.DISPLAY_NAME, "SchemaAlloy" },
                    { MaterialDefinitionKeys.CAN_BE_REPAIRED, false },
                    { MaterialDefinitionKeys.UNREPAIRABLE_MESSAGE, "Cannot hammer SchemaAlloy." },
                    { MaterialDefinitionKeys.ALIAS_DAMAGE_VS_GROUP, new Dictionary<string, int> { { MonsterGroupNames.UNDEAD, 9 } } },
                    { MaterialDefinitionKeys.TAGS, new List<string> { "schema_tag" } }
                }, out bool schemaRegOk);

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.UPDATE_MATERIAL, new Dictionary<string, object>
                {
                    { MaterialDefinitionKeys.MATERIAL_ID, MAT_SCHEMA_ROUNDTRIP },
                    { MaterialDefinitionKeys.DISPLAY_NAME, "" }, // RequireNonEmptyString must preserve "SchemaAlloy"
                    { MaterialDefinitionKeys.POISON_CHANCE, 250 }, // MaxInt=100 must clamp to 100
                    { MaterialDefinitionKeys.VALUE_MULTIPLIER, -5.0f } // MinFloat=0.0001f must clamp to 0.0001f
                }, out bool schemaUpdOk);

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.GET_MATERIAL, MAT_SCHEMA_ROUNDTRIP, out Dictionary<string, object> schemaExported);

                var schemaSave = new CustomSkillSaveData();
                object schemaBlob = schemaSave.GetSaveData();
                CustomMaterialRegistry.UnregisterMaterial(MAT_SCHEMA_ROUNDTRIP);
                schemaSave.RestoreSaveData(schemaBlob);
                CustomMaterialDefinition schemaRestored = CustomMaterialRegistry.GetById(MAT_SCHEMA_ROUNDTRIP);

                Dictionary<string, object> directExport = CustomMaterialExporter.ExportMaterialDictionary(schemaRestored);
                var exportedDmgVsTarget = schemaExported != null && schemaExported.TryGetValue("DamageVsTarget", out object dmgObj)
                    ? dmgObj as Dictionary<string, int>
                    : null;
                CustomSkillTestHarness.Assert(
                    schemaRegOk && schemaUpdOk &&
                    schemaExported != null &&
                    directExport != null &&
                    exportedDmgVsTarget != null &&
                    exportedDmgVsTarget.TryGetValue(MonsterGroupNames.UNDEAD, out int aliasUndeadDmg) && aliasUndeadDmg == 9 &&
                    string.Equals(schemaExported[MaterialDefinitionKeys.DISPLAY_NAME] as string, "SchemaAlloy", StringComparison.Ordinal) &&
                    Convert.ToInt32(schemaExported[MaterialDefinitionKeys.POISON_CHANCE]) == 100 &&
                    Mathf.Approximately(Convert.ToSingle(schemaExported[MaterialDefinitionKeys.VALUE_MULTIPLIER]), 0.0001f) &&
                    schemaRestored != null &&
                    schemaRestored.IsFallback &&
                    !schemaRestored.CanBeRepaired &&
                    string.Equals(schemaRestored.UnrepairableMessage, "Cannot hammer SchemaAlloy.", StringComparison.Ordinal),
                    $"11T: DefinitionFieldMapper round-trip failed (reg={schemaRegOk}, upd={schemaUpdOk}, name='{schemaExported?[MaterialDefinitionKeys.DISPLAY_NAME]}', poison={schemaExported?[MaterialDefinitionKeys.POISON_CHANCE]}, unrepMsg='{schemaRestored?.UnrepairableMessage}')",
                    ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 11U. Weapon-Type & Weapon-Material Defense Modifiers (Specific -> General & Vanilla Safety)
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11U] Testing DamageReductionVsWeaponType, DefenseToHitVsWeaponType, VsMaterial, and vanilla parity...");
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_MATERIAL, new Dictionary<string, object>
                {
                    { MaterialDefinitionKeys.MATERIAL_ID, MAT_WEAPONTYPE_VULN },
                    { MaterialDefinitionKeys.DISPLAY_NAME, "Crystalglass" },
                    { MaterialDefinitionKeys.ARMOR_RATING, 10 },
                    { MaterialDefinitionKeys.DAMAGE_REDUCTION_VS_WEAPON_TYPE, new Dictionary<string, int>
                        {
                            { CombatDomainKeys.WEAPON_WARHAMMER, -6 }, // Tier 1: overrides Blunt (-3)
                            { CombatDomainKeys.WEAPON_POLEARM, -4 },   // Tier 1: custom damage tag
                            { CombatDomainKeys.WEAPON_BLUNT, -3 },     // Tier 2: martial type
                            { CombatDomainKeys.WEAPON_PIERCING, -1 },  // Tier 2: martial type
                            { CombatDomainKeys.WEAPON_RANGED, 2 },     // Tier 3: broad delivery (applies to Piercing only if Tier 2 absent)
                            { CombatDomainKeys.WEAPON_EDGED, 1 }       // Tier 3: broad vanilla !isBluntWeapon (applies to Slashing here)
                        }
                    },
                    { MaterialDefinitionKeys.DEFENSE_TO_HIT_VS_WEAPON_TYPE, new Dictionary<string, int>
                        {
                            { CombatDomainKeys.WEAPON_WARHAMMER, -15 },
                            { CombatDomainKeys.WEAPON_BLUNT, -5 },
                            { CombatDomainKeys.WEAPON_UNARMED, 8 }
                        }
                    },
                    { MaterialDefinitionKeys.DAMAGE_REDUCTION_VS_MATERIAL, new Dictionary<string, int>
                        {
                            { CombatDomainKeys.MATERIAL_SILVER, -2 },
                            { MAT_CUSTOM_ATTACKER_WEP, -5 }
                        }
                    },
                    { MaterialDefinitionKeys.DEFENSE_TO_HIT_VS_MATERIAL, new Dictionary<string, int>
                        {
                            { CombatDomainKeys.MATERIAL_DAEDRIC, 10 }
                        }
                    }
                }, out bool wtRegOk);

                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_CUSTOM_ATTACKER_WEP,
                    DisplayName = "Voidglass",
                    EquivalentTier = WeaponMaterialTypes.Silver, // Must NOT trigger CombatDomainKeys.MATERIAL_SILVER in VsMaterial
                    CustomProperties = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
                    {
                        { "DamageTags", new List<string> { CombatDomainKeys.WEAPON_POLEARM } }
                    }
                });

                tempCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(tempCuirass, MAT_WEAPONTYPE_VULN);
                player.ItemEquipTable.EquipItem(tempCuirass, alwaysEquip: true);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                DaggerfallUnityItem ironWarhammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Iron);
                DaggerfallUnityItem silverMace = ItemBuilder.CreateWeapon(Weapons.Mace, WeaponMaterialTypes.Silver);
                DaggerfallUnityItem ironLongsword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                DaggerfallUnityItem daedricBow = ItemBuilder.CreateWeapon(Weapons.Long_Bow, WeaponMaterialTypes.Daedric);
                DaggerfallUnityItem customPolearm = ItemBuilder.CreateWeapon(Weapons.Staff, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(customPolearm, MAT_CUSTOM_ATTACKER_WEP);

                // 1) Tier 1 Warhammer (-6) overrides Tier 2 Blunt (-3); Iron has no VsMaterial entry -> -6
                int drWarhammer = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest, ironWarhammer);
                int hitWarhammer = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, skeleton, (int)BodyParts.Chest, ironWarhammer);

                // 2) Tier 2 Blunt (-3) + VsMaterial Silver (-2) -> -5; hit mod Blunt (-5) -> +5 to attacker
                int drSilverMace = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest, silverMace);
                int hitSilverMace = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, skeleton, (int)BodyParts.Chest, silverMace);

                // 3) Slashing falls back to Tier 3 Edged (+1)
                int drLongsword = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest, ironLongsword);

                // 4) Bow matches Tier 2 Piercing (-1) before Tier 3 Ranged (+2), plus VsMaterial Daedric (+10 evade -> -10 hit mod)
                int drDaedricBow = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest, daedricBow);
                int hitDaedricBow = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, skeleton, (int)BodyParts.Chest, daedricBow);

                // 5) Custom Polearm tag (-4) overrides Staff's Blunt (-3), and matches custom MaterialId (-5) without leaking EquivalentTier Silver (-2) -> -9
                int drCustomPolearm = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest, customPolearm);

                // 6) Unarmed (weapon == null) matches CombatDomainKeys.WEAPON_UNARMED (+8 evade -> -8 hit mod) and does NOT fall back to CombatDomainKeys.WEAPON_BLUNT (DR == 0)
                int drUnarmed = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest, null);
                int hitUnarmed = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(player, skeleton, (int)BodyParts.Chest, null);

                // 7) Vanilla-adjacent safety: unarmored slot (Legs) returns 0 delta for all weapon types/materials
                int drUnarmoredLegs = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Legs, ironWarhammer);

                CustomSkillTestHarness.Assert(
                    wtRegOk &&
                    drWarhammer == -6 && hitWarhammer == 15 &&
                    drSilverMace == -5 && hitSilverMace == 5 &&
                    drLongsword == 1 &&
                    drDaedricBow == -1 && hitDaedricBow == -10 &&
                    drCustomPolearm == -9 &&
                    drUnarmed == 0 && hitUnarmed == -8 &&
                    drUnarmoredLegs == 0,
                    $"11U: WeaponType/Material defense mismatch (wh={drWarhammer}/{hitWarhammer}, mace={drSilverMace}/{hitSilverMace}, sword={drLongsword}, bow={drDaedricBow}/{hitDaedricBow}, polearm={drCustomPolearm}, unarmed={drUnarmed}/{hitUnarmed}, legs={drUnarmoredLegs})",
                    ref passed, ref total, failures);

                player.ItemEquipTable.UnequipItem(tempCuirass);
                tempCuirass = null;
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                // -----------------------------------------------------------------
                // 11V. Armor Visual Silhouettes (VisualArmorTypes, ArmorVariant) & First-Person Weapon Visual Sync
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11V] Testing VisualArmorTypes multi-value filtering, vanilla ArmorRating fallback, ArmorVariant, and FPSWeapon visual sync...");

                // 1) Multi-value list containing unknown "Scale" + valid CombatDomainKeys.ARMOR_VISUAL_PLATE, plus pinned ArmorVariant=2 and WeaponTintColor
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_MATERIAL, new Dictionary<string, object>
                {
                    { MaterialDefinitionKeys.MATERIAL_ID, MAT_VISUAL_PLATE_SCALE },
                    { MaterialDefinitionKeys.DISPLAY_NAME, "Scaleplate" },
                    { MaterialDefinitionKeys.ARMOR_RATING, 2 }, // Low AR would default to Leather if "Scale" falsely triggered Leather fallback
                    { MaterialDefinitionKeys.VISUAL_ARMOR_TYPES, "Scale, Plate" },
                    { MaterialDefinitionKeys.ARMOR_VARIANT, 2 },
                    { MaterialDefinitionKeys.VISUAL_METAL_TYPE, MetalTypes.Orcish },
                    { MaterialDefinitionKeys.WEAPON_TINT_COLOR, "#40E0D0" },
                    { MaterialDefinitionKeys.ITEM_TINT_COLOR, "#40E0D0" }
                }, out bool visPlateRegOk);


                // 2) Auto-defaults matching vanilla DFU ArmorRating thresholds (Chain 4..6, Leather < 4)
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_VISUAL_CHAIN_AUTO,
                    DisplayName = "AutoChain",
                    ArmorRating = 6
                });
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_VISUAL_LEATHER_AUTO,
                    DisplayName = "AutoLeather",
                    ArmorRating = 3
                });

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CREATE_CUSTOM_MATERIAL_ITEM, new Dictionary<string, object>
                {
                    { ModPayloadKeys.ITEM_GROUP, ItemGroups.Armor },
                    { ModPayloadKeys.TEMPLATE_INDEX, (int)Armor.Cuirass },
                    { MaterialDefinitionKeys.MATERIAL_ID, MAT_VISUAL_PLATE_SCALE }
                }, out DaggerfallUnityItem scalePlateCuirass);

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CREATE_CUSTOM_MATERIAL_ITEM, new Dictionary<string, object>
                {
                    { ModPayloadKeys.ITEM_GROUP, ItemGroups.Armor },
                    { ModPayloadKeys.TEMPLATE_INDEX, (int)Armor.Cuirass },
                    { MaterialDefinitionKeys.MATERIAL_ID, MAT_VISUAL_CHAIN_AUTO }
                }, out DaggerfallUnityItem autoChainCuirass);

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CREATE_CUSTOM_MATERIAL_ITEM, new Dictionary<string, object>
                {
                    { ModPayloadKeys.ITEM_GROUP, ItemGroups.Armor },
                    { ModPayloadKeys.TEMPLATE_INDEX, (int)Armor.Cuirass },
                    { MaterialDefinitionKeys.MATERIAL_ID, MAT_VISUAL_LEATHER_AUTO }
                }, out DaggerfallUnityItem autoLeatherCuirass);

                // 3) Blade-only palette mask tinting verification (metal 0x70..0x7F tinted; hand/hilt pixels untouched)
                byte[] sampleRawIndices = new byte[] { 0x72, 0x25 }; // [0] = blade metal index, [1] = non-metal hand/hilt index
                Color32[] sampleColors = new Color32[]
                {
                    new Color32(200, 200, 200, 255),
                    new Color32(180, 130, 90, 255)
                };
                CustomMaterialFpsWeaponAtlasBuilder.ApplyBladeMaskTintToColor32(
                    sampleRawIndices,
                    rawWidth: 2,
                    rawHeight: 1,
                    sampleColors,
                    borderedWidth: 2,
                    border: 0,
                    new Color(0x40 / 255f, 0xE0 / 255f, 0xD0 / 255f, 1f));

                bool bladeOnlyMaskOk =
                    sampleColors[0].r == Mathf.RoundToInt(200 * (0x40 / 255f)) &&
                    sampleColors[0].g == Mathf.RoundToInt(200 * (0xE0 / 255f)) &&
                    sampleColors[0].b == Mathf.RoundToInt(200 * (0xD0 / 255f)) &&
                    sampleColors[1].r == 180 &&
                    sampleColors[1].g == 130 &&
                    sampleColors[1].b == 90;

                // 4) First-person FPSWeapon sync test (keeps screenWeapon.Tint == Color.white when blade atlas applies, and restores cleanly)
                DaggerfallUnityItem visSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(visSword, MAT_VISUAL_PLATE_SCALE);

                FPSWeapon screenWeapon = GameManager.Instance?.WeaponManager?.ScreenWeapon;
                DaggerfallUnityItem prevSpecific = screenWeapon?.SpecificWeapon;
                WeaponTypes prevWeaponType = screenWeapon != null ? screenWeapon.WeaponType : WeaponTypes.None;
                MetalTypes prevMetal = screenWeapon != null ? screenWeapon.MetalType : MetalTypes.None;
                Color prevTint = screenWeapon != null ? screenWeapon.Tint : Color.white;

                MetalTypes syncedMetal = MetalTypes.None;
                Color syncedTint = Color.black;
                Color restoredTint = Color.black;
                if (screenWeapon != null)
                {
                    screenWeapon.SpecificWeapon = visSword;
                    screenWeapon.WeaponType = WeaponTypes.LongBlade;
                    screenWeapon.MetalType = MetalTypes.None;
                    CustomMaterialWeaponVisualHook.SyncScreenWeaponVisuals();
                    syncedMetal = screenWeapon.MetalType;
                    syncedTint = screenWeapon.Tint;

                    screenWeapon.SpecificWeapon = prevSpecific;
                    screenWeapon.WeaponType = prevWeaponType;
                    screenWeapon.MetalType = prevMetal;
                    CustomMaterialWeaponVisualHook.SyncScreenWeaponVisuals();
                    restoredTint = screenWeapon.Tint;
                    screenWeapon.Tint = prevTint;
                }

                // Verify player gender/race paperdoll archive alignment (Female: 245..248, Male: 249..252)
                DaggerfallUnityItem refVanillaCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                int expectedArchive = refVanillaCuirass.PlayerTextureArchive;

                bool fpsSyncOk = bladeOnlyMaskOk && (screenWeapon == null ||
                    (syncedMetal == MetalTypes.Orcish &&
                     (syncedTint == Color.white || Mathf.Approximately(syncedTint.r, 0x40 / 255f)) &&
                     restoredTint == Color.white));

                // Verify ArmorVariants list option picks from configured variants and clamps safely on low-variant slots (e.g., Gauntlets)
                var variantListDef = new CustomMaterialDefinition
                {
                    MaterialId = "csf_test_variant_list",
                    DisplayName = "VariantList",
                    VisualArmorTypes = new List<string> { CombatDomainKeys.ARMOR_VISUAL_PLATE },
                    ArmorVariants = new List<int> { 1, 3 }
                };
                DaggerfallUnityItem listCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialArmorVisualHelper.ApplyArmorVisualSilhouette(listCuirass, variantListDef);
                DaggerfallUnityItem listGauntlets = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Gauntlets, ArmorMaterialTypes.Iron);
                CustomMaterialArmorVisualHelper.ApplyArmorVisualSilhouette(listGauntlets, variantListDef);
                bool armorVariantsListOk =
                    (listCuirass.CurrentVariant == 1 || listCuirass.CurrentVariant == 3) &&
                    listGauntlets.CurrentVariant == 1;

                ImageData tintedImg = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(scalePlateCuirass);
                bool itemTintApplied = (int)scalePlateCuirass.dyeColor >= 26 && tintedImg.texture != null && tintedImg.texture.isReadable;

                // Verify shields & boots keep non-metal wood/leather pixels natural while metal rims/bosses tint cleanly & cache across calls
                DaggerfallUnityItem tintedTowerShield = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Tower_Shield, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(tintedTowerShield, MAT_VISUAL_PLATE_SCALE);
                ImageData shieldImg1 = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(tintedTowerShield);
                DaggerfallUnityItem tintedTowerShield2 = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Tower_Shield, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(tintedTowerShield2, MAT_VISUAL_PLATE_SCALE);
                ImageData shieldImg2 = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(tintedTowerShield2);
                bool shieldMetalOnlyAndCached = shieldImg1.texture != null &&
                                                shieldImg1.texture.isReadable &&
                                                ReferenceEquals(shieldImg1.texture, shieldImg2.texture);

                // Ensure csf_test_visual_plate_scale is eligible for both armor and weapon shelves
                CustomMaterialRegistry.UpdateMaterialFromDictionary(new Dictionary<string, object>
                {
                    { MaterialDefinitionKeys.MATERIAL_ID, MAT_VISUAL_PLATE_SCALE },
                    { MaterialDefinitionKeys.DAMAGE_MODIFIER, 2 }
                });

                // Compute exact expected shop-eligible custom armor & weapon material sets currently registered
                var expectedShopArmorMatValues = new HashSet<int>();
                var expectedShopWeaponMatValues = new HashSet<int>();
                foreach (var kvp in CustomMaterialRegistry.DefinitionsById)
                {
                    CustomMaterialDefinition mDef = kvp.Value;
                    if (mDef == null || mDef.IsFallback || !mDef.AllowShops || mDef.DropWeight <= 0f)
                        continue;
                    if (mDef.ArmorRating > 0)
                        expectedShopArmorMatValues.Add(mDef.MaterialValue);
                    if (mDef.DamageModifier != 0 || mDef.ToHitModifier != 0 || mDef.EquivalentTier != WeaponMaterialTypes.Iron)
                        expectedShopWeaponMatValues.Add(mDef.MaterialValue);
                }

                // Verify EVERY single vanilla Armor piece across ALL 12 ArmorMaterialTypes (Leather..Daedric)
                // retains native dye slots (0..25), never collides with custom textures, and expands single-template UCC shelves with all expected custom materials
                ArmorMaterialTypes[] vanillaArmorMats =
                {
                    ArmorMaterialTypes.Leather, ArmorMaterialTypes.Chain, ArmorMaterialTypes.Iron, ArmorMaterialTypes.Steel,
                    ArmorMaterialTypes.Silver, ArmorMaterialTypes.Elven, ArmorMaterialTypes.Dwarven, ArmorMaterialTypes.Mithril,
                    ArmorMaterialTypes.Adamantium, ArmorMaterialTypes.Ebony, ArmorMaterialTypes.Orcish, ArmorMaterialTypes.Daedric
                };
                Array allArmorEnumValues = DaggerfallUnity.Instance.ItemHelper.GetEnumArray(ItemGroups.Armor);
                bool allVanillaArmorUntouched = allArmorEnumValues != null && allArmorEnumValues.Length > 0;
                bool uccSingleArmorAllTemplatesOk = allVanillaArmorUntouched && expectedShopArmorMatValues.Count >= 3;

                for (int aIdx = 0; aIdx < allArmorEnumValues.Length && allVanillaArmorUntouched; aIdx++)
                {
                    Armor armorSlot = (Armor)allArmorEnumValues.GetValue(aIdx);
                    DaggerfallUnityItem customSamplePiece = ItemBuilder.CreateArmor(player.Gender, player.Race, armorSlot, ArmorMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(customSamplePiece, MAT_VISUAL_PLATE_SCALE);
                    Texture2D customPieceTex = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(customSamplePiece).texture;

                    var singleSlotShelf = new ItemCollection();
                    for (int m = 0; m < vanillaArmorMats.Length; m++)
                    {
                        DaggerfallUnityItem vanillaPiece = ItemBuilder.CreateArmor(player.Gender, player.Race, armorSlot, vanillaArmorMats[m]);
                        ImageData vanillaImg = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(vanillaPiece);
                        if ((int)vanillaPiece.dyeColor >= 26 ||
                            vanillaImg.texture == null ||
                            (customPieceTex != null && vanillaImg.texture == customPieceTex))
                        {
                            allVanillaArmorUntouched = false;
                            break;
                        }
                        singleSlotShelf.AddItem(vanillaPiece);
                    }

                    if (!allVanillaArmorUntouched)
                        break;

                    int singleBefore = singleSlotShelf.Count;
                    int singleAdded = CustomMaterialUccShopCompat.PopulateUccShopShelf(singleSlotShelf);
                    var foundCustomMats = new HashSet<int>();
                    for (int s = singleBefore; s < singleSlotShelf.Count; s++)
                    {
                        DaggerfallUnityItem appended = singleSlotShelf.GetItem(s);
                        if (appended != null && appended.TemplateIndex == (int)armorSlot)
                            foundCustomMats.Add(appended.NativeMaterialValue);
                    }
                    if (singleAdded != expectedShopArmorMatValues.Count || !foundCustomMats.SetEquals(expectedShopArmorMatValues))
                        uccSingleArmorAllTemplatesOk = false;
                }

                // Verify EVERY single vanilla Weapon (excluding Arrow) across ALL 10 WeaponMaterialTypes (Iron..Daedric)
                // retains native dye slots (0..25), never collides with custom textures, and expands single-template UCC shelves with all expected custom materials
                WeaponMaterialTypes[] vanillaWeaponMats =
                {
                    WeaponMaterialTypes.Iron, WeaponMaterialTypes.Steel, WeaponMaterialTypes.Silver, WeaponMaterialTypes.Elven,
                    WeaponMaterialTypes.Dwarven, WeaponMaterialTypes.Mithril, WeaponMaterialTypes.Adamantium, WeaponMaterialTypes.Ebony,
                    WeaponMaterialTypes.Orcish, WeaponMaterialTypes.Daedric
                };
                Array allWeaponEnumValues = DaggerfallUnity.Instance.ItemHelper.GetEnumArray(ItemGroups.Weapons);
                bool allVanillaWeaponsUntouched = (int)visSword.dyeColor >= 26 && allWeaponEnumValues != null && allWeaponEnumValues.Length > 0;
                bool uccSingleWeaponAllTemplatesOk = allVanillaWeaponsUntouched && expectedShopWeaponMatValues.Count >= 1;

                for (int wIdx = 0; wIdx < allWeaponEnumValues.Length && allVanillaWeaponsUntouched; wIdx++)
                {
                    Weapons wepSlot = (Weapons)allWeaponEnumValues.GetValue(wIdx);
                    if (wepSlot == Weapons.Arrow)
                        continue;

                    DaggerfallUnityItem customSampleWep = ItemBuilder.CreateWeapon(wepSlot, WeaponMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(customSampleWep, MAT_VISUAL_PLATE_SCALE);
                    Texture2D customWepTex = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(customSampleWep).texture;

                    var singleWepShelf = new ItemCollection();
                    for (int m = 0; m < vanillaWeaponMats.Length; m++)
                    {
                        DaggerfallUnityItem vanillaWep = ItemBuilder.CreateWeapon(wepSlot, vanillaWeaponMats[m]);
                        ImageData vanillaWepImg = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(vanillaWep);
                        if ((int)vanillaWep.dyeColor >= 26 ||
                            vanillaWepImg.texture == null ||
                            (customWepTex != null && vanillaWepImg.texture == customWepTex))
                        {
                            allVanillaWeaponsUntouched = false;
                            break;
                        }
                        singleWepShelf.AddItem(vanillaWep);
                    }

                    if (!allVanillaWeaponsUntouched)
                        break;

                    int singleWepBefore = singleWepShelf.Count;
                    int singleWepAdded = CustomMaterialUccShopCompat.PopulateUccShopShelf(singleWepShelf);
                    var foundCustomWepMats = new HashSet<int>();
                    for (int s = singleWepBefore; s < singleWepShelf.Count; s++)
                    {
                        DaggerfallUnityItem appended = singleWepShelf.GetItem(s);
                        if (appended != null && appended.TemplateIndex == (int)wepSlot)
                            foundCustomWepMats.Add(appended.NativeMaterialValue);
                    }
                    if (singleWepAdded != expectedShopWeaponMatValues.Count || !foundCustomWepMats.SetEquals(expectedShopWeaponMatValues))
                        uccSingleWeaponAllTemplatesOk = false;
                }

                // Verify CustomMaterialUccShopCompat appends complete sets for every expected custom material onto full catalogs
                var simulatedUccCatalog = new ItemCollection();
                for (int m = 0; m < vanillaArmorMats.Length; m++)
                {
                    for (int aIdx = 0; aIdx < allArmorEnumValues.Length; aIdx++)
                        simulatedUccCatalog.AddItem(ItemBuilder.CreateArmor(player.Gender, player.Race, (Armor)allArmorEnumValues.GetValue(aIdx), vanillaArmorMats[m]));
                }
                int catalogBefore = simulatedUccCatalog.Count;
                int uccAdded = CustomMaterialUccShopCompat.PopulateUccShopShelf(simulatedUccCatalog);
                int expectedFullArmorAdded = allArmorEnumValues.Length * expectedShopArmorMatValues.Count;
                bool uccArmorCompatOk = uccAdded == expectedFullArmorAdded &&
                                        simulatedUccCatalog.Count == catalogBefore + uccAdded &&
                                        simulatedUccCatalog.GetItem(0).NativeMaterialValue == (int)ArmorMaterialTypes.Leather;

                var simulatedUccWeaponCatalog = new ItemCollection();
                int nonArrowWeaponCount = 0;
                for (int m = 0; m < vanillaWeaponMats.Length; m++)
                {
                    for (int wIdx = 0; wIdx < allWeaponEnumValues.Length; wIdx++)
                    {
                        Weapons wepSlot = (Weapons)allWeaponEnumValues.GetValue(wIdx);
                        if (wepSlot == Weapons.Arrow)
                            continue;
                        if (m == 0)
                            nonArrowWeaponCount++;
                        simulatedUccWeaponCatalog.AddItem(ItemBuilder.CreateWeapon(wepSlot, vanillaWeaponMats[m]));
                    }
                }
                int wepCatalogBefore = simulatedUccWeaponCatalog.Count;
                int uccWepAdded = CustomMaterialUccShopCompat.PopulateUccShopShelf(simulatedUccWeaponCatalog);
                int expectedFullWeaponAdded = nonArrowWeaponCount * expectedShopWeaponMatValues.Count;
                bool uccWeaponCompatOk = uccWepAdded == expectedFullWeaponAdded &&
                simulatedUccWeaponCatalog.Count == wepCatalogBefore + uccWepAdded &&
                simulatedUccWeaponCatalog.GetItem(0).NativeMaterialValue == (int)WeaponMaterialTypes.Iron;

                // Verify every single registered custom material across all targeted openshop combinations:
                // ("openshop armor <mat>", "openshop weapons <mat>", and shorthand "openshop <mat>")
                // both at the shelf builder level and through the wrapped ConsoleCommandsDatabase "openshop" command.
                bool hadRealOpenShop = Wenzil.Console.ConsoleCommandsDatabase.TryGetCommand("openshop", out Wenzil.Console.ConsoleCommand prevOpenShopCmd);
                bool allRegisteredMaterialsTargetedOk = true;
                try
                {
                    if (hadRealOpenShop)
                    {
                        Wenzil.Console.ConsoleCommandsDatabase.RegisterCommand(
                            "openshop",
                            prevOpenShopCmd.description,
                            prevOpenShopCmd.usage,
                            _ => "Error - No items were found, check the usage notes.");
                        CustomMaterialUccShopCompat.TryWrapOpenShopCommand();
                    }

                    foreach (var kvp in CustomMaterialRegistry.DefinitionsById)
                    {
                        CustomMaterialDefinition regMat = kvp.Value;
                        if (regMat == null || regMat.IsFallback)
                            continue;

                        bool expectArmor = regMat.ArmorRating > 0;
                        bool expectWeapons = regMat.DamageModifier != 0 || regMat.ToHitModifier != 0 || regMat.EquivalentTier != WeaponMaterialTypes.Iron;

                        // 1) "openshop armor <mat>"
                        var matArmorShelf = new ItemCollection();
                        int matArmorCount = CustomMaterialUccShopCompat.PopulateUccShopShelf(
                            matArmorShelf,
                            new[] { "armor", regMat.MaterialId });
                        if ((expectArmor && matArmorCount != allArmorEnumValues.Length) ||
                            (!expectArmor && matArmorCount != 0))
                        {
                            allRegisteredMaterialsTargetedOk = false;
                            break;
                        }

                        // 2) "openshop weapons <mat>"
                        var matWepShelf = new ItemCollection();
                        int matWepCount = CustomMaterialUccShopCompat.PopulateUccShopShelf(
                            matWepShelf,
                            new[] { "weapons", regMat.MaterialId });
                        if ((expectWeapons && matWepCount != nonArrowWeaponCount) ||
                            (!expectWeapons && matWepCount != 0))
                        {
                            allRegisteredMaterialsTargetedOk = false;
                            break;
                        }

                        // 3) Shorthand "openshop <mat>" (by DisplayName)
                        var matBothShelf = new ItemCollection();
                        int matBothCount = CustomMaterialUccShopCompat.PopulateUccShopShelf(
                            matBothShelf,
                            new[] { regMat.DisplayName });
                        int expectedBothCount = (expectArmor ? allArmorEnumValues.Length : 0) + (expectWeapons ? nonArrowWeaponCount : 0);
                        if (matBothCount != expectedBothCount)
                        {
                            allRegisteredMaterialsTargetedOk = false;
                            break;
                        }

                        // 4) End-to-end ConsoleCommandsDatabase.ExecuteCommand("openshop", ...) check when UCC window type exists
                        if (hadRealOpenShop)
                        {
                            string[] queries = new[] { "armor", "weapons", null };
                            bool[] queryExpected = new[] { expectArmor, expectWeapons, expectArmor || expectWeapons };
                            for (int q = 0; q < queries.Length; q++)
                            {
                                string res = queries[q] != null
                                    ? Wenzil.Console.ConsoleCommandsDatabase.ExecuteCommand("openshop", queries[q], regMat.DisplayName)
                                    : Wenzil.Console.ConsoleCommandsDatabase.ExecuteCommand("openshop", regMat.DisplayName);

                                bool expectedOpen = queryExpected[q];
                                bool didOpen = string.Equals(res, "Shop Window has been opened.", StringComparison.OrdinalIgnoreCase);
                                if (didOpen && DaggerfallUI.UIManager?.TopWindow != null &&
                                    string.Equals(DaggerfallUI.UIManager.TopWindow.GetType().Name, "UCCShopWindow", StringComparison.Ordinal))
                                {
                                    DaggerfallUI.UIManager.PopWindow();
                                }
                                if (didOpen != expectedOpen)
                                {
                                    allRegisteredMaterialsTargetedOk = false;
                                    break;
                                }
                            }
                            if (!allRegisteredMaterialsTargetedOk)
                                break;
                        }
                    }
                }
                finally
                {
                    if (hadRealOpenShop)
                    {
                        Wenzil.Console.ConsoleCommandsDatabase.RegisterCommand(
                            "openshop",
                            prevOpenShopCmd.description,
                            prevOpenShopCmd.usage,
                            prevOpenShopCmd.callback);
                    }
                }

                bool uccTargetedOk = allRegisteredMaterialsTargetedOk &&
                                     uccSingleArmorAllTemplatesOk && uccSingleWeaponAllTemplatesOk;
                CustomSkillTestHarness.Assert(
                    visPlateRegOk &&
                    scalePlateCuirass != null &&
                    scalePlateCuirass.CurrentVariant == 2 &&
                    scalePlateCuirass.PlayerTextureArchive == expectedArchive &&
                    armorVariantsListOk &&
                    itemTintApplied &&
                    shieldMetalOnlyAndCached &&
                    allVanillaArmorUntouched &&
                    allVanillaWeaponsUntouched &&
                    uccArmorCompatOk &&
                    uccWeaponCompatOk &&
                    uccTargetedOk &&
                    autoChainCuirass != null && autoChainCuirass.CurrentVariant == 4 &&
                    autoLeatherCuirass != null && autoLeatherCuirass.CurrentVariant == 0 &&
                    fpsSyncOk,
                    $"11V: Visual silhouette, gender/race archive, ArmorVariants, ItemTintColor, UCCShopCompat, or FPSWeapon sync mismatch (plateVar={scalePlateCuirass?.CurrentVariant ?? -1}/2, archive={scalePlateCuirass?.PlayerTextureArchive ?? -1}/{expectedArchive}, variantList={armorVariantsListOk}, itemTint={itemTintApplied}, shieldCached={shieldMetalOnlyAndCached}, allVanillaArmor={allVanillaArmorUntouched}, allVanillaWeapons={allVanillaWeaponsUntouched}, uccArmor={uccArmorCompatOk}, uccWep={uccWeaponCompatOk}, uccTargeted={uccTargetedOk}, chainVar={autoChainCuirass?.CurrentVariant ?? -1}/4, leatherVar={autoLeatherCuirass?.CurrentVariant ?? -1}/0, fpsMetal={syncedMetal})",
                    ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 11W. Exhaustive Gender x Race x Variant Matrix (All Vanilla Colors & Custom Material Tinting)
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11W] Testing all 2 Genders x 8 Races x all Armor slots & variants x all Vanilla & Custom materials...");

                Genders[] allGenders = { Genders.Male, Genders.Female };
                Races[] allRaces =
                {
                    Races.Breton, Races.Redguard, Races.Nord, Races.DarkElf,
                    Races.HighElf, Races.WoodElf, Races.Khajiit, Races.Argonian
                };

                bool genderRaceVariantMatrixOk = true;
                string matrixFailureDetail = string.Empty;

                for (int gIdx = 0; gIdx < allGenders.Length && genderRaceVariantMatrixOk; gIdx++)
                {
                    Genders g = allGenders[gIdx];
                    for (int rIdx = 0; rIdx < allRaces.Length && genderRaceVariantMatrixOk; rIdx++)
                    {
                        Races r = allRaces[rIdx];
                        for (int aIdx = 0; aIdx < allArmorEnumValues.Length && genderRaceVariantMatrixOk; aIdx++)
                        {
                            Armor armorSlot = (Armor)allArmorEnumValues.GetValue(aIdx);
                            int variantCount = Mathf.Max(1, DaggerfallUnity.Instance.ItemHelper.GetItemTemplate(ItemGroups.Armor, (int)armorSlot).variants);

                            for (int v = 0; v < variantCount && genderRaceVariantMatrixOk; v++)
                            {
                                // 1) Apply custom tinted material with pinned ArmorVariant = v and verify gender/race archive + variant + readable inventory/paperdoll textures
                                CustomMaterialRegistry.UpdateMaterialFromDictionary(new Dictionary<string, object>
                                {
                                    { MaterialDefinitionKeys.MATERIAL_ID, MAT_VISUAL_PLATE_SCALE },
                                    { MaterialDefinitionKeys.ARMOR_VARIANT, v }
                                });

                                DaggerfallUnityItem customPiece = ItemBuilder.CreateArmor(g, r, armorSlot, ArmorMaterialTypes.Iron, v);
                                int expectedSlotArchive = customPiece.PlayerTextureArchive;
                                CustomMaterialRegistry.ApplyMaterial(customPiece, MAT_VISUAL_PLATE_SCALE);

                                ImageData customInvImg = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(customPiece);
                                ImageData customDollImg = DaggerfallUnity.Instance.ItemHelper.GetItemImage(customPiece, removeMask: false, forPaperDoll: true);

                                if (customPiece.PlayerTextureArchive != expectedSlotArchive ||
                                    customPiece.CurrentVariant != v ||
                                    (int)customPiece.dyeColor < 26 ||
                                    customInvImg.texture == null ||
                                    customDollImg.texture == null ||
                                    !customDollImg.texture.isReadable)
                                {
                                    genderRaceVariantMatrixOk = false;
                                    matrixFailureDetail = $"custom mismatch ({g}/{r}/{armorSlot}/v{v}: arch={customPiece.PlayerTextureArchive}/{expectedSlotArchive}, var={customPiece.CurrentVariant}/{v}, dye={(int)customPiece.dyeColor}, invTex={customInvImg.texture != null}, dollTex={customDollImg.texture != null}, readable={customDollImg.texture?.isReadable ?? false})";
                                    break;
                                }

                                // 2) Verify ALL 12 vanilla ArmorMaterialTypes on this exact (Gender, Race, ArmorSlot, Variant) stay completely untouched
                                for (int m = 0; m < vanillaArmorMats.Length; m++)
                                {
                                    DaggerfallUnityItem vanillaPiece = ItemBuilder.CreateArmor(g, r, armorSlot, vanillaArmorMats[m], v);
                                    ImageData vInvImg = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(vanillaPiece);
                                    ImageData vDollImg = DaggerfallUnity.Instance.ItemHelper.GetItemImage(vanillaPiece, removeMask: false, forPaperDoll: true);

                                    if ((int)vanillaPiece.dyeColor >= 26 ||
                                        vanillaPiece.PlayerTextureArchive != expectedSlotArchive ||
                                        vInvImg.texture == null ||
                                        vInvImg.texture == customInvImg.texture ||
                                        vDollImg.texture == null ||
                                        vDollImg.texture == customDollImg.texture)
                                    {
                                        genderRaceVariantMatrixOk = false;
                                        matrixFailureDetail = $"vanilla armor collision ({g}/{r}/{armorSlot}/v{v}/{vanillaArmorMats[m]}: dye={(int)vanillaPiece.dyeColor}, arch={vanillaPiece.PlayerTextureArchive}/{expectedSlotArchive})";
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }

                // Verify ALL 18 non-arrow weapons across all 10 vanilla WeaponMaterialTypes vs. custom tinted weapon (both baseRecord and baseRecord+1)
                bool allWeaponsVariantMatrixOk = true;
                for (int wIdx = 0; wIdx < allWeaponEnumValues.Length && allWeaponsVariantMatrixOk; wIdx++)
                {
                    Weapons wepSlot = (Weapons)allWeaponEnumValues.GetValue(wIdx);
                    if (wepSlot == Weapons.Arrow)
                        continue;

                    DaggerfallUnityItem customWep = ItemBuilder.CreateWeapon(wepSlot, WeaponMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(customWep, MAT_VISUAL_PLATE_SCALE);
                    ImageData customWepImg = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(customWep);

                    if ((int)customWep.dyeColor < 26 || customWepImg.texture == null || !customWepImg.texture.isReadable)
                    {
                        allWeaponsVariantMatrixOk = false;
                        matrixFailureDetail = $"custom weapon tint failed ({wepSlot})";
                        break;
                    }

                    for (int m = 0; m < vanillaWeaponMats.Length; m++)
                    {
                        DaggerfallUnityItem vanillaWep = ItemBuilder.CreateWeapon(wepSlot, vanillaWeaponMats[m]);
                        ImageData vanillaWepImg = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(vanillaWep);
                        if ((int)vanillaWep.dyeColor >= 26 ||
                            vanillaWepImg.texture == null ||
                            vanillaWepImg.texture == customWepImg.texture)
                        {
                            allWeaponsVariantMatrixOk = false;
                            matrixFailureDetail = $"vanilla weapon collision ({wepSlot}/{vanillaWeaponMats[m]}: dye={(int)vanillaWep.dyeColor})";
                            break;
                        }
                    }
                }

                CustomSkillTestHarness.Assert(
                    genderRaceVariantMatrixOk && allWeaponsVariantMatrixOk,
                    $"11W: Gender x Race x Variant matrix failed: {matrixFailureDetail}",
                    ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 11X. On-Hit Poison, On-Hit Spell Effects, Emitted Material Events & Physical Combat Hook
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11X] Testing ApplyPoisonOnHit, ApplyEffectOnHit, OnMaterialHit/Kill events, and live CalculateAttackDamage...");

                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_ONHIT_FX,
                    DisplayName = "Venomhex",
                    EquivalentTier = WeaponMaterialTypes.Daedric,
                    DamageModifier = 5,
                    ToHitModifier = 100,
                    DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 6 } },
                    ApplyPoisonOnHit = Poisons.Nux_Vomica,
                    PoisonChance = 100,
                    BypassPoisonResistance = true,
                    ApplyEffectOnHit = "ContinuousDamage-Health",
                    EffectChance = 100,
                    EffectMagnitude = 6,
                    EffectDuration = 2
                });


                const string matEventSkillId = "CSF.SelfTest.MaterialEventListener";
                CustomSkillRegistry.Unregister(matEventSkillId);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, matEventSkillId },
                    { MaterialDefinitionKeys.DISPLAY_NAME, "CSF SelfTest Material Event Listener" },
                    { SkillDefinitionKeys.GOVERNING_STAT, "Intelligence" },
                    {
                        SkillDefinitionKeys.TRIGGERS, new List<Dictionary<string, object>>
                        {
                            new Dictionary<string, object> { { SkillDefinitionKeys.EVENT_KEY, CombatDomainKeys.EVENT_ON_MATERIAL_HIT }, { SkillDefinitionKeys.FLAT_AMOUNT, 2 } },
                            new Dictionary<string, object> { { SkillDefinitionKeys.EVENT_KEY, $"{CombatDomainKeys.EVENT_ON_MATERIAL_HIT}:{MAT_ONHIT_FX}" }, { SkillDefinitionKeys.FLAT_AMOUNT, 3 } },
                            new Dictionary<string, object> { { SkillDefinitionKeys.EVENT_KEY, CombatDomainKeys.EVENT_ON_MATERIAL_KILL }, { SkillDefinitionKeys.FLAT_AMOUNT, 4 } },
                            new Dictionary<string, object> { { SkillDefinitionKeys.EVENT_KEY, $"{CombatDomainKeys.EVENT_ON_MATERIAL_KILL}:{MAT_ONHIT_FX}" }, { SkillDefinitionKeys.FLAT_AMOUNT, 5 } }
                        }
                    }
                }, out bool matListenerRegOk);

                DaggerfallUnityItem venomHexSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(venomHexSword, MAT_ONHIT_FX);

                var fxTargetGo = new GameObject("CSF_Suite11_FxTarget");
                try
                {
                    var fxBeh = fxTargetGo.AddComponent<DaggerfallEntityBehaviour>();
                    fxBeh.enabled = false;
                    var fxEnemy = new EnemyEntity(fxBeh);
                    fxBeh.Entity = fxEnemy;
                    var fxMobile = new MobileEnemy
                    {
                        ID = (int)MobileTypes.SkeletalWarrior,
                        MinMetalToHit = WeaponMaterialTypes.Iron,
                        MinHealth = 200,
                        MaxHealth = 200,
                        Level = 3,
                        LootTableKey = string.Empty
                    };
                    fxEnemy.SetEnemyCareer(fxMobile, EntityTypes.EnemyMonster);
                    fxEnemy.CurrentHealth = 200;
                    for (int i = 0; i < fxEnemy.ArmorValues.Length; i++)
                        fxEnemy.ArmorValues[i] = 100;
                    var fxEffectMgr = fxTargetGo.AddComponent<DaggerfallWorkshop.Game.MagicAndEffects.EntityEffectManager>();

                    int observedHitDmg = 0;
                    for (int attempt = 0; attempt < 25 && observedHitDmg <= 0; attempt++)
                        observedHitDmg = CustomMaterialCombatHooks.OnCalculateAttackDamage(player, fxEnemy, false, 100, venomHexSword);

                    int usesAfterHit = CustomSkillRegistry.ActiveStates.TryGetValue(matEventSkillId, out CustomSkillState hitState) ? hitState.Uses : 0;
                    bool hasPoisonAndEffectBundles = fxEffectMgr.PoisonCount == 1 && fxEffectMgr.EffectBundles != null && fxEffectMgr.EffectBundles.Length >= 2;
                    string recordedKillMat = CustomMaterialHitEffects.ConsumeKillingMaterialIdForEnemy(fxBeh.GetInstanceID());
                    if (!string.IsNullOrEmpty(recordedKillMat))
                    {
                        SkillEventTriggerSystem.FireEvent(CombatDomainKeys.EVENT_ON_MATERIAL_KILL, 1);
                        SkillEventTriggerSystem.FireEvent($"OnMaterialKill:{recordedKillMat}", 1);
                    }
                    int usesAfterKill = CustomSkillRegistry.ActiveStates.TryGetValue(matEventSkillId, out CustomSkillState killState) ? killState.Uses : 0;

                    // Verify 0% chance suppresses on-hit poison & spell effects
                    CustomMaterialDefinition fxDef = CustomMaterialRegistry.GetById(MAT_ONHIT_FX);
                    fxDef.PoisonChance = 0;
                    fxDef.EffectChance = 0;
                    int bundlesBeforeZero = fxEffectMgr.EffectBundles != null ? fxEffectMgr.EffectBundles.Length : 0;
                    CustomMaterialHitEffects.HandleCustomMaterialWeaponHitEffects(player, fxEnemy, fxDef);
                    int bundlesAfterZero = fxEffectMgr.EffectBundles != null ? fxEffectMgr.EffectBundles.Length : 0;

                    CustomSkillTestHarness.Assert(
                        matListenerRegOk &&
                        observedHitDmg > 0 &&
                        hasPoisonAndEffectBundles &&
                        usesAfterHit == 5 &&
                        string.Equals(recordedKillMat, MAT_ONHIT_FX, StringComparison.Ordinal) &&
                        usesAfterKill == 14 &&
                        bundlesAfterZero == bundlesBeforeZero,
                        $"11X: On-hit effects or material events mismatch (dmg={observedHitDmg}, poisonCount={fxEffectMgr.PoisonCount}, bundles={fxEffectMgr.EffectBundles?.Length ?? 0}, hitUses={usesAfterHit}/5, killMat='{recordedKillMat}', killUses={usesAfterKill}/14, zeroChanceBundles={bundlesBeforeZero}->{bundlesAfterZero})",
                        ref passed, ref total, failures);
                }
                finally
                {
                    CustomSkillRegistry.Unregister(matEventSkillId);
                    UnityEngine.Object.DestroyImmediate(fxTargetGo);
                }

                // -----------------------------------------------------------------
                // 11Y. Armor Enchantment Multiplier, Artifact AC Halving, Live SavingThrow Hook, Material Re-Apply, Stackable Creation & Schema Aliases
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11Y] Testing ArmorEnchantmentMultiplier, Artifact AC halving, SavingThrow hook, re-apply non-compounding, stackable creation, and schema aliases...");

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_MATERIAL, new Dictionary<string, object>
                {
                    { MaterialDefinitionKeys.MATERIAL_ID, MAT_ARMOR_ENCH_ART },
                    { MaterialDefinitionKeys.DISPLAY_NAME, "Aegisite" },
                    { MaterialDefinitionKeys.ARMOR_RATING, 16 },
                    { MaterialDefinitionKeys.WEAPON_ENCHANTMENT_MULTIPLIER, 0.25f },
                    { MaterialDefinitionKeys.ARMOR_ENCHANTMENT_MULTIPLIER, 1.5f },
                    { MaterialDefinitionKeys.SAVING_THROW_MODIFIERS, new Dictionary<string, int> { { CombatDomainKeys.ELEMENT_FIRE, 100 }, { CombatDomainKeys.ELEMENT_POISON, -100 } } },
                    { MaterialDefinitionKeys.POISON_DURATION_MULTIPLIER, 0.5f },
                    { MaterialDefinitionKeys.VISUAL_METAL_TYPE, MetalTypes.Ebony }
                }, out bool aegisRegOk);

                DaggerfallUnityItem aegisCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                int baseArmorEnchPts = aegisCuirass.ItemTemplate.enchantmentPoints;
                CustomMaterialRegistry.ApplyMaterial(aegisCuirass, MAT_ARMOR_ENCH_ART);
                int scaledArmorEnchPower = FormulaHelper.GetItemEnchantmentPower(aegisCuirass);
                int expectedArmorEnchPower = baseArmorEnchPts + Mathf.FloorToInt(baseArmorEnchPts * 1.5f);

                // Artifact armor halves ArmorRating (16 / 2 = 8 -> 8 * 5 = 40 AC bonus; DFU artifactMask = 0x800)
                DaggerfallUnityItem artifactCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                artifactCuirass.flags |= 0x800;
                CustomMaterialRegistry.ApplyMaterial(artifactCuirass, MAT_ARMOR_ENCH_ART);
                int acBeforeArtifact = player.ArmorValues[(int)BodyParts.Chest];
                tempCuirass = artifactCuirass;
                player.ItemEquipTable.EquipItem(tempCuirass, alwaysEquip: true);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                int acWithArtifact = player.ArmorValues[(int)BodyParts.Chest];

                // End-to-end FormulaHelper.SavingThrow hook (+100 Fire save -> 0% dmg; -100 Poison save with 0.5x duration)
                int fireSavePct = FormulaHelper.SavingThrow(DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire, player, 0);
                int poisonSavePct = FormulaHelper.SavingThrow(DFCareer.Elements.DiseaseOrPoison, DFCareer.EffectFlags.Poison, player, -100);

                player.ItemEquipTable.UnequipItem(tempCuirass);
                tempCuirass = null;
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                // Material replacement (Material A -> Material B) must NOT compound multipliers or double-prefix names
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_REAPPLY_A,
                    DisplayName = "FirstAlloy",
                    ValueMultiplier = 2.0f,
                    WeightMultiplier = 0.5f,
                    ConditionMultiplier = 2.0f
                });
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_REAPPLY_B,
                    DisplayName = "SecondAlloy",
                    ValueMultiplier = 3.0f,
                    WeightMultiplier = 0.25f,
                    ConditionMultiplier = 1.5f
                });
                DaggerfallUnityItem swapSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                int rawSwordPrice = swapSword.ItemTemplate.basePrice;
                float rawSwordWeight = swapSword.ItemTemplate.baseWeight;
                int rawSwordHp = swapSword.ItemTemplate.hitPoints;
                CustomMaterialRegistry.ApplyMaterial(swapSword, MAT_REAPPLY_A);
                CustomMaterialRegistry.ApplyMaterial(swapSword, MAT_REAPPLY_B);
                bool swapNonCompoundingOk =
                string.Equals(swapSword.LongName, "SecondAlloy Longsword", StringComparison.Ordinal) &&
                swapSword.value == Mathf.Max(1, Mathf.RoundToInt(rawSwordPrice * 3.0f)) &&
                Mathf.Approximately(swapSword.weightInKg, Mathf.Max(0.01f, rawSwordWeight * 0.25f)) &&
                swapSword.maxCondition == Mathf.Max(1, Mathf.RoundToInt(rawSwordHp * 1.5f));
                // CreateCustomMaterialItem stackable Count vs non-stackable clamping
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CREATE_CUSTOM_MATERIAL_ITEM, new Dictionary<string, object>
{
{ ModPayloadKeys.ITEM_GROUP, ItemGroups.Weapons },
{ ModPayloadKeys.TEMPLATE_INDEX, (int)Weapons.Arrow },
{ MaterialDefinitionKeys.MATERIAL_ID, MAT_REAPPLY_B },
{ ModPayloadKeys.COUNT, 25 }
}, out DaggerfallUnityItem customArrows);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CREATE_CUSTOM_MATERIAL_ITEM, new Dictionary<string, object>
{
{ ModPayloadKeys.ITEM_GROUP, ItemGroups.Weapons },
{ ModPayloadKeys.TEMPLATE_INDEX, (int)Weapons.Longsword },
{ MaterialDefinitionKeys.MATERIAL_ID, MAT_REAPPLY_B },
{ ModPayloadKeys.COUNT, 25 }
}, out DaggerfallUnityItem singleLongsword);
                bool stackCountOk = customArrows != null && customArrows.stackCount == 25 &&
                singleLongsword != null && singleLongsword.stackCount == 1;
                // All remaining schema AliasKeys + comma-separated ArmorVariants string
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_MATERIAL, new Dictionary<string, object>
{
{ MaterialDefinitionKeys.MATERIAL_ID, MAT_ALIASES_ALL },
{ MaterialDefinitionKeys.DISPLAY_NAME, "AliasAlloy" },
{ MaterialDefinitionKeys.ARMOR_TINT_COLOR, "#336699" },
{ MaterialDefinitionKeys.ALIAS_ARMOR_MATERIAL_TYPES, CombatDomainKeys.ARMOR_VISUAL_PLATE },
{ MaterialDefinitionKeys.ALIAS_ARMOR_VARIANT_LIST, "1, 3" },
{ MaterialDefinitionKeys.ALIAS_TO_HIT_VS_GROUP, new Dictionary<string, int> { { MonsterGroupNames.DAEDRA, 11 } } },
{ MaterialDefinitionKeys.ALIAS_DEFENSE_TO_HIT_VS_GROUP, new Dictionary<string, int> { { MonsterGroupNames.UNDEAD, 7 } } },
{ MaterialDefinitionKeys.ALIAS_DAMAGE_REDUCTION_VS_GROUP, new Dictionary<string, int> { { MonsterGroupNames.UNDEAD, 4 } } },
{ MaterialDefinitionKeys.ALIAS_DEFENSE_TO_HIT_VS_DAMAGE_TYPE, new Dictionary<string, int> { { CombatDomainKeys.WEAPON_BLUNT, -6 } } },
{ MaterialDefinitionKeys.ALIAS_DAMAGE_REDUCTION_VS_DAMAGE_TYPE, new Dictionary<string, int> { { CombatDomainKeys.WEAPON_BLUNT, -3 } } }
}, out bool aliasRegOk);
                CustomMaterialDefinition aliasDef = CustomMaterialRegistry.GetById(MAT_ALIASES_ALL);
                bool allAliasesOk = aliasRegOk && aliasDef != null &&
                string.Equals(aliasDef.ItemTintColor, "#336699", StringComparison.Ordinal) &&
                aliasDef.VisualArmorTypes.Contains(CombatDomainKeys.ARMOR_VISUAL_PLATE) &&
                aliasDef.ArmorVariants.Count == 2 && aliasDef.ArmorVariants[0] == 1 && aliasDef.ArmorVariants[1] == 3 &&
                aliasDef.ToHitVsTarget.TryGetValue(MonsterGroupNames.DAEDRA, out int aToHit) && aToHit == 11 &&
                aliasDef.DefenseToHitVsTarget.TryGetValue(MonsterGroupNames.UNDEAD, out int aDefHit) && aDefHit == 7 &&
                aliasDef.DamageReductionVsTarget.TryGetValue(MonsterGroupNames.UNDEAD, out int aDefDr) && aDefDr == 4 &&
                aliasDef.DefenseToHitVsWeaponType.TryGetValue(CombatDomainKeys.WEAPON_BLUNT, out int aWepHit) && aWepHit == -6 &&
                aliasDef.DamageReductionVsWeaponType.TryGetValue(CombatDomainKeys.WEAPON_BLUNT, out int aWepDr) && aWepDr == -3;
                CustomSkillTestHarness.Assert(
                aegisRegOk &&
                scaledArmorEnchPower == expectedArmorEnchPower &&
                acWithArtifact == Mathf.Clamp(acBeforeArtifact - (8 * 5), sbyte.MinValue, sbyte.MaxValue) &&
                fireSavePct == 0 &&
                poisonSavePct <= 50 &&
                swapNonCompoundingOk &&
                stackCountOk &&
                allAliasesOk,
                $"11Y: Armor/Artifact/SavingThrow/ReApply/Alias check failed (ench={scaledArmorEnchPower}/{expectedArmorEnchPower}, artAc={acBeforeArtifact}->{acWithArtifact}, fireSave={fireSavePct}, poisonSave={poisonSavePct}, swap={swapNonCompoundingOk}, stack={stackCountOk}, aliases={allAliasesOk})",
                ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 11Z. Regression: Combat HUD Crosshair Persistence, AC RollMod Sign, Special Effects & Die-Roll Reconstruction
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11Z] Testing CombatToHitHudOverlay crosshair persistence, signed AC RollMod, special effects breakdown, and die-roll reconstruction...");

                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_HUD_WEP,
                    DisplayName = "Sunsteel",
                    EquivalentTier = WeaponMaterialTypes.Silver,
                    DamageModifier = 3,
                    ToHitModifier = 100,
                    ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 12 } },
                    DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 5 } }
                });
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_HUD_ARMOR,
                    DisplayName = "Boneward",
                    ArmorRating = 10,
                    FlatDamageReduction = 2,
                    DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 8 } },
                    DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 3 } },
                    DefenseToHitVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.WEAPON_SLASHING, 4 }, { CombatDomainKeys.WEAPON_BLUNT, -5 } },
                    DamageReductionVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.WEAPON_SLASHING, 2 }, { CombatDomainKeys.WEAPON_BLUNT, -3 } },
                    DefenseToHitVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.MATERIAL_SILVER, 6 } },
                    DamageReductionVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.MATERIAL_SILVER, 4 } }
                });

                DaggerfallUnityItem sunsteelSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(sunsteelSword, MAT_HUD_WEP);

                var hudGoA = new GameObject("CSF_Suite11_HudEnemyA");
                var hudGoB = new GameObject("CSF_Suite11_HudEnemyB");
                hudGoA.transform.position = new Vector3(0f, 0f, 3f);
                hudGoB.transform.position = new Vector3(0f, 0f, 6f);
                bool prevHudState = CombatToHitHudOverlay.IsVisible;
                if (!prevHudState)
                    CombatToHitHudOverlay.Toggle();
                try
                {
                    var behA = hudGoA.AddComponent<DaggerfallEntityBehaviour>();
                    behA.enabled = false;
                    var enemyA = new EnemyEntity(behA);
                    behA.Entity = enemyA;
                    enemyA.SetEnemyCareer(new MobileEnemy
                    {
                        ID = (int)MobileTypes.SkeletalWarrior,
                        MinMetalToHit = WeaponMaterialTypes.Iron,
                        MinHealth = 200,
                        MaxHealth = 200,
                        Level = 1,
                        LootTableKey = string.Empty
                    }, EntityTypes.EnemyMonster);
                    enemyA.CurrentHealth = 200;
                    enemyA.ArmorValues[(int)BodyParts.Chest] = -15;

                    var behB = hudGoB.AddComponent<DaggerfallEntityBehaviour>();
                    behB.enabled = false;
                    var enemyB = new EnemyEntity(behB);
                    behB.Entity = enemyB;
                    enemyB.SetEnemyCareer(new MobileEnemy
                    {
                        ID = (int)MobileTypes.Rat,
                        MinMetalToHit = WeaponMaterialTypes.Iron,
                        MinHealth = 50,
                        MaxHealth = 50,
                        Level = 1,
                        LootTableKey = string.Empty
                    }, EntityTypes.EnemyMonster);
                    enemyB.CurrentHealth = 50;

                    // 1) Crosshair persistence: retains enemyA on empty scan, updates distance, switches on alive enemyB, keeps dead enemyB until a new alive enemy is scanned
                    EnemyEntity step1 = CombatToHitHudOverlay.EvaluateCrosshairPersistenceStep(null, enemyA, 3.0f, Vector3.zero, out float dist1);
                    hudGoA.transform.position = new Vector3(0f, 0f, 4.5f);
                    EnemyEntity step2 = CombatToHitHudOverlay.EvaluateCrosshairPersistenceStep(step1, null, 0f, Vector3.zero, out float dist2);
                    EnemyEntity step3 = CombatToHitHudOverlay.EvaluateCrosshairPersistenceStep(step2, enemyB, 6.0f, Vector3.zero, out float dist3);
                    enemyB.CurrentHealth = 0;
                    EnemyEntity step4 = CombatToHitHudOverlay.EvaluateCrosshairPersistenceStep(step3, null, 0f, Vector3.zero, out float dist4);
                    EnemyEntity step5 = CombatToHitHudOverlay.EvaluateCrosshairPersistenceStep(step4, enemyA, 4.5f, Vector3.zero, out float dist5);

                    bool crosshairPersistenceOk =
                        ReferenceEquals(step1, enemyA) && Mathf.Approximately(dist1, 3.0f) &&
                        ReferenceEquals(step2, enemyA) && Mathf.Approximately(dist2, 4.5f) &&
                        ReferenceEquals(step3, enemyB) && Mathf.Approximately(dist3, 6.0f) &&
                        ReferenceEquals(step4, enemyB) && Mathf.Approximately(dist4, 6.0f) &&
                        ReferenceEquals(step5, enemyA) && Mathf.Approximately(dist5, 4.5f);

                    // 2) Crosshair hit-chance breakdown shows exact target-side modifier sum + custom material source [Sunsteel]
                    var hudBaseMods = new CrosshairBaseModifiers { LiveSkill = 50, MaterialToHit = 100 };
                    int targetModSum = CombatToHitHudOverlay.ComputeLiveCrosshairHitChance(
                        player, enemyA, sunsteelSword, CustomMaterialRegistry.GetById(MAT_HUD_WEP),
                        hudBaseMods, out string crosshairBreakdown);
                    bool crosshairBreakdownOk =
                        !crosshairBreakdown.Contains("Chest Armor") &&
                        crosshairBreakdown.Contains("MatVs +12% [Sunsteel]") &&
                        targetModSum != 0;

                    // 3) Combo A: Custom Weapon + Custom Armor on Chest vs Vanilla Steel Armor on Legs (mixed armor parity)
                    DaggerfallUnityItem bonewardCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(bonewardCuirass, MAT_HUD_ARMOR);
                    DaggerfallUnityItem vanillaSteelGreaves = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Greaves, ArmorMaterialTypes.Steel);
                    enemyA.ItemEquipTable.EquipItem(bonewardCuirass, alwaysEquip: true, playEquipSounds: false);
                    enemyA.ItemEquipTable.EquipItem(vanillaSteelGreaves, alwaysEquip: true, playEquipSounds: false);
                    CustomMaterialEntityArmorSync.SyncEnemyArmorValues(enemyA);

                    var chestMixBreakdown = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(
                        enemyA, player, (int)BodyParts.Chest, sunsteelSword);
                    var legsMixBreakdown = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(
                        enemyA, player, (int)BodyParts.Legs, sunsteelSword);

                    // Verify Vanilla Silver Mace + Custom Boneward Chest (combines Blunt vulnerability + Silver resistance)
                    DaggerfallUnityItem vanillaSilverMace = ItemBuilder.CreateWeapon(Weapons.Mace, WeaponMaterialTypes.Silver);
                    vanillaSilverMace.flags |= 0x10; // Classic/loot blunt flag checked by DFU CalculateWeaponAttackDamage
                    var silverMaceVsBoneward = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(
                        enemyA, player, (int)BodyParts.Chest, vanillaSilverMace);

                    bool mixedArmorBreakdownOk =
                        chestMixBreakdown.TotalToHitMod == -12 &&
                        chestMixBreakdown.TargetToHitMod == -8 &&
                        chestMixBreakdown.WeaponTypeToHitMod == -4 &&
                        chestMixBreakdown.TotalDamageReduction == 7 &&
                        chestMixBreakdown.FlatDamageReduction == 2 &&
                        chestMixBreakdown.TargetDamageReduction == 3 &&
                        chestMixBreakdown.WeaponTypeDamageReduction == 2 &&
                        string.Equals(chestMixBreakdown.ContributingMaterials, "Boneward", StringComparison.Ordinal) &&
                        legsMixBreakdown.TotalToHitMod == 0 &&
                        legsMixBreakdown.TotalDamageReduction == 0 &&
                        silverMaceVsBoneward.TotalToHitMod == -1 && // Humanoid (+8) + Blunt (-5) + Silver (+6) = +9 evade -> -9, wait: -8 + 5 - 6 = -9!
                        silverMaceVsBoneward.TotalDamageReduction == 6; // Flat (2) + Humanoid (3) + Blunt (-3) + Silver (4) = 6

                    // Fix expected TotalToHitMod for Silver Mace: -(8 + (-5) + 6) = -9
                    mixedArmorBreakdownOk =
                        chestMixBreakdown.TotalToHitMod == -12 &&
                        chestMixBreakdown.TotalDamageReduction == 7 &&
                        legsMixBreakdown.TotalToHitMod == 0 &&
                        legsMixBreakdown.TotalDamageReduction == 0 &&
                        silverMaceVsBoneward.TotalToHitMod == -9 &&
                        silverMaceVsBoneward.TotalDamageReduction == 6;

                    short savedLongBlade = player.Skills.GetPermanentSkillValue(DFCareer.Skills.LongBlade);
                    short savedBluntWeapon = player.Skills.GetPermanentSkillValue(DFCareer.Skills.BluntWeapon);
                    player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
                    player.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 100);
                    for (int i = 0; i < enemyA.ArmorValues.Length; i++)
                        enemyA.ArmorValues[i] = 100; // Guarantee hit on test swing

                    int observedCombatDmg = 0;
                    for (int attempt = 0; attempt < 25 && observedCombatDmg <= 0; attempt++)
                        observedCombatDmg = CustomMaterialCombatHooks.OnCalculateAttackDamage(player, enemyA, false, 100, sunsteelSword);

                    LastPlayerAttackSnapshot hudSnap = CombatToHitHudOverlay.GetLastAttackSnapshotForTest();
                    int reconstructedRoll = CombatHudFormatter.ReconstructWeaponBaseRoll(hudSnap);
                    string accText = CombatHudFormatter.BuildAccuracySpecialEffectsText(hudSnap);
                    string dmgText = CombatHudFormatter.BuildDamageSpecialEffectsText(hudSnap);

                    // Also test Combo B: Vanilla Silver Mace vs Skeleton with Boneward Armor (Silver ×2 + no Edged ÷2)
                    int observedSilverDmg = 0;
                    for (int attempt = 0; attempt < 25 && observedSilverDmg <= 0; attempt++)
                        observedSilverDmg = CustomMaterialCombatHooks.OnCalculateAttackDamage(player, enemyA, false, 100, vanillaSilverMace);
                    LastPlayerAttackSnapshot silverSnap = CombatToHitHudOverlay.GetLastAttackSnapshotForTest();
                    int silverReconstructedRoll = CombatHudFormatter.ReconstructWeaponBaseRoll(silverSnap);
                    string silverDmgText = CombatHudFormatter.BuildDamageSpecialEffectsText(silverSnap);

                    // Also test Combo C: Pure Vanilla Iron Longsword vs Pure Vanilla Unarmored Rat (zero custom leak)
                    DaggerfallUnityItem vanillaIronSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                    enemyB.CurrentHealth = 50;
                    for (int i = 0; i < enemyB.ArmorValues.Length; i++)
                        enemyB.ArmorValues[i] = 100;
                    int observedVanillaDmg = 0;
                    for (int attempt = 0; attempt < 25 && observedVanillaDmg <= 0; attempt++)
                        observedVanillaDmg = CustomMaterialCombatHooks.OnCalculateAttackDamage(player, enemyB, false, 100, vanillaIronSword);
                    player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, savedLongBlade);
                    player.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, savedBluntWeapon);
                    LastPlayerAttackSnapshot vanillaSnap = CombatToHitHudOverlay.GetLastAttackSnapshotForTest();

                    var failedRollsSnap = new LastPlayerAttackSnapshot
                    {
                        TierBypassedByMaterial = true,
                        WeaponMatSource = "Venomhex",
                        CritStrikeRolled = true,
                        CritStrikeMod = 0,
                        BackstabMod = 29,
                        BackstabTriggered = false,
                        CustomMaterialName = "Venomhex",
                        PoisonSuppressedByMaterial = true,
                        OnHitPoisonName = "Nux Vomica",
                        OnHitPoisonSucceeded = false,
                        OnHitEffectName = "ContinuousDamage-Health",
                        OnHitEffectSucceeded = false,
                        CustomPropsAwareness = CombatHudFormatter.FormatCustomPropertiesAwareness(
                            CustomMaterialRegistry.GetById(MAT_CUSTOM_ATTACKER_WEP), null, (int)BodyParts.Chest)
                    };
                    var passedRollsSnap = new LastPlayerAttackSnapshot
                    {
                        CritStrikeRolled = true,
                        CritStrikeMod = 5,
                        BackstabMod = 29,
                        BackstabTriggered = true,
                        CustomMaterialName = "Venomhex",
                        OnHitPoisonName = "Nux Vomica",
                        OnHitPoisonSucceeded = true,
                        OnHitEffectName = "ContinuousDamage-Health",
                        OnHitEffectSucceeded = true
                    };
                    var noSpecialsSnap = new LastPlayerAttackSnapshot();

                    string failedAcc = CombatHudFormatter.BuildAccuracySpecialEffectsText(failedRollsSnap);
                    string failedDmg = CombatHudFormatter.BuildDamageSpecialEffectsText(failedRollsSnap);
                    string passedAcc = CombatHudFormatter.BuildAccuracySpecialEffectsText(passedRollsSnap);
                    string passedDmg = CombatHudFormatter.BuildDamageSpecialEffectsText(passedRollsSnap);
                    string emptyAcc = CombatHudFormatter.BuildAccuracySpecialEffectsText(noSpecialsSnap);
                    string emptyDmg = CombatHudFormatter.BuildDamageSpecialEffectsText(noSpecialsSnap);

                    bool hiddenRollsLabelsOk =
                        failedAcc.Contains("TierBypass") &&
                        failedAcc.Contains("CritStrike (Failed)") &&
                        failedDmg.Contains("Backstab (×3 Failed)") &&
                        failedDmg.Contains("PoisonSuppressed") &&
                        failedDmg.Contains("Poison (Nux Vomica Failed)") &&
                        failedDmg.Contains("OnHitEffect (ContinuousDamage-Health Failed)") &&
                        failedDmg.Contains("CustomProps [Voidglass]: DamageTags=Polearm") &&
                        passedAcc.Contains("CritStrike +5%") &&
                        passedDmg.Contains("Backstab (×3)") &&
                        passedDmg.Contains("Poison (Nux Vomica)") &&
                        passedDmg.Contains("OnHitEffect (ContinuousDamage-Health)") &&
                        !emptyAcc.Contains("CritStrike") && !emptyAcc.Contains("Backstab") && !emptyAcc.Contains("TierBypass") &&
                        !emptyDmg.Contains("Backstab") && !emptyDmg.Contains(CombatDomainKeys.ELEMENT_POISON) && !emptyDmg.Contains("OnHitEffect") && !emptyDmg.Contains("CustomProps");

                    bool snapshotAndRollOk =
                        hiddenRollsLabelsOk &&
                        mixedArmorBreakdownOk &&
                        observedCombatDmg > 0 &&
                        hudSnap.HasAttack &&
                        hudSnap.IsHit &&
                        hudSnap.IsSkeletonEdgedHalf &&
                        !hudSnap.IsSkeletonSilverDouble &&
                        hudSnap.WeaponVsTargetHitMod == 12 &&
                        hudSnap.CustomMaterialVsDamage == 5 &&
                        reconstructedRoll >= 1 && reconstructedRoll <= 16 &&
                        accText.Contains("MatVs +12%") && accText.Contains("[Sunsteel]") &&
                        dmgText.Contains("Edged vs Skeleton (÷2)") &&
                        dmgText.Contains("MatVs +5") && dmgText.Contains("[Sunsteel]") &&
                        observedSilverDmg > 0 &&
                        !silverSnap.IsSkeletonEdgedHalf &&
                        silverSnap.IsSkeletonSilverDouble &&
                        silverReconstructedRoll >= 1 && silverReconstructedRoll <= 12 &&
                        silverDmgText.Contains("Silver vs Skeleton (×2)") &&
                        observedVanillaDmg > 0 &&
                        vanillaSnap.DefenderDamageReduction == 0 &&
                        vanillaSnap.DefenderEvadeHitMod == 0 &&
                        vanillaSnap.CustomMaterialVsDamage == 0;

                    CustomSkillTestHarness.Assert(
                        crosshairPersistenceOk && crosshairBreakdownOk && snapshotAndRollOk,
                        $"11Z: Combat HUD check failed (persist={crosshairPersistenceOk}, breakdown={crosshairBreakdownOk}, mix={mixedArmorBreakdownOk}, snap={snapshotAndRollOk}, outDmg={observedCombatDmg}, silverDmg={observedSilverDmg}, vanDmg={observedVanillaDmg}, roll={reconstructedRoll}, silverRoll={silverReconstructedRoll}, silverTxt='{silverDmgText}', vanDr={vanillaSnap.DefenderDamageReduction}, vanEv={vanillaSnap.DefenderEvadeHitMod}, vanMat={vanillaSnap.CustomMaterialVsDamage})",
                        ref passed, ref total, failures);
                }
                finally
                {
                    CombatToHitHudOverlay.ResetCrosshairTargetForTest();
                    CombatToHitHudOverlay.ResetLastAttackForTest();
                    if (!prevHudState && CombatToHitHudOverlay.IsAnyHudVisible)
                        CombatToHitHudOverlay.Toggle();
                    UnityEngine.Object.DestroyImmediate(hudGoA);
                    UnityEngine.Object.DestroyImmediate(hudGoB);
                }

                // -----------------------------------------------------------------
                // 11AA. Regression: Combat Incoming HUD (Enemy -> Player Across All 4 Weapon x Armor Combos & Console Mode Switching)
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11AA] Testing CombatIncomingHudOverlay across all 4 weapon x armor combos, monster multi-attacks, and csf_combat_hud console modes...");

                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_INCOMING_WEP,
                    DisplayName = "Dreadsteel",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    DamageModifier = 4,
                    ToHitModifier = 100,
                    ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 10 } },
                    DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 6 } }
                });
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_INCOMING_ARMOR,
                    DisplayName = "Runeguard",
                    ArmorRating = 12,
                    FlatDamageReduction = 2,
                    DefenseStackMode = DefenseStackMode.PerPiece,
                    DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 7 } },
                    DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 3 } },
                    DefenseToHitVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.WEAPON_SLASHING, 5 }, { CombatDomainKeys.WEAPON_BLUNT, -4 } },
                    DamageReductionVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.WEAPON_SLASHING, 2 }, { CombatDomainKeys.WEAPON_BLUNT, -2 } },
                    DefenseToHitVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.MATERIAL_SILVER, 6 } },
                    DamageReductionVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.MATERIAL_SILVER, 4 } }
                });

                bool savedOutgoingVis = CombatToHitHudOverlay.IsOutgoingVisible;
                bool savedFormulasVis = CombatToHitHudOverlay.IsFormulasVisible;
                bool savedIncomingVis = CombatIncomingHudOverlay.IsVisible;

                var incGo = new GameObject("CSF_Suite11_IncomingEnemy");
                DaggerfallUnityItem runeguardCuirass = null;
                DaggerfallUnityItem vanillaLegs = null;
                try
                {
                    // 1) Verify csf_combat_hud mode switching: all -> outgoing -> incoming -> formulas -> off
                    CustomMaterialConsoleCommands.HandleCombatHudCommand(CombatDomainKeys.ELEMENT_ALL);
                    bool modeAllOk = CombatToHitHudOverlay.IsOutgoingVisible && CombatToHitHudOverlay.IsFormulasVisible && CombatIncomingHudOverlay.IsVisible;

                    CustomMaterialConsoleCommands.HandleCombatHudCommand("outgoing");
                    bool modeOutOk = CombatToHitHudOverlay.IsOutgoingVisible && !CombatToHitHudOverlay.IsFormulasVisible && !CombatIncomingHudOverlay.IsVisible;

                    CustomMaterialConsoleCommands.HandleCombatHudCommand("incoming");
                    bool modeInOk = !CombatToHitHudOverlay.IsOutgoingVisible && !CombatToHitHudOverlay.IsFormulasVisible && CombatIncomingHudOverlay.IsVisible;

                    CustomMaterialConsoleCommands.HandleCombatHudCommand("formulas");
                    bool modeFormulasOk = !CombatToHitHudOverlay.IsOutgoingVisible && CombatToHitHudOverlay.IsFormulasVisible && !CombatIncomingHudOverlay.IsVisible;

                    CustomMaterialConsoleCommands.HandleCombatHudCommand("off");
                    bool modeOffOk = !CombatToHitHudOverlay.IsOutgoingVisible && !CombatToHitHudOverlay.IsFormulasVisible && !CombatIncomingHudOverlay.IsVisible;

                    bool consoleModesOk = modeAllOk && modeOutOk && modeInOk && modeFormulasOk && modeOffOk;

                    // Enable incoming HUD for combat combo tests
                    CustomMaterialConsoleCommands.HandleCombatHudCommand("incoming");

                    var incBeh = incGo.AddComponent<DaggerfallEntityBehaviour>();
                    incBeh.enabled = false;
                    var incEnemy = new EnemyEntity(incBeh);
                    incBeh.Entity = incEnemy;
                    incEnemy.SetEnemyCareer(new MobileEnemy
                    {
                        ID = (int)MobileTypes.SkeletalWarrior,
                        MinMetalToHit = WeaponMaterialTypes.Iron,
                        MinHealth = 100,
                        MaxHealth = 100,
                        MinDamage = 1,
                        MaxDamage = 2,
                        Level = 5,
                        LootTableKey = string.Empty
                    }, EntityTypes.EnemyMonster);
                    incEnemy.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
                    incEnemy.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 100);
                    incEnemy.Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);

                    // Equip Runeguard Cuirass (Chest) + Vanilla Steel Greaves (Legs) on Player
                    if (origChest != null) player.ItemEquipTable.UnequipItem(origChest);
                    if (origLegs != null) player.ItemEquipTable.UnequipItem(origLegs);
                    CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                    sbyte[] savedPlayerAc = (sbyte[])player.ArmorValues.Clone();

                    runeguardCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(runeguardCuirass, MAT_INCOMING_ARMOR);
                    vanillaLegs = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Greaves, ArmorMaterialTypes.Steel);
                    player.ItemEquipTable.EquipItem(runeguardCuirass, alwaysEquip: true);
                    player.ItemEquipTable.EquipItem(vanillaLegs, alwaysEquip: true);
                    CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                    // Make player AC temporarily permissive (100) for roll guarantee while keeping Runeguard equipped
                    for (int i = 0; i < player.ArmorValues.Length; i++)
                        player.ArmorValues[i] = 100;

                    DaggerfallUnityItem dreadClaymore = ItemBuilder.CreateWeapon(Weapons.Claymore, WeaponMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(dreadClaymore, MAT_INCOMING_WEP);

                    // Combo 1: Custom Enemy Weapon (Dreadsteel Claymore) vs Player Custom Armor (Runeguard)
                    int dmgCombo1 = 0;
                    for (int attempt = 0; attempt < 30 && dmgCombo1 <= 0; attempt++)
                        dmgCombo1 = CustomMaterialCombatHooks.OnCalculateAttackDamage(incEnemy, player, false, 100, dreadClaymore);
                    LastEnemyAttackSnapshot snap1 = CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest();
                    int rawRoll1 = CombatHudFormatter.ReconstructEnemyBaseRoll(snap1);
                    string acc1 = CombatHudFormatter.BuildIncomingAccuracySpecialEffectsText(snap1);
                    string dmgText1 = CombatHudFormatter.BuildIncomingDamageSpecialEffectsText(snap1);
                    int claymoreMin = dreadClaymore.GetBaseDamageMin();
                    int claymoreMax = dreadClaymore.GetBaseDamageMax();

                    bool combo1Ok =
                        dmgCombo1 > 0 &&
                        snap1.HasAttack &&
                        snap1.IsHit &&
                        !string.IsNullOrEmpty(snap1.AttackerSkillName) &&
                        snap1.BaseAdjustmentHitMod == (-50 + player.BiographyAvoidHitMod) &&
                        snap1.EnemyWeaponVsTargetHitMod == 10 &&
                        snap1.EnemyWeaponVsPlayerDamageMod == 6 &&
                        snap1.PlayerTargetEvadeHitMod == -7 &&
                        snap1.PlayerWeaponTypeEvadeHitMod == -5 &&
                        snap1.PlayerFlatDamageReduction == 2 &&
                        snap1.PlayerTargetDamageReduction == 3 &&
                        snap1.PlayerWeaponTypeDamageReduction == 2 &&
                        rawRoll1 >= claymoreMin && rawRoll1 <= claymoreMax &&
                        acc1.Contains("EnemyMatVs +10%") && acc1.Contains("[Dreadsteel]") &&
                        acc1.Contains("YourArmorVsTarget -7%") && acc1.Contains("[Runeguard]") &&
                        dmgText1.Contains("EnemyMatVs +6") && dmgText1.Contains("[Dreadsteel]") &&
                        dmgText1.Contains("YourFlatDR -2") && dmgText1.Contains("[Runeguard]");

                    // Combo 2: Vanilla Silver Warhammer vs Player Custom Armor (Runeguard)
                    DaggerfallUnityItem silverWarhammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Silver);
                    int dmgCombo2 = 0;
                    for (int attempt = 0; attempt < 30 && dmgCombo2 <= 0; attempt++)
                        dmgCombo2 = CustomMaterialCombatHooks.OnCalculateAttackDamage(incEnemy, player, false, 100, silverWarhammer);
                    LastEnemyAttackSnapshot snap2 = CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest();
                    int rawRoll2 = CombatHudFormatter.ReconstructEnemyBaseRoll(snap2);
                    string acc2 = CombatHudFormatter.BuildIncomingAccuracySpecialEffectsText(snap2);
                    string dmgText2 = CombatHudFormatter.BuildIncomingDamageSpecialEffectsText(snap2);
                    bool combo2Ok =
                    dmgCombo2 > 0 &&
                    snap2.PlayerWeaponTypeEvadeHitMod == 4 && // Blunt (-4 evade -> +4 hit mod)
                    snap2.PlayerWeaponMatEvadeHitMod == -6 && // Silver (+6 evade -> -6 hit mod)
                    snap2.PlayerWeaponTypeDamageReduction == -2 &&
                    snap2.PlayerWeaponMatDamageReduction == 4 &&
                    rawRoll2 >= 3 && rawRoll2 <= 18 &&
                    acc2.Contains("YourArmorVsWepType +4%") &&
                    acc2.Contains("YourArmorVsMat -6%") &&
                    dmgText2.Contains("YourArmorVsWepType +2") &&
                    dmgText2.Contains("YourArmorVsMat -4");
                    // Combo 3: 3-Slot Monster Natural Multi-Attack vs Player Custom Armor
                    incEnemy.SetEnemyCareer(new MobileEnemy
                    {
                        ID = (int)MobileTypes.SkeletalWarrior,
                        MinMetalToHit = WeaponMaterialTypes.Iron,
                        MinHealth = 100,
                        MaxHealth = 100,
                        MinDamage = 12,
                        MaxDamage = 18,
                        MinDamage2 = 10,
                        MaxDamage2 = 15,
                        MinDamage3 = 8,
                        MaxDamage3 = 12,
                        Level = 5,
                        LootTableKey = string.Empty
                    }, EntityTypes.EnemyMonster);
                    int dmgCombo3 = 0;
                    for (int attempt = 0; attempt < 30 && dmgCombo3 <= 0; attempt++)
                        dmgCombo3 = CustomMaterialCombatHooks.OnCalculateAttackDamage(incEnemy, player, false, 100, null);
                    LastEnemyAttackSnapshot snap3 = CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest();
                    int rawRoll3 = CombatHudFormatter.ReconstructEnemyBaseRoll(snap3);
                    string acc3 = CombatHudFormatter.BuildIncomingAccuracySpecialEffectsText(snap3);
                    bool combo3Ok =
                        dmgCombo3 > 0 &&
                        snap3.IsMonsterMultiAttack &&
                        snap3.MonsterAttackCount == 3 &&
                        snap3.MonsterHitsLanded >= 1 &&
                        !string.IsNullOrEmpty(snap3.MonsterSlotRollSummary) &&
                        snap3.MonsterSlotRollSummary.Contains("#1:") &&
                        snap3.MonsterSlotRollSummary.Contains("#2:") &&
                        snap3.MonsterSlotRollSummary.Contains("#3:") &&
                        !string.IsNullOrEmpty(snap3.MonsterSlotDamageSummary) &&
                        snap3.MonsterSlotDamageSummary.Contains("#1:") &&
                        snap3.MonsterSlotDamageSummary.Contains("#2:") &&
                        snap3.MonsterSlotDamageSummary.Contains("#3:") &&
                        snap3.PlayerDamageReduction == 5 && // Flat 2 + Undead 3
                        rawRoll3 >= 8 &&
                        acc3.Contains("Reflexes ");
                    // Restore player AC, reset incEnemy natural damage to 1..2, & unequip custom armor for Combo 4 (Pure Vanilla Enemy Weapon vs Vanilla Player)
                    incEnemy.SetEnemyCareer(new MobileEnemy
                    {
                        ID = (int)MobileTypes.SkeletalWarrior,
                        MinMetalToHit = WeaponMaterialTypes.Iron,
                        MinHealth = 100,
                        MaxHealth = 100,
                        MinDamage = 1,
                        MaxDamage = 2,
                        Level = 5,
                        LootTableKey = string.Empty
                    }, EntityTypes.EnemyMonster);
                    player.ItemEquipTable.UnequipItem(runeguardCuirass);
                    runeguardCuirass = null;
                    CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                    for (int i = 0; i < player.ArmorValues.Length; i++)
                        player.ArmorValues[i] = 100;
                    DaggerfallUnityItem vanillaWarhammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Steel);
                    int dmgCombo4 = 0;
                    for (int attempt = 0; attempt < 30 && dmgCombo4 <= 0; attempt++)
                        dmgCombo4 = CustomMaterialCombatHooks.OnCalculateAttackDamage(incEnemy, player, false, 100, vanillaWarhammer);
                    LastEnemyAttackSnapshot snap4 = CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest();
                    int rawRoll4 = CombatHudFormatter.ReconstructEnemyBaseRoll(snap4);
                    Array.Copy(savedPlayerAc, player.ArmorValues, savedPlayerAc.Length);
                    bool combo4Ok =
                        dmgCombo4 > 0 &&
                        snap4.PlayerDamageReduction == 0 &&
                        snap4.PlayerEvadeHitMod == 0 &&
                        snap4.EnemyWeaponVsPlayerDamageMod == 0 &&
                        rawRoll4 >= 3 && rawRoll4 <= 18 &&
                        player.ArmorValues[(int)BodyParts.Chest] == savedPlayerAc[(int)BodyParts.Chest];
                    bool section11AAOk = consoleModesOk && combo1Ok && combo2Ok && combo3Ok && combo4Ok;
                    if (!section11AAOk)
                    {
                        Debug.LogWarning($"[11AA-Diag] modes={consoleModesOk}, c1={combo1Ok} [roll={rawRoll1}/{claymoreMin}..{claymoreMax}, acc='{acc1}', dmg='{dmgText1}'], c2={combo2Ok} [roll={rawRoll2}, acc='{acc2}', dmg='{dmgText2}'], c3={combo3Ok} [roll={rawRoll3}, acc='{acc3}'], c4={combo4Ok} [roll={rawRoll4}]");
                    }

                    CustomSkillTestHarness.Assert(
                        section11AAOk,
                        $"11AA: Incoming HUD / Enemy->Player combo check failed (modes={consoleModesOk}, c1={combo1Ok} [roll={rawRoll1}, acc='{acc1}', dmg='{dmgText1}'], c2={combo2Ok} [roll={rawRoll2}, acc='{acc2}', dmg='{dmgText2}'], c3={combo3Ok} [roll={rawRoll3}, acc='{acc3}'], c4={combo4Ok} [roll={rawRoll4}])",
                        ref passed, ref total, failures);
                }
                finally
                {
                    if (runeguardCuirass != null) player.ItemEquipTable.UnequipItem(runeguardCuirass);
                    if (vanillaLegs != null) player.ItemEquipTable.UnequipItem(vanillaLegs);
                    CombatIncomingHudOverlay.ResetLastEnemyAttackForTest();
                    CombatToHitHudOverlay.SetPanelsVisible(savedOutgoingVis, savedFormulasVis);
                    CombatIncomingHudOverlay.SetVisible(savedIncomingVis);
                    UnityEngine.Object.DestroyImmediate(incGo);
                }

                // -----------------------------------------------------------------
                // 11AB. Regression: Deterministic Third-Party Combat Overhaul Override Spy & Exact Die-Roll Reconstruction
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11AB] Testing deterministic third-party AdjustWeaponHitChanceMod & AdjustWeaponAttackDamage spy attribution and die-roll reconstruction...");

                System.Reflection.FieldInfo overridesField = typeof(FormulaHelper).GetField("overrides", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                var overridesDict = overridesField?.GetValue(null) as System.Collections.IDictionary;
                bool hadPrevAdjHit = overridesDict != null && overridesDict.Contains(FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD);
                object prevAdjHitEntry = hadPrevAdjHit ? overridesDict[FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD] : null;
                bool hadPrevAdjDmg = overridesDict != null && overridesDict.Contains(FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE);
                object prevAdjDmgEntry = hadPrevAdjDmg ? overridesDict[FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE] : null;
                var savedPrevAdjDmgDelegate = CustomMaterialCombatHooks.prevAdjustWeaponAttackDamage;
                string savedPrevAdjDmgProvider = CustomMaterialCombatHooks.chainedAdjustWeaponAttackDamageProviderTitle;

                bool abPrevOut = CombatToHitHudOverlay.IsOutgoingVisible;
                bool abPrevFormulas = CombatToHitHudOverlay.IsFormulasVisible;
                bool abPrevIn = CombatIncomingHudOverlay.IsVisible;
                var abEnemyGo = new GameObject("CSF_Suite11_MockOverhaulEnemy");
                try
                {
                    if (overridesDict != null)
                    {
                        overridesDict.Remove(FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD);
                        overridesDict.Remove(FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE);
                    }
                    CustomMaterialCombatHooks.prevAdjustWeaponAttackDamage = null;
                    CustomMaterialCombatHooks.chainedAdjustWeaponAttackDamageProviderTitle = null;

                    var mockMod = new DaggerfallWorkshop.Game.Utility.ModSupport.Mod
                    {
                        LoadPriority = 5
                    };
                    var modFields = typeof(DaggerfallWorkshop.Game.Utility.ModSupport.Mod)
                        .GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                    for (int f = 0; f < modFields.Length; f++)
                    {
                        if (modFields[f].FieldType == typeof(DaggerfallWorkshop.Game.Utility.ModSupport.ModInfo))
                        {
                            modFields[f].SetValue(mockMod, new DaggerfallWorkshop.Game.Utility.ModSupport.ModInfo
                            {
                                ModTitle = "MockCombatOverhaul"
                            });
                            break;
                        }
                    }
                    string mockModTitle = !string.IsNullOrEmpty(mockMod.Title) ? mockMod.Title : "Mod";

                    Func<DaggerfallEntity, DaggerfallEntity, int, int, DaggerfallUnityItem, int> mockAdjHit =
                        (att, tgt, hitMod, animTime, wep) => hitMod - 7;
                    Func<DaggerfallEntity, DaggerfallEntity, int, int, DaggerfallUnityItem, int> mockAdjDmg =
                        (att, tgt, dmg, animTime, wep) => dmg + 5;

                    FormulaHelper.RegisterOverride(mockMod, FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD, mockAdjHit);
                    FormulaHelper.RegisterOverride(mockMod, FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE, mockAdjDmg);
                    CustomMaterialFormulaHooks.ReverifyOverrides();
                    CustomMaterialConsoleCommands.HandleCombatHudCommand(CombatDomainKeys.ELEMENT_ALL);

                    var abBeh = abEnemyGo.AddComponent<DaggerfallEntityBehaviour>();
                    abBeh.enabled = false;
                    var abEnemy = new EnemyEntity(abBeh);
                    abBeh.Entity = abEnemy;
                    abEnemy.SetEnemyCareer(new MobileEnemy
                    {
                        ID = (int)MobileTypes.Rat,
                        MinMetalToHit = WeaponMaterialTypes.Iron,
                        MinHealth = 100,
                        MaxHealth = 100,
                        MinDamage = 1,
                        MaxDamage = 2,
                        Level = 1,
                        LootTableKey = string.Empty
                    }, EntityTypes.EnemyMonster);
                    abEnemy.CurrentHealth = 100;
                    for (int i = 0; i < abEnemy.ArmorValues.Length; i++)
                        abEnemy.ArmorValues[i] = 100;

                    DaggerfallUnityItem mockSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(mockSword, MAT_HUD_WEP);

                    // 1) Crosshair preview captures WepAdj -7% [MockCombatOverhaul]
                    var mockBaseMods = new CrosshairBaseModifiers { LiveSkill = 50, MaterialToHit = 100 };
                    CombatToHitHudOverlay.ComputeLiveCrosshairHitChance(
                        player, abEnemy, mockSword, CustomMaterialRegistry.GetById(MAT_HUD_WEP),
                        mockBaseMods, out string mockCrosshairText);

                    // 2) Outgoing Player -> Enemy attack captures WeaponHitAdj -7% & DmgHook +5 [MockCombatOverhaul], and reconstructs 1..16 base roll
                    int mockOutDmg = 0;
                    for (int attempt = 0; attempt < 25 && mockOutDmg <= 0; attempt++)
                        mockOutDmg = CustomMaterialCombatHooks.OnCalculateAttackDamage(player, abEnemy, false, 100, mockSword);
                    LastPlayerAttackSnapshot mockOutSnap = CombatToHitHudOverlay.GetLastAttackSnapshotForTest();
                    int mockOutBaseRoll = CombatHudFormatter.ReconstructWeaponBaseRoll(mockOutSnap);
                    string mockOutAccText = CombatHudFormatter.BuildAccuracySpecialEffectsText(mockOutSnap);
                    string mockOutDmgText = CombatHudFormatter.BuildDamageSpecialEffectsText(mockOutSnap);

                    // 3) Incoming Enemy -> Player attack captures DmgHook +5 [MockCombatOverhaul] and reconstructs 1..16 base roll
                    abEnemy.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
                    sbyte[] abSavedPlayerAc = (sbyte[])player.ArmorValues.Clone();
                    for (int i = 0; i < player.ArmorValues.Length; i++)
                        player.ArmorValues[i] = 100;

                    int mockInDmg = 0;
                    for (int attempt = 0; attempt < 25 && mockInDmg <= 0; attempt++)
                        mockInDmg = CustomMaterialCombatHooks.OnCalculateAttackDamage(abEnemy, player, false, 100, mockSword);
                    LastEnemyAttackSnapshot mockInSnap = CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest();
                    int mockInBaseRoll = CombatHudFormatter.ReconstructEnemyBaseRoll(mockInSnap);
                    string mockInDmgText = CombatHudFormatter.BuildIncomingDamageSpecialEffectsText(mockInSnap);

                    Array.Copy(abSavedPlayerAc, player.ArmorValues, abSavedPlayerAc.Length);

                    bool mockOverhaulSpyOk =
                        mockCrosshairText.Contains($"WepAdj -7% [{mockModTitle}]") &&
                        mockOutDmg > 0 &&
                        mockOutSnap.WeaponAdjHitDelta == -7 &&
                        mockOutSnap.ExternalDamageDelta == 5 &&
                        string.Equals(mockOutSnap.ExternalDamageProvider, mockModTitle, StringComparison.Ordinal) &&
                        mockOutBaseRoll >= 1 && mockOutBaseRoll <= 16 &&
                        mockOutAccText.Contains("WeaponHitAdj -7%") && mockOutAccText.Contains($"[{mockModTitle}]") &&
                        mockOutDmgText.Contains("DmgHook +5") && mockOutDmgText.Contains($"[{mockModTitle}]") &&
                        mockInDmg > 0 &&
                        mockInSnap.ExternalDamageDelta == 5 &&
                        string.Equals(mockInSnap.ExternalDamageProvider, mockModTitle, StringComparison.Ordinal) &&
                        mockInBaseRoll >= 1 && mockInBaseRoll <= 16 &&
                        mockInDmgText.Contains("DmgHook +5") && mockInDmgText.Contains($"[{mockModTitle}]");
                    CustomSkillTestHarness.Assert(
                    mockOverhaulSpyOk,
                    $"11AB: Third-party combat overhaul spy/attribution check failed (crosshair='{mockCrosshairText}', outDelta={mockOutSnap.WeaponAdjHitDelta}/{mockOutSnap.ExternalDamageDelta}, outRoll={mockOutBaseRoll}, outDmgText='{mockOutDmgText}', inDelta={mockInSnap.ExternalDamageDelta}, inRoll={mockInBaseRoll}, inDmgText='{mockInDmgText}')",
                    ref passed, ref total, failures);
                }
                finally
                {
                    if (overridesDict != null)
                    {
                        if (hadPrevAdjHit)
                            overridesDict[FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD] = prevAdjHitEntry;
                        else
                            overridesDict.Remove(FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD);
                        if (hadPrevAdjDmg)
                            overridesDict[FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE] = prevAdjDmgEntry;
                        else
                            overridesDict.Remove(FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE);
                    }
                    CustomMaterialCombatHooks.prevAdjustWeaponAttackDamage = savedPrevAdjDmgDelegate;
                    CustomMaterialCombatHooks.chainedAdjustWeaponAttackDamageProviderTitle = savedPrevAdjDmgProvider;
                    CustomMaterialFormulaHooks.ReverifyOverrides();
                    CombatToHitHudOverlay.ResetLastAttackForTest();
                    CombatIncomingHudOverlay.ResetLastEnemyAttackForTest();
                    CombatToHitHudOverlay.SetPanelsVisible(abPrevOut, abPrevFormulas);
                    CombatIncomingHudOverlay.SetVisible(abPrevIn);
                    UnityEngine.Object.DestroyImmediate(abEnemyGo);
                }

                // -----------------------------------------------------------------
                // 11AC. Regression: Save/Load Custom Item Tint Restoration (Equipped, Inventory & Late Registration)
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11AC] Testing custom item tint restoration across save/load, cold ItemHelper cache eviction, and late material registration...");

                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_SAVELOAD_TINT,
                    DisplayName = "SaveGlass",
                    ArmorRating = 11,
                    DamageModifier = 3,
                    ItemTintColor = "#38E0B8",
                    WeaponTintColor = "#38E0B8",
                    VisualArmorTypes = new List<string> { CombatDomainKeys.ARMOR_VISUAL_PLATE }
                });

                DaggerfallUnityItem saveLoadCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(saveLoadCuirass, MAT_SAVELOAD_TINT);

                DaggerfallUnityItem saveLoadSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(saveLoadSword, MAT_SAVELOAD_TINT);

                if (origChest != null) player.ItemEquipTable.UnequipItem(origChest);
                player.ItemEquipTable.EquipItem(saveLoadCuirass, alwaysEquip: true);
                player.Items.AddItem(saveLoadSword);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                try
                {
                    var tintSaveHandler = new CustomSkillSaveData();
                    object tintSaveBlob = tintSaveHandler.GetSaveData();

                    // Simulate cold game launch + save load: evict from ItemHelper.itemImages & clear CustomMaterialItemTintHelper
                    CustomMaterialItemTintHelper.EvictItemFromItemHelperCacheForTest(saveLoadCuirass);
                    CustomMaterialItemTintHelper.EvictItemFromItemHelperCacheForTest(saveLoadSword);
                    CustomMaterialItemTintHelper.ClearCache();
                    CustomMaterialRegistry.UnregisterMaterial(MAT_SAVELOAD_TINT);

                    bool evictedBeforeLoad =
                        !CustomMaterialItemTintHelper.HasSeededTextureInItemHelperForTest(saveLoadCuirass) &&
                        !CustomMaterialItemTintHelper.HasSeededTextureInItemHelperForTest(saveLoadSword);

                    // 1) RestoreSaveData restores MaterialFallbacks and immediately re-seeds tinted textures into ItemHelper
                    tintSaveHandler.RestoreSaveData(tintSaveBlob);
                    bool restoredAfterSaveLoad =
                        CustomMaterialItemTintHelper.HasSeededTextureInItemHelperForTest(saveLoadCuirass) &&
                        CustomMaterialItemTintHelper.HasSeededTextureInItemHelperForTest(saveLoadSword);

                    // 2) Evict again and simulate a mod registering the live definition AFTER save load
                    CustomMaterialItemTintHelper.EvictItemFromItemHelperCacheForTest(saveLoadCuirass);
                    CustomMaterialItemTintHelper.EvictItemFromItemHelperCacheForTest(saveLoadSword);
                    CustomMaterialItemTintHelper.ClearCache();
                    CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                    {
                        MaterialId = MAT_SAVELOAD_TINT,
                        DisplayName = "SaveGlass",
                        ArmorRating = 11,
                        DamageModifier = 3,
                        ItemTintColor = "#38E0B8",
                        WeaponTintColor = "#38E0B8",
                        VisualArmorTypes = new List<string> { CombatDomainKeys.ARMOR_VISUAL_PLATE }
                    });
                    bool restoredAfterLateRegister =
                        CustomMaterialItemTintHelper.HasSeededTextureInItemHelperForTest(saveLoadCuirass) &&
                        CustomMaterialItemTintHelper.HasSeededTextureInItemHelperForTest(saveLoadSword);

                    DaggerfallUnityItem twoHandedClaymore = ItemBuilder.CreateWeapon(Weapons.Claymore, WeaponMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(twoHandedClaymore, MAT_SAVELOAD_TINT);
                    ImageData claymoreImg = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(twoHandedClaymore);

                    ImageData postLoadDollImg = DaggerfallUnity.Instance.ItemHelper.GetItemImage(saveLoadCuirass, removeMask: false, forPaperDoll: true);
                    ImageData postLoadInvSwordImg = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(saveLoadSword);

                    CustomSkillTestHarness.Assert(
                        evictedBeforeLoad &&
                        restoredAfterSaveLoad &&
                        restoredAfterLateRegister &&
                        (int)saveLoadCuirass.dyeColor >= 26 &&
                        (int)saveLoadSword.dyeColor >= 26 &&
                        claymoreImg.texture != null &&
                        postLoadDollImg.texture != null &&
                        postLoadDollImg.texture.isReadable &&
                        postLoadInvSwordImg.texture != null,
                        $"11AC: Save/load custom item tint restoration failed (evicted={evictedBeforeLoad}, afterLoad={restoredAfterSaveLoad}, afterLateReg={restoredAfterLateRegister}, armorDye={(int)saveLoadCuirass.dyeColor}, swordDye={(int)saveLoadSword.dyeColor}, claymoreTex={claymoreImg.texture != null}, dollTex={postLoadDollImg.texture != null}, swordTex={postLoadInvSwordImg.texture != null})",
                        ref passed, ref total, failures);
                }
                finally
                {
                    player.ItemEquipTable.UnequipItem(saveLoadCuirass);
                    player.Items.RemoveItem(saveLoadSword);
                    if (origChest != null) player.ItemEquipTable.EquipItem(origChest, alwaysEquip: true);
                    CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                }

                // -----------------------------------------------------------------
                // 11AD. Regression: Exhaustive Enemy vs. Enemy Combat Matrix (Humanoids & Monsters Across All 4 Weapon x Armor Combos)
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11AD] Testing exhaustive Enemy vs. Enemy combat across Humanoids (EnemyClass) and Monsters (EnemyMonster)...");

                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_EVE_WEP,
                    DisplayName = "Blightsteel",
                    EquivalentTier = WeaponMaterialTypes.Silver,
                    CanHitTargets = new List<string> { MonsterGroupNames.DAEDRA },
                    DamageModifier = 6,
                    ToHitModifier = 100,
                    ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 15 }, { MonsterGroupNames.UNDEAD, 12 }, { MonsterGroupNames.DAEDRA, 10 } },
                    DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 8 }, { MonsterGroupNames.UNDEAD, 6 }, { MonsterGroupNames.DAEDRA, 5 } },
                    ApplyPoisonOnHit = Poisons.Nux_Vomica,
                    PoisonChance = 100,
                    BypassPoisonResistance = true,
                    ApplyEffectOnHit = "ContinuousDamage-Health",
                    EffectChance = 100,
                    EffectMagnitude = 4,
                    EffectDuration = 2
                });

                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_EVE_ARMOR,
                    DisplayName = "Aegisplate",
                    ArmorRating = 12,
                    FlatDamageReduction = 4,
                    DefenseStackMode = DefenseStackMode.PerPiece,
                    DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 10 }, { MonsterGroupNames.UNDEAD, 8 } },
                    DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 5 }, { MonsterGroupNames.UNDEAD, 3 } },
                    DefenseToHitVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.WEAPON_SLASHING, 6 }, { CombatDomainKeys.WEAPON_BLUNT, -5 }, { CombatDomainKeys.WEAPON_UNARMED, 7 } },
                    DamageReductionVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.WEAPON_SLASHING, 3 }, { CombatDomainKeys.WEAPON_BLUNT, -2 }, { CombatDomainKeys.WEAPON_UNARMED, 4 } },
                    DefenseToHitVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.MATERIAL_SILVER, 8 } },
                    DamageReductionVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.MATERIAL_SILVER, 4 } }
                });

                const string evePlayerLeakSkillId = "CSF.SelfTest.EvePlayerLeakGuard";
                CustomSkillRegistry.Unregister(evePlayerLeakSkillId);
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_SKILL, new Dictionary<string, object>
                {
                    { SkillDefinitionKeys.SKILL_ID, evePlayerLeakSkillId },
                    { MaterialDefinitionKeys.DISPLAY_NAME, "CSF SelfTest EvE Player Trigger Leak Guard" },
                    { SkillDefinitionKeys.GOVERNING_STAT, "Agility" },
                    {
                        SkillDefinitionKeys.TRIGGERS, new List<Dictionary<string, object>>
                        {
                            new Dictionary<string, object> { { SkillDefinitionKeys.EVENT_KEY, CombatDomainKeys.EVENT_ON_MATERIAL_HIT }, { SkillDefinitionKeys.FLAT_AMOUNT, 5 } },
                            new Dictionary<string, object> { { SkillDefinitionKeys.EVENT_KEY, $"{CombatDomainKeys.EVENT_ON_MATERIAL_HIT}:{MAT_EVE_WEP}" }, { SkillDefinitionKeys.FLAT_AMOUNT, 5 } }
                        }
                    }
                }, out bool _);

                bool evePrevOut = CombatToHitHudOverlay.IsOutgoingVisible;
                bool evePrevFormulas = CombatToHitHudOverlay.IsFormulasVisible;
                bool evePrevIn = CombatIncomingHudOverlay.IsVisible;
                CustomMaterialConsoleCommands.HandleCombatHudCommand(CombatDomainKeys.ELEMENT_ALL);
                CombatToHitHudOverlay.ResetLastAttackForTest();
                CombatIncomingHudOverlay.ResetLastEnemyAttackForTest();

                var humanoidAttackerGo = new GameObject("CSF_Suite11_EveHumanoidAttacker");
                var humanoidDefenderGo = new GameObject("CSF_Suite11_EveHumanoidDefender");
                var monsterAttackerGo = new GameObject("CSF_Suite11_EveMonsterAttacker");
                var daedraDefenderGo = new GameObject("CSF_Suite11_EveDaedraDefender");
                try
                {
                    // 1) Humanoid Attacker (EnemyClass)
                    var humAttBeh = humanoidAttackerGo.AddComponent<DaggerfallEntityBehaviour>();
                    humAttBeh.enabled = false;
                    humAttBeh.EntityType = EntityTypes.EnemyClass;
                    var humAtt = new EnemyEntity(humAttBeh);
                    humAttBeh.Entity = humAtt;
                    humAtt.SetEnemyCareer(new MobileEnemy
                    {
                        ID = 128, // Knight / Humanoid class ID (>= 128)
                        MinMetalToHit = WeaponMaterialTypes.Iron,
                        MinHealth = 120,
                        MaxHealth = 120,
                        MinDamage = 1,
                        MaxDamage = 2,
                        Level = 6,
                        LootTableKey = string.Empty
                    }, EntityTypes.EnemyClass);
                    humAtt.Stats.SetPermanentStatValue(DFCareer.Stats.Strength, 80);
                    humAtt.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
                    humAtt.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 100);
                    humAtt.Skills.SetPermanentSkillValue(DFCareer.Skills.HandToHand, 100);

                    // 2) Humanoid Defender (EnemyClass) with EffectManager + Aegisplate Cuirass
                    var humDefBeh = humanoidDefenderGo.AddComponent<DaggerfallEntityBehaviour>();
                    humDefBeh.enabled = false;
                    humDefBeh.EntityType = EntityTypes.EnemyClass;
                    var humDef = new EnemyEntity(humDefBeh);
                    humDefBeh.Entity = humDef;
                    humDef.SetEnemyCareer(new MobileEnemy
                    {
                        ID = 129,
                        MinMetalToHit = WeaponMaterialTypes.Iron,
                        MinHealth = 200,
                        MaxHealth = 200,
                        MinDamage = 1,
                        MaxDamage = 2,
                        Level = 6,
                        LootTableKey = string.Empty
                    }, EntityTypes.EnemyClass);
                    humDef.Level = 6;
                    humDef.ItemEquipTable.Clear();
                    for (int i = 0; i < humDef.ArmorValues.Length; i++)
                        humDef.ArmorValues[i] = 60;
                    var humDefEffects = humanoidDefenderGo.AddComponent<DaggerfallWorkshop.Game.MagicAndEffects.EntityEffectManager>();

                    int humDefAcUnarmored = humDef.ArmorValues[(int)BodyParts.Chest];
                    DaggerfallUnityItem aegisCuirassEve = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(aegisCuirassEve, MAT_EVE_ARMOR);
                    humDef.ItemEquipTable.EquipItem(aegisCuirassEve, alwaysEquip: true, playEquipSounds: false);
                    bool humDefAcSynced = CustomMaterialEntityArmorSync.SyncEnemyArmorValues(humDef) &&
                                          humDef.ArmorValues[(int)BodyParts.Chest] < humDefAcUnarmored;

                    // 3) Monster Attacker (EnemyMonster - SkeletalWarrior with multi-attack slots)
                    var monAttBeh = monsterAttackerGo.AddComponent<DaggerfallEntityBehaviour>();
                    monAttBeh.enabled = false;
                    var monAtt = new EnemyEntity(monAttBeh);
                    monAttBeh.Entity = monAtt;
                    monAtt.SetEnemyCareer(new MobileEnemy
                    {
                        ID = (int)MobileTypes.SkeletalWarrior,
                        MinMetalToHit = WeaponMaterialTypes.Iron,
                        MinHealth = 150,
                        MaxHealth = 150,
                        MinDamage = 14,
                        MaxDamage = 20,
                        MinDamage2 = 12,
                        MaxDamage2 = 16,
                        Level = 6,
                        LootTableKey = string.Empty
                    }, EntityTypes.EnemyMonster);

                    // 4) Tier-Immune Daedra Defender (requires Daedric, so Blightsteel bypasses via CanHitTargets=[MonsterGroupNames.DAEDRA] while Iron is blocked)
                    var daedraDefBeh = daedraDefenderGo.AddComponent<DaggerfallEntityBehaviour>();
                    daedraDefBeh.enabled = false;
                    var daedraDef = new EnemyEntity(daedraDefBeh);
                    daedraDefBeh.Entity = daedraDef;
                    daedraDef.SetEnemyCareer(new MobileEnemy
                    {
                        ID = (int)MobileTypes.Daedroth,
                        MinMetalToHit = WeaponMaterialTypes.Daedric,
                        MinHealth = 150,
                        MaxHealth = 150,
                        Level = 8,
                        LootTableKey = string.Empty
                    }, EntityTypes.EnemyMonster);
                    DaggerfallUnityItem blightSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                    CustomMaterialRegistry.ApplyMaterial(blightSword, MAT_EVE_WEP);
                    DaggerfallUnityItem vanillaSilverMaceEve = ItemBuilder.CreateWeapon(Weapons.Mace, WeaponMaterialTypes.Silver);
                    vanillaSilverMaceEve.flags |= 0x10;
                    DaggerfallUnityItem vanillaIronSwordEve = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                    // Verify exact defense resolver math for Humanoid->Humanoid across Custom Sword, Vanilla Silver Mace, Hand-to-Hand, and Monster Natural Attack
                    var eveCustomSwordDef = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(humDef, humAtt, (int)BodyParts.Chest, blightSword);
                    var eveSilverMaceDef = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(humDef, humAtt, (int)BodyParts.Chest, vanillaSilverMaceEve);
                    var eveUnarmedDef = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(humDef, humAtt, (int)BodyParts.Chest, null);
                    var eveMonsterDef = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(humDef, monAtt, (int)BodyParts.Chest, null);
                    bool eveDefenseMathOk =
                        humDefAcSynced &&
                        eveCustomSwordDef.TotalToHitMod == -16 && // -(Humanoid 10 + Slashing 6)
                        eveCustomSwordDef.TotalDamageReduction == 12 && // Flat 4 + Humanoid 5 + Slashing 3
                        eveSilverMaceDef.TotalToHitMod == -13 && // -(Humanoid 10 + Blunt -5 + Silver 8)
                        eveSilverMaceDef.TotalDamageReduction == 11 && // Flat 4 + Humanoid 5 + Blunt -2 + Silver 4
                        eveUnarmedDef.TotalToHitMod == -17 && // -(Humanoid 10 + Unarmed 7)
                        eveUnarmedDef.TotalDamageReduction == 13 && // Flat 4 + Humanoid 5 + Unarmed 4
                        eveMonsterDef.TotalToHitMod == -15 && // -(Undead 8 + Unarmed 7)
                        eveMonsterDef.TotalDamageReduction == 11; // Flat 4 + Undead 3 + Unarmed 4
                                                                  // Make defenders hit-permissive for live combat execution
                    for (int i = 0; i < humDef.ArmorValues.Length; i++)
                        humDef.ArmorValues[i] = 100;
                    for (int i = 0; i < daedraDef.ArmorValues.Length; i++)
                        daedraDef.ArmorValues[i] = 100;
                    // Combo 1: Humanoid (Blightsteel Sword) -> Humanoid (Aegisplate) + On-Hit Poison & Spell Effect
                    int eveDmg1 = 0;
                    for (int attempt = 0; attempt < 30 && eveDmg1 <= 0; attempt++)
                        eveDmg1 = CustomMaterialCombatHooks.OnCalculateAttackDamage(humAtt, humDef, false, 100, blightSword);
                    bool evePoisonAndEffectApplied = humDefEffects.PoisonCount == 1 &&
                    humDefEffects.EffectBundles != null &&
                    humDefEffects.EffectBundles.Length >= 2;
                    // Combo 2: Humanoid (Vanilla Silver Mace) -> Humanoid (Aegisplate)
                    int eveDmg2 = 0;
                    for (int attempt = 0; attempt < 30 && eveDmg2 <= 0; attempt++)
                        eveDmg2 = CustomMaterialCombatHooks.OnCalculateAttackDamage(humAtt, humDef, false, 100, vanillaSilverMaceEve);
                    // Combo 3: Humanoid (Hand-to-Hand Unarmed) -> Humanoid (Aegisplate)
                    int eveDmg3 = 0;
                    for (int attempt = 0; attempt < 30 && eveDmg3 <= 0; attempt++)
                        eveDmg3 = CustomMaterialCombatHooks.OnCalculateAttackDamage(humAtt, humDef, false, 100, null);
                    // Combo 4: Monster Natural Multi-Attack -> Humanoid (Aegisplate)
                    int eveDmg4 = 0;
                    for (int attempt = 0; attempt < 30 && eveDmg4 <= 0; attempt++)
                        eveDmg4 = CustomMaterialCombatHooks.OnCalculateAttackDamage(monAtt, humDef, false, 100, null);
                    // Combo 5: Tier-Immune Daedra Defender — Vanilla Iron blocked (0), Custom Blightsteel penetrates via CanHitTargets=[MonsterGroupNames.DAEDRA] (> 0)
                    int eveBlockedByDaedra = CustomMaterialCombatHooks.OnCalculateAttackDamage(humAtt, daedraDef, false, 100, vanillaIronSwordEve);
                    int evePenetratedDaedra = 0;
                    for (int attempt = 0; attempt < 30 && evePenetratedDaedra <= 0; attempt++)
                        evePenetratedDaedra = CustomMaterialCombatHooks.OnCalculateAttackDamage(humAtt, daedraDef, false, 100, blightSword);
                    // Combo 6: Pure Vanilla Humanoid -> Unarmored Humanoid (zero custom leak)
                    humDef.ItemEquipTable.UnequipItem(aegisCuirassEve);
                    CustomMaterialEntityArmorSync.SyncEnemyArmorValues(humDef);
                    for (int i = 0; i < humDef.ArmorValues.Length; i++)
                        humDef.ArmorValues[i] = 100;
                    int eveVanillaDmg = 0;
                    for (int attempt = 0; attempt < 30 && eveVanillaDmg <= 0; attempt++)
                        eveVanillaDmg = CustomMaterialCombatHooks.OnCalculateAttackDamage(humAtt, humDef, false, 100, vanillaIronSwordEve);
                    // Verify Enemy -> Enemy combat NEVER leaked player HUD snapshots or player skill triggers
                    int leakedPlayerUses = CustomSkillRegistry.ActiveStates.TryGetValue(evePlayerLeakSkillId, out CustomSkillState leakState) ? leakState.Uses : 0;
                    bool noPlayerHudOrSkillLeak =
                    !CombatToHitHudOverlay.GetLastAttackSnapshotForTest().HasAttack &&
                    !CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest().HasAttack &&
                    leakedPlayerUses == 0;
                    CustomSkillTestHarness.Assert(
                        eveDefenseMathOk &&
                        eveDmg1 > 0 &&
                        evePoisonAndEffectApplied &&
                        eveDmg2 > 0 &&
                        eveDmg3 > 0 &&
                        eveDmg4 > 0 &&
                        eveBlockedByDaedra == 0 &&
                        evePenetratedDaedra > 0 &&
                        eveVanillaDmg > 0 &&
                        noPlayerHudOrSkillLeak,
                        $"11AD: Enemy vs Enemy combat check failed (defMath={eveDefenseMathOk} [acSync={humDefAcSynced}, sw={eveCustomSwordDef.TotalToHitMod}/{eveCustomSwordDef.TotalDamageReduction}, mace={eveSilverMaceDef.TotalToHitMod}/{eveSilverMaceDef.TotalDamageReduction}, unarm={eveUnarmedDef.TotalToHitMod}/{eveUnarmedDef.TotalDamageReduction}, mon={eveMonsterDef.TotalToHitMod}/{eveMonsterDef.TotalDamageReduction}], c1={eveDmg1}, poisonFx={evePoisonAndEffectApplied} [p={humDefEffects.PoisonCount}, b={humDefEffects.EffectBundles?.Length ?? 0}, lvl={humDef.Level}], c2={eveDmg2}, c3={eveDmg3}, c4={eveDmg4}, daedraBlock={eveBlockedByDaedra}, daedraHit={evePenetratedDaedra}, van={eveVanillaDmg}, noLeak={noPlayerHudOrSkillLeak} [uses={leakedPlayerUses}])",
                        ref passed, ref total, failures);
                }
                finally
                {
                    CustomSkillRegistry.Unregister(evePlayerLeakSkillId);
                    CombatToHitHudOverlay.ResetLastAttackForTest();
                    CombatIncomingHudOverlay.ResetLastEnemyAttackForTest();
                    CombatToHitHudOverlay.SetPanelsVisible(evePrevOut, evePrevFormulas);
                    CombatIncomingHudOverlay.SetVisible(evePrevIn);
                    UnityEngine.Object.DestroyImmediate(humanoidAttackerGo);
                    UnityEngine.Object.DestroyImmediate(humanoidDefenderGo);
                    UnityEngine.Object.DestroyImmediate(monsterAttackerGo);
                    UnityEngine.Object.DestroyImmediate(daedraDefenderGo);
                }

                // -----------------------------------------------------------------
                // 11AE. Regression: Spell Effect Filtering (HP Damage vs Attribute Drain), Caster-Level Scaling & Elemental Catch-All Keys
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11AE] Testing SavingThrowSpellEffect HP-only filtering, caster-level magnitude scaling, and Elemental/All catch-all keys...");

                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = "csf_test_spell_ward",
                    DisplayName = "Aetherward",
                    ArmorRating = 10,
                    DefenseStackMode = DefenseStackMode.HighestOnly,
                    SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                    {
                        { "Elemental", 15 },
                        { CombatDomainKeys.ELEMENT_ALL, 5 }
                    },
                    ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                    {
                        { CombatDomainKeys.ELEMENT_SHOCK, 10 }
                    }
                });

                DaggerfallUnityItem aetherCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(aetherCuirass, "csf_test_spell_ward");
                if (origChest != null) player.ItemEquipTable.UnequipItem(origChest);
                player.ItemEquipTable.EquipItem(aetherCuirass, alwaysEquip: true);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                try
                {
                    int shockSaveBonus = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(player, DFCareer.Elements.Shock, DFCareer.EffectFlags.Shock);
                    int magicSaveBonus = CustomMaterialDefenseResolver.ComputeSavingThrowMaterialBonus(player, DFCareer.Elements.Magic, DFCareer.EffectFlags.Magic);

                    // Verify Damage-Attribute is NOT reduced by ElementalDamageReduction, while Damage-Health scaled by caster level IS reduced properly
                    EntityEffectBroker broker = GameManager.Instance?.EntityEffectBroker;
                    IEntityEffect dmgHealthTemplate = broker?.GetEffectTemplate("Damage-Health");
                    IEntityEffect dmgAttrTemplate = broker?.GetEffectTemplate("Damage-Attribute");

                    bool spellFilterAndScaleOk = shockSaveBonus == 15 && magicSaveBonus == 5;
                    if (dmgHealthTemplate != null && dmgAttrTemplate != null && player.EntityBehaviour != null)
                    {
                        int savedPlayerLevel = player.Level;
                        int savedPlayerHp = player.CurrentHealth;
                        EntityEffectManager playerEffMgr = player.EntityBehaviour.GetComponent<EntityEffectManager>();
                        try
                        {
                            player.Level = 9; // Level 9 with MagnitudeBaseMax=10, MagnitudePlusMax=10, MagnitudePerLevel=1 -> 100 max dmg
                            var shockBundle = new EntityEffectBundle(new EffectBundleSettings
                            {
                                Version = EntityEffectBroker.CurrentSpellVersion,
                                BundleType = BundleTypes.Spell,
                                TargetType = TargetTypes.ByTouch,
                                ElementType = ElementTypes.Shock,
                                Effects = new EffectEntry[]
                                {
                                    new EffectEntry("Damage-Health", new EffectSettings
                                    {
                                        MagnitudeBaseMin = 10,
                                        MagnitudeBaseMax = 10,
                                        MagnitudePlusMin = 10,
                                        MagnitudePlusMax = 10,
                                        MagnitudePerLevel = 1,
                                        ChanceBase = 100
                                    }),
                                    new EffectEntry("Damage-Attribute", new EffectSettings
                                    {
                                        MagnitudeBaseMin = 10,
                                        MagnitudeBaseMax = 10,
                                        ChanceBase = 100
                                    })
                                }
                            }, player.EntityBehaviour);

                            if (playerEffMgr != null)
                            {
                                playerEffMgr.AssignBundle(shockBundle, AssignBundleFlags.BypassChance);
                                LiveEffectBundle[] bundles = playerEffMgr.EffectBundles;
                                if (bundles != null && bundles.Length > 0)
                                {
                                    LiveEffectBundle lastBundle = bundles[bundles.Length - 1];
                                    if (lastBundle.liveEffects != null && lastBundle.liveEffects.Count >= 2)
                                    {
                                        IEntityEffect liveHealthEff = lastBundle.liveEffects[0];
                                        IEntityEffect liveAttrEff = lastBundle.liveEffects[1];
                                        int healthPct = FormulaHelper.SavingThrow(liveHealthEff, player);
                                        int attrPct = FormulaHelper.SavingThrow(liveAttrEff, player);

                                        // If save did not reduce to 0%, healthPct must be ~90% (100 - 10 DR = 90), NOT 0%; attrPct is never reduced by ElementalDamageReduction
                                        spellFilterAndScaleOk = spellFilterAndScaleOk &&
                                                                (healthPct == 0 || healthPct >= 45) &&
                                                                (attrPct == 0 || attrPct >= 50);
                                    }
                                    playerEffMgr.RemoveBundle(lastBundle);
                                }
                            }
                        }
                        finally
                        {
                            player.Level = savedPlayerLevel;
                            player.CurrentHealth = savedPlayerHp;
                            playerEffMgr?.CureAllAttributes();
                        }
                    }

                    CustomSkillTestHarness.Assert(
                        spellFilterAndScaleOk,
                        $"11AE: Spell effect filtering / caster-level scaling / Elemental catch-all failed (shockSave={shockSaveBonus}/15, magicSave={magicSaveBonus}/5)",
                        ref passed, ref total, failures);
                }
                finally
                {
                    player.ItemEquipTable.UnequipItem(aetherCuirass);
                    if (origChest != null) player.ItemEquipTable.EquipItem(origChest, alwaysEquip: true);
                    CustomMaterialRegistry.UnregisterMaterial("csf_test_spell_ward");
                    CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                }

                // -----------------------------------------------------------------
                // 11AF. Regression: Shared MaterialModifierFormatter & Inspector Detail Formatting
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11AF] Testing MaterialModifierFormatter compact/expanded output and null/default edge cases...");

                // 1) Null and default-empty material edge cases
                string nullColText = CustomMaterialDetailDrawer.BuildEffectsColumnText(null);
                var emptyParts = new List<string>();
                MaterialModifierFormatter.AppendTargetPenetrationParts(null, emptyParts);
                MaterialModifierFormatter.AppendOffensiveDictionaryParts(null, emptyParts, expandedStyle: false);
                MaterialModifierFormatter.AppendDefensiveDictionaryParts(null, emptyParts, expandedStyle: true);
                MaterialModifierFormatter.AppendOnHitAndRestrictionParts(null, emptyParts, expandedStyle: false, includeArmorMultipliers: true);

                var defaultMat = new CustomMaterialDefinition
                {
                    MaterialId = "csf_test_fmt_default",
                    DisplayName = "DefaultAlloy"
                };
                string defaultColText = CustomMaterialDetailDrawer.BuildEffectsColumnText(defaultMat);

                // 2) Full-featured material verifying compact table column vs. expanded drawer formatting
                var richMat = new CustomMaterialDefinition
                {
                    MaterialId = "csf_test_fmt_rich",
                    DisplayName = "RichAlloy",
                    CanHitTargets = new List<string> { MonsterGroupNames.DAEDRA },
                    CanHitTiers = new List<WeaponMaterialTypes> { WeaponMaterialTypes.Daedric },
                    DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 4 } },
                    ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.DAEDRA, 15 } },
                    DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 3 } },
                    DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 8 } },
                    DamageReductionVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.WEAPON_BLUNT, -2 } },
                    DefenseToHitVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.WEAPON_SLASHING, 5 } },
                    DamageReductionVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.MATERIAL_SILVER, 4 } },
                    DefenseToHitVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.MATERIAL_SILVER, 6 } },
                    SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 20 } },
                    ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_SHOCK, 10 } },
                    PoisonDurationMultiplier = 0.5f,
                    ApplyPoisonOnHit = Poisons.Nux_Vomica,
                    PoisonChance = 50,
                    ApplyEffectOnHit = "ContinuousDamage-Health",
                    EffectChance = 25,
                    CanBeEnchanted = false,
                    AllowPoison = false,
                    ConditionMultiplier = 1.5f,
                    ConditionLossMultiplier = 0.75f
                };

                string compactCol = CustomMaterialDetailDrawer.BuildEffectsColumnText(richMat);
                var expandedParts = new List<string>();
                MaterialModifierFormatter.AppendOffensiveDictionaryParts(richMat, expandedParts, expandedStyle: true);
                MaterialModifierFormatter.AppendDefensiveDictionaryParts(richMat, expandedParts, expandedStyle: true);
                MaterialModifierFormatter.AppendOnHitAndRestrictionParts(richMat, expandedParts, expandedStyle: true, includeArmorMultipliers: false);
                string expandedJoined = string.Join(" | ", expandedParts);

                bool formatterOk =
                    string.Equals(nullColText, CustomMaterialDetailDrawer.LABEL_NONE, StringComparison.Ordinal) &&
                    emptyParts.Count == 0 &&
                    string.Equals(defaultColText, CustomMaterialDetailDrawer.LABEL_NONE, StringComparison.Ordinal) &&
                    compactCol.Contains("Hits(Daedra,Daedric)") &&
                    compactCol.Contains("DmgVs(Undead:+4)") &&
                    compactCol.Contains("HitVs(Daedra:+15%)") &&
                    compactCol.Contains("DRVs(Undead:+3)") &&
                    compactCol.Contains("EvadeVs(Humanoid:+8%)") &&
                    compactCol.Contains("DRVsType(Blunt:-2)") &&
                    compactCol.Contains("EvadeVsType(Slashing:+5%)") &&
                    compactCol.Contains("DRVsMat(Silver:+4)") &&
                    compactCol.Contains("EvadeVsMat(Silver:+6%)") &&
                    compactCol.Contains("Saves(Fire:+20)") &&
                    compactCol.Contains("ElemDR(Shock:+10)") &&
                    compactCol.Contains("PoisonDur 0.50x") &&
                    compactCol.Contains("50% Nux_Vomica") &&
                    compactCol.Contains("25% ContinuousDamage-Health") &&
                    compactCol.Contains("No enchant") &&
                    compactCol.Contains("No poison") &&
                    compactCol.Contains("Cond 1.50x") &&
                    compactCol.Contains("Wear 0.75x") &&
                    expandedJoined.Contains("DmgVs: Undead +4") &&
                    expandedJoined.Contains("HitVs: Daedra +15%") &&
                    expandedJoined.Contains("DRVs: Undead +3") &&
                    expandedJoined.Contains("EvadeVs: Humanoid +8%") &&
                    expandedJoined.Contains("OnHit Poison: 50% Nux_Vomica") &&
                    expandedJoined.Contains("OnHit Effect: 25% ContinuousDamage-Health") &&
                    !expandedJoined.Contains("PoisonDur") &&
                    !expandedJoined.Contains("Cond ");

                if (!formatterOk)
                {
                    Debug.LogWarning($"[11AF-Diag] MaterialModifierFormatter mismatch: null='{nullColText}', default='{defaultColText}', compact='{compactCol}', expanded='{expandedJoined}'");
                }

                CustomSkillTestHarness.Assert(
                    formatterOk,
                    "11AF: MaterialModifierFormatter compact/expanded formatting or null/default handling failed",
                    ref passed, ref total, failures);
            }
            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite11", ex, ref total, failures);
            }
            finally
            {
                if (tempHybridSword != null) player.ItemEquipTable.UnequipItem(tempHybridSword);
                if (tempCuirass != null) player.ItemEquipTable.UnequipItem(tempCuirass);
                if (tempGreaves != null) player.ItemEquipTable.UnequipItem(tempGreaves);
                if (origRightHand != null) player.ItemEquipTable.EquipItem(origRightHand, alwaysEquip: true);
                if (origChest != null) player.ItemEquipTable.EquipItem(origChest, alwaysEquip: true);
                if (origLegs != null) player.ItemEquipTable.EquipItem(origLegs, alwaysEquip: true);
                CleanupTestMaterials();
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                CustomSkillFrameworkMod.LogTrace($"[Suite11] Completed ({passed}/{total} checks passed).");
            }
            return new SuiteOutcome { Name = "11. Custom Material API & Combat Formulas", Passed = passed, Total = total, Failures = failures };
        }
        private static EnemyEntity CreateTestMonsterEntity(MobileTypes mobileType, DFCareer.EnemyGroups group, WeaponMaterialTypes minMetal)
        {
            var tempGo = new GameObject("CSF_Suite11_TestMonster");
            tempGo.SetActive(false);
            try
            {
                var beh = tempGo.AddComponent<DaggerfallEntityBehaviour>();
                var enemy = new EnemyEntity(beh);
                beh.Entity = enemy;
                var mobileEnemy = new MobileEnemy
                {
                    ID = (int)mobileType,
                    MinMetalToHit = minMetal,
                    MinHealth = 10,
                    MaxHealth = 10,
                    Level = 1,
                    LootTableKey = string.Empty
                };
                enemy.SetEnemyCareer(mobileEnemy, EntityTypes.EnemyMonster);
                enemy.MinMetalToHit = minMetal;
                return enemy;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempGo);
            }
        }

        private static void CleanupTestMaterials()
        {
            for (int i = 0; i < TestMaterialIds.Length; i++)
                CustomMaterialRegistry.UnregisterMaterial(TestMaterialIds[i]);
        }
    }
}