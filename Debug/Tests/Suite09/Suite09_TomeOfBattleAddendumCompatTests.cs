using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Regression tests for Section 9K: Tome of Battle Addendum (<c>TOBA</c>) compatibility,
    /// covering <c>ItemCrossbow</c> (<c>1307</c>), <c>ItemSpear</c> (<c>1308</c>), and
    /// <c>ItemKnuckles</c> / Cesti (<c>1309</c>) detection, classification, loot conversion,
    /// enchantment scaling, live combat evaluation, visual tinting, live assets, and save/load.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | Test ID | Scenario / Input                                   | Expected Behavior                        |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9K.1    | CustomTomeOfBattleAddendumCompat.IsTobaActive &    | Honors self-test active & weapon         |
    /// |         | TryGetWeaponToggles overrides & absent fallback    | enable overrides; false when inactive    |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9K.2    | IsTobaWeapon, WeaponClassificationHelper &         | Identifies 1307/1308/1309, resolves      |
    /// |         | IsPiercingWeapon / IsRangedWeapon                  | Crossbow/Spear/Cesti & flags 1307 ranged |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9K.3    | Loot/shop tag matching & ProcessItemCollection     | Matches Crossbow/Polearm/Knuckles tags,  |
    /// |         | conversion + non-duplication on 1307/1308/1309     | converts eligible items & never re-rolls |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9K.4    | ApplyMaterial, LongName & GetItemEnchantmentPower  | Prefixes DisplayName, scales enchantment |
    /// |         | scaling / CanBeEnchanted=false on 1307/1308/1309   | capacity & blocks unenchantable alloy    |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9K.5    | Live MaterialAttackPipeline.EvaluateCombatAttack   | Applies DamageModifier, DamageVsTarget & |
    /// |         | Damage & on-hit effects on 1307, 1308 & 1309       | ApplyEffectOnHit across all 3 templates  |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9K.6    | CustomTomeOfBattleAddendumVisualBridge             | Tints neutral grey metal pixels while    |
    /// |         | ApplyTobaSurfaceTints metal vs wood/leather        | preserving brown wood & alpha=0 pixels   |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9K.7    | WeaponWidgetSpriteTintHelper crossbow sleeve mask  | Excludes bottom-left crossbow sleeve     |
    /// |         | & spear shaft preservation + ClearCache            | from tinting & cleans up textures        |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9K.8    | TryApplyItemVisuals ItemHelper cache seeding,      | Seeds custom dye slot (26..31) or falls  |
    /// |         | Crossbow 58x62 offset & MetalDyeColor fallback     | back to MetalDyeColor when asset absent  |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9K.9    | Live TOBA mod asset & paperdoll archive matrix     | Enabled TOBA templates resolve textures  |
    /// |         | across _Iron.._Daedric & Female/Male archives      | & valid paperdoll offsets when active    |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9K.10   | Save/Load round-trip (CustomSkillSaveData) on      | Preserves custom materials & resyncs dye |
    /// |         | equipped/inventory 1307, 1308 & 1309               | slots cleanly across RestoreSaveData     |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// </code>
    /// </remarks>
    /// <seealso cref="Suite09_TomeOfBattleAddendumVisualTests"/>
    internal static class Suite09_TomeOfBattleAddendumCompatTests
    {
        internal const string MAT_TOBA_TEST_ID = "csf.test.s09.toba_alloy";
        internal const string MAT_TOBA_NO_ENCH_ID = "csf.test.s09.toba_no_ench";

        /// <summary>Executes all Section <c>9K</c> Tome of Battle Addendum compatibility checks (<c>9K.1–9K.10</c>).</summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            VerifyDetectionAndToggleOverrides(ref passed, ref total, failures);
            CustomTomeOfBattleAddendumCompat.SetSelfTestOverrides(isActive: true, crossbowEnabled: true, spearEnabled: true, knucklesEnabled: true);
            try
            {
                VerifyWeaponClassificationAndPredicates(ref passed, ref total, failures);
                VerifyLootConversionAndTagMatching(ref passed, ref total, failures);
                VerifyNamingAndEnchantmentScaling(ref passed, ref total, failures);
                VerifyLiveCombatDamageAndOnHitEffects(ref passed, ref total, failures);
            }
            finally
            {
                CustomTomeOfBattleAddendumCompat.ClearSelfTestOverrides();
            }
            Suite09_TomeOfBattleAddendumVisualTests.Run(ref passed, ref total, failures);
        }

        private static void VerifyDetectionAndToggleOverrides(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            try
            {
                CustomTomeOfBattleAddendumCompat.SetSelfTestOverrides(isActive: false, crossbowEnabled: null, spearEnabled: null, knucklesEnabled: null);
                if (CustomTomeOfBattleAddendumCompat.IsTobaActive())
                    issues.Add("InactiveOverrideReturnedTrue");
                if (CustomTomeOfBattleAddendumCompat.TryGetWeaponToggles(out _, out _, out _))
                    issues.Add("InactiveTryGetWeaponTogglesReturnedTrue");

                CustomTomeOfBattleAddendumCompat.SetSelfTestOverrides(isActive: true, crossbowEnabled: true, spearEnabled: true, knucklesEnabled: false);
                bool activeOk = CustomTomeOfBattleAddendumCompat.IsTobaActive();
                bool togglesOk = CustomTomeOfBattleAddendumCompat.TryGetWeaponToggles(out bool xbowOn, out bool spearOn, out bool knuckOn) &&
                                 xbowOn && spearOn && !knuckOn;
                if (!activeOk || !togglesOk)
                    issues.Add($"ActiveOverrideMismatch(active={activeOk}, toggles={togglesOk}, xbow={xbowOn}, spear={spearOn}, knuck={knuckOn})");
            }
            finally
            {
                CustomTomeOfBattleAddendumCompat.ClearSelfTestOverrides();
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9K.1-Diag] TOBA detection/toggle override failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9K.1 TOBA active & weapon toggle overrides and inactive fallback pass", ref passed, ref total, failures);
        }

        private static void VerifyWeaponClassificationAndPredicates(ref int passed, ref int total, List<string> failures)
        {
            DaggerfallUnityItem crossbow = CreateTobaWeaponProbe(ModCompatKeys.TOBA_TEMPLATE_CROSSBOW, "Crossbow");
            DaggerfallUnityItem spear = CreateTobaWeaponProbe(ModCompatKeys.TOBA_TEMPLATE_SPEAR, "Spear");
            DaggerfallUnityItem knuckles = CreateTobaWeaponProbe(ModCompatKeys.TOBA_TEMPLATE_KNUCKLES, "Cesti");
            DaggerfallUnityItem vanillaSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);

            string xbowName = WeaponClassificationHelper.GetCachedWeaponEnumName(ModCompatKeys.TOBA_TEMPLATE_CROSSBOW);
            string spearName = WeaponClassificationHelper.GetCachedWeaponEnumName(ModCompatKeys.TOBA_TEMPLATE_SPEAR);
            string cestiName = WeaponClassificationHelper.GetCachedWeaponEnumName(ModCompatKeys.TOBA_TEMPLATE_KNUCKLES);

            bool directNameOk =
                CustomTomeOfBattleAddendumCompat.TryGetWeaponClassificationName(ModCompatKeys.TOBA_TEMPLATE_CROSSBOW, out string dXbow) && dXbow == ModCompatKeys.TOBA_NAME_CROSSBOW &&
                !CustomTomeOfBattleAddendumCompat.TryGetWeaponClassificationName((int)Weapons.Longsword, out _) &&
                CustomTomeOfBattleAddendumCompat.IsRangedTobaWeapon(crossbow) &&
                !CustomTomeOfBattleAddendumCompat.IsRangedTobaWeapon(spear) &&
                !CustomTomeOfBattleAddendumCompat.IsRangedTobaWeapon(null);

            bool classifyOk =
                directNameOk &&
                CustomTomeOfBattleAddendumCompat.IsTobaWeapon(crossbow) &&
                CustomTomeOfBattleAddendumCompat.IsTobaWeapon(spear) &&
                CustomTomeOfBattleAddendumCompat.IsTobaWeapon(knuckles) &&
                !CustomTomeOfBattleAddendumCompat.IsTobaWeapon(vanillaSword) &&
                !CustomTomeOfBattleAddendumCompat.IsTobaWeapon(null) &&
                xbowName == ModCompatKeys.TOBA_NAME_CROSSBOW &&
                spearName == ModCompatKeys.TOBA_NAME_SPEAR &&
                cestiName == ModCompatKeys.TOBA_NAME_CESTI &&
                WeaponClassificationHelper.IsRangedWeapon(crossbow) &&
                WeaponClassificationHelper.IsPiercingWeapon(crossbow) &&
                !WeaponClassificationHelper.IsRangedWeapon(spear);

            if (!classifyOk)
                Debug.LogWarning($"[9K.2-Diag] TOBA classification mismatch: directOk={directNameOk}, xbowIdx={crossbow.TemplateIndex}(grp={crossbow.ItemGroup}), spearIdx={spear.TemplateIndex}, knuckIdx={knuckles.TemplateIndex}, xbow='{xbowName}', spear='{spearName}', cesti='{cestiName}', xbowRanged={WeaponClassificationHelper.IsRangedWeapon(crossbow)}, spearRanged={WeaponClassificationHelper.IsRangedWeapon(spear)}");

            CustomSkillTestHarness.Assert(classifyOk, "9K.2 TOBA weapons (1307/1308/1309) classified accurately in WeaponClassificationHelper", ref passed, ref total, failures);
        }

        private static void VerifyLootConversionAndTagMatching(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            DaggerfallUnityItem crossbow = CreateTobaWeaponProbe(ModCompatKeys.TOBA_TEMPLATE_CROSSBOW, "Crossbow");
            DaggerfallUnityItem spear = CreateTobaWeaponProbe(ModCompatKeys.TOBA_TEMPLATE_SPEAR, "Spear");
            DaggerfallUnityItem knuckles = CreateTobaWeaponProbe(ModCompatKeys.TOBA_TEMPLATE_KNUCKLES, "Cesti");
            DaggerfallUnityItem vanillaSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);

            var xbowMat = new CustomMaterialDefinition { MaterialId = "csf.test.s09.toba_xbow", TargetWeaponTags = new List<string> { "Crossbow" } };
            var poleMat = new CustomMaterialDefinition { MaterialId = "csf.test.s09.toba_pole", TargetWeaponTags = new List<string> { "Polearm" } };
            var fistMat = new CustomMaterialDefinition { MaterialId = "csf.test.s09.toba_fist", TargetWeaponTags = new List<string> { "Knuckles", "Fist" } };

            if (!CustomMaterialLootHook.ItemMatchesMaterialTargetTags(crossbow, xbowMat) || CustomMaterialLootHook.ItemMatchesMaterialTargetTags(spear, xbowMat))
                issues.Add("CrossbowTagMatchMismatch");
            if (!CustomMaterialLootHook.ItemMatchesMaterialTargetTags(spear, poleMat) || CustomMaterialLootHook.ItemMatchesMaterialTargetTags(knuckles, poleMat))
                issues.Add("PolearmTagMatchMismatch");
            if (!CustomMaterialLootHook.ItemMatchesMaterialTargetTags(knuckles, fistMat) || CustomMaterialLootHook.ItemMatchesMaterialTargetTags(vanillaSword, fistMat))
                issues.Add("KnucklesTagMatchMismatch");

            const string lootMatId = "csf.test.s09.toba_loot_roll";
            try
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = lootMatId,
                    DisplayName = "TOBA Loot Alloy",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    AllowLoot = true,
                    AllowShops = true,
                    MinPlayerLevel = 1,
                    DropWeight = 100000f,
                    TargetWeaponTags = new List<string> { "Crossbow", "Spear", "Cesti" }
                });

                CustomMaterialLootHook.ClearProcessedCache();
                var collection = new ItemCollection();
                collection.AddItem(crossbow);
                collection.AddItem(spear);
                collection.AddItem(knuckles);

                int converted = CustomMaterialLootHook.ProcessItemCollection(collection, forShop: false, overrideConversionChance: 1.0f, overridePlayerLevel: 10);
                if (converted != 3 ||
                    CustomMaterialRegistry.GetMaterialForItem(crossbow)?.MaterialId != lootMatId ||
                    CustomMaterialRegistry.GetMaterialForItem(spear)?.MaterialId != lootMatId ||
                    CustomMaterialRegistry.GetMaterialForItem(knuckles)?.MaterialId != lootMatId)
                {
                    issues.Add($"InitialLootConversionMismatch(converted={converted}, xbow={CustomMaterialRegistry.GetMaterialForItem(crossbow)?.MaterialId ?? "null"}, spear={CustomMaterialRegistry.GetMaterialForItem(spear)?.MaterialId ?? "null"}, knuck={CustomMaterialRegistry.GetMaterialForItem(knuckles)?.MaterialId ?? "null"})");
                }

                // Re-running on a fresh collection with already-custom TOBA weapons must never double-convert them.
                CustomMaterialLootHook.ClearProcessedCache();
                var secondCollection = new ItemCollection();
                secondCollection.AddItem(crossbow);
                secondCollection.AddItem(spear);
                secondCollection.AddItem(knuckles);
                int reConverted = CustomMaterialLootHook.ProcessItemCollection(secondCollection, forShop: false, overrideConversionChance: 1.0f, overridePlayerLevel: 10);
                if (reConverted != 0)
                    issues.Add($"DoubleConversionOccurred(reConverted={reConverted})");
            }
            finally
            {
                CustomMaterialLootHook.ClearProcessedCache();
                CustomMaterialRegistry.UnregisterMaterial(lootMatId);
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9K.3-Diag] TOBA loot/tag failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9K.3 CustomMaterialLootHook matches TOBA tags, converts 1307/1308/1309, and skips already-custom items", ref passed, ref total, failures);
        }
        private static void VerifyNamingAndEnchantmentScaling(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            DaggerfallUnityItem crossbow = CreateTobaWeaponProbe(ModCompatKeys.TOBA_TEMPLATE_CROSSBOW, "Crossbow");
            DaggerfallUnityItem spear = CreateTobaWeaponProbe(ModCompatKeys.TOBA_TEMPLATE_SPEAR, "Spear");
            DaggerfallUnityItem knuckles = CreateTobaWeaponProbe(ModCompatKeys.TOBA_TEMPLATE_KNUCKLES, "Cesti");
            try
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_TOBA_TEST_ID,
                    DisplayName = "Orichalcum",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    DamageModifier = 5,
                    ToHitModifier = 10,
                    WeaponEnchantmentMultiplier = 0.75f
                });
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_TOBA_NO_ENCH_ID,
                    DisplayName = "Nullstone",
                    CanBeEnchanted = false
                });
                DaggerfallUnityItem[] items = { crossbow, spear, knuckles };
                for (int i = 0; i < items.Length; i++)
                {
                    DaggerfallUnityItem it = items[i];
                    int templateBase = it.ItemTemplate.enchantmentPoints;
                    CustomMaterialRegistry.ApplyMaterial(it, MAT_TOBA_TEST_ID);
                    if (CustomMaterialRegistry.GetMaterialForItem(it)?.MaterialId != MAT_TOBA_TEST_ID)
                        issues.Add($"MaterialNotResolved(id={it.TemplateIndex})");
                    if (it.LongName.IndexOf("Orichalcum", StringComparison.Ordinal) < 0)
                        issues.Add($"LongNameMissingPrefix(id={it.TemplateIndex}, longName='{it.LongName}')");

                    int power = FormulaHelper.GetItemEnchantmentPower(it);
                    int expectedPower = Mathf.Max(0, templateBase + Mathf.FloorToInt(templateBase * 0.75f));
                    if (power != expectedPower)
                        issues.Add($"EnchPowerMismatch(id={it.TemplateIndex}, got={power}, expected={expectedPower}, templateBase={templateBase})");

                    CustomMaterialRegistry.ApplyMaterial(it, MAT_TOBA_NO_ENCH_ID);
                    int blockedPower = FormulaHelper.GetItemEnchantmentPower(it);
                    if (blockedPower != 0)
                        issues.Add($"UnenchantablePowerNonZero(id={it.TemplateIndex}, got={blockedPower})");
                }
            }
            finally
            {
                CustomMaterialRegistry.UnregisterMaterial(MAT_TOBA_TEST_ID);
                CustomMaterialRegistry.UnregisterMaterial(MAT_TOBA_NO_ENCH_ID);
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9K.4-Diag] TOBA naming/enchantment failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9K.4 Custom material LongName prefix & GetItemEnchantmentPower scaling/blocking pass across 1307, 1308, and 1309", ref passed, ref total, failures);
        }
        private static void VerifyLiveCombatDamageAndOnHitEffects(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player != null)
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_TOBA_TEST_ID,
                    DisplayName = "Orichalcum",
                    EquivalentTier = WeaponMaterialTypes.Ebony,
                    DamageModifier = 8,
                    ToHitModifier = 100,
                    DamageVsTarget = new Dictionary<string, int> { { "Orc", 6 } },
                    ApplyEffectOnHit = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH,
                    EffectChance = 100,
                    EffectMagnitude = 5,
                    EffectDuration = 1
                });
                GameObject orcGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S09_TobaCombatOrc", MobileTypes.Orc, 400, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity orc);
                try
                {
                    LiveCombatTestFixtures.SetPermissiveHitAc(orc);
                    DaggerfallUnityItem[] weapons =
                    {
                        CreateTobaWeaponProbe(ModCompatKeys.TOBA_TEMPLATE_CROSSBOW, "Crossbow"),
                        CreateTobaWeaponProbe(ModCompatKeys.TOBA_TEMPLATE_SPEAR, "Spear"),
                        CreateTobaWeaponProbe(ModCompatKeys.TOBA_TEMPLATE_KNUCKLES, "Cesti")
                    };
                    for (int w = 0; w < weapons.Length; w++)
                    {
                        DaggerfallUnityItem wep = weapons[w];
                        CustomMaterialRegistry.ApplyMaterial(wep, MAT_TOBA_TEST_ID);
                        int dmg = 0;
                        for (int attempt = 0; attempt < 5 && dmg <= 0; attempt++)
                            dmg = MaterialAttackPipeline.EvaluateCombatAttackDamage(player, orc, false, 100, wep);
                        if (dmg <= 0)
                            issues.Add($"ZeroDamage(id={wep.TemplateIndex}, dmg={dmg})");
                        if (!CustomMaterialHitEffects.lastRolledEffectSucceeded)
                            issues.Add($"OnHitEffectFailed(id={wep.TemplateIndex})");
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(orcGo);
                    CustomMaterialRegistry.UnregisterMaterial(MAT_TOBA_TEST_ID);
                }
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[9K.5-Diag] TOBA live combat damage/on-hit failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(ok, "9K.5 Live MaterialAttackPipeline.EvaluateCombatAttackDamage & ApplyEffectOnHit pass across 1307, 1308, and 1309", ref passed, ref total, failures);
        }
        internal static DaggerfallUnityItem CreateTobaWeaponProbe(int templateIndex, string fallbackName)
        {
            DaggerfallUnityItem item = ItemBuilder.CreateItem(ItemGroups.Weapons, templateIndex)
                ?? new DaggerfallUnityItem(ItemGroups.Weapons, templateIndex);
            if (item.TemplateIndex != templateIndex)
            {
                var tplField = typeof(DaggerfallUnityItem).GetField("cachedItemTemplate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (tplField != null)
                {
                    object boxedTpl = tplField.GetValue(item);
                    var idxField = boxedTpl?.GetType().GetField("index", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
                    if (boxedTpl != null && idxField != null)
                    {
                        idxField.SetValue(boxedTpl, templateIndex);
                        tplField.SetValue(item, boxedTpl);
                    }
                }
            }
            if (string.IsNullOrEmpty(item.shortName))
                item.shortName = fallbackName;
            return item;
        }
    }
}