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
using DaggerfallWorkshop.Game.UserInterfaceWindows;


namespace CustomSkillFramework
{
    internal static class Suite11_MaterialApiTests
    {
        private static readonly string[] TestMaterialIds =
        {
            "csf_test_daedrabane",
            "csf_test_wardplate",
            "csf_test_brittle",
            "csf_test_indestructible",
            "csf_test_nullenchant",
            "csf_test_hybrid_isolation",
            "csf_test_invalid_low",
            "csf_test_fallback_save",
            "csf_test_loot_only",
            "csf_test_shop_only",
            "csf_test_enemy_armor",
            "csf_test_unrepairable",
            "csf_test_crossmod_tag",
            "csf_test_schema_roundtrip",
            "csf_test_weapontype_vuln",
            "csf_test_custom_attacker_wep",
            "csf_test_visual_plate_scale",
            "csf_test_visual_chain_auto",
            "csf_test_visual_leather_auto",
            "csf_test_onhit_fx",
            "csf_test_armor_ench_art",
            "csf_test_reapply_a",
            "csf_test_reapply_b",
            "csf_test_aliases_all"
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

                CustomSkillTestHarness.SendModMessageSync("RegisterMaterial", new Dictionary<string, object>
                {
                    { "MaterialId", "csf_test_invalid_low" },
                    { "MaterialValue", 5 },
                    { "DisplayName", "Invalid Low" }
                }, out bool invalidLowOk);
                CustomSkillTestHarness.Assert(!invalidLowOk,
                    "11A: RegisterMaterial should reject MaterialValue < 10 (vanilla 0..9 reserved)", ref passed, ref total, failures);

                CustomSkillTestHarness.SendModMessageSync("RegisterMaterial", new Dictionary<string, object>
                {
                    { "MaterialId", "csf_test_daedrabane" },
                    { "DisplayName", "Daedrabane" },
                    { "EquivalentTier", WeaponMaterialTypes.Silver },
                    { "DamageModifier", 4 },
                    { "WeaponEnchantmentMultiplier", 0.75f }
                }, out bool regOk);

                CustomMaterialDefinition def = CustomMaterialRegistry.GetById("csf_test_daedrabane");
                int expectedHash = CustomMaterialRegistry.ComputeDeterministicMaterialValue("csf_test_daedrabane");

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

                CustomSkillTestHarness.SendModMessageSync("UpdateMaterial", new Dictionary<string, object>
                {
                    { "MaterialId", "csf_test_daedrabane" },
                    { "DamageModifier", 6 },
                    { "TooltipDescription", "Bane of Oblivion." }
                }, out bool updateOk);

                CustomSkillTestHarness.SendModMessageSync("GetMaterial", "csf_test_daedrabane", out Dictionary<string, object> queriedMat);
                CustomSkillTestHarness.SendModMessageSync("GetRegisteredMaterials", null, out List<Dictionary<string, object>> allMats);

                CustomSkillTestHarness.Assert(updateOk && queriedMat != null && Convert.ToInt32(queriedMat["DamageModifier"]) == 6,
                    "11B: UpdateMaterial / GetMaterial failed to reflect updated DamageModifier=6", ref passed, ref total, failures);

                CustomSkillTestHarness.Assert(allMats != null && allMats.Exists(m => string.Equals(m["MaterialId"] as string, "csf_test_daedrabane", StringComparison.OrdinalIgnoreCase)),
                    "11B: GetRegisteredMaterials did not contain csf_test_daedrabane", ref passed, ref total, failures);

                CustomSkillTestHarness.SendModMessageSync("UnregisterMaterial", "csf_test_daedrabane", out bool unregOk);
                CustomSkillTestHarness.Assert(unregOk && CustomMaterialRegistry.GetById("csf_test_daedrabane") == null,
                    "11B: UnregisterMaterial failed to remove csf_test_daedrabane", ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 11C. Idempotent ApplyMaterial & Baseline Stat Scaling
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11C] Testing idempotent ApplyMaterial and baseline item multipliers...");

                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = "csf_test_daedrabane",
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

                CustomSkillTestHarness.SendModMessageSync("ApplyMaterial", new Dictionary<string, object>
                {
                    { "Item", sword },
                    { "MaterialId", "csf_test_daedrabane" }
                }, out bool apply1Ok);
                bool apply2Ok = CustomMaterialRegistry.ApplyMaterial(sword, "csf_test_daedrabane");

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
                    MaterialId = "csf_test_daedrabane",
                    DisplayName = "Daedrabane",
                    EquivalentTier = WeaponMaterialTypes.Silver
                };

