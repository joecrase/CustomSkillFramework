using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Computes weapon, hand-to-hand, and monster natural damage rolls for <see cref="SvaAttackPipeline"/>,
    /// including SVA's inverted material accuracy curve, backstab/critical multipliers, and Silver/Spriggan rules.
    /// </summary>
    /// <seealso cref="SvaAttackPipeline"/>
    /// <seealso cref="SvaAttackHitEvaluator"/>
    internal static class SvaAttackDamageCalculator
    {
        private const int CAREER_IDX_SPRIGGAN = 2;
        private const int CAREER_IDX_LICH = 9;
        private const int CAREER_IDX_VAMPIRE_ANCIENT = 14;
        private const int CAREER_IDX_SKELETAL_WARRIOR = 15;

        /// <summary>Computes SVA's inverted material to-hit bonus or explicit <see cref="CustomMaterialDefinition.SvaToHitModifier"/>.</summary>
        internal static int ComputeSvaWeaponMaterialToHit(DaggerfallUnityItem weapon, CustomMaterialDefinition weaponMat)
        {
            if (weaponMat != null && weaponMat.SvaToHitModifier.HasValue)
                return weaponMat.SvaToHitModifier.Value;

            int matDmgMod = weaponMat != null ? weaponMat.DamageModifier : weapon.GetWeaponMaterialModifier();
            int toHit = (matDmgMod - 1) * -2;
            if (toHit == 4)
                toHit = 5;
            if (SvaReflectionCache.MaterialsAccuracy && toHit < 0)
                toHit = 0;
            return toHit;
        }

        /// <summary>Resolves weapon hit chance adjustments, base damage rolls, backstab, and critical multipliers.</summary>
        internal static int ResolveWeaponBranch(ref SvaAttackPipeline.SvaAttackState s, int weaponAnimTime, out int unmodifiedDmg)
        {
            unmodifiedDmg = 0;
            s.ChanceToHitMod += ComputeSvaWeaponMaterialToHit(s.Weapon, s.WeaponMat);
            if (s.WeaponMat != null)
            {
                s.Telemetry.WeaponVsTargetHitMod = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(s.WeaponMat.ToHitVsTarget, s.Target);
                s.ChanceToHitMod += s.Telemetry.WeaponVsTargetHitMod;
            }

            int preAdjHit = s.ChanceToHitMod;
            s.ChanceToHitMod = FormulaHelper.AdjustWeaponHitChanceMod(s.Attacker, s.Target, s.ChanceToHitMod, weaponAnimTime, s.Weapon);
            s.Telemetry.WeaponAdjHitDelta = s.ChanceToHitMod - preAdjHit;
            if (s.Telemetry.WeaponAdjHitDelta != 0)
                s.Telemetry.WeaponAdjHitProvider = CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD);

            if (!SvaAttackHitEvaluator.EvaluateSuccessfulHit(ref s))
                return 0;

            int damage = RollWeaponBaseDamage(ref s, weaponAnimTime);
            s.Telemetry.ExternalDamageDelta = CustomMaterialCombatHooks.LastExternalWeaponDamageDelta;
            s.Telemetry.ExternalDamageProvider = CombatHudTelemetryRecorder.ResolveExternalDamageProviderTitle();
            unmodifiedDmg = damage;
            int preBsDmg = damage;
            damage = ApplyBackstabMultiplier(damage, s.BackstabChance, s.SkillId);
            if (damage > preBsDmg)
                s.Telemetry.BackstabTriggered = true;
            damage = (int)Mathf.Floor(damage * (s.CritDmgMod / 100 + 1));
            if (s.Attacker == s.Player && s.CritDmgMod > 0 && DaggerfallUI.Instance != null)
                DaggerfallUI.Instance.PopupMessage(ModCompatKeys.SVA_POPUP_CRITICAL_STRIKE);

            // Scale Notice Boards elite boss weapon damage BEFORE SVA's ArmorAbsorb runs in post-processing
            return NoticeBoardsCompat.ApplyPreArmorEliteBossDamage(
                s.Attacker, damage, ref s.Telemetry.ExternalDamageDelta, ref s.Telemetry.ExternalDamageProvider);
        }

        /// <summary>Resolves class Hand-to-Hand or multi-attack monster natural attacks.</summary>
        internal static int ResolveHandToHandOrMonsterBranch(ref SvaAttackPipeline.SvaAttackState s)
        {
            bool isClassAttacker = s.Attacker == s.Player || s.EnemyAttacker?.EntityType == EntityTypes.EnemyClass;
            if (isClassAttacker)
            {
                if ((s.Attacker.Career.ForbiddenProficiencies & DFCareer.ProficiencyFlags.HandToHand) != 0 ||
                    !SvaAttackHitEvaluator.EvaluateSuccessfulHit(ref s))
                {
                    return 0;
                }
                int h2hSkill = s.Attacker == s.Player
                    ? SvaDefenseAndSkillHelper.GetTrueSkillValue(s.Player, DFCareer.Skills.HandToHand)
                    : s.AttackerLevelSkill;
                int minD = Mathf.Max(0, h2hSkill / 20 + 1 + s.MinDmgMod);
                int maxD = h2hSkill / 5 + 1 + FormulaHelper.DamageModifier(s.Attacker.Stats.LiveStrength) / 2 + s.MaxDmgMod;
                if (minD > maxD)
                    minD = maxD;
                int dmg = UnityEngine.Random.Range(minD, maxD + 1) + GetEnemyTypeBonus(s.Attacker, s.Target);
                dmg = ApplyBackstabMultiplier(dmg, s.BackstabChance, s.SkillId);
                dmg = (int)Mathf.Floor(dmg * (s.CritDmgMod / 100 + 1));
                return NoticeBoardsCompat.ApplyPreArmorEliteBossDamage(
                    s.Attacker, dmg, ref s.Telemetry.ExternalDamageDelta, ref s.Telemetry.ExternalDamageProvider);
            }

            if (s.EnemyAttacker == null)
                return 0;

            int total = 0;
            int reflexRoll = s.Player != null ? (50 - 10 * ((int)s.Player.Reflexes - 2)) : 50;
            for (int i = 0; i < 3; i++)
            {
                int minM = (i == 0 ? s.EnemyAttacker.MobileEnemy.MinDamage : (i == 1 ? s.EnemyAttacker.MobileEnemy.MinDamage2 : s.EnemyAttacker.MobileEnemy.MinDamage3)) + s.MinDmgMod;
                int maxM = (i == 0 ? s.EnemyAttacker.MobileEnemy.MaxDamage : (i == 1 ? s.EnemyAttacker.MobileEnemy.MaxDamage2 : s.EnemyAttacker.MobileEnemy.MaxDamage3)) + s.MaxDmgMod;
                if (DFRandom.rand() % 100 < reflexRoll && minM > 0 && SvaAttackHitEvaluator.EvaluateSuccessfulHit(ref s))
                {
                    if (minM > maxM)
                        minM = maxM;
                    int hitD = UnityEngine.Random.Range(minM, maxM + 1);
                    if (hitD > 0)
                    {
                        FormulaHelper.OnMonsterHit(s.EnemyAttacker, s.Target, hitD);
                        total = (int)Mathf.Floor((total + hitD) * (s.CritDmgMod / 100 + 1)) + GetEnemyTypeBonus(s.Attacker, s.Target);
                    }
                }
            }
            // Scale Notice Boards elite boss monster damage BEFORE SVA's ArmorAbsorb runs in post-processing
            return NoticeBoardsCompat.ApplyPreArmorEliteBossDamage(
                s.Attacker, total, ref s.Telemetry.ExternalDamageDelta, ref s.Telemetry.ExternalDamageProvider);
        }


        private static int RollWeaponBaseDamage(ref SvaAttackPipeline.SvaAttackState s, int weaponAnimTime)
        {
            s.MaxDmgMod += FormulaHelper.DamageModifier(s.Attacker.Stats.LiveStrength);
            if (ItemEquipTable.GetItemHands(s.Weapon) != ItemHands.Both)
                s.MaxDmgMod -= FormulaHelper.DamageModifier(s.Attacker.Stats.LiveStrength) / 2;

            int minDmg = Mathf.Max(0, s.Weapon.GetBaseDamageMin() + s.MinDmgMod);
            int maxDmg = s.Weapon.GetBaseDamageMax() + s.MaxDmgMod;
            if (minDmg > maxDmg)
                minDmg = maxDmg;

            int dmg = UnityEngine.Random.Range(minDmg, maxDmg + 1);
            int matDmg = s.WeaponMat != null
                ? s.WeaponMat.DamageModifier + CustomMaterialTargetResolver.ResolveTargetDictionaryValue(s.WeaponMat.DamageVsTarget, s.Target)
                : s.Weapon.GetWeaponMaterialModifier();
            dmg = Mathf.Max(0, dmg + matDmg);

            if (s.WeaponMat != null)
            {
                float targetMult = CustomMaterialMultiplierResolver.ResolveTargetDamageMultiplier(s.WeaponMat, s.Target);
                if (!Mathf.Approximately(targetMult, 1.0f))
                    dmg = Mathf.Max(0, Mathf.RoundToInt(dmg * targetMult));
            }

            dmg += GetEnemyTypeBonus(s.Attacker, s.Target);
            dmg = FormulaHelper.AdjustWeaponAttackDamage(s.Attacker, s.Target, dmg, weaponAnimTime, s.Weapon);
            return ApplySilverAndSprigganSpecials(ref s, dmg);
        }

        private static int ApplySilverAndSprigganSpecials(ref SvaAttackPipeline.SvaAttackState s, int dmg)
        {
            bool isSilver = s.WeaponMat != null
                ? SvaDefenseAndSkillHelper.HasSilverTagOrTier(s.WeaponMat)
                : s.Weapon.NativeMaterialValue == (int)WeaponMaterialTypes.Silver;
            if (s.Attacker == s.Player && isSilver && GameManager.Instance?.PlayerEffectManager != null &&
                (GameManager.Instance.PlayerEffectManager.HasLycanthropy() || GameManager.Instance.PlayerEffectManager.HasVampirism()))
            {
                dmg += 3;
            }

            EnemyEntity enemyTarget = s.Target as EnemyEntity;
            if (enemyTarget != null && enemyTarget.EntityType != EntityTypes.EnemyClass)
            {
                if (enemyTarget.CareerIndex == CAREER_IDX_SKELETAL_WARRIOR && s.SkillId != (short)DFCareer.Skills.BluntWeapon && !isSilver)
                {
                    s.Telemetry.IsSkeletonEdgedHalf = true;
                    dmg /= 2;
                    if (s.Attacker == s.Player && DaggerfallUI.Instance != null)
                        DaggerfallUI.Instance.PopupMessage(ModCompatKeys.SVA_POPUP_SKELETON_LESS_EFFECTIVE);
                }
                if (isSilver && (enemyTarget.GetEnemyGroup() == DFCareer.EnemyGroups.Undead ||
                                 enemyTarget.CareerIndex == CAREER_IDX_LICH ||
                                 enemyTarget.CareerIndex == CAREER_IDX_VAMPIRE_ANCIENT))
                {
                    dmg += 3;
                }
                if (enemyTarget.CareerIndex == CAREER_IDX_SPRIGGAN && s.SkillId != (short)DFCareer.Skills.Axe)
                {
                    dmg /= 3;
                    if (s.Attacker == s.Player && DaggerfallUI.Instance != null)
                        DaggerfallUI.Instance.PopupMessage(ModCompatKeys.SVA_POPUP_SPRIGGAN_LESS_EFFECTIVE);
                }
                if (SvaAttackPostProcessor.IsEnemyExpansionSkeleton(enemyTarget.MobileEnemy.ID) &&
s.SkillId != (short)DFCareer.Skills.BluntWeapon && !isSilver)
                {
                    dmg /= 2;
                }
            }
            return dmg;
        }
        private static int ApplyBackstabMultiplier(int dmg, int bsLevel, short skillId)
        {
            if (SvaReflectionCache.BackstabDamageDelegate != null)
                return SvaReflectionCache.BackstabDamageDelegate(dmg, bsLevel, skillId);
            if (bsLevel > 1 && Dice100.SuccessRoll(bsLevel))
                return skillId == (short)DFCareer.Skills.ShortBlade ? dmg * 3 : dmg * 2;
            return dmg;
        }
        private static int GetEnemyTypeBonus(DaggerfallEntity attacker, DaggerfallEntity target)
        => SvaReflectionCache.EnemyTypeBonusDelegate != null
        ? SvaReflectionCache.EnemyTypeBonusDelegate(attacker, target)
        : FormulaHelper.GetBonusOrPenaltyByEnemyType(attacker, target);
    }
}