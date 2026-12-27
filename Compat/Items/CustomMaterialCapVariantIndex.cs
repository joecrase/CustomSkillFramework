using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility.AssetInjection;

namespace CustomSkillFramework
{
    /// <summary>
    /// One-pass startup variant indexer for <c>Configurable Armor Progression</c> (<c>112350..112357</c>),
    /// scanning loose textures on disk and CAP's <see cref="AssetBundle"/> manifest once (<c>O(F)</c>)
    /// to discover sparse and <c>10+</c> native CAP variants without sequential probing gaps.
    /// </summary>
    /// <seealso cref="CustomMaterialCapCompat"/>
    /// <seealso cref="CustomMaterialCapCyclingFixBridge"/>
    internal static class CustomMaterialCapVariantIndex
    {
        private const string CAP_ARCHIVE_PREFIX = "11235";
        private static readonly int[] DefaultFallbackVariants = { 0, 1, 2, 3 };

        private static bool indexBuilt;
        private static readonly Dictionary<int, List<int>> nativeVariantsByKey = new Dictionary<int, List<int>>();
        private static readonly Dictionary<int, List<int>> testVariantOverrides = new Dictionary<int, List<int>>();

        /// <summary>Clears both the cached startup index and any test overrides.</summary>
        internal static void ClearIndex()
        {
            indexBuilt = false;
            nativeVariantsByKey.Clear();
            testVariantOverrides.Clear();
        }

        /// <summary>Populates the native variant index directly from synthetic asset/file paths for unit testing.</summary>
        internal static void IndexAssetNamesForTest(IEnumerable<string> assetPaths)
        {
            indexBuilt = true;
            nativeVariantsByKey.Clear();
            if (assetPaths == null)
                return;

            var tempSets = new Dictionary<int, HashSet<int>>();
            foreach (string path in assetPaths)
            {
                if (!string.IsNullOrEmpty(path))
                    TryIndexAssetName(Path.GetFileNameWithoutExtension(path), tempSets);
            }

            foreach (var kvp in tempSets)
            {
                var sorted = new List<int>(kvp.Value);
                sorted.Sort();
                nativeVariantsByKey[kvp.Key] = sorted;
            }
        }

        /// <summary>Overrides discovered native CAP variants for <c>(archive, capType, recIdx)</c> during regression tests.</summary>
        internal static void SetTestVariantPoolOverride(int archive, int capType, int recIdx, IEnumerable<int> variants)
        {
            int key = MakeSlotKey(archive, capType, recIdx);
            if (variants == null)
            {
                testVariantOverrides.Remove(key);
                return;
            }

            var list = new List<int>();
            foreach (int v in variants)
            {
                if (v >= 0 && !list.Contains(v))
                    list.Add(v);
            }
            list.Sort();
            testVariantOverrides[key] = list;
        }

        /// <summary>
        /// Returns the sorted, deduplicated list of native CAP variants for <c>(archive, capType, recIdx)</c>,
        /// falling back to <paramref name="archive"/>=<c>112350</c> or <c>[0, 1, 2, 3]</c> if none are found.
        /// </summary>
        public static List<int> GetNativeVariants(int archive, int capType, int recIdx)
        {
            int key = MakeSlotKey(archive, capType, recIdx);
            if (testVariantOverrides.TryGetValue(key, out List<int> testList) && testList.Count > 0)
                return new List<int>(testList);

            int baseKey = MakeSlotKey(ModCompatKeys.CAP_ARCHIVE_MIN, capType, recIdx);
            if (archive != ModCompatKeys.CAP_ARCHIVE_MIN &&
                testVariantOverrides.TryGetValue(baseKey, out List<int> baseTestList) && baseTestList.Count > 0)
            {
                return new List<int>(baseTestList);
            }

            BuildIndexIfNeeded();

            if (nativeVariantsByKey.TryGetValue(key, out List<int> found) && found.Count > 0)
                return new List<int>(found);

            if (archive != ModCompatKeys.CAP_ARCHIVE_MIN &&
                nativeVariantsByKey.TryGetValue(baseKey, out List<int> baseFound) && baseFound.Count > 0)
            {
                return new List<int>(baseFound);
            }

            int capArrayCount = CustomMaterialCapCompat.ReadCapVariantArrayCount(capType, recIdx);
            int fallbackLen = capArrayCount > 0 ? Mathf.Min(capArrayCount, 4) : 4;
            var fallback = new List<int>(fallbackLen);
            for (int i = 0; i < fallbackLen; i++)
                fallback.Add(i < DefaultFallbackVariants.Length ? DefaultFallbackVariants[i] : i);
            return fallback;
        }