                bool blockedByTier = !CustomMaterialTargetResolver.CanMaterialHitTarget(silverEquiv, dummyDaedra);
                silverEquiv.CanHitTargets.Add("Daedra");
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
                    MaterialId = "csf_test_daedrabane",
                    DisplayName = "Daedrabane",
                    EquivalentTier = WeaponMaterialTypes.Daedric,
                    DamageModifier = 5,
                    ToHitModifier = 25,
                    AllowPoison = false,
                    DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Daedra", 8 }, { "Daedroth", 4 } },
                    ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Daedra", 15 } }
                };
                CustomMaterialRegistry.RegisterMaterial(offMat);
                int dmgBonus = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(offMat.DamageVsTarget, dummyDaedra);
                int hitBonus = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(offMat.ToHitVsTarget, dummyDaedra);
                DaggerfallUnityItem poisonedSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                poisonedSword.poisonType = (Poisons)1;
                CustomMaterialRegistry.ApplyMaterial(poisonedSword, "csf_test_daedrabane");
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
                    MaterialId = "csf_test_wardplate",
                    DisplayName = "Wardplate",
                    ArmorRating = 12,
                    FlatDamageReduction = 3,
                    DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Undead", 4 } },
                    DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Undead", 10 } },
                    SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Fire", 30 }, { "Poison", 20 } },
                    ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Fire", 10 } },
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
                CustomMaterialRegistry.ApplyMaterial(tempCuirass, "csf_test_wardplate");
                player.ItemEquipTable.EquipItem(tempCuirass, alwaysEquip: true);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                int equippedChestAc = player.ArmorValues[(int)BodyParts.Chest];
                int eqCount = 0;
                CustomSkillTestHarness.SendModMessageSync("GetEquippedCustomMaterials", null, out Dictionary<string, int> equippedCounts);
                bool hasWardplateCount = equippedCounts != null && equippedCounts.TryGetValue("csf_test_wardplate", out eqCount) && eqCount == 1;
                CustomSkillTestHarness.Assert(equipFired && equippedChestAc < unarmoredChestAc && hasWardplateCount,
                $"11F: Equip sync failed (equipFired={equipFired}, ac={unarmoredChestAc}->{equippedChestAc}, count={eqCount})",
                ref passed, ref total, failures);
                // -----------------------------------------------------------------
                // 11G. Multi-Piece Defensive Stacking, MaxStackBonus, Saving Throws & Elemental DR
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11G] Testing PerPiece vs HighestOnly stacking, MaxStackBonus, SavingThrows, and ElementalDR...");
                tempGreaves = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Greaves, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(tempGreaves, "csf_test_wardplate");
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
                    MaterialId = "csf_test_nullenchant",
                    DisplayName = "Nullstone",
                    WeaponEnchantmentMultiplier = 2.0f,
                    CanBeEnchanted = false
                });
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = "csf_test_brittle",
                    DisplayName = "Brittle",
                    WeaponEnchantmentMultiplier = 1.0f,
                    ConditionLossMultiplier = 3.0f,
                    RepairCostMultiplier = 2.5f
                });
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = "csf_test_indestructible",
                    DisplayName = "Eternal",
                    ConditionLossMultiplier = 0.0f
                });
                DaggerfallUnityItem brittleSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                int baseEnchPts = brittleSword.ItemTemplate.enchantmentPoints;
                CustomMaterialRegistry.ApplyMaterial(brittleSword, "csf_test_brittle");
                DaggerfallUnityItem nullEnchSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(nullEnchSword, "csf_test_nullenchant");
                DaggerfallUnityItem eternalSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(eternalSword, "csf_test_indestructible");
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
                    MaterialId = "csf_test_hybrid_isolation",
                    DisplayName = "HybridTest",
                    DamageModifier = 5,
                    ArmorRating = 15,
                    FlatDamageReduction = 6,
                    DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Undead", 8 } },
                    DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Undead", 12 } },
                    SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Fire", 25 } },
                    ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Fire", 10 } },
                    PoisonDurationMultiplier = 0.5f,
                    DefenseStackMode = DefenseStackMode.PerPiece
                };
                CustomMaterialRegistry.RegisterMaterial(hybridMat);

                if (origRightHand != null) player.ItemEquipTable.UnequipItem(origRightHand);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                int acBeforeHybridWeapon = player.ArmorValues[(int)BodyParts.Chest];

                tempHybridSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(tempHybridSword, "csf_test_hybrid_isolation");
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
                    MaterialId = "csf_test_fallback_save",
                    DisplayName = "Voidforged",
                    TooltipDescription = "Forged beyond Mundus.",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    DamageModifier = 7,
                    ArmorRating = 9,
                    FlatDamageReduction = 2
                });
                int savedMatValue = CustomMaterialRegistry.GetById("csf_test_fallback_save").MaterialValue;
                var exportedBlob = saveHandler.GetSaveData() as CustomSkillSaveDataBlob;

                // Simulate mod removal by unregistering the material, then restoring the save blob
                CustomMaterialRegistry.UnregisterMaterial("csf_test_fallback_save");
                saveHandler.RestoreSaveData(exportedBlob);

                CustomMaterialDefinition restoredFallback = CustomMaterialRegistry.GetById("csf_test_fallback_save");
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
                    MaterialId = "csf_test_fallback_save",
                    DisplayName = "Voidforged Live",
                    DamageModifier = 11
                });
                CustomMaterialDefinition liveAfterFallback = CustomMaterialRegistry.GetById("csf_test_fallback_save");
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
                    MaterialId = "csf_test_loot_only",
                    DisplayName = "Lootsteel",
                    AllowLoot = true,
                    AllowShops = false,
                    DropWeight = 5.0f,
                    MinPlayerLevel = 5,
                    TargetWeaponTags = new List<string> { "Longsword" }
                });
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = "csf_test_shop_only",
                    DisplayName = "Shopgold",
                    AllowLoot = false,
                    AllowShops = true,
                    DropWeight = 5.0f,
                    MinPlayerLevel = 1
                });

                var lootPoolLow = CustomMaterialLootHook.GetEligibleMaterials(forShop: false, playerLevel: 1);
                var lootPoolHigh = CustomMaterialLootHook.GetEligibleMaterials(forShop: false, playerLevel: 5);
                var shopPool = CustomMaterialLootHook.GetEligibleMaterials(forShop: true, playerLevel: 10);

                bool levelGateWorks = !lootPoolLow.Exists(m => m.MaterialId == "csf_test_loot_only") &&
                                      lootPoolHigh.Exists(m => m.MaterialId == "csf_test_loot_only") &&
                                      !lootPoolHigh.Exists(m => m.MaterialId == "csf_test_shop_only");
                bool shopGateWorks = shopPool.Exists(m => m.MaterialId == "csf_test_shop_only") &&
                                     !shopPool.Exists(m => m.MaterialId == "csf_test_loot_only");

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
                    CustomMaterialRegistry.GetMaterialForItem(tagMatchSword)?.MaterialId == "csf_test_loot_only" &&
                    CustomMaterialRegistry.GetMaterialForItem(tagMissAxe) == null,
                    $"11L: Loot/Shop eligibility or TargetWeaponTags mismatch (levelGate={levelGateWorks}, shopGate={shopGateWorks}, converted={lootConverted}, swordMat={CustomMaterialRegistry.GetMaterialForItem(tagMatchSword)?.MaterialId}, axeMat={CustomMaterialRegistry.GetMaterialForItem(tagMissAxe)?.MaterialId})",
                    ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 11M. Enemy Custom Material Armor Rating Sync
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11M] Testing CustomMaterialEntityArmorSync on EnemyEntity...");
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = "csf_test_enemy_armor",
                    DisplayName = "Dreadplate",
                    ArmorRating = 15
                });
                var testEnemy = CreateTestMonsterEntity(MobileTypes.SkeletalWarrior, DFCareer.EnemyGroups.Undead, WeaponMaterialTypes.Iron);
                int enemyAcBefore = testEnemy.ArmorValues[(int)BodyParts.Chest];
                DaggerfallUnityItem enemyCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(enemyCuirass, "csf_test_enemy_armor");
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
                    CustomMaterialExporter.BuildMaterialTooltipSummary(CustomMaterialRegistry.GetById("csf_test_enemy_armor")) != null,
                    "11N: Trade window hover tracker attachment and material tooltip summary failed",
                    ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 11O. Unrepairable Materials (CanBeRepaired = false & UnrepairableMessage)
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11O] Testing CanBeRepaired=false and UnrepairableMessage...");
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = "csf_test_unrepairable",
                    DisplayName = "Glassshard",
                    CanBeRepaired = false,
                    UnrepairableMessage = "Glassshard weapons shatter if hammered on an anvil."
                });
                CustomMaterialDefinition unrepMat = CustomMaterialRegistry.GetById("csf_test_unrepairable");
                DaggerfallUnityItem unrepBlade = ItemBuilder.CreateWeapon(Weapons.Shortsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(unrepBlade, "csf_test_unrepairable");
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
                    MaterialId = "csf_test_crossmod_tag",
                    DisplayName = "Hallowed",
                    EquivalentTier = WeaponMaterialTypes.Silver,
                    DamageModifier = 6,
                    CanHitTargets = new List<string> { "Daedra" },
                    Tags = new List<string> { "holy_alloy", "undead_bane" }
                });

                CustomSkillTestHarness.SendModMessageSync("CreateCustomMaterialItem", new Dictionary<string, object>
                {
                    { "ItemGroup", ItemGroups.Weapons },
                    { "TemplateIndex", (int)Weapons.Longsword },
                    { "MaterialId", "csf_test_crossmod_tag" }
                }, out DaggerfallUnityItem createdViaMsg);

                CustomSkillTestHarness.SendModMessageSync("GetItemMaterial", createdViaMsg, out Dictionary<string, object> queriedItemMat);

                CustomSkillTestHarness.SendModMessageSync("GetMaterialsByTag", "holy_alloy", out List<Dictionary<string, object>> taggedMats);

                CustomSkillTestHarness.SendModMessageSync("HasMaterial", createdViaMsg, out bool hasMatByItem);

                CustomSkillTestHarness.SendModMessageSync("CanMaterialHitTarget", new Dictionary<string, object>
                {
                    { "Item", createdViaMsg },
                    { "Target", dummyDaedra }
                }, out bool canHitDaedraViaMsg);

                CustomSkillTestHarness.Assert(
                    createdViaMsg != null &&
                    queriedItemMat != null &&
                    string.Equals(queriedItemMat["MaterialId"] as string, "csf_test_crossmod_tag", StringComparison.OrdinalIgnoreCase) &&
                    taggedMats != null && taggedMats.Count == 1 &&
                    hasMatByItem && canHitDaedraViaMsg,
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
                    MaterialId = "csf_test_enemy_armor",
                    DisplayName = "Astral Steel",
                    ArmorRating = 14
                });
                CustomMaterialDefinition astralDef = CustomMaterialRegistry.GetById("csf_test_enemy_armor");
                DaggerfallUnityItem astralCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(astralCuirass, "csf_test_enemy_armor");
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
                CustomMaterialRegistry.ApplyMaterial(tempCuirass, "csf_test_enemy_armor");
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
                CustomSkillTestHarness.SendModMessageSync("RegisterMaterial", new Dictionary<string, object>
                {
                    { "MaterialId", "csf_test_schema_roundtrip" },
                    { "DisplayName", "SchemaAlloy" },
                    { "CanBeRepaired", false },
                    { "UnrepairableMessage", "Cannot hammer SchemaAlloy." },
                    { "DamageVsGroup", new Dictionary<string, int> { { "Undead", 9 } } },
                    { "Tags", new List<string> { "schema_tag" } }
                }, out bool schemaRegOk);

                CustomSkillTestHarness.SendModMessageSync("UpdateMaterial", new Dictionary<string, object>
                {
                    { "MaterialId", "csf_test_schema_roundtrip" },
                    { "DisplayName", "" }, // RequireNonEmptyString must preserve "SchemaAlloy"
                    { "PoisonChance", 250 }, // MaxInt=100 must clamp to 100
                    { "ValueMultiplier", -5.0f } // MinFloat=0.0001f must clamp to 0.0001f
                }, out bool schemaUpdOk);

                CustomSkillTestHarness.SendModMessageSync("GetMaterial", "csf_test_schema_roundtrip", out Dictionary<string, object> schemaExported);

                var schemaSave = new CustomSkillSaveData();
                object schemaBlob = schemaSave.GetSaveData();
                CustomMaterialRegistry.UnregisterMaterial("csf_test_schema_roundtrip");
                schemaSave.RestoreSaveData(schemaBlob);
                CustomMaterialDefinition schemaRestored = CustomMaterialRegistry.GetById("csf_test_schema_roundtrip");

                Dictionary<string, object> directExport = CustomMaterialExporter.ExportMaterialDictionary(schemaRestored);
                var exportedDmgVsTarget = schemaExported != null && schemaExported.TryGetValue("DamageVsTarget", out object dmgObj)
                    ? dmgObj as Dictionary<string, int>
                    : null;
                CustomSkillTestHarness.Assert(
                    schemaRegOk && schemaUpdOk &&
                    schemaExported != null &&
                    directExport != null &&
                    exportedDmgVsTarget != null &&
                    exportedDmgVsTarget.TryGetValue("Undead", out int aliasUndeadDmg) && aliasUndeadDmg == 9 &&
                    string.Equals(schemaExported["DisplayName"] as string, "SchemaAlloy", StringComparison.Ordinal) &&
                    Convert.ToInt32(schemaExported["PoisonChance"]) == 100 &&
                    Mathf.Approximately(Convert.ToSingle(schemaExported["ValueMultiplier"]), 0.0001f) &&
                    schemaRestored != null &&
                    schemaRestored.IsFallback &&
                    !schemaRestored.CanBeRepaired &&
                    string.Equals(schemaRestored.UnrepairableMessage, "Cannot hammer SchemaAlloy.", StringComparison.Ordinal),
                    $"11T: DefinitionFieldMapper round-trip failed (reg={schemaRegOk}, upd={schemaUpdOk}, name='{schemaExported?["DisplayName"]}', poison={schemaExported?["PoisonChance"]}, unrepMsg='{schemaRestored?.UnrepairableMessage}')",
                    ref passed, ref total, failures);

                // -----------------------------------------------------------------
                // 11U. Weapon-Type & Weapon-Material Defense Modifiers (Specific -> General & Vanilla Safety)
                // -----------------------------------------------------------------
                CustomSkillFrameworkMod.LogTrace("[Suite11][11U] Testing DamageReductionVsWeaponType, DefenseToHitVsWeaponType, VsMaterial, and vanilla parity...");
                CustomSkillTestHarness.SendModMessageSync("RegisterMaterial", new Dictionary<string, object>
                {
                    { "MaterialId", "csf_test_weapontype_vuln" },
                    { "DisplayName", "Crystalglass" },
                    { "ArmorRating", 10 },
                    { "DamageReductionVsWeaponType", new Dictionary<string, int>
                        {
                            { "Warhammer", -6 }, // Tier 1: overrides Blunt (-3)
                            { "Polearm", -4 },   // Tier 1: custom damage tag
                            { "Blunt", -3 },     // Tier 2: martial type
                            { "Piercing", -1 },  // Tier 2: martial type
                            { "Ranged", 2 },     // Tier 3: broad delivery (applies to Piercing only if Tier 2 absent)
                            { "Edged", 1 }       // Tier 3: broad vanilla !isBluntWeapon (applies to Slashing here)
                        }
                    },
                    { "DefenseToHitVsWeaponType", new Dictionary<string, int>
                        {
                            { "Warhammer", -15 },
                            { "Blunt", -5 },
                            { "Unarmed", 8 }
                        }
                    },
                    { "DamageReductionVsMaterial", new Dictionary<string, int>
                        {
                            { "Silver", -2 },
                            { "csf_test_custom_attacker_wep", -5 }
                        }
                    },
                    { "DefenseToHitVsMaterial", new Dictionary<string, int>
                        {
                            { "Daedric", 10 }
                        }
                    }
                }, out bool wtRegOk);

                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = "csf_test_custom_attacker_wep",
                    DisplayName = "Voidglass",
                    EquivalentTier = WeaponMaterialTypes.Silver, // Must NOT trigger "Silver" in VsMaterial
                    CustomProperties = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
                    {
                        { "DamageTags", new List<string> { "Polearm" } }
                    }
                });

                tempCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(tempCuirass, "csf_test_weapontype_vuln");
                player.ItemEquipTable.EquipItem(tempCuirass, alwaysEquip: true);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                DaggerfallUnityItem ironWarhammer = ItemBuilder.CreateWeapon(Weapons.Warhammer, WeaponMaterialTypes.Iron);
                DaggerfallUnityItem silverMace = ItemBuilder.CreateWeapon(Weapons.Mace, WeaponMaterialTypes.Silver);
                DaggerfallUnityItem ironLongsword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                DaggerfallUnityItem daedricBow = ItemBuilder.CreateWeapon(Weapons.Long_Bow, WeaponMaterialTypes.Daedric);
                DaggerfallUnityItem customPolearm = ItemBuilder.CreateWeapon(Weapons.Staff, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(customPolearm, "csf_test_custom_attacker_wep");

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

                // 6) Unarmed (weapon == null) matches "Unarmed" (+8 evade -> -8 hit mod) and does NOT fall back to "Blunt" (DR == 0)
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

                // 1) Multi-value list containing unknown "Scale" + valid "Plate", plus pinned ArmorVariant=2 and WeaponTintColor
                CustomSkillTestHarness.SendModMessageSync("RegisterMaterial", new Dictionary<string, object>
                {
                    { "MaterialId", "csf_test_visual_plate_scale" },
                    { "DisplayName", "Scaleplate" },
                    { "ArmorRating", 2 }, // Low AR would default to Leather if "Scale" falsely triggered Leather fallback
                    { "VisualArmorTypes", "Scale, Plate" },
                    { "ArmorVariant", 2 },
                    { "VisualMetalType", MetalTypes.Orcish },
                    { "WeaponTintColor", "#40E0D0" },
                    { "ItemTintColor", "#40E0D0" }
                }, out bool visPlateRegOk);


                // 2) Auto-defaults matching vanilla DFU ArmorRating thresholds (Chain 4..6, Leather < 4)
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = "csf_test_visual_chain_auto",
                    DisplayName = "AutoChain",
                    ArmorRating = 6
                });
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = "csf_test_visual_leather_auto",
                    DisplayName = "AutoLeather",
                    ArmorRating = 3
                });

                CustomSkillTestHarness.SendModMessageSync("CreateCustomMaterialItem", new Dictionary<string, object>
                {
                    { "ItemGroup", ItemGroups.Armor },
                    { "TemplateIndex", (int)Armor.Cuirass },
                    { "MaterialId", "csf_test_visual_plate_scale" }
                }, out DaggerfallUnityItem scalePlateCuirass);

                CustomSkillTestHarness.SendModMessageSync("CreateCustomMaterialItem", new Dictionary<string, object>
                {
                    { "ItemGroup", ItemGroups.Armor },
                    { "TemplateIndex", (int)Armor.Cuirass },
                    { "MaterialId", "csf_test_visual_chain_auto" }
                }, out DaggerfallUnityItem autoChainCuirass);

                CustomSkillTestHarness.SendModMessageSync("CreateCustomMaterialItem", new Dictionary<string, object>
                {
                    { "ItemGroup", ItemGroups.Armor },
                    { "TemplateIndex", (int)Armor.Cuirass },
                    { "MaterialId", "csf_test_visual_leather_auto" }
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
                CustomMaterialRegistry.ApplyMaterial(visSword, "csf_test_visual_plate_scale");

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
                    VisualArmorTypes = new List<string> { "Plate" },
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
                CustomMaterialRegistry.ApplyMaterial(tintedTowerShield, "csf_test_visual_plate_scale");
                ImageData shieldImg1 = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(tintedTowerShield);
                DaggerfallUnityItem tintedTowerShield2 = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Tower_Shield, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(tintedTowerShield2, "csf_test_visual_plate_scale");
                ImageData shieldImg2 = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(tintedTowerShield2);
                bool shieldMetalOnlyAndCached = shieldImg1.texture != null &&
                                                shieldImg1.texture.isReadable &&
                                                ReferenceEquals(shieldImg1.texture, shieldImg2.texture);

                // Ensure csf_test_visual_plate_scale is eligible for both armor and weapon shelves
                CustomMaterialRegistry.UpdateMaterialFromDictionary(new Dictionary<string, object>
                {
                    { "MaterialId", "csf_test_visual_plate_scale" },
                    { "DamageModifier", 2 }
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
                    CustomMaterialRegistry.ApplyMaterial(customSamplePiece, "csf_test_visual_plate_scale");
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
                    CustomMaterialRegistry.ApplyMaterial(customSampleWep, "csf_test_visual_plate_scale");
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
                                    { "MaterialId", "csf_test_visual_plate_scale" },
                                    { "ArmorVariant", v }
                                });

                                DaggerfallUnityItem customPiece = ItemBuilder.CreateArmor(g, r, armorSlot, ArmorMaterialTypes.Iron, v);
                                int expectedSlotArchive = customPiece.PlayerTextureArchive;
                                CustomMaterialRegistry.ApplyMaterial(customPiece, "csf_test_visual_plate_scale");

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
                    CustomMaterialRegistry.ApplyMaterial(customWep, "csf_test_visual_plate_scale");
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
                    MaterialId = "csf_test_onhit_fx",
                    DisplayName = "Venomhex",
                    EquivalentTier = WeaponMaterialTypes.Daedric,
                    DamageModifier = 5,
                    ToHitModifier = 100,
                    DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Undead", 6 } },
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
                CustomSkillTestHarness.SendModMessageSync("RegisterSkill", new Dictionary<string, object>
                {
                    { "SkillId", matEventSkillId },
                    { "DisplayName", "CSF SelfTest Material Event Listener" },
                    { "GoverningStat", "Intelligence" },
                    {
                        "Triggers", new List<Dictionary<string, object>>
                        {
                            new Dictionary<string, object> { { "EventKey", "OnMaterialHit" }, { "FlatAmount", 2 } },
                            new Dictionary<string, object> { { "EventKey", "OnMaterialHit:csf_test_onhit_fx" }, { "FlatAmount", 3 } },
                            new Dictionary<string, object> { { "EventKey", "OnMaterialKill" }, { "FlatAmount", 4 } },
                            new Dictionary<string, object> { { "EventKey", "OnMaterialKill:csf_test_onhit_fx" }, { "FlatAmount", 5 } }
                        }
                    }
                }, out bool matListenerRegOk);

                DaggerfallUnityItem venomHexSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(venomHexSword, "csf_test_onhit_fx");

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
                        SkillEventTriggerSystem.FireEvent("OnMaterialKill", 1);
                        SkillEventTriggerSystem.FireEvent($"OnMaterialKill:{recordedKillMat}", 1);
                    }
                    int usesAfterKill = CustomSkillRegistry.ActiveStates.TryGetValue(matEventSkillId, out CustomSkillState killState) ? killState.Uses : 0;

                    // Verify 0% chance suppresses on-hit poison & spell effects
                    CustomMaterialDefinition fxDef = CustomMaterialRegistry.GetById("csf_test_onhit_fx");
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
                        string.Equals(recordedKillMat, "csf_test_onhit_fx", StringComparison.Ordinal) &&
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

                CustomSkillTestHarness.SendModMessageSync("RegisterMaterial", new Dictionary<string, object>
                {
                    { "MaterialId", "csf_test_armor_ench_art" },
                    { "DisplayName", "Aegisite" },
                    { "ArmorRating", 16 },
                    { "WeaponEnchantmentMultiplier", 0.25f },
                    { "ArmorEnchantmentMultiplier", 1.5f },
                    { "SavingThrowModifiers", new Dictionary<string, int> { { "Fire", 100 }, { "Poison", -100 } } },
                    { "PoisonDurationMultiplier", 0.5f },
                    { "VisualMetalType", MetalTypes.Ebony }
                }, out bool aegisRegOk);

                DaggerfallUnityItem aegisCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                int baseArmorEnchPts = aegisCuirass.ItemTemplate.enchantmentPoints;
                CustomMaterialRegistry.ApplyMaterial(aegisCuirass, "csf_test_armor_ench_art");
                int scaledArmorEnchPower = FormulaHelper.GetItemEnchantmentPower(aegisCuirass);
                int expectedArmorEnchPower = baseArmorEnchPts + Mathf.FloorToInt(baseArmorEnchPts * 1.5f);

                // Artifact armor halves ArmorRating (16 / 2 = 8 -> 8 * 5 = 40 AC bonus; DFU artifactMask = 0x800)
                DaggerfallUnityItem artifactCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                artifactCuirass.flags |= 0x800;
                CustomMaterialRegistry.ApplyMaterial(artifactCuirass, "csf_test_armor_ench_art");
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
                    MaterialId = "csf_test_reapply_a",
                    DisplayName = "FirstAlloy",
                    ValueMultiplier = 2.0f,
                    WeightMultiplier = 0.5f,
                    ConditionMultiplier = 2.0f
                });
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = "csf_test_reapply_b",
                    DisplayName = "SecondAlloy",
                    ValueMultiplier = 3.0f,
                    WeightMultiplier = 0.25f,
                    ConditionMultiplier = 1.5f
                });
                DaggerfallUnityItem swapSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                int rawSwordPrice = swapSword.ItemTemplate.basePrice;
                float rawSwordWeight = swapSword.ItemTemplate.baseWeight;
                int rawSwordHp = swapSword.ItemTemplate.hitPoints;
                CustomMaterialRegistry.ApplyMaterial(swapSword, "csf_test_reapply_a");
                CustomMaterialRegistry.ApplyMaterial(swapSword, "csf_test_reapply_b");
                bool swapNonCompoundingOk =
                string.Equals(swapSword.LongName, "SecondAlloy Longsword", StringComparison.Ordinal) &&
                swapSword.value == Mathf.Max(1, Mathf.RoundToInt(rawSwordPrice * 3.0f)) &&
                Mathf.Approximately(swapSword.weightInKg, Mathf.Max(0.01f, rawSwordWeight * 0.25f)) &&
                swapSword.maxCondition == Mathf.Max(1, Mathf.RoundToInt(rawSwordHp * 1.5f));
                // CreateCustomMaterialItem stackable Count vs non-stackable clamping
                CustomSkillTestHarness.SendModMessageSync("CreateCustomMaterialItem", new Dictionary<string, object>
{
{ "ItemGroup", ItemGroups.Weapons },
{ "TemplateIndex", (int)Weapons.Arrow },
{ "MaterialId", "csf_test_reapply_b" },
{ "Count", 25 }
}, out DaggerfallUnityItem customArrows);
                CustomSkillTestHarness.SendModMessageSync("CreateCustomMaterialItem", new Dictionary<string, object>
{
{ "ItemGroup", ItemGroups.Weapons },
{ "TemplateIndex", (int)Weapons.Longsword },
{ "MaterialId", "csf_test_reapply_b" },
{ "Count", 25 }
}, out DaggerfallUnityItem singleLongsword);
                bool stackCountOk = customArrows != null && customArrows.stackCount == 25 &&
                singleLongsword != null && singleLongsword.stackCount == 1;
                // All remaining schema AliasKeys + comma-separated ArmorVariants string
                CustomSkillTestHarness.SendModMessageSync("RegisterMaterial", new Dictionary<string, object>
{
{ "MaterialId", "csf_test_aliases_all" },
{ "DisplayName", "AliasAlloy" },
{ "ArmorTintColor", "#336699" },
{ "ArmorMaterialTypes", "Plate" },
{ "ArmorVariantList", "1, 3" },
{ "ToHitVsGroup", new Dictionary<string, int> { { "Daedra", 11 } } },
{ "DefenseToHitVsGroup", new Dictionary<string, int> { { "Undead", 7 } } },
{ "DamageReductionVsGroup", new Dictionary<string, int> { { "Undead", 4 } } },
{ "DefenseToHitVsDamageType", new Dictionary<string, int> { { "Blunt", -6 } } },
{ "DamageReductionVsDamageType", new Dictionary<string, int> { { "Blunt", -3 } } }
}, out bool aliasRegOk);
                CustomMaterialDefinition aliasDef = CustomMaterialRegistry.GetById("csf_test_aliases_all");
                bool allAliasesOk = aliasRegOk && aliasDef != null &&
                string.Equals(aliasDef.ItemTintColor, "#336699", StringComparison.Ordinal) &&
                aliasDef.VisualArmorTypes.Contains("Plate") &&
                aliasDef.ArmorVariants.Count == 2 && aliasDef.ArmorVariants[0] == 1 && aliasDef.ArmorVariants[1] == 3 &&
                aliasDef.ToHitVsTarget.TryGetValue("Daedra", out int aToHit) && aToHit == 11 &&
                aliasDef.DefenseToHitVsTarget.TryGetValue("Undead", out int aDefHit) && aDefHit == 7 &&
                aliasDef.DamageReductionVsTarget.TryGetValue("Undead", out int aDefDr) && aDefDr == 4 &&
                aliasDef.DefenseToHitVsWeaponType.TryGetValue("Blunt", out int aWepHit) && aWepHit == -6 &&
                aliasDef.DamageReductionVsWeaponType.TryGetValue("Blunt", out int aWepDr) && aWepDr == -3;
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
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[CustomSkillFramework][Suite11] Unexpected exception during test execution: " + ex);
                failures.Add("Exception: " + ex.Message);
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