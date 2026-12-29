using System;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Armor weight/protection tier for custom armor templates registered by <c>RoleplayRealism-Items</c>.
    /// </summary>
    internal enum RriArmorTier
    {
        None = 0,
        Mail = 1,
        Brigandine = 2
    }

    /// <summary>
    /// Texture archive source used by a <c>RoleplayRealism-Items</c> template when rendering inventory sprites.
    /// </summary>
    internal enum RriTextureSource
    {
        VanillaPaperdoll = 0,
        CustomModArchive = 1
    }

    /// <summary>
    /// Visual sub-variant family for <c>RoleplayRealism-Items</c> armor templates (<c>520..526</c>).
    /// </summary>
    internal enum RriSubVariant
    {
        Default = 0,
        Fur = 1,
        Brigandine = 2,
        Leather = 3
    }

    /// <summary>
    /// Immutable single-source-of-truth descriptor for a custom weapon or armor template added by
    /// <c>RoleplayRealism-Items</c> (<c>TemplateIndex 513..526</c>) and <c>Roleplay and Realism Items Armor Adds</c>
    /// (<c>TemplateIndex 7580..7581</c>).
    /// </summary>
    /// <seealso cref="CustomMaterialRriClassifier"/>
    /// <seealso cref="CustomMaterialRriSubVariantResolver"/>
    internal sealed class RriTemplateSpec
    {
        public int TemplateIndex { get; private set; }
        public ItemGroups ItemGroup { get; private set; }
        public EquipSlots EquipSlot { get; private set; }
        public DFCareer.Skills WeaponSkill { get; private set; }
        public RriArmorTier ArmorTier { get; private set; }
        public string CanonicalName { get; private set; }
        public string[] ConsoleAliases { get; private set; }
        public string[] ItemTagKeywords { get; private set; }
        public RriTextureSource TextureSource { get; private set; }
        public string TextureSubfolder { get; private set; }
        public bool HasMaterialVariantTextures { get; private set; }
        public bool SupportsFurAndLeatherVariants { get; private set; }
        public bool HasMaskTextures { get; private set; }

        private RriTemplateSpec() { }

        /// <summary>
        /// Creates a specification descriptor for an R&amp;R-Items weapon template (<c>513..514</c>).
        /// </summary>
        /// <param name="templateIndex">DFU item template index.</param>
        /// <param name="weaponSkill">Governing weapon skill for the custom weapon.</param>
        /// <param name="canonicalName">Canonical display name used when stripping material prefixes.</param>
        /// <param name="consoleAliases">Console spawn aliases accepted by <c>csf_mat_item</c>.</param>
        /// <param name="itemTagKeywords">Tag keywords matched against <c>TargetWeaponTags</c>.</param>
        /// <returns>Configured <see cref="RriTemplateSpec"/> instance.</returns>
        public static RriTemplateSpec CreateWeapon(
            int templateIndex,
            DFCareer.Skills weaponSkill,
            string canonicalName,
            string[] consoleAliases,
            string[] itemTagKeywords)
        {
            return new RriTemplateSpec
            {
                TemplateIndex = templateIndex,
                ItemGroup = ItemGroups.Weapons,
                EquipSlot = EquipSlots.RightHand,
                WeaponSkill = weaponSkill,
                ArmorTier = RriArmorTier.None,
                CanonicalName = canonicalName,
                ConsoleAliases = consoleAliases ?? Array.Empty<string>(),
                ItemTagKeywords = itemTagKeywords ?? Array.Empty<string>(),
                TextureSource = RriTextureSource.CustomModArchive,
                TextureSubfolder = ModCompatKeys.RRI_TEX_FOLDER_WEAPONS,
                HasMaterialVariantTextures = true
            };
        }

        /// <summary>
        /// Creates a specification descriptor for an R&amp;R-Items Mail armor template (<c>515..519</c>)
        /// rendered through vanilla DFU paperdoll archives.
        /// </summary>
        /// <param name="templateIndex">DFU item template index.</param>
        /// <param name="equipSlot">Target equipment slot.</param>
        /// <param name="canonicalName">Canonical display name.</param>
        /// <param name="consoleAliases">Console spawn aliases.</param>
        /// <param name="itemTagKeywords">Tag keywords matched against <c>TargetArmorTags</c>.</param>
        /// <returns>Configured <see cref="RriTemplateSpec"/> instance.</returns>
        public static RriTemplateSpec CreateVanillaPaperdollMailArmor(
            int templateIndex,
            EquipSlots equipSlot,
            string canonicalName,
            string[] consoleAliases,
            string[] itemTagKeywords)
        {
            return new RriTemplateSpec
            {
                TemplateIndex = templateIndex,
                ItemGroup = ItemGroups.Armor,
                EquipSlot = equipSlot,
                WeaponSkill = DFCareer.Skills.None,
                ArmorTier = RriArmorTier.Mail,
                CanonicalName = canonicalName,
                ConsoleAliases = consoleAliases ?? Array.Empty<string>(),
                ItemTagKeywords = itemTagKeywords ?? Array.Empty<string>(),
                TextureSource = RriTextureSource.VanillaPaperdoll,
                HasMaterialVariantTextures = false,
                HasMaskTextures = false
            };
        }

        /// <summary>
        /// Creates a specification descriptor for an R&amp;R-Items Armor Adds Mail template (<c>7580..7581</c>)
        /// rendered from custom mod texture archives.
        /// </summary>
        /// <param name="templateIndex">DFU item template index.</param>
        /// <param name="equipSlot">Target equipment slot.</param>
        /// <param name="canonicalName">Canonical display name.</param>
        /// <param name="consoleAliases">Console spawn aliases.</param>
        /// <param name="itemTagKeywords">Tag keywords matched against <c>TargetArmorTags</c>.</param>
        /// <param name="hasMaskTextures">Whether the template uses paperdoll cutout mask textures.</param>
        /// <returns>Configured <see cref="RriTemplateSpec"/> instance.</returns>
        public static RriTemplateSpec CreateCustomArchiveMailArmor(
            int templateIndex,
            EquipSlots equipSlot,
            string canonicalName,
            string[] consoleAliases,
            string[] itemTagKeywords,
            bool hasMaskTextures = false)
        {
            return new RriTemplateSpec
            {
                TemplateIndex = templateIndex,
                ItemGroup = ItemGroups.Armor,
                EquipSlot = equipSlot,
                WeaponSkill = DFCareer.Skills.None,
                ArmorTier = RriArmorTier.Mail,
                CanonicalName = canonicalName,
                ConsoleAliases = consoleAliases ?? Array.Empty<string>(),
                ItemTagKeywords = itemTagKeywords ?? Array.Empty<string>(),
                TextureSource = RriTextureSource.CustomModArchive,
                HasMaterialVariantTextures = true,
                HasMaskTextures = hasMaskTextures
            };
        }

        /// <summary>
        /// Creates a specification descriptor for an R&amp;R-Items Brigandine/Leather/Fur armor template (<c>520..526</c>).
        /// </summary>
        /// <param name="templateIndex">DFU item template index.</param>
        /// <param name="equipSlot">Target equipment slot.</param>
        /// <param name="canonicalName">Canonical display name.</param>
        /// <param name="consoleAliases">Console spawn aliases.</param>
        /// <param name="itemTagKeywords">Tag keywords matched against <c>TargetArmorTags</c>.</param>
        /// <param name="textureSubfolder">Subfolder under <c>Textures/ArmorLeather/</c>.</param>
        /// <param name="hasMaskTextures">Whether the template uses paperdoll cutout mask textures.</param>
        /// <returns>Configured <see cref="RriTemplateSpec"/> instance.</returns>
        public static RriTemplateSpec CreateBrigandineArmor(
            int templateIndex,
            EquipSlots equipSlot,
            string canonicalName,
            string[] consoleAliases,
            string[] itemTagKeywords,
            string textureSubfolder,
            bool hasMaskTextures = false)
        {
            return new RriTemplateSpec
            {
                TemplateIndex = templateIndex,
                ItemGroup = ItemGroups.Armor,
                EquipSlot = equipSlot,
                WeaponSkill = DFCareer.Skills.None,
                ArmorTier = RriArmorTier.Brigandine,
                CanonicalName = canonicalName,
                ConsoleAliases = consoleAliases ?? Array.Empty<string>(),
                ItemTagKeywords = itemTagKeywords ?? Array.Empty<string>(),
                TextureSource = RriTextureSource.CustomModArchive,
                TextureSubfolder = ModCompatKeys.RRI_TEX_FOLDER_ARMOR_PREFIX + textureSubfolder,
                HasMaterialVariantTextures = true,
                SupportsFurAndLeatherVariants = true,
                HasMaskTextures = hasMaskTextures
            };
        }
    }
}