        /// <summary>
        /// Returns the highest native CAP variant index (<c>maxNativeVariant</c>) so injected vanilla
        /// silhouettes start cleanly at <c>maxNativeVariant + 1</c> without colliding with sparse high variants.
        /// </summary>
        public static int GetMaxNativeVariant(int archive, int capType, int recIdx)
        {
            List<int> native = GetNativeVariants(archive, capType, recIdx);
            return native.Count > 0 ? native[native.Count - 1] : 3;
        }

        /// <summary>
        /// Builds the complete sorted valid variant index pool for <paramref name="item"/> on
        /// <paramref name="capType"/>, combining discovered native CAP variants with any CSF-injected
        /// vanilla <c>245..252</c> slots appended at <c>maxNativeVariant + 1</c>.
        /// </summary>
        public static List<int> GetValidVariantPoolForItem(DaggerfallUnityItem item, int capType, int recIdx)
        {
            int archive = item != null
                ? CustomMaterialCapVisualBridge.ResolveEffectiveCapArchive(item)
                : ModCompatKeys.CAP_ARCHIVE_MIN;

            List<int> pool = GetNativeVariants(archive, capType, recIdx);
            int injectedStart = (pool.Count > 0 ? pool[pool.Count - 1] : 3) + 1;
            int[] itemVanillaRecs = CustomMaterialCapVanillaVariantBridge.GetVanillaRecordsForCapItem(item, recIdx, capType);

            for (int i = 0; i < itemVanillaRecs.Length; i++)
            {
                int slot = injectedStart + i;
                if (!pool.Contains(slot))
                    pool.Add(slot);
            }

            return pool;
        }

        /// <summary>
        /// Scans <paramref name="archive"/> for missing variant indices below <c>maxNativeVariant</c>
        /// (e.g. <c>v=5</c> absent while <c>v=6</c> exists), reporting which indices CSF bridges seamlessly.
        /// </summary>
        internal static List<string> DetectSparseVariantGaps(int archive, string[] slotDisplayNames)
        {
            var notices = new List<string>();
            for (int recIdx = ModCompatKeys.CAP_REC_BOOTS; recIdx <= ModCompatKeys.CAP_REC_RIGHT_PAULDRON; recIdx++)
            {
                for (int tier = ModCompatKeys.CAP_TYPE_LEATHER; tier <= ModCompatKeys.CAP_TYPE_PLATE; tier++)
                {
                    List<int> variants = GetNativeVariants(archive, tier, recIdx);
                    if (variants.Count == 0)
                        continue;

                    int maxVar = variants[variants.Count - 1];
                    if (maxVar + 1 == variants.Count)
                        continue;

                    var missing = new List<int>();
                    for (int v = 0; v < maxVar; v++)
                    {
                        if (!variants.Contains(v))
                            missing.Add(v);
                    }

                    if (missing.Count > 0)
                    {
                        string slotName = (slotDisplayNames != null && recIdx < slotDisplayNames.Length)
                            ? slotDisplayNames[recIdx]
                            : $"Slot {recIdx}";
                        string tierName = tier == ModCompatKeys.CAP_TYPE_PLATE ? "Plate" : (tier == ModCompatKeys.CAP_TYPE_CHAIN ? "Chain" : "Leather");
                        notices.Add(
                            $"Sparse CAP variants on {slotName} ({tierName}, archive {archive}): active=[{string.Join(",", variants)}], skipped missing=[{string.Join(",", missing)}].");
                    }
                }
            }
            return notices;
        }

        private static void BuildIndexIfNeeded()
        {
            if (indexBuilt)
                return;

            indexBuilt = true;
            var tempSets = new Dictionary<int, HashSet<int>>();

            var bundlePathByStem = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            // 1. Scan CAP AssetBundle manifest in memory (zero disk I/O)
            Mod capMod = CustomMaterialCapCompat.GetCachedCapMod();
            if (capMod != null && capMod.AssetBundle != null)
            {
                string[] assetNames = capMod.AssetBundle.GetAllAssetNames();
                if (assetNames != null)
                {
                    for (int i = 0; i < assetNames.Length; i++)
                    {
                        string stem = Path.GetFileNameWithoutExtension(assetNames[i]);
                        bundlePathByStem[stem] = assetNames[i];
                        TryIndexAssetName(stem, tempSets);
                    }
                }
            }

            // 2. One-pass scan of loose PNG textures in TextureReplacement.TexturesPath
            string texRoot = TextureReplacement.TexturesPath;
            if (!string.IsNullOrEmpty(texRoot) && Directory.Exists(texRoot))
            {
                try
                {
                    string[] files = Directory.GetFiles(texRoot, "11235*_*-0.*", SearchOption.AllDirectories);
                    for (int i = 0; i < files.Length; i++)
                        TryIndexAssetName(Path.GetFileNameWithoutExtension(files[i]), tempSets);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[CustomSkillFramework] CustomMaterialCapVariantIndex: loose texture scan skipped ({ex.Message}).");
                }
            }

            foreach (var kvp in tempSets)
            {
                int archive = kvp.Key / 100;
                int typeDigit = (kvp.Key / 10) % 10;
                int recIdx = kvp.Key % 10;
                int typeOffset = typeDigit == ModCompatKeys.CAP_TYPE_PLATE ? 200 : (typeDigit == ModCompatKeys.CAP_TYPE_CHAIN ? 100 : 0);

                var sorted = new List<int>(kvp.Value.Count);
                foreach (int variant in kvp.Value)
                {
                    int rec = recIdx + typeOffset + (variant * 1000);
                    bundlePathByStem.TryGetValue($"{archive}_{rec}-0", out string bundlePath);
                    if (variant >= 4 && IsBlankPlaceholderTexture(capMod, archive, rec, bundlePath))
                    {
                        if (CustomSkillFrameworkMod.VerboseLogging)
                            CustomSkillFrameworkMod.LogTrace($"CustomMaterialCapVariantIndex: filtered blank placeholder {archive}_{rec}-0 (v={variant}).");
                        continue;
                    }
                    sorted.Add(variant);
                }

                if (sorted.Count > 0)
                {
                    sorted.Sort();
                    nativeVariantsByKey[kvp.Key] = sorted;
                }
            }

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialCapVariantIndex.BuildIndexIfNeeded: indexed {nativeVariantsByKey.Count} CAP archive/tier/slot pools.");
        }

        /// <summary>
        /// Returns <see langword="true"/> when a CAP add-on texture (<c>variant &gt;= 4</c>) is a <c>1x1</c>
        /// dummy file, fully transparent (<c>alpha == 0</c>), or a 100% uniform single-color blank canvas,
        /// preventing empty race-padding PNGs from appearing as blank slots when cycling armor variants.
        /// </summary>
        internal static bool IsBlankPlaceholderTexture(Mod capMod, int archive, int record, string bundleAssetPath = null)
        {
            Texture2D tex = null;
            if (!TextureReplacement.TryImportTexture(archive, record, 0, out tex) && capMod != null)
            {
                tex = capMod.GetAsset<Texture2D>($"{archive}_{record}-0");
                if (tex == null && !string.IsNullOrEmpty(bundleAssetPath) && capMod.AssetBundle != null)
                    tex = capMod.AssetBundle.LoadAsset<Texture2D>(bundleAssetPath);
            }

            if (tex == null)
                return true;

            if (tex.width <= 1 || tex.height <= 1)
                return true;

            Texture2D readable = CustomMaterialCapTintProcessor.BlitToReadableTexture(tex);
            if (readable == null)
                return false;

            try
            {
                Color32[] pixels = readable.GetPixels32();
                if (pixels.Length == 0)
                    return true;

                Color32 first = pixels[0];
                bool hasOpaque = false;
                bool hasVariation = false;
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color32 p = pixels[i];
                    if (p.a > 0)
                        hasOpaque = true;
                    if (p.r != first.r || p.g != first.g || p.b != first.b || p.a != first.a)
                        hasVariation = true;
                    if (hasOpaque && hasVariation)
                        return false;
                }
                return true;
            }
            finally
            {
                UnityEngine.Object.Destroy(readable);
            }
        }

        private static void TryIndexAssetName(string stem, Dictionary<int, HashSet<int>> tempSets)
        {
            if (string.IsNullOrEmpty(stem) || !stem.StartsWith(CAP_ARCHIVE_PREFIX, StringComparison.Ordinal))
                return;

            int underscoreIdx = stem.IndexOf('_');
            int dashIdx = stem.IndexOf('-', underscoreIdx + 1);
            if (underscoreIdx <= 0 || dashIdx <= underscoreIdx + 1)
                return;
            if (!int.TryParse(stem.Substring(0, underscoreIdx), out int archive) ||
            archive < ModCompatKeys.CAP_ARCHIVE_MIN || archive > ModCompatKeys.CAP_ARCHIVE_MAX)
            {
                return;
            }
            // Only frame 0 defines the variant presence
            if (!int.TryParse(stem.Substring(dashIdx + 1), out int frame) || frame != 0)
                return;
            if (!int.TryParse(stem.Substring(underscoreIdx + 1, dashIdx - underscoreIdx - 1), out int record) || record < 0)
                return;
            int recIdx = record % 10;
            int typeDigit = (record / 100) % 10;
            int variant = record / 1000;
            if (recIdx > ModCompatKeys.CAP_REC_RIGHT_PAULDRON || typeDigit > ModCompatKeys.CAP_TYPE_PLATE || variant < 0)
                return;
            int key = MakeSlotKey(archive, typeDigit, recIdx);
            if (!tempSets.TryGetValue(key, out HashSet<int> set))
            {
                set = new HashSet<int>();
                tempSets[key] = set;
            }
            set.Add(variant);
        }
        private static int MakeSlotKey(int archive, int capType, int recIdx)
        {
            return (archive * 100) + (capType * 10) + recIdx;
        }
    }
}