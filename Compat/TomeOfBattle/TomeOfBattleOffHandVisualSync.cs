using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Synchronizes Tome of Battle's off-hand <c>FPSWeaponStandalone</c> renderer with any custom
    /// material equipped in the off-hand slot and ensures TOB's bow trajectory <see cref="LineRenderer"/>
    /// uses a valid fallback shader rather than <c>Hidden/InternalErrorShader</c>.
    /// </summary>
    internal static class TomeOfBattleOffHandVisualSync
    {
        private static bool offHandCustomAtlasApplied;
        private static bool trajectoryShaderChecked;

        /// <summary>
        /// Updates TOB's off-hand standalone weapon renderer atlas when an off-hand weapon has a custom
        /// material, or clears the custom atlas when unequipped or switched to a vanilla material.
        /// </summary>
        internal static void SyncOffHandRenderer(
            MonoBehaviour offHandRenderer,
            FieldInfo standaloneSpecificWeaponField)
        {
            if (offHandRenderer == null || !offHandRenderer.enabled)
            {
                ResetOffHandRendererState(offHandRenderer);
                return;
            }

            DaggerfallUnityItem offHandWeapon = standaloneSpecificWeaponField?.GetValue(offHandRenderer) as DaggerfallUnityItem;
            CustomMaterialDefinition mat = offHandWeapon != null
                ? CustomMaterialRegistry.GetMaterialForItem(offHandWeapon)
                : null;

            if (mat == null)
            {
                ResetOffHandRendererState(offHandRenderer);
                return;
            }

            ApplyCustomVisualsToOffHandRenderer(offHandRenderer, offHandWeapon, mat);
        }

        /// <summary>
        /// Replaces <c>Hidden/InternalErrorShader</c> on TOB's bow trajectory <see cref="LineRenderer"/>
        /// once per session so the aiming arc renders properly instead of magenta.
        /// </summary>
        internal static void EnsureTrajectoryLineRendererShaderValid(object wfInstance, FieldInfo lineRendererField)
        {
            if (trajectoryShaderChecked || wfInstance == null || lineRendererField == null)
                return;

            var lr = lineRendererField.GetValue(wfInstance) as LineRenderer;
            if (lr == null)
                return;

            trajectoryShaderChecked = true;
            Material mat = lr.sharedMaterial;
            if (mat == null || mat.shader == null || mat.shader.name == ModCompatKeys.UNITY_SHADER_INTERNAL_ERROR)
            {
                Shader fallbackShader = Shader.Find(ModCompatKeys.UNITY_SHADER_SPRITES_DEFAULT)
                    ?? Shader.Find(ModCompatKeys.UNITY_SHADER_UNLIT_COLOR);
                if (fallbackShader != null)
                {
                    lr.material = new Material(fallbackShader);
                    lr.startColor = new Color(1f, 0.85f, 0.25f, 0.35f);
                    lr.endColor = new Color(1f, 0.35f, 0.15f, 1f);
                    if (CustomSkillFrameworkMod.VerboseLogging)
                        CustomSkillFrameworkMod.LogTrace("TomeOfBattleOffHandVisualSync.EnsureTrajectoryLineRendererShaderValid: applied fallback shader to TOB trajectory LineRenderer.");
                }
            }
        }

        /// <summary>Applies blade-only custom RGB tinting directly to <c>OffHandRenderer.weaponAtlas</c>.</summary>
        private static void ApplyCustomVisualsToOffHandRenderer(
            MonoBehaviour offHandRenderer,
            DaggerfallUnityItem offHandWeapon,
            CustomMaterialDefinition mat)
        {
            // Leave OffHandRenderer.currentMetalType untouched so WeaponFeatures.LateUpdate() does not
            // see a mismatch against ItemHelper.ConvertItemMaterialToAPIMetalType(offHandWeapon) and
            // rebuild a 2048x2048 atlas every frame; swap OffHandRenderer.weaponAtlas directly instead.
            string effectiveTintHex = !string.IsNullOrWhiteSpace(mat.WeaponTintColor)
                ? mat.WeaponTintColor
                : mat.MetalTintColor;

            if (CustomMaterialWeaponVisualHook.TryResolveWeaponTintColor(effectiveTintHex, out Color parsedTint) &&
                CustomMaterialStandaloneWeaponAtlasHelper.TryApplyBladeOnlyTintToStandaloneRenderer(offHandRenderer, offHandWeapon, mat, parsedTint))
            {
                if (!offHandCustomAtlasApplied && CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"TomeOfBattleOffHandVisualSync.ApplyCustomVisualsToOffHandRenderer: applied custom atlas for '{mat.MaterialId}'.");

                offHandCustomAtlasApplied = true;
            }
            else if (offHandCustomAtlasApplied)
            {
                ResetOffHandRendererState(offHandRenderer);
            }
        }

        /// <summary>Clears any custom atlas override from <paramref name="offHandRenderer"/> on state transition.</summary>
        private static void ResetOffHandRendererState(MonoBehaviour offHandRenderer)
        {
            if (!offHandCustomAtlasApplied)
                return;

            CustomMaterialStandaloneWeaponAtlasHelper.ClearStandaloneRendererAtlas(offHandRenderer);
            offHandCustomAtlasApplied = false;
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("TomeOfBattleOffHandVisualSync.ResetOffHandRendererState: cleared off-hand custom atlas.");
        }
    }
}
