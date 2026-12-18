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

        private static readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<int, Texture2D>> tintedSpriteSetCache =
            new System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<int, Texture2D>>(StringComparer.OrdinalIgnoreCase);

        private static Mod cachedWwMod;
        private static Type fpsWeaponCloneType;
        private static FieldInfo customWeaponOverridesField;
        private static FieldInfo customTexturesField;
        private static FieldInfo currentTemplateIndexField;
        private static FieldInfo curCustomTextureField;
        private static MonoBehaviour cachedCloneBehaviour;
        private static bool searchedCloneOnce;
        private static string lastAppliedSpriteTintKey;
        private static System.Collections.Generic.Dictionary<int, Texture2D> lastTintedLiveDictionary;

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
            if (CustomMaterialFpsWeaponAtlasHelper.TryApplyBladeOnlyTintToStandaloneRenderer(clone, specificWeapon, mat, parsedTint))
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

        /// <summary>
        /// Replaces <c>FPSWeaponClone.customTextures</c> frames with cached metal-only RGB-tinted
        /// copies so custom sprite weapons (<c>Crossbow</c>, <c>Spear</c>) keep wooden shafts/stocks
        /// and hands natural while tinting metallic blades and prods.
        /// </summary>
        private static void SyncCustomSpriteOverrideTextures(
            MonoBehaviour clone,
            DaggerfallUnityItem weapon,
            CustomMaterialDefinition mat,
            Color parsedTint)
        {
            if (customTexturesField == null || currentTemplateIndexField == null)
                return;

            // Wait until FPSWeaponClone.OnGUI has completed LoadWeaponAtlas() for this weapon template
            if (!(currentTemplateIndexField.GetValue(clone) is int loadedTemplate) || loadedTemplate != weapon.TemplateIndex)
                return;

            var liveTextures = customTexturesField.GetValue(clone) as System.Collections.Generic.Dictionary<int, Texture2D>;
            if (liveTextures == null || liveTextures.Count == 0)
                return;

            Color32 c32 = parsedTint;
            string cacheKey = $"{mat.MaterialId}|{weapon.TemplateIndex}|{(weapon.IsEnchanted ? 1 : 0)}|{c32.r:X2}{c32.g:X2}{c32.b:X2}";
            if (ReferenceEquals(lastTintedLiveDictionary, liveTextures) &&
                string.Equals(lastAppliedSpriteTintKey, cacheKey, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (!tintedSpriteSetCache.TryGetValue(cacheKey, out System.Collections.Generic.Dictionary<int, Texture2D> tintedDict))
            {
                tintedDict = new System.Collections.Generic.Dictionary<int, Texture2D>(liveTextures.Count);
                foreach (var kvp in liveTextures)
                {
                    if (kvp.Value == null)
                        continue;

                    Texture2D readable = CustomTomeOfBattleAddendumVisualBridge.CopyToReadableTexture(kvp.Value);
                    Color32[] pixels = readable.GetPixels32();
                    ApplyBrightMetalSpriteTint(pixels, readable.width, readable.height, weapon.TemplateIndex, parsedTint, out int tintedCount, out int skippedDarkCount, out int skippedWarmCount);
                    if (CustomSkillFrameworkMod.VerboseLogging)
                        CustomSkillFrameworkMod.LogTrace($"CustomWeaponWidgetCompat: key={kvp.Key} ({readable.width}x{readable.height}) tinted={tintedCount}, skippedDark={skippedDarkCount}, skippedWarm={skippedWarmCount}.");
                    readable.SetPixels32(pixels);
                    readable.Apply(false, false);
                    readable.filterMode = kvp.Value.filterMode;
                    readable.wrapMode = kvp.Value.wrapMode;
                    tintedDict[kvp.Key] = readable;
                }
                tintedSpriteSetCache[cacheKey] = tintedDict;
            }

            if (curCustomTextureField != null && curCustomTextureField.GetValue(clone) is Texture2D activeTex && activeTex != null)
            {
                foreach (var kvp in liveTextures)
                {
                    if (ReferenceEquals(kvp.Value, activeTex) && tintedDict.TryGetValue(kvp.Key, out Texture2D tintedActive))
                    {
                        curCustomTextureField.SetValue(clone, tintedActive);
                        break;
                    }
                }
            }

            foreach (var kvp in tintedDict)
                liveTextures[kvp.Key] = kvp.Value;

            lastTintedLiveDictionary = liveTextures;
            lastAppliedSpriteTintKey = cacheKey;
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomWeaponWidgetCompat.SyncCustomSpriteOverrideTextures: applied metal-only sprite tint for '{cacheKey}'.");
        }

        /// <summary>
        /// Tints cool/neutral metallic sprite pixels (<c>max &gt;= 28</c>, <c>spread &lt;= 28</c>, and
        /// <c>r &lt;= b + 4</c>) while preserving warm brown wooden shafts/stocks, dark wood shadow
        /// borders, and gloved hands, and records per-frame pixel bucket counts for diagnostics.
        /// </summary>
        private static void ApplyBrightMetalSpriteTint(
            Color32[] pixels,
            int width,
            int height,
            int templateIndex,
            Color tintColor,
            out int tintedCount,
            out int skippedDarkCount,
            out int skippedWarmCount)
        {
            tintedCount = 0;
            skippedDarkCount = 0;
            skippedWarmCount = 0;

            bool[] sleeveMask = templateIndex == ModCompatKeys.TOBA_TEMPLATE_CROSSBOW
                ? BuildCrossbowSleeveMask(pixels, width, height)
                : null;

            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 p = pixels[i];
                if (p.a == 0)
                    continue;

                if (sleeveMask != null && sleeveMask[i])
                {
                    skippedWarmCount++;
                    continue;
                }

                int maxC = Mathf.Max(p.r, Mathf.Max(p.g, p.b));
                int minC = Mathf.Min(p.r, Mathf.Min(p.g, p.b));
                if (maxC < 28)
                {
                    skippedDarkCount++;
                    continue;
                }

                if ((maxC - minC) > 28 || p.r > p.b + 4)
                {
                    skippedWarmCount++;
                    continue;
                }

                tintedCount++;
                float lum = Mathf.Clamp01((p.r * 0.299f + p.g * 0.587f + p.b * 0.114f) / 210f);
                float boost = Mathf.Lerp(0.45f, 1.15f, lum);
                pixels[i] = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(tintColor.r * 255f * boost), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(tintColor.g * 255f * boost), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(tintColor.b * 255f * boost), 0, 255),
                    p.a);
            }
        }

        /// <summary>
        /// Flood-fills connected neutral grey pixels anchored along the bottom edge (<c>y &lt;= 2</c>)
        /// of a crossbow frame so the forearm sleeve is excluded without affecting the prod above the glove.
        /// </summary>
        private static bool[] BuildCrossbowSleeveMask(Color32[] pixels, int width, int height)
        {
            var mask = new bool[pixels.Length];
            var queue = new System.Collections.Generic.Queue<int>();
            int seedRows = Mathf.Min(3, height);
            int seedMaxX = Mathf.RoundToInt(width * 0.45f);

            for (int y = 0; y < seedRows; y++)
            {
                int rowOffset = y * width;
                for (int x = 0; x < seedMaxX; x++)
                {
                    int idx = rowOffset + x;
                    if (IsNeutralGreyPixel(pixels[idx]))
                    {
                        mask[idx] = true;
                        queue.Enqueue(idx);
                    }
                }
            }

            while (queue.Count > 0)
            {
                int idx = queue.Dequeue();
                int x = idx % width;
                int y = idx / width;

                TryEnqueueSleeveNeighbor(pixels, mask, queue, x - 1, y, width, height);
                TryEnqueueSleeveNeighbor(pixels, mask, queue, x + 1, y, width, height);
                TryEnqueueSleeveNeighbor(pixels, mask, queue, x, y - 1, width, height);
                TryEnqueueSleeveNeighbor(pixels, mask, queue, x, y + 1, width, height);
            }

            return mask;
        }

        private static void TryEnqueueSleeveNeighbor(
            Color32[] pixels,
            bool[] mask,
            System.Collections.Generic.Queue<int> queue,
            int x,
            int y,
            int width,
            int height)
        {
            if (x < 0 || x >= width || y < 0 || y >= height)
                return;

            int idx = y * width + x;
            if (!mask[idx] && IsNeutralGreyPixel(pixels[idx]))
            {
                mask[idx] = true;
                queue.Enqueue(idx);
            }
        }

        /// <summary>
        /// Applies metallic (<see cref="IsNeutralGreyPixel"/>) and leather tints to <c>TOBA</c> inventory
        /// and paperdoll textures without tinting warm brown wooden spear shafts or crossbow stocks.
        /// </summary>
        internal static void ApplyTobaSurfaceTints(
            Color32[] basePixels,
            Color32[] silverPixels,
            Color? metalTint,
            Color? leatherTint)
        {
            for (int i = 0; i < basePixels.Length; i++)
            {
                Color32 p = basePixels[i];
                if (p.a == 0)
                    continue;

                if (IsNeutralGreyPixel(p))
                {
                    if (metalTint.HasValue)
                    {
                        Color32 hi = (silverPixels != null && IsNeutralGreyPixel(silverPixels[i])) ? silverPixels[i] : p;
                        float lum = Mathf.Clamp01((hi.r * 0.299f + hi.g * 0.587f + hi.b * 0.114f) / 210f);
                        float boost = Mathf.Lerp(0.45f, 1.15f, lum);
                        basePixels[i] = new Color32(
                            (byte)Mathf.Clamp(Mathf.RoundToInt(metalTint.Value.r * 255f * boost), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(metalTint.Value.g * 255f * boost), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(metalTint.Value.b * 255f * boost), 0, 255),
                            p.a);
                    }
                }
                else if (leatherTint.HasValue)
                {
                    float lum = Mathf.Clamp01((p.r * 0.299f + p.g * 0.587f + p.b * 0.114f) / 180f);
                    float boost = Mathf.Lerp(0.40f, 1.15f, lum);
                    basePixels[i] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(leatherTint.Value.r * 255f * boost), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(leatherTint.Value.g * 255f * boost), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(leatherTint.Value.b * 255f * boost), 0, 255),
                        p.a);
                }
            }
        }


        private static bool IsNeutralGreyPixel(Color32 p)
        {
            if (p.a == 0)
                return false;

            int maxC = Mathf.Max(p.r, Mathf.Max(p.g, p.b));
            int minC = Mathf.Min(p.r, Mathf.Min(p.g, p.b));
            return maxC >= 28 && (maxC - minC) <= 28 && p.r <= p.b + 4;
        }



        private static void EnsureReflectionInitialized()
        {
            if (reflectionInitialized)
                return;

            reflectionInitialized = true;
            fpsWeaponCloneType = ModCompatHelper.FindLoadedType(ModCompatKeys.WW_TYPE_FPS_WEAPON_CLONE);
            if (fpsWeaponCloneType != null)
            {
                customWeaponOverridesField = fpsWeaponCloneType.GetField(ModCompatKeys.WW_FIELD_CUSTOM_WEAPON_OVERRIDES, BindingFlags.Instance | BindingFlags.NonPublic);
                customTexturesField = fpsWeaponCloneType.GetField(ModCompatKeys.TOB_FIELD_CUSTOM_TEXTURES, BindingFlags.Instance | BindingFlags.NonPublic);
                currentTemplateIndexField = fpsWeaponCloneType.GetField("currentTemplateIndex", BindingFlags.Instance | BindingFlags.NonPublic);
                curCustomTextureField = fpsWeaponCloneType.GetField("curCustomTexture", BindingFlags.Instance | BindingFlags.NonPublic);
            }
        }
    }
}
