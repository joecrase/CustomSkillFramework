using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Evaluates PCAO shield block rolls (comparing strong-spot body-part coverage vs. weak-spot
    /// penalties and defender stats) and verifies that the shield provides at least as much
    /// damage reduction as the struck under-armor piece.
    /// </summary>
    /// <seealso cref="PcaoDefenseAndArmorHelper"/>
    /// <seealso cref="PcaoArmorTierTable"/>
    internal static class PcaoShieldBlockHelper
    {
        private const int COMPARISON_SAMPLE_DAMAGE = 100;
        private const float COMPARISON_SAMPLE_DAMAGE_F = 100f;
        private const int STAT_BASELINE = 50;

        // PCAO base shield block chances (%) for strong-spot vs. weak-spot hits by shield size
        private const float BUCKLER_STRONG_CHANCE = 30f;
        private const float BUCKLER_WEAK_CHANCE = 20f;
        private const float ROUND_STRONG_CHANCE = 35f;
        private const float ROUND_WEAK_CHANCE = 10f;
        private const float KITE_STRONG_CHANCE = 45f;
        private const float KITE_WEAK_CHANCE = 5f;
        private const float TOWER_STRONG_CHANCE = 55f;
        private const float TOWER_WEAK_CHANCE = -5f;
        private const float DEFAULT_SHIELD_STRONG_CHANCE = 40f;
        private const float DEFAULT_SHIELD_WEAK_CHANCE = 0f;

        // PCAO stat weights contributing to shield block chance
        private const float BLOCK_AGILITY_WEIGHT = 0.3f;
        private const float BLOCK_SPEED_STRONG_WEIGHT = 0.3f;
        private const float BLOCK_SPEED_WEAK_WEIGHT = 0.2f;
        private const float BLOCK_STRENGTH_STRONG_WEIGHT = 0.3f;
        private const float BLOCK_STRENGTH_WEAK_WEIGHT = 0.2f;
        private const float BLOCK_ENDURANCE_STRONG_WEIGHT = 0.2f;
        private const float BLOCK_ENDURANCE_WEAK_WEIGHT = 0.1f;
        private const float BLOCK_WILLPOWER_WEIGHT = 0.1f;
        private const float BLOCK_LUCK_WEIGHT = 0.1f;

        /// <summary>
        /// Evaluates whether <paramref name="target"/> blocks a strike to <paramref name="struckBodyPart"/>
        /// with an equipped shield and beats under-armor damage reduction.
        /// </summary>
        /// <param name="target">Defending entity.</param>
        /// <param name="struckBodyPart">Struck <see cref="BodyParts"/> integer index.</param>
        /// <param name="naturalDamResist">Defender's clamped <c>[-0.2, 0.2]</c> natural damage resistance.</param>
        /// <returns><see langword="true"/> if the shield intercepts the blow; otherwise <see langword="false"/>.</returns>
        internal static bool EvaluateShieldBlock(DaggerfallEntity target, int struckBodyPart, float naturalDamResist)
        {
            if (target?.ItemEquipTable == null)
                return false;

            DaggerfallUnityItem shield = target.ItemEquipTable.GetItem(EquipSlots.LeftHand);
            if (shield == null || !shield.IsShield)
                return false;

            bool strongSpot = IsBodyPartCoveredByShield(shield, struckBodyPart);
            bool rolledBlock = PcaoReflectionCache.ShieldBlockChanceDelegate != null
                ? PcaoReflectionCache.ShieldBlockChanceDelegate(target, strongSpot, shield)
                : RollShieldBlockFallback(target, strongSpot, shield);

            if (!rolledBlock)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"PcaoShieldBlockHelper.EvaluateShieldBlock: early exit (block roll failed for '{shield.LongName}', strongSpot={strongSpot}).");
                return false;
            }

            bool beatsUnderArmor = CompareShieldToUnderArmor(target, shield, struckBodyPart, naturalDamResist);
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"PcaoShieldBlockHelper.EvaluateShieldBlock: rolledBlock=true, strongSpot={strongSpot}, beatsUnderArmor={beatsUnderArmor}.");

            return beatsUnderArmor;
        }

        /// <summary>
        /// Compares resolved shield mitigation vs. struck under-armor mitigation using PCAO's average DR tables
        /// so a weak shield never overrides stronger worn body armor.
        /// </summary>
        /// <param name="target">Defending entity.</param>
        /// <param name="shield">Equipped shield item.</param>
        /// <param name="struckBodyPart">Struck <see cref="BodyParts"/> integer index.</param>
        /// <param name="naturalDamResist">Defender's clamped natural resistance.</param>
        /// <returns><see langword="true"/> if the shield allows less or equal damage than the under-armor.</returns>
        internal static bool CompareShieldToUnderArmor(DaggerfallEntity target, DaggerfallUnityItem shield, int struckBodyPart, float naturalDamResist)
        {
            int shieldTier = PcaoArmorTierTable.ResolvePcaoArmorTier(shield);
            int shieldDmgTaken = PcaoArmorTierTable.ComputePercentageReductionAverage(
                shield, shieldTier, COMPARISON_SAMPLE_DAMAGE, naturalDamResist, isShield: true);

            EquipSlots slot = DaggerfallUnityItem.GetEquipSlotForBodyPart((BodyParts)struckBodyPart);
            DaggerfallUnityItem underArmor = target.ItemEquipTable.GetItem(slot);
            int armorDmgTaken = underArmor != null
                ? PcaoArmorTierTable.ComputePercentageReductionAverage(
                    underArmor, PcaoArmorTierTable.ResolvePcaoArmorTier(underArmor), COMPARISON_SAMPLE_DAMAGE, naturalDamResist, isShield: false)
                : (int)Mathf.Round(COMPARISON_SAMPLE_DAMAGE_F * (1f - naturalDamResist));

            return shieldDmgTaken <= armorDmgTaken;
        }

        private static bool IsBodyPartCoveredByShield(DaggerfallUnityItem shield, int struckBodyPart)
        {
            BodyParts[] covered = SvaImprovedShieldsHelper.ResolveEffectiveShieldBodyParts(shield);
            for (int i = 0; i < covered.Length; i++)
            {
                if (covered[i] == (BodyParts)struckBodyPart)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Standalone fallback implementation of PCAO's <c>ShieldBlockChanceCalculation</c> when the
        /// reflection delegate is unavailable.
        /// </summary>
        private static bool RollShieldBlockFallback(DaggerfallEntity target, bool strongSpot, DaggerfallUnityItem shield)
        {
            float baseChance = GetShieldBaseBlockChance(shield.TemplateIndex, strongSpot);
            float statBonus = ComputeShieldStatBlockBonus(target, strongSpot);
            return Dice100.SuccessRoll((int)Mathf.Round(baseChance + statBonus));
        }

        /// <summary>
        /// Returns PCAO's base shield block percentage for Buckler, Round, Kite, or Tower shields
        /// depending on whether the struck body part is covered (<paramref name="strongSpot"/>).
        /// </summary>
        private static float GetShieldBaseBlockChance(int templateIndex, bool strongSpot)
        {
            switch ((Armor)templateIndex)
            {
                case Armor.Buckler:
                    return strongSpot ? BUCKLER_STRONG_CHANCE : BUCKLER_WEAK_CHANCE;
                case Armor.Round_Shield:
                    return strongSpot ? ROUND_STRONG_CHANCE : ROUND_WEAK_CHANCE;
                case Armor.Kite_Shield:
                    return strongSpot ? KITE_STRONG_CHANCE : KITE_WEAK_CHANCE;
                case Armor.Tower_Shield:
                    return strongSpot ? TOWER_STRONG_CHANCE : TOWER_WEAK_CHANCE;
                default:
                    return strongSpot ? DEFAULT_SHIELD_STRONG_CHANCE : DEFAULT_SHIELD_WEAK_CHANCE;
            }
        }

        /// <summary>
        /// Computes PCAO's attribute contribution to shield block chance relative to the <c>50</c> baseline.
        /// </summary>
        private static float ComputeShieldStatBlockBonus(DaggerfallEntity target, bool strongSpot)
        {
            float speedWeight = strongSpot ? BLOCK_SPEED_STRONG_WEIGHT : BLOCK_SPEED_WEAK_WEIGHT;
            float strWeight = strongSpot ? BLOCK_STRENGTH_STRONG_WEIGHT : BLOCK_STRENGTH_WEAK_WEIGHT;
            float endWeight = strongSpot ? BLOCK_ENDURANCE_STRONG_WEIGHT : BLOCK_ENDURANCE_WEAK_WEIGHT;

            return (target.Stats.LiveAgility - STAT_BASELINE) * BLOCK_AGILITY_WEIGHT
                 + (target.Stats.LiveSpeed - STAT_BASELINE) * speedWeight
                 + (target.Stats.LiveStrength - STAT_BASELINE) * strWeight
                 + (target.Stats.LiveEndurance - STAT_BASELINE) * endWeight
                 + (target.Stats.LiveWillpower - STAT_BASELINE) * BLOCK_WILLPOWER_WEIGHT
                 + (target.Stats.LiveLuck - STAT_BASELINE) * BLOCK_LUCK_WEIGHT;
        }
    }
}
