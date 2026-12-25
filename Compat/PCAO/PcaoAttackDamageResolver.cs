using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game;

namespace CustomSkillFramework
{
    /// <summary>
    /// Evaluates PCAO Hand-to-Hand/Monster attacks, armed weapon damage, and post-hit critical,
    /// soft-material, condition, <c>Notice Boards</c> elite-boss, armor, and <c>Ring of Namira</c>
    /// mitigation for <see cref="PcaoAttackPipeline"/>.
    /// </summary>
    /// <seealso cref="PcaoAttackPipeline"/>
    /// <seealso cref="PcaoAttackContext"/>
    /// <seealso cref="PcaoAttackHitAndSetupHelper"/>
    internal static class PcaoAttackDamageResolver
    {
        /// <summary>
        /// Evaluates unarmed player/NPC strikes or multi-swing monster attacks (assigning a special
        /// monster weapon when PCAO's <c>SpecialWeaponCheckForMonsters</c> triggers).
        /// </summary>
        /// <param name="ctx">Mutable per-strike PCAO context.</param>
        /// <param name="isUnarmed">Outputs <see langword="false"/> if a monster received a special weapon; otherwise <see langword="true"/>.</param>
        /// <returns>Pre-mitigation rolled damage, or <c>0</c> on a miss.</returns>
        internal static int EvaluateHandToHandOrMonsterBranch(ref PcaoAttackContext ctx, out bool isUnarmed)
        {
            isUnarmed = true;
            if (ctx.Attacker == ctx.Player || ctx.EnemyAttacker?.EntityType == EntityTypes.EnemyClass)
                return EvaluateHumanoidHandToHandStrike(ref ctx);

            if (ctx.EnemyAttacker == null)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("PcaoAttackDamageResolver.EvaluateHandToHandOrMonsterBranch: early exit (EnemyAttacker is null).");
                return 0;
            }

            TryAssignMonsterSpecialWeapon(ref ctx, ref isUnarmed);

            int total = 0;
            for (int i = 0; i < PcaoAttackContext.MONSTER_ATTACK_SLOT_COUNT; i++)
            {
                GetMonsterSwingDamageRange(ctx.EnemyAttacker.MobileEnemy, i, out int min, out int max);
                int reflexRoll = PcaoAttackContext.REFLEX_BASE_THRESHOLD
                    - PcaoAttackContext.REFLEX_STEP_MULTIPLIER * ((int)(ctx.Player?.Reflexes ?? PlayerReflexes.Average) - PcaoAttackContext.REFLEX_AVERAGE_INDEX);
                if (DFRandom.rand() % PcaoAttackContext.D100_MODULO < reflexRoll && min > 0 && PcaoAttackHitAndSetupHelper.RollPcaoSuccessfulHit(ref ctx, 0))
                {
                    int swingDmg = UnityEngine.Random.Range(min, max + 1);
                    if (swingDmg > 0)
                        FormulaHelper.OnMonsterHit(ctx.EnemyAttacker, ctx.Target, swingDmg);
                    total += swingDmg;
                }
            }

            if (total >= 1)
                total += PcaoAttackPipeline.InvokeEnemyTypeBonus(ctx.Attacker, ctx.Target);

            return Mathf.Max(0, total);
        }

