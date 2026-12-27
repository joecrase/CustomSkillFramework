using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Dynamically emits lightweight runtime subclasses of <c>Configurable Armor Progression</c>'s
    /// <c>ItemCuirass..ItemBoots</c> (<c>1300..1306</c>) via <see cref="System.Reflection.Emit"/>
    /// so <see cref="DaggerfallUnityItem.InventoryTextureRecord"/> preserves custom dye slots
    /// (<c>26..31</c>) instead of overwriting <see cref="DaggerfallUnityItem.dyeColor"/> with
    /// <see cref="DyeColors.Chain"/> (<c>17</c>).
    /// </summary>
    /// <seealso cref="CustomMaterialCapCompat"/>
    /// <seealso cref="CustomMaterialCapVisualBridge"/>
    public static class CustomMaterialCapDynamicSubclassBridge
    {
        private static readonly string[] CapItemClassNames =
        {
            "VanillaArmorReplacer.ItemCuirass",       // 1300
            "VanillaArmorReplacer.ItemGauntlets",     // 1301
            "VanillaArmorReplacer.ItemGreaves",       // 1302
            "VanillaArmorReplacer.ItemPauldronLeft",  // 1303
            "VanillaArmorReplacer.ItemPauldronRight", // 1304
            "VanillaArmorReplacer.ItemHelm",          // 1305
            "VanillaArmorReplacer.ItemBoots"          // 1306
        };

        private struct CapItemSyncKey : IEquatable<CapItemSyncKey>
        {
            public readonly ulong Uid;
            public readonly int Message;

            public CapItemSyncKey(ulong uid, int message)
            {
                Uid = uid;
                Message = message;
            }

            public bool Equals(CapItemSyncKey other) => Uid == other.Uid && Message == other.Message;
            public override bool Equals(object obj) => obj is CapItemSyncKey other && Equals(other);
            public override int GetHashCode() => unchecked((Uid.GetHashCode() * 397) ^ Message);
        }

        private static bool installAttempted;
        private static readonly HashSet<CapItemSyncKey> syncedVanillaCapItemStates = new HashSet<CapItemSyncKey>();

        internal static void ClearSyncedStateCache()
        {
            syncedVanillaCapItemStates.Clear();
            CustomMaterialCapCyclingFixBridge.ClearCyclingStateCache();
        }

        /// <summary>
        /// Emits and registers <c>InventoryTextureRecord</c>-preserving subclasses for CAP templates
        /// <c>1300..1306</c> once per session when CAP is active.
        /// </summary>
        public static void EnsureInstalled()
        {
            if (installAttempted)
                return;

            if (!CustomMaterialCapCompat.IsCapActive || DaggerfallUnity.Instance?.ItemHelper == null)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("CustomMaterialCapDynamicSubclassBridge.EnsureInstalled: early exit (CAP inactive or ItemHelper null).");
                return;
            }

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("CustomMaterialCapDynamicSubclassBridge.EnsureInstalled: entry.");

            installAttempted = true;
            ItemHelper helper = DaggerfallUnity.Instance.ItemHelper;

            try
            {
                var asmName = new AssemblyName(ModCompatKeys.CAP_PROXY_ASSEMBLY_NAME);
                AssemblyBuilder asmBuilder = AssemblyBuilder.DefineDynamicAssembly(asmName, AssemblyBuilderAccess.Run);
                ModuleBuilder modBuilder = asmBuilder.DefineDynamicModule(ModCompatKeys.CAP_PROXY_MODULE_NAME);

                FieldInfo dyeColorField = typeof(DaggerfallUnityItem).GetField(
                    "dyeColor", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                MethodInfo postHookMethod = typeof(CustomMaterialCapDynamicSubclassBridge).GetMethod(
                    nameof(ResolveAndSyncCapTextureRecord), BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                MethodInfo preVariantHook = typeof(CustomMaterialCapCyclingFixBridge).GetMethod(
                    nameof(CustomMaterialCapCyclingFixBridge.BeforeCapCurrentVariantSet), BindingFlags.Static | BindingFlags.Public);
                MethodInfo postVariantHook = typeof(CustomMaterialCapCyclingFixBridge).GetMethod(
                    nameof(CustomMaterialCapCyclingFixBridge.AfterCapCurrentVariantSet), BindingFlags.Static | BindingFlags.Public);

                if (dyeColorField == null || postHookMethod == null)
                {
                    if (CustomSkillFrameworkMod.VerboseLogging)
                        CustomSkillFrameworkMod.LogTrace("CustomMaterialCapDynamicSubclassBridge.EnsureInstalled: early exit (missing dyeColorField or postHookMethod).");
                    return;
                }

                int registeredCount = 0;
                for (int i = 0; i < CapItemClassNames.Length; i++)
                {
                    int templateIndex = ModCompatKeys.CAP_TEMPLATE_MIN + i;
                    Type baseCapType = ModCompatHelper.FindLoadedType(CapItemClassNames[i]);
                    if (baseCapType == null || baseCapType.IsSealed)
                        continue;

                    Type proxyType = EmitProxySubclass(modBuilder, baseCapType, dyeColorField, postHookMethod, preVariantHook, postVariantHook);
                    if (proxyType == null)
                        continue;

                    helper.RegisterCustomItem(templateIndex, ItemGroups.Armor, proxyType);
                    registeredCount++;
                }

                CustomMaterialCapCompat.PrimeAllCapVariantCapacities();
                CapVariantWatchdog.RunStartupAuditIfNeeded();

                if (registeredCount > 0 && CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"CustomMaterialCapDynamicSubclassBridge.EnsureInstalled: registered {registeredCount} CAP proxy item classes (1300-1306).");
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"CustomMaterialCapDynamicSubclassBridge.EnsureInstalled: skipped dynamic proxy emission ({ex.Message}).");
            }
        }

        /// <summary>
        /// Backward-compatible wrapper invoking <see cref="ResolveAndSyncCapTextureRecord"/>.
        /// </summary>
        public static void OnCapInventoryTextureRecordRead(DaggerfallUnityItem item, int previousDyeColor, int actualRecord)
        {
            ResolveAndSyncCapTextureRecord(item, previousDyeColor, actualRecord);
        }

        /// <summary>
        /// Invoked by emitted CAP proxy subclasses immediately after <c>base.InventoryTextureRecord</c> or
        /// <c>base.PlayerTextureRecord</c> executes, resolving the true <c>10000+</c> record for multi-digit
        /// variants (<c>variant &gt;= 10</c>) and restoring <see cref="DaggerfallUnityItem.dyeColor"/>.
        /// </summary>
        public static int ResolveAndSyncCapTextureRecord(DaggerfallUnityItem item, int previousDyeColor, int baseRecord)
        {
            if (item == null)
                return baseRecord;

            int rawMat = CustomMaterialRriCompat.ResolveRawMaterialValue(item);
            int activeType = ResolveFastCapArmorType(item, rawMat);
            int variant = Mathf.Max(0, CustomMaterialCapMessageCodec.GetVariantFromMessage(item.message));
            int effectiveRecord = baseRecord;

            if (CustomMaterialCapCompat.TextureArchiveMode == 3 && variant >= 10)
            {
                int recIdx = CustomMaterialCapMessageCodec.ResolveCapBaseTextureRecord(item);
                int typeOffset = activeType == ModCompatKeys.CAP_TYPE_PLATE ? 200 : (activeType == ModCompatKeys.CAP_TYPE_CHAIN ? 100 : 0);
                effectiveRecord = recIdx + typeOffset + (variant * 1000);
            }

            CustomMaterialDefinition mat = CustomMaterialRegistry.HasAnyMaterials
                ? CustomMaterialRegistry.GetMaterialForItem(item)
                : null;
            if (mat == null)
            {
                if (syncedVanillaCapItemStates.Add(new CapItemSyncKey(item.UID, item.message)))
                    CustomMaterialCapVisualBridge.SyncVanillaCapItemVisuals(item);

                bool isInjected = CustomMaterialCapCompat.TryResolveInjectedVanillaSource(item, activeType, variant, out int vArch, out int vRec);
                if (isInjected && DaggerfallUnity.Instance?.ItemHelper != null)
                {
                    DyeColors targetDye = DaggerfallUnity.Instance.ItemHelper.GetArmorDyeColor((ArmorMaterialTypes)rawMat);
                    if (targetDye != DyeColors.Unchanged)
                        item.dyeColor = targetDye;

                    int invArch = item.InventoryTextureArchive;
                    if (invArch >= ModCompatKeys.CAP_ARCHIVE_MIN && invArch <= ModCompatKeys.CAP_ARCHIVE_MAX)
                        CustomMaterialCapVisualBridge.EnsureVanillaRecordSeeded(item, invArch, effectiveRecord, vArch, vRec, targetDye);
                }
                else
                {
                    item.dyeColor = DyeColors.Chain;
                }
                return effectiveRecord;
            }

            int customSlot = CustomMaterialItemTintHelper.ResolveCustomDyeSlot(mat);
            if (customSlot >= ModCompatKeys.CUSTOM_DYE_SLOT_MIN)
            {
                item.dyeColor = (DyeColors)customSlot;
                int invArch = item.InventoryTextureArchive;
                if (invArch >= ModCompatKeys.CAP_ARCHIVE_MIN && invArch <= ModCompatKeys.CAP_ARCHIVE_MAX &&
                    !CustomMaterialItemTintHelper.HasSeededImageKeyForTest(customSlot, invArch, effectiveRecord, true))
                {
                    CustomMaterialCapVisualBridge.ApplyCapVisuals(item, mat, activeType, variant);
                }
            }
            else if (previousDyeColor >= ModCompatKeys.CUSTOM_DYE_SLOT_MIN)
            {
                item.dyeColor = (DyeColors)previousDyeColor;
            }

            return effectiveRecord;
        }

        private static int ResolveFastCapArmorType(DaggerfallUnityItem item, int rawMat)
        {
            if (CustomMaterialCapCompat.IsUniversalArmorTypesActive && item.message >= 0)
            {
                return Mathf.Clamp(
                    CustomMaterialCapMessageCodec.GetTypeFromMessage(item.message),
                    ModCompatKeys.CAP_TYPE_LEATHER,
                    ModCompatKeys.CAP_TYPE_PLATE);
            }

            if (rawMat == (int)ArmorMaterialTypes.Leather || item.NativeMaterialValue == (int)ArmorMaterialTypes.Leather)
                return ModCompatKeys.CAP_TYPE_LEATHER;
            if (rawMat == (int)ArmorMaterialTypes.Chain || rawMat == (int)ArmorMaterialTypes.Chain2 ||
                item.NativeMaterialValue == (int)ArmorMaterialTypes.Chain || item.NativeMaterialValue == (int)ArmorMaterialTypes.Chain2)
                return ModCompatKeys.CAP_TYPE_CHAIN;
            return ModCompatKeys.CAP_TYPE_PLATE;
        }

        private static Type EmitProxySubclass(
            ModuleBuilder modBuilder,
            Type baseCapType,
            FieldInfo dyeColorField,
            MethodInfo postHookMethod,
            MethodInfo preVariantHook,
            MethodInfo postVariantHook)
        {
            PropertyInfo baseProp = baseCapType.GetProperty(
                ModCompatKeys.CAP_PROP_INVENTORY_TEXTURE_RECORD, BindingFlags.Instance | BindingFlags.Public);
            MethodInfo baseGetter = baseProp?.GetGetMethod();
            if (baseGetter == null || !baseGetter.IsVirtual)
                return null;

            string proxyName = $"CustomSkillFramework.Dynamic.CsfProxy_{baseCapType.Name}";
            TypeBuilder tb = modBuilder.DefineType(
                proxyName,
                TypeAttributes.Public | TypeAttributes.Class | TypeAttributes.Sealed,
                baseCapType);

            // Default parameterless constructor required by ItemCollection deserialization & ItemBuilder
            ConstructorBuilder ctor = tb.DefineConstructor(
                MethodAttributes.Public,
                CallingConventions.Standard,
                Type.EmptyTypes);
            ConstructorInfo baseCtor = baseCapType.GetConstructor(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null, Type.EmptyTypes, null);
            if (baseCtor == null)
                return null;

            ILGenerator ctorIl = ctor.GetILGenerator();
            ctorIl.Emit(OpCodes.Ldarg_0);
            ctorIl.Emit(OpCodes.Call, baseCtor);
            ctorIl.Emit(OpCodes.Ret);

            EmitTextureRecordGetterOverride(
                tb,
                ModCompatKeys.CAP_PROP_INVENTORY_TEXTURE_RECORD,
                ModCompatKeys.CAP_GETTER_INVENTORY_TEXTURE_RECORD,
                baseGetter,
                dyeColorField,
                postHookMethod);

            PropertyInfo basePlayerRecProp = baseCapType.GetProperty(
                ModCompatKeys.CAP_PROP_PLAYER_TEXTURE_RECORD, BindingFlags.Instance | BindingFlags.Public);
            MethodInfo basePlayerRecGetter = basePlayerRecProp?.GetGetMethod();
            if (basePlayerRecGetter != null && basePlayerRecGetter.IsVirtual && basePlayerRecGetter != baseGetter)
            {
                EmitTextureRecordGetterOverride(
                    tb,
                    ModCompatKeys.CAP_PROP_PLAYER_TEXTURE_RECORD,
                    ModCompatKeys.CAP_GETTER_PLAYER_TEXTURE_RECORD,
                    basePlayerRecGetter,
                    dyeColorField,
                    postHookMethod);
            }

            PropertyInfo baseVarProp = baseCapType.GetProperty(
                ModCompatKeys.CAP_PROP_CURRENT_VARIANT, BindingFlags.Instance | BindingFlags.Public);
            MethodInfo baseVarSetter = baseVarProp?.GetSetMethod();
            if (baseVarSetter != null && baseVarSetter.IsVirtual && preVariantHook != null && postVariantHook != null)
            {
                MethodBuilder setVarMb = tb.DefineMethod(
                    ModCompatKeys.CAP_SETTER_CURRENT_VARIANT,
                    MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.HideBySig | MethodAttributes.SpecialName,
                    typeof(void),
                    new[] { typeof(int) });

                ILGenerator varIl = setVarMb.GetILGenerator();
                varIl.Emit(OpCodes.Ldarg_0);
                varIl.Emit(OpCodes.Ldarg_1);
                varIl.Emit(OpCodes.Call, preVariantHook);

                varIl.Emit(OpCodes.Ldarg_0);
                varIl.Emit(OpCodes.Ldarg_1);
                varIl.Emit(OpCodes.Call, baseVarSetter);

                varIl.Emit(OpCodes.Ldarg_0);
                varIl.Emit(OpCodes.Call, postVariantHook);
                varIl.Emit(OpCodes.Ret);

                PropertyBuilder varPb = tb.DefineProperty(
                    ModCompatKeys.CAP_PROP_CURRENT_VARIANT,
                    PropertyAttributes.None,
                    typeof(int),
                    null);
                varPb.SetSetMethod(setVarMb);
            }

            return tb.CreateType();
        }
        private static void EmitTextureRecordGetterOverride(
    TypeBuilder tb,
    string propertyName,
    string getterName,
    MethodInfo baseGetter,
    FieldInfo dyeColorField,
    MethodInfo postHookMethod)
        {
            MethodBuilder getMb = tb.DefineMethod(
                getterName,
                MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.HideBySig | MethodAttributes.SpecialName,
                typeof(int),
                Type.EmptyTypes);

            ILGenerator il = getMb.GetILGenerator();
            LocalBuilder savedDyeLocal = il.DeclareLocal(typeof(int));
            LocalBuilder recordLocal = il.DeclareLocal(typeof(int));

            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, dyeColorField);
            il.Emit(OpCodes.Stloc, savedDyeLocal);

            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, baseGetter);
            il.Emit(OpCodes.Stloc, recordLocal);

            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldloc, savedDyeLocal);
            il.Emit(OpCodes.Ldloc, recordLocal);
            il.Emit(OpCodes.Call, postHookMethod);
            il.Emit(OpCodes.Ret);

            PropertyBuilder pb = tb.DefineProperty(propertyName, PropertyAttributes.None, typeof(int), null);
            pb.SetGetMethod(getMb);
        }


    }
}
