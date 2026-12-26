using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    /// <summary>
    /// Isolated compatibility facade for <c>Configurable Armor Progression</c> (<c>VanillaArmorReplacer</c>)
    /// and community CAP armor add-on packs, handling dynamic item detection, <c>item.message</c>
    /// (<c>type * 10 + variant</c>) resolution, author-restricted tier/variant cycling, and proportional
    /// armor/weight scaling.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +-------+-------------------+----------+-------------+------------------------------------------+
    /// | Tpl   | Armor Slot        | Base Rec | Equip Slot  | Custom Typed Archive Formula (112350..57)|
    /// +-------+-------------------+----------+-------------+------------------------------------------+
    /// | 1300  | Cuirass           |    1     | ChestArmor  | baseRec + typeOffset + (variant * 1000)  |
    /// | 1301  | Gauntlets         |    2     | Gloves      | typeOffset: 0=Leather, 100=Chain,        |
    /// | 1302  | Greaves           |    3     | LegsArmor   |             200=Plate                    |
    /// | 1303  | Left Pauldron     |    5     | LeftArm     | variant:    0..9 (ones digit of message) |
    /// | 1304  | Right Pauldron    |    6     | RightArm    | type:       0..2 (tens digit of message) |
    /// | 1305  | Helm              |    4     | Head        | Archives:   112350..112353 (Male),       |
    /// | 1306  | Boots             |    0     | Feet        |             112354..112357 (Female)      |
    /// +-------+-------------------+----------+-------------+------------------------------------------+
    ///
    /// Base CAP (v1.3.2) Built-In Variant Records (Archives 112350..112357):
    /// +-----+-------------------+-------------+-------------------------------+---------------+
    /// | Rec | Armor Piece (Tpl) | CAP Tier    | Built-In CAP Records (v=0..3) | Open Add-On   |
    /// | Idx |                   | (Offset)    | rec + offset + (v * 1000)     | Variant Slots |
    /// +-----+-------------------+-------------+-------------------------------+---------------+
    /// |  0  | Boots (1306)      | Leather (0) | 0, 1000, 2000, 3000           | 4..9          |
    /// |     |                   | Chain (100) | 100, 1100, 2100, 3100         | 4..9          |
    /// |     |                   | Plate (200) | 200, 1200, 2200, 3200         | 4..9          |
    /// +-----+-------------------+-------------+-------------------------------+---------------+
    /// |  1  | Cuirass (1300)    | Leather (0) | 1, 1001, 2001, 3001           | 4..9          |
    /// |     |                   | Chain (100) | 101, 1101, 2101, 3101         | 4..9          |
    /// |     |                   | Plate (200) | 201, 1201, 2201, 3201         | 4..9          |
    /// +-----+-------------------+-------------+-------------------------------+---------------+
    /// |  2  | Gauntlets (1301)  | Leather (0) | 2, 1002, 2002, 3002           | 4..9          |
    /// |     |                   | Chain (100) | 102, 1102, 2102, 3102         | 4..9          |
    /// |     |                   | Plate (200) | 202, 1202, 2202, 3202         | 4..9          |
    /// +-----+-------------------+-------------+-------------------------------+---------------+
    /// |  3  | Greaves (1302)    | Leather (0) | 3, 1003, 2003, 3003           | 4..9          |
    /// |     |                   | Chain (100) | 103, 1103, 2103, 3103         | 4..9          |
    /// |     |                   | Plate (200) | 203, 1203, 2203, 3203         | 4..9          |
    /// +-----+-------------------+-------------+-------------------------------+---------------+
    /// |  4  | Helm (1305)       | Leather (0) | 4, 1004, 2004, 3004           | 4..9          |
    /// |     |                   | Chain (100) | 104, 1104, 2104, 3104         | 4..9          |
    /// |     |                   | Plate (200) | 204, 1204, 2204, 3204         | 4..9          |
    /// +-----+-------------------+-------------+-------------------------------+---------------+
    /// |  5  | L. Pauldron (1303)| Leather (0) | 5, 1005, 2005, 3005           | 4..9          |
    /// |     |                   | Chain (100) | 105, 1105, 2105, 3105         | 4..9          |
    /// |     |                   | Plate (200) | 205, 1205, 2205, 3205         | 4..9          |
    /// +-----+-------------------+-------------+-------------------------------+---------------+
    /// |  6  | R. Pauldron (1304)| Leather (0) | 6, 1006, 2006, 3006           | 4..9          |
    /// |     |                   | Chain (100) | 106, 1106, 2106, 3106         | 4..9          |
    /// |     |                   | Plate (200) | 206, 1206, 2206, 3206         | 4..9          |
    /// +-----+-------------------+-------------+-------------------------------+---------------+
    /// </code>
    /// </remarks>
    /// <seealso cref="CustomMaterialCapVisualBridge"/>
    /// <seealso cref="CustomMaterialCapLootSync"/>
    internal static class CustomMaterialCapCompat
    {
        private const float SCALE_PLATE = 1.00f;
        private const float SCALE_CHAIN = 0.85f;
        private const float SCALE_LEATHER = 0.70f;
        private const int MAX_CAP_VARIANT_PROBE = CustomMaterialCapMessageCodec.MAX_CAP_VARIANT_PROBE;

        private static bool reflectionResolved;
        private static bool capModLookupAttempted;
        private static Mod cachedCapMod;
        private static bool variantArraysPrimed;
        private static Type capMainType;
        private static FieldInfo instanceField;
        private static FieldInfo textureArchiveField;
        private static FieldInfo universalArmorTypesField;
        private static FieldInfo convertToField;
        private static FieldInfo variantsLeatherField;
        private static FieldInfo variantsChainField;
        private static FieldInfo variantsPlateField;

        private static readonly Dictionary<int, int> baseCapVariantCountCache = new Dictionary<int, int>();

        private static bool? testOverrideIsCapActive;
        private static int? testOverrideTextureArchive;
        private static bool? testOverrideUniversalArmorTypes;

        internal static Mod GetCachedCapMod()
        {
            if (!capModLookupAttempted)
            {
                capModLookupAttempted = true;
                cachedCapMod = ModCompatHelper.FindEnabledMod(ModCompatKeys.GUID_CAP, ModCompatKeys.MOD_CAP);
            }
            return cachedCapMod;
        }

        /// <summary>Gets whether <c>Configurable Armor Progression</c> is enabled and ready.</summary>
        public static bool IsCapActive
        {
            get
            {
                if (testOverrideIsCapActive.HasValue)
                    return testOverrideIsCapActive.Value;

                return GetCachedCapMod() != null;
            }
        }

        /// <summary>Gets CAP's active <c>textureArchive</c> mode (<c>0</c>=Vanilla, <c>1</c>=Vanilla Typed, <c>2</c>=Custom, <c>3</c>=Custom Typed).</summary>
        public static int TextureArchiveMode
        {
            get
            {
                if (testOverrideTextureArchive.HasValue)
                    return testOverrideTextureArchive.Value;

                object inst = GetCapInstance();
                if (inst == null || textureArchiveField == null)
                    return 0;
                return (int)textureArchiveField.GetValue(inst);
            }
        }

        /// <summary>Gets whether CAP's <c>UniversalArmorTypes</c> experimental mode is active.</summary>
        public static bool IsUniversalArmorTypesActive
        {
            get
            {
                if (testOverrideUniversalArmorTypes.HasValue)
                    return testOverrideUniversalArmorTypes.Value;

                object inst = GetCapInstance();
                if (inst == null || universalArmorTypesField == null)
                    return false;
                return (bool)universalArmorTypesField.GetValue(inst);
            }
        }

        /// <summary>Gets whether CAP's <c>ConvertInventory</c> setting is set to Modded (<c>1</c>).</summary>
        public static bool IsConvertInventoryEnabled
        {
            get
            {
                object inst = GetCapInstance();
                if (inst == null || convertToField == null)
                    return false;
                return (int)convertToField.GetValue(inst) == 1;
            }
        }

        /// <summary>
        /// Dynamically detects whether <paramref name="item"/> is managed by CAP (<c>1300..1306</c>)
        /// or a community CAP armor add-on pack without hardcoding fixed template IDs.
        /// </summary>
        public static bool IsCapItem(DaggerfallUnityItem item)
        {
            if (item == null || item.ItemGroup != ItemGroups.Armor || item.IsShield)
                return false;

            // O(1) fast-path before inspecting reflection namespace
            int tpl = item.TemplateIndex;
            if (tpl >= ModCompatKeys.CAP_TEMPLATE_MIN && tpl <= ModCompatKeys.CAP_TEMPLATE_MAX)
                return true;

            if (string.Equals(item.GetType().Namespace, ModCompatKeys.CAP_NAMESPACE, StringComparison.Ordinal))
                return true;

            if (!IsCapActive || tpl <= ModCompatKeys.CAP_TEMPLATE_MAX || CustomMaterialRriCompat.IsRriItem(item))
                return false;

            // Read static template archive first to avoid invoking CAP's noisy InventoryTextureArchive/Record getters
            int tplArch = item.ItemTemplate.playerTextureArchive;
            return (tplArch >= ModCompatKeys.CAP_ARCHIVE_MIN && tplArch <= ModCompatKeys.CAP_ARCHIVE_MAX) ||
                   tplArch == ModCompatKeys.CAP_BUFFED_ARCHIVE ||
                   tplArch == ItemBuilder.firstFemaleArchive;
        }

        /// <summary>Decodes CAP's armor type digit (<c>0</c>=Leather, <c>1</c>=Chain, <c>2</c>=Plate) from <paramref name="message"/>.</summary>
        public static int GetTypeFromMessage(int message) => CustomMaterialCapMessageCodec.GetTypeFromMessage(message);

        /// <summary>Decodes CAP's variant digit (<c>0..9</c>) from <paramref name="message"/>.</summary>
        public static int GetVariantFromMessage(int message) => CustomMaterialCapMessageCodec.GetVariantFromMessage(message);

        /// <summary>Encodes <paramref name="capType"/> (<c>0..2</c>) into the tens digit of <paramref name="message"/>.</summary>
        public static int SetTypeToMessage(int message, int capType) => CustomMaterialCapMessageCodec.SetTypeToMessage(message, capType);

        /// <summary>Encodes <paramref name="variant"/> (<c>0..9</c>) into the ones digit of <paramref name="message"/>.</summary>
        public static int SetVariantToMessage(int message, int variant) => CustomMaterialCapMessageCodec.SetVariantToMessage(message, variant);

        /// <summary>Maps a CAP template index (<c>1300..1306</c>) or item equip slot to CAP's texture record base (<c>0..6</c>).</summary>
        public static int ResolveCapBaseTextureRecord(DaggerfallUnityItem item) => CustomMaterialCapMessageCodec.ResolveCapBaseTextureRecord(item);

        /// <summary>
        /// Resolves the active CAP armor type (<c>0</c>=Leather, <c>1</c>=Chain, <c>2</c>=Plate) for
        /// <paramref name="item"/>, honoring <see cref="CustomMaterialDefinition"/> boundaries when custom.
        /// </summary>
        public static bool TryResolveActiveCapArmorType(DaggerfallUnityItem item, out int capType)
        {
            capType = ModCompatKeys.CAP_TYPE_PLATE;
            if (!IsCapItem(item))
                return false;

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat != null)
            {
                List<int> allowed = ResolveAllowedCapArmorTypes(mat);
                int msgType = item.message >= 0 ? GetTypeFromMessage(item.message) : -1;
                if (IsUniversalArmorTypesActive && allowed.Contains(msgType))
                {
                    capType = msgType;
                    return true;
                }

                capType = allowed[0];
                return true;
            }

            if (IsUniversalArmorTypesActive && item.message >= 0)
            {
                capType = Mathf.Clamp(GetTypeFromMessage(item.message), ModCompatKeys.CAP_TYPE_LEATHER, ModCompatKeys.CAP_TYPE_PLATE);
                return true;
            }

            int rawMat = CustomMaterialRriCompat.ResolveRawMaterialValue(item);
            if (rawMat == (int)ArmorMaterialTypes.Leather || item.NativeMaterialValue == (int)ArmorMaterialTypes.Leather)
                capType = ModCompatKeys.CAP_TYPE_LEATHER;
            else if (rawMat == (int)ArmorMaterialTypes.Chain || rawMat == (int)ArmorMaterialTypes.Chain2 ||
                     item.NativeMaterialValue == (int)ArmorMaterialTypes.Chain || item.NativeMaterialValue == (int)ArmorMaterialTypes.Chain2)
                capType = ModCompatKeys.CAP_TYPE_CHAIN;
            else
                capType = ModCompatKeys.CAP_TYPE_PLATE;

            return true;
        }

        /// <summary>
        /// Returns the ordered list of CAP armor types (<c>0</c>=Leather, <c>1</c>=Chain, <c>2</c>=Plate)
        /// permitted by <paramref name="def"/>'s <c>VisualArmorTypes</c> (or <c>ArmorRating</c> fallback).
        /// </summary>
        public static List<int> ResolveAllowedCapArmorTypes(CustomMaterialDefinition def)
            => CustomMaterialCapRuleResolver.ResolveAllowedCapArmorTypes(def);

        /// <summary>
        /// Discovers the total number of available variants (<c>1..10</c>) for <paramref name="item"/>
        /// and <paramref name="capType"/>, combining CAP's runtime <c>variants*</c> arrays with live
        /// <see cref="DaggerfallWorkshop.Utility.AssetInjection.TextureReplacement"/> probes so user-added
        /// extra PNG variants are always included.
        /// </summary>
        public static int ResolveAvailableCapVariantCount(DaggerfallUnityItem item, int capType)
        {
            int recIdx = ResolveCapBaseTextureRecord(item);
            int mode = TextureArchiveMode;
            if (mode == 0 || mode == 1)
                return ResolveVanillaModeVariantCount(item, capType);

            if (!variantArraysPrimed)
            {
                int baseCapCount = ResolveBaseCapOnlyVariantCount(item, capType, recIdx);
                int[] allVanillaRecs = GetVanillaRecordsForCapSlot(recIdx, capType);
                int arrayCapacity = Mathf.Clamp(baseCapCount + allVanillaRecs.Length, 1, MAX_CAP_VARIANT_PROBE);
                EnsureCapVariantArrayCapacity(capType, recIdx, arrayCapacity);
            }

            return ResolveItemTierVariantLimit(item, capType, recIdx);
        }

        internal static int ResolveItemTierVariantLimit(DaggerfallUnityItem item, int capType, int recIdx)
        {
            int baseCapCount = ResolveBaseCapOnlyVariantCount(item, capType, recIdx);
            int[] itemVanillaRecs = CustomMaterialCapVanillaVariantBridge.GetVanillaRecordsForCapItem(item, recIdx, capType);
            return Mathf.Clamp(baseCapCount + itemVanillaRecs.Length, 1, MAX_CAP_VARIANT_PROBE);
        }

        internal static int ResolveBaseCapOnlyVariantCount(DaggerfallUnityItem item, int capType, int recIdx)
        {
            int archive = item != null
                ? CustomMaterialCapVisualBridge.ResolveEffectiveCapArchive(item)
                : ModCompatKeys.CAP_ARCHIVE_MIN;

            int cacheKey = (archive * 100) + (capType * 10) + recIdx;
            if (baseCapVariantCountCache.TryGetValue(cacheKey, out int cachedCount))
                return cachedCount;

            int capArrayCount = ReadCapVariantArrayCount(capType, recIdx);
            int typeOffset = capType == ModCompatKeys.CAP_TYPE_PLATE ? 200 : (capType == ModCompatKeys.CAP_TYPE_CHAIN ? 100 : 0);
            Mod capMod = GetCachedCapMod();

            int probedCount = 0;
            for (int v = 0; v < MAX_CAP_VARIANT_PROBE; v++)
            {
                int rec = recIdx + typeOffset + (v * 1000);
                string assetName = $"{archive}_{rec}-0";
                string baseAssetName = $"{ModCompatKeys.CAP_ARCHIVE_MIN}_{rec}-0";
                if (DaggerfallWorkshop.Utility.AssetInjection.TextureReplacement.TryImportTexture(archive, rec, 0, out _) ||
                    (archive != ModCompatKeys.CAP_ARCHIVE_MIN &&
                     DaggerfallWorkshop.Utility.AssetInjection.TextureReplacement.TryImportTexture(ModCompatKeys.CAP_ARCHIVE_MIN, rec, 0, out _)) ||
                    (capMod != null && (capMod.HasAsset(assetName) || capMod.HasAsset(baseAssetName))))
                {
                    probedCount = v + 1;
                }
                else
                {
                    break;
                }
            }

            int resolved = probedCount > 0 ? probedCount : (capArrayCount > 0 ? Mathf.Min(capArrayCount, 4) : 4);
            baseCapVariantCountCache[cacheKey] = resolved;
            return resolved;
        }

        internal static int[] GetVanillaRecordsForCapSlot(int recIdx, int capType)
        {
            return CustomMaterialCapVanillaVariantBridge.GetVanillaRecordsForCapSlot(recIdx, capType);
        }

        internal static bool TryResolveInjectedVanillaSource(
            DaggerfallUnityItem item,
            int capType,
            int variant,
            out int vanillaArchive,
            out int vanillaRecord)
        {
            return CustomMaterialCapVanillaVariantBridge.TryResolveInjectedVanillaSource(
                item, capType, variant, out vanillaArchive, out vanillaRecord);
        }

        private static void EnsureCapVariantArrayCapacity(int capType, int recIdx, int desiredCount)
        {
            object inst = GetCapInstance();
            if (inst == null || recIdx < 0 || recIdx > 6)
                return;

            FieldInfo field = capType == ModCompatKeys.CAP_TYPE_PLATE ? variantsPlateField
                : (capType == ModCompatKeys.CAP_TYPE_CHAIN ? variantsChainField : variantsLeatherField);
            if (field == null)
                return;

            int[] arr = field.GetValue(inst) as int[];
            if (arr != null && recIdx < arr.Length && arr[recIdx] < desiredCount)
                arr[recIdx] = desiredCount;
        }

        /// <summary>
        /// Resolves the allowed variant index pool for <paramref name="item"/> and <paramref name="capType"/>,
        /// returning all discovered variants (<c>0..maxVariants-1</c>) by default or filtering to pinned
        /// <c>:CAP,v</c> / <c>ArmorVariants</c> / <c>ArmorVariant</c> indices when configured.
        /// </summary>
        public static List<int> ResolveAllowedCapVariants(DaggerfallUnityItem item, CustomMaterialDefinition def, int capType)
            => CustomMaterialCapRuleResolver.ResolveAllowedCapVariants(item, def, capType);

        /// <summary>
        /// Configures <paramref name="item"/>'s CAP <c>message</c> (<c>type * 10 + variant</c>),
        /// gender/race paperdoll archive, allowed variant, and proportional weight/visuals when
        /// <paramref name="def"/> is applied to a CAP-managed item.
        /// </summary>
        public static void ApplyCapItemSetup(DaggerfallUnityItem item, CustomMaterialDefinition def)
        {
            if (!IsCapItem(item) || def == null)
                return;

            CustomMaterialArmorVisualHelper.EnsureValidPlayerGenderRaceArchive(item);
            List<int> allowedTypes = ResolveAllowedCapArmorTypes(def);
            int currentType = item.message >= 0 ? GetTypeFromMessage(item.message) : -1;
            int activeType = (IsUniversalArmorTypesActive && allowedTypes.Contains(currentType))
                ? currentType
                : allowedTypes[0];

            List<int> allowedVariants = ResolveAllowedCapVariants(item, def, activeType);
            int currentVariant = GetVariantFromMessage(item.message);
            int chosenVariant = allowedVariants.Contains(currentVariant)
                ? currentVariant
                : (allowedVariants.Count == 1 ? allowedVariants[0] : allowedVariants[UnityEngine.Random.Range(0, allowedVariants.Count)]);

            int prevMessage = item.message;
            item.message = SetTypeToMessage(item.message, activeType);
            item.message = SetVariantToMessage(item.message, chosenVariant);
            item.nativeMaterialValue = def.MaterialValue;

            if (TextureArchiveMode == 0 || TextureArchiveMode == 1)
                item.CurrentVariant = chosenVariant;

            CustomMaterialCapVisualBridge.ApplyCapVisuals(item, def, activeType, chosenVariant);

            if (CustomSkillFrameworkMod.VerboseLogging && item.message != prevMessage)
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialCapCompat.ApplyCapItemSetup: '{def.MaterialId}' -> type={activeType}, variant={chosenVariant}, msg={item.message}.");
        }

        /// <summary>
        /// Enforces material-author tier and variant boundaries after CAP's <c>UseItem</c> or inventory
        /// click runs, snapping disallowed tiers back with a HUD warning and rescaling weight/armor.
        /// </summary>
        public static bool EnforceCapCyclingBoundaries(DaggerfallUnityItem item, CustomMaterialDefinition def)
            => CustomMaterialCapRuleResolver.EnforceCapCyclingBoundaries(item, def);

        /// <summary>
        /// Scales <paramref name="baseArmorRating"/> by CAP's active armor tier (<c>1.0x</c> Plate,
        /// <c>0.85x</c> Chain, <c>0.70x</c> Leather) when <paramref name="item"/> is a CAP item.
        /// </summary>
        public static int ResolveScaledCapArmorRating(DaggerfallUnityItem item, int baseArmorRating)
        {
            if (baseArmorRating <= 0 || !TryResolveActiveCapArmorType(item, out int capType))
                return baseArmorRating;

            float mult = ResolveTierStatMultiplier(capType);
            if (Mathf.Approximately(mult, SCALE_PLATE))
                return baseArmorRating;

            return Mathf.Max(1, Mathf.RoundToInt(baseArmorRating * mult));
        }

        /// <summary>
        /// Resolves the canonical armor-type event label (<c>"Leather"</c>, <c>"Chain"</c>, or <c>"Plate"</c>)
        /// for <paramref name="item"/> when managed by CAP.
        /// </summary>
        public static bool TryResolveArmorHitTypeLabel(DaggerfallUnityItem item, out string armorTypeLabel)
        {
            armorTypeLabel = null;
            if (!TryResolveActiveCapArmorType(item, out int capType))
                return false;

            switch (capType)
            {
                case ModCompatKeys.CAP_TYPE_LEATHER:
                    armorTypeLabel = CombatDomainKeys.ARMOR_VISUAL_LEATHER;
                    return true;
                case ModCompatKeys.CAP_TYPE_CHAIN:
                    armorTypeLabel = CombatDomainKeys.ARMOR_VISUAL_CHAIN;
                    return true;
                default:
                    armorTypeLabel = CombatDomainKeys.ARMOR_VISUAL_PLATE;
                    return true;
            }
        }
        internal static float ResolveTierStatMultiplier(int capType)
        {
            switch (capType)
            {
                case ModCompatKeys.CAP_TYPE_LEATHER: return SCALE_LEATHER;
                case ModCompatKeys.CAP_TYPE_CHAIN: return SCALE_CHAIN;
                default: return SCALE_PLATE;
            }
        }

        internal static void SetTestOverrides(bool? isCapActive, int? textureArchive, bool? universalArmorTypes)
        {
            testOverrideIsCapActive = isCapActive;
            testOverrideTextureArchive = textureArchive;
            testOverrideUniversalArmorTypes = universalArmorTypes;
        }

        private static int ResolveVanillaModeVariantCount(DaggerfallUnityItem item, int capType)
        {
            if (item == null)
                return 1;

            int tplVariants = Mathf.Max(1, item.ItemTemplate.variants);
            if (item.TemplateIndex == ModCompatKeys.CAP_TPL_HELM)
                return Mathf.Max(6, tplVariants);
            if (item.TemplateIndex == ModCompatKeys.CAP_TPL_BOOTS)
                return capType == ModCompatKeys.CAP_TYPE_LEATHER ? 1 : Mathf.Max(3, tplVariants);
            if (item.TemplateIndex == ModCompatKeys.CAP_TPL_GAUNTLETS)
                return capType == ModCompatKeys.CAP_TYPE_LEATHER ? 1 : Mathf.Max(2, tplVariants);
            if (item.TemplateIndex == ModCompatKeys.CAP_TPL_GREAVES)
                return Mathf.Max(7, tplVariants);

            return Mathf.Max(5, tplVariants);
        }

        internal static void PrimeAllCapVariantCapacities()
        {
            if (!IsCapActive || !CustomMaterialCapVanillaVariantBridge.EnableVanillaVariantInjection)
                return;

            for (int recIdx = ModCompatKeys.CAP_REC_BOOTS; recIdx <= ModCompatKeys.CAP_REC_RIGHT_PAULDRON; recIdx++)
            {
                for (int t = ModCompatKeys.CAP_TYPE_LEATHER; t <= ModCompatKeys.CAP_TYPE_PLATE; t++)
                {
                    int targetCount = Mathf.Clamp(
                        ResolveBaseCapOnlyVariantCount(null, t, recIdx) + GetVanillaRecordsForCapSlot(recIdx, t).Length,
                        1,
                        MAX_CAP_VARIANT_PROBE);
                    EnsureCapVariantArrayCapacity(t, recIdx, targetCount);
                }
            }
            variantArraysPrimed = true;
        }

        internal static int ReadCapVariantArrayCount(int capType, int recIdx)
        {
            object inst = GetCapInstance();
            if (inst == null || recIdx < 0 || recIdx > 6)
                return 0;

            FieldInfo field = capType == ModCompatKeys.CAP_TYPE_PLATE ? variantsPlateField
                : (capType == ModCompatKeys.CAP_TYPE_CHAIN ? variantsChainField : variantsLeatherField);
            if (field == null)
                return 0;

            int[] arr = field.GetValue(inst) as int[];
            return (arr != null && recIdx < arr.Length) ? arr[recIdx] : 0;
        }

        private static object GetCapInstance()
        {
            if (!reflectionResolved)
            {
                reflectionResolved = true;
                capMainType = ModCompatHelper.FindLoadedType(ModCompatKeys.CAP_TYPE_MAIN);
                if (capMainType != null)
                {
                    const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
                    instanceField = capMainType.GetField(ModCompatKeys.CAP_FIELD_INSTANCE, flags);
                    textureArchiveField = capMainType.GetField(ModCompatKeys.CAP_FIELD_TEXTURE_ARCHIVE, flags);
                    universalArmorTypesField = capMainType.GetField(ModCompatKeys.CAP_FIELD_UNIVERSAL_ARMOR_TYPES, flags);
                    convertToField = capMainType.GetField(ModCompatKeys.CAP_FIELD_CONVERT_TO, flags);
                    variantsLeatherField = capMainType.GetField(ModCompatKeys.CAP_FIELD_VARIANTS_LEATHER, flags);
                    variantsChainField = capMainType.GetField(ModCompatKeys.CAP_FIELD_VARIANTS_CHAIN, flags);
                    variantsPlateField = capMainType.GetField(ModCompatKeys.CAP_FIELD_VARIANTS_PLATE, flags);
                }
            }

            return instanceField?.GetValue(null);
        }
    }
}

