using System;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallConnect.FallExe;

namespace CustomSkillFramework
{
    /// <summary>
    /// Executes the single-pass <c>SphincterVision Attacks!</c> (<c>SVA v2.9</c>) combat pipeline
    /// whenever a strike involves custom materials or neutralized placeholder career skills,
    /// preserving SVA's exact math, durability, <c>SkilledPoison</c>, and VCEH event semantics.
    /// </summary>
    internal static class SvaAttackPipeline
    {
        private struct SvaAttackState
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
            public int MinDmgMod;
            public int MaxDmgMod;
            public int ChanceToHitMod;
            public int BackstabChance;
            public int CritDmgMod;
            public int StruckBodyPart;
            public bool MaterialBlocked;
            public SvaDefenseAndSkillHelper.SvaArmorHitResult ArmorHit;
            public CustomMaterialDefenseResolver.PhysicalDefenseBreakdown CustomDef;
            public SvaCombatHudTelemetry.SvaTelemetryCapture Telemetry;
        }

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

        /// <summary>Single-pass SVA + CSF custom-involvement <c>CalculateAttackDamage</c> implementation.</summary>
        internal static int CalculateAttackDamage(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            bool isEnemyFacingAwayFromPlayer,
            int weaponAnimTime,
            DaggerfallUnityItem weapon)
        {
            if (attacker == null || target == null)
                return 0;

            var s = new SvaAttackState
            {
                Attacker = attacker,
                Target = target,
                Player = GameManager.Instance?.PlayerEntity,
                EnemyAttacker = attacker as EnemyEntity,
                Weapon = weapon,
                WeaponMat = weapon != null ? CustomMaterialRegistry.GetMaterialForItem(weapon) : null
            };

            InitializeAttackerAndWeapon(ref s, isEnemyFacingAwayFromPlayer);
            s.StruckBodyPart = RollStruckBodyPart();
            s.ArmorHit = SvaDefenseAndSkillHelper.EvaluateArmorAndShield(target, s.StruckBodyPart, s.Player);
            s.CustomDef = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(target, attacker, s.StruckBodyPart, s.Weapon);
            s.ChanceToHitMod += s.CustomDef.TotalToHitMod;

            int damage = 0;
            int unmodifiedDmg = 0;
            if (s.SkillId == (short)DFCareer.Skills.HandToHand)
                damage = ResolveHandToHandOrMonsterBranch(ref s);
            else if (s.Weapon != null)
                damage = ResolveWeaponBranch(ref s, weaponAnimTime, out unmodifiedDmg);

            damage = Mathf.Max(0, damage);
            ApplySvaEquipmentDurability(ref s, damage, unmodifiedDmg);
            ApplyRingOfNamiraIfEquipped(ref s, damage);
            damage = ApplyMinMetalToHitPenalty(ref s, damage);
            damage = ApplyPostMitigationArmorAndScaling(ref s, damage);

            if (s.Weapon != null && damage > 0 && !s.MaterialBlocked)
                EvaluateSvaAndMaterialPoison(ref s);

            s.Telemetry.StruckBodyPart = s.StruckBodyPart;
            s.Telemetry.DamageDealt = damage;
            s.Telemetry.SvaArmorAbsorption = s.ArmorHit.ArmorDmgMod;
            s.Telemetry.EffectiveAttackerSkill = s.Attacker == s.Player
                ? SvaDefenseAndSkillHelper.GetTrueSkillValue(s.Player, (DFCareer.Skills)s.SkillId)
                : s.AttackerLevelSkill;
            if (damage > 0)
                s.Telemetry.IsHit = true;

            if (s.Attacker == s.Player)
                SvaCombatHudTelemetry.RecordPlayerOutgoing(s.Player, s.Target, s.Weapon, s.WeaponMat, isEnemyFacingAwayFromPlayer, in s.Telemetry);
            else if (s.Target == s.Player)
                SvaCombatHudTelemetry.RecordPlayerIncoming(s.Attacker, s.Player, s.Weapon, s.WeaponMat, s.SkillId, in s.Telemetry);

            if (s.Target == s.Player && damage > 0)
                PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(s.Player, s.Attacker, s.Weapon, s.StruckBodyPart, damage);

            if (s.Attacker == s.Player && damage > 0 && s.Target?.EntityBehaviour != null)
                CombatAttributionTracker.RecordPlayerHitOnEnemy(s.Target.EntityBehaviour);

            BroadcastSingleVcehEvent(ref s, damage);
            return damage;
        }

        private static void InitializeAttackerAndWeapon(ref SvaAttackState s, bool isEnemyFacingAway)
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

            int h2hAgilBonus = 0;
            if (s.Weapon != null)
            {
                s.SkillId = s.Weapon.GetWeaponSkillIDAsShort();
                if (ItemEquipTable.GetItemHands(s.Weapon) == ItemHands.Both)
                    s.TwoHandBonus = 6;
            }
            else
            {
                s.SkillId = (short)DFCareer.Skills.HandToHand;
                h2hAgilBonus = Mathf.Clamp(s.Attacker.Stats.LiveAgility / 5 - 10, 0, 10);
            }

            DFCareer.Skills dfSkill = (DFCareer.Skills)s.SkillId;
            int rawSkill = s.Attacker == s.Player
                ? SvaDefenseAndSkillHelper.GetTrueSkillValue(s.Player, dfSkill)
                : s.AttackerLevelSkill;

            bool useCareerMult = s.Attacker == s.Player || s.EnemyAttacker?.EntityType == EntityTypes.EnemyClass;
            int effectiveSkill = useCareerMult
                ? (int)(rawSkill * SvaDefenseAndSkillHelper.GetTrueCareerSkillMultiplier(s.Attacker, dfSkill))
                : rawSkill;

            effectiveSkill += s.TwoHandBonus + h2hAgilBonus + CountForbiddenProficiencies(s.Attacker) * 3;
            ApplyWeaponSkillAttributeBonuses(ref s, rawSkill, ref effectiveSkill);
            s.ChanceToHitMod = effectiveSkill;

            if (s.Attacker == s.Player)
                ApplyPlayerOffenseModifiers(ref s, isEnemyFacingAway);

            if (useCareerMult || (s.EnemyAttacker != null && SvaReflectionCache.MonsterCriticals))
                EvaluateCriticalStrike(ref s);
        }

        private static void ApplyPlayerOffenseModifiers(ref SvaAttackState s, bool isEnemyFacingAway)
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

        private static void EvaluateCriticalStrike(ref SvaAttackState s)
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
        private static int ResolveWeaponBranch(ref SvaAttackState s, int weaponAnimTime, out int unmodifiedDmg)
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

            if (!EvaluateSuccessfulHit(ref s))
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
                DaggerfallUI.Instance.PopupMessage("Critical Strike!");
            return damage;
        }
        private static int RollWeaponBaseDamage(ref SvaAttackState s, int weaponAnimTime)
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
        private static int ApplySilverAndSprigganSpecials(ref SvaAttackState s, int dmg)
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
                if (enemyTarget.CareerIndex == 15 && s.SkillId != (short)DFCareer.Skills.BluntWeapon && !isSilver)
                {
                    s.Telemetry.IsSkeletonEdgedHalf = true;
                    dmg /= 2;
                    if (s.Attacker == s.Player && DaggerfallUI.Instance != null)
                        DaggerfallUI.Instance.PopupMessage("The weapon you are using is less effective against the Skeletal Warrior.");
                }
                if (isSilver && (enemyTarget.GetEnemyGroup() == DFCareer.EnemyGroups.Undead || enemyTarget.CareerIndex == 9 || enemyTarget.CareerIndex == 14))
                    dmg += 3;
                if (enemyTarget.CareerIndex == 2 && s.SkillId != (short)DFCareer.Skills.Axe)
                {
                    dmg /= 3;
                    if (s.Attacker == s.Player && DaggerfallUI.Instance != null)
                        DaggerfallUI.Instance.PopupMessage("The weapon you are using is less effective against the Spriggan.");
                }
                if (SvaReflectionCache.EnemyExpansion && enemyTarget.MobileEnemy.ID == 266 && s.SkillId != (short)DFCareer.Skills.BluntWeapon && !isSilver)
                    dmg /= 2;
            }
            return dmg;
        }
        private static int ResolveHandToHandOrMonsterBranch(ref SvaAttackState s)
        {
            bool isClassAttacker = s.Attacker == s.Player || s.EnemyAttacker?.EntityType == EntityTypes.EnemyClass;
            if (isClassAttacker)
            {
                if ((s.Attacker.Career.ForbiddenProficiencies & DFCareer.ProficiencyFlags.HandToHand) != 0 || !EvaluateSuccessfulHit(ref s))
                    return 0;
                int h2hSkill = s.Attacker == s.Player
                ? SvaDefenseAndSkillHelper.GetTrueSkillValue(s.Player, DFCareer.Skills.HandToHand)
                : s.AttackerLevelSkill;
                int minD = Mathf.Max(0, h2hSkill / 20 + 1 + s.MinDmgMod);
                int maxD = h2hSkill / 5 + 1 + FormulaHelper.DamageModifier(s.Attacker.Stats.LiveStrength) / 2 + s.MaxDmgMod;
                if (minD > maxD)
                    minD = maxD;
                int dmg = UnityEngine.Random.Range(minD, maxD + 1) + GetEnemyTypeBonus(s.Attacker, s.Target);
                dmg = ApplyBackstabMultiplier(dmg, s.BackstabChance, s.SkillId);
                return (int)Mathf.Floor(dmg * (s.CritDmgMod / 100 + 1));
            }
            if (s.EnemyAttacker == null)
                return 0;
            int total = 0;
            int reflexRoll = s.Player != null ? (50 - 10 * ((int)s.Player.Reflexes - 2)) : 50;
            for (int i = 0; i < 3; i++)
            {
                int minM = (i == 0 ? s.EnemyAttacker.MobileEnemy.MinDamage : (i == 1 ? s.EnemyAttacker.MobileEnemy.MinDamage2 : s.EnemyAttacker.MobileEnemy.MinDamage3)) + s.MinDmgMod;
                int maxM = (i == 0 ? s.EnemyAttacker.MobileEnemy.MaxDamage : (i == 1 ? s.EnemyAttacker.MobileEnemy.MaxDamage2 : s.EnemyAttacker.MobileEnemy.MaxDamage3)) + s.MaxDmgMod;
                if (DFRandom.rand() % 100 < reflexRoll && minM > 0 && EvaluateSuccessfulHit(ref s))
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
            return total;
        }
        private static bool EvaluateSuccessfulHit(ref SvaAttackState s)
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
            int skillsHit = SvaDefenseAndSkillHelper.EvaluateSkillsToHit(s.Target, s.Player, s.ArmorHit.ArmorTypeMod);
            int adjHit = SvaReflectionCache.AdjustmentsToHitDelegate != null
                ? SvaReflectionCache.AdjustmentsToHitDelegate(s.Attacker, s.Target)
                : FormulaHelper.CalculateAdjustmentsToHit(s.Attacker, s.Target);

            hitMod += adren + s.Attacker.ChanceToHitModifier + statsHit + skillsHit + adjHit;

            int clamped = Mathf.Clamp(hitMod, 3, 97);
            int roll = UnityEngine.Random.Range(1, 101);
            bool hit = roll <= clamped;
            s.Telemetry.HasHitRoll = true;
            s.Telemetry.TargetArmorMod = s.ArmorHit.ArmorToHitDelta;
            s.Telemetry.AdrenalineMod = adren;
            s.Telemetry.PreSwingPreAcChance = hitMod - s.ArmorHit.ArmorToHitDelta - s.Telemetry.SwingToHitMod -
                (s.Telemetry.WeaponVsTargetHitMod + s.CustomDef.TotalToHitMod + s.Telemetry.WeaponAdjHitDelta +
                 (s.BackstabChance > 0 ? s.BackstabChance : 0) + adren + s.Telemetry.CritStrikeMod);
            s.Telemetry.FinalClampedChance = clamped;
            s.Telemetry.RolledValue = roll;
            s.Telemetry.IsHit = hit;
            return hit;
        }
        private static void ApplySvaEquipmentDurability(ref SvaAttackState s, int damage, int unmodifiedDmg)
        {
            if (damage <= 0)
                return;
            if (s.Weapon != null)
                ApplySvaItemConditionLoss(s.Weapon, s.Attacker, unmodifiedDmg, s.Weapon);
            DaggerfallUnityItem shield = s.Target.ItemEquipTable.GetItem(EquipSlots.LeftHand);
            if (shield != null && SvaDefenseAndSkillHelper.ShieldProtectsBodyPart(shield, s.StruckBodyPart))
            {
                ApplySvaItemConditionLoss(shield, s.Target, damage, s.Weapon);
                return;
            }
            EquipSlots slot = DaggerfallUnityItem.GetEquipSlotForBodyPart((BodyParts)s.StruckBodyPart);
            DaggerfallUnityItem struckArmor = s.Target.ItemEquipTable.GetItem(slot);
            if (struckArmor != null)
                ApplySvaItemConditionLoss(struckArmor, s.Target, damage, s.Weapon);
        }
        private static void ApplySvaItemConditionLoss(DaggerfallUnityItem item, DaggerfallEntity owner, int damage, DaggerfallUnityItem attackingWeapon)
        {
            int loss = 0;
            if (item.ItemGroup == ItemGroups.Armor)
                loss = item.IsShield ? (damage * 4) : (damage * 2);
            else if (item.ItemGroup == ItemGroups.MensClothing || item.ItemGroup == ItemGroups.WomensClothing)
                loss = damage;
            else if (item.GetWeaponSkillIDAsShort() == (short)DFCareer.Skills.Archery)
                loss = 1;
            else
            {
                loss = damage / 10;
                if (item.GetWeaponSkillIDAsShort() == (short)DFCareer.Skills.ShortBlade)
                    loss = (int)(loss / 1.5f);
            }
            if (loss < 1 && Dice100.SuccessRoll(20))
                loss = 1;
            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat != null)
            {
                float mult = CustomMaterialMultiplierResolver.ResolvePhysicalConditionLossMultiplier(item, mat, attackingWeapon);
                loss = Mathf.RoundToInt(loss * mult);
            }
            if (loss <= 0)
                return;
            if (item.IsEnchanted && owner is PlayerEntity playerOwner)
                item.LowerCondition(loss, owner, playerOwner.Items);
            else
                item.LowerCondition(loss, owner);
            if (item.currentCondition <= 0 && owner is PlayerEntity brokenOwner)
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: brokenOwner);
        }
        private static void EvaluateSvaAndMaterialPoison(ref SvaAttackState s)
        {
            if (s.WeaponMat != null && !s.WeaponMat.AllowPoison && s.Weapon.poisonType != Poisons.None)
                s.Weapon.poisonType = Poisons.None;
            if (s.Weapon.poisonType != Poisons.None)
            {
                if (SvaReflectionCache.SkilledPoison)
                {
                    if (RollSkilledPoisonSuccess(ref s))
                    {
                        InflictPoisonViaSvaOrVanilla(s.Attacker, s.Target, s.Weapon.poisonType, false);
                        s.Weapon.poisonType = Poisons.None;
                        if (s.Attacker == s.Player && DaggerfallUI.Instance != null)
                            DaggerfallUI.Instance.PopupMessage("Successful poison strike!");
                    }
                    else if (Dice100.SuccessRoll(25))
                    {
                        s.Weapon.poisonType = Poisons.None;
                        if (s.Attacker == s.Player && DaggerfallUI.Instance != null)
                            DaggerfallUI.Instance.PopupMessage("Your weapon is no longer poisoned.");
                    }
                }
                else
                {
                    InflictPoisonViaSvaOrVanilla(s.Attacker, s.Target, s.Weapon.poisonType, false);
                    s.Weapon.poisonType = Poisons.None;
                    if (s.Attacker == s.Player && DaggerfallUI.Instance != null)
                        DaggerfallUI.Instance.PopupMessage("Successful poison strike!");
                }
            }
            if (s.WeaponMat != null)
                CustomMaterialHitEffects.HandleCustomMaterialWeaponHitEffects(s.Attacker, s.Target, s.WeaponMat);
        }
        private static bool RollSkilledPoisonSuccess(ref SvaAttackState s)
        {
            int bsSkill = s.Attacker == s.Player
            ? SvaDefenseAndSkillHelper.GetTrueSkillValue(s.Player, DFCareer.Skills.Backstabbing)
            : s.AttackerLevelSkill;
            bool isClass = s.Attacker == s.Player || s.EnemyAttacker?.EntityType == EntityTypes.EnemyClass;
            if (isClass)
                bsSkill = (int)(bsSkill * SvaDefenseAndSkillHelper.GetTrueCareerSkillMultiplier(s.Attacker, DFCareer.Skills.Backstabbing));
            int chance = 20 + bsSkill / 4;
            if (isClass)
                chance += CountForbiddenShieldBonus(s.Attacker);
            if (s.SkillId == (short)DFCareer.Skills.ShortBlade)
                chance *= 2;
            chance += s.Attacker.Stats.LiveAgility / 10 - 5 + s.Attacker.Stats.LiveLuck / 10 - 5;
            if ((s.TwoHandBonus > 0 && s.SkillId != (short)DFCareer.Skills.Archery) || s.SkillId == (short)DFCareer.Skills.BluntWeapon)
                chance /= 2;
            if (Dice100.SuccessRoll(chance))
            {
                if (s.Attacker == s.Player && Dice100.SuccessRoll(50))
                    s.Player.TallySkill(DFCareer.Skills.Backstabbing, 1);
                return true;
            }
            return false;
        }
        private static int ApplyMinMetalToHitPenalty(ref SvaAttackState s, int damage)
        {
            if (s.Weapon == null || damage <= 0)
                return damage;
            int weaponTier = s.WeaponMat != null ? (int)s.WeaponMat.EquivalentTier : s.Weapon.NativeMaterialValue;
            int requiredTier = (int)s.Target.MinMetalToHit;
            if (s.WeaponMat != null)
            {
                if (!CustomMaterialTargetResolver.CanMaterialHitTarget(s.WeaponMat, s.Target))
                {
                    s.MaterialBlocked = true;
                    if (s.Attacker == s.Player && DaggerfallUI.Instance != null)
                        DaggerfallUI.Instance.PopupMessage(TextManager.Instance.GetLocalizedText("materialIneffective"));
                    return 0;
                }
                if (requiredTier > weaponTier)
                {
                    s.Telemetry.TierBypassedByMaterial = true;
                    return damage;
                }
            }

            if (damage <= 1)
                return damage;

            if (requiredTier > weaponTier)
            {
                if (s.Attacker == s.Player && DaggerfallUI.Instance != null)
                    DaggerfallUI.Instance.PopupMessage(TextManager.Instance.GetLocalizedText("materialIneffective"));
                damage = Mathf.Max(0, damage / 2 - (requiredTier - weaponTier) * 3);
            }
            return damage;
        }
        private static int ApplyPostMitigationArmorAndScaling(ref SvaAttackState s, int damage)
        {
            if (damage > 0)
            {
                int armorMit = s.ArmorHit.ArmorDmgMod;
                if (s.SkillId == (short)DFCareer.Skills.BluntWeapon)
                    armorMit /= 4;
                armorMit += Mathf.Clamp(s.Target.Stats.LiveEndurance / 10 - 5, -5, 5);
                armorMit += s.CustomDef.TotalDamageReduction;
                damage -= armorMit;
                damage *= 1 - s.ArmorHit.ArmorTypeMod / 10;
                float wepTypeMult = CustomMaterialMultiplierResolver.ComputeDefenderWeaponTypeDamageMultiplier(s.Target, s.StruckBodyPart, s.Weapon);
                if (!Mathf.Approximately(wepTypeMult, 1.0f))
                    damage = Mathf.RoundToInt(damage * wepTypeMult);
                if (damage < 0)
                {
                    damage = 1;
                }
                else
                {
                    float globalMult = s.Attacker == s.Player ? SvaReflectionCache.PlayerDamage : SvaReflectionCache.EnemyDamage;
                    damage = (int)(damage * globalMult);
                }
            }
            if (SvaReflectionCache.AlwaysHit && !s.MaterialBlocked && damage < 1)
                damage = 1;
            return damage;
        }
        private static void ApplyRingOfNamiraIfEquipped(ref SvaAttackState s, int damage)
        {
            if (s.Target != s.Player || s.EnemyAttacker?.EntityBehaviour == null)
                return;
            DaggerfallUnityItem[] equip = s.Target.ItemEquipTable.EquipTable;
            if (equip == null || equip.Length < 6)
                return;
            bool hasNamira = SvaReflectionCache.IsRingOfNamiraDelegate != null
            ? (SvaReflectionCache.IsRingOfNamiraDelegate(equip[4]) || SvaReflectionCache.IsRingOfNamiraDelegate(equip[5]))
            : ((equip[4]?.ContainsEnchantment(EnchantmentTypes.SpecialArtifactEffect, 7) ?? false) ||
            (equip[5]?.ContainsEnchantment(EnchantmentTypes.SpecialArtifactEffect, 7) ?? false));
            if (hasNamira)
            {
                GameManager.Instance?.EntityEffectBroker?.GetEffectTemplate(RingOfNamiraEffect.EffectKey)
                ?.EnchantmentPayloadCallback(EnchantmentPayloadFlags.None, null, null, s.EnemyAttacker.EntityBehaviour, null, damage);
            }
        }
        private static void BroadcastSingleVcehEvent(ref SvaAttackState s, int damage)
        {
            if (CustomCombatEventHandlerCompat.HasTestSubscribersForSelfTest)
            {
                CustomCombatEventHandlerCompat.NotifyAttackDamageCalculated(s.Attacker, s.Target, s.Weapon, s.StruckBodyPart, damage);
                return;
            }
            if (CustomCombatEventHandlerCompat.IsTestSuiteIsolated)
                return;
            SvaReflectionCache.InvokeSvaAttackDamageCalculated(s.Attacker, s.Target, s.Weapon, s.StruckBodyPart, damage);
        }
        private static void ApplyWeaponSkillAttributeBonuses(ref SvaAttackState s, int rawSkill, ref int effectiveSkill)
        {
            switch (s.SkillId)
            {
                case 28:
                case 29:
                case 33:
                    effectiveSkill += Mathf.Clamp(s.Attacker.Stats.LiveAgility / 5 - 10, -10, 10);
                    s.MaxDmgMod += Mathf.Clamp(s.Attacker.Stats.LiveAgility / 10 - 5, 0, 5) + Mathf.Clamp(rawSkill / 10 - 5, 0, 5);
                    break;
                case 31:
                    s.MaxDmgMod += Mathf.Clamp(s.Attacker.Stats.LiveStrength / 5 - 10, 0, 10) + Mathf.Clamp(rawSkill / 10 - 5, 0, 5);
                    break;
                case 32:
                    effectiveSkill += 5;
                    s.MaxDmgMod += Mathf.Clamp(s.Attacker.Stats.LiveStrength / 10 - 5, 0, 5);
                    break;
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
        private static int CountForbiddenShieldBonus(DaggerfallEntity e)
        {
            int bonus = 0;
            var f = e.Career.ForbiddenShields;
            if (f.HasFlag(DFCareer.ShieldFlags.Buckler)) bonus += 1;
            if (f.HasFlag(DFCareer.ShieldFlags.RoundShield)) bonus += 2;
            if (f.HasFlag(DFCareer.ShieldFlags.KiteShield)) bonus += 3;
            if (f.HasFlag(DFCareer.ShieldFlags.TowerShield)) bonus += 4;
            return bonus;
        }
        private static int RollStruckBodyPart()
        => SvaReflectionCache.StruckBodyPartDelegate != null ? SvaReflectionCache.StruckBodyPartDelegate() : FormulaHelper.CalculateStruckBodyPart();
        private static int ApplyBackstabMultiplier(int dmg, int bsLevel, short skillId)
        {
            if (SvaReflectionCache.BackstabDamageDelegate != null)
                return SvaReflectionCache.BackstabDamageDelegate(dmg, bsLevel, skillId);
            if (bsLevel > 1 && Dice100.SuccessRoll(bsLevel))
                return skillId == 28 ? dmg * 3 : dmg * 2;
            return dmg;
        }
        private static int GetEnemyTypeBonus(DaggerfallEntity attacker, DaggerfallEntity target)
        => SvaReflectionCache.EnemyTypeBonusDelegate != null
        ? SvaReflectionCache.EnemyTypeBonusDelegate(attacker, target)
        : FormulaHelper.GetBonusOrPenaltyByEnemyType(attacker, target);
        private static void InflictPoisonViaSvaOrVanilla(DaggerfallEntity attacker, DaggerfallEntity target, Poisons poison, bool bypass)
        {
            if (SvaReflectionCache.InflictPoisonDelegate != null)
                SvaReflectionCache.InflictPoisonDelegate(attacker, target, poison, bypass);
            else
                FormulaHelper.InflictPoison(attacker, target, poison, bypass);
        }
        private static bool IsUndeadOrWerebeast(DaggerfallEntity attacker, PlayerEntity player)
        {
            if (attacker == player && GameManager.Instance?.PlayerEffectManager != null)
                return GameManager.Instance.PlayerEffectManager.HasLycanthropy() || GameManager.Instance.PlayerEffectManager.HasVampirism();
            EnemyEntity enemy = attacker as EnemyEntity;
            return enemy != null && (enemy.GetEnemyGroup() == DFCareer.EnemyGroups.Undead || enemy.CareerIndex == 9 || enemy.CareerIndex == 14);
        }
    }
}
