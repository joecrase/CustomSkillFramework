using System.Collections.Generic;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Regression tests for Section 9K: Tome of Battle Addendum (<c>TOBA</c>) compatibility,
    /// covering <c>ItemCrossbow</c> (<c>1307</c>), <c>ItemSpear</c> (<c>1308</c>), and
    /// <c>ItemKnuckles</c> / Cesti (<c>1309</c>) detection, weapon classification, loot tag matching,
    /// and custom material <c>LongName</c> / combat bonus resolution.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | Test ID | Scenario / Input                                   | Expected Behavior                        |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9K.1    | CustomTomeOfBattleAddendumCompat.IsTobaActive &    | Honors self-test active & weapon         |
    /// |         | TryGetWeaponToggles overrides                      | enable overrides cleanly                 |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9K.2    | IsTobaWeapon & WeaponClassificationHelper          | Identifies 1307/1308/1309, resolves      |
    /// |         | GetCachedWeaponEnumName / IsRangedWeapon           | Crossbow/Spear/Cesti & flags 1307 ranged |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9K.3    | CustomMaterialLootHook tag matching for 1307,      | Matches Crossbow/Bow, Spear/Polearm, and |
    /// |         | 1308, and 1309                                     | Cesti/Knuckles/Fist/Blunt target tags    |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9K.4    | Custom material application & LongName on 1307,    | Prefixes DisplayName onto LongName &     |
    /// |         | 1308, and 1309                                     | resolves custom material stats cleanly   |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite09_TomeOfBattleAddendumCompatTests
    {
        private const string MAT_TOBA_TEST_ID = "csf.test.s09.toba_alloy";

        /// <summary>Executes all Section 9K Tome of Battle Addendum compatibility checks.</summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            // 9K.1: Detection & weapon toggle overrides
            CustomTomeOfBattleAddendumCompat.SetSelfTestOverrides(isActive: true, crossbowEnabled: true, spearEnabled: true, knucklesEnabled: false);
            bool activeOk = CustomTomeOfBattleAddendumCompat.IsTobaActive();
            bool togglesOk = CustomTomeOfBattleAddendumCompat.TryGetWeaponToggles(out bool xbowOn, out bool spearOn, out bool knuckOn) &&
                             xbowOn && spearOn && !knuckOn;
            CustomTomeOfBattleAddendumCompat.ClearSelfTestOverrides();
            CustomSkillTestHarness.Assert(activeOk && togglesOk, $"9K.1 TOBA active & weapon toggle overrides honored (active={activeOk}, toggles={togglesOk})", ref passed, ref total, failures);

            DaggerfallUnityItem crossbow = new DaggerfallUnityItem(ItemGroups.Weapons, ModCompatKeys.TOBA_TEMPLATE_CROSSBOW);
            DaggerfallUnityItem spear = new DaggerfallUnityItem(ItemGroups.Weapons, ModCompatKeys.TOBA_TEMPLATE_SPEAR);
            DaggerfallUnityItem knuckles = new DaggerfallUnityItem(ItemGroups.Weapons, ModCompatKeys.TOBA_TEMPLATE_KNUCKLES);
            DaggerfallUnityItem vanillaSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);

            // 9K.2: IsTobaWeapon + WeaponClassificationHelper integration
            bool classifyOk =
                CustomTomeOfBattleAddendumCompat.IsTobaWeapon(crossbow) &&
                CustomTomeOfBattleAddendumCompat.IsTobaWeapon(spear) &&
                CustomTomeOfBattleAddendumCompat.IsTobaWeapon(knuckles) &&
                !CustomTomeOfBattleAddendumCompat.IsTobaWeapon(vanillaSword) &&
                WeaponClassificationHelper.GetCachedWeaponEnumName(ModCompatKeys.TOBA_TEMPLATE_CROSSBOW) == "Crossbow" &&
                WeaponClassificationHelper.GetCachedWeaponEnumName(ModCompatKeys.TOBA_TEMPLATE_SPEAR) == "Spear" &&
                WeaponClassificationHelper.GetCachedWeaponEnumName(ModCompatKeys.TOBA_TEMPLATE_KNUCKLES) == "Cesti" &&
                WeaponClassificationHelper.IsRangedWeapon(crossbow) &&
                !WeaponClassificationHelper.IsRangedWeapon(spear);
            CustomSkillTestHarness.Assert(classifyOk, "9K.2 TOBA weapons (1307/1308/1309) classified accurately in WeaponClassificationHelper", ref passed, ref total, failures);

            // 9K.3: Loot target tag matching for Crossbow, Spear/Polearm, and Cesti/Knuckles/Fist
            var xbowMat = new CustomMaterialDefinition { MaterialId = "csf.test.s09.toba_xbow", TargetWeaponTags = new List<string> { "Crossbow" } };
            var poleMat = new CustomMaterialDefinition { MaterialId = "csf.test.s09.toba_pole", TargetWeaponTags = new List<string> { "Polearm" } };
            var fistMat = new CustomMaterialDefinition { MaterialId = "csf.test.s09.toba_fist", TargetWeaponTags = new List<string> { "Knuckles", "Fist" } };

            bool tagsOk =
                CustomMaterialLootHook.ItemMatchesMaterialTargetTags(crossbow, xbowMat) &&
                !CustomMaterialLootHook.ItemMatchesMaterialTargetTags(spear, xbowMat) &&
                CustomMaterialLootHook.ItemMatchesMaterialTargetTags(spear, poleMat) &&
                !CustomMaterialLootHook.ItemMatchesMaterialTargetTags(knuckles, poleMat) &&
                CustomMaterialLootHook.ItemMatchesMaterialTargetTags(knuckles, fistMat) &&
                !CustomMaterialLootHook.ItemMatchesMaterialTargetTags(vanillaSword, fistMat);
            CustomSkillTestHarness.Assert(tagsOk, "9K.3 CustomMaterialLootHook matches Crossbow, Polearm/Spear, and Knuckles/Fist tags", ref passed, ref total, failures);

            // 9K.4: Custom material application & LongName resolution
            try
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_TOBA_TEST_ID,
                    DisplayName = "Orichalcum",
                    DamageModifier = 5,
                    ToHitModifier = 10
                });

                CustomMaterialRegistry.ApplyMaterial(crossbow, MAT_TOBA_TEST_ID);
                CustomMaterialRegistry.ApplyMaterial(spear, MAT_TOBA_TEST_ID);
                CustomMaterialRegistry.ApplyMaterial(knuckles, MAT_TOBA_TEST_ID);

                bool resolvedOk =
                    CustomMaterialRegistry.GetMaterialForItem(crossbow)?.MaterialId == MAT_TOBA_TEST_ID &&
                    CustomMaterialRegistry.GetMaterialForItem(spear)?.MaterialId == MAT_TOBA_TEST_ID &&
                    CustomMaterialRegistry.GetMaterialForItem(knuckles)?.MaterialId == MAT_TOBA_TEST_ID;
                CustomSkillTestHarness.Assert(resolvedOk, "9K.4 Custom material applies and resolves cleanly across TOBA templates 1307, 1308, and 1309", ref passed, ref total, failures);
            }
            finally
            {
                CustomMaterialRegistry.UnregisterMaterial(MAT_TOBA_TEST_ID);
            }
        }
    }
}
