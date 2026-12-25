using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Compatibility bridge for RedRoryOTheGlen's <b>Weapon Widget</b>
    /// (<c>GUID: 9f301f2b-298b-43d8-8f3f-c54deaa841e0</c>, <c>FPSWeaponClone</c>), ensuring custom
    /// material weapons render with blade-only atlas tinting (or metal-only RGB sprite tinting for
    /// custom sprite overrides like Crossbow/Spear) while keeping bare-fist weapons (<c>ItemKnuckles</c>)
    /// untinted in first person and leaving pure vanilla items untouched.
    /// </summary>
    /// <seealso cref="CustomMaterialWeaponVisualHook"/>
    /// <seealso cref="CustomMaterialFpsWeaponAtlasHelper"/>
    internal static class CustomWeaponWidgetCompat
    {
        private const BindingFlags PRIVATE_INSTANCE_FLAGS = BindingFlags.Instance | BindingFlags.NonPublic;

        private static bool wwActiveChecked;
        private static bool wwActiveCached;
        private static bool reflectionInitialized;
        private static bool wwCustomAtlasApplied;
        private static bool? testIsActiveOverride;

        private static Type fpsWeaponCloneType;
        private static FieldInfo customWeaponOverridesField;
        private static FieldInfo customTexturesField;
        private static FieldInfo currentTemplateIndexField;
        private static FieldInfo curCustomTextureField;
        private static MonoBehaviour cachedCloneBehaviour;
        private static bool searchedCloneOnce;
        private static string lastAppliedSpriteTintKey;
        private static Dictionary<int, Texture2D> lastTintedLiveDictionary;

        /// <summary>
        /// Returns <see langword="true"/> when Weapon Widget is enabled in <c>ModManager</c>
        /// (or explicitly overridden via <see cref="SetSelfTestOverrides"/>).
        /// </summary>
        /// <returns><see langword="true"/> if Weapon Widget is active; otherwise <see langword="false"/>.</returns>
        internal static bool IsWeaponWidgetActive()
        {
            if (testIsActiveOverride.HasValue)
                return testIsActiveOverride.Value;

            if (!wwActiveChecked)
            {
                wwActiveChecked = true;
                wwActiveCached = ModCompatHelper.FindEnabledMod(ModCompatKeys.GUID_WEAPON_WIDGET, ModCompatKeys.MOD_WEAPON_WIDGET) != null;

                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"CustomWeaponWidgetCompat.IsWeaponWidgetActive: detected={wwActiveCached}.");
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

            if (mat == null || specificWeapon == null || ShouldSuppressFirstPersonTint(specificWeapon))
            {
                lastAppliedSpriteTintKey = null;
                lastTintedLiveDictionary = null;
                ResetCloneCustomAtlas(clone);
                return;
            }

            string effectiveTintHex = !string.IsNullOrWhiteSpace(mat.WeaponTintColor)
                ? mat.WeaponTintColor
                : mat.MetalTintColor;

            if (!CustomMaterialWeaponVisualHook.TryResolveWeaponTintColor(effectiveTintHex, out Color parsedTint))
            {
                lastAppliedSpriteTintKey = null;
                lastTintedLiveDictionary = null;
                ResetCloneCustomAtlas(clone);
                return;
            }

            if (HasCustomWeaponSpriteOverride(clone, specificWeapon.TemplateIndex))
            {
                ResetCloneCustomAtlas(clone);
                SyncCustomSpriteOverrideTextures(clone, specificWeapon, mat, parsedTint);
                return;
            }

            lastAppliedSpriteTintKey = null;
            lastTintedLiveDictionary = null;
            if (CustomMaterialStandaloneWeaponAtlasHelper.TryApplyBladeOnlyTintToStandaloneRenderer(clone, specificWeapon, mat, parsedTint))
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

            CustomMaterialStandaloneWeaponAtlasHelper.ClearStandaloneRendererAtlas(clone);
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

        /// <summary>
        /// Replaces <c>FPSWeaponClone.customTextures</c> frames with cached metal-only RGB-tinted
        /// copies so custom sprite weapons (<c>Crossbow</c>, <c>Spear</c>) keep wooden shafts/stocks
        /// and hands natural while tinting metallic blades and prods.
        /// </summary>
        /// <param name="clone">Active <c>FPSWeaponClone</c> component instance.</param>
        /// <param name="weapon">Equipped custom-material weapon item.</param>
        /// <param name="mat">Resolved custom material definition.</param>
        /// <param name="parsedTint">Parsed RGB tint color.</param>
        private static void SyncCustomSpriteOverrideTextures(
            MonoBehaviour clone,
            DaggerfallUnityItem weapon,
            CustomMaterialDefinition mat,
            Color parsedTint)
        {
            if (customTexturesField == null || currentTemplateIndexField == null)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("CustomWeaponWidgetCompat.SyncCustomSpriteOverrideTextures: early exit (missing customTextures or currentTemplateIndex field).");
                return;
            }

            // Wait until FPSWeaponClone.OnGUI has completed LoadWeaponAtlas() for this weapon template
            if (!(currentTemplateIndexField.GetValue(clone) is int loadedTemplate) || loadedTemplate != weapon.TemplateIndex)
                return;

            var liveTextures = customTexturesField.GetValue(clone) as Dictionary<int, Texture2D>;
            if (liveTextures == null || liveTextures.Count == 0)
                return;

            Color32 c32 = parsedTint;
            string cacheKey = $"{mat.MaterialId}|{weapon.TemplateIndex}|{(weapon.IsEnchanted ? 1 : 0)}|{c32.r:X2}{c32.g:X2}{c32.b:X2}";
            if (ReferenceEquals(lastTintedLiveDictionary, liveTextures) &&
                string.Equals(lastAppliedSpriteTintKey, cacheKey, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            Dictionary<int, Texture2D> tintedDict = WeaponWidgetSpriteTintHelper.GetOrBuildTintedSpriteSet(
                cacheKey,
                liveTextures,
                weapon.TemplateIndex,
                parsedTint);

            // Swap curCustomTexture before overwriting liveTextures so the active frame updates immediately
            ReplaceActiveCustomTextureIfMatched(clone, liveTextures, tintedDict);

            foreach (var kvp in tintedDict)
                liveTextures[kvp.Key] = kvp.Value;

            lastTintedLiveDictionary = liveTextures;
            lastAppliedSpriteTintKey = cacheKey;
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomWeaponWidgetCompat.SyncCustomSpriteOverrideTextures: applied metal-only sprite tint for '{cacheKey}'.");
        }

        /// <summary>
        /// Updates <c>FPSWeaponClone.curCustomTexture</c> when it still references one of the untinted
        /// frames in <paramref name="liveTextures"/> so the currently rendered frame reflects the tint immediately.
        /// </summary>
        /// <param name="clone">Active <c>FPSWeaponClone</c> component instance.</param>
        /// <param name="liveTextures">Live untinted frame dictionary currently held by <paramref name="clone"/>.</param>
        /// <param name="tintedDict">Tinted replacement frames keyed by frame index.</param>
        private static void ReplaceActiveCustomTextureIfMatched(
            MonoBehaviour clone,
            Dictionary<int, Texture2D> liveTextures,
            Dictionary<int, Texture2D> tintedDict)
        {
            if (curCustomTextureField == null || !(curCustomTextureField.GetValue(clone) is Texture2D activeTex) || activeTex == null)
                return;

            foreach (var kvp in liveTextures)
            {
                if (ReferenceEquals(kvp.Value, activeTex) && tintedDict.TryGetValue(kvp.Key, out Texture2D tintedActive))
                {
                    curCustomTextureField.SetValue(clone, tintedActive);
                    break;
                }
            }
        }

        /// <summary>Clears cached tinted sprite override textures and resets sprite sync state.</summary>
        internal static void ClearCache()
        {
            lastAppliedSpriteTintKey = null;
            lastTintedLiveDictionary = null;
            WeaponWidgetSpriteTintHelper.ClearCache();
        }

        /// <summary>
        /// Lazily resolves <c>FPSWeaponClone</c> reflection fields once per session.
        /// </summary>
        private static void EnsureReflectionInitialized()
        {
            if (reflectionInitialized)
                return;

            reflectionInitialized = true;
            fpsWeaponCloneType = ModCompatHelper.FindLoadedType(ModCompatKeys.WW_TYPE_FPS_WEAPON_CLONE);
            if (fpsWeaponCloneType == null)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("CustomWeaponWidgetCompat.EnsureReflectionInitialized: FPSWeaponClone type not found.");
                return;
            }

            customWeaponOverridesField = fpsWeaponCloneType.GetField(ModCompatKeys.WW_FIELD_CUSTOM_WEAPON_OVERRIDES, PRIVATE_INSTANCE_FLAGS);
            customTexturesField = fpsWeaponCloneType.GetField(ModCompatKeys.TOB_FIELD_CUSTOM_TEXTURES, PRIVATE_INSTANCE_FLAGS);
            currentTemplateIndexField = fpsWeaponCloneType.GetField(ModCompatKeys.WW_FIELD_CURRENT_TEMPLATE_INDEX, PRIVATE_INSTANCE_FLAGS);
            curCustomTextureField = fpsWeaponCloneType.GetField(ModCompatKeys.WW_FIELD_CUR_CUSTOM_TEXTURE, PRIVATE_INSTANCE_FLAGS);

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomWeaponWidgetCompat.EnsureReflectionInitialized: resolved fields (overrides={customWeaponOverridesField != null}, textures={customTexturesField != null}, templateIdx={currentTemplateIndexField != null}, curTex={curCustomTextureField != null}).");
        }
    }
}
