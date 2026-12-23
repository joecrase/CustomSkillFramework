using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Injects and clears blade-tinted <c>WeaponAtlas</c> textures onto third-party standalone
    /// first-person weapon renderers (such as Tome of Battle's off-hand <c>FPSWeaponStandalone</c>
    /// and Weapon Widget's <c>FPSWeaponClone</c>).
    /// </summary>
    /// <seealso cref="CustomMaterialFpsWeaponAtlasHelper"/>
    /// <seealso cref="TomeOfBattleOffHandVisualSync"/>
    internal static class CustomMaterialStandaloneWeaponAtlasHelper
    {
        private const BindingFlags PRIVATE_INSTANCE_FLAGS = BindingFlags.Instance | BindingFlags.NonPublic;
        private const BindingFlags ANY_INSTANCE_PROP_FLAGS = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private sealed class StandaloneRendererReflectionCache
        {
            public FieldInfo AtlasField;
            public FieldInfo CurrentWeaponTypeField;
            public FieldInfo CurrentMetalTypeField;
            public FieldInfo CurrentTemplateIndexField;
            public FieldInfo WeaponAnimsField;
            public FieldInfo ScreenWeaponField;
            public Type NestedAtlasType;
            public PropertyInfo FileNameProp;
            public PropertyInfo MetalTypeProp;
            public PropertyInfo AtlasTextureProp;
            public PropertyInfo WeaponRectsProp;
            public PropertyInfo WeaponIndicesProp;
            public FieldInfo CustomTexturesField;
            public MethodInfo UpdateWeaponMethod;
        }

        private static readonly Dictionary<Type, StandaloneRendererReflectionCache> standaloneReflectionCache =
            new Dictionary<Type, StandaloneRendererReflectionCache>();

        private static MonoBehaviour lastStandaloneRenderer;
        private static Texture2D lastStandaloneAtlasTexture;
        private static DaggerfallUnityItem lastStandaloneWeapon;
        private static WeaponTypes lastStandaloneWeaponType = WeaponTypes.None;

        /// <summary>
        /// Resets the zero-reflection steady-state guard for standalone renderers.
        /// </summary>
        internal static void ResetFastPathGuard()
        {
            lastStandaloneRenderer = null;
            lastStandaloneAtlasTexture = null;
            lastStandaloneWeapon = null;
            lastStandaloneWeaponType = WeaponTypes.None;
        }

        /// <summary>
        /// Applies a cached or newly built blade-tinted <c>WeaponAtlas</c> onto a third-party standalone
        /// weapon renderer for <paramref name="weapon"/>.
        /// </summary>
        /// <param name="renderer">Standalone first-person renderer component (<c>FPSWeaponStandalone</c> or <c>FPSWeaponClone</c>).</param>
        /// <param name="weapon">Equipped custom-material weapon item.</param>
        /// <param name="mat">Resolved custom material definition.</param>
        /// <param name="tintColor">Parsed blade RGB tint color.</param>
        /// <returns><see langword="true"/> if the custom blade-tinted atlas is active on <paramref name="renderer"/>; otherwise <see langword="false"/>.</returns>
        internal static bool TryApplyBladeOnlyTintToStandaloneRenderer(
            MonoBehaviour renderer,
            DaggerfallUnityItem weapon,
            CustomMaterialDefinition mat,
            Color tintColor)
        {
            if (renderer == null || weapon == null || mat == null || DaggerfallUnity.Instance == null)
                return false;

            WeaponTypes weaponType = DaggerfallUnity.Instance.ItemHelper.ConvertItemToAPIWeaponType(weapon);
            if (weaponType == WeaponTypes.None)
                return false;

            string filename = WeaponBasics.GetWeaponFilename(weaponType);
            if (string.IsNullOrEmpty(filename))
                return false;

            CachedBladeTintedAtlas cached = CustomMaterialFpsWeaponAtlasHelper.GetOrBuildCachedBladeAtlas(filename, mat.MaterialId, tintColor);
            if (cached == null || cached.AtlasTexture == null)
                return false;

            StandaloneRendererReflectionCache meta = GetOrCreateStandaloneReflection(renderer.GetType());
            if (meta.AtlasField == null || meta.NestedAtlasType == null)
                return false;

            if (IsStandaloneAtlasAlreadySynced(renderer, meta, cached, weapon, weaponType))
                return true;

            MetalTypes targetMetal = ResolveTargetMetalType(renderer, meta, mat);
            InjectNativeStandaloneAtlas(renderer, meta, cached, weapon, weaponType, filename, targetMetal);

            lastStandaloneRenderer = renderer;
            lastStandaloneAtlasTexture = cached.AtlasTexture;
            lastStandaloneWeapon = weapon;
            lastStandaloneWeaponType = weaponType;

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialStandaloneWeaponAtlasHelper.TryApplyBladeOnlyTintToStandaloneRenderer: applied '{filename}' for '{mat.MaterialId}' on '{renderer.GetType().Name}'.");

            return true;
        }

        private static bool IsStandaloneAtlasAlreadySynced(
            MonoBehaviour renderer,
            StandaloneRendererReflectionCache meta,
            CachedBladeTintedAtlas cached,
            DaggerfallUnityItem weapon,
            WeaponTypes weaponType)
        {
            if (!ReferenceEquals(lastStandaloneRenderer, renderer) ||
                !ReferenceEquals(lastStandaloneAtlasTexture, cached.AtlasTexture) ||
                !ReferenceEquals(lastStandaloneWeapon, weapon) ||
                lastStandaloneWeaponType != weaponType)
            {
                return false;
            }

            object currentAtlasObj = meta.AtlasField.GetValue(renderer);
            Texture2D currentTex = currentAtlasObj != null
                ? meta.AtlasTextureProp?.GetValue(currentAtlasObj, null) as Texture2D
                : null;
            return ReferenceEquals(currentTex, cached.AtlasTexture);
        }

        private static MetalTypes ResolveTargetMetalType(
            MonoBehaviour renderer,
            StandaloneRendererReflectionCache meta,
            CustomMaterialDefinition mat)
        {
            FPSWeapon linkedScreenWep = meta.ScreenWeaponField?.GetValue(renderer) as FPSWeapon;
            if (linkedScreenWep != null)
                return linkedScreenWep.MetalType;

            return mat.VisualMetalType != MetalTypes.None ? mat.VisualMetalType : MetalTypes.Steel;
        }

        private static void InjectNativeStandaloneAtlas(
            MonoBehaviour renderer,
            StandaloneRendererReflectionCache meta,
            CachedBladeTintedAtlas cached,
            DaggerfallUnityItem weapon,
            WeaponTypes weaponType,
            string filename,
            MetalTypes targetMetal)
        {
            object nativeAtlas = Activator.CreateInstance(meta.NestedAtlasType);
            meta.FileNameProp?.SetValue(nativeAtlas, filename, null);
            meta.MetalTypeProp?.SetValue(nativeAtlas, targetMetal, null);
            meta.AtlasTextureProp?.SetValue(nativeAtlas, cached.AtlasTexture, null);
            meta.WeaponRectsProp?.SetValue(nativeAtlas, cached.WeaponRects, null);
            meta.WeaponIndicesProp?.SetValue(nativeAtlas, cached.WeaponIndices, null);

            cached.AtlasTexture.filterMode = DaggerfallUnity.Instance.MaterialReader.MainFilterMode;
            meta.AtlasField.SetValue(renderer, nativeAtlas);
            meta.CurrentWeaponTypeField?.SetValue(renderer, weaponType);
            meta.CurrentMetalTypeField?.SetValue(renderer, targetMetal);
            meta.CurrentTemplateIndexField?.SetValue(renderer, weapon.TemplateIndex);
            meta.WeaponAnimsField?.SetValue(renderer, (WeaponAnimation[])WeaponBasics.GetWeaponAnims(weaponType).Clone());

            // Clear customTextures so standalone renderers use the injected blade-tinted atlas instead of stale custom frames
            if (meta.CustomTexturesField?.GetValue(renderer) is Dictionary<int, Texture2D> customDict && customDict.Count > 0)
                customDict.Clear();

            meta.UpdateWeaponMethod?.Invoke(renderer, null);
        }

        /// <summary>
        /// Clears any custom <c>WeaponAtlas</c> injected onto a third-party standalone weapon renderer.
        /// </summary>
        /// <param name="renderer">Standalone first-person renderer component to reset.</param>
        internal static void ClearStandaloneRendererAtlas(MonoBehaviour renderer)
        {
            ResetFastPathGuard();
            if (renderer == null)
                return;

            StandaloneRendererReflectionCache meta = GetOrCreateStandaloneReflection(renderer.GetType());
            if (meta.AtlasField != null && meta.AtlasField.GetValue(renderer) != null)
            {
                meta.AtlasField.SetValue(renderer, null);
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"CustomMaterialStandaloneWeaponAtlasHelper.ClearStandaloneRendererAtlas: cleared atlas on '{renderer.GetType().Name}'.");
            }
        }

        /// <summary>
        /// Returns <see langword="true"/> when <paramref name="tex"/> is the currently injected custom standalone atlas texture.
        /// </summary>
        internal static bool IsCustomStandaloneAtlas(Texture2D tex)
            => tex != null && ReferenceEquals(lastStandaloneAtlasTexture, tex);

        private static StandaloneRendererReflectionCache GetOrCreateStandaloneReflection(Type rendererType)
        {
            if (standaloneReflectionCache.TryGetValue(rendererType, out StandaloneRendererReflectionCache cached))
                return cached;

            Type nestedAtlasType = rendererType.GetNestedType(ModCompatKeys.STANDALONE_NESTED_WEAPON_ATLAS, BindingFlags.NonPublic);
            cached = new StandaloneRendererReflectionCache
            {
                AtlasField = rendererType.GetField(ModCompatKeys.TOB_FIELD_WEAPON_ATLAS, PRIVATE_INSTANCE_FLAGS),
                CurrentWeaponTypeField = rendererType.GetField(DfuReflectionKeys.FIELD_CURRENT_WEAPON_TYPE, PRIVATE_INSTANCE_FLAGS),
                CurrentMetalTypeField = rendererType.GetField(ModCompatKeys.TOB_FIELD_CURRENT_METAL_TYPE, PRIVATE_INSTANCE_FLAGS),
                CurrentTemplateIndexField = rendererType.GetField(ModCompatKeys.WW_FIELD_CURRENT_TEMPLATE_INDEX, PRIVATE_INSTANCE_FLAGS),
                WeaponAnimsField = rendererType.GetField(DfuReflectionKeys.FIELD_WEAPON_ANIMS, PRIVATE_INSTANCE_FLAGS),
                ScreenWeaponField = rendererType.GetField(DfuReflectionKeys.FIELD_SCREEN_WEAPON, PRIVATE_INSTANCE_FLAGS),
                NestedAtlasType = nestedAtlasType,
                FileNameProp = nestedAtlasType?.GetProperty(ModCompatKeys.STANDALONE_PROP_FILE_NAME, ANY_INSTANCE_PROP_FLAGS),
                MetalTypeProp = nestedAtlasType?.GetProperty(ModCompatKeys.STANDALONE_PROP_METAL_TYPE, ANY_INSTANCE_PROP_FLAGS),
                AtlasTextureProp = nestedAtlasType?.GetProperty(ModCompatKeys.STANDALONE_PROP_ATLAS_TEXTURE, ANY_INSTANCE_PROP_FLAGS),
                WeaponRectsProp = nestedAtlasType?.GetProperty(ModCompatKeys.STANDALONE_PROP_WEAPON_RECTS, ANY_INSTANCE_PROP_FLAGS),
                WeaponIndicesProp = nestedAtlasType?.GetProperty(ModCompatKeys.STANDALONE_PROP_WEAPON_INDICES, ANY_INSTANCE_PROP_FLAGS),
                CustomTexturesField = rendererType.GetField(ModCompatKeys.TOB_FIELD_CUSTOM_TEXTURES, PRIVATE_INSTANCE_FLAGS),
                UpdateWeaponMethod = rendererType.GetMethod(ModCompatKeys.TOB_METHOD_UPDATE_WEAPON, PRIVATE_INSTANCE_FLAGS)
            };
            standaloneReflectionCache[rendererType] = cached;

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialStandaloneWeaponAtlasHelper.GetOrCreateStandaloneReflection: cached reflection metadata for '{rendererType.Name}' (nestedAtlasFound={nestedAtlasType != null}).");

            return cached;
        }
    }
}
