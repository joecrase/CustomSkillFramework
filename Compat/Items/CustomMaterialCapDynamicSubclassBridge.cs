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
        private const string DYNAMIC_ASSEMBLY_NAME = "CustomSkillFramework.CapDynamicProxy";
        private const string DYNAMIC_MODULE_NAME = "CapDynamicProxy.dll";
        private const string PROP_INVENTORY_TEXTURE_RECORD = "InventoryTextureRecord";
        private const string GETTER_INVENTORY_TEXTURE_RECORD = "get_InventoryTextureRecord";
        private const string PROP_CURRENT_VARIANT = "CurrentVariant";
        private const string SETTER_CURRENT_VARIANT = "set_CurrentVariant";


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

        private static bool installAttempted;
        private static readonly HashSet<long> syncedVanillaCapItemStates = new HashSet<long>();

        internal static void ClearSyncedStateCache()
        {
            syncedVanillaCapItemStates.Clear();
        }

        /// <summary>
        /// Emits and registers <c>InventoryTextureRecord</c>-preserving subclasses for CAP templates
        /// <c>1300..1306</c> once per session when CAP is active.
        /// </summary>
        public static void EnsureInstalled()
        {
            if (installAttempted || !CustomMaterialCapCompat.IsCapActive || DaggerfallUnity.Instance?.ItemHelper == null)
                return;

            installAttempted = true;
            ItemHelper helper = DaggerfallUnity.Instance.ItemHelper;

            try
            {
                var asmName = new AssemblyName(DYNAMIC_ASSEMBLY_NAME);
                AssemblyBuilder asmBuilder = AssemblyBuilder.DefineDynamicAssembly(asmName, AssemblyBuilderAccess.Run);
                ModuleBuilder modBuilder = asmBuilder.DefineDynamicModule(DYNAMIC_MODULE_NAME);

                FieldInfo dyeColorField = typeof(DaggerfallUnityItem).GetField(
                    "dyeColor", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                MethodInfo postHookMethod = typeof(CustomMaterialCapDynamicSubclassBridge).GetMethod(
                    nameof(OnCapInventoryTextureRecordRead), BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                MethodInfo preVariantHook = typeof(CustomMaterialCapCyclingFixBridge).GetMethod(
                    nameof(CustomMaterialCapCyclingFixBridge.BeforeCapCurrentVariantSet), BindingFlags.Static | BindingFlags.Public);
                MethodInfo postVariantHook = typeof(CustomMaterialCapCyclingFixBridge).GetMethod(
                    nameof(CustomMaterialCapCyclingFixBridge.AfterCapCurrentVariantSet), BindingFlags.Static | BindingFlags.Public);

                if (dyeColorField == null || postHookMethod == null)
                    return;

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

                if (registeredCount > 0 && CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"CustomMaterialCapDynamicSubclassBridge.EnsureInstalled: registered {registeredCount} CAP proxy item classes (1300-1306).");
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"CustomMaterialCapDynamicSubclassBridge.EnsureInstalled: skipped dynamic proxy emission ({ex.Message}).");
            }
        }

        /// <summary>
        /// Invoked by emitted CAP proxy subclasses immediately after <c>base.InventoryTextureRecord</c>
        /// executes, restoring <see cref="DaggerfallUnityItem.dyeColor"/> to the item's custom dye slot
        /// (<c>26..31</c>) whenever <paramref name="item"/> carries a registered custom material.
        /// </summary>
        public static void OnCapInventoryTextureRecordRead(DaggerfallUnityItem item, int previousDyeColor, int actualRecord)
        {
            if (item == null)
                return;

            CustomMaterialDefinition mat = CustomMaterialRegistry.HasAnyMaterials
                ? CustomMaterialRegistry.GetMaterialForItem(item)
                : null;
            if (mat == null)
            {
                long stateKey = ((long)item.UID.GetHashCode() << 32) | (uint)item.message;
                if (syncedVanillaCapItemStates.Add(stateKey))
                    CustomMaterialCapVisualBridge.SyncVanillaCapItemVisuals(item);

                int activeType = CustomMaterialCapCompat.IsUniversalArmorTypesActive && item.message >= 0
                    ? Mathf.Clamp(CustomMaterialCapCompat.GetTypeFromMessage(item.message), ModCompatKeys.CAP_TYPE_LEATHER, ModCompatKeys.CAP_TYPE_PLATE)
                    : (CustomMaterialCapCompat.TryResolveActiveCapArmorType(item, out int resolvedType) ? resolvedType : ModCompatKeys.CAP_TYPE_PLATE);

                int variant = Mathf.Max(0, CustomMaterialCapCompat.GetVariantFromMessage(item.message));
                int rawMat = CustomMaterialRriCompat.ResolveRawMaterialValue(item);
                bool isInjected = CustomMaterialCapCompat.TryResolveInjectedVanillaSource(item, activeType, variant, out int vArch, out int vRec);
                if (isInjected && DaggerfallUnity.Instance?.ItemHelper != null)
                {
                    DyeColors targetDye = DaggerfallUnity.Instance.ItemHelper.GetArmorDyeColor((ArmorMaterialTypes)rawMat);
                    if (targetDye != DyeColors.Unchanged)
                        item.dyeColor = targetDye;

                    int invArch = item.InventoryTextureArchive;
                    if (invArch >= ModCompatKeys.CAP_ARCHIVE_MIN && invArch <= ModCompatKeys.CAP_ARCHIVE_MAX)
                        CustomMaterialCapVisualBridge.EnsureVanillaRecordSeeded(item, invArch, actualRecord, vArch, vRec, targetDye);
                }
                else
                {
                    item.dyeColor = DyeColors.Chain;
                }

                if (CustomSkillFrameworkMod.VerboseLogging && rawMat >= (int)ArmorMaterialTypes.Steel)
                {
                    int invArch = item.InventoryTextureArchive;
                    bool hasNewDyeKey = CustomMaterialItemTintHelper.HasSeededImageKeyForTest((int)item.dyeColor, invArch, actualRecord, true);
                    CustomSkillFrameworkMod.LogTrace(
                        $"CustomMaterialCapDynamicSubclassBridge.OnCapInventoryTextureRecordRead: type={item.GetType().Name}, tpl={item.TemplateIndex}, rawMat={rawMat}, msg={item.message}, activeType={activeType}, var={variant}, invArch={invArch}, actualRec={actualRecord}, hasNewKey={hasNewDyeKey}, injected={isInjected} ({vArch}:{vRec}), prevDye={previousDyeColor}, newDye={(int)item.dyeColor}.");
                }
                return;
            }

            int customSlot = CustomMaterialItemTintHelper.ResolveCustomDyeSlot(mat);
            if (customSlot >= 26)
            {
                item.dyeColor = (DyeColors)customSlot;
                int invArch = item.InventoryTextureArchive;
                if (invArch >= ModCompatKeys.CAP_ARCHIVE_MIN && invArch <= ModCompatKeys.CAP_ARCHIVE_MAX &&
                    !CustomMaterialItemTintHelper.HasSeededImageKeyForTest(customSlot, invArch, actualRecord, true))
                {
                    int activeType = CustomMaterialCapCompat.IsUniversalArmorTypesActive && item.message >= 0
                        ? Mathf.Clamp(CustomMaterialCapCompat.GetTypeFromMessage(item.message), ModCompatKeys.CAP_TYPE_LEATHER, ModCompatKeys.CAP_TYPE_PLATE)
                        : (CustomMaterialCapCompat.TryResolveActiveCapArmorType(item, out int resolvedType) ? resolvedType : ModCompatKeys.CAP_TYPE_PLATE);
                    int activeVariant = Mathf.Max(0, CustomMaterialCapCompat.GetVariantFromMessage(item.message));
                    CustomMaterialCapVisualBridge.ApplyCapVisuals(item, mat, activeType, activeVariant);
                }
            }
            else if (previousDyeColor >= 26)
            {
                item.dyeColor = (DyeColors)previousDyeColor;
            }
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
                PROP_INVENTORY_TEXTURE_RECORD, BindingFlags.Instance | BindingFlags.Public);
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

            // Override InventoryTextureRecord getter:
            // int savedDye = (int)this.dyeColor;
            // int record = base.InventoryTextureRecord;
            // OnCapInventoryTextureRecordRead(this, savedDye);
            // return record;
            MethodBuilder getMb = tb.DefineMethod(
                GETTER_INVENTORY_TEXTURE_RECORD,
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

            il.Emit(OpCodes.Ldloc, recordLocal);
            il.Emit(OpCodes.Ret);

            PropertyBuilder pb = tb.DefineProperty(
                PROP_INVENTORY_TEXTURE_RECORD,
                PropertyAttributes.None,
                typeof(int),
                null);
            pb.SetGetMethod(getMb);

            PropertyInfo baseVarProp = baseCapType.GetProperty(
                PROP_CURRENT_VARIANT, BindingFlags.Instance | BindingFlags.Public);
            MethodInfo baseVarSetter = baseVarProp?.GetSetMethod();
            if (baseVarSetter != null && baseVarSetter.IsVirtual && preVariantHook != null && postVariantHook != null)
            {
                MethodBuilder setVarMb = tb.DefineMethod(
                    SETTER_CURRENT_VARIANT,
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
                    PROP_CURRENT_VARIANT,
                    PropertyAttributes.None,
                    typeof(int),
                    null);
                varPb.SetSetMethod(setVarMb);
            }

            return tb.CreateType();
        }
    }
}
