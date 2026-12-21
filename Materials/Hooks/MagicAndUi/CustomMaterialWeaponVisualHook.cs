using System;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Synchronizes the player's first-person <see cref="FPSWeapon"/> metal type and blade-only
    /// (or fallback whole-sprite) tint color with the equipped weapon's <see cref="CustomMaterialDefinition"/>.
    /// </summary>
    /// <seealso cref="CustomMaterialFpsWeaponAtlasHelper"/>
    /// <seealso cref="CustomMaterialFpsWeaponAtlasBuilder"/>
    internal static class CustomMaterialWeaponVisualHook
    {
        private static bool appliedCustomTintLastFrame = false;

        /// <summary>
        /// Updates the active <see cref="FPSWeapon"/> visuals on each frame, restoring default
        /// white tint and clearing any custom weapon atlas when switching back to a vanilla weapon.
        /// </summary>
        public static void SyncScreenWeaponVisuals()
        {
            FPSWeapon screenWeapon = GameManager.Instance?.WeaponManager?.ScreenWeapon;
            if (screenWeapon == null)
                return;

            DaggerfallUnityItem specific = screenWeapon.SpecificWeapon;
            CustomMaterialDefinition mat = specific != null
                ? CustomMaterialRegistry.GetMaterialForItem(specific)
                : null;

            if (mat == null || CustomWeaponWidgetCompat.ShouldSuppressFirstPersonTint(specific))
            {
                ResetScreenWeaponCustomTint(screenWeapon);
                CustomWeaponWidgetCompat.SyncWeaponWidgetVisuals(specific, null);
                CustomTomeOfBattleCompat.SyncOffHandWeaponVisuals();
                return;
            }

            ApplyCustomWeaponVisuals(screenWeapon, specific, mat);
            CustomWeaponWidgetCompat.SyncWeaponWidgetVisuals(specific, mat);
            CustomTomeOfBattleCompat.SyncOffHandWeaponVisuals();
        }

        /// <summary>
        /// Parses a CSS/Unity hex or named color string (with or without leading <c>#</c>) into a <see cref="Color"/>.
        /// </summary>
        public static bool TryResolveWeaponTintColor(string rawColor, out Color color)
        {
            color = Color.white;
            if (string.IsNullOrWhiteSpace(rawColor))
                return false;

            string trimmed = rawColor.Trim();
            if (ColorUtility.TryParseHtmlString(trimmed, out color))
                return true;

            if (!trimmed.StartsWith("#", StringComparison.Ordinal) &&
                ColorUtility.TryParseHtmlString("#" + trimmed, out color))
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// Applies <paramref name="mat"/>'s visual metal type and blade-only (or fallback whole-sprite)
        /// tint to <paramref name="screenWeapon"/>, delegating third-party custom-sprite weapons
        /// (such as <c>TOBA</c> Crossbow/Spear) to their compatibility visual bridge.
        /// </summary>
        private static void ApplyCustomWeaponVisuals(
            FPSWeapon screenWeapon,
            DaggerfallUnityItem specificWeapon,
            CustomMaterialDefinition mat)
        {
            string effectiveTintHex = !string.IsNullOrWhiteSpace(mat.WeaponTintColor)
                ? mat.WeaponTintColor
                : mat.MetalTintColor;

            if (TryResolveWeaponTintColor(effectiveTintHex, out Color parsedTint))
            {
                if (CustomTomeOfBattleAddendumVisualBridge.TryApplyFirstPersonVisuals(screenWeapon, specificWeapon))
                {
                    appliedCustomTintLastFrame = true;
                    return;
                }

                if (mat.VisualMetalType != MetalTypes.None && screenWeapon.MetalType != mat.VisualMetalType)
                    screenWeapon.MetalType = mat.VisualMetalType;

                bool appliedBladeAtlas = CustomMaterialFpsWeaponAtlasHelper.TryApplyBladeOnlyTintToFpsWeapon(screenWeapon, mat, parsedTint);
                if (!appliedBladeAtlas && mat.VisualMetalType == MetalTypes.None && screenWeapon.MetalType != MetalTypes.Steel)
                    screenWeapon.MetalType = MetalTypes.Steel;

                screenWeapon.Tint = appliedBladeAtlas ? Color.white : parsedTint;
                appliedCustomTintLastFrame = true;
                return;
            }

            if (mat.VisualMetalType != MetalTypes.None && screenWeapon.MetalType != mat.VisualMetalType)
                screenWeapon.MetalType = mat.VisualMetalType;

            ResetScreenWeaponCustomTint(screenWeapon);
        }

        /// <summary>
        /// Restores default white sprite tint and clears any cached custom blade atlas on <paramref name="screenWeapon"/>.
        /// </summary>
        private static void ResetScreenWeaponCustomTint(FPSWeapon screenWeapon)
        {
            if (!appliedCustomTintLastFrame)
                return;

            screenWeapon.Tint = Color.white;
            CustomMaterialFpsWeaponAtlasHelper.ClearWeaponAtlas(screenWeapon);
            appliedCustomTintLastFrame = false;
        }
    }
}
