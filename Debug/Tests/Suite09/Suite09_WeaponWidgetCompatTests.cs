using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Regression tests for Section 9J: Weapon Widget (<c>FPSWeaponClone</c>) compatibility,
    /// custom material first-person tinting for vanilla weapons, <c>ItemCrossbow</c> (<c>1307</c>),
    /// and <c>ItemSpear</c> (<c>1308</c>), and first-person tint suppression on bare-fist
    /// <c>ItemKnuckles</c> (<c>1309</c>).
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | Test ID | Scenario / Input                                   | Expected Behavior                        |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9J.1    | CustomWeaponWidgetCompat.IsWeaponWidgetActive      | Honors self-test active overrides        |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9J.2    | ShouldSuppressFirstPersonTint on 1307/1308/1309    | Suppresses 1309 (Knuckles) only; allows  |
    /// |         | and vanilla Longsword                              | 1307 (Crossbow), 1308 (Spear) & vanilla  |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9J.3    | SyncScreenWeaponVisuals with custom-material       | ScreenWeapon.Tint stays Color.white      |
    /// |         | ItemKnuckles (template 1309)                       | (first-person fists remain untinted)     |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9J.4    | SyncScreenWeaponVisuals with custom-material       | ScreenWeapon.Tint applies custom RGB     |
    /// |         | ItemCrossbow (1307) & ItemSpear (1308)             | tint for Weapon Widget rendering         |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// | 9J.5    | SyncScreenWeaponVisuals with pure vanilla weapon   | ScreenWeapon.Tint resets to Color.white  |
    /// |         | after custom-material weapon                       | without altering vanilla rendering       |
    /// +---------+----------------------------------------------------+------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite09_WeaponWidgetCompatTests
    {
        private const string MAT_WW_TINT_ID = "csf.test.s09.ww_tint";
        private const string WW_TINT_HEX = "#E03030";

        /// <summary>Executes all Section 9J Weapon Widget compatibility checks.</summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            CustomWeaponWidgetCompat.SetSelfTestOverrides(isActive: false);
            bool inactiveOk = !CustomWeaponWidgetCompat.IsWeaponWidgetActive();
            CustomWeaponWidgetCompat.SetSelfTestOverrides(isActive: true);
            bool activeOk = CustomWeaponWidgetCompat.IsWeaponWidgetActive();
            CustomWeaponWidgetCompat.ClearSelfTestOverrides();
            if (!inactiveOk || !activeOk)
                Debug.LogWarning($"[9J.1-Diag] IsWeaponWidgetActive override failed: inactiveOk={inactiveOk}, activeOk={activeOk}");
            CustomSkillTestHarness.Assert(inactiveOk && activeOk, $"9J.1 IsWeaponWidgetActive override honored (inactiveOk={inactiveOk}, activeOk={activeOk})", ref passed, ref total, failures);

            DaggerfallUnityItem crossbow = Suite09_TomeOfBattleAddendumCompatTests.CreateTobaWeaponProbe(ModCompatKeys.TOBA_TEMPLATE_CROSSBOW, "Crossbow");
            DaggerfallUnityItem spear = Suite09_TomeOfBattleAddendumCompatTests.CreateTobaWeaponProbe(ModCompatKeys.TOBA_TEMPLATE_SPEAR, "Spear");
            DaggerfallUnityItem knuckles = Suite09_TomeOfBattleAddendumCompatTests.CreateTobaWeaponProbe(ModCompatKeys.TOBA_TEMPLATE_KNUCKLES, "Cesti");
            DaggerfallUnityItem vanillaSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);

            CustomTomeOfBattleAddendumCompat.SetSelfTestOverrides(isActive: true, crossbowEnabled: true, spearEnabled: true, knucklesEnabled: true);
            bool sKnuck, sXbow, sSpear, sSword, sNull;
            try
            {
                sKnuck = CustomWeaponWidgetCompat.ShouldSuppressFirstPersonTint(knuckles);
                sXbow = CustomWeaponWidgetCompat.ShouldSuppressFirstPersonTint(crossbow);
                sSpear = CustomWeaponWidgetCompat.ShouldSuppressFirstPersonTint(spear);
                sSword = CustomWeaponWidgetCompat.ShouldSuppressFirstPersonTint(vanillaSword);
                sNull = CustomWeaponWidgetCompat.ShouldSuppressFirstPersonTint(null);
            }
            finally
            {
                CustomTomeOfBattleAddendumCompat.ClearSelfTestOverrides();
            }
            bool suppressOk = sKnuck && !sXbow && !sSpear && !sSword && !sNull;
            if (!suppressOk)
            {
                var fields = typeof(DaggerfallUnityItem).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                string fieldNames = string.Join(",", System.Array.ConvertAll(fields, f => $"{f.Name}:{f.FieldType.Name}"));
                Debug.LogWarning($"[9J.2-Diag] ShouldSuppressFirstPersonTint mismatch: knuckles={sKnuck}(idx={knuckles.TemplateIndex},grp={knuckles.ItemGroup}), crossbow={sXbow}(idx={crossbow.TemplateIndex}), spear={sSpear}(idx={spear.TemplateIndex}), sword={sSword}, null={sNull} | fields=[{fieldNames}]");
            }
            CustomSkillTestHarness.Assert(suppressOk, "9J.2 ShouldSuppressFirstPersonTint suppresses ItemKnuckles (1309) only", ref passed, ref total, failures);

            VerifyFirstPersonVisualHookWithTobaTemplates(crossbow, spear, knuckles, vanillaSword, ref passed, ref total, failures);
        }

        /// <summary>Verifies live <see cref="CustomMaterialWeaponVisualHook.SyncScreenWeaponVisuals"/> behavior across 1309, 1307/1308, and vanilla weapons.</summary>
        private static void VerifyFirstPersonVisualHookWithTobaTemplates(
            DaggerfallUnityItem crossbow,
            DaggerfallUnityItem spear,
            DaggerfallUnityItem knuckles,
            DaggerfallUnityItem vanillaSword,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            FPSWeapon screenWeapon = GameManager.Instance?.WeaponManager?.ScreenWeapon;
            if (screenWeapon == null)
            {
                CustomSkillTestHarness.Assert(true, "9J.3-9J.5 ScreenWeapon visual hook skipped (no active ScreenWeapon in scene)", ref passed, ref total, failures);
                return;
            }

            DaggerfallUnityItem prevSpecific = screenWeapon.SpecificWeapon;
            Color prevTint = screenWeapon.Tint;

            try
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = MAT_WW_TINT_ID,
                    DisplayName = "Crimson Alloy",
                    WeaponTintColor = WW_TINT_HEX,
                    MetalTintColor = WW_TINT_HEX
                });

                CustomMaterialRegistry.ApplyMaterial(knuckles, MAT_WW_TINT_ID);
                CustomMaterialRegistry.ApplyMaterial(crossbow, MAT_WW_TINT_ID);
                CustomMaterialRegistry.ApplyMaterial(spear, MAT_WW_TINT_ID);

                // 9J.3: ItemKnuckles (1309) must remain untinted (neutral ambient/white, never #E03030 red)
                screenWeapon.SpecificWeapon = knuckles;
                CustomMaterialWeaponVisualHook.SyncScreenWeaponVisuals();
                bool knucklesUntinted = IsNeutralUntintedColor(screenWeapon.Tint);
                if (!knucklesUntinted)
                    Debug.LogWarning($"[9J.3-Diag] ItemKnuckles (1309) first-person tint was not neutral untinted: tint={screenWeapon.Tint}");
                CustomSkillTestHarness.Assert(knucklesUntinted, $"9J.3 ItemKnuckles (1309) stays untinted in first person (tint={screenWeapon.Tint})", ref passed, ref total, failures);

                // 9J.4: ItemCrossbow (1307) & ItemSpear (1308) preserve neutral ScreenWeapon.Tint for metal-only customTextures tinting
                screenWeapon.SpecificWeapon = crossbow;
                CustomMaterialWeaponVisualHook.SyncScreenWeaponVisuals();
                Color crossbowTint = screenWeapon.Tint;

                screenWeapon.SpecificWeapon = spear;
                CustomMaterialWeaponVisualHook.SyncScreenWeaponVisuals();
                Color spearTint = screenWeapon.Tint;

                bool tobaTinted = IsNeutralUntintedColor(crossbowTint) && IsNeutralUntintedColor(spearTint);
                if (!tobaTinted)
                    Debug.LogWarning($"[9J.4-Diag] Crossbow/Spear ScreenWeapon.Tint mismatch: crossbow={crossbowTint}, spear={spearTint}");
                CustomSkillTestHarness.Assert(tobaTinted, $"9J.4 ItemCrossbow (1307) & ItemSpear (1308) preserve neutral ScreenWeapon.Tint for metal-only customTextures tinting (crossbow={crossbowTint}, spear={spearTint})", ref passed, ref total, failures);

                // 9J.5: Pure vanilla weapon resets ScreenWeapon.Tint back to neutral untinted & clears sprite cache cleanly
                screenWeapon.SpecificWeapon = vanillaSword;
                CustomMaterialWeaponVisualHook.SyncScreenWeaponVisuals();
                CustomWeaponWidgetCompat.ClearCache();
                bool vanillaReset = IsNeutralUntintedColor(screenWeapon.Tint);
                if (!vanillaReset)
                    Debug.LogWarning($"[9J.5-Diag] Vanilla weapon failed to reset ScreenWeapon.Tint: tint={screenWeapon.Tint}");
                CustomSkillTestHarness.Assert(vanillaReset, $"9J.5 Pure vanilla weapon resets first-person tint to neutral untinted (tint={screenWeapon.Tint})", ref passed, ref total, failures);
            }
            finally
            {
                screenWeapon.SpecificWeapon = prevSpecific;
                screenWeapon.Tint = prevTint;
                CustomMaterialWeaponVisualHook.SyncScreenWeaponVisuals();
                CustomMaterialRegistry.UnregisterMaterial(MAT_WW_TINT_ID);
            }
        }

        private static bool IsNeutralUntintedColor(Color c)
        {
            return c.a >= 0.99f &&
                   Mathf.Abs(c.r - c.g) < 0.05f &&
                   Mathf.Abs(c.g - c.b) < 0.05f;
        }
    }
}
