using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings;

namespace CustomSkillFramework
{
    /// <summary>
    /// Compatibility bridge for RedRoryOTheGlen &amp; SamTheSalmon's <b>Tome of Battle Addendum</b>
    /// (<c>GUID: 6822ca28-0f8c-4bcd-9347-50ba0a2419d6</c>), exposing active weapon toggles
    /// (<c>Crossbow</c> 1307, <c>Spear</c> 1308, <c>Knuckles</c>/Cesti 1309) and loot/classification
    /// tag resolution for TOBA custom weapon templates.
    /// </summary>
    /// <seealso cref="WeaponClassificationHelper"/>
    /// <seealso cref="CustomMaterialLootHook"/>
    /// <seealso cref="CustomTomeOfBattleAddendumVisualBridge"/>
    internal static class CustomTomeOfBattleAddendumCompat
    {
        private static bool tobaActiveChecked;
        private static bool tobaActiveCached;
        private static Mod cachedTobaMod;

        private static bool? testIsActiveOverride;
        private static bool? testCrossbowEnabledOverride;
        private static bool? testSpearEnabledOverride;
        private static bool? testKnucklesEnabledOverride;

        /// <summary>Returns <see langword="true"/> when Tome of Battle Addendum is enabled (or overridden for self-tests).</summary>
        internal static bool IsTobaActive()
        {
            if (testIsActiveOverride.HasValue)
                return testIsActiveOverride.Value;

            if (!tobaActiveChecked)
            {
                tobaActiveChecked = true;
                cachedTobaMod = ModCompatHelper.FindEnabledMod(
                    ModCompatKeys.GUID_TOME_OF_BATTLE_ADDENDUM,
                    ModCompatKeys.MOD_TOME_OF_BATTLE_ADDENDUM);
                tobaActiveCached = cachedTobaMod != null;
            }
            return tobaActiveCached;
        }

        /// <summary>Reads TOBA's active <c>Crossbow</c>, <c>Spear</c>, and <c>Knuckles</c> <c>Enabled</c> flags.</summary>
        internal static bool TryGetWeaponToggles(
            out bool crossbowEnabled,
            out bool spearEnabled,
            out bool knucklesEnabled)
        {
            crossbowEnabled = false;
            spearEnabled = false;
            knucklesEnabled = false;

            if (testCrossbowEnabledOverride.HasValue || testSpearEnabledOverride.HasValue || testKnucklesEnabledOverride.HasValue)
            {
                crossbowEnabled = testCrossbowEnabledOverride ?? false;
                spearEnabled = testSpearEnabledOverride ?? false;
                knucklesEnabled = testKnucklesEnabledOverride ?? false;
                return true;
            }

            if (!IsTobaActive() || cachedTobaMod == null || !ModCompatHelper.TryGetSettings(cachedTobaMod, out ModSettings settings))
                return false;

            ModCompatHelper.TryGetBool(settings, ModCompatKeys.TOBA_SECTION_CROSSBOW, ModCompatKeys.TOBA_KEY_ENABLED, out crossbowEnabled);
            ModCompatHelper.TryGetBool(settings, ModCompatKeys.TOBA_SECTION_SPEAR, ModCompatKeys.TOBA_KEY_ENABLED, out spearEnabled);
            ModCompatHelper.TryGetBool(settings, ModCompatKeys.TOBA_SECTION_KNUCKLES, ModCompatKeys.TOBA_KEY_ENABLED, out knucklesEnabled);
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomTomeOfBattleAddendumCompat.TryGetWeaponToggles: crossbow={crossbowEnabled}, spear={spearEnabled}, knuckles={knucklesEnabled}.");
            return true;
        }

        /// <summary>Returns <see langword="true"/> when <paramref name="item"/> is one of TOBA's custom weapons (1307, 1308, or 1309).</summary>
        internal static bool IsTobaWeapon(DaggerfallUnityItem item)
        {
            if (item == null || item.ItemGroup != ItemGroups.Weapons)
                return false;

            int idx = item.TemplateIndex;
            return idx == ModCompatKeys.TOBA_TEMPLATE_CROSSBOW ||
                   idx == ModCompatKeys.TOBA_TEMPLATE_SPEAR ||
                   idx == ModCompatKeys.TOBA_TEMPLATE_KNUCKLES;
        }

        /// <summary>Resolves the canonical weapon classification name (<c>Crossbow</c>, <c>Spear</c>, or <c>Cesti</c>) for a TOBA template index.</summary>
        internal static bool TryGetWeaponClassificationName(int templateIndex, out string name)
        {
            switch (templateIndex)
            {
                case ModCompatKeys.TOBA_TEMPLATE_CROSSBOW:
                    name = ModCompatKeys.TOBA_NAME_CROSSBOW;
                    return true;
                case ModCompatKeys.TOBA_TEMPLATE_SPEAR:
                    name = ModCompatKeys.TOBA_NAME_SPEAR;
                    return true;
                case ModCompatKeys.TOBA_TEMPLATE_KNUCKLES:
                    name = ModCompatKeys.TOBA_NAME_CESTI;
                    return true;
                default:
                    name = null;
                    return false;
            }
        }

        /// <summary>Returns <see langword="true"/> when <paramref name="weapon"/> is a ranged TOBA weapon (<c>Crossbow</c> 1307).</summary>
        internal static bool IsRangedTobaWeapon(DaggerfallUnityItem weapon)
        {
            return weapon != null &&
                   weapon.ItemGroup == ItemGroups.Weapons &&
                   weapon.TemplateIndex == ModCompatKeys.TOBA_TEMPLATE_CROSSBOW;
        }

        /// <summary>
        /// Resolves expanded loot/target tag keywords for TOBA weapons (e.g. <c>"Crossbow Bow Ranged"</c>,
        /// <c>"Spear Polearm LongBlade"</c>, or <c>"Cesti Cestus Knuckles Fist HandToHand Unarmed Blunt Warhammer"</c>).
        /// </summary>
        internal static bool TryGetLootTagKeywords(DaggerfallUnityItem item, out string tagKeywords)
        {
            tagKeywords = null;
            if (!IsTobaWeapon(item))
                return false;

            switch (item.TemplateIndex)
            {
                case ModCompatKeys.TOBA_TEMPLATE_CROSSBOW:
                    tagKeywords = ModCompatKeys.TOBA_TAGS_CROSSBOW;
                    return true;
                case ModCompatKeys.TOBA_TEMPLATE_SPEAR:
                    tagKeywords = ModCompatKeys.TOBA_TAGS_SPEAR;
                    return true;
                case ModCompatKeys.TOBA_TEMPLATE_KNUCKLES:
                    tagKeywords = ModCompatKeys.TOBA_TAGS_KNUCKLES;
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Installs deterministic self-test overrides for Suite 09 Section 9K.</summary>
        internal static void SetSelfTestOverrides(
            bool? isActive,
            bool? crossbowEnabled,
            bool? spearEnabled,
            bool? knucklesEnabled)
        {
            testIsActiveOverride = isActive;
            testCrossbowEnabledOverride = crossbowEnabled;
            testSpearEnabledOverride = spearEnabled;
            testKnucklesEnabledOverride = knucklesEnabled;
        }

        /// <summary>Clears self-test overrides installed by <see cref="SetSelfTestOverrides"/>.</summary>
        internal static void ClearSelfTestOverrides()
        {
            testIsActiveOverride = null;
            testCrossbowEnabledOverride = null;
            testSpearEnabledOverride = null;
            testKnucklesEnabledOverride = null;
        }
    }
}