        /// <summary>
        /// Evaluates an armed weapon hit roll, base/material/Strength/undead/target-specific damage,
        /// external <c>AdjustWeaponAttackDamage</c> hooks, and backstab multipliers.
        /// </summary>
        /// <param name="ctx">Mutable per-strike PCAO context.</param>
        /// <param name="weaponAnimTime">Weapon swing animation duration in milliseconds.</param>
        /// <returns>Pre-mitigation weapon damage, or <c>0</c> on a miss.</returns>
        internal static int EvaluateWeaponBranch(ref PcaoAttackContext ctx, int weaponAnimTime)
        {
            int wepToHit = PcaoAttackPipeline.ComputePcaoWeaponMaterialToHit(ctx.Weapon, ctx.WeaponMat);
            int vsTargetHit = ctx.WeaponMat != null
                ? CustomMaterialTargetResolver.ResolveTargetDictionaryValue(ctx.WeaponMat.ToHitVsTarget, ctx.Target)
                : 0;
            ctx.Telemetry.WeaponVsTargetHitMod = vsTargetHit;
            int preAdjChance = ctx.ChanceToHitMod + wepToHit + vsTargetHit;

            int postAdjChance = FormulaHelper.AdjustWeaponHitChanceMod(ctx.Attacker, ctx.Target, preAdjChance, weaponAnimTime, ctx.Weapon);
            ctx.Telemetry.WeaponAdjHitDelta = postAdjChance - preAdjChance;
            if (ctx.Telemetry.WeaponAdjHitDelta != 0)
                ctx.Telemetry.WeaponAdjHitProvider = CombatFormulaPanelRenderer.GetFormulaOverrideProviderTitle(FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD);

            if (!PcaoAttackHitAndSetupHelper.RollPcaoSuccessfulHit(ref ctx, postAdjChance - ctx.ChanceToHitMod))
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"PcaoAttackDamageResolver.EvaluateWeaponBranch: early exit (miss roll={ctx.Telemetry.RolledValue} > chance={ctx.Telemetry.FinalClampedChance}).");
                return 0;
            }

            int dmg = UnityEngine.Random.Range(ctx.Weapon.GetBaseDamageMin(), ctx.Weapon.GetBaseDamageMax() + 1) + ctx.DamageMod;
            dmg = ApplySkeletonAndUndeadWeaponModifiers(ref ctx, dmg);
            dmg = ApplyWeaponStrengthAndMaterialDamage(ref ctx, dmg);

            int postWepAdj = FormulaHelper.AdjustWeaponAttackDamage(ctx.Attacker, ctx.Target, dmg, weaponAnimTime, ctx.Weapon);
            ctx.Telemetry.ExternalDamageDelta = postWepAdj - dmg;
            if (ctx.Telemetry.ExternalDamageDelta != 0)
            {
                ctx.Telemetry.ExternalDamageProvider = !string.IsNullOrEmpty(CustomMaterialCombatHooks.chainedAdjustWeaponAttackDamageProviderTitle)
                    ? CustomMaterialCombatHooks.chainedAdjustWeaponAttackDamageProviderTitle
                    : CombatFormulaPanelRenderer.GetFormulaOverrideProviderTitle(FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE);
            }

            return PcaoAttackPipeline.ApplyBackstabDamage(ref ctx, Mathf.Max(0, postWepAdj));
        }

        /// <summary>
        /// Applies post-roll critical strike, soft-material penalty, shield block, weapon condition,
        /// <c>Notice Boards</c> elite boss scaling, equipment wear, armor/custom mitigation,
        /// <c>Ring of Namira</c> reflection, and weapon poison/on-hit effects.
        /// </summary>
        internal static int FinalizeDamageAndMitigation(ref PcaoAttackContext ctx, int damage, bool isUnarmed)
        {
            damage = Mathf.Max(0, damage);
            if (ctx.CritDamageMult > 1f)
                damage = (int)Mathf.Round(damage * ctx.CritDamageMult);

            float preSoftDmg = damage;
            damage = (int)Mathf.Round(damage * ctx.SoftMatDamageMult);
            if (PcaoReflectionCache.SoftMatRequireModule &&
                ctx.Attacker == ctx.Player &&
                preSoftDmg > 0f &&
                damage / preSoftDmg <= PcaoAttackContext.SOFT_MAT_INEFFECTIVE_HUD_THRESHOLD)
            {
                DaggerfallUI.AddHUDText(ModCompatKeys.PCAO_HUD_WEP_NOT_EFFECTIVE, PcaoAttackContext.SOFT_MAT_HUD_DURATION_SEC);
            }

            float natRes = PcaoDefenseAndArmorHelper.ComputeNaturalDamageResist(ctx.Target);
            bool shieldBlocked = PcaoDefenseAndArmorHelper.EvaluateShieldBlock(ctx.Target, ctx.StruckBodyPart, natRes);
            PcaoReflectionCache.SetShieldBlockSuccess(shieldBlocked);

            damage = ApplyWeaponConditionDamageModifier(ref ctx, damage);

            if (damage >= 1)
            {
                damage = NoticeBoardsCompat.ApplyPreArmorEliteBossDamage(
                    ctx.Attacker, damage, ref ctx.Telemetry.ExternalDamageDelta, ref ctx.Telemetry.ExternalDamageProvider);

                PcaoDefenseAndArmorHelper.ApplyEquipmentWear(ctx.Attacker, ctx.Target, damage, ctx.Weapon, ctx.StruckBodyPart, shieldBlocked);
                int preMitDmg = damage;
                var mitigationInput = new PcaoDefenseAndArmorHelper.PcaoMitigationInput
                {
                    Attacker = ctx.Attacker,
                    Target = ctx.Target,
                    Weapon = ctx.Weapon,
                    StruckBodyPart = ctx.StruckBodyPart,
                    Damage = damage,
                    IsUnarmed = isUnarmed,
                    IsBluntWeapon = ctx.BluntWeapon,
                    ShieldBlocked = shieldBlocked,
                    NaturalDamResist = natRes
                };
                damage = PcaoDefenseAndArmorHelper.ApplyArmorAndCustomMitigation(in mitigationInput);
                ctx.Telemetry.PostArmorMitigationDelta = Mathf.Max(0, preMitDmg - damage);
                PcaoAttackPostProcessor.ApplyRingOfNamiraIfEquipped(ctx.Target, ctx.EnemyAttacker, damage);
            }

            PcaoAttackPostProcessor.EvaluateWeaponPoisonAndOnHitEffects(ctx.Attacker, ctx.Target, ctx.Weapon, ctx.WeaponMat, damage);
            return Mathf.Max(0, damage);
        }

        private static int EvaluateHumanoidHandToHandStrike(ref PcaoAttackContext ctx)
        {
            if (!PcaoAttackHitAndSetupHelper.RollPcaoSuccessfulHit(ref ctx, 0))
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"PcaoAttackDamageResolver.EvaluateHumanoidHandToHandStrike: early exit (miss roll={ctx.Telemetry.RolledValue} > chance={ctx.Telemetry.FinalClampedChance}).");
                return 0;
            }

            int dmg = ctx.Attacker == ctx.Player
                ? UnityEngine.Random.Range(
                    FormulaHelper.CalculateHandToHandMinDamage(ctx.Telemetry.EffectiveAttackerSkill),
                    FormulaHelper.CalculateHandToHandMaxDamage(ctx.Telemetry.EffectiveAttackerSkill) + 1)
                  + ctx.DamageMod + FormulaHelper.DamageModifier(ctx.Attacker.Stats.LiveStrength)
                : ctx.DamageMod;
            if (dmg >= 1)
                dmg += PcaoAttackPipeline.InvokeEnemyTypeBonus(ctx.Attacker, ctx.Target);

            return PcaoAttackPipeline.ApplyBackstabDamage(ref ctx, Mathf.Max(0, dmg));
        }

        private static void TryAssignMonsterSpecialWeapon(ref PcaoAttackContext ctx, ref bool isUnarmed)
        {
            if (PcaoReflectionCache.SpecialWeaponMonstersDelegate == null || !PcaoReflectionCache.SpecialWeaponMonstersDelegate(ctx.Attacker))
                return;
            isUnarmed = false;
            ctx.Weapon = PcaoReflectionCache.MonsterWeaponAssignDelegate?.Invoke(ctx.Attacker);
            if (ctx.Weapon != null)
            {
                ctx.WeaponMat = CustomMaterialRegistry.GetMaterialForItem(ctx.Weapon);
                ctx.SkillId = ctx.Weapon.GetWeaponSkillIDAsShort();
                ctx.BluntWeapon = ctx.SkillId == (short)DFCareer.Skills.BluntWeapon;
            }
        }
        private static void GetMonsterSwingDamageRange(MobileEnemy enemy, int slotIndex, out int min, out int max)
        {
            switch (slotIndex)
            {
                case 0:
                    min = enemy.MinDamage;
                    max = enemy.MaxDamage;
                    break;
                case 1:
                    min = enemy.MinDamage2;
                    max = enemy.MaxDamage2;
                    break;
                default:
                    min = enemy.MinDamage3;
                    max = enemy.MaxDamage3;
                    break;
            }
        }
        private static int ApplySkeletonAndUndeadWeaponModifiers(ref PcaoAttackContext ctx, int dmg)
        {
            if (ctx.EnemyTarget == null)
                return dmg;
            bool isSilver = ctx.WeaponMat != null
            ? SvaDefenseAndSkillHelper.HasSilverTagOrTier(ctx.WeaponMat)
            : ctx.Weapon.NativeMaterialValue == (int)WeaponMaterialTypes.Silver;
            int career = ctx.EnemyTarget.CareerIndex;
            if (career == PcaoAttackContext.CAREER_INDEX_SKELETON)
            {
                // Non-blunt weapons deal half damage to skeletons; silver weapons restore 2x damage
                if ((ctx.Weapon.flags & PcaoAttackContext.ITEM_FLAG_BLUNT_WEAPON) == 0)
                {
                    dmg /= 2;
                    ctx.Telemetry.IsSkeletonEdgedHalf = true;
                }
                if (isSilver)
                {
                    dmg *= 2;
                    ctx.Telemetry.IsSkeletonSilverDouble = true;
                }
            }
            else if (isSilver && (ctx.EnemyTarget.GetEnemyGroup() == DFCareer.EnemyGroups.Undead || career == PcaoAttackContext.CAREER_INDEX_LICH))
            {
                dmg *= 2;
                ctx.Telemetry.IsSkeletonSilverDouble = true;
            }
            return dmg;
        }
        private static int ApplyWeaponStrengthAndMaterialDamage(ref PcaoAttackContext ctx, int dmg)
        {
            int strBonus = FormulaHelper.DamageModifier(ctx.Attacker.Stats.LiveStrength);
            // Two-handed melee weapons double the Strength bonus; Short Bow & Long Bow are excluded
            bool isTwoHandedMelee = ItemEquipTable.GetItemHands(ctx.Weapon) == ItemHands.Both &&
            ctx.Weapon.TemplateIndex != PcaoAttackContext.TEMPLATE_SHORT_BOW &&
            ctx.Weapon.TemplateIndex != PcaoAttackContext.TEMPLATE_LONG_BOW;
            if (isTwoHandedMelee)
                strBonus *= 2;
            dmg += strBonus + (ctx.WeaponMat != null ? ctx.WeaponMat.DamageModifier : ctx.Weapon.GetWeaponMaterialModifier());
            if (ctx.WeaponMat != null)
                dmg += CustomMaterialTargetResolver.ResolveTargetDictionaryValue(ctx.WeaponMat.DamageVsTarget, ctx.Target);
            if (dmg < 1)
                dmg = 0;
            if (dmg >= 1)
                dmg += PcaoAttackPipeline.InvokeEnemyTypeBonus(ctx.Attacker, ctx.Target);
            if (ctx.WeaponMat != null && dmg > 0)
            {
                float targetMult = CustomMaterialMultiplierResolver.ResolveTargetDamageMultiplier(ctx.WeaponMat, ctx.Target);
                if (!Mathf.Approximately(targetMult, 1f))
                    dmg = Mathf.Max(0, Mathf.RoundToInt(dmg * targetMult));
            }
            return dmg;
        }
        private static int ApplyWeaponConditionDamageModifier(ref PcaoAttackContext ctx, int damage)
        {
            if (!PcaoReflectionCache.CondBasedEffectModule || ctx.Attacker != ctx.Player || ctx.Weapon == null)
                return damage;
            if (PcaoReflectionCache.AlterDamageWepCondDelegate != null)
                return PcaoReflectionCache.AlterDamageWepCondDelegate(damage, ctx.BluntWeapon, ctx.Weapon);
            float mult = EvaluateFallbackWeaponConditionMultiplier(ctx.Weapon.ConditionPercentage);
            return Mathf.Max(1, Mathf.RoundToInt(damage * mult));
        }
        private static float EvaluateFallbackWeaponConditionMultiplier(int condPct)
        {
            if (condPct >= PcaoAttackContext.COND_PRISTINE_MIN_PCT)
                return PcaoAttackContext.COND_PRISTINE_MULT;
            if (condPct >= PcaoAttackContext.COND_SERVICEABLE_MIN_PCT)
                return PcaoAttackContext.COND_SERVICEABLE_MULT;
            if (condPct >= PcaoAttackContext.COND_WORN_MIN_PCT)
                return PcaoAttackContext.COND_WORN_MULT;
            if (condPct >= PcaoAttackContext.COND_DAMAGED_MIN_PCT)
                return PcaoAttackContext.COND_DAMAGED_MULT;
            return PcaoAttackContext.COND_BROKEN_MULT;
        }
    }
}
