using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Classifies custom weapons and armor registered by <c>RoleplayRealism-Items</c>
    /// (<c>TemplateIndex 513..526</c>) and <c>Roleplay and Realism Items Armor Adds</c>
    /// (<c>TemplateIndex 7580..7581</c>) using one single-source-of-truth lookup table.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +-------+-----------+------------+------------+----------------+------------------+--------+---------+--------------------------+------------------------------------+
    /// | ID    | Group     | EquipSlot  | ArmorTier  | CanonicalName  | TextureSource    | MatTex | Fur/Lth | ConsoleAliases           | ItemTagKeywords                    |
    /// +-------+-----------+------------+------------+----------------+------------------+--------+---------+--------------------------+------------------------------------+
    /// | 513   | Weapons   | RightHand  | None       | Archer's Axe   | CustomModArchive | Yes    | No      | archersaxe, archeraxe    | Axe, Archer's Axe                  |
    /// | 514   | Weapons   | RightHand  | None       | Light Flail    | CustomModArchive | Yes    | No      | lightflail               | Flail, Blunt, Light Flail          |
    /// | 515   | Armor     | ChestArmor | Mail       | Hauberk        | VanillaPaperdoll | No     | No      | hauberk, mailcuirass     | Mail, Chain, Hauberk               |
    /// | 516   | Armor     | LegsArmor  | Mail       | Chausses       | VanillaPaperdoll | No     | No      | chausses, mailgreaves    | Mail, Chain, Chausses              |
    /// | 517   | Armor     | LeftArm    | Mail       | Left Spaulder  | VanillaPaperdoll | No     | No      | leftspaulder, spaulder   | Mail, Chain, Left Spaulder, ...    |
    /// | 518   | Armor     | RightArm   | Mail       | Right Spaulder | VanillaPaperdoll | No     | No      | rightspaulder            | Mail, Chain, Right Spaulder, ...   |
    /// | 519   | Armor     | Feet       | Mail       | Sollerets      | VanillaPaperdoll | No     | No      | sollerets, mailboots     | Mail, Chain, Sollerets             |
    /// | 520   | Armor     | ChestArmor | Brigandine | Jerkin         | CustomModArchive | Yes    | Yes     | jerkin, brigandine       | Brigandine, Leather, Jerkin        |
    /// | 521   | Armor     | LegsArmor  | Brigandine | Cuisse         | CustomModArchive | Yes    | Yes     | cuisse, cuisses          | Brigandine, Leather, Cuisse        |
    /// | 522   | Armor     | Head       | Brigandine | Helmet         | CustomModArchive | Yes    | Yes     | brighelmet, rrihelmet    | Brigandine, Leather, Helmet        |
    /// | 523   | Armor     | Feet       | Brigandine | Boots          | CustomModArchive | Yes    | Yes     | brigboots, rriboots      | Brigandine, Leather, Boots         |
    /// | 524   | Armor     | Gloves     | Brigandine | Gloves         | CustomModArchive | Yes    | Yes     | briggloves, rrigloves    | Brigandine, Leather, Gloves        |
    /// | 525   | Armor     | LeftArm    | Brigandine | Left Vambrace  | CustomModArchive | Yes    | Yes     | leftvambrace, vambrace   | Brigandine, Leather, Left Vambrace |
    /// | 526   | Armor     | RightArm   | Brigandine | Right Vambrace | CustomModArchive | Yes    | Yes     | rightvambrace            | Brigandine, Leather, Right Vambrace|
    /// | 7580  | Armor     | Head       | Mail       | Coif           | CustomModArchive | Yes    | No      | coif, mailcoif, mailhelm | Mail, Chain, Coif, Helm            |
    /// | 7581  | Armor     | Gloves     | Mail       | Mitts          | CustomModArchive | Yes    | No      | mitts, mailgloves, ...   | Mail, Chain, Mitts, Gloves         |
    /// +-------+-----------+------------+------------+----------------+------------------+--------+---------+--------------------------+------------------------------------+
    /// </code>
    /// </remarks>
    /// <seealso cref="CustomMaterialRriArmorScaler"/>
    internal static class CustomMaterialRriClassifier
    {
        internal static readonly RriSubVariant[] ALL_RRI_SUB_VARIANTS =
            { RriSubVariant.Brigandine, RriSubVariant.Leather, RriSubVariant.Fur };

        private const string NAME_ARCHERS_AXE = "Archer's Axe";
        private const string NAME_LIGHT_FLAIL = "Light Flail";
        private const string NAME_HAUBERK = "Hauberk";
        private const string NAME_CHAUSSES = "Chausses";
        private const string NAME_LEFT_SPAULDER = "Left Spaulder";
        private const string NAME_RIGHT_SPAULDER = "Right Spaulder";
        private const string NAME_SOLLERETS = "Sollerets";
        private const string NAME_JERKIN = "Jerkin";
        private const string NAME_CUISSE = "Cuisse";
        private const string NAME_HELMET = "Helmet";
        private const string NAME_BOOTS = "Boots";
        private const string NAME_GLOVES = "Gloves";
        private const string NAME_LEFT_VAMBRACE = "Left Vambrace";
        private const string NAME_RIGHT_VAMBRACE = "Right Vambrace";
        private const string NAME_COIF = ModCompatKeys.RRI_NAME_COIF;
        private const string NAME_MITTS = ModCompatKeys.RRI_NAME_MITTS;

        private static readonly Dictionary<int, RriTemplateSpec> templateTable = new Dictionary<int, RriTemplateSpec>
        {
            // Custom Weapons (513..514)
            { ModCompatKeys.RRI_TEMPLATE_ARCHERS_AXE, RriTemplateSpec.CreateWeapon(ModCompatKeys.RRI_TEMPLATE_ARCHERS_AXE, DFCareer.Skills.Axe, NAME_ARCHERS_AXE, new[] { "archersaxe", "archeraxe" }, new[] { ModCompatKeys.RRI_TAG_AXE, NAME_ARCHERS_AXE }) },
            { ModCompatKeys.RRI_TEMPLATE_LIGHT_FLAIL, RriTemplateSpec.CreateWeapon(ModCompatKeys.RRI_TEMPLATE_LIGHT_FLAIL, DFCareer.Skills.BluntWeapon, NAME_LIGHT_FLAIL, new[] { "lightflail" }, new[] { CombatDomainKeys.WEAPON_FLAIL, CombatDomainKeys.WEAPON_BLUNT, NAME_LIGHT_FLAIL }) },

            // Medium / Mail Armors (515..519)
            { ModCompatKeys.RRI_TEMPLATE_HAUBERK, RriTemplateSpec.CreateVanillaPaperdollMailArmor(ModCompatKeys.RRI_TEMPLATE_HAUBERK, EquipSlots.ChestArmor, NAME_HAUBERK, new[] { "hauberk", "mailcuirass" }, new[] { CombatDomainKeys.ARMOR_VISUAL_MAIL, CombatDomainKeys.ARMOR_VISUAL_CHAIN, NAME_HAUBERK }) },
            { ModCompatKeys.RRI_TEMPLATE_CHAUSSES, RriTemplateSpec.CreateVanillaPaperdollMailArmor(ModCompatKeys.RRI_TEMPLATE_CHAUSSES, EquipSlots.LegsArmor, NAME_CHAUSSES, new[] { "chausses", "mailgreaves" }, new[] { CombatDomainKeys.ARMOR_VISUAL_MAIL, CombatDomainKeys.ARMOR_VISUAL_CHAIN, NAME_CHAUSSES }) },
            { ModCompatKeys.RRI_TEMPLATE_LEFT_SPAULDER, RriTemplateSpec.CreateVanillaPaperdollMailArmor(ModCompatKeys.RRI_TEMPLATE_LEFT_SPAULDER, EquipSlots.LeftArm, NAME_LEFT_SPAULDER, new[] { "leftspaulder", "spaulder" }, new[] { CombatDomainKeys.ARMOR_VISUAL_MAIL, CombatDomainKeys.ARMOR_VISUAL_CHAIN, NAME_LEFT_SPAULDER, ModCompatKeys.RRI_TAG_SPAULDER }) },
            { ModCompatKeys.RRI_TEMPLATE_RIGHT_SPAULDER, RriTemplateSpec.CreateVanillaPaperdollMailArmor(ModCompatKeys.RRI_TEMPLATE_RIGHT_SPAULDER, EquipSlots.RightArm, NAME_RIGHT_SPAULDER, new[] { "rightspaulder" }, new[] { CombatDomainKeys.ARMOR_VISUAL_MAIL, CombatDomainKeys.ARMOR_VISUAL_CHAIN, NAME_RIGHT_SPAULDER, ModCompatKeys.RRI_TAG_SPAULDER }) },
            { ModCompatKeys.RRI_TEMPLATE_SOLLERETS, RriTemplateSpec.CreateVanillaPaperdollMailArmor(ModCompatKeys.RRI_TEMPLATE_SOLLERETS, EquipSlots.Feet, NAME_SOLLERETS, new[] { "sollerets", "mailboots" }, new[] { CombatDomainKeys.ARMOR_VISUAL_MAIL, CombatDomainKeys.ARMOR_VISUAL_CHAIN, NAME_SOLLERETS }) },

            // Light / Brigandine Armors (520..526)
            { ModCompatKeys.RRI_TEMPLATE_JERKIN, RriTemplateSpec.CreateBrigandineArmor(ModCompatKeys.RRI_TEMPLATE_JERKIN, EquipSlots.ChestArmor, NAME_JERKIN, new[] { "jerkin", "brigandine" }, new[] { CombatDomainKeys.ARMOR_VISUAL_BRIGANDINE, CombatDomainKeys.ARMOR_VISUAL_LEATHER, NAME_JERKIN }, "torso") },
            { ModCompatKeys.RRI_TEMPLATE_CUISSE, RriTemplateSpec.CreateBrigandineArmor(ModCompatKeys.RRI_TEMPLATE_CUISSE, EquipSlots.LegsArmor, NAME_CUISSE, new[] { "cuisse", "cuisses" }, new[] { CombatDomainKeys.ARMOR_VISUAL_BRIGANDINE, CombatDomainKeys.ARMOR_VISUAL_LEATHER, NAME_CUISSE }, "legs") },
            { ModCompatKeys.RRI_TEMPLATE_HELMET, RriTemplateSpec.CreateBrigandineArmor(ModCompatKeys.RRI_TEMPLATE_HELMET, EquipSlots.Head, NAME_HELMET, new[] { "brighelmet", "rrihelmet" }, new[] { CombatDomainKeys.ARMOR_VISUAL_BRIGANDINE, CombatDomainKeys.ARMOR_VISUAL_LEATHER, NAME_HELMET }, "head", hasMaskTextures: true) },
            { ModCompatKeys.RRI_TEMPLATE_BOOTS, RriTemplateSpec.CreateBrigandineArmor(ModCompatKeys.RRI_TEMPLATE_BOOTS, EquipSlots.Feet, NAME_BOOTS, new[] { "brigboots", "rriboots" }, new[] { CombatDomainKeys.ARMOR_VISUAL_BRIGANDINE, CombatDomainKeys.ARMOR_VISUAL_LEATHER, NAME_BOOTS }, "feet") },
            { ModCompatKeys.RRI_TEMPLATE_GLOVES, RriTemplateSpec.CreateBrigandineArmor(ModCompatKeys.RRI_TEMPLATE_GLOVES, EquipSlots.Gloves, NAME_GLOVES, new[] { "briggloves", "rrigloves" }, new[] { CombatDomainKeys.ARMOR_VISUAL_BRIGANDINE, CombatDomainKeys.ARMOR_VISUAL_LEATHER, NAME_GLOVES }, "hands") },
            { ModCompatKeys.RRI_TEMPLATE_LEFT_VAMBRACE, RriTemplateSpec.CreateBrigandineArmor(ModCompatKeys.RRI_TEMPLATE_LEFT_VAMBRACE, EquipSlots.LeftArm, NAME_LEFT_VAMBRACE, new[] { "leftvambrace", "vambrace" }, new[] { CombatDomainKeys.ARMOR_VISUAL_BRIGANDINE, CombatDomainKeys.ARMOR_VISUAL_LEATHER, NAME_LEFT_VAMBRACE, ModCompatKeys.RRI_TAG_VAMBRACE }, "armLeft") },
            { ModCompatKeys.RRI_TEMPLATE_RIGHT_VAMBRACE, RriTemplateSpec.CreateBrigandineArmor(ModCompatKeys.RRI_TEMPLATE_RIGHT_VAMBRACE, EquipSlots.RightArm, NAME_RIGHT_VAMBRACE, new[] { "rightvambrace" }, new[] { CombatDomainKeys.ARMOR_VISUAL_BRIGANDINE, CombatDomainKeys.ARMOR_VISUAL_LEATHER, NAME_RIGHT_VAMBRACE, ModCompatKeys.RRI_TAG_VAMBRACE }, "armRight") },

            // Roleplay and Realism Items Armor Adds (7580..7581)
            { ModCompatKeys.RRI_TEMPLATE_COIF, RriTemplateSpec.CreateCustomArchiveMailArmor(ModCompatKeys.RRI_TEMPLATE_COIF, EquipSlots.Head, NAME_COIF, new[] { "coif", "mailcoif", "mailhelm" }, new[] { CombatDomainKeys.ARMOR_VISUAL_MAIL, CombatDomainKeys.ARMOR_VISUAL_CHAIN, NAME_COIF, ModCompatKeys.RRI_TAG_HELM }, hasMaskTextures: true) },
            { ModCompatKeys.RRI_TEMPLATE_MITTS, RriTemplateSpec.CreateCustomArchiveMailArmor(ModCompatKeys.RRI_TEMPLATE_MITTS, EquipSlots.Gloves, NAME_MITTS, new[] { "mitts", "mailgloves", "mailgauntlets" }, new[] { CombatDomainKeys.ARMOR_VISUAL_MAIL, CombatDomainKeys.ARMOR_VISUAL_CHAIN, NAME_MITTS, ModCompatKeys.RRI_TAG_GLOVES }) }
        };


        /// <summary>Gets the read-only lookup table mapping R&amp;R-Items template indices (<c>513..526</c>) to their specifications.</summary>
        public static IReadOnlyDictionary<int, RriTemplateSpec> RriTemplateTable => templateTable;

        /// <summary>
        /// Attempts to resolve <paramref name="item"/> against <see cref="RriTemplateTable"/> when
        /// <c>RoleplayRealism-Items</c> is active or <paramref name="item"/> belongs to the <c>RoleplayRealism</c> namespace.
        /// </summary>
        public static bool TryGetRriTemplate(DaggerfallUnityItem item, out RriTemplateSpec spec)
        {
            spec = null;
            if (item == null)
                return false;

            if (!templateTable.TryGetValue(item.TemplateIndex, out RriTemplateSpec candidate))
                return false;

            if (candidate.ItemGroup != item.ItemGroup)
                return false;

            bool isAddonTemplate = item.TemplateIndex == ModCompatKeys.RRI_TEMPLATE_COIF ||
                                   item.TemplateIndex == ModCompatKeys.RRI_TEMPLATE_MITTS;
            if (isAddonTemplate)
            {
                if (!IsRoleplayRealismItemsAddonItem(item))
                    return false;
            }
            else if (!IsRoleplayRealismItemsItem(item))
            {
                return false;
            }

            spec = candidate;
            return true;
        }

        /// <summary>
        /// Returns <see langword="true"/> when the <c>RoleplayRealism-Items</c> mod is enabled in <see cref="ModManager"/>.
        /// </summary>
        public static bool IsRoleplayRealismItemsActive()
        {
            return ModCompatHelper.FindEnabledMod(ModCompatKeys.GUID_ROLEPLAY_REALISM_ITEMS, ModCompatKeys.MOD_ROLEPLAY_REALISM_ITEMS) != null;
        }

        /// <summary>
        /// Returns <see langword="true"/> when the <c>Roleplay and Realism Items Armor Adds</c> addon mod is enabled in <see cref="ModManager"/>.
        /// </summary>
        public static bool IsRoleplayRealismItemsAddonActive()
        {
            return ModCompatHelper.FindEnabledMod(ModCompatKeys.GUID_ROLEPLAY_REALISM_ITEMS_ADDON, ModCompatKeys.MOD_ROLEPLAY_REALISM_ITEMS_ADDON) != null;
        }

        /// <summary>
        /// Returns <see langword="true"/> when <paramref name="item"/> originates from <c>RoleplayRealism</c>
        /// or when the <c>RoleplayRealism-Items</c> mod is active.
        /// </summary>
        public static bool IsRoleplayRealismItemsItem(DaggerfallUnityItem item)
        {
            if (item == null)
                return false;

            if (string.Equals(item.GetType().Namespace, ModCompatKeys.RRI_NAMESPACE, StringComparison.Ordinal))
                return true;

            return IsRoleplayRealismItemsActive();
        }

        /// <summary>
        /// Returns <see langword="true"/> when <paramref name="item"/> originates from <c>RRIArmorAddMod</c>
        /// or when the <c>Roleplay and Realism Items Armor Adds</c> addon mod is active.
        /// </summary>
        public static bool IsRoleplayRealismItemsAddonItem(DaggerfallUnityItem item)
        {
            if (item == null)
                return false;

            if (string.Equals(item.GetType().Namespace, ModCompatKeys.RRI_ADDON_NAMESPACE, StringComparison.Ordinal))
                return true;

            return IsRoleplayRealismItemsAddonActive();
        }

        /// <summary>
        /// Resolves the target <see cref="RriSubVariant"/> (<c>Fur</c>, <c>Brigandine</c>, or <c>Leather</c>)
        /// for a <c>520..526</c> template via <see cref="CustomMaterialRriSubVariantResolver"/>.
        /// </summary>
        /// <param name="spec">Resolved R&amp;R-Items template specification.</param>
        /// <param name="def">Custom material definition being applied.</param>
        /// <returns>Resolved <see cref="RriSubVariant"/>, or <see cref="RriSubVariant.Default"/> when unsupported.</returns>
        public static RriSubVariant ResolveRriSubVariant(RriTemplateSpec spec, CustomMaterialDefinition def)
        {
            return CustomMaterialRriSubVariantResolver.ResolveSubVariant(spec, def);
        }
    }
}
