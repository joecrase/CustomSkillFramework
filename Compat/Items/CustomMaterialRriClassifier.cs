using System;
using System.Collections.Generic;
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
    /// <c>RoleplayRealism-Items</c> (<c>TemplateIndex 513..526</c>).
    /// </summary>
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

        /// <summary>Creates a specification descriptor for an R&amp;R-Items weapon template (<c>513..514</c>).</summary>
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
        /// Creates a specification descriptor for an R&amp;R-Items Mail armor template (<c>515..519</c>,
        /// plus <c>7580..7581</c> from <c>Roleplay and Realism Items Armor Adds</c>).
        /// </summary>
        public static RriTemplateSpec CreateMailArmor(
            int templateIndex,
            EquipSlots equipSlot,
            string canonicalName,
            string[] consoleAliases,
            string[] itemTagKeywords,
            RriTextureSource textureSource = RriTextureSource.VanillaPaperdoll,
            bool hasMaterialVariantTextures = false,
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
                TextureSource = textureSource,
                HasMaterialVariantTextures = hasMaterialVariantTextures,
                HasMaskTextures = hasMaskTextures
            };
        }

        /// <summary>Creates a specification descriptor for an R&amp;R-Items Brigandine/Leather/Fur armor template (<c>520..526</c>).</summary>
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
            { 513, RriTemplateSpec.CreateWeapon(513, DFCareer.Skills.Axe, NAME_ARCHERS_AXE, new[] { "archersaxe", "archeraxe" }, new[] { ModCompatKeys.RRI_TAG_AXE, NAME_ARCHERS_AXE }) },
            { 514, RriTemplateSpec.CreateWeapon(514, DFCareer.Skills.BluntWeapon, NAME_LIGHT_FLAIL, new[] { "lightflail" }, new[] { CombatDomainKeys.WEAPON_FLAIL, CombatDomainKeys.WEAPON_BLUNT, NAME_LIGHT_FLAIL }) },

            // Medium / Mail Armors (515..519)
            { 515, RriTemplateSpec.CreateMailArmor(515, EquipSlots.ChestArmor, NAME_HAUBERK, new[] { "hauberk", "mailcuirass" }, new[] { CombatDomainKeys.ARMOR_VISUAL_MAIL, CombatDomainKeys.ARMOR_VISUAL_CHAIN, NAME_HAUBERK }) },
            { 516, RriTemplateSpec.CreateMailArmor(516, EquipSlots.LegsArmor, NAME_CHAUSSES, new[] { "chausses", "mailgreaves" }, new[] { CombatDomainKeys.ARMOR_VISUAL_MAIL, CombatDomainKeys.ARMOR_VISUAL_CHAIN, NAME_CHAUSSES }) },
            { 517, RriTemplateSpec.CreateMailArmor(517, EquipSlots.LeftArm, NAME_LEFT_SPAULDER, new[] { "leftspaulder", "spaulder" }, new[] { CombatDomainKeys.ARMOR_VISUAL_MAIL, CombatDomainKeys.ARMOR_VISUAL_CHAIN, NAME_LEFT_SPAULDER, ModCompatKeys.RRI_TAG_SPAULDER }) },
            { 518, RriTemplateSpec.CreateMailArmor(518, EquipSlots.RightArm, NAME_RIGHT_SPAULDER, new[] { "rightspaulder" }, new[] { CombatDomainKeys.ARMOR_VISUAL_MAIL, CombatDomainKeys.ARMOR_VISUAL_CHAIN, NAME_RIGHT_SPAULDER, ModCompatKeys.RRI_TAG_SPAULDER }) },
            { 519, RriTemplateSpec.CreateMailArmor(519, EquipSlots.Feet, NAME_SOLLERETS, new[] { "sollerets", "mailboots" }, new[] { CombatDomainKeys.ARMOR_VISUAL_MAIL, CombatDomainKeys.ARMOR_VISUAL_CHAIN, NAME_SOLLERETS }) },

            // Light / Brigandine Armors (520..526)
            { 520, RriTemplateSpec.CreateBrigandineArmor(520, EquipSlots.ChestArmor, NAME_JERKIN, new[] { "jerkin", "brigandine" }, new[] { CombatDomainKeys.ARMOR_VISUAL_BRIGANDINE, CombatDomainKeys.ARMOR_VISUAL_LEATHER, NAME_JERKIN }, "torso") },
            { 521, RriTemplateSpec.CreateBrigandineArmor(521, EquipSlots.LegsArmor, NAME_CUISSE, new[] { "cuisse", "cuisses" }, new[] { CombatDomainKeys.ARMOR_VISUAL_BRIGANDINE, CombatDomainKeys.ARMOR_VISUAL_LEATHER, NAME_CUISSE }, "legs") },
            { 522, RriTemplateSpec.CreateBrigandineArmor(522, EquipSlots.Head, NAME_HELMET, new[] { "brighelmet", "rrihelmet" }, new[] { CombatDomainKeys.ARMOR_VISUAL_BRIGANDINE, CombatDomainKeys.ARMOR_VISUAL_LEATHER, NAME_HELMET }, "head", hasMaskTextures: true) },
            { 523, RriTemplateSpec.CreateBrigandineArmor(523, EquipSlots.Feet, NAME_BOOTS, new[] { "brigboots", "rriboots" }, new[] { CombatDomainKeys.ARMOR_VISUAL_BRIGANDINE, CombatDomainKeys.ARMOR_VISUAL_LEATHER, NAME_BOOTS }, "feet") },
            { 524, RriTemplateSpec.CreateBrigandineArmor(524, EquipSlots.Gloves, NAME_GLOVES, new[] { "briggloves", "rrigloves" }, new[] { CombatDomainKeys.ARMOR_VISUAL_BRIGANDINE, CombatDomainKeys.ARMOR_VISUAL_LEATHER, NAME_GLOVES }, "hands") },
            { 525, RriTemplateSpec.CreateBrigandineArmor(525, EquipSlots.LeftArm, NAME_LEFT_VAMBRACE, new[] { "leftvambrace", "vambrace" }, new[] { CombatDomainKeys.ARMOR_VISUAL_BRIGANDINE, CombatDomainKeys.ARMOR_VISUAL_LEATHER, NAME_LEFT_VAMBRACE, ModCompatKeys.RRI_TAG_VAMBRACE }, "armLeft") },
            { 526, RriTemplateSpec.CreateBrigandineArmor(526, EquipSlots.RightArm, NAME_RIGHT_VAMBRACE, new[] { "rightvambrace" }, new[] { CombatDomainKeys.ARMOR_VISUAL_BRIGANDINE, CombatDomainKeys.ARMOR_VISUAL_LEATHER, NAME_RIGHT_VAMBRACE, ModCompatKeys.RRI_TAG_VAMBRACE }, "armRight") },

            // Roleplay and Realism Items Armor Adds (7580..7581)
            { ModCompatKeys.RRI_TEMPLATE_COIF, RriTemplateSpec.CreateMailArmor(ModCompatKeys.RRI_TEMPLATE_COIF, EquipSlots.Head, NAME_COIF, new[] { "coif", "mailcoif", "mailhelm" }, new[] { CombatDomainKeys.ARMOR_VISUAL_MAIL, CombatDomainKeys.ARMOR_VISUAL_CHAIN, NAME_COIF, ModCompatKeys.RRI_TAG_HELM }, RriTextureSource.CustomModArchive, hasMaterialVariantTextures: true, hasMaskTextures: true) },
            { ModCompatKeys.RRI_TEMPLATE_MITTS, RriTemplateSpec.CreateMailArmor(ModCompatKeys.RRI_TEMPLATE_MITTS, EquipSlots.Gloves, NAME_MITTS, new[] { "mitts", "mailgloves", "mailgauntlets" }, new[] { CombatDomainKeys.ARMOR_VISUAL_MAIL, CombatDomainKeys.ARMOR_VISUAL_CHAIN, NAME_MITTS, ModCompatKeys.RRI_TAG_GLOVES }, RriTextureSource.CustomModArchive, hasMaterialVariantTextures: true) }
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
        /// for a <c>520..526</c> template from <see cref="CustomMaterialDefinition.VisualArmorTypes"/>
        /// (honoring <c>:Vanilla</c> / <c>:RRI</c> / inline qualifiers), falling back to valid <c>0..2</c>
        /// indices in <see cref="CustomMaterialDefinition.ArmorVariants"/> or <see cref="CustomMaterialDefinition.ArmorVariant"/>.
        /// </summary>
        public static RriSubVariant ResolveRriSubVariant(RriTemplateSpec spec, CustomMaterialDefinition def)
        {
            if (spec == null || def == null || !spec.SupportsFurAndLeatherVariants)
                return RriSubVariant.Default;

            // Tier 1: Semantic VisualArmorTypes tokens (e.g., "Fur", "Leather", "Leather:RRI", skipping ":Vanilla").
            if (TryResolveSubVariantFromVisualTypes(def.VisualArmorTypes, out RriSubVariant visualSubVariant))
                return visualSubVariant;

            // Tier 2: Top-level ArmorVariants / ArmorVariant fallback (0 = Fur, 1 = Brigandine, 2 = Leather).
            if (TryResolveSubVariantFromExplicitIndices(def, out RriSubVariant explicitSubVariant))
                return explicitSubVariant;

            return RriSubVariant.Brigandine;
        }

        private static bool TryResolveSubVariantFromVisualTypes(List<string> visualArmorTypes, out RriSubVariant resolved)
        {
            resolved = RriSubVariant.Brigandine;
            List<VisualArmorSpec> specs = VisualArmorTokenParser.ParseAll(visualArmorTypes);
            if (specs.Count == 0)
                return false;

            var rriCandidates = new List<RriSubVariant>(specs.Count);
            for (int i = 0; i < specs.Count; i++)
            {
                VisualArmorSpec entry = specs[i];
                if (entry.Scope == VisualArmorScope.VanillaOnly)
                    continue;

                if (TryMapFamilyTokenToSubVariant(entry.FamilyToken, out RriSubVariant mapped) &&
                    !rriCandidates.Contains(mapped))
                {
                    rriCandidates.Add(mapped);
                }
            }

            if (rriCandidates.Count == 0)
                return false;

            resolved = rriCandidates.Count == 1
                ? rriCandidates[0]
                : rriCandidates[UnityEngine.Random.Range(0, rriCandidates.Count)];
            return true;
        }

        private static bool TryMapFamilyTokenToSubVariant(string familyToken, out RriSubVariant subVariant)
        {
            subVariant = RriSubVariant.Brigandine;
            switch (familyToken)
            {
                case "fur":
                case "hide":
                    subVariant = RriSubVariant.Fur;
                    return true;

                case "leather":
                    subVariant = RriSubVariant.Leather;
                    return true;

                case "brigandine":
                    subVariant = RriSubVariant.Brigandine;
                    return true;

                default:
                    return false;
            }
        }

        private static bool TryResolveSubVariantFromExplicitIndices(CustomMaterialDefinition def, out RriSubVariant resolved)
        {
            resolved = RriSubVariant.Brigandine;
            if (def.ArmorVariants != null && def.ArmorVariants.Count > 0)
            {
                var validRri = new List<RriSubVariant>(def.ArmorVariants.Count);
                for (int i = 0; i < def.ArmorVariants.Count; i++)
                {
                    if (TryMapIndexToSubVariant(def.ArmorVariants[i], out RriSubVariant mapped) && !validRri.Contains(mapped))
                        validRri.Add(mapped);
                }

                if (validRri.Count > 0)
                {
                    resolved = validRri.Count == 1
                        ? validRri[0]
                        : validRri[UnityEngine.Random.Range(0, validRri.Count)];
                    return true;
                }
            }

            if (def.ArmorVariant >= 0 && TryMapIndexToSubVariant(def.ArmorVariant, out resolved))
                return true;

            return false;
        }

        private static bool TryMapIndexToSubVariant(int index, out RriSubVariant subVariant)
        {
            subVariant = RriSubVariant.Brigandine;
            switch (index)
            {
                case 0:
                    subVariant = RriSubVariant.Fur;
                    return true;
                case 1:
                    subVariant = RriSubVariant.Brigandine;
                    return true;
                case 2:
                    subVariant = RriSubVariant.Leather;
                    return true;
                default:
                    return false;
            }
        }

    }
}
