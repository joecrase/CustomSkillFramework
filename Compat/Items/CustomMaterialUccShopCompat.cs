using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Compatibility bridge for UsefulConsoleCommands' UCCShopWindow (ConsoleCommandNames.UCC_OPENSHOP console command).
    /// Supports targeted custom material queries ("openshop armor glass", "openshop weapons glass", "openshop glass"),
    /// appends registered custom materials to full catalog shelves ("openshop armor" / "openshop weapons")
    /// without mutating vanilla entries, and rolls custom materials onto randomized shop shelves.
    /// </summary>
    internal static class CustomMaterialUccShopCompat
    {
        private const string UCC_SHOP_WINDOW_TYPE_NAME = "UCCShopWindow";
        private const string UCC_SHOP_WINDOW_FULL_NAME = "DaggerfallWorkshop.Game.UserInterfaceWindows.UCCShopWindow";
        private const string MERCHANT_ITEMS_PROPERTY = "MerchantItems";
        private const string NO_ITEMS_FOUND_PREFIX = "Error - No items were found";
        private const string NO_ITEMS_FOUND_ERROR = "Error - No items were found, check the usage notes.";
        private const string SHOP_WINDOW_OPENED_MSG = "Shop Window has been opened.";

        private static readonly HashSet<int> processedWindowIds = new HashSet<int>();
        private static string[] lastOpenShopArgs = Array.Empty<string>();
        private static Wenzil.Console.ConsoleCommandCallback originalOpenShopCallback;
        private static Type cachedUccShopWindowType;
        private static bool isHooked = false;

        public static void Initialize()
        {
            if (isHooked)
                return;

            WindowRouter.OnWindowPushed<DaggerfallInventoryWindow>(HandleInventoryOrUccShopPushed);
            Wenzil.Console.Console.OnConsoleLog += HandleConsoleLog;
            TryWrapOpenShopCommand();
            isHooked = true;
            CustomSkillFrameworkMod.LogTrace("CustomMaterialUccShopCompat.Initialize: hooked UCCShopWindow via WindowRouter + Console.OnConsoleLog.");
        }

        public static void ClearProcessedCache()
        {
            processedWindowIds.Clear();
            lastOpenShopArgs = Array.Empty<string>();
        }

        internal static void TryWrapOpenShopCommand()
        {
            if (!Wenzil.Console.ConsoleCommandsDatabase.TryGetCommand(ConsoleCommandNames.UCC_OPENSHOP, out Wenzil.Console.ConsoleCommand cmd))
                return;

            if (cmd.callback == null || cmd.callback == ExecuteWrappedOpenShop)
                return;

            originalOpenShopCallback = cmd.callback;
            cachedUccShopWindowType = cmd.callback.Method?.DeclaringType?.Assembly?.GetType(UCC_SHOP_WINDOW_FULL_NAME)
                ?? FindUccShopWindowType();

            Wenzil.Console.ConsoleCommandsDatabase.RegisterCommand(
                ConsoleCommandNames.UCC_OPENSHOP,
                cmd.description,
                cmd.usage,
                ExecuteWrappedOpenShop);
        }

        private static Type FindUccShopWindowType()
        {
            if (cachedUccShopWindowType != null)
                return cachedUccShopWindowType;

            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type t = assemblies[i].GetType(UCC_SHOP_WINDOW_FULL_NAME, throwOnError: false);
                if (t != null)
                {
                    cachedUccShopWindowType = t;
                    return t;
                }
            }
            return null;
        }

        private static object CreateUccShopWindowInstance(Type uccType, DaggerfallWorkshop.Game.UserInterface.IUserInterfaceManager uiManager)
        {
            ConstructorInfo[] ctors = uccType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            for (int i = 0; i < ctors.Length; i++)
            {
                ParameterInfo[] parameters = ctors[i].GetParameters();
                if (parameters.Length >= 1 && parameters[0].ParameterType.IsInstanceOfType(uiManager))
                {
                    object[] ctorArgs = new object[parameters.Length];
                    ctorArgs[0] = uiManager;
                    for (int p = 1; p < parameters.Length; p++)
                        ctorArgs[p] = parameters[p].HasDefaultValue ? parameters[p].DefaultValue : null;
                    return ctors[i].Invoke(ctorArgs);
                }
            }
            return null;
        }

        private static string ExecuteWrappedOpenShop(params string[] args)
        {
            string result = originalOpenShopCallback != null
                ? originalOpenShopCallback(args)
                : NO_ITEMS_FOUND_ERROR;

            if (!string.IsNullOrEmpty(result) &&
                result.StartsWith(NO_ITEMS_FOUND_PREFIX, StringComparison.OrdinalIgnoreCase) &&
                args != null && args.Length > 0 &&
                CustomMaterialRegistry.HasAnyMaterials)
            {
                var targetedShelf = new ItemCollection();
                int added = TryPopulateTargetedMaterialShelf(targetedShelf, args);
                if (added > 0)
                {
                    Type uccType = FindUccShopWindowType();
                    if (uccType != null && DaggerfallUI.UIManager != null)
                    {
                        object winObj = CreateUccShopWindowInstance(uccType, DaggerfallUI.UIManager);
                        if (winObj is DaggerfallInventoryWindow uccInvWin)
                        {
                            PropertyInfo merchantProp = uccType.GetProperty(
                                MERCHANT_ITEMS_PROPERTY,
                                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                            merchantProp?.SetValue(uccInvWin, targetedShelf, null);
                            processedWindowIds.Add(uccInvWin.GetHashCode());
                            DaggerfallUI.UIManager.PushWindow(uccInvWin);
                            CustomSkillFrameworkMod.LogTrace($"CustomMaterialUccShopCompat: opened targeted UCCShopWindow with {added} item(s).");
                            return SHOP_WINDOW_OPENED_MSG;
                        }
                    }
                }
            }

            return result;
        }

        private static void HandleConsoleLog(string line)
        {
            if (string.IsNullOrWhiteSpace(line) || !line.StartsWith("> ", StringComparison.Ordinal))
                return;

            string rawCmd = line.Substring(2).Trim();
            string[] tokens = rawCmd.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0 || !string.Equals(tokens[0], ConsoleCommandNames.UCC_OPENSHOP, StringComparison.OrdinalIgnoreCase))
                return;

            // Ensure "openshop" is wrapped even if UsefulConsoleCommands loaded after CustomSkillFramework
            TryWrapOpenShopCommand();
            lastOpenShopArgs = tokens.Skip(1).ToArray();
        }

        private static void HandleInventoryOrUccShopPushed(DaggerfallInventoryWindow window)
        {
            if (window == null || !CustomMaterialRegistry.HasAnyMaterials)
                return;

            Type winType = window.GetType();
            if (!string.Equals(winType.Name, UCC_SHOP_WINDOW_TYPE_NAME, StringComparison.Ordinal))
                return;

            int winHash = window.GetHashCode();
            if (!processedWindowIds.Add(winHash))
                return;

            PropertyInfo merchantProp = winType.GetProperty(
                MERCHANT_ITEMS_PROPERTY,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (!(merchantProp?.GetValue(window, null) is ItemCollection merchantItems))
                return;

            string[] cmdArgs = lastOpenShopArgs;
            lastOpenShopArgs = Array.Empty<string>();

            int added = PopulateUccShopShelf(merchantItems, cmdArgs);
            if (added > 0)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialUccShopCompat: populated {added} custom material item(s) into UCCShopWindow.");
                window.Refresh(refreshPaperDoll: false);
            }
        }

        internal static int PopulateUccShopShelf(ItemCollection merchantItems, string[] openShopArgs = null)
        {
            if (merchantItems == null || !CustomMaterialRegistry.HasAnyMaterials)
                return 0;

            // Targeted custom-material query (e.g. "openshop armor glass", "openshop weapons glass", "openshop glass"):
            // UCC leaves MerchantItems empty when the material token is not a vanilla enum name.
            if (merchantItems.Count == 0 && openShopArgs != null && openShopArgs.Length >= 1)
            {
                int targetedAdded = TryPopulateTargetedMaterialShelf(merchantItems, openShopArgs);
                if (targetedAdded > 0)
                    return targetedAdded;
            }

            if (merchantItems.Count == 0)
                return 0;

            int armorCount = 0;
            int weaponCount = 0;
            int otherCount = 0;
            var distinctArmorMats = new HashSet<int>();
            var distinctWeaponMats = new HashSet<int>();
            var distinctTemplates = new HashSet<int>();

            for (int i = 0; i < merchantItems.Count; i++)
            {
                DaggerfallUnityItem it = merchantItems.GetItem(i);
                if (it == null)
                    continue;

                distinctTemplates.Add(it.TemplateIndex);
                if (it.ItemGroup == ItemGroups.Armor)
                {
                    armorCount++;
                    distinctArmorMats.Add(it.NativeMaterialValue);
                }
                else if (it.ItemGroup == ItemGroups.Weapons)
                {
                    weaponCount++;
                    distinctWeaponMats.Add(it.NativeMaterialValue);
                }
                else
                {
                    otherCount++;
                }
            }

            // Single-item all-materials mode (e.g. "openshop armor cuirass" or "openshop weapons longsword"):
            // All vanilla rows share 1 TemplateIndex across >= 8 distinct materials.
            bool isSingleArmorTemplateCatalog = otherCount == 0 && weaponCount == 0 && distinctTemplates.Count == 1 && distinctArmorMats.Count >= 8;
            bool isSingleWeaponTemplateCatalog = otherCount == 0 && armorCount == 0 && distinctTemplates.Count == 1 && distinctWeaponMats.Count >= 8;

            if (isSingleArmorTemplateCatalog || isSingleWeaponTemplateCatalog)
            {
                PlayerEntity player = GameManager.Instance?.PlayerEntity;
                Genders gender = player?.Gender ?? Genders.Male;
                Races race = player?.Race ?? Races.Breton;
                int singleTemplateIndex = merchantItems.GetItem(0).TemplateIndex;
                int addedSingle = 0;

                foreach (var kvp in CustomMaterialRegistry.DefinitionsById)
                {
                    CustomMaterialDefinition mat = kvp.Value;
                    if (mat == null || mat.IsFallback || !mat.AllowShops || mat.DropWeight <= 0f)
                        continue;

                    if (isSingleArmorTemplateCatalog && mat.ArmorRating > 0)
                    {
                        DaggerfallUnityItem piece = ItemBuilder.CreateArmor(gender, race, (Armor)singleTemplateIndex, ArmorMaterialTypes.Iron);
                        if (!CustomMaterialLootHook.ItemMatchesTargetTags(piece, mat.TargetWeaponTags))
                            continue;

                        if (CustomMaterialItemApplier.ApplyDefinitionToItem(piece, mat))
                        {
                            CustomMaterialLootHook.TryMarkProcessedUid(piece.UID);
                            merchantItems.AddItem(piece);
                            addedSingle++;
                        }
                    }
                    else if (isSingleWeaponTemplateCatalog && (mat.DamageModifier != 0 || mat.ToHitModifier != 0 || mat.EquivalentTier != WeaponMaterialTypes.Iron))
                    {
                        DaggerfallUnityItem wep = ItemBuilder.CreateWeapon((Weapons)singleTemplateIndex, WeaponMaterialTypes.Iron);
                        if (!CustomMaterialLootHook.ItemMatchesTargetTags(wep, mat.TargetWeaponTags))
                            continue;

                        if (CustomMaterialItemApplier.ApplyDefinitionToItem(wep, mat))
                        {
                            CustomMaterialLootHook.TryMarkProcessedUid(wep.UID);
                            merchantItems.AddItem(wep);
                            addedSingle++;
                        }
                    }
                }
                return addedSingle;
            }

            // Full catalog mode (e.g. "openshop armor" or "openshop weapons"):
            // Append one complete set of each registered AllowShops custom material without mutating vanilla items.
            bool isFullArmorCatalog = otherCount == 0 && weaponCount == 0 && armorCount >= 80 && distinctArmorMats.Count >= 8;
            bool isFullWeaponCatalog = otherCount == 0 && armorCount == 0 && weaponCount >= 120 && distinctWeaponMats.Count >= 8;

            if (isFullArmorCatalog || isFullWeaponCatalog)
            {
                PlayerEntity player = GameManager.Instance?.PlayerEntity;
                Genders gender = player?.Gender ?? Genders.Male;
                Races race = player?.Race ?? Races.Breton;
                ItemHelper itemHelper = DaggerfallUnity.Instance?.ItemHelper;
                if (itemHelper == null)
                    return 0;

                int addedCount = 0;
                foreach (var kvp in CustomMaterialRegistry.DefinitionsById)
                {
                    CustomMaterialDefinition mat = kvp.Value;
                    if (mat == null || mat.IsFallback || !mat.AllowShops || mat.DropWeight <= 0f)
                        continue;

                    if (isFullArmorCatalog && mat.ArmorRating > 0)
                    {
                        Array armorEnum = itemHelper.GetEnumArray(ItemGroups.Armor);
                        for (int j = 0; j < armorEnum.Length; j++)
                        {
                            Armor armorType = (Armor)armorEnum.GetValue(j);
                            DaggerfallUnityItem piece = ItemBuilder.CreateArmor(gender, race, armorType, ArmorMaterialTypes.Iron);
                            if (!CustomMaterialLootHook.ItemMatchesTargetTags(piece, mat.TargetWeaponTags))
                                continue;

                            if (CustomMaterialItemApplier.ApplyDefinitionToItem(piece, mat))
                            {
                                CustomMaterialLootHook.TryMarkProcessedUid(piece.UID);
                                merchantItems.AddItem(piece);
                                addedCount++;
                            }
                        }
                    }
                    else if (isFullWeaponCatalog && (mat.DamageModifier != 0 || mat.ToHitModifier != 0 || mat.EquivalentTier != WeaponMaterialTypes.Iron))
                    {
                        Array weaponEnum = itemHelper.GetEnumArray(ItemGroups.Weapons);
                        for (int j = 0; j < weaponEnum.Length; j++)
                        {
                            Weapons wepType = (Weapons)weaponEnum.GetValue(j);
                            if (wepType == Weapons.Arrow)
                                continue;

                            DaggerfallUnityItem wep = ItemBuilder.CreateWeapon(wepType, WeaponMaterialTypes.Iron);
                            if (!CustomMaterialLootHook.ItemMatchesTargetTags(wep, mat.TargetWeaponTags))
                                continue;

                            if (CustomMaterialItemApplier.ApplyDefinitionToItem(wep, mat))
                            {
                                CustomMaterialLootHook.TryMarkProcessedUid(wep.UID);
                                merchantItems.AddItem(wep);
                                addedCount++;
                            }
                        }
                    }
                }
                return addedCount;
            }

            // Randomized shop shelf (e.g. "openshop", "openshop armorer", "openshop weaponsmith"):
            return CustomMaterialLootHook.ProcessItemCollection(merchantItems, forShop: true);
        }

        private static int TryPopulateTargetedMaterialShelf(ItemCollection merchantItems, string[] args)
        {
            bool wantArmor = false;
            bool wantWeapons = false;
            string materialQuery = null;

            string first = args[0].Trim();
            if (string.Equals(first, ConsoleCommandNames.UCC_OPT_ARMOR, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(first, "armour", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(first, "armorer", StringComparison.OrdinalIgnoreCase))
            {
                wantArmor = true;
                if (args.Length >= 2)
                    materialQuery = string.Join(" ", args, 1, args.Length - 1).Trim();
            }
            else if (string.Equals(first, "weapon", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(first, ConsoleCommandNames.UCC_OPT_WEAPONS, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(first, "weaponsmith", StringComparison.OrdinalIgnoreCase))
            {
                wantWeapons = true;
                if (args.Length >= 2)
                    materialQuery = string.Join(" ", args, 1, args.Length - 1).Trim();
            }
            else
            {
                // Shorthand: "openshop glass" -> include both armor and weapons for that material
                wantArmor = true;
                wantWeapons = true;
                materialQuery = string.Join(" ", args).Trim();
            }

            if (string.IsNullOrWhiteSpace(materialQuery))
                return 0;

            CustomMaterialDefinition mat = FindMaterialByIdOrName(materialQuery);
            if (mat == null || mat.IsFallback)
                return 0;

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            Genders gender = player?.Gender ?? Genders.Male;
            Races race = player?.Race ?? Races.Breton;
            ItemHelper itemHelper = DaggerfallUnity.Instance?.ItemHelper;
            if (itemHelper == null)
                return 0;

            int added = 0;
            if (wantArmor && mat.ArmorRating > 0)
            {
                Array armorEnum = itemHelper.GetEnumArray(ItemGroups.Armor);
                for (int j = 0; j < armorEnum.Length; j++)
                {
                    Armor armorType = (Armor)armorEnum.GetValue(j);
                    DaggerfallUnityItem piece = ItemBuilder.CreateArmor(gender, race, armorType, ArmorMaterialTypes.Iron);
                    if (!CustomMaterialLootHook.ItemMatchesTargetTags(piece, mat.TargetWeaponTags))
                        continue;

                    if (CustomMaterialItemApplier.ApplyDefinitionToItem(piece, mat))
                    {
                        CustomMaterialLootHook.TryMarkProcessedUid(piece.UID);
                        merchantItems.AddItem(piece);
                        added++;
                    }
                }
            }

            if (wantWeapons && (mat.DamageModifier != 0 || mat.ToHitModifier != 0 || mat.EquivalentTier != WeaponMaterialTypes.Iron))
            {
                Array weaponEnum = itemHelper.GetEnumArray(ItemGroups.Weapons);
                for (int j = 0; j < weaponEnum.Length; j++)
                {
                    Weapons wepType = (Weapons)weaponEnum.GetValue(j);
                    if (wepType == Weapons.Arrow)
                        continue;

                    DaggerfallUnityItem wep = ItemBuilder.CreateWeapon(wepType, WeaponMaterialTypes.Iron);
                    if (!CustomMaterialLootHook.ItemMatchesTargetTags(wep, mat.TargetWeaponTags))
                        continue;

                    if (CustomMaterialItemApplier.ApplyDefinitionToItem(wep, mat))
                    {
                        CustomMaterialLootHook.TryMarkProcessedUid(wep.UID);
                        merchantItems.AddItem(wep);
                        added++;
                    }
                }
            }

            return added;
        }

        private static CustomMaterialDefinition FindMaterialByIdOrName(string query)
        {
            CustomMaterialDefinition byId = CustomMaterialRegistry.GetById(query);
            if (byId != null && !byId.IsFallback)
                return byId;

            string trimmed = query.Trim();
            foreach (var kvp in CustomMaterialRegistry.DefinitionsById)
            {
                CustomMaterialDefinition candidate = kvp.Value;
                if (candidate != null && !candidate.IsFallback &&
                    string.Equals(candidate.DisplayName, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return candidate;
                }
            }

            return null;
        }
    }
}
