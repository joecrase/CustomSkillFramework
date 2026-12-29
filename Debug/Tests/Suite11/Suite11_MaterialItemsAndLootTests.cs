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
    /// | 11A.4   | Adding custom &amp; normal arrows to ItemCollection| Custom arrows stay separate &amp; merge by material   |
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
            CustomSkillFrameworkMod.LogTrace("[Suite11][11H] Testing custom arrow stack isolation, GetItemEnchantmentPower, ConditionLossMultiplier, and RepairCostMultiplier...");
            Suite11_MaterialCatalog.RegisterDurabilityAndEnchantmentMaterials();

            // 11A.4: Stackable custom-material arrows keep distinct shortName & never merge with normal arrows
            var stackBag = new ItemCollection();
            DaggerfallUnityItem vanillaArrows = ItemBuilder.CreateWeapon(Weapons.Arrow, WeaponMaterialTypes.Iron);
            vanillaArrows.stackCount = 10;
            DaggerfallUnityItem customArrows1 = ItemBuilder.CreateWeapon(Weapons.Arrow, WeaponMaterialTypes.Iron);
            customArrows1.stackCount = 15;
            CustomMaterialRegistry.ApplyMaterial(customArrows1, CustomSkillTestConstants.MAT_BRITTLE);
            DaggerfallUnityItem customArrows2 = ItemBuilder.CreateWeapon(Weapons.Arrow, WeaponMaterialTypes.Iron);
            customArrows2.stackCount = 10;
            CustomMaterialRegistry.ApplyMaterial(customArrows2, CustomSkillTestConstants.MAT_BRITTLE);
            stackBag.AddItem(vanillaArrows);
            stackBag.AddItem(customArrows1);
            stackBag.AddItem(customArrows2);

            bool stackIsolationOk = stackBag.Count == 2 &&
                vanillaArrows.stackCount == 10 &&
                customArrows1.stackCount == 25 &&
                customArrows1.shortName.StartsWith("Brittle ", System.StringComparison.OrdinalIgnoreCase);
            if (!stackIsolationOk)
                Debug.LogWarning($"[11A.4-Diag] Custom arrow stack isolation failed: bagCount={stackBag.Count}/2, vanillaStack={vanillaArrows.stackCount}/10, customStack={customArrows1?.stackCount ?? 0}/25, shortName='{customArrows1?.shortName}'.");
            CustomSkillTestHarness.Assert(stackIsolationOk,
                "11A.4: Custom-material arrows stay separate from normal arrows and merge with matching custom arrows", ref passed, ref total, failures);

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
            var savedExternalMats = new List<CustomMaterialDefinition>(CustomMaterialRegistry.DefinitionsById.Values);
            for (int i = 0; i < savedExternalMats.Count; i++)
                CustomMaterialRegistry.UnregisterMaterial(savedExternalMats[i].MaterialId);

            try
            {
                CustomMaterialLootHook.ClearProcessedCache();
                Suite11_MaterialCatalog.RegisterLootAndShopPoolMaterials();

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
                string swordMatId = CustomMaterialRegistry.GetMaterialForItem(tagMatchSword)?.MaterialId ?? "null";
                string axeMatId = CustomMaterialRegistry.GetMaterialForItem(tagMissAxe)?.MaterialId ?? "null";
                bool lootCheckOk = levelGateWorks && shopGateWorks && lootConverted == 1 &&
                    swordMatId == CustomSkillTestConstants.MAT_LOOT_ONLY &&
                    axeMatId == "null";
                if (!lootCheckOk)
                    Debug.LogWarning($"[11L.1-Diag] Loot/Shop eligibility mismatch: levelGate={levelGateWorks}, shopGate={shopGateWorks}, converted={lootConverted}, swordMat='{swordMatId}', axeMat='{axeMatId}'.");
                CustomSkillTestHarness.Assert(lootCheckOk,
                    "11L.1: Loot/Shop eligibility, MinPlayerLevel, or TargetWeaponTags check failed", ref passed, ref total, failures);
            }
            finally
            {
                CustomMaterialRegistry.UnregisterMaterial(CustomSkillTestConstants.MAT_LOOT_ONLY);
                CustomMaterialRegistry.UnregisterMaterial(CustomSkillTestConstants.MAT_SHOP_ONLY);
                for (int i = 0; i < savedExternalMats.Count; i++)
                    CustomMaterialRegistry.RegisterMaterial(savedExternalMats[i]);
            }
        }

        private static void RunSection11NAnd11O(ref int passed, ref int total, List<string> failures)
        {
            // 11N.1: Trade Window Info Tooltip Hook & Word-Wrap Verification
            CustomSkillFrameworkMod.LogTrace("[Suite11][11N] Testing CustomSkillItemTooltipHook trade window handler wiring and popup line wrapping...");
            Suite11_MaterialCatalog.RegisterHybridAndEnemyMaterials();
            var dummyTradeWin = new DaggerfallTradeWindow(DaggerfallUI.UIManager, null, DaggerfallTradeWindow.WindowModes.Buy);
            CustomSkillItemTooltipHook.AttachTradeHoverTracker(dummyTradeWin);
            bool tradeTooltipOk = CustomMaterialExporter.BuildMaterialTooltipSummary(CustomMaterialRegistry.GetById(CustomSkillTestConstants.MAT_ENEMY_ARMOR)) != null;

            string longLore = "Feather-light volcanic malachite glass plates. Turns blades and arrows aside and insulates against shock, but shatters under heavy blunt blows.";
            var wrappedLines = CustomSkillItemTooltipHook.WrapTooltipLine(longLore, 46);
            bool wrapOk = wrappedLines.Count >= 3 && wrappedLines.TrueForAll(l => l.Length <= 46);
            if (!tradeTooltipOk || !wrapOk)
                Debug.LogWarning($"[11N.1-Diag] Tooltip summary or line wrap failed: summaryOk={tradeTooltipOk}, wrappedCount={wrappedLines.Count}.");
            CustomSkillTestHarness.Assert(tradeTooltipOk && wrapOk,
                "11N.1: Trade window hover tracker attachment or popup tooltip line wrapping failed", ref passed, ref total, failures);

            // 11O.1: Unrepairable Materials (CanBeRepaired = false & UnrepairableMessage)
            CustomSkillFrameworkMod.LogTrace("[Suite11][11O] Testing CanBeRepaired=false and UnrepairableMessage...");
            Suite11_MaterialCatalog.RegisterUnrepairableGlassshard();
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