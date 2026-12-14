using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests item enchantment capacity, durability wear, repair costs, loot/shop pool filtering,
    /// trade window tooltips, and unrepairable materials across Sections 11H, 11L, 11N, and 11O.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 11H, 11L, 11N &amp; 11O):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 11H.1   | Checking enchantment power on Brittle/Null | Scales 2.0x on Brittle; returns 0 on Nullstone   |
    /// | 11H.2   | Hitting &amp; repairing Brittle vs Eternal gear| Brittle wears 3x &amp; costs 2.5x; Eternal wears 0   |
    /// | 11L.1   | Filtering loot &amp; shop pools by level/tags  | Enforces MinPlayerLevel=5 &amp; TargetWeaponTags     |
    /// | 11N.1   | Wiring trade window hover tooltip tracker  | Attaches cleanly &amp; builds material summary text  |
    /// | 11O.1   | Inspecting CanBeRepaired=false Glassshard  | Returns 0 repair cost &amp; custom shatter message   |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite11_MaterialItemsAndLootTests
    {
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            RunSection11H(player, ref passed, ref total, failures);
            RunSection11L(ref passed, ref total, failures);
            RunSection11NAnd11O(ref passed, ref total, failures);
        }

        private static void RunSection11H(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite11][11H] Testing GetItemEnchantmentPower, ConditionLossMultiplier, and RepairCostMultiplier...");
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_NULLENCHANT,
                DisplayName = "Nullstone",
                WeaponEnchantmentMultiplier = 2.0f,
                CanBeEnchanted = false
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_BRITTLE,
                DisplayName = "Brittle",
                WeaponEnchantmentMultiplier = 1.0f,
                ConditionLossMultiplier = 3.0f,
                RepairCostMultiplier = 2.5f
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_INDESTRUCTIBLE,
                DisplayName = "Eternal",
                ConditionLossMultiplier = 0.0f
            });

            DaggerfallUnityItem brittleSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            int baseEnchPts = brittleSword.ItemTemplate.enchantmentPoints;
            CustomMaterialRegistry.ApplyMaterial(brittleSword, CustomSkillTestConstants.MAT_BRITTLE);
            DaggerfallUnityItem nullEnchSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(nullEnchSword, CustomSkillTestConstants.MAT_NULLENCHANT);
            DaggerfallUnityItem eternalSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(eternalSword, CustomSkillTestConstants.MAT_INDESTRUCTIBLE);

            // 11H.1: Enchantment power scaling & CanBeEnchanted=false
            int scaledPower = FormulaHelper.GetItemEnchantmentPower(brittleSword);
            int blockedPower = FormulaHelper.GetItemEnchantmentPower(nullEnchSword);
            int expectedScaledPower = baseEnchPts + Mathf.FloorToInt(baseEnchPts * 1.0f);
            if (scaledPower != expectedScaledPower || blockedPower != 0)
                Debug.LogWarning($"[11H.1-Diag] GetItemEnchantmentPower mismatch: scaled={scaledPower}/{expectedScaledPower}, blocked={blockedPower}/0.");
            CustomSkillTestHarness.Assert(scaledPower == expectedScaledPower && blockedPower == 0,
                $"11H.1: GetItemEnchantmentPower mismatch (scaled={scaledPower}/{expectedScaledPower}, blocked={blockedPower}/0)",
                ref passed, ref total, failures);

            // 11H.2: Condition wear & repair cost multipliers
            int startCond1 = brittleSword.currentCondition;
            int startCond2 = eternalSword.currentCondition;
            FormulaHelper.ApplyConditionDamageThroughPhysicalHit(brittleSword, player, 50);
            FormulaHelper.ApplyConditionDamageThroughPhysicalHit(eternalSword, player, 50);
            int wear1 = startCond1 - brittleSword.currentCondition;
            int wear2 = startCond2 - eternalSword.currentCondition;
            int baseRepair = FormulaHelper.CalculateItemRepairCost(brittleSword.value, 10, brittleSword.currentCondition, brittleSword.maxCondition, null);
            int scaledRepair = CustomMaterialItemHooks.GetEffectiveRepairCost(brittleSword, 10, null);
            int expectedRepair = Mathf.Max(1, Mathf.RoundToInt(baseRepair * 2.5f));
            if (wear1 != 15 || wear2 != 0 || scaledRepair != expectedRepair)
                Debug.LogWarning($"[11H.2-Diag] Durability/repair mismatch: wear1={wear1}/15, wear2={wear2}/0, repair={scaledRepair}/{expectedRepair}.");
            CustomSkillTestHarness.Assert(wear1 == 15 && wear2 == 0 && scaledRepair == expectedRepair,
                $"11H.2: Durability/repair mismatch (wear1={wear1}/15, wear2={wear2}/0, repair={scaledRepair}/{expectedRepair})",
                ref passed, ref total, failures);
        }

        private static void RunSection11L(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite11][11L] Testing CustomMaterialLootHook AllowLoot, AllowShops, MinPlayerLevel, and TargetWeaponTags...");
            Suite11_MaterialApiTests.CleanupTestMaterials();
            CustomMaterialLootHook.ClearProcessedCache();

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_LOOT_ONLY,
                DisplayName = "Lootsteel",
                AllowLoot = true,
                AllowShops = false,
                DropWeight = 5.0f,
                MinPlayerLevel = 5,
                TargetWeaponTags = new List<string> { "Longsword" }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_SHOP_ONLY,
                DisplayName = "Shopgold",
                AllowLoot = false,
                AllowShops = true,
                DropWeight = 5.0f,
                MinPlayerLevel = 1
            });

            List<CustomMaterialDefinition> lootPoolLow = CustomMaterialLootHook.GetEligibleMaterials(forShop: false, playerLevel: 1);
            List<CustomMaterialDefinition> lootPoolHigh = CustomMaterialLootHook.GetEligibleMaterials(forShop: false, playerLevel: 5);
            List<CustomMaterialDefinition> shopPool = CustomMaterialLootHook.GetEligibleMaterials(forShop: true, playerLevel: 10);

            bool levelGateWorks = !lootPoolLow.Exists(m => m.MaterialId == CustomSkillTestConstants.MAT_LOOT_ONLY) &&
                lootPoolHigh.Exists(m => m.MaterialId == CustomSkillTestConstants.MAT_LOOT_ONLY) &&
                !lootPoolHigh.Exists(m => m.MaterialId == CustomSkillTestConstants.MAT_SHOP_ONLY);
            bool shopGateWorks = shopPool.Exists(m => m.MaterialId == CustomSkillTestConstants.MAT_SHOP_ONLY) &&
                !shopPool.Exists(m => m.MaterialId == CustomSkillTestConstants.MAT_LOOT_ONLY);

            var testLootBag = new ItemCollection();
            DaggerfallUnityItem tagMatchSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem tagMissAxe = ItemBuilder.CreateWeapon(Weapons.Battle_Axe, WeaponMaterialTypes.Iron);
            testLootBag.AddItem(tagMatchSword);
            testLootBag.AddItem(tagMissAxe);

            int lootConverted = CustomMaterialLootHook.ProcessItemCollection(testLootBag, forShop: false, overrideConversionChance: 1.0f, overridePlayerLevel: 5);
            bool lootCheckOk = levelGateWorks && shopGateWorks && lootConverted == 1 &&
                CustomMaterialRegistry.GetMaterialForItem(tagMatchSword)?.MaterialId == CustomSkillTestConstants.MAT_LOOT_ONLY &&
                CustomMaterialRegistry.GetMaterialForItem(tagMissAxe) == null;
            if (!lootCheckOk)
                Debug.LogWarning($"[11L.1-Diag] Loot/Shop eligibility mismatch: levelGate={levelGateWorks}, shopGate={shopGateWorks}, converted={lootConverted}.");
            CustomSkillTestHarness.Assert(lootCheckOk,
                "11L.1: Loot/Shop eligibility, MinPlayerLevel, or TargetWeaponTags check failed", ref passed, ref total, failures);
        }

        private static void RunSection11NAnd11O(ref int passed, ref int total, List<string> failures)
        {
            // 11N.1: Trade Window Info Tooltip Hook Verification
            CustomSkillFrameworkMod.LogTrace("[Suite11][11N] Testing CustomSkillItemTooltipHook trade window handler wiring...");
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_ENEMY_ARMOR,
                DisplayName = "Dreadplate",
                ArmorRating = 15
            });
            var dummyTradeWin = new DaggerfallTradeWindow(DaggerfallUI.UIManager, null, DaggerfallTradeWindow.WindowModes.Buy);
            CustomSkillItemTooltipHook.AttachTradeHoverTracker(dummyTradeWin);
            bool tradeTooltipOk = CustomMaterialExporter.BuildMaterialTooltipSummary(CustomMaterialRegistry.GetById(CustomSkillTestConstants.MAT_ENEMY_ARMOR)) != null;
            if (!tradeTooltipOk)
                Debug.LogWarning("[11N.1-Diag] BuildMaterialTooltipSummary returned null for MAT_ENEMY_ARMOR.");
            CustomSkillTestHarness.Assert(tradeTooltipOk,
            "11N.1: Trade window hover tracker attachment and material tooltip summary failed", ref passed, ref total, failures);
            // 11O.1: Unrepairable Materials (CanBeRepaired = false & UnrepairableMessage)
            CustomSkillFrameworkMod.LogTrace("[Suite11][11O] Testing CanBeRepaired=false and UnrepairableMessage...");
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_UNREPAIRABLE,
                DisplayName = "Glassshard",
                CanBeRepaired = false,
                UnrepairableMessage = "Glassshard weapons shatter if hammered on an anvil."
            });
            CustomMaterialDefinition unrepMat = CustomMaterialRegistry.GetById(CustomSkillTestConstants.MAT_UNREPAIRABLE);
            DaggerfallUnityItem unrepBlade = ItemBuilder.CreateWeapon(Weapons.Shortsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(unrepBlade, CustomSkillTestConstants.MAT_UNREPAIRABLE);
            unrepBlade.currentCondition = Mathf.Max(1, unrepBlade.maxCondition / 2);
            int unrepCost = CustomMaterialItemHooks.GetEffectiveRepairCost(unrepBlade, 10);
            bool unrepOk = unrepMat != null && !unrepMat.CanBeRepaired &&
            unrepMat.GetEffectiveUnrepairableMessage() == "Glassshard weapons shatter if hammered on an anvil." &&
            unrepCost == 0;
            if (!unrepOk)
                Debug.LogWarning($"[11O.1-Diag] Unrepairable material check failed: cost={unrepCost}, msg='{unrepMat?.GetEffectiveUnrepairableMessage()}'.");
            CustomSkillTestHarness.Assert(unrepOk,
            $"11O.1: Unrepairable material cost or message mismatch (cost={unrepCost}, msg='{unrepMat?.GetEffectiveUnrepairableMessage()}')",
            ref passed, ref total, failures);
        }
    }
}