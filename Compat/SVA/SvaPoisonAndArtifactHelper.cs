using DaggerfallConnect;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;
using DaggerfallWorkshop.Game.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Evaluates <c>SphincterVision Attacks!</c> (<c>SVA v2.9</c>) <c>SkilledPoison</c> blade poison,
    /// CSF innate material on-hit poison/spell effects, and Ring of Namira melee damage reflection.
    /// </summary>
    /// <seealso cref="SvaAttackPostProcessor"/>
    internal static class SvaPoisonAndArtifactHelper
    {
        private const int POISON_EXPIRE_ROLL_CHANCE = 25;
        private const int SKILLED_POISON_BASE_CHANCE = 20;
        private const int SKILLED_POISON_SKILL_DIVISOR = 4;
        private const int SHORT_BLADE_POISON_MULT = 2;
        private const int POISON_STAT_DIVISOR = 10;
        private const int POISON_STAT_OFFSET = 5;
        private const int TWO_HAND_OR_BLUNT_POISON_DIVISOR = 2;
        private const int POISON_SKILL_TALLY_CHANCE = 50;
        private const int RING_SLOT_0_INDEX = (int)EquipSlots.Ring0;
        private const int RING_SLOT_1_INDEX = (int)EquipSlots.Ring1;
        private const int MIN_EQUIP_TABLE_LENGTH_FOR_RINGS = RING_SLOT_1_INDEX + 1;
        private const int NAMIRA_ARTIFACT_PARAM = 7;

        /// <summary>
        /// Evaluates SVA <c>SkilledPoison</c> blade poison and CSF innate material on-hit poison/spell effects.
        /// </summary>
        /// <param name="ctx">Post-hit SVA combat context.</param>
        internal static void EvaluateSvaAndMaterialPoison(in SvaAttackPostProcessor.PostHitContext ctx)
        {
            if (ctx.WeaponMat != null && !ctx.WeaponMat.AllowPoison && ctx.Weapon.poisonType != Poisons.None)
                ctx.Weapon.poisonType = Poisons.None;

            if (ctx.Weapon.poisonType != Poisons.None)
            {
                if (SvaReflectionCache.SkilledPoison)
                    EvaluateSkilledBladePoison(in ctx);
                else
                    ApplyBladePoisonSuccess(in ctx);
            }

            if (ctx.WeaponMat != null)
                CustomMaterialHitEffects.HandleCustomMaterialWeaponHitEffects(ctx.Attacker, ctx.Target, ctx.WeaponMat);
        }

        /// <summary>
        /// Triggers Ring of Namira melee damage reflection when equipped in either ring slot on the player defender.
        /// </summary>
        /// <param name="ctx">Post-hit SVA combat context.</param>
        /// <param name="damage">Post-mitigation melee damage dealt to the player.</param>
        internal static void ApplyRingOfNamiraIfEquipped(in SvaAttackPostProcessor.PostHitContext ctx, int damage)
        {
            if (ctx.Target != ctx.Player || ctx.EnemyAttacker?.EntityBehaviour == null)
                return;

            DaggerfallUnityItem[] equip = ctx.Target.ItemEquipTable.EquipTable;
            if (equip == null || equip.Length < MIN_EQUIP_TABLE_LENGTH_FOR_RINGS)
                return;

            DaggerfallUnityItem ring0 = equip[RING_SLOT_0_INDEX];
            DaggerfallUnityItem ring1 = equip[RING_SLOT_1_INDEX];
            bool hasNamira = SvaReflectionCache.IsRingOfNamiraDelegate != null
                ? (SvaReflectionCache.IsRingOfNamiraDelegate(ring0) || SvaReflectionCache.IsRingOfNamiraDelegate(ring1))
                : ((ring0?.ContainsEnchantment(EnchantmentTypes.SpecialArtifactEffect, NAMIRA_ARTIFACT_PARAM) ?? false) ||
                   (ring1?.ContainsEnchantment(EnchantmentTypes.SpecialArtifactEffect, NAMIRA_ARTIFACT_PARAM) ?? false));

            if (hasNamira)
            {
                GameManager.Instance?.EntityEffectBroker?.GetEffectTemplate(RingOfNamiraEffect.EffectKey)
                    ?.EnchantmentPayloadCallback(EnchantmentPayloadFlags.None, null, null, ctx.EnemyAttacker.EntityBehaviour, null, damage);
            }
        }

        private static void EvaluateSkilledBladePoison(in SvaAttackPostProcessor.PostHitContext ctx)
        {
            if (RollSkilledPoisonSuccess(in ctx))
            {
                ApplyBladePoisonSuccess(in ctx);
                return;
            }

            if (Dice100.SuccessRoll(POISON_EXPIRE_ROLL_CHANCE))
            {
                ctx.Weapon.poisonType = Poisons.None;
                if (ctx.Attacker == ctx.Player && DaggerfallUI.Instance != null)
                    DaggerfallUI.Instance.PopupMessage(ModCompatKeys.SVA_POPUP_POISON_EXPIRED);
            }
        }

        private static void ApplyBladePoisonSuccess(in SvaAttackPostProcessor.PostHitContext ctx)
        {
            InflictPoisonViaSvaOrVanilla(ctx.Attacker, ctx.Target, ctx.Weapon.poisonType, false);
            ctx.Weapon.poisonType = Poisons.None;
            if (ctx.Attacker == ctx.Player && DaggerfallUI.Instance != null)
                DaggerfallUI.Instance.PopupMessage(ModCompatKeys.SVA_POPUP_POISON_STRIKE);
        }

        private static bool RollSkilledPoisonSuccess(in SvaAttackPostProcessor.PostHitContext ctx)
        {
            int bsSkill = ctx.Attacker == ctx.Player
                ? SvaDefenseAndSkillHelper.GetTrueSkillValue(ctx.Player, DFCareer.Skills.Backstabbing)
                : ctx.AttackerLevelSkill;
            bool isClass = ctx.Attacker == ctx.Player || ctx.EnemyAttacker?.EntityType == EntityTypes.EnemyClass;
            if (isClass)
                bsSkill = (int)(bsSkill * SvaDefenseAndSkillHelper.GetTrueCareerSkillMultiplier(ctx.Attacker, DFCareer.Skills.Backstabbing));

            int chance = SKILLED_POISON_BASE_CHANCE + bsSkill / SKILLED_POISON_SKILL_DIVISOR;
            if (isClass)
                chance += SvaAttackHitEvaluator.CountForbiddenShieldBonus(ctx.Attacker);
            if (ctx.SkillId == (short)DFCareer.Skills.ShortBlade)
                chance *= SHORT_BLADE_POISON_MULT;

            chance += ctx.Attacker.Stats.LiveAgility / POISON_STAT_DIVISOR - POISON_STAT_OFFSET
                    + ctx.Attacker.Stats.LiveLuck / POISON_STAT_DIVISOR - POISON_STAT_OFFSET;

            if ((ctx.TwoHandBonus > 0 && ctx.SkillId != (short)DFCareer.Skills.Archery) ||
                ctx.SkillId == (short)DFCareer.Skills.BluntWeapon)
            {
                chance /= TWO_HAND_OR_BLUNT_POISON_DIVISOR;
            }

            if (Dice100.SuccessRoll(chance))
            {
                if (ctx.Attacker == ctx.Player && Dice100.SuccessRoll(POISON_SKILL_TALLY_CHANCE))
                    ctx.Player.TallySkill(DFCareer.Skills.Backstabbing, 1);
                return true;
            }
            return false;
        }

        private static void InflictPoisonViaSvaOrVanilla(DaggerfallEntity attacker, DaggerfallEntity target, Poisons poison, bool bypass)
        {
            if (SvaReflectionCache.InflictPoisonDelegate != null)
                SvaReflectionCache.InflictPoisonDelegate(attacker, target, poison, bypass);
            else
                FormulaHelper.InflictPoison(attacker, target, poison, bypass);
        }
    }
}
