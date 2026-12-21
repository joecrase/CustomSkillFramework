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

        /// <summary>Resets the zero-reflection steady-state guard for standalone renderers.</summary>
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

            if (ReferenceEquals(lastStandaloneRenderer, renderer) &&
                ReferenceEquals(lastStandaloneAtlasTexture, cached.AtlasTexture) &&
                ReferenceEquals(lastStandaloneWeapon, weapon) &&
                lastStandaloneWeaponType == weaponType)
            {
                object currentAtlasObj = meta.AtlasField.GetValue(renderer);
                Texture2D currentTex = currentAtlasObj != null
                    ? meta.AtlasTextureProp?.GetValue(currentAtlasObj, null) as Texture2D
                    : null;
                if (ReferenceEquals(currentTex, cached.AtlasTexture))
                    return true;
            }

            FPSWeapon linkedScreenWep = meta.ScreenWeaponField?.GetValue(renderer) as FPSWeapon;
            MetalTypes targetMetal = linkedScreenWep != null
                ? linkedScreenWep.MetalType
                : (mat.VisualMetalType != MetalTypes.None ? mat.VisualMetalType : MetalTypes.Steel);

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

            if (meta.CustomTexturesField?.GetValue(renderer) is Dictionary<int, Texture2D> customDict && customDict.Count > 0)
                customDict.Clear();

            meta.UpdateWeaponMethod?.Invoke(renderer, null);

            lastStandaloneRenderer = renderer;
            lastStandaloneAtlasTexture = cached.AtlasTexture;
            lastStandaloneWeapon = weapon;
            lastStandaloneWeaponType = weaponType;
            return true;
        }

        /// <summary>Clears any custom <c>WeaponAtlas</c> injected onto a third-party standalone weapon renderer.</summary>
        internal static void ClearStandaloneRendererAtlas(MonoBehaviour renderer)
        {
            ResetFastPathGuard();
            if (renderer == null)
                return;

            StandaloneRendererReflectionCache meta = GetOrCreateStandaloneReflection(renderer.GetType());
            if (meta.AtlasField != null && meta.AtlasField.GetValue(renderer) != null)
                meta.AtlasField.SetValue(renderer, null);
        }

        internal static bool IsCustomStandaloneAtlas(Texture2D tex)
            => tex != null && ReferenceEquals(lastStandaloneAtlasTexture, tex);

        private static StandaloneRendererReflectionCache GetOrCreateStandaloneReflection(Type rendererType)
        {
            if (standaloneReflectionCache.TryGetValue(rendererType, out StandaloneRendererReflectionCache cached))
                return cached;

            const BindingFlags instFlags = BindingFlags.Instance | BindingFlags.NonPublic;
            const BindingFlags propFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Type nestedAtlasType = rendererType.GetNestedType(ModCompatKeys.STANDALONE_NESTED_WEAPON_ATLAS, BindingFlags.NonPublic);
            cached = new StandaloneRendererReflectionCache
            {
                AtlasField = rendererType.GetField(ModCompatKeys.TOB_FIELD_WEAPON_ATLAS, instFlags),
                CurrentWeaponTypeField = rendererType.GetField(DfuReflectionKeys.FIELD_CURRENT_WEAPON_TYPE, instFlags),
                CurrentMetalTypeField = rendererType.GetField(ModCompatKeys.TOB_FIELD_CURRENT_METAL_TYPE, instFlags),
                CurrentTemplateIndexField = rendererType.GetField(ModCompatKeys.WW_FIELD_CURRENT_TEMPLATE_INDEX, instFlags),
                WeaponAnimsField = rendererType.GetField(DfuReflectionKeys.FIELD_WEAPON_ANIMS, instFlags),
                ScreenWeaponField = rendererType.GetField(DfuReflectionKeys.FIELD_SCREEN_WEAPON, instFlags),
                NestedAtlasType = nestedAtlasType,
                FileNameProp = nestedAtlasType?.GetProperty(ModCompatKeys.STANDALONE_PROP_FILE_NAME, propFlags),
                MetalTypeProp = nestedAtlasType?.GetProperty(ModCompatKeys.STANDALONE_PROP_METAL_TYPE, propFlags),
                AtlasTextureProp = nestedAtlasType?.GetProperty(ModCompatKeys.STANDALONE_PROP_ATLAS_TEXTURE, propFlags),
                WeaponRectsProp = nestedAtlasType?.GetProperty(ModCompatKeys.STANDALONE_PROP_WEAPON_RECTS, propFlags),
                WeaponIndicesProp = nestedAtlasType?.GetProperty(ModCompatKeys.STANDALONE_PROP_WEAPON_INDICES, propFlags),
                CustomTexturesField = rendererType.GetField(ModCompatKeys.TOB_FIELD_CUSTOM_TEXTURES, instFlags),
                UpdateWeaponMethod = rendererType.GetMethod(ModCompatKeys.TOB_METHOD_UPDATE_WEAPON, instFlags)
            };
            standaloneReflectionCache[rendererType] = cached;
            return cached;
        }
    }
}
