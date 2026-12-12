using System;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    internal static class CustomMaterialWeaponVisualHook
    {
        private static bool appliedCustomTintLastFrame = false;

        public static void SyncScreenWeaponVisuals()
        {
            FPSWeapon screenWeapon = GameManager.Instance?.WeaponManager?.ScreenWeapon;
            if (screenWeapon == null)
                return;

            DaggerfallUnityItem specific = screenWeapon.SpecificWeapon;
            CustomMaterialDefinition mat = specific != null
                ? CustomMaterialRegistry.GetMaterialForItem(specific)
                : null;

            if (mat == null)
            {
                if (appliedCustomTintLastFrame)
                {
                    screenWeapon.Tint = Color.white;
                    CustomMaterialFpsWeaponAtlasHelper.ClearWeaponAtlas(screenWeapon);
                    appliedCustomTintLastFrame = false;
                }
                return;
            }

            if (TryResolveWeaponTintColor(mat.WeaponTintColor, out Color parsedTint))
            {
                MetalTypes targetMetal = mat.VisualMetalType != MetalTypes.None ? mat.VisualMetalType : MetalTypes.Steel;
                if (screenWeapon.MetalType != targetMetal)
                    screenWeapon.MetalType = targetMetal;

                if (CustomMaterialFpsWeaponAtlasHelper.TryApplyBladeOnlyTintToFpsWeapon(screenWeapon, mat, parsedTint))
                {
                    screenWeapon.Tint = Color.white;
                }
                else
                {
                    screenWeapon.Tint = parsedTint;
                }
                appliedCustomTintLastFrame = true;
            }
            else
            {
                if (mat.VisualMetalType != MetalTypes.None && screenWeapon.MetalType != mat.VisualMetalType)
                    screenWeapon.MetalType = mat.VisualMetalType;

                if (appliedCustomTintLastFrame)
                {
                    screenWeapon.Tint = Color.white;
                    CustomMaterialFpsWeaponAtlasHelper.ClearWeaponAtlas(screenWeapon);
                    appliedCustomTintLastFrame = false;
                }
            }
        }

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
    }
}
