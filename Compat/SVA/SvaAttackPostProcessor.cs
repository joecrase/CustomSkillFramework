using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace CustomSkillFramework
{
    /// <summary>
    /// Coordinates post-hit <c>SphincterVision Attacks!</c> (<c>SVA v2.9</c>) combat resolution:
    /// <c>MinMetalToHit</c> penetration scaling, post-mitigation armor &amp; global damage multipliers,
    /// and single VCEH event broadcasting, while delegating equipment durability wear to
    /// <see cref="SvaEquipmentWearProcessor"/> and poison / Ring of Namira handling to
    /// <see cref="SvaPoisonAndArtifactHelper"/>.
    /// </summary>
    /// <seealso cref="SvaAttackPipeline"/>
    /// <seealso cref="SvaEquipmentWearProcessor"/>
    /// <seealso cref="SvaPoisonAndArtifactHelper"/>
    internal static class SvaAttackPostProcessor
    {
        private const int SVA_ENEMY_EXPANSION_SKELETON_ID = 266;

        // SVA MinMetalToHit penetration penalty constants
        private const int MIN_METAL_DAMAGE_DIVISOR = 2;
        private const int MIN_METAL_TIER_STEP_PENALTY = 3;

        // SVA post-mitigation armor & Endurance scaling constants
        private const int BLUNT_ARMOR_MIT_DIVISOR = 4;
        private const int ENDURANCE_MIT_DIVISOR = 10;
        private const int ENDURANCE_MIT_OFFSET = 5;
        private const int MAX_ENDURANCE_MIT_BONUS = 5;
        private const int ARMOR_TYPE_MOD_DIVISOR = 10;

        internal struct PostHitContext
        {
            public DaggerfallEntity Attacker;
            public DaggerfallEntity Target;
            public PlayerEntity Player;
            public EnemyEntity EnemyAttacker;
            public DaggerfallUnityItem Weapon;
            public CustomMaterialDefinition WeaponMat;
            public short SkillId;
            public int AttackerLevelSkill;
            public int TwoHandBonus;
            public int StruckBodyPart;
            public SvaDefenseAndSkillHelper.SvaArmorHitResult ArmorHit;
            public CustomMaterialDefenseResolver.PhysicalDefenseBreakdown CustomDef;
        }

        /// <summary>
        /// Applies SVA equipment durability wear via <see cref="SvaEquipmentWearProcessor"/>.
        /// </summary>
        internal static void ApplyEquipmentDurability(in PostHitContext ctx, int damage, int unmodifiedDmg)
        {
            SvaEquipmentWearProcessor.ApplyEquipmentDurability(in ctx, damage, unmodifiedDmg);
        }

        /// <summary>
        /// Evaluates <see cref="CustomMaterialDefinition.CanHitTargets"/> and SVA's <c>MinMetalToHit</c> damage penalty.
        /// </summary>
        /// <param name="ctx">Post-hit SVA combat context.</param>
        /// <param name="damage">Pre-penetration damage.</param>
        /// <param name="materialBlocked">Outputs <see langword="true"/> when <c>CanHitTargets</c> rejects the target.</param>
        /// <param name="tierBypassedByMaterial">Outputs <see langword="true"/> when a custom material bypasses vanilla <c>MinMetalToHit</c>.</param>
        /// <returns>Adjusted damage after material penetration rules.</returns>
        internal static int ApplyMinMetalToHitPenalty(
            in PostHitContext ctx,
            int damage,
            out bool materialBlocked,
            out bool tierBypassedByMaterial)
        {
            materialBlocked = false;
            tierBypassedByMaterial = false;
            if (ctx.Weapon == null || damage <= 0)
                return damage;

            int weaponTier = ctx.WeaponMat != null ? (int)ctx.WeaponMat.EquivalentTier : ctx.Weapon.NativeMaterialValue;
            int requiredTier = (int)ctx.Target.MinMetalToHit;
            if (ctx.WeaponMat != null)
            {
                if (!CustomMaterialTargetResolver.CanMaterialHitTarget(ctx.WeaponMat, ctx.Target))
                {
                    materialBlocked = true;
                    ShowPlayerMaterialIneffectivePopupIfNeeded(in ctx);
                    if (CustomSkillFrameworkMod.VerboseLogging)
                        CustomSkillFrameworkMod.LogTrace($"SvaAttackPostProcessor.ApplyMinMetalToHitPenalty: early exit (CanHitTargets blocked '{ctx.Target.Name}' for '{ctx.WeaponMat.MaterialId}').");
                    return 0;
                }
                if (requiredTier > weaponTier)
                {
                    tierBypassedByMaterial = true;
                    return damage;
                }
            }

            if (damage <= 1)
                return damage;

            if (requiredTier > weaponTier)
            {
                ShowPlayerMaterialIneffectivePopupIfNeeded(in ctx);
                damage = Mathf.Max(0, damage / MIN_METAL_DAMAGE_DIVISOR - (requiredTier - weaponTier) * MIN_METAL_TIER_STEP_PENALTY);
            }
            return damage;
        }

        private static void ShowPlayerMaterialIneffectivePopupIfNeeded(in PostHitContext ctx)
        {
            if (ctx.Attacker == ctx.Player && DaggerfallUI.Instance != null)
                DaggerfallUI.Instance.PopupMessage(TextManager.Instance.GetLocalizedText(ModCompatKeys.SVA_LOCALIZED_MATERIAL_INEFFECTIVE));
        }

        /// <summary>
        /// Applies SVA armor absorption, Endurance mitigation, CSF physical/weapon-type DR, global damage multipliers,
        /// and <c>AlwaysHit</c> minimum damage floor.
        /// </summary>
        /// <param name="ctx">Post-hit SVA combat context.</param>
        /// <param name="damage">Pre-armor damage.</param>
        /// <param name="materialBlocked">Whether <c>CanHitTargets</c> blocked the weapon material.</param>
        /// <returns>Final post-mitigation damage.</returns>
        internal static int ApplyPostMitigationArmorAndScaling(in PostHitContext ctx, int damage, bool materialBlocked)
        {
            if (damage > 0)
            {
                int armorMit = ctx.ArmorHit.ArmorDmgMod;
                if (ctx.SkillId == (short)DFCareer.Skills.BluntWeapon)
                    armorMit /= BLUNT_ARMOR_MIT_DIVISOR;
                armorMit += Mathf.Clamp(ctx.Target.Stats.LiveEndurance / ENDURANCE_MIT_DIVISOR - ENDURANCE_MIT_OFFSET, -MAX_ENDURANCE_MIT_BONUS, MAX_ENDURANCE_MIT_BONUS);
                armorMit += ctx.CustomDef.TotalDamageReduction;
                damage -= armorMit;
                damage *= 1 - ctx.ArmorHit.ArmorTypeMod / ARMOR_TYPE_MOD_DIVISOR;

                float wepTypeMult = CustomMaterialMultiplierResolver.ComputeDefenderWeaponTypeDamageMultiplier(
                    ctx.Target, ctx.StruckBodyPart, ctx.Weapon);
                if (!Mathf.Approximately(wepTypeMult, 1.0f))
                    damage = Mathf.RoundToInt(damage * wepTypeMult);

                if (damage < 0)
                {
                    damage = 1;
                }
                else
                {
                    float globalMult = ctx.Attacker == ctx.Player ? SvaReflectionCache.PlayerDamage : SvaReflectionCache.EnemyDamage;
                    damage = (int)(damage * globalMult);
                }
            }

            if (SvaReflectionCache.AlwaysHit && !materialBlocked && damage < 1)
                damage = 1;
            return damage;
        }

        /// <summary>
        /// Evaluates SVA <c>SkilledPoison</c> blade poison and CSF innate material on-hit poison/spell effects
        /// via <see cref="SvaPoisonAndArtifactHelper"/>.
        /// </summary>
        internal static void EvaluateSvaAndMaterialPoison(in PostHitContext ctx)
        {
            SvaPoisonAndArtifactHelper.EvaluateSvaAndMaterialPoison(in ctx);
        }

        /// <summary>
        /// Triggers Ring of Namira melee damage reflection via <see cref="SvaPoisonAndArtifactHelper"/>.
        /// </summary>
        internal static void ApplyRingOfNamiraIfEquipped(in PostHitContext ctx, int damage)
        {
            SvaPoisonAndArtifactHelper.ApplyRingOfNamiraIfEquipped(in ctx, damage);
        }

        /// <summary>
        /// Broadcasts a single <c>OnAttackDamageCalculated</c> event through test subscribers or SVA's event hook.
        /// </summary>
        internal static void BroadcastSingleVcehEvent(in PostHitContext ctx, int damage)
        {
            if (CustomCombatEventHandlerCompat.HasTestSubscribersForSelfTest)
            {
                CustomCombatEventHandlerCompat.NotifyAttackDamageCalculated(ctx.Attacker, ctx.Target, ctx.Weapon, ctx.StruckBodyPart, damage);
                return;
            }
            if (CustomCombatEventHandlerCompat.IsTestSuiteIsolated)
                return;
            SvaReflectionCache.InvokeSvaAttackDamageCalculated(ctx.Attacker, ctx.Target, ctx.Weapon, ctx.StruckBodyPart, damage);
        }

        /// <summary>
        /// Returns <see langword="true"/> when SVA's <c>EnemyExpansion</c> module is enabled and
        /// <paramref name="mobileId"/> matches the custom Enemy Expansion skeleton ID (<c>266</c>).
        /// </summary>
        internal static bool IsEnemyExpansionSkeleton(int mobileId)
        {
            return SvaReflectionCache.EnemyExpansion && mobileId == SVA_ENEMY_EXPANSION_SKELETON_ID;
        }
    }
}