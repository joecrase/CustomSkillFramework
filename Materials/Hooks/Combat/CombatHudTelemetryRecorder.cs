using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Centralizes outgoing and incoming Combat HUD snapshot construction for player and NPC
    /// weapon, hand-to-hand, monster natural multi-attack, and ineffective-material strikes.
    /// </summary>
    /// <seealso cref="CustomMaterialCombatHooks"/>
    /// <seealso cref="MaterialHitChanceEvaluator"/>
    internal static class CombatHudTelemetryRecorder
    {
        internal const string LABEL_UNARMED_HAND_TO_HAND = "Unarmed (Hand-to-Hand)";
        internal const string LABEL_DEFAULT_TARGET = "Target";
        internal const string LABEL_DEFAULT_ENEMY = "Enemy";

        /// <summary>
        /// Determines whether DFU's backstab multiplier (<c>3x</c>) triggered on a positive hit.
        /// </summary>
        internal static bool WasBackstabTriggered(int backstabChance, int preBackstabDamage, int postBackstabDamage)
        {
            return backstabChance > 1 && preBackstabDamage > 0 && postBackstabDamage >= preBackstabDamage * 3;
        }

        /// <summary>
        /// Resolves the external weapon damage provider title when
        /// <see cref="CustomMaterialCombatHooks.LastExternalWeaponDamageDelta"/> is non-zero.
        /// </summary>
        internal static string ResolveExternalDamageProviderTitle()
        {
            if (CustomMaterialCombatHooks.LastExternalWeaponDamageDelta == 0)
                return null;

            return CustomMaterialCombatHooks.chainedAdjustWeaponAttackDamageProviderTitle ??
                   CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE);
        }

        /// <summary>
        /// Builds the initial <see cref="LastPlayerAttackSnapshot"/> from <paramref name="ctx"/> and
        /// the evaluated player hit-chance roll terms.
        /// </summary>
        internal static LastPlayerAttackSnapshot CreatePlayerAttackSnapshot(
            in HitEvaluationContext ctx,
            int armorMod,
            int preSwingPreAcChance,
            int adrenalineMod,
            bool critRolled,
            int critMod,
            int finalChance,
            int roll,
            bool isHit,
            bool delegatedToExternal)
        {
            return new LastPlayerAttackSnapshot
            {
                HasAttack = true,
                TargetName = (ctx.Target as EnemyEntity)?.Name ?? ctx.Target.Name ?? LABEL_DEFAULT_TARGET,
                SwingDirection = ctx.SwingDirection,
                SwingToHitMod = ctx.SwingToHitMod,
                BodyPart = ctx.StruckBodyPart,
                PreSwingPreAcChance = preSwingPreAcChance,
                TargetArmorMod = armorMod,
                ArmorFormulaProvider = CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.CALCULATE_ARMOR_TO_HIT),
                MaterialTargetToHitMod = ctx.WeaponVsTargetHitMod + ctx.DefBreakdown.TotalToHitMod,
                WeaponVsTargetHitMod = ctx.WeaponVsTargetHitMod,
                WeaponMatSource = ctx.WeaponMatSource,
                DefenderEvadeHitMod = ctx.DefBreakdown.TotalToHitMod,
                DefenderTargetEvadeHitMod = ctx.DefBreakdown.TargetToHitMod,
                DefenderWeaponTypeEvadeHitMod = ctx.DefBreakdown.WeaponTypeToHitMod,
                DefenderWeaponMatEvadeHitMod = ctx.DefBreakdown.WeaponMaterialToHitMod,
                DefenderArmorSource = ctx.DefBreakdown.ContributingMaterials,
                WeaponAdjHitDelta = ctx.WeaponAdjHitDelta,
                WeaponAdjHitProvider = ctx.WeaponAdjHitProvider,
                SuccessfulHitProvider = delegatedToExternal ? CustomMaterialCombatHooks.chainedSuccessfulHitProviderTitle : null,
                BackstabMod = ctx.BackstabMod,
                AdrenalineMod = adrenalineMod,
                CritStrikeRolled = critRolled,
                CritStrikeMod = critMod,
                FinalClampedChance = finalChance,
                RolledValue = roll,
                IsHit = isHit,
                DamageDealt = 0
            };
        }

        /// <summary>
        /// Records an incoming HUD snapshot when an NPC hit roll is evaluated against <paramref name="player"/>.
        /// </summary>
        internal static void RecordNpcHitRollSnapshot(
            in HitEvaluationContext ctx,
            PlayerEntity player,
            int npcArmorMod,
            int npcAdrenalineMod,
            int npcEnchantMod,
            int npcAdjustmentsMod,
            int npcRawUnclamped,
            int npcFinalChance,
            int npcRoll,
            bool npcIsHit,
            bool npcDelegated)
        {
            var enemyHitSnap = new LastEnemyAttackSnapshot
            {
                HasAttack = true,
                IsIneffectiveMaterial = false,
                AttackerName = (ctx.Attacker as EnemyEntity)?.Name ?? ctx.Attacker.Name ?? LABEL_DEFAULT_ENEMY,
                BodyPart = ctx.StruckBodyPart,
                PreAcHitChance = npcRawUnclamped - npcArmorMod,
                AttackerSkillValue = ctx.ChanceToHitMod,
                AttackerEnchantHitMod = npcEnchantMod,
                AgiDiffHitMod = (ctx.Attacker.Stats.LiveAgility - player.Stats.LiveAgility) / 10,
                LuckDiffHitMod = (ctx.Attacker.Stats.LiveLuck - player.Stats.LiveLuck) / 10,
                PlayerDodgeHitMod = -(player.Skills.GetLiveSkillValue(DFCareer.Skills.Dodging) / 4),
                BaseAdjustmentHitMod = npcAdjustmentsMod,
                AdrenalineHitMod = npcAdrenalineMod,
                PlayerArmorRollMod = npcArmorMod,
                ArmorFormulaProvider = CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.CALCULATE_ARMOR_TO_HIT),
                PlayerAvoidHitBioMod = player.BiographyAvoidHitMod,
                WeaponAdjHitDelta = ctx.WeaponAdjHitDelta,
                WeaponAdjHitProvider = ctx.WeaponAdjHitProvider,
                SuccessfulHitProvider = npcDelegated ? CustomMaterialCombatHooks.chainedSuccessfulHitProviderTitle : null,
                FinalClampedChance = npcFinalChance,
                RolledValue = npcRoll,
                IsHit = npcIsHit
            };
            CombatIncomingHudOverlay.RecordLastEnemyAttack(enemyHitSnap);
        }

        /// <summary>
        /// Records an ineffective-material blocked strike on the outgoing or incoming Combat HUD.
        /// </summary>
        internal static void RecordIneffectiveMaterialAttack(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            DaggerfallUnityItem weapon,
            CustomMaterialDefinition weaponMat,
            PlayerEntity player)
        {
            if (attacker == player && CombatToHitHudOverlay.IsOutgoingVisible)
            {
                CombatToHitHudOverlay.RecordLastPlayerAttack(new LastPlayerAttackSnapshot
                {
                    HasAttack = true,
                    IsIneffectiveMaterial = true,
                    RequiredMaterialTier = target.MinMetalToHit.ToString(),
                    TargetName = (target as EnemyEntity)?.Name ?? target.Name ?? LABEL_DEFAULT_TARGET,
                    WeaponName = weapon.shortName,
                    IsHit = false,
                    DamageDealt = 0
                });
            }
            else if (target == player && CombatIncomingHudOverlay.IsVisible)
            {
                CombatIncomingHudOverlay.RecordLastEnemyAttack(new LastEnemyAttackSnapshot
                {
                    HasAttack = true,
                    IsIneffectiveMaterial = true,
                    RequiredMaterialTier = target.MinMetalToHit.ToString(),
                    AttackerName = (attacker as EnemyEntity)?.Name ?? attacker.Name ?? LABEL_DEFAULT_ENEMY,
                    AttackSourceName = weapon.shortName,
                    EnemyWeaponMatSource = weaponMat?.DisplayName,
                    IsHit = false,
                    DamageDealt = 0
                });
            }
        }

        /// <summary>
        /// Reconstructs and records the outgoing weapon damage breakdown on <see cref="CombatToHitHudOverlay"/>.
        /// </summary>
        internal static void RecordPlayerWeaponDamageBreakdown(
            PlayerEntity player,
            DaggerfallEntity target,
            DaggerfallUnityItem weapon,
            CustomMaterialDefinition weaponMat,
            bool isEnemyFacingAwayFromPlayer,
            int finalDamage)
        {
            if (player == null)
                return;

            string wepName = weapon != null ? weapon.shortName : LABEL_UNARMED_HAND_TO_HAND;
            int strDmg = FormulaHelper.DamageModifier(player.Stats.LiveStrength);
            int swingDmg = FormulaHelper.CalculateSwingModifiers(GameManager.Instance?.WeaponManager?.ScreenWeapon).damageMod;
            int profDmg = FormulaHelper.CalculateProficiencyModifiers(player, weapon).damageMod;
            int raceDmg = FormulaHelper.CalculateRacialModifiers(player, weapon, player).damageMod;
            int careerEnemyDmg = FormulaHelper.GetBonusOrPenaltyByEnemyType(player, target);

            ResolveWeaponDamageModifiers(
                target, weapon, weaponMat,
                out int matDmg, out int customMatVsDmg,
                out bool isSkeletonEdgedHalf, out bool isSkeletonSilverDouble);

            var defBreakdown = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(
                target, player, CombatToHitHudOverlay.LastAttackBodyPart, weapon);
            int backstabMod = isEnemyFacingAwayFromPlayer ? player.Skills.GetLiveSkillValue(DFCareer.Skills.Backstabbing) : 0;
            int maxSingleRoll = weapon != null
                ? weapon.GetBaseDamageMax()
                : FormulaHelper.CalculateHandToHandMaxDamage(player.Skills.GetLiveSkillValue(DFCareer.Skills.HandToHand));
            int maxNonBackstabDmg = Mathf.Max(
                1,
maxSingleRoll + swingDmg + profDmg + raceDmg + strDmg + matDmg + careerEnemyDmg + customMatVsDmg - Mathf.Max(0, defBreakdown.TotalDamageReduction));
            bool backstabTriggered = isEnemyFacingAwayFromPlayer && backstabMod > 1 && finalDamage > maxNonBackstabDmg;
            var damageCtx = new PlayerDamageUpdateContext
            {
                Damage = finalDamage,
                WeaponName = wepName,
                StrDmg = strDmg,
                MatDmg = matDmg,
                SwingDmg = swingDmg,
                ProfRaceDmg = profDmg + raceDmg,
                CareerEnemyDmg = careerEnemyDmg,
                CustomMatVsDmg = customMatVsDmg,
                CustomMatName = weaponMat?.DisplayName,
                DefBreakdown = defBreakdown,
                IsSkeletonEdgedHalf = isSkeletonEdgedHalf,
                IsSkeletonSilverDouble = isSkeletonSilverDouble,
                ExternalDamageDelta = CustomMaterialCombatHooks.LastExternalWeaponDamageDelta,
                ExternalDamageProvider = ResolveExternalDamageProviderTitle(),
                BackstabMod = backstabMod,
                BackstabTriggered = backstabTriggered
            };
            CombatToHitHudOverlay.UpdateLastPlayerDamage(in damageCtx);
        }
        /// <summary>
        /// Extracts weapon material damage bonuses and Skeletal Warrior edged/silver flags for <paramref name="weapon"/>.
        /// </summary>
        private static void ResolveWeaponDamageModifiers(
        DaggerfallEntity target,
        DaggerfallUnityItem weapon,
        CustomMaterialDefinition weaponMat,
        out int matDmg,
        out int customMatVsDmg,
        out bool isSkeletonEdgedHalf,
        out bool isSkeletonSilverDouble)
        {
            matDmg = 0;
            customMatVsDmg = 0;
            isSkeletonEdgedHalf = false;
            isSkeletonSilverDouble = false;
            if (weapon == null)
                return;
            if (weaponMat != null)
            {
                matDmg = weaponMat.DamageModifier;
                customMatVsDmg = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(weaponMat.DamageVsTarget, target);
            }
            else
            {
                matDmg = weapon.GetWeaponMaterialModifier();
            }
            if (target is EnemyEntity enemyTarget && enemyTarget.CareerIndex == (int)MonsterCareers.SkeletalWarrior)
            {
                isSkeletonEdgedHalf = (weapon.flags & 0x10) == 0;
                isSkeletonSilverDouble = weapon.NativeMaterialValue == (int)WeaponMaterialTypes.Silver;
            }
        }
        /// <summary>
        /// Records an enemy-to-player attack snapshot when <c>CalculateAttackDamage</c> takes the vanilla fast path.
        /// </summary>
        internal static void RecordEnemyAttackSummaryOnFastPath(
        EnemyEntity enemy,
        PlayerEntity player,
        DaggerfallUnityItem weapon,
        CustomMaterialDefinition weaponMat,
        int finalDamage)
        {
            if (enemy == null || player == null)
                return;
            LastEnemyAttackSnapshot existing = CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest();
            int bodyPart = existing.HasAttack ? existing.BodyPart : (int)BodyParts.Chest;
            var defBreakdown = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(player, enemy, bodyPart, weapon);
            DaggerfallUnityItem effectiveWeapon = weapon;
            if (effectiveWeapon != null)
            {
                int wepAvg = (effectiveWeapon.GetBaseDamageMin() + effectiveWeapon.GetBaseDamageMax()) / 2;
                int unarmedAvg = (enemy.MobileEnemy.MinDamage + enemy.MobileEnemy.MaxDamage) / 2;
                if (unarmedAvg > wepAvg)
                    effectiveWeapon = null;
            }
            bool isMonsterMulti = effectiveWeapon == null && enemy.EntityType == EntityTypes.EnemyMonster;
            short fastSkillId = effectiveWeapon != null ? effectiveWeapon.GetWeaponSkillIDAsShort() : (short)DFCareer.Skills.HandToHand;
            existing.HasAttack = true;
            existing.AttackerName = enemy.Name ?? LABEL_DEFAULT_ENEMY;
            existing.AttackSourceName = effectiveWeapon != null ? effectiveWeapon.shortName : (isMonsterMulti ? "Monster Natural Attack" : "Unarmed");
            existing.EnemyWeaponMatSource = weaponMat?.DisplayName;
            existing.IsMonsterMultiAttack = isMonsterMulti;
            if (isMonsterMulti && existing.MonsterAttackCount == 0)
            {
                int activeSlots = (enemy.MobileEnemy.MinDamage > 0 ? 1 : 0) + (enemy.MobileEnemy.MinDamage2 > 0 ? 1 : 0) + (enemy.MobileEnemy.MinDamage3 > 0 ? 1 : 0);
                existing.MonsterAttackCount = Mathf.Max(1, activeSlots);
                existing.MonsterHitsLanded = finalDamage > 0 ? 1 : 0;
            }
            existing.PlayerReflexesLabel = player.Reflexes.ToString();
            existing.PlayerReflexesChance = 50 - (10 * ((int)player.Reflexes - 2));
            existing.BodyPart = bodyPart;
            existing.AttackerSkillName = DaggerfallUnity.Instance.TextProvider.GetSkillName((DFCareer.Skills)fastSkillId);
            existing.AttackerSkillValue = enemy.Skills.GetLiveSkillValue(fastSkillId);
            existing.AttackerEnchantHitMod = enemy.ChanceToHitModifier;
            existing.AgiDiffHitMod = (enemy.Stats.LiveAgility - player.Stats.LiveAgility) / 10;
            existing.LuckDiffHitMod = (enemy.Stats.LiveLuck - player.Stats.LiveLuck) / 10;
            existing.PlayerDodgeHitMod = -(player.Skills.GetLiveSkillValue(DFCareer.Skills.Dodging) / 4);
            existing.BaseAdjustmentHitMod = -50 + player.BiographyAvoidHitMod;
            existing.AdrenalineHitMod = FormulaHelper.CalculateAdrenalineRushToHit(enemy, player);
            existing.WeaponMaterialHitMod = effectiveWeapon != null ? FormulaHelper.CalculateWeaponToHit(effectiveWeapon) : 0;
            existing.PlayerArmorRollMod = FormulaHelper.CalculateArmorToHit(player, bodyPart);
            existing.ArmorFormulaProvider = CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.CALCULATE_ARMOR_TO_HIT);
            existing.PlayerAvoidHitBioMod = player.BiographyAvoidHitMod;
            existing.ApplyPlayerDefenseBreakdown(defBreakdown);
            existing.AttackerStrengthDamageMod = effectiveWeapon != null ? FormulaHelper.DamageModifier(enemy.Stats.LiveStrength) : 0;
            existing.WeaponMaterialDamageMod = effectiveWeapon != null ? effectiveWeapon.GetWeaponMaterialModifier() : 0;
            existing.EnemyCareerVsPlayerDamageMod = FormulaHelper.GetBonusOrPenaltyByEnemyType(enemy, player);
            existing.ExternalDamageDelta = CustomMaterialCombatHooks.LastExternalWeaponDamageDelta;
            existing.ExternalDamageProvider = ResolveExternalDamageProviderTitle();
            existing.DamageDealt = finalDamage;
            if (finalDamage > 0)
                existing.IsHit = true;
            CombatIncomingHudOverlay.RecordLastEnemyAttack(existing);
        }
        /// <summary>
        /// Records an enemy-to-player weapon or humanoid hand-to-hand attack snapshot on <see cref="CombatIncomingHudOverlay"/>.
        /// </summary>
        internal static void RecordNpcDirectAttackIncomingSnapshot(
        DaggerfallEntity attacker,
        PlayerEntity player,
        short skillID,
        int struckBodyPart,
        string attackSourceName,
        DaggerfallUnityItem weapon,
        CustomMaterialDefinition weaponMat,
        CustomMaterialDefenseResolver.PhysicalDefenseBreakdown defBreakdown,
        bool isHit,
        int damage)
        {
            if (player == null || !CombatIncomingHudOverlay.IsVisible)
                return;
            LastEnemyAttackSnapshot prevHit = CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest();
            int wepMatHit = 0;
            int wepVsTargetHit = 0;
            int wepMatDmg = 0;
            int wepVsTargetDmg = 0;
            if (weapon != null)
            {
                wepMatHit = weaponMat != null ? weaponMat.EffectiveToHitModifier : FormulaHelper.CalculateWeaponToHit(weapon);
                wepVsTargetHit = weaponMat != null ? CustomMaterialTargetResolver.ResolveTargetDictionaryValue(weaponMat.ToHitVsTarget, player) : 0;
                wepMatDmg = weaponMat != null ? weaponMat.DamageModifier : weapon.GetWeaponMaterialModifier();
                wepVsTargetDmg = weaponMat != null ? CustomMaterialTargetResolver.ResolveTargetDictionaryValue(weaponMat.DamageVsTarget, player) : 0;
            }
            var enemySnap = new LastEnemyAttackSnapshot
            {
                HasAttack = true,
                IsIneffectiveMaterial = false,
                AttackerName = (attacker as EnemyEntity)?.Name ?? attacker.Name ?? LABEL_DEFAULT_ENEMY,
                AttackSourceName = attackSourceName,
                EnemyWeaponMatSource = weaponMat?.DisplayName,
                IsMonsterMultiAttack = false,
                BodyPart = struckBodyPart,
                PreAcHitChance = prevHit.PreAcHitChance,
                AttackerSkillName = DaggerfallUnity.Instance.TextProvider.GetSkillName((DFCareer.Skills)skillID),
                AttackerSkillValue = attacker.Skills.GetLiveSkillValue(skillID),
                AttackerEnchantHitMod = attacker.ChanceToHitModifier,
                AgiDiffHitMod = (attacker.Stats.LiveAgility - player.Stats.LiveAgility) / 10,
                LuckDiffHitMod = (attacker.Stats.LiveLuck - player.Stats.LiveLuck) / 10,
                PlayerDodgeHitMod = -(player.Skills.GetLiveSkillValue(DFCareer.Skills.Dodging) / 4),
                BaseAdjustmentHitMod = -50 + player.BiographyAvoidHitMod,
                AdrenalineHitMod = FormulaHelper.CalculateAdrenalineRushToHit(attacker, player),
                WeaponMaterialHitMod = wepMatHit,
                EnemyWeaponVsTargetHitMod = wepVsTargetHit,
                PlayerArmorRollMod = FormulaHelper.CalculateArmorToHit(player, struckBodyPart),
                ArmorFormulaProvider = CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.CALCULATE_ARMOR_TO_HIT),
                PlayerAvoidHitBioMod = player.BiographyAvoidHitMod,
                WeaponAdjHitDelta = prevHit.WeaponAdjHitDelta,
                WeaponAdjHitProvider = prevHit.WeaponAdjHitProvider,
                SuccessfulHitProvider = prevHit.SuccessfulHitProvider,
                FinalClampedChance = prevHit.FinalClampedChance,
                RolledValue = prevHit.RolledValue,
                AttackerStrengthDamageMod = weapon != null ? FormulaHelper.DamageModifier(attacker.Stats.LiveStrength) : 0,
                WeaponMaterialDamageMod = wepMatDmg,
                EnemyCareerVsPlayerDamageMod = FormulaHelper.GetBonusOrPenaltyByEnemyType(attacker, player),
                EnemyWeaponVsPlayerDamageMod = wepVsTargetDmg,
                CustomPropsAwareness = weapon != null ? CombatHudFormatter.FormatCustomPropertiesAwareness(weaponMat, player, struckBodyPart) : null,
                ExternalDamageDelta = CustomMaterialCombatHooks.LastExternalWeaponDamageDelta,
                ExternalDamageProvider = ResolveExternalDamageProviderTitle(),
                DamageDealt = damage,
                IsHit = isHit
            };
            enemySnap.ApplyPlayerDefenseBreakdown(defBreakdown);
            CombatIncomingHudOverlay.RecordLastEnemyAttack(enemySnap);
        }
        /// <summary>
        /// Records a 3-slot monster natural multi-attack snapshot on <see cref="CombatIncomingHudOverlay"/>.
        /// </summary>
        internal static void RecordMonsterMultiAttackIncomingSnapshot(
            EnemyEntity monster,
            PlayerEntity player,
            short skillID,
            int chanceToHitMod,
            int struckBodyPart,
            int activeAttackCount,
            int hitsLanded,
            bool allEvadedByReflexes,
            List<string> slotRollEntries,
            List<string> slotDmgEntries,
            CustomMaterialDefenseResolver.PhysicalDefenseBreakdown defBreakdown,
            int damage)
        {
            LastEnemyAttackSnapshot prevHit = CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest();
            var enemySnap = new LastEnemyAttackSnapshot
            {
                HasAttack = true,
                AttackerName = monster.Name ?? "Monster",
                AttackSourceName = "Monster Natural Attack",
                IsMonsterMultiAttack = true,
                MonsterAttackCount = Mathf.Max(1, activeAttackCount),
                MonsterHitsLanded = hitsLanded,
                MonsterSlotRollSummary = slotRollEntries.Count > 0 ? string.Join(", ", slotRollEntries) : null,
                MonsterSlotDamageSummary = slotDmgEntries.Count > 0 ? string.Join(", ", slotDmgEntries) : null,
                PlayerReflexesLabel = player.Reflexes.ToString(),
                PlayerReflexesChance = 50 - (10 * ((int)player.Reflexes - 2)),
                EvadedByReflexes = activeAttackCount > 0 && allEvadedByReflexes,
                BodyPart = struckBodyPart,
                PreAcHitChance = prevHit.PreAcHitChance,
                AttackerSkillName = DaggerfallUnity.Instance.TextProvider.GetSkillName((DFCareer.Skills)skillID),
                AttackerSkillValue = chanceToHitMod,
                AttackerEnchantHitMod = monster.ChanceToHitModifier,
                AgiDiffHitMod = (monster.Stats.LiveAgility - player.Stats.LiveAgility) / 10,
                LuckDiffHitMod = (monster.Stats.LiveLuck - player.Stats.LiveLuck) / 10,
                PlayerDodgeHitMod = -(player.Skills.GetLiveSkillValue(DFCareer.Skills.Dodging) / 4),
                BaseAdjustmentHitMod = -50 + player.BiographyAvoidHitMod,
                AdrenalineHitMod = FormulaHelper.CalculateAdrenalineRushToHit(monster, player),
                PlayerArmorRollMod = FormulaHelper.CalculateArmorToHit(player, struckBodyPart),
                ArmorFormulaProvider = CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.CALCULATE_ARMOR_TO_HIT),
                PlayerAvoidHitBioMod = player.BiographyAvoidHitMod,
                FinalClampedChance = prevHit.FinalClampedChance,
                RolledValue = prevHit.RolledValue,
                EnemyCareerVsPlayerDamageMod = FormulaHelper.GetBonusOrPenaltyByEnemyType(monster, player),
                ExternalDamageDelta = CustomMaterialCombatHooks.LastExternalWeaponDamageDelta,
                ExternalDamageProvider = ResolveExternalDamageProviderTitle(),
                IsHit = hitsLanded > 0,
                DamageDealt = Mathf.Max(0, damage)
            };
            enemySnap.ApplyPlayerDefenseBreakdown(defBreakdown);
            CombatIncomingHudOverlay.RecordLastEnemyAttack(enemySnap);
        }
    }
}