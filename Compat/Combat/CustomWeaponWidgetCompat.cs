using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    /// <summary>
    /// Compatibility bridge for RedRoryOTheGlen's <b>Weapon Widget</b>
    /// (<c>GUID: 9f301f2b-298b-43d8-8f3f-c54deaa841e0</c>, <c>FPSWeaponClone</c>), ensuring custom
    /// material weapons render with blade-only atlas tinting (or <c>ScreenWeapon.Tint</c> for custom
    /// sprite overrides like Crossbow/Spear) while keeping bare-fist weapons (<c>ItemKnuckles</c>)
    /// untinted in first person and leaving pure vanilla items untouched.
    /// </summary>
    /// <seealso cref="CustomMaterialWeaponVisualHook"/>
    /// <seealso cref="CustomMaterialFpsWeaponAtlasHelper"/>
    internal static class CustomWeaponWidgetCompat
    {
        private static bool wwActiveChecked;
        private static bool wwActiveCached;
        private static bool reflectionInitialized;
        private static bool wwCustomAtlasApplied;
        private static bool? testIsActiveOverride;

        private static Mod cachedWwMod;
        private static Type fpsWeaponCloneType;
        private static FieldInfo customWeaponOverridesField;
        private static MonoBehaviour cachedCloneBehaviour;
        private static bool searchedCloneOnce;

        /// <summary>Returns <see langword="true"/> when Weapon Widget is enabled (or overridden in tests).</summary>
        internal static bool IsWeaponWidgetActive()
        {
            if (testIsActiveOverride.HasValue)
                return testIsActiveOverride.Value;

            if (!wwActiveChecked)
            {
                wwActiveChecked = true;
                cachedWwMod = ModCompatHelper.FindEnabledMod(ModCompatKeys.GUID_WEAPON_WIDGET, ModCompatKeys.MOD_WEAPON_WIDGET);
                wwActiveCached = cachedWwMod != null;
            }
            return wwActiveCached;
        }

        /// <summary>
        /// Returns <see langword="true"/> when <paramref name="weapon"/> renders as bare player fists in
        /// first person (such as TOBA <c>ItemKnuckles</c> / Cesti, template <c>1309</c>) and must never
        /// be tinted in first person.
        /// </summary>
        internal static bool ShouldSuppressFirstPersonTint(DaggerfallUnityItem weapon)
        {
            return weapon != null && weapon.TemplateIndex == ModCompatKeys.TOBA_TEMPLATE_KNUCKLES;
        }

        /// <summary>
        /// Synchronizes <c>FPSWeaponClone</c>'s custom blade-tinted atlas when holding a custom-material
        /// weapon that uses a vanilla weapon atlas, or clears any custom atlas when switching back to a
        /// pure vanilla item or custom sprite override (such as Crossbow/Spear).
        /// </summary>
        internal static void SyncWeaponWidgetVisuals(DaggerfallUnityItem specificWeapon, CustomMaterialDefinition mat)
        {
            if (!IsWeaponWidgetActive())
                return;

            MonoBehaviour clone = ResolveCloneBehaviour();
            if (clone == null)
                return;

            if (mat == null || specificWeapon == null || ShouldSuppressFirstPersonTint(specificWeapon) || HasCustomWeaponSpriteOverride(clone, specificWeapon.TemplateIndex))
            {
                ResetCloneCustomAtlas(clone);
                return;
            }

            string effectiveTintHex = !string.IsNullOrWhiteSpace(mat.WeaponTintColor)
                ? mat.WeaponTintColor
                : mat.MetalTintColor;

            if (CustomMaterialWeaponVisualHook.TryResolveWeaponTintColor(effectiveTintHex, out Color parsedTint) &&
                CustomMaterialFpsWeaponAtlasHelper.TryApplyBladeOnlyTintToStandaloneRenderer(clone, specificWeapon, mat, parsedTint))
            {
                if (!wwCustomAtlasApplied && CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"CustomWeaponWidgetCompat.SyncWeaponWidgetVisuals: applied blade-only atlas to FPSWeaponClone for '{mat.MaterialId}'.");

                wwCustomAtlasApplied = true;
                return;
            }

            ResetCloneCustomAtlas(clone);
        }

        /// <summary>Installs deterministic self-test overrides for Suite 09 Section 9J.</summary>
        internal static void SetSelfTestOverrides(bool? isActive)
        {
            testIsActiveOverride = isActive;
        }

        /// <summary>Clears self-test overrides installed by <see cref="SetSelfTestOverrides"/>.</summary>
        internal static void ClearSelfTestOverrides()
        {
            testIsActiveOverride = null;
        }

        /// <summary>Returns <see langword="true"/> if <paramref name="templateIndex"/> is registered in <c>FPSWeaponClone.customWeaponOverrides</c>.</summary>
        internal static bool HasCustomWeaponSpriteOverride(MonoBehaviour clone, int templateIndex)
        {
            if (clone == null || customWeaponOverridesField == null)
                return false;

            if (customWeaponOverridesField.GetValue(clone) is IDictionary dict)
                return dict.Contains(templateIndex);

            return false;
        }

        private static void ResetCloneCustomAtlas(MonoBehaviour clone)
        {
            if (!wwCustomAtlasApplied)
                return;

            CustomMaterialFpsWeaponAtlasHelper.ClearStandaloneRendererAtlas(clone);
            wwCustomAtlasApplied = false;
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("CustomWeaponWidgetCompat.ResetCloneCustomAtlas: cleared custom atlas on FPSWeaponClone.");
        }

        private static MonoBehaviour ResolveCloneBehaviour()
        {
            EnsureReflectionInitialized();
            if (fpsWeaponCloneType == null)
                return null;

            if (cachedCloneBehaviour == null && !searchedCloneOnce)
            {
                searchedCloneOnce = true;
                cachedCloneBehaviour = UnityEngine.Object.FindObjectOfType(fpsWeaponCloneType) as MonoBehaviour;
            }
            return cachedCloneBehaviour;
        }

        private static void EnsureReflectionInitialized()
        {
            if (reflectionInitialized)
                return;

            reflectionInitialized = true;
            fpsWeaponCloneType = ModCompatHelper.FindLoadedType(ModCompatKeys.WW_TYPE_FPS_WEAPON_CLONE);
            if (fpsWeaponCloneType != null)
                customWeaponOverridesField = fpsWeaponCloneType.GetField(ModCompatKeys.WW_FIELD_CUSTOM_WEAPON_OVERRIDES, BindingFlags.Instance | BindingFlags.NonPublic);
        }
    }
}
