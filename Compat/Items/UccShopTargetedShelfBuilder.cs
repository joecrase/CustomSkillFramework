using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Parses targeted <c>openshop</c> material queries (e.g., <c>"openshop armor glass"</c>,
    /// <c>"openshop weapons glass"</c>, <c>"openshop glass"</c>) and constructs complete custom-material
    /// armor and weapon item sets.
    /// </summary>
    /// <seealso cref="UccShopShelfClassifier"/>
    /// <seealso cref="UccShopWindowFactory"/>
    internal static class UccShopTargetedShelfBuilder
    {
        /// <summary>
        /// Parses <paramref name="args"/> for a custom material ID or display name and populates
        /// <paramref name="merchantItems"/> with matching armor and/or weapon sets.
        /// </summary>
        /// <param name="merchantItems">
        /// The target <see cref="ItemCollection"/> to populate.
        /// </param>
        /// <param name="args">
        /// Console arguments following <c>openshop</c>.
        /// </param>
        /// <returns>
        /// The number of custom-material items added to <paramref name="merchantItems"/>.
        /// </returns>
        /// <seealso cref="ParseTargetedQueryArgs"/>
        /// <seealso cref="FindMaterialByIdOrName"/>
        public static int TryPopulateTargetedMaterialShelf(ItemCollection merchantItems, string[] args)
        {
            if (args == null || args.Length == 0)
            {
                CustomSkillFrameworkMod.LogTrace("UccShopTargetedShelfBuilder.TryPopulateTargetedMaterialShelf: early exit (args null or empty).");
                return 0;
            }

            string materialQuery = ParseTargetedQueryArgs(args, out bool wantArmor, out bool wantWeapons);
            if (string.IsNullOrWhiteSpace(materialQuery))
            {
                CustomSkillFrameworkMod.LogTrace($"UccShopTargetedShelfBuilder.TryPopulateTargetedMaterialShelf: early exit (empty materialQuery from args='{string.Join(" ", args)}').");
                return 0;
            }

            CustomMaterialDefinition mat = FindMaterialByIdOrName(materialQuery);
            if (mat == null || mat.IsFallback)
            {
                CustomSkillFrameworkMod.LogTrace($"UccShopTargetedShelfBuilder.TryPopulateTargetedMaterialShelf: early exit (no non-fallback custom material matched query='{materialQuery}').");
                return 0;
            }

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            Genders gender = player?.Gender ?? Genders.Male;
            Races race = player?.Race ?? Races.Breton;
            ItemHelper itemHelper = DaggerfallUnity.Instance?.ItemHelper;
            if (itemHelper == null)
            {
                UnityEngine.Debug.LogWarning("[CustomSkillFramework] UccShopTargetedShelfBuilder aborted: DaggerfallUnity.Instance.ItemHelper is null.");
                CustomSkillFrameworkMod.LogTrace("UccShopTargetedShelfBuilder.TryPopulateTargetedMaterialShelf: early exit (ItemHelper is null).");
                return 0;
            }

            int added = 0;
            if (wantArmor && mat.ArmorRating > 0)
                added += AddArmorSetForMaterial(merchantItems, itemHelper, gender, race, mat);

            if (wantWeapons && CanMaterialCraftWeapons(mat))
                added += AddWeaponSetForMaterial(merchantItems, itemHelper, mat);

            return added;
        }

        /// <summary>
        /// Determines whether <paramref name="mat"/> defines offensive combat stats or tier overrides
        /// suitable for generating weapon items.
        /// </summary>
        /// <param name="mat">The custom material definition to inspect.</param>
        /// <returns>
        /// <see langword="true"/> if <paramref name="mat"/> modifies damage, to-hit, or equivalent weapon tier;
        /// otherwise, <see langword="false"/>.
        /// </returns>
        public static bool CanMaterialCraftWeapons(CustomMaterialDefinition mat)
        {
            return mat != null &&
                   (mat.DamageModifier != 0 || mat.ToHitModifier != 0 || mat.EquivalentTier != WeaponMaterialTypes.Iron);
        }

        /// <summary>
        /// Creates one item for every <see cref="Armor"/> template matching <paramref name="mat"/>'s
        /// target tags and appends them to <paramref name="merchantItems"/>.
        /// </summary>
        /// <param name="merchantItems">The target shelf collection.</param>
        /// <param name="itemHelper">Daggerfall Unity's <see cref="ItemHelper"/> enum provider.</param>
        /// <param name="gender">Player gender used to generate gender-specific armor templates.</param>
        /// <param name="race">Player race used to generate race-specific armor templates.</param>
        /// <param name="mat">The custom material definition applied to each armor piece.</param>
        /// <returns>The count of armor pieces added.</returns>
        public static int AddArmorSetForMaterial(
            ItemCollection merchantItems,
            ItemHelper itemHelper,
            Genders gender,
            Races race,
            CustomMaterialDefinition mat)
        {
            int added = 0;
            Array armorEnum = itemHelper.GetEnumArray(ItemGroups.Armor);
            for (int j = 0; j < armorEnum.Length; j++)
            {
                Armor armorType = (Armor)armorEnum.GetValue(j);
                int capTemplate = CustomMaterialCapLootSync.ResolveShopArmorTemplateIndex(armorType);
                DaggerfallUnityItem piece = capTemplate != (int)armorType
                    ? ItemBuilder.CreateItem(ItemGroups.Armor, capTemplate)
                    : ItemBuilder.CreateArmor(gender, race, armorType, ArmorMaterialTypes.Iron);
                if (piece == null)
                    continue;
                if (capTemplate != (int)armorType)
                    ItemBuilder.ApplyArmorSettings(piece, gender, race, ArmorMaterialTypes.Iron);
                if (!CustomMaterialLootHook.ItemMatchesTargetTags(piece, mat.TargetArmorTags))
                    continue;


                if (CustomMaterialItemApplier.ApplyDefinitionToItem(piece, mat))
                {
                    CustomMaterialLootHook.TryMarkProcessedUid(piece.UID);
                    merchantItems.AddItem(piece);
                    added++;
                }
            }

            added += AddRriItemsForMaterial(merchantItems, ItemGroups.Armor, gender, race, mat);
            return added;
        }

        /// <summary>
        /// Creates one item for every non-arrow <see cref="Weapons"/> template matching <paramref name="mat"/>'s
        /// target tags and appends them to <paramref name="merchantItems"/>.
        /// </summary>
        /// <param name="merchantItems">The target shelf collection.</param>
        /// <param name="itemHelper">Daggerfall Unity's <see cref="ItemHelper"/> enum provider.</param>
        /// <param name="mat">The custom material definition applied to each weapon.</param>
        /// <returns>The count of weapons added.</returns>
        public static int AddWeaponSetForMaterial(
            ItemCollection merchantItems,
            ItemHelper itemHelper,
            CustomMaterialDefinition mat)
        {
            int added = 0;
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

            added += AddRriItemsForMaterial(merchantItems, ItemGroups.Weapons, Genders.Male, Races.Breton, mat);
            return added;
        }

        /// <summary>
        /// Appends matching <c>RoleplayRealism-Items</c> (<c>513..526</c>) and <c>Roleplay and Realism
        /// Items Armor Adds</c> (<c>7580..7581</c>) templates to <paramref name="merchantItems"/> when those
        /// mods are active and <paramref name="mat"/>'s target/exclude tags permit them.
        /// </summary>
        private static int AddRriItemsForMaterial(
            ItemCollection merchantItems,
            ItemGroups targetGroup,
            Genders gender,
            Races race,
            CustomMaterialDefinition mat)
        {
            bool rriActive = CustomMaterialRriClassifier.IsRoleplayRealismItemsActive();
            bool rriAddonActive = CustomMaterialRriClassifier.IsRoleplayRealismItemsAddonActive();
            if (!rriActive && !rriAddonActive)
                return 0;

            int added = 0;
            List<string> targetTags = targetGroup == ItemGroups.Armor ? mat.TargetArmorTags : mat.TargetWeaponTags;
            foreach (var kvp in CustomMaterialRriClassifier.RriTemplateTable)
            {
                RriTemplateSpec spec = kvp.Value;
                if (spec == null || spec.ItemGroup != targetGroup)
                    continue;

                bool isAddon = spec.TemplateIndex == ModCompatKeys.RRI_TEMPLATE_COIF ||
                               spec.TemplateIndex == ModCompatKeys.RRI_TEMPLATE_MITTS;
                if (isAddon ? !rriAddonActive : !rriActive)
                    continue;

                DaggerfallUnityItem item = ItemBuilder.CreateItem(targetGroup, spec.TemplateIndex);
                if (item == null)
                    continue;

                if (targetGroup == ItemGroups.Armor)
                    CustomMaterialRriCompat.AlignArmorGenderRaceArchive(item, gender, race);

                if (!CustomMaterialLootHook.ItemMatchesTargetTags(item, targetTags))
                    continue;

                if (CustomMaterialItemApplier.ApplyDefinitionToItem(item, mat))
                {
                    CustomMaterialLootHook.TryMarkProcessedUid(item.UID);
                    merchantItems.AddItem(item);
                    added++;
                }
            }
            return added;
        }

        /// <summary>
        /// Splits targeted <c>openshop</c> arguments into category filter flags (<paramref name="wantArmor"/>,
        /// <paramref name="wantWeapons"/>) and the remaining material name/ID query string.
        /// </summary>
        /// <param name="args">Non-empty console arguments passed after <c>openshop</c>.</param>
        /// <param name="wantArmor">Set to <see langword="true"/> when armor items should be generated.</param>
        /// <param name="wantWeapons">Set to <see langword="true"/> when weapon items should be generated.</param>
        /// <returns>
        /// The trimmed material query string, or <see langword="null"/> if only a category keyword was supplied.
        /// </returns>
        private static string ParseTargetedQueryArgs(string[] args, out bool wantArmor, out bool wantWeapons)
        {
            wantArmor = false;
            wantWeapons = false;

            string first = args[0].Trim();
            if (string.Equals(first, ConsoleCommandNames.UCC_OPT_ARMOR, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(first, "armour", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(first, "armorer", StringComparison.OrdinalIgnoreCase))
            {
                wantArmor = true;
                return args.Length >= 2 ? string.Join(" ", args, 1, args.Length - 1).Trim() : null;
            }

            if (string.Equals(first, "weapon", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(first, ConsoleCommandNames.UCC_OPT_WEAPONS, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(first, "weaponsmith", StringComparison.OrdinalIgnoreCase))
            {
                wantWeapons = true;
                return args.Length >= 2 ? string.Join(" ", args, 1, args.Length - 1).Trim() : null;
            }

            // Shorthand: "openshop glass" -> include both armor and weapons for that material
            wantArmor = true;
            wantWeapons = true;
            return string.Join(" ", args).Trim();
        }

        /// <summary>
        /// Resolves a non-fallback <see cref="CustomMaterialDefinition"/> by exact material ID or
        /// case-insensitive <see cref="CustomMaterialDefinition.DisplayName"/>.
        /// </summary>
        /// <param name="query">The material ID or display name to search for.</param>
        /// <returns>
        /// The matching <see cref="CustomMaterialDefinition"/>, or <see langword="null"/> if not found.
        /// </returns>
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