using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Orchestrates the direct-pipe <c>PhysicalCombatAndArmorOverhaul</c> (<c>PCAO v1.44</c>)
    /// combat pipeline whenever a strike involves custom materials, active HUD telemetry, or
    /// neutralized placeholder career skills—delegating non-material math directly to PCAO's
    /// own helper methods while substituting CSF custom-material stats at the 5 material points.
    /// </summary>
    internal static class PcaoAttackPipeline
    {
        private struct PcaoAttackContext
        {
            public DaggerfallEntity Attacker;
            public DaggerfallEntity Target;
            public PlayerEntity Player;
            public EnemyEntity EnemyAttacker;
            public EnemyEntity EnemyTarget;
            public DaggerfallUnityItem Weapon;
            public CustomMaterialDefinition WeaponMat;
            public short SkillId;
            public bool BluntWeapon;
            public int DamageMod;
            public int ChanceToHitMod;
            public int BackstabChance;
            public float CritDamageMult;
            public float SoftMatDamageMult;
            public int StruckBodyPart;
            public PcaoCombatHudTelemetry.PcaoTelemetryCapture Telemetry;
        }

        /// <summary>Computes PCAO's weapon material hit bonus (<c>DamageModifier * 2 + 2</c> or <c>SvaToHitModifier</c>).</summary>
        internal static int ComputePcaoWeaponMaterialToHit(DaggerfallUnityItem weapon, CustomMaterialDefinition weaponMat)
        {
            if (weapon == null)
                return 0;
            if (weaponMat != null)
                return weaponMat.SvaToHitModifier ?? (weaponMat.DamageModifier * 2 + 2);
            return PcaoReflectionCache.WeaponToHitDelegate != null
                ? PcaoReflectionCache.WeaponToHitDelegate(weapon)
                : (weapon.GetWeaponMaterialModifier() * 2 + 2);
        }

        /// <summary>Single-pass PCAO + CSF custom-involvement <c>CalculateAttackDamage</c> implementation.</summary>
        internal static int CalculateAttackDamage(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            bool isEnemyFacingAwayFromPlayer,
            int weaponAnimTime,
            DaggerfallUnityItem weapon)
        {
            if (attacker == null || target == null)
                return 0;

            var ctx = new PcaoAttackContext
            {
                Attacker = attacker,
                Target = target,
                Player = GameManager.Instance?.PlayerEntity,
                EnemyAttacker = attacker as EnemyEntity,
                EnemyTarget = target as EnemyEntity,
                Weapon = weapon,
                WeaponMat = weapon != null ? CustomMaterialRegistry.GetMaterialForItem(weapon) : null,
                CritDamageMult = 1f,
                SoftMatDamageMult = 1f
            };

            if (!InitializeWeaponAndSkillTerms(ref ctx, isEnemyFacingAwayFromPlayer))
                return 0;

            ctx.StruckBodyPart = PcaoReflectionCache.StruckBodyPartDelegate != null
                ? PcaoReflectionCache.StruckBodyPartDelegate()
                : FormulaHelper.CalculateStruckBodyPart();

            bool isUnarmed = ctx.SkillId == (short)DFCareer.Skills.HandToHand;
            int damage = isUnarmed
                ? EvaluateHandToHandOrMonsterBranch(ref ctx, out isUnarmed)
                : EvaluateWeaponBranch(ref ctx, weaponAnimTime);

            damage = FinalizeDamageAndMitigation(ref ctx, damage, isUnarmed);
            RecordTelemetryAndEvents(in ctx, isEnemyFacingAwayFromPlayer, damage);
            return damage;
        }
        private static bool InitializeWeaponAndSkillTerms(ref PcaoAttackContext ctx, bool isEnemyFacingAwayFromPlayer)
        {
            if (ctx.EnemyAttacker != null && ctx.Weapon != null)
            {
                int wepAvg = (ctx.Weapon.GetBaseDamageMin() + ctx.Weapon.GetBaseDamageMax()) / 2;
                if ((ctx.EnemyAttacker.MobileEnemy.MinDamage + ctx.EnemyAttacker.MobileEnemy.MaxDamage) / 2 > wepAvg)
                {
                    ctx.Weapon = null;
                    ctx.WeaponMat = null;
                }
            }

            if (ctx.Weapon != null)
            {
                bool hasExplicitCanHitList = ctx.WeaponMat != null && ctx.WeaponMat.CanHitTargets != null && ctx.WeaponMat.CanHitTargets.Count > 0;
                bool explicitCanHit = hasExplicitCanHitList && CustomMaterialTargetResolver.CanMaterialHitTarget(ctx.WeaponMat, ctx.Target);
                if (hasExplicitCanHitList && !explicitCanHit)
                {
                    if (ctx.Attacker == ctx.Player && DaggerfallUI.Instance != null)
                        DaggerfallUI.Instance.PopupMessage(TextManager.Instance.GetLocalizedText(ModCompatKeys.SVA_LOCALIZED_MATERIAL_INEFFECTIVE));
                    return false;
                }

                int wepTier = ctx.WeaponMat != null ? (int)ctx.WeaponMat.EquivalentTier : ctx.Weapon.NativeMaterialValue;
                int reqTier = (int)ctx.Target.MinMetalToHit;
                if (!explicitCanHit && reqTier > wepTier)
                {
                    if (!PcaoReflectionCache.SoftMatRequireModule)
                    {
                        if (ctx.Attacker == ctx.Player && DaggerfallUI.Instance != null)
                            DaggerfallUI.Instance.PopupMessage(TextManager.Instance.GetLocalizedText(ModCompatKeys.SVA_LOCALIZED_MATERIAL_INEFFECTIVE));
                        return false;
                    }
                    ctx.SoftMatDamageMult = (Mathf.Min((reqTier - wepTier) * 0.2f, 0.9f) - 1f) * -1f;
                }
                else if (ctx.WeaponMat != null && (explicitCanHit || reqTier > ctx.Weapon.NativeMaterialValue))
                {
                    ctx.Telemetry.TierBypassedByMaterial = true;
                }

                ctx.SkillId = ctx.Weapon.GetWeaponSkillIDAsShort();
                ctx.BluntWeapon = ctx.SkillId == (short)DFCareer.Skills.BluntWeapon;
            }
            else
            {
                ctx.SkillId = (short)DFCareer.Skills.HandToHand;
            }

            int rawSkill = ctx.Attacker == ctx.Player
                ? SvaDefenseAndSkillHelper.GetTrueSkillValue(ctx.Player, (DFCareer.Skills)ctx.SkillId)
                : ctx.Attacker.Skills.GetLiveSkillValue(ctx.SkillId);
            ctx.Telemetry.EffectiveAttackerSkill = rawSkill;
            ctx.ChanceToHitMod = ctx.Attacker == ctx.Player ? Mathf.CeilToInt(rawSkill * 1.5f) : rawSkill;

            if (PcaoReflectionCache.CritStrikeModule)
            {
                bool crit = PcaoReflectionCache.CriticalStrikeHandlerDelegate != null
                    ? PcaoReflectionCache.CriticalStrikeHandlerDelegate(ctx.Attacker)
                    : FormulaHelper.CalculateSuccessfulHit(ctx.Attacker, ctx.Target, 0, 0) && false;
                if (crit)
                {
                    int csVal = ctx.Attacker == ctx.Player
                        ? SvaDefenseAndSkillHelper.GetTrueSkillValue(ctx.Player, DFCareer.Skills.CriticalStrike)
                        : ctx.Attacker.Skills.GetLiveSkillValue(DFCareer.Skills.CriticalStrike);
                    ctx.CritDamageMult = (csVal / 5) * (ctx.Attacker == ctx.Player ? 0.05f : 0.025f) + 1f;
                    int csHit = csVal / (ctx.Attacker == ctx.Player ? 4 : 10);
                    ctx.ChanceToHitMod += csHit;
                    ctx.Telemetry.CritStrikeMod = csHit;
                    ctx.Telemetry.CritStrikeRolled = true;
                }
            }

            if (ctx.Attacker == ctx.Player)
            {
                FPSWeapon screenWep = GameManager.Instance?.WeaponManager?.ScreenWeapon;
                FormulaHelper.ToHitAndDamageMods swing = FormulaHelper.CalculateSwingModifiers(screenWep);
                ctx.DamageMod += swing.damageMod;
                ctx.ChanceToHitMod += swing.toHitMod;
                ctx.Telemetry.SwingDirection = screenWep != null ? MaterialHitChanceEvaluator.GetCachedWeaponStateName(screenWep.WeaponState) : "None";
                ctx.Telemetry.SwingToHitMod = swing.toHitMod;
                ctx.Telemetry.SwingDamageMod = swing.damageMod;

                FormulaHelper.ToHitAndDamageMods prof = FormulaHelper.CalculateProficiencyModifiers(ctx.Attacker, ctx.Weapon);
                FormulaHelper.ToHitAndDamageMods race = FormulaHelper.CalculateRacialModifiers(ctx.Attacker, ctx.Weapon, ctx.Player);
                ctx.DamageMod += prof.damageMod + race.damageMod;
                ctx.ChanceToHitMod += prof.toHitMod + race.toHitMod;
                ctx.Telemetry.ProfAndRaceDamageMod = prof.damageMod + race.damageMod;

                ctx.BackstabChance = PcaoReflectionCache.BackstabChanceDelegate != null
                    ? PcaoReflectionCache.BackstabChanceDelegate(ctx.Player, null, isEnemyFacingAwayFromPlayer)
                    : FormulaHelper.CalculateBackstabChance(ctx.Player, null, isEnemyFacingAwayFromPlayer);
                ctx.ChanceToHitMod += ctx.BackstabChance;
            }
            return true;
        }
        private static int EvaluateHandToHandOrMonsterBranch(ref PcaoAttackContext ctx, out bool isUnarmed)
        {
            isUnarmed = true;
            if (ctx.Attacker == ctx.Player || ctx.EnemyAttacker?.EntityType == EntityTypes.EnemyClass)
            {
                if (!RollPcaoSuccessfulHit(ref ctx, 0))
                    return 0;

                int dmg = ctx.Attacker == ctx.Player
                    ? UnityEngine.Random.Range(
                        FormulaHelper.CalculateHandToHandMinDamage(ctx.Telemetry.EffectiveAttackerSkill),
                        FormulaHelper.CalculateHandToHandMaxDamage(ctx.Telemetry.EffectiveAttackerSkill) + 1)
                      + ctx.DamageMod + FormulaHelper.DamageModifier(ctx.Attacker.Stats.LiveStrength)
                    : ctx.DamageMod;
                if (dmg >= 1)
                    dmg += InvokeEnemyTypeBonus(ctx.Attacker, ctx.Target);
                return ApplyBackstabDamage(ref ctx, Mathf.Max(0, dmg));
            }

            if (ctx.EnemyAttacker == null)
                return 0;

            if (PcaoReflectionCache.SpecialWeaponMonstersDelegate != null && PcaoReflectionCache.SpecialWeaponMonstersDelegate(ctx.Attacker))
            {
                isUnarmed = false;
                ctx.Weapon = PcaoReflectionCache.MonsterWeaponAssignDelegate?.Invoke(ctx.Attacker);
                if (ctx.Weapon != null)
                {
                    ctx.WeaponMat = CustomMaterialRegistry.GetMaterialForItem(ctx.Weapon);
                    ctx.SkillId = ctx.Weapon.GetWeaponSkillIDAsShort();
                    ctx.BluntWeapon = ctx.SkillId == (short)DFCareer.Skills.BluntWeapon;
                }
            }

            int total = 0;
            for (int i = 0; i < 3; i++)
            {
                int min = i == 0 ? ctx.EnemyAttacker.MobileEnemy.MinDamage : (i == 1 ? ctx.EnemyAttacker.MobileEnemy.MinDamage2 : ctx.EnemyAttacker.MobileEnemy.MinDamage3);
                int max = i == 0 ? ctx.EnemyAttacker.MobileEnemy.MaxDamage : (i == 1 ? ctx.EnemyAttacker.MobileEnemy.MaxDamage2 : ctx.EnemyAttacker.MobileEnemy.MaxDamage3);
                int reflexRoll = 50 - 10 * (int)((ctx.Player?.Reflexes ?? PlayerReflexes.Average) - 2);
                if (DFRandom.rand() % 100 < reflexRoll && min > 0 && RollPcaoSuccessfulHit(ref ctx, 0))
                {
                    int swingDmg = UnityEngine.Random.Range(min, max + 1);
                    if (swingDmg > 0)
                        FormulaHelper.OnMonsterHit(ctx.EnemyAttacker, ctx.Target, swingDmg);
                    total += swingDmg;
                }
            }
            if (total >= 1)
                total += InvokeEnemyTypeBonus(ctx.Attacker, ctx.Target);
            return Mathf.Max(0, total);
        }

        private static int EvaluateWeaponBranch(ref PcaoAttackContext ctx, int weaponAnimTime)
        {
            int wepToHit = ComputePcaoWeaponMaterialToHit(ctx.Weapon, ctx.WeaponMat);
            int vsTargetHit = ctx.WeaponMat != null
                ? CustomMaterialTargetResolver.ResolveTargetDictionaryValue(ctx.WeaponMat.ToHitVsTarget, ctx.Target)
                : 0;
            ctx.Telemetry.WeaponVsTargetHitMod = vsTargetHit;
            int preAdjChance = ctx.ChanceToHitMod + wepToHit + vsTargetHit;

            int postAdjChance = FormulaHelper.AdjustWeaponHitChanceMod(ctx.Attacker, ctx.Target, preAdjChance, weaponAnimTime, ctx.Weapon);
            ctx.Telemetry.WeaponAdjHitDelta = postAdjChance - preAdjChance;
            if (ctx.Telemetry.WeaponAdjHitDelta != 0)
                ctx.Telemetry.WeaponAdjHitProvider = CombatFormulaPanelRenderer.GetFormulaOverrideProviderTitle(FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD);

            if (!RollPcaoSuccessfulHit(ref ctx, postAdjChance - ctx.ChanceToHitMod))
                return 0;

            int dmg = UnityEngine.Random.Range(ctx.Weapon.GetBaseDamageMin(), ctx.Weapon.GetBaseDamageMax() + 1) + ctx.DamageMod;
            bool isSilver = ctx.WeaponMat != null
                ? SvaDefenseAndSkillHelper.HasSilverTagOrTier(ctx.WeaponMat)
                : ctx.Weapon.NativeMaterialValue == (int)WeaponMaterialTypes.Silver;

            if (ctx.EnemyTarget != null)
            {
                int career = ctx.EnemyTarget.CareerIndex;
                if (career == 15)
                {
                    if ((ctx.Weapon.flags & 0x10) == 0)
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
                else if (isSilver && (ctx.EnemyTarget.GetEnemyGroup() == DFCareer.EnemyGroups.Undead || career == 9))
                {
                    dmg *= 2;
                    ctx.Telemetry.IsSkeletonSilverDouble = true;
                }
            }

            int strBonus = FormulaHelper.DamageModifier(ctx.Attacker.Stats.LiveStrength);
            if (ItemEquipTable.GetItemHands(ctx.Weapon) == ItemHands.Both && ctx.Weapon.TemplateIndex != 129 && ctx.Weapon.TemplateIndex != 130)
                strBonus *= 2;
            dmg += strBonus + (ctx.WeaponMat != null ? ctx.WeaponMat.DamageModifier : ctx.Weapon.GetWeaponMaterialModifier());
            if (ctx.WeaponMat != null)
                dmg += CustomMaterialTargetResolver.ResolveTargetDictionaryValue(ctx.WeaponMat.DamageVsTarget, ctx.Target);

            if (dmg < 1)
                dmg = 0;
            if (dmg >= 1)
                dmg += InvokeEnemyTypeBonus(ctx.Attacker, ctx.Target);

            if (ctx.WeaponMat != null && dmg > 0)
            {
                float targetMult = CustomMaterialMultiplierResolver.ResolveTargetDamageMultiplier(ctx.WeaponMat, ctx.Target);
                if (!Mathf.Approximately(targetMult, 1f))
                    dmg = Mathf.Max(0, Mathf.RoundToInt(dmg * targetMult));
            }

            int postWepAdj = FormulaHelper.AdjustWeaponAttackDamage(ctx.Attacker, ctx.Target, dmg, weaponAnimTime, ctx.Weapon);
            ctx.Telemetry.ExternalDamageDelta = postWepAdj - dmg;
            if (ctx.Telemetry.ExternalDamageDelta != 0)
            {
                ctx.Telemetry.ExternalDamageProvider = !string.IsNullOrEmpty(CustomMaterialCombatHooks.chainedAdjustWeaponAttackDamageProviderTitle)
                    ? CustomMaterialCombatHooks.chainedAdjustWeaponAttackDamageProviderTitle
                    : CombatFormulaPanelRenderer.GetFormulaOverrideProviderTitle(FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE);
            }

            return ApplyBackstabDamage(ref ctx, Mathf.Max(0, postWepAdj));
        }
        private static bool RollPcaoSuccessfulHit(ref PcaoAttackContext ctx, int extraWeaponHitMod)
        {
            int armorToHit = PcaoReflectionCache.ArmorToHitDelegate != null
                ? PcaoReflectionCache.ArmorToHitDelegate(ctx.Target, ctx.StruckBodyPart)
                : FormulaHelper.CalculateArmorToHit(ctx.Target, ctx.StruckBodyPart);
            int customDefHit = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(
                ctx.Target, ctx.Attacker, ctx.StruckBodyPart, ctx.Weapon);
            int adrenaline = PcaoReflectionCache.AdrenalineToHitDelegate != null
                ? PcaoReflectionCache.AdrenalineToHitDelegate(ctx.Attacker, ctx.Target)
                : FormulaHelper.CalculateAdrenalineRushToHit(ctx.Attacker, ctx.Target);
            int statDiffs = PcaoReflectionCache.StatDiffsToHitDelegate != null
                ? PcaoReflectionCache.StatDiffsToHitDelegate(ctx.Attacker, ctx.Target)
                : ((ctx.Attacker.Stats.LiveLuck - ctx.Target.Stats.LiveLuck) / 10
                   + (ctx.Attacker.Stats.LiveAgility - ctx.Target.Stats.LiveAgility) / 4
                   + (ctx.Attacker.Stats.LiveSpeed - ctx.Target.Stats.LiveSpeed) / 8
                   - (int)Mathf.Round((ctx.Target.Stats.LiveLuck - 50) / 10f));
            int skillsDiff = PcaoReflectionCache.SkillsToHitDelegate != null
                ? PcaoReflectionCache.SkillsToHitDelegate(ctx.Attacker, ctx.Target)
                : -(ctx.Target.Skills.GetLiveSkillValue(DFCareer.Skills.Dodging) / 2);
            int adjustments = PcaoReflectionCache.AdjustmentsToHitDelegate != null
                ? PcaoReflectionCache.AdjustmentsToHitDelegate(ctx.Attacker, ctx.Target)
                : ((ctx.Target as EnemyEntity)?.EntityType == EntityTypes.EnemyMonster ? 0 : -50);

            int preArmorBase = ctx.ChanceToHitMod + extraWeaponHitMod + adrenaline + ctx.Attacker.ChanceToHitModifier + statDiffs + skillsDiff + adjustments;
            int rawChance = preArmorBase + armorToHit + customDefHit;
            int clamped = Mathf.Clamp(rawChance, 3, 97);
            int roll = UnityEngine.Random.Range(1, 101);
            bool hit = roll <= clamped;

            ctx.Telemetry.PreSwingPreAcChance = preArmorBase - ctx.Telemetry.SwingToHitMod - ctx.Telemetry.WeaponAdjHitDelta;
            ctx.Telemetry.TargetArmorMod = armorToHit;
            ctx.Telemetry.AdrenalineMod = adrenaline;
            ctx.Telemetry.FinalClampedChance = clamped;
            ctx.Telemetry.RolledValue = roll;
            ctx.Telemetry.IsHit = hit;
            return hit;
        }

        private static int FinalizeDamageAndMitigation(ref PcaoAttackContext ctx, int damage, bool isUnarmed)
        {
            damage = Mathf.Max(0, damage);
            if (ctx.CritDamageMult > 1f)
                damage = (int)Mathf.Round(damage * ctx.CritDamageMult);

            float preSoftDmg = damage;
            damage = (int)Mathf.Round(damage * ctx.SoftMatDamageMult);
            if (PcaoReflectionCache.SoftMatRequireModule && ctx.Attacker == ctx.Player && preSoftDmg > 0f && damage / preSoftDmg <= 0.45f)
                DaggerfallUI.AddHUDText(ModCompatKeys.PCAO_HUD_WEP_NOT_EFFECTIVE, 1f);

            float natRes = PcaoDefenseAndArmorHelper.ComputeNaturalDamageResist(ctx.Target);
            bool shieldBlocked = PcaoDefenseAndArmorHelper.EvaluateShieldBlock(ctx.Target, ctx.StruckBodyPart, natRes);
            PcaoReflectionCache.SetShieldBlockSuccess(shieldBlocked);

            if (PcaoReflectionCache.CondBasedEffectModule && ctx.Attacker == ctx.Player && ctx.Weapon != null)
            {
                if (PcaoReflectionCache.AlterDamageWepCondDelegate != null)
                {
                    damage = PcaoReflectionCache.AlterDamageWepCondDelegate(damage, ctx.BluntWeapon, ctx.Weapon);
                }
                else
                {
                    int condPct = ctx.Weapon.ConditionPercentage;
                    float mult = condPct >= 92 ? 1.30f : (condPct >= 40 ? 1.00f : (condPct >= 15 ? 0.75f : (condPct >= 5 ? 0.50f : 0.25f)));
                    damage = Mathf.Max(1, Mathf.RoundToInt(damage * mult));
                }
            }

            if (damage >= 1)
            {
                damage = NoticeBoardsCompat.ApplyPreArmorEliteBossDamage(
                    ctx.Attacker, damage, ref ctx.Telemetry.ExternalDamageDelta, ref ctx.Telemetry.ExternalDamageProvider);

                PcaoDefenseAndArmorHelper.ApplyEquipmentWear(ctx.Attacker, ctx.Target, damage, ctx.Weapon, ctx.StruckBodyPart, shieldBlocked);
                int preMitDmg = damage;
                damage = PcaoDefenseAndArmorHelper.ApplyArmorAndCustomMitigation(
                    ctx.Attacker, ctx.Target, ctx.Weapon, ctx.StruckBodyPart, damage, isUnarmed, ctx.BluntWeapon, shieldBlocked, natRes);
                ctx.Telemetry.PostArmorMitigationDelta = Mathf.Max(0, preMitDmg - damage);
                PcaoAttackPostProcessor.ApplyRingOfNamiraIfEquipped(ctx.Target, ctx.EnemyAttacker, damage);
            }

            PcaoAttackPostProcessor.EvaluateWeaponPoisonAndOnHitEffects(ctx.Attacker, ctx.Target, ctx.Weapon, ctx.WeaponMat, damage);
            return Mathf.Max(0, damage);
        }

        private static int ApplyBackstabDamage(ref PcaoAttackContext ctx, int damage)
        {
            if (ctx.BackstabChance > 1)
            {
                int postBs = PcaoReflectionCache.BackstabDamageDelegate != null
                    ? PcaoReflectionCache.BackstabDamageDelegate(damage, ctx.BackstabChance)
                    : FormulaHelper.CalculateBackstabDamage(damage, ctx.BackstabChance);
                if (postBs > damage)
                    ctx.Telemetry.BackstabTriggered = true;
                return postBs;
            }
            return damage;
        }

        private static int InvokeEnemyTypeBonus(DaggerfallEntity attacker, DaggerfallEntity target)
        {
            return PcaoReflectionCache.EnemyTypeBonusDelegate != null
                ? PcaoReflectionCache.EnemyTypeBonusDelegate(attacker, target)
                : FormulaHelper.GetBonusOrPenaltyByEnemyType(attacker, target);
        }

        private static void RecordTelemetryAndEvents(in PcaoAttackContext ctx, bool isEnemyFacingAwayFromPlayer, int damage)
        {
            PcaoCombatHudTelemetry.PcaoTelemetryCapture cap = ctx.Telemetry;
            cap.StruckBodyPart = ctx.StruckBodyPart;
            cap.DamageDealt = damage;
            if (damage > 0)
                cap.IsHit = true;

            if (ctx.Attacker == ctx.Player)
                PcaoCombatHudTelemetry.RecordPlayerOutgoing(ctx.Player, ctx.Target, ctx.Weapon, ctx.WeaponMat, isEnemyFacingAwayFromPlayer, in cap);
            else if (ctx.Target == ctx.Player)
                PcaoCombatHudTelemetry.RecordPlayerIncoming(ctx.Attacker, ctx.Player, ctx.Weapon, ctx.WeaponMat, ctx.SkillId, in cap);

            PcaoAttackPostProcessor.BroadcastCombatEvents(ctx.Attacker, ctx.Target, ctx.Weapon, ctx.StruckBodyPart, damage);
        }
    }
}

