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
        public int TemplateIndex { get; }
        public ItemGroups ItemGroup { get; }
        public EquipSlots EquipSlot { get; }
        public DFCareer.Skills WeaponSkill { get; }
        public RriArmorTier ArmorTier { get; }
        public string CanonicalName { get; }
        public string[] ConsoleAliases { get; }
        public string[] ItemTagKeywords { get; }
        public RriTextureSource TextureSource { get; }
        public string TextureSubfolder { get; }
        public bool HasMaterialVariantTextures { get; }
        public bool SupportsFurAndLeatherVariants { get; }
        public bool HasMaskTextures { get; }

        public RriTemplateSpec(
            int templateIndex,
            ItemGroups itemGroup,
            EquipSlots equipSlot,
            DFCareer.Skills weaponSkill,
            RriArmorTier armorTier,
            string canonicalName,
            string[] consoleAliases,
            string[] itemTagKeywords,
            RriTextureSource textureSource,
            string textureSubfolder,
            bool hasMaterialVariantTextures,
            bool supportsFurAndLeatherVariants,
            bool hasMaskTextures)
        {
            TemplateIndex = templateIndex;
            ItemGroup = itemGroup;
            EquipSlot = equipSlot;
            WeaponSkill = weaponSkill;
            ArmorTier = armorTier;
            CanonicalName = canonicalName;
            ConsoleAliases = consoleAliases ?? Array.Empty<string>();
            ItemTagKeywords = itemTagKeywords ?? Array.Empty<string>();
            TextureSource = textureSource;
            TextureSubfolder = textureSubfolder;
            HasMaterialVariantTextures = hasMaterialVariantTextures;
            SupportsFurAndLeatherVariants = supportsFurAndLeatherVariants;
            HasMaskTextures = hasMaskTextures;
        }
    }
    /// <summary>
    /// Classifies custom weapons and armor registered by <c>RoleplayRealism-Items</c>
    /// (<c>TemplateIndex 513..526</c>) using one single-source-of-truth lookup table.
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
    /// +-------+-----------+------------+------------+----------------+------------------+--------+---------+--------------------------+------------------------------------+
    /// </code>
    /// </remarks>
    /// <seealso cref="CustomMaterialRriArmorScaler"/>
    internal static class CustomMaterialRriClassifier
    {
        private static readonly Dictionary<int, RriTemplateSpec> templateTable = new Dictionary<int, RriTemplateSpec>
        {
            // Custom Weapons (513..514)
            { 513, new RriTemplateSpec(513, ItemGroups.Weapons, EquipSlots.RightHand, DFCareer.Skills.Axe, RriArmorTier.None, "Archer's Axe", new[] { "archersaxe", "archeraxe" }, new[] { "Axe", "Archer's Axe" }, RriTextureSource.CustomModArchive, "Textures", true, false, false) },
            { 514, new RriTemplateSpec(514, ItemGroups.Weapons, EquipSlots.RightHand, DFCareer.Skills.BluntWeapon, RriArmorTier.None, "Light Flail", new[] { "lightflail" }, new[] { CombatDomainKeys.WEAPON_FLAIL, CombatDomainKeys.WEAPON_BLUNT, "Light Flail" }, RriTextureSource.CustomModArchive, "Textures", true, false, false) },

            // Medium / Mail Armors (515..519)
            { 515, new RriTemplateSpec(515, ItemGroups.Armor, EquipSlots.ChestArmor, DFCareer.Skills.None, RriArmorTier.Mail, "Hauberk", new[] { "hauberk", "mailcuirass" }, new[] { "Mail", CombatDomainKeys.ARMOR_VISUAL_CHAIN, "Hauberk" }, RriTextureSource.VanillaPaperdoll, null, false, false, false) },
            { 516, new RriTemplateSpec(516, ItemGroups.Armor, EquipSlots.LegsArmor, DFCareer.Skills.None, RriArmorTier.Mail, "Chausses", new[] { "chausses", "mailgreaves" }, new[] { "Mail", CombatDomainKeys.ARMOR_VISUAL_CHAIN, "Chausses" }, RriTextureSource.VanillaPaperdoll, null, false, false, false) },
            { 517, new RriTemplateSpec(517, ItemGroups.Armor, EquipSlots.LeftArm, DFCareer.Skills.None, RriArmorTier.Mail, "Left Spaulder", new[] { "leftspaulder", "spaulder" }, new[] { "Mail", CombatDomainKeys.ARMOR_VISUAL_CHAIN, "Left Spaulder", "Spaulder" }, RriTextureSource.VanillaPaperdoll, null, false, false, false) },
            { 518, new RriTemplateSpec(518, ItemGroups.Armor, EquipSlots.RightArm, DFCareer.Skills.None, RriArmorTier.Mail, "Right Spaulder", new[] { "rightspaulder" }, new[] { "Mail", CombatDomainKeys.ARMOR_VISUAL_CHAIN, "Right Spaulder", "Spaulder" }, RriTextureSource.VanillaPaperdoll, null, false, false, false) },
            { 519, new RriTemplateSpec(519, ItemGroups.Armor, EquipSlots.Feet, DFCareer.Skills.None, RriArmorTier.Mail, "Sollerets", new[] { "sollerets", "mailboots" }, new[] { "Mail", CombatDomainKeys.ARMOR_VISUAL_CHAIN, "Sollerets" }, RriTextureSource.VanillaPaperdoll, null, false, false, false) },

            // Light / Brigandine Armors (520..526)
            { 520, new RriTemplateSpec(520, ItemGroups.Armor, EquipSlots.ChestArmor, DFCareer.Skills.None, RriArmorTier.Brigandine, "Jerkin", new[] { "jerkin", "brigandine" }, new[] { "Brigandine", CombatDomainKeys.ARMOR_VISUAL_LEATHER, "Jerkin" }, RriTextureSource.CustomModArchive, "Textures/ArmorLeather/torso", true, true, false) },
            { 521, new RriTemplateSpec(521, ItemGroups.Armor, EquipSlots.LegsArmor, DFCareer.Skills.None, RriArmorTier.Brigandine, "Cuisse", new[] { "cuisse", "cuisses" }, new[] { "Brigandine", CombatDomainKeys.ARMOR_VISUAL_LEATHER, "Cuisse" }, RriTextureSource.CustomModArchive, "Textures/ArmorLeather/legs", true, true, false) },
            { 522, new RriTemplateSpec(522, ItemGroups.Armor, EquipSlots.Head, DFCareer.Skills.None, RriArmorTier.Brigandine, "Helmet", new[] { "brighelmet", "rrihelmet" }, new[] { "Brigandine", CombatDomainKeys.ARMOR_VISUAL_LEATHER, "Helmet" }, RriTextureSource.CustomModArchive, "Textures/ArmorLeather/head", true, true, true) },
            { 523, new RriTemplateSpec(523, ItemGroups.Armor, EquipSlots.Feet, DFCareer.Skills.None, RriArmorTier.Brigandine, "Boots", new[] { "brigboots", "rriboots" }, new[] { "Brigandine", CombatDomainKeys.ARMOR_VISUAL_LEATHER, "Boots" }, RriTextureSource.CustomModArchive, "Textures/ArmorLeather/feet", true, true, false) },
            { 524, new RriTemplateSpec(524, ItemGroups.Armor, EquipSlots.Gloves, DFCareer.Skills.None, RriArmorTier.Brigandine, "Gloves", new[] { "briggloves", "rrigloves" }, new[] { "Brigandine", CombatDomainKeys.ARMOR_VISUAL_LEATHER, "Gloves" }, RriTextureSource.CustomModArchive, "Textures/ArmorLeather/hands", true, true, false) },
            { 525, new RriTemplateSpec(525, ItemGroups.Armor, EquipSlots.LeftArm, DFCareer.Skills.None, RriArmorTier.Brigandine, "Left Vambrace", new[] { "leftvambrace", "vambrace" }, new[] { "Brigandine", CombatDomainKeys.ARMOR_VISUAL_LEATHER, "Left Vambrace", "Vambrace" }, RriTextureSource.CustomModArchive, "Textures/ArmorLeather/armLeft", true, true, false) },
            { 526, new RriTemplateSpec(526, ItemGroups.Armor, EquipSlots.RightArm, DFCareer.Skills.None, RriArmorTier.Brigandine, "Right Vambrace", new[] { "rightvambrace" }, new[] { "Brigandine", CombatDomainKeys.ARMOR_VISUAL_LEATHER, "Right Vambrace", "Vambrace" }, RriTextureSource.CustomModArchive, "Textures/ArmorLeather/armRight", true, true, false) }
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
            if (item == null || !IsRoleplayRealismItemsItem(item))
                return false;

            if (!templateTable.TryGetValue(item.TemplateIndex, out RriTemplateSpec candidate))
                return false;

            if (candidate.ItemGroup != item.ItemGroup)
                return false;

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
