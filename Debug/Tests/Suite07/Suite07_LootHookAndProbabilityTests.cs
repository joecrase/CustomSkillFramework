using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests magic loot generation, loot pool filtering, conversion probabilities, and
    /// duplicate-item protection across Section 7B.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Section 7B):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 7B.1    | Checking loot &amp; book eligible skill pools  | Excludes disabled skills; keeps AllowWhileHidden |
    /// | 7B.2    | Computing conversion odds for 0 vs 1 skill | Returns 0% for 0 skills and (0%, 100%) for 1     |
    /// | 7B.3    | Creating magic items via dict/string/null  | Creates valid enchanted items; null on unknown ID|
    /// | 7B.4    | Rolling loot on mixed chest &amp; re-rolling   | Protects plain/artifacts/pre-enchanted; no dupes |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite07_LootHookAndProbabilityTests
    {
        /// <summary>
        /// Runs Section 7B checks sequentially and cleans up temporary test skills and enchantments.
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite07][7B] Testing loot pool filtering, conversion probability, magic item creation, and loot deduplication...");

            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillA,
                DisplayName = "CSF SelfTest LootEligible",
                AllowLootEnchantments = true
            });
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestSkillB,
                DisplayName = "CSF SelfTest LootDisabled",
                AllowLootEnchantments = false,
                AllowSkillBook = false
            });
            CustomSkillRegistry.Register(new CustomSkillDefinition
            {
                SkillId = CustomSkillTestHarness.TestHiddenSkill,
                DisplayName = "CSF SelfTest HiddenLootBook",
                StartHidden = true,
                AllowLootEnchantments = true,
                AllowSkillBook = true,
                AllowLootWhileHidden = true,
                AllowBookWhileHidden = true
            });

            // 7B.1: Pool filtering (AllowLootEnchantments=false excluded, AllowLoot/BookWhileHidden=true included)
            List<CustomSkillDefinition> lootEligible = CustomSkillLootHook.GetLootEligibleSkills();
            List<CustomSkillDefinition> bookEligible = CustomSkillBookService.GetBookEligibleSkills();
            bool poolsOk = !lootEligible.Exists(d => d.SkillId == CustomSkillTestHarness.TestSkillB) &&
                !bookEligible.Exists(d => d.SkillId == CustomSkillTestHarness.TestSkillB) &&
                lootEligible.Exists(d => d.SkillId == CustomSkillTestHarness.TestHiddenSkill) &&
                bookEligible.Exists(d => d.SkillId == CustomSkillTestHarness.TestHiddenSkill);
            if (!poolsOk)
                Debug.LogWarning("[7B.1-Diag] Loot/Book pool filtering for disabled vs AllowWhileHidden skills failed.");
            CustomSkillTestHarness.Assert(poolsOk,
                "7B.1: Loot/Book pool filtering for disabled vs AllowWhileHidden skills failed", ref passed, ref total, failures);

            // 7B.2: Conversion probability bounds for 0 vs 1 eligible skill
            float pZero = CustomSkillLootHook.ComputeVanillaParityConversionProbability(0);
            float pOne = CustomSkillLootHook.ComputeVanillaParityConversionProbability(1);
            if (pZero != 0f || pOne <= 0f || pOne >= 1f)
                Debug.LogWarning($"[7B.2-Diag] ComputeVanillaParityConversionProbability bounds failed: p0={pZero}, p1={pOne}.");
            CustomSkillTestHarness.Assert(pZero == 0f && pOne > 0f && pOne < 1f,
                $"7B.2: ComputeVanillaParityConversionProbability bounds failed (p0={pZero}, p1={pOne})", ref passed, ref total, failures);

            // 7B.3: CreateCustomSkillMagicItem dictionary, string, null, and unknown overloads (table-driven)
            VerifyCreateMagicItemOverloads(ref passed, ref total, failures);

            // 7B.4: RollCustomSkillLoot conversion chance, non-magic/artifact/pre-enchant protection, and UID deduplication
            VerifyLootConversionAndDeduplication(ref passed, ref total, failures);
            Suite07_EnchantmentsLootAndBooksTests.CleanupAllSuite07Artifacts();
        }

        private static void VerifyCreateMagicItemOverloads(ref int passed, ref int total, List<string> failures)
        {
            MagicItemOverloadCase[] overloadCases = Suite07_EnchantmentAndBookTables.BuildMagicItemOverloadCases();
            var failedOverloads = new List<string>();
            for (int i = 0; i != overloadCases.Length; i++)
            {
                MagicItemOverloadCase oc = overloadCases[i];
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CREATE_CUSTOM_SKILL_MAGIC_ITEM, oc.Payload, out DaggerfallUnityItem item);
                bool ok = EvaluateCreatedMagicItem(oc, item);
                if (!ok)
                    failedOverloads.Add(oc.Label);
                if (item != null)
                    CustomSkillEnchantmentRegistry.RemoveItemEnchantments(item.UID);
            }
            if (failedOverloads.Count != 0)
                Debug.LogWarning($"[7B.3-Diag] CreateCustomSkillMagicItem overloads failed: [{string.Join(", ", failedOverloads)}]");
            CustomSkillTestHarness.Assert(failedOverloads.Count == 0,
                $"7B.3: CreateCustomSkillMagicItem overloads failed: [{string.Join(", ", failedOverloads)}]",
                ref passed, ref total, failures);
        }

        private static bool EvaluateCreatedMagicItem(MagicItemOverloadCase oc, DaggerfallUnityItem item)
        {
            if (!oc.ExpectNonNull)
                return item == null;
            if (item == null || !CustomSkillEnchantmentRegistry.HasCustomEnchantments(item))
                return false;
            return oc.ExpectedSkillId == null
                || CustomSkillEnchantmentRegistry.GetEnchantmentsForItem(item).Exists(e => e.SkillId == oc.ExpectedSkillId && e.FortifyAmount == oc.ExpectedAmount);
        }

        private static void VerifyLootConversionAndDeduplication(ref int passed, ref int total, List<string> failures)
        {
            var collection = new ItemCollection();
            DaggerfallUnityItem plainIronSword = ItemBuilder.CreateItem(ItemGroups.Weapons, (int)Weapons.Longsword);
            DaggerfallUnityItem artifactItem = new DaggerfallUnityItem(ItemGroups.Artifacts, (int)ArtifactsSubTypes.Ebony_Mail);
            DaggerfallUnityItem regMagic1 = ItemBuilder.CreateRandomMagicItem(1, Genders.Male, Races.Breton);
            DaggerfallUnityItem regMagic2 = ItemBuilder.CreateRandomMagicItem(1, Genders.Male, Races.Breton);
            CustomSkillEnchantmentRegistry.EnchantItem(regMagic2, CustomSkillTestHarness.TestSkillB, 10);
            collection.AddItem(plainIronSword);
            collection.AddItem(artifactItem);
            collection.AddItem(regMagic1);
            collection.AddItem(regMagic2);

            try
            {
                CustomSkillLootHook.ClearProcessedCache();
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_CUSTOM_SKILL_LOOT, new Dictionary<string, object>
                {
                    { ModPayloadKeys.ITEMS, collection },
                    { ModPayloadKeys.CONVERSION_CHANCE, 0.0f }
                }, out int convertedZeroChance);

                CustomSkillLootHook.ClearProcessedCache();
                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_CUSTOM_SKILL_LOOT, new Dictionary<string, object>
                {
                    { ModPayloadKeys.ITEMS, collection },
                    { ModPayloadKeys.CONVERSION_CHANCE, 1.0f }
                }, out int convertedFirstPass);

                CustomSkillTestHarness.SendModMessageSync(ModMessageNames.ROLL_CUSTOM_SKILL_LOOT, collection, out int convertedSecondPass);
                bool lootRollOk = convertedZeroChance == 0 &&
                    convertedFirstPass == 1 &&
                    convertedSecondPass == 0 &&
                    !CustomSkillEnchantmentRegistry.HasCustomEnchantments(plainIronSword) &&
                    !CustomSkillEnchantmentRegistry.HasCustomEnchantments(artifactItem) &&
                    CustomSkillEnchantmentRegistry.HasCustomEnchantments(regMagic1) &&
                    CustomSkillEnchantmentRegistry.GetEnchantmentsForItem(regMagic2)[0].SkillId == CustomSkillTestHarness.TestSkillB;
                if (!lootRollOk)
                    Debug.LogWarning($"[7B.4-Diag] RollCustomSkillLoot filtering/dedup failed: zero={convertedZeroChance}, pass1={convertedFirstPass}, pass2={convertedSecondPass}.");
                CustomSkillTestHarness.Assert(lootRollOk,
                    $"7B.4: RollCustomSkillLoot filtering/dedup failed (zero={convertedZeroChance}, pass1={convertedFirstPass}, pass2={convertedSecondPass})",
                    ref passed, ref total, failures);
            }
            finally
            {
                if (regMagic1 != null) CustomSkillEnchantmentRegistry.RemoveItemEnchantments(regMagic1.UID);
                if (regMagic2 != null) CustomSkillEnchantmentRegistry.RemoveItemEnchantments(regMagic2.UID);
            }
        }
    }
}
