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
        private const int CAREER_IDX_SPRIGGAN = (int)MobileTypes.Spriggan;
        private const int CAREER_IDX_LICH = (int)MobileTypes.Lich;
        private const int CAREER_IDX_VAMPIRE_ANCIENT = (int)MobileTypes.VampireAncient;
        private const int CAREER_IDX_SKELETAL_WARRIOR = (int)MobileTypes.SkeletalWarrior;

        // SVA inverted weapon-material accuracy constants
        private const int SVA_MAT_DAMAGE_OFFSET = 1;
        private const int SVA_MAT_INVERTED_STEP = -2;
        private const int SVA_IRON_RAW_HIT_BONUS = 4;
        private const int SVA_IRON_ADJUSTED_HIT_BONUS = 5;

        // SVA Hand-to-Hand & monster multi-attack constants
        private const int H2H_MIN_SKILL_DIVISOR = 20;
        private const int H2H_MAX_SKILL_DIVISOR = 5;
        private const int H2H_STR_BONUS_DIVISOR = 2;
        private const int ONE_HANDED_STR_PENALTY_DIVISOR = 2;
        private const int MONSTER_ATTACK_SLOTS = 3;
        private const int REFLEX_BASE_THRESHOLD = 50;
        private const int REFLEX_STEP_MULTIPLIER = 10;
        private const int REFLEX_AVERAGE_INDEX = (int)PlayerReflexes.Average;
        private const int D100_MODULO = 100;

        // SVA special material, creature-type, and backstab constants
        private const int SILVER_UNDEAD_OR_CURSED_BONUS = 3;
        private const int SKELETON_NON_BLUNT_DIVISOR = 2;
        private const int SPRIGGAN_NON_AXE_DIVISOR = 3;
        private const int SHORT_BLADE_BACKSTAB_MULT = 3;
        private const int STANDARD_BACKSTAB_MULT = 2;
        private const int PERCENT_DIVISOR = 100;

        /// <summary>
        /// Computes SVA's inverted material to-hit bonus (<c>(DamageModifier - 1) * -2</c>, with Iron
        /// bumped from <c>+4</c> to <c>+5</c> and negative penalties clamped to <c>0</c> when
        /// <c>materialsAccuracy</c> is enabled) or returns explicit <see cref="CustomMaterialDefinition.SvaToHitModifier"/>.
        /// </summary>
        /// <param name="weapon">Equipped weapon item.</param>
        /// <param name="weaponMat">Resolved custom material definition, or <see langword="null"/> for vanilla weapons.</param>
        /// <returns>Material to-hit bonus added to the attacker's roll.</returns>
        internal static int ComputeSvaWeaponMaterialToHit(DaggerfallUnityItem weapon, CustomMaterialDefinition weaponMat)
        {
            if (weaponMat != null && weaponMat.SvaToHitModifier.HasValue)
                return weaponMat.SvaToHitModifier.Value;

            int matDmgMod = weaponMat != null ? weaponMat.DamageModifier : weapon.GetWeaponMaterialModifier();
            int toHit = (matDmgMod - SVA_MAT_DAMAGE_OFFSET) * SVA_MAT_INVERTED_STEP;
            if (toHit == SVA_IRON_RAW_HIT_BONUS)
                toHit = SVA_IRON_ADJUSTED_HIT_BONUS;
            if (SvaReflectionCache.MaterialsAccuracy && toHit < 0)
                toHit = 0;
            return toHit;
        }

        /// <summary>
        /// Resolves weapon hit chance adjustments, base damage rolls, backstab, critical multipliers,
        /// and pre-armor <c>Notice Boards</c> elite boss scaling.
        /// </summary>
        /// <param name="s">Mutable SVA attack pipeline state.</param>
        /// <param name="weaponAnimTime">Weapon swing animation duration in milliseconds.</param>
        /// <param name="unmodifiedDmg">Outputs pre-backstab/pre-crit damage for HUD breakdown.</param>
        /// <returns>Pre-armor damage dealt, or <c>0</c> on a miss.</returns>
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
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"SvaAttackDamageCalculator.ResolveWeaponBranch: early exit (miss roll={s.Telemetry.RolledValue} > chance={s.Telemetry.FinalClampedChance}).");
                return 0;
            }

            int damage = RollWeaponBaseDamage(ref s, weaponAnimTime);
            s.Telemetry.ExternalDamageDelta = CustomMaterialCombatHooks.LastExternalWeaponDamageDelta;
            s.Telemetry.ExternalDamageProvider = CombatHudTelemetryRecorder.ResolveExternalDamageProviderTitle();
            unmodifiedDmg = damage;
            int preBsDmg = damage;
            damage = ApplyBackstabMultiplier(damage, s.BackstabChance, s.SkillId);
            if (damage > preBsDmg)
                s.Telemetry.BackstabTriggered = true;
            damage = (int)Mathf.Floor(damage * (s.CritDmgMod / PERCENT_DIVISOR + 1));
            if (s.Attacker == s.Player && s.CritDmgMod > 0 && DaggerfallUI.Instance != null)
                DaggerfallUI.Instance.PopupMessage(ModCompatKeys.SVA_POPUP_CRITICAL_STRIKE);

            // Scale Notice Boards elite boss weapon damage BEFORE SVA's ArmorAbsorb runs in post-processing
            return NoticeBoardsCompat.ApplyPreArmorEliteBossDamage(
                s.Attacker, damage, ref s.Telemetry.ExternalDamageDelta, ref s.Telemetry.ExternalDamageProvider);
        }

        /// <summary>
        /// Resolves class Hand-to-Hand or multi-attack monster natural attacks.
        /// </summary>
        /// <param name="s">Mutable SVA attack pipeline state.</param>
        /// <returns>Pre-armor damage dealt across all landed swings, or <c>0</c> on a miss.</returns>
        internal static int ResolveHandToHandOrMonsterBranch(ref SvaAttackPipeline.SvaAttackState s)
        {
            bool isClassAttacker = s.Attacker == s.Player || s.EnemyAttacker?.EntityType == EntityTypes.EnemyClass;
            if (isClassAttacker)
                return ResolveHumanoidHandToHandBranch(ref s);

            if (s.EnemyAttacker == null)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("SvaAttackDamageCalculator.ResolveHandToHandOrMonsterBranch: early exit (EnemyAttacker is null).");
                return 0;
            }

            int total = 0;
            int reflexRoll = s.Player != null
                ? (REFLEX_BASE_THRESHOLD - REFLEX_STEP_MULTIPLIER * ((int)s.Player.Reflexes - REFLEX_AVERAGE_INDEX))
                : REFLEX_BASE_THRESHOLD;

            for (int i = 0; i < MONSTER_ATTACK_SLOTS; i++)
                total = EvaluateSingleMonsterSwing(ref s, i, reflexRoll, total);

            // Scale Notice Boards elite boss monster damage BEFORE SVA's ArmorAbsorb runs in post-processing
            return NoticeBoardsCompat.ApplyPreArmorEliteBossDamage(
                s.Attacker, total, ref s.Telemetry.ExternalDamageDelta, ref s.Telemetry.ExternalDamageProvider);
        }

        private static int EvaluateSingleMonsterSwing(ref SvaAttackPipeline.SvaAttackState s, int slotIndex, int reflexRoll, int runningTotal)
        {
            GetMonsterSwingDamageRange(s.EnemyAttacker.MobileEnemy, slotIndex, out int rawMin, out int rawMax);
            int minM = rawMin + s.MinDmgMod;
            int maxM = rawMax + s.MaxDmgMod;
            if (DFRandom.rand() % D100_MODULO >= reflexRoll || minM <= 0 || !SvaAttackHitEvaluator.EvaluateSuccessfulHit(ref s))
                return runningTotal;

            if (minM > maxM)
                minM = maxM;
            int hitD = UnityEngine.Random.Range(minM, maxM + 1);
            if (hitD <= 0)
                return runningTotal;

            FormulaHelper.OnMonsterHit(s.EnemyAttacker, s.Target, hitD);
            return (int)Mathf.Floor((runningTotal + hitD) * (s.CritDmgMod / PERCENT_DIVISOR + 1)) + GetEnemyTypeBonus(s.Attacker, s.Target);
        }

        private static int ResolveHumanoidHandToHandBranch(ref SvaAttackPipeline.SvaAttackState s)
        {
            if ((s.Attacker.Career.ForbiddenProficiencies & DFCareer.ProficiencyFlags.HandToHand) != 0 ||
                !SvaAttackHitEvaluator.EvaluateSuccessfulHit(ref s))
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("SvaAttackDamageCalculator.ResolveHumanoidHandToHandBranch: early exit (forbidden HandToHand or miss).");
                return 0;
            }

            int h2hSkill = s.Attacker == s.Player
                ? SvaDefenseAndSkillHelper.GetTrueSkillValue(s.Player, DFCareer.Skills.HandToHand)
                : s.AttackerLevelSkill;
            int minD = Mathf.Max(0, h2hSkill / H2H_MIN_SKILL_DIVISOR + 1 + s.MinDmgMod);
            int maxD = h2hSkill / H2H_MAX_SKILL_DIVISOR + 1 + FormulaHelper.DamageModifier(s.Attacker.Stats.LiveStrength) / H2H_STR_BONUS_DIVISOR + s.MaxDmgMod;
            if (minD > maxD)
                minD = maxD;

            int dmg = UnityEngine.Random.Range(minD, maxD + 1) + GetEnemyTypeBonus(s.Attacker, s.Target);
            dmg = ApplyBackstabMultiplier(dmg, s.BackstabChance, s.SkillId);
            dmg = (int)Mathf.Floor(dmg * (s.CritDmgMod / PERCENT_DIVISOR + 1));
            return NoticeBoardsCompat.ApplyPreArmorEliteBossDamage(
                s.Attacker, dmg, ref s.Telemetry.ExternalDamageDelta, ref s.Telemetry.ExternalDamageProvider);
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

        private static int RollWeaponBaseDamage(ref SvaAttackPipeline.SvaAttackState s, int weaponAnimTime)
        {
            s.MaxDmgMod += FormulaHelper.DamageModifier(s.Attacker.Stats.LiveStrength);
            if (ItemEquipTable.GetItemHands(s.Weapon) != ItemHands.Both)
                s.MaxDmgMod -= FormulaHelper.DamageModifier(s.Attacker.Stats.LiveStrength) / ONE_HANDED_STR_PENALTY_DIVISOR;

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

        /// <summary>
        /// Applies SVA's silver-weapon bonuses (cursed player / Undead / Lich / Ancient Vampire)
        /// and creature-type weapon resistances (Skeleton non-blunt half-damage, Spriggan non-axe third-damage).
        /// </summary>
        private static int ApplySilverAndSprigganSpecials(ref SvaAttackPipeline.SvaAttackState s, int dmg)
        {
            bool isSilver = s.WeaponMat != null
                ? SvaDefenseAndSkillHelper.HasSilverTagOrTier(s.WeaponMat)
                : s.Weapon.NativeMaterialValue == (int)WeaponMaterialTypes.Silver;

            if (s.Attacker == s.Player && isSilver && GameManager.Instance?.PlayerEffectManager != null &&
                (GameManager.Instance.PlayerEffectManager.HasLycanthropy() || GameManager.Instance.PlayerEffectManager.HasVampirism()))
            {
                dmg += SILVER_UNDEAD_OR_CURSED_BONUS;
            }

            EnemyEntity enemyTarget = s.Target as EnemyEntity;
            if (enemyTarget != null && enemyTarget.EntityType != EntityTypes.EnemyClass)
                dmg = ApplyMonsterTypeSpecialModifiers(ref s, enemyTarget, dmg, isSilver);

            return dmg;
        }

        /// <summary>
        /// Applies SVA creature-type damage penalties and silver undead bonuses against non-class enemy targets.
        /// </summary>
        private static int ApplyMonsterTypeSpecialModifiers(
            ref SvaAttackPipeline.SvaAttackState s,
            EnemyEntity enemyTarget,
            int dmg,
            bool isSilver)
        {
            int career = enemyTarget.CareerIndex;
            bool isNonBlunt = s.SkillId != (short)DFCareer.Skills.BluntWeapon;

            if (career == CAREER_IDX_SKELETAL_WARRIOR && isNonBlunt && !isSilver)
            {
                s.Telemetry.IsSkeletonEdgedHalf = true;
                dmg /= SKELETON_NON_BLUNT_DIVISOR;
                ShowPlayerIneffectivePopupIfNeeded(ref s, ModCompatKeys.SVA_POPUP_SKELETON_LESS_EFFECTIVE);
            }

            if (isSilver && (enemyTarget.GetEnemyGroup() == DFCareer.EnemyGroups.Undead ||
                             career == CAREER_IDX_LICH ||
                             career == CAREER_IDX_VAMPIRE_ANCIENT))
            {
                dmg += SILVER_UNDEAD_OR_CURSED_BONUS;
            }

            if (career == CAREER_IDX_SPRIGGAN && s.SkillId != (short)DFCareer.Skills.Axe)
            {
                dmg /= SPRIGGAN_NON_AXE_DIVISOR;
                ShowPlayerIneffectivePopupIfNeeded(ref s, ModCompatKeys.SVA_POPUP_SPRIGGAN_LESS_EFFECTIVE);
            }

            if (SvaAttackPostProcessor.IsEnemyExpansionSkeleton(enemyTarget.MobileEnemy.ID) && isNonBlunt && !isSilver)
                dmg /= SKELETON_NON_BLUNT_DIVISOR;

            return dmg;
        }

        private static void ShowPlayerIneffectivePopupIfNeeded(ref SvaAttackPipeline.SvaAttackState s, string popupMessage)
        {
            if (s.Attacker == s.Player && DaggerfallUI.Instance != null)
                DaggerfallUI.Instance.PopupMessage(popupMessage);
        }

        private static int ApplyBackstabMultiplier(int dmg, int bsLevel, short skillId)
        {
            if (SvaReflectionCache.BackstabDamageDelegate != null)
                return SvaReflectionCache.BackstabDamageDelegate(dmg, bsLevel, skillId);
            if (bsLevel > 1 && Dice100.SuccessRoll(bsLevel))
                return skillId == (short)DFCareer.Skills.ShortBlade ? dmg * SHORT_BLADE_BACKSTAB_MULT : dmg * STANDARD_BACKSTAB_MULT;
            return dmg;
        }

        private static int GetEnemyTypeBonus(DaggerfallEntity attacker, DaggerfallEntity target)
            => SvaReflectionCache.EnemyTypeBonusDelegate != null
                ? SvaReflectionCache.EnemyTypeBonusDelegate(attacker, target)
                : FormulaHelper.GetBonusOrPenaltyByEnemyType(attacker, target);
    }
}