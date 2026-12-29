using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Caches blade-tinted first-person weapon atlases built by
    /// <see cref="CustomMaterialFpsWeaponAtlasBuilder"/> and injects or clears them on
    /// <see cref="FPSWeapon"/> using a zero-reflection steady-state fast path.
    /// </summary>
    /// <seealso cref="CustomMaterialFpsWeaponAtlasBuilder"/>
    /// <seealso cref="CustomMaterialWeaponVisualHook"/>
    internal static class CustomMaterialFpsWeaponAtlasHelper
    {
        private static readonly Dictionary<string, CachedBladeTintedAtlas> atlasCache =
            new Dictionary<string, CachedBladeTintedAtlas>(StringComparer.OrdinalIgnoreCase);

        // Zero-reflection steady-state guard: tracks the last injected FPSWeapon state
        private static FPSWeapon lastInjectedScreenWeapon;
        private static Texture2D lastInjectedAtlasTexture;
        private static WeaponTypes lastInjectedWeaponType = WeaponTypes.None;

        private static readonly FieldInfo weaponAtlasField =
            typeof(FPSWeapon).GetField("weaponAtlas", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo currentWeaponTypeField =
            typeof(FPSWeapon).GetField("currentWeaponType", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo currentMetalTypeField =
            typeof(FPSWeapon).GetField("currentMetalType", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo weaponAnimsField =
            typeof(FPSWeapon).GetField("weaponAnims", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo customTexturesField =
            typeof(FPSWeapon).GetField("customTextures", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo animTickTimeField =
            typeof(FPSWeapon).GetField("animTickTime", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo updateWeaponMethod =
            typeof(FPSWeapon).GetMethod("UpdateWeapon", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo getAnimTickTimeMethod =
            typeof(FPSWeapon).GetMethod("GetAnimTickTime", BindingFlags.Instance | BindingFlags.NonPublic);

        private static Type fpsWeaponAtlasNestedType;
        private static PropertyInfo nestedFileNameProp;
        private static PropertyInfo nestedMetalTypeProp;
        private static PropertyInfo nestedAtlasTextureProp;
        private static PropertyInfo nestedWeaponRectsProp;
        private static PropertyInfo nestedWeaponIndicesProp;
        private static bool reflectionInitialized = false;

        /// <summary>
        /// Lazily resolves reflection metadata for <see cref="FPSWeapon"/>'s private <c>WeaponAtlas</c> struct/class.
        /// </summary>
        private static void EnsureReflectionInitialized()
        {
            if (reflectionInitialized)
                return;

            reflectionInitialized = true;
            fpsWeaponAtlasNestedType = typeof(FPSWeapon).GetNestedType("WeaponAtlas", BindingFlags.NonPublic);
            if (fpsWeaponAtlasNestedType != null)
            {
                nestedFileNameProp = fpsWeaponAtlasNestedType.GetProperty("FileName", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                nestedMetalTypeProp = fpsWeaponAtlasNestedType.GetProperty("MetalType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                nestedAtlasTextureProp = fpsWeaponAtlasNestedType.GetProperty("AtlasTexture", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                nestedWeaponRectsProp = fpsWeaponAtlasNestedType.GetProperty("WeaponRects", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                nestedWeaponIndicesProp = fpsWeaponAtlasNestedType.GetProperty("WeaponIndices", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            }
        }

        /// <summary>
        /// Applies a cached or newly built blade-tinted weapon atlas to <paramref name="screenWeapon"/>
        /// for <paramref name="mat"/>, returning <see langword="false"/> when blade-only tinting is
        /// unavailable (e.g., bows/fists or uncached raw textures) so whole-sprite tint can be used instead.
        /// </summary>
        public static bool TryApplyBladeOnlyTintToFpsWeapon(
            FPSWeapon screenWeapon,
            CustomMaterialDefinition mat,
            Color tintColor)
        {
            if (screenWeapon == null || mat == null || screenWeapon.WeaponType == WeaponTypes.None)
                return false;

            EnsureReflectionInitialized();
            if (weaponAtlasField == null || fpsWeaponAtlasNestedType == null)
                return false;

            string filename = WeaponBasics.GetWeaponFilename(screenWeapon.WeaponType);
            if (string.IsNullOrEmpty(filename))
                return false;

            CachedBladeTintedAtlas cached = GetOrBuildCachedBladeAtlas(filename, mat.MaterialId, tintColor);
            if (cached == null || cached.AtlasTexture == null)
                return false;

            // Steady-state fast path: verify DFU/third-party mods haven't replaced weaponAtlas underneath us
            if (ReferenceEquals(lastInjectedScreenWeapon, screenWeapon) &&
                ReferenceEquals(lastInjectedAtlasTexture, cached.AtlasTexture) &&
                lastInjectedWeaponType == screenWeapon.WeaponType)
            {
                object currentAtlasObj = weaponAtlasField.GetValue(screenWeapon);
                Texture2D currentTex = currentAtlasObj != null
                    ? nestedAtlasTextureProp?.GetValue(currentAtlasObj, null) as Texture2D
                    : null;
                if (ReferenceEquals(currentTex, cached.AtlasTexture))
                {
                    if (screenWeapon.Tint != Color.white)
                        screenWeapon.Tint = Color.white;
                    return true;
                }
            }

            InjectNativeWeaponAtlas(screenWeapon, filename, cached);
            lastInjectedScreenWeapon = screenWeapon;
            lastInjectedAtlasTexture = cached.AtlasTexture;
            lastInjectedWeaponType = screenWeapon.WeaponType;

            if (CustomSkillFrameworkMod.VerboseLogging)
            {
                CustomSkillFrameworkMod.LogTrace(
                    $"CustomMaterialFpsWeaponAtlasHelper.TryApplyBladeOnlyTintToFpsWeapon: applied blade-only atlas for '{filename}' (MaterialId='{mat.MaterialId}').");
            }
            return true;
        }

        /// <summary>
        /// Retrieves an existing <see cref="CachedBladeTintedAtlas"/> from <see cref="atlasCache"/> or
        /// builds and caches a new one via <see cref="CustomMaterialFpsWeaponAtlasBuilder"/>.
        /// </summary>
        internal static CachedBladeTintedAtlas GetOrBuildCachedBladeAtlas(
            string filename,
            string materialId,
            Color32 tint32)
        {
            string cacheKey = BuildCacheKey(filename, materialId, tint32);
            if (atlasCache.TryGetValue(cacheKey, out CachedBladeTintedAtlas cached) &&
                cached != null &&
                cached.AtlasTexture != null)
            {
                return cached;
            }

            cached = CustomMaterialFpsWeaponAtlasBuilder.BuildBladeTintedAtlas(filename, materialId, tint32);
            if (cached != null && cached.AtlasTexture != null)
                atlasCache[cacheKey] = cached;

            return cached;
        }

        /// <summary>
        /// Constructs a native <c>FPSWeapon.WeaponAtlas</c> instance from <paramref name="cached"/>,
        /// assigns it onto <paramref name="screenWeapon"/>, refreshes animation state, and calls <c>UpdateWeapon</c>.
        /// </summary>
        private static void InjectNativeWeaponAtlas(
            FPSWeapon screenWeapon,
            string filename,
            CachedBladeTintedAtlas cached)
        {
            object nativeAtlasObj = Activator.CreateInstance(fpsWeaponAtlasNestedType);
            nestedFileNameProp?.SetValue(nativeAtlasObj, filename, null);
            nestedMetalTypeProp?.SetValue(nativeAtlasObj, screenWeapon.MetalType, null);
            nestedAtlasTextureProp?.SetValue(nativeAtlasObj, cached.AtlasTexture, null);
            nestedWeaponRectsProp?.SetValue(nativeAtlasObj, cached.WeaponRects, null);
            nestedWeaponIndicesProp?.SetValue(nativeAtlasObj, cached.WeaponIndices, null);

            if (DaggerfallUnity.Instance != null)
                cached.AtlasTexture.filterMode = DaggerfallUnity.Instance.MaterialReader.MainFilterMode;

            weaponAtlasField.SetValue(screenWeapon, nativeAtlasObj);
            currentWeaponTypeField?.SetValue(screenWeapon, screenWeapon.WeaponType);
            currentMetalTypeField?.SetValue(screenWeapon, screenWeapon.MetalType);

            if (customTexturesField != null)
            {
                var customDict = customTexturesField.GetValue(screenWeapon) as Dictionary<int, Texture2D>;
                if (customDict != null && customDict.Count > 0)
                    customDict.Clear();
            }

            if (weaponAnimsField != null)
            {
                WeaponAnimation[] anims = (WeaponAnimation[])WeaponBasics.GetWeaponAnims(screenWeapon.WeaponType).Clone();
                weaponAnimsField.SetValue(screenWeapon, anims);
            }

            if (animTickTimeField != null && getAnimTickTimeMethod != null)
            {
                object tickObj = getAnimTickTimeMethod.Invoke(screenWeapon, null);
                if (tickObj is float tick)
                    animTickTimeField.SetValue(screenWeapon, tick);
            }

            screenWeapon.Tint = Color.white;
            updateWeaponMethod?.Invoke(screenWeapon, null);
        }

        private static void ResetFastPathGuard()
        {
            lastInjectedScreenWeapon = null;
            lastInjectedAtlasTexture = null;
            lastInjectedWeaponType = WeaponTypes.None;
            CustomMaterialStandaloneWeaponAtlasHelper.ResetFastPathGuard();
        }

        /// <summary>
        /// Clears any custom blade-tinted <c>WeaponAtlas</c> injected onto <paramref name="screenWeapon"/>
        /// so DFU reloads its default vanilla material atlas on the next weapon update.
        /// </summary>
        public static void ClearWeaponAtlas(FPSWeapon screenWeapon)
        {
            ResetFastPathGuard();
            if (screenWeapon == null || weaponAtlasField == null)
                return;

            if (weaponAtlasField.GetValue(screenWeapon) != null)
            {
                weaponAtlasField.SetValue(screenWeapon, null);
                currentWeaponTypeField?.SetValue(screenWeapon, WeaponTypes.None);
                currentMetalTypeField?.SetValue(screenWeapon, MetalTypes.None);
            }
        }

        /// <summary>
        /// Destroys and evicts all cached weapon atlas textures belonging to <paramref name="materialId"/>
        /// (called when a material definition is updated or unregistered).
        /// </summary>
        public static void InvalidateMaterial(string materialId)
        {
            if (string.IsNullOrWhiteSpace(materialId) || atlasCache.Count == 0)
                return;

            var keysToRemove = new List<string>();
            foreach (var kvp in atlasCache)
            {
                if (string.Equals(kvp.Value?.MaterialId, materialId.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    if (ReferenceEquals(lastInjectedAtlasTexture, kvp.Value.AtlasTexture))
                        ResetFastPathGuard();
                    if (kvp.Value.AtlasTexture != null)
                        UnityEngine.Object.Destroy(kvp.Value.AtlasTexture);
                    keysToRemove.Add(kvp.Key);
                }
            }

            for (int i = 0; i < keysToRemove.Count; i++)
                atlasCache.Remove(keysToRemove[i]);

            if (keysToRemove.Count > 0 && CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialFpsWeaponAtlasHelper.InvalidateMaterial: evicted {keysToRemove.Count} cached atlases for '{materialId}'.");
        }

        /// <summary>
        /// Destroys all cached blade-tinted <see cref="Texture2D"/> atlases and resets fast-path tracking.
        /// </summary>
        public static void ClearCache()
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialFpsWeaponAtlasHelper.ClearCache: destroying {atlasCache.Count} cached atlases.");
            ResetFastPathGuard();
            foreach (var kvp in atlasCache)
            {
                if (kvp.Value?.AtlasTexture != null)
                    UnityEngine.Object.Destroy(kvp.Value.AtlasTexture);
            }
            atlasCache.Clear();
        }

        private static string BuildCacheKey(string filename, string materialId, Color32 c)
        {
            return $"{filename}|{materialId}|{c.r:X2}{c.g:X2}{c.b:X2}{c.a:X2}";
        }
    }
}

