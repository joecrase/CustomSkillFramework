using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Single-entry-point facade isolating <c>RoleplayRealism-Items</c> (<c>Templates 513..526</c>)
    /// compatibility checks, raw <see cref="DaggerfallUnityItem.nativeMaterialValue"/> resolution,
    /// proportional armor scaling, and R&amp;R visual/archive synchronization from core CSF systems.
    /// </summary>
    /// <seealso cref="CustomMaterialRriClassifier"/>
    /// <seealso cref="CustomMaterialRriArmorScaler"/>
    /// <seealso cref="CustomMaterialRriVisualBridge"/>
    internal static class CustomMaterialRriCompat
    {
        /// <summary>
        /// Resolves the raw integer material value for <paramref name="item"/>, reading
        /// <see cref="DaggerfallUnityItem.nativeMaterialValue"/> directly so <c>RoleplayRealism-Items</c>'
        /// overridden <see cref="DaggerfallUnityItem.NativeMaterialValue"/> getter (<c>-0x0100</c> / <c>-0x0200</c>)
        /// does not mask registered custom materials.
        /// </summary>
        public static int ResolveRawMaterialValue(DaggerfallUnityItem item)
        {
            return item != null ? item.nativeMaterialValue : 0;
        }

        /// <summary>
        /// Returns <see langword="true"/> when <paramref name="item"/> is a recognized <c>RoleplayRealism-Items</c>
        /// template (<c>513..526</c>).
        /// </summary>
        public static bool IsRriItem(DaggerfallUnityItem item)
        {
            return CustomMaterialRriClassifier.TryGetRriTemplate(item, out _);
        }

        /// <summary>
        /// Returns <see langword="true"/> when <paramref name="item"/> is a recognized <c>RoleplayRealism-Items</c>
        /// template (<c>513..526</c>) and outputs its canonical <see cref="RriTemplateSpec.CanonicalName"/>.
        /// </summary>
        public static bool TryGetCanonicalItemName(DaggerfallUnityItem item, out string canonicalName)

        {
            canonicalName = null;
            if (!CustomMaterialRriClassifier.TryGetRriTemplate(item, out RriTemplateSpec spec))
                return false;

            canonicalName = spec.CanonicalName;
            return true;
        }

        /// <summary>
        /// Applies <c>RoleplayRealism-Items</c> visual sub-variants, gender/race paperdoll archive alignment,
        /// and metal-only stud/blade tinting when <paramref name="item"/> is an R&amp;R-Items template.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> if <paramref name="item"/> was handled as an R&amp;R-Items template;
        /// <see langword="false"/> if standard vanilla visual/tint logic should run instead.
        /// </returns>
        public static bool TryApplyItemVisuals(DaggerfallUnityItem item, CustomMaterialDefinition def)
        {
            if (!CustomMaterialRriClassifier.TryGetRriTemplate(item, out RriTemplateSpec spec))
                return false;

            CustomMaterialRriVisualBridge.ApplyRriVisuals(item, spec, def);
            return true;
        }

        /// <summary>
        /// Resolves the space-delimited <c>RoleplayRealism-Items</c> tag keywords (such as <c>"Mail"</c>,
        /// <c>"Brigandine"</c>, or <c>"Flail"</c>) for loot/shop <c>TargetWeaponTags</c> matching.
        /// </summary>
        public static bool TryGetLootTagKeywords(DaggerfallUnityItem item, out string tagKeywords)
        {
            tagKeywords = null;
            if (!CustomMaterialRriClassifier.TryGetRriTemplate(item, out RriTemplateSpec spec))
                return false;

            tagKeywords = string.Join(" ", spec.ItemTagKeywords);
            return true;
        }

        /// <summary>
        /// Returns the effective armor rating for <paramref name="item"/> after applying
        /// <c>RoleplayRealism-Items</c> proportional tier scaling (<c>0.85x</c> Mail, <c>0.70x</c> Brigandine,
        /// or <c>1.0x</c> standard/vanilla).
        /// </summary>
        public static int ResolveEffectiveArmorRating(DaggerfallUnityItem item, int baseArmorRating)
        {
            return CustomMaterialRriArmorScaler.ResolveScaledArmorRating(item, baseArmorRating);
        }

        /// <summary>
        /// Maps <c>RoleplayRealism-Items</c> visual armor silhouette aliases (<c>"fur"</c>, <c>"hide"</c>,
        /// <c>"mail"</c>, <c>"brigandine"</c>) to their corresponding vanilla <see cref="ArmorMaterialTypes"/> family.
        /// </summary>
        public static bool TryResolveVisualArmorAlias(string normalizedToken, out ArmorMaterialTypes armorMat)
        {
            armorMat = ArmorMaterialTypes.Iron;
            switch (normalizedToken)
            {
                case "fur":
                case "hide":
                    armorMat = ArmorMaterialTypes.Chain2;
                    return true;

                case "mail":
                    armorMat = ArmorMaterialTypes.Chain;
                    return true;

                case "brigandine":
                    armorMat = ArmorMaterialTypes.Iron;
                    return true;

                default:
                    return false;
            }
        }

        /// <summary>
        /// Instantiates a <c>RoleplayRealism-Items</c> weapon or armor (<c>513..526</c>) when
        /// <paramref name="group"/> and <paramref name="templateIndex"/> match an entry in
        /// <see cref="CustomMaterialRriClassifier.RriTemplateTable"/>, aligning armor gender/race archives.
        /// </summary>
        public static bool TryCreateItem(
            Dictionary<string, object> dict,
            ItemGroups group,
            int templateIndex,
            out DaggerfallUnityItem item)
        {
            item = null;
            bool isAddonTemplate = templateIndex == ModCompatKeys.RRI_TEMPLATE_COIF ||
                                   templateIndex == ModCompatKeys.RRI_TEMPLATE_MITTS;
            bool modReady = isAddonTemplate
                ? CustomMaterialRriClassifier.IsRoleplayRealismItemsAddonActive()
                : CustomMaterialRriClassifier.IsRoleplayRealismItemsActive();
            if (!modReady)
                return false;

            if (!CustomMaterialRriClassifier.RriTemplateTable.TryGetValue(templateIndex, out RriTemplateSpec spec) ||
                spec.ItemGroup != group)
            {
                return false;
            }

            item = ItemBuilder.CreateItem(group, templateIndex);
            if (item == null)
                return false;

            if (group == ItemGroups.Armor)
            {
                PlayerEntity player = GameManager.Instance?.PlayerEntity;
                Genders gender = ModPayloadMapper.ParseEnum(dict, ModPayloadKeys.GENDER, player?.Gender ?? Genders.Male);
                Races race = ModPayloadMapper.ParseEnum(dict, ModPayloadKeys.RACE, player?.Race ?? Races.Breton);
                AlignArmorGenderRaceArchive(item, gender, race);
            }

            return true;
        }

        /// <summary>
        /// Aligns <c>RoleplayRealism-Items</c> armors (whose template defaults to <c>245</c> Female Human)
        /// to the active player's gender and race paperdoll archive (<c>245..252</c>).
        /// </summary>
        public static void AlignArmorGenderRaceArchive(DaggerfallUnityItem item)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null || item == null)
                return;

            AlignArmorGenderRaceArchive(item, player.Gender, player.Race);
        }

        /// <summary>
        /// Aligns <c>RoleplayRealism-Items</c> armors to the specified <paramref name="gender"/> and
        /// <paramref name="race"/> paperdoll archive (<c>245..252</c>).
        /// </summary>
        public static void AlignArmorGenderRaceArchive(DaggerfallUnityItem item, Genders gender, Races race)
        {
            if (item == null)
                return;

            int genderBase = (gender == Genders.Female)
                ? ItemBuilder.firstFemaleArchive
                : ItemBuilder.firstMaleArchive;
            int expectedArchive = genderBase + ResolveRaceArchiveOffset(race);

            if (item.PlayerTextureArchive != expectedArchive)
            {
                item.PlayerTextureArchive = expectedArchive;
                ItemBuilder.SetRace(item, race);
            }
        }


        /// <summary>
        /// Resolves the armor-type event label (<c>"Mail"</c>, <c>"Fur"</c>, <c>"Leather"</c>, or <c>"Brigandine"</c>)
        /// when <paramref name="item"/> is a <c>RoleplayRealism-Items</c> armor template.
        /// </summary>
        public static bool TryResolveArmorHitTypeLabel(DaggerfallUnityItem item, CustomMaterialDefinition mat, out string armorTypeLabel)
        {
            armorTypeLabel = null;
            if (!CustomMaterialRriClassifier.TryGetRriTemplate(item, out RriTemplateSpec spec) || spec.ItemGroup != ItemGroups.Armor)
                return false;

            if (spec.ArmorTier == RriArmorTier.Mail)
            {
                armorTypeLabel = CombatDomainKeys.ARMOR_VISUAL_MAIL;
                return true;
            }

            RriSubVariant subVar = mat != null
                ? CustomMaterialRriClassifier.ResolveRriSubVariant(spec, mat)
                : ResolveVanillaRriSubVariant(item);

            switch (subVar)
            {
                case RriSubVariant.Fur:
                    armorTypeLabel = CombatDomainKeys.ARMOR_VISUAL_FUR;
                    return true;
                case RriSubVariant.Leather:
                    armorTypeLabel = CombatDomainKeys.ARMOR_VISUAL_LEATHER;
                    return true;
                default:
                    armorTypeLabel = CombatDomainKeys.ARMOR_VISUAL_BRIGANDINE;
                    return true;
            }
        }

        private static RriSubVariant ResolveVanillaRriSubVariant(DaggerfallUnityItem item)
        {
            if (item.CurrentVariant == 0)
                return RriSubVariant.Fur;
            if (item.CurrentVariant == 2)
                return RriSubVariant.Leather;
            return RriSubVariant.Brigandine;
        }

        /// <summary>Clears cached <c>RoleplayRealism-Items</c> textures.</summary>
        public static void ClearVisualCache()
        {
            CustomMaterialRriVisualBridge.ClearCache();
        }

        private static int ResolveRaceArchiveOffset(Races race)
        {
            switch (race)
            {
                case Races.DarkElf:
                case Races.HighElf:
                case Races.WoodElf:
                    return 1;
                case Races.Khajiit:
                    return 2;
                case Races.Argonian:
                    return 3;
                default:
                    return 0;
            }
        }
    }
}
