using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;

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
            "csf_test_invalid_low"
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
                    string.Equals(sword.shortName, "Daedrabane Longsword", StringComparison.Ordinal) &&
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

                bool blockedByTier = !CustomMaterialRegistry.CanMaterialHitTarget(silverEquiv, dummyDaedra);
                silverEquiv.CanHitTargets.Add("Daedra");
                bool allowedByGroup = CustomMaterialRegistry.CanMaterialHitTarget(silverEquiv, dummyDaedra);
                silverEquiv.CanHitTargets.Clear();
                silverEquiv.CanHitTiers.Add(WeaponMaterialTypes.Daedric);
                bool allowedByTierList = CustomMaterialRegistry.CanMaterialHitTarget(silverEquiv, dummyDaedra);
                silverEquiv.CanHitTiers.Clear();
                silverEquiv.IgnoreMaterialCheck = true;
                bool allowedByIgnore = CustomMaterialRegistry.CanMaterialHitTarget(silverEquiv, dummyDaedra);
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
                int dmgBonus = CustomMaterialRegistry.ResolveTargetDictionaryValue(offMat.DamageVsTarget, dummyDaedra);
                int hitBonus = CustomMaterialRegistry.ResolveTargetDictionaryValue(offMat.ToHitVsTarget, dummyDaedra);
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
                CustomMaterialRegistry.ForceSyncEquippedMaterials(overridePlayer: player);
                int unarmoredChestAc = player.ArmorValues[(int)BodyParts.Chest];
                tempCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(tempCuirass, "csf_test_wardplate");
                player.ItemEquipTable.EquipItem(tempCuirass, alwaysEquip: true);
                CustomMaterialRegistry.ForceSyncEquippedMaterials(overridePlayer: player);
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
                CustomMaterialRegistry.ForceSyncEquippedMaterials(overridePlayer: player);
                var skeleton = CreateTestMonsterEntity(MobileTypes.SkeletalWarrior, DFCareer.EnemyGroups.Undead, WeaponMaterialTypes.Iron);
                // PerPiece: (3+4)*2 = 14 -> capped at MaxStackBonus=11; DefenseToHit: 10*2 = 20 -> capped at -11
                int cappedDr = CustomMaterialFormulaHooks.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest);
                int cappedToHitMod = CustomMaterialFormulaHooks.ComputeDefenderPhysicalToHitMod(player, skeleton, (int)BodyParts.Chest);
                int fireSaveBonus = CustomMaterialFormulaHooks.ComputeSavingThrowMaterialBonus(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);
                int fireDr = CustomMaterialFormulaHooks.ComputeElementalDamageReduction(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);
                float poisonMult = CustomMaterialFormulaHooks.ComputePoisonDurationMaterialMultiplier(player);
                wardMat.DefenseStackMode = DefenseStackMode.HighestOnly;
                int singleDr = CustomMaterialFormulaHooks.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest);
                CustomSkillTestHarness.Assert(cappedDr == 11 && cappedToHitMod == -11 && singleDr == 7,
                $"11G: Defensive stacking mismatch (cappedDr={cappedDr}/11, cappedToHitMod={cappedToHitMod}/-11, singleDr={singleDr}/7)",
                ref passed, ref total, failures);
                CustomSkillTestHarness.Assert(fireSaveBonus == 11 && fireDr == 11 && Mathf.Approximately(poisonMult, 0.25f),
                $"11G: Element/poison modifier mismatch (fireSave={fireSaveBonus}/11, fireDr={fireDr}/11, poisonMult={poisonMult}/0.25)",
                ref passed, ref total, failures);
                // Unequip both pieces and verify AC restoration + OnUnequipCallback
                player.ItemEquipTable.UnequipItem(tempCuirass);
                player.ItemEquipTable.UnequipItem(tempGreaves);
                CustomMaterialRegistry.ForceSyncEquippedMaterials(overridePlayer: player);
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
                int scaledRepair = CustomMaterialFormulaHooks.GetEffectiveRepairCost(brittleSword, 10, null);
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
                CustomMaterialRegistry.ForceSyncEquippedMaterials(overridePlayer: player);
                int acBeforeHybridWeapon = player.ArmorValues[(int)BodyParts.Chest];

                tempHybridSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(tempHybridSword, "csf_test_hybrid_isolation");
                player.ItemEquipTable.EquipItem(tempHybridSword, alwaysEquip: true);
                CustomMaterialRegistry.ForceSyncEquippedMaterials(overridePlayer: player);

                int weaponOnlyDr = CustomMaterialFormulaHooks.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest);
                int weaponOnlyEvade = CustomMaterialFormulaHooks.ComputeDefenderPhysicalToHitMod(player, skeleton, (int)BodyParts.Chest);
                int weaponOnlySave = CustomMaterialFormulaHooks.ComputeSavingThrowMaterialBonus(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);
                int weaponOnlyElemDr = CustomMaterialFormulaHooks.ComputeElementalDamageReduction(player, DFCareer.Elements.Fire, DFCareer.EffectFlags.Fire);
                float weaponOnlyPoisonMult = CustomMaterialFormulaHooks.ComputePoisonDurationMaterialMultiplier(player);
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
                CustomMaterialRegistry.ForceSyncEquippedMaterials(overridePlayer: player);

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
                    int unarmoredDrAfter = CustomMaterialFormulaHooks.ComputeDefenderPhysicalDamageReduction(player, skeleton, (int)BodyParts.Chest);
                    int unarmoredEvadeAfter = CustomMaterialFormulaHooks.ComputeDefenderPhysicalToHitMod(player, skeleton, (int)BodyParts.Chest);
                    float unarmoredPoisonMultAfter = CustomMaterialFormulaHooks.ComputePoisonDurationMaterialMultiplier(player);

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
                CustomMaterialRegistry.ForceSyncEquippedMaterials(overridePlayer: player);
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