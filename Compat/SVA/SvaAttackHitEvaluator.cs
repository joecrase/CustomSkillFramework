using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Evaluates pre-damage offense setup, attribute/proficiency/racial modifiers, Critical Strike rolls,
    /// struck body-part selection, and clamped hit-chance rolls for <see cref="SvaAttackPipeline"/>.
    /// </summary>
    /// <seealso cref="SvaAttackPipeline"/>
    /// <seealso cref="SvaAttackDamageCalculator"/>
    internal static class SvaAttackHitEvaluator
    {
        private const int CAREER_IDX_LICH = 9;
        private const int CAREER_IDX_VAMPIRE_ANCIENT = 14;

        /// <summary>Initializes attacker skill baselines, two-handed/unarmed bonuses, and critical strike rolls.</summary>
        internal static void InitializeAttackerAndWeapon(ref SvaAttackPipeline.SvaAttackState s, bool isEnemyFacingAway)
        {
            float skillScale = 75f / Mathf.Max(1, SvaReflectionCache.EnemySkill);
            if (s.EnemyAttacker != null)
            {
                s.AttackerLevelSkill = (int)Mathf.Clamp(skillScale * s.Attacker.Level + 25f, 25f, 100f);
                if (s.Weapon != null)
                {
                    int matBonus = s.WeaponMat != null ? s.WeaponMat.DamageModifier : 0;
                    int wepAvg = (s.Weapon.GetBaseDamageMin() + s.Weapon.GetBaseDamageMax() + matBonus + s.AttackerLevelSkill / 20) / 2;
                    if ((s.EnemyAttacker.MobileEnemy.MinDamage + s.EnemyAttacker.MobileEnemy.MaxDamage) / 2 > wepAvg)
                    {
                        s.Weapon = null;
                        s.WeaponMat = null;
                    }
                }
            }

            if (s.Weapon != null)
            {
                s.SkillId = s.Weapon.GetWeaponSkillIDAsShort();
                if (ItemEquipTable.GetItemHands(s.Weapon) == ItemHands.Both)
                    s.TwoHandBonus = 6;
            }
            else
            {
                s.SkillId = (short)DFCareer.Skills.HandToHand;
            }

            DFCareer.Skills dfSkill = (DFCareer.Skills)s.SkillId;
            int rawSkill = s.Attacker == s.Player
                ? SvaDefenseAndSkillHelper.GetTrueSkillValue(s.Player, dfSkill)
                : s.AttackerLevelSkill;

            bool useCareerMult = s.Attacker == s.Player || s.EnemyAttacker?.EntityType == EntityTypes.EnemyClass;
            int effectiveSkill = ComputeAttackerSkillAndOffenseBonuses(
                s.Attacker, s.Weapon, dfSkill, rawSkill, useCareerMult, out int maxDmgDelta);
            s.MaxDmgMod += maxDmgDelta;
            s.ChanceToHitMod = effectiveSkill;

            if (s.Attacker == s.Player)
                ApplyPlayerOffenseModifiers(ref s, isEnemyFacingAway);

            if (useCareerMult || (s.EnemyAttacker != null && SvaReflectionCache.MonsterCriticals))
                EvaluateCriticalStrike(ref s);
        }

        /// <summary>Rolls the struck body part via SVA's delegate or vanilla <see cref="FormulaHelper"/>.</summary>
        internal static int RollStruckBodyPart()
            => SvaReflectionCache.StruckBodyPartDelegate != null
                ? SvaReflectionCache.StruckBodyPartDelegate()
                : FormulaHelper.CalculateStruckBodyPart();

        /// <summary>Rolls clamped SVA hit probability and captures outgoing/incoming HUD telemetry.</summary>
        internal static bool EvaluateSuccessfulHit(ref SvaAttackPipeline.SvaAttackState s)
        {
            int hitMod = s.ChanceToHitMod + s.ArmorHit.ArmorToHitDelta;
            int silverMod = s.ArmorHit.SilverArmorMod + s.ArmorHit.SilverShieldMod;
            if (silverMod > 0 && IsUndeadOrWerebeast(s.Attacker, s.Player))
            {
                hitMod -= 30;
                s.ArmorHit.ArmorDmgMod += silverMod;
            }
            int adren = SvaReflectionCache.AdrenalineToHitDelegate != null
                ? SvaReflectionCache.AdrenalineToHitDelegate(s.Attacker, s.Target)
                : FormulaHelper.CalculateAdrenalineRushToHit(s.Attacker, s.Target);
            int statsHit = SvaReflectionCache.StatsToHitDelegate != null
                ? SvaReflectionCache.StatsToHitDelegate(s.Attacker, s.Target)
                : FormulaHelper.CalculateStatsToHit(s.Attacker, s.Target);
            int baseSkillsHit = SvaDefenseAndSkillHelper.EvaluateSkillsToHit(s.Target, s.Player, 0);
            int skillsHit = SvaDefenseAndSkillHelper.EvaluateSkillsToHit(s.Target, s.Player, s.ArmorHit.ArmorTypeMod);
            int armorTypeSkillsDelta = skillsHit - baseSkillsHit;
            int adjHit = SvaReflectionCache.AdjustmentsToHitDelegate != null
                ? SvaReflectionCache.AdjustmentsToHitDelegate(s.Attacker, s.Target)
                : FormulaHelper.CalculateAdjustmentsToHit(s.Attacker, s.Target);

            hitMod += adren + s.Attacker.ChanceToHitModifier + statsHit + skillsHit + adjHit;

            int clamped = Mathf.Clamp(hitMod, 3, 97);
            int roll = UnityEngine.Random.Range(1, 101);
            bool hit = roll <= clamped;
            s.Telemetry.HasHitRoll = true;
            s.Telemetry.TargetArmorMod = s.ArmorHit.ArmorToHitDelta + armorTypeSkillsDelta;
            s.Telemetry.AdrenalineMod = adren;
            s.Telemetry.PreSwingPreAcChance = hitMod - s.Telemetry.TargetArmorMod - s.Telemetry.SwingToHitMod -
                (s.Telemetry.WeaponVsTargetHitMod + s.CustomDef.TotalToHitMod + s.Telemetry.WeaponAdjHitDelta +
                 (s.BackstabChance > 0 ? s.BackstabChance : 0) + adren + s.Telemetry.CritStrikeMod);
            s.Telemetry.FinalClampedChance = clamped;
            s.Telemetry.RolledValue = roll;
            s.Telemetry.IsHit = hit;
            return hit;
        }

        internal static int CountForbiddenShieldBonus(DaggerfallEntity e)
        {
            int bonus = 0;
            var f = e.Career.ForbiddenShields;
            if (f.HasFlag(DFCareer.ShieldFlags.Buckler)) bonus += 1;
            if (f.HasFlag(DFCareer.ShieldFlags.RoundShield)) bonus += 2;
            if (f.HasFlag(DFCareer.ShieldFlags.KiteShield)) bonus += 3;
            if (f.HasFlag(DFCareer.ShieldFlags.TowerShield)) bonus += 4;
            return bonus;
        }

        private static void ApplyPlayerOffenseModifiers(ref SvaAttackPipeline.SvaAttackState s, bool isEnemyFacingAway)
        {
            FPSWeapon screenWep = GameManager.Instance?.WeaponManager?.ScreenWeapon;
            var swing = FormulaHelper.CalculateSwingModifiers(screenWep);
            var prof = FormulaHelper.CalculateProficiencyModifiers(s.Attacker, s.Weapon);
            var racial = FormulaHelper.CalculateRacialModifiers(s.Attacker, s.Weapon, s.Player);
            s.MaxDmgMod += swing.damageMod + racial.damageMod;
            s.MinDmgMod += prof.damageMod;
            s.ChanceToHitMod += swing.toHitMod + prof.toHitMod + racial.toHitMod;
            s.Telemetry.SwingDirection = screenWep != null ? screenWep.WeaponState.ToString() : "None";
            s.Telemetry.SwingToHitMod = swing.toHitMod;
            s.Telemetry.SwingDamageMod = swing.damageMod;
            s.Telemetry.ProfAndRaceDamageMod = prof.damageMod + racial.damageMod;

            if (isEnemyFacingAway)
            {
                s.Player.TallySkill(DFCareer.Skills.Backstabbing, 1);
                int bsBase = SvaDefenseAndSkillHelper.GetTrueSkillValue(s.Player, DFCareer.Skills.Backstabbing);
                s.BackstabChance = (int)(bsBase * SvaDefenseAndSkillHelper.GetTrueCareerSkillMultiplier(s.Player, DFCareer.Skills.Backstabbing));
                s.ChanceToHitMod += s.BackstabChance;
            }

            int prowess = SvaDefenseAndSkillHelper.ComputeCombatProwessSum(s.Player);
            s.ChanceToHitMod += prowess / 15;
            s.MaxDmgMod += prowess / 100;
        }

        private static void EvaluateCriticalStrike(ref SvaAttackPipeline.SvaAttackState s)
        {
            DaggerfallUnityItem leftItem = s.Attacker.ItemEquipTable.GetItem(EquipSlots.LeftHand);
            int critSkill = s.Attacker == s.Player
                ? SvaDefenseAndSkillHelper.GetTrueSkillValue(s.Player, DFCareer.Skills.CriticalStrike)
                : s.AttackerLevelSkill;

            if (s.Attacker == s.Player || s.EnemyAttacker?.EntityType == EntityTypes.EnemyClass)
                critSkill = (int)(critSkill * SvaDefenseAndSkillHelper.GetTrueCareerSkillMultiplier(s.Attacker, DFCareer.Skills.CriticalStrike));

            int critChance = critSkill / 10;
            if (s.Attacker == s.Player || s.EnemyAttacker?.EntityType == EntityTypes.EnemyClass)
                critChance += CountForbiddenShieldBonus(s.Attacker);
            if (s.SkillId == (short)DFCareer.Skills.ShortBlade)
                critChance *= 2;
            critChance += s.Attacker.Stats.LiveAgility / 10 - 5 + s.Attacker.Stats.LiveLuck / 10 - 5;
            if ((s.TwoHandBonus > 0 && s.SkillId != (short)DFCareer.Skills.Archery) || (leftItem != null && leftItem.IsShield))
                critChance /= 2;

            s.Telemetry.CritStrikeRolled = true;
            if (Dice100.SuccessRoll(critChance))
            {
                int critHit = critSkill / 4 + s.Attacker.Stats.LiveAgility / 10;
                s.ChanceToHitMod += critHit;
                s.Telemetry.CritStrikeMod = critHit;
                s.CritDmgMod = 50 + critSkill / 2;
                if (SvaReflectionCache.MaxDmgCrit)
                    s.MinDmgMod += 999;
                if ((s.TwoHandBonus > 0 && s.SkillId != (short)DFCareer.Skills.Archery) || s.SkillId == (short)DFCareer.Skills.BluntWeapon)
                    s.CritDmgMod /= 2;
            }
        }
        /// <summary>
        /// Computes SVA's career-scaled skill plus 2H/unarmed, forbidden-proficiency, and weapon-attribute hit/damage bonuses.
        /// </summary>
        internal static int ComputeAttackerSkillAndOffenseBonuses(
            DaggerfallEntity attacker,
            DaggerfallUnityItem weapon,
            DFCareer.Skills dfSkill,
            int rawSkill,
            bool useCareerMult,
            out int maxDmgDelta)
        {
            maxDmgDelta = 0;
            int careerScaledSkill = useCareerMult
                ? (int)(rawSkill * SvaDefenseAndSkillHelper.GetTrueCareerSkillMultiplier(attacker, dfSkill))
                : rawSkill;
            int twoHandOrH2hBonus = weapon != null
                ? (ItemEquipTable.GetItemHands(weapon) == ItemHands.Both ? 6 : 0)
                : Mathf.Clamp(attacker.Stats.LiveAgility / 5 - 10, 0, 10);
            int forbiddenProfBonus = CountForbiddenProficiencies(attacker) * 3;
            int wepAttrHitBonus = ComputeWeaponSkillAttributeBonuses(attacker, dfSkill, rawSkill, out maxDmgDelta);
            return careerScaledSkill + twoHandOrH2hBonus + forbiddenProfBonus + wepAttrHitBonus;
        }

        internal static int ComputeWeaponSkillAttributeBonuses(
            DaggerfallEntity attacker,
            DFCareer.Skills dfSkill,
            int rawSkill,
            out int maxDmgDelta)
        {
            maxDmgDelta = 0;
            switch (dfSkill)
            {
                case DFCareer.Skills.ShortBlade:
                case DFCareer.Skills.LongBlade:
                case DFCareer.Skills.Archery:
                    maxDmgDelta = Mathf.Clamp(attacker.Stats.LiveAgility / 10 - 5, 0, 5) + Mathf.Clamp(rawSkill / 10 - 5, 0, 5);
                    return Mathf.Clamp(attacker.Stats.LiveAgility / 5 - 10, -10, 10);
                case DFCareer.Skills.BluntWeapon:
                    maxDmgDelta = Mathf.Clamp(attacker.Stats.LiveStrength / 5 - 10, 0, 10) + Mathf.Clamp(rawSkill / 10 - 5, 0, 5);
                    return 0;
                case DFCareer.Skills.Axe:
                    maxDmgDelta = Mathf.Clamp(attacker.Stats.LiveStrength / 10 - 5, 0, 5);
                    return 5;
                default:
                    return 0;
            }
        }
        private static int CountForbiddenProficiencies(DaggerfallEntity e)
        {
            int count = 0;
            var f = e.Career.ForbiddenProficiencies;
            if (f.HasFlag(DFCareer.ProficiencyFlags.Axes)) count++;
            if (f.HasFlag(DFCareer.ProficiencyFlags.BluntWeapons)) count++;
            if (f.HasFlag(DFCareer.ProficiencyFlags.HandToHand)) count++;
            if (f.HasFlag(DFCareer.ProficiencyFlags.LongBlades)) count++;
            if (f.HasFlag(DFCareer.ProficiencyFlags.MissileWeapons)) count++;
            if (f.HasFlag(DFCareer.ProficiencyFlags.ShortBlades)) count++;
            return count;
        }
        private static bool IsUndeadOrWerebeast(DaggerfallEntity attacker, PlayerEntity player)
        {
            if (attacker == player && GameManager.Instance?.PlayerEffectManager != null)
                return GameManager.Instance.PlayerEffectManager.HasLycanthropy() || GameManager.Instance.PlayerEffectManager.HasVampirism();
            EnemyEntity enemy = attacker as EnemyEntity;
            return enemy != null && (enemy.GetEnemyGroup() == DFCareer.EnemyGroups.Undead ||
            enemy.CareerIndex == CAREER_IDX_LICH ||
            enemy.CareerIndex == CAREER_IDX_VAMPIRE_ANCIENT);
        }
    }
}
