using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Stateless codec for <c>Configurable Armor Progression</c> (<c>VanillaArmorReplacer</c>)
    /// backward-compatible multi-digit <c>item.message</c> encoding
    /// (<c>((variant / 10) * 100) + (type * 10) + (variant % 10)</c>) and <c>1300..1306</c> template-to-record mapping.
    /// </summary>
    /// <seealso cref="CustomMaterialCapCompat"/>
    /// <seealso cref="CustomMaterialCapVariantIndex"/>
    internal static class CustomMaterialCapMessageCodec
    {
        /// <summary>Legacy single-digit probe ceiling retained for compatibility constants.</summary>
        internal const int MAX_CAP_VARIANT_PROBE = 10;

        /// <summary>Maximum 32-bit signed texture record ceiling (<c>baseRec + typeOffset + variant * 1000 &lt;= Int32.MaxValue</c>).</summary>
        internal const int MAX_CAP_VARIANT_INDEX = 2147483;

        /// <summary>
        /// Decodes CAP's armor type digit (<c>0</c>=Leather, <c>1</c>=Chain, <c>2</c>=Plate) from the tens digit of <paramref name="message"/>.
        /// </summary>
        public static int GetTypeFromMessage(int message)
        {
            if (message < 10)
                return ModCompatKeys.CAP_TYPE_LEATHER;
            return (message / 10) % 10;
        }

        /// <summary>
        /// Decodes CAP's full variant index (<c>0..2,147,483</c>) from <paramref name="message"/>,
        /// reading the ones digit (<c>0..9</c>) plus any hundreds+ multi-digit overflow (<c>(message / 100) * 10</c>).
        /// </summary>
        public static int GetVariantFromMessage(int message)
        {
            if (message < 0)
                return -1;
            return ((message / 100) * 10) + (message % 10);
        }

        /// <summary>
        /// Encodes <paramref name="capType"/> (<c>0..2</c>) into the tens digit of <paramref name="message"/>
        /// while preserving both the ones variant digit and any hundreds+ multi-digit variant overflow.
        /// </summary>
        public static int SetTypeToMessage(int message, int capType)
        {
            int safeMsg = message < 0 ? 0 : message;
            int highPrefix = (safeMsg / 100) * 100;
            int variantOnes = safeMsg % 10;
            return highPrefix + (Mathf.Clamp(capType, ModCompatKeys.CAP_TYPE_LEATHER, ModCompatKeys.CAP_TYPE_PLATE) * 10) + variantOnes;
        }

        /// <summary>
        /// Encodes <paramref name="variant"/> (<c>0..2,147,483</c>) into <paramref name="message"/>,
        /// storing <c>variant % 10</c> in the ones digit and <c>variant / 10</c> in the hundreds+ digits
        /// while keeping the tens armor-type digit intact.
        /// </summary>
        public static int SetVariantToMessage(int message, int variant)
        {
            int safeMsg = message < 0 ? 0 : message;
            int clampedVar = Mathf.Clamp(variant, 0, MAX_CAP_VARIANT_INDEX);
            int typeDigit = (safeMsg / 10) % 10;
            return ((clampedVar / 10) * 100) + (typeDigit * 10) + (clampedVar % 10);
        }

        /// <summary>
        /// Maps a CAP template index (<c>1300..1306</c>) or item equip slot to CAP's texture record base (<c>0..6</c>).
        /// </summary>
        public static int ResolveCapBaseTextureRecord(DaggerfallUnityItem item)
        {
            if (item == null)
                return ModCompatKeys.CAP_REC_CUIRASS;

            switch (item.TemplateIndex)
            {
                case ModCompatKeys.CAP_TPL_CUIRASS: return ModCompatKeys.CAP_REC_CUIRASS;
                case ModCompatKeys.CAP_TPL_GAUNTLETS: return ModCompatKeys.CAP_REC_GAUNTLETS;
                case ModCompatKeys.CAP_TPL_GREAVES: return ModCompatKeys.CAP_REC_GREAVES;
                case ModCompatKeys.CAP_TPL_LEFT_PAULDRON: return ModCompatKeys.CAP_REC_LEFT_PAULDRON;
                case ModCompatKeys.CAP_TPL_RIGHT_PAULDRON: return ModCompatKeys.CAP_REC_RIGHT_PAULDRON;
                case ModCompatKeys.CAP_TPL_HELM: return ModCompatKeys.CAP_REC_HELM;
                case ModCompatKeys.CAP_TPL_BOOTS: return ModCompatKeys.CAP_REC_BOOTS;
            }

            EquipSlots slot = item.EquipSlot != EquipSlots.None ? item.EquipSlot : item.GetEquipSlot();
            switch (slot)
            {
                case EquipSlots.Feet: return ModCompatKeys.CAP_REC_BOOTS;
                case EquipSlots.ChestArmor: return ModCompatKeys.CAP_REC_CUIRASS;
                case EquipSlots.Gloves: return ModCompatKeys.CAP_REC_GAUNTLETS;
                case EquipSlots.LegsArmor: return ModCompatKeys.CAP_REC_GREAVES;
                case EquipSlots.Head: return ModCompatKeys.CAP_REC_HELM;
                case EquipSlots.LeftArm: return ModCompatKeys.CAP_REC_LEFT_PAULDRON;
                case EquipSlots.RightArm: return ModCompatKeys.CAP_REC_RIGHT_PAULDRON;
                default: return ModCompatKeys.CAP_REC_CUIRASS;
            }
        }
    }
}
