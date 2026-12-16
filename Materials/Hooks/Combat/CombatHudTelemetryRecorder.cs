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
        /// Parameter object grouping evaluated player hit-roll terms for
        /// <see cref="CreatePlayerAttackSnapshot(in HitEvaluationContext, in PlayerAttackSnapshotRequest)"/>.
        /// </summary>
        internal struct PlayerAttackSnapshotRequest
        {
            public int ArmorMod;
            public int PreSwingPreAcChance;
            public int AdrenalineMod;
            public bool CritRolled;
            public int CritMod;
            public int FinalChance;
            public int Roll;
            public bool IsHit;
            public bool DelegatedToExternal;
        }

        /// <summary>
        /// Builds the initial <see cref="LastPlayerAttackSnapshot"/> from <paramref name="ctx"/> and
        /// the evaluated player hit-chance roll terms in <paramref name="request"/>.
        /// </summary>
        internal static LastPlayerAttackSnapshot CreatePlayerAttackSnapshot(
            in HitEvaluationContext ctx,
            in PlayerAttackSnapshotRequest request)
        {
            return new LastPlayerAttackSnapshot
            {
                HasAttack = true,
                TargetName = (ctx.Target as EnemyEntity)?.Name ?? ctx.Target.Name ?? LABEL_DEFAULT_TARGET,
                SwingDirection = ctx.SwingDirection,
                SwingToHitMod = ctx.SwingToHitMod,
                BodyPart = ctx.StruckBodyPart,
                PreSwingPreAcChance = request.PreSwingPreAcChance,
                TargetArmorMod = request.ArmorMod,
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
                SuccessfulHitProvider = request.DelegatedToExternal ? CustomMaterialCombatHooks.chainedSuccessfulHitProviderTitle : null,
                BackstabMod = ctx.BackstabMod,
                AdrenalineMod = request.AdrenalineMod,
                CritStrikeRolled = request.CritRolled,
                CritStrikeMod = request.CritMod,
                FinalClampedChance = request.FinalChance,
                RolledValue = request.Roll,
                IsHit = request.IsHit,
                DamageDealt = 0
            };
        }

        /// <summary>
        /// Legacy 10-parameter overload forwarding to
        /// <see cref="CreatePlayerAttackSnapshot(in HitEvaluationContext, in PlayerAttackSnapshotRequest)"/>.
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
            var request = new PlayerAttackSnapshotRequest
            {
                ArmorMod = armorMod,
                PreSwingPreAcChance = preSwingPreAcChance,
                AdrenalineMod = adrenalineMod,
                CritRolled = critRolled,
                CritMod = critMod,
                FinalChance = finalChance,
                Roll = roll,
                IsHit = isHit,
                DelegatedToExternal = delegatedToExternal
            };
            return CreatePlayerAttackSnapshot(in ctx, in request);
        }

        /// <summary>
        /// Parameter object grouping evaluated NPC hit-roll terms for
        /// <see cref="RecordNpcHitRollSnapshot(in HitEvaluationContext, PlayerEntity, in NpcHitRollSnapshotRequest)"/>.
        /// </summary>
        internal struct NpcHitRollSnapshotRequest
        {
            public int NpcArmorMod;
            public int NpcAdrenalineMod;
            public int NpcEnchantMod;
            public int NpcAdjustmentsMod;
            public int NpcRawUnclamped;
            public int NpcFinalChance;
            public int NpcRoll;
            public bool NpcIsHit;
            public bool NpcDelegated;
        }

        /// <summary>
        /// Records an incoming HUD snapshot when an NPC hit roll in <paramref name="request"/>
        /// is evaluated against <paramref name="player"/>.
        /// </summary>
        internal static void RecordNpcHitRollSnapshot(
            in HitEvaluationContext ctx,
            PlayerEntity player,
            in NpcHitRollSnapshotRequest request)
        {
            var enemyHitSnap = new LastEnemyAttackSnapshot
            {
                HasAttack = true,
                IsIneffectiveMaterial = false,
                AttackerName = (ctx.Attacker as EnemyEntity)?.Name ?? ctx.Attacker.Name ?? LABEL_DEFAULT_ENEMY,
                BodyPart = ctx.StruckBodyPart,
                PreAcHitChance = request.NpcRawUnclamped - request.NpcArmorMod,
                AttackerSkillValue = ctx.ChanceToHitMod,
                AttackerEnchantHitMod = request.NpcEnchantMod,
                AgiDiffHitMod = (ctx.Attacker.Stats.LiveAgility - player.Stats.LiveAgility) / 10,
                LuckDiffHitMod = (ctx.Attacker.Stats.LiveLuck - player.Stats.LiveLuck) / 10,
                PlayerDodgeHitMod = -(player.Skills.GetLiveSkillValue(DFCareer.Skills.Dodging) / 4),
                BaseAdjustmentHitMod = request.NpcAdjustmentsMod,
                AdrenalineHitMod = request.NpcAdrenalineMod,
                PlayerArmorRollMod = request.NpcArmorMod,
                ArmorFormulaProvider = CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.CALCULATE_ARMOR_TO_HIT),
                PlayerAvoidHitBioMod = player.BiographyAvoidHitMod,
                WeaponAdjHitDelta = ctx.WeaponAdjHitDelta,
                WeaponAdjHitProvider = ctx.WeaponAdjHitProvider,
                SuccessfulHitProvider = request.NpcDelegated ? CustomMaterialCombatHooks.chainedSuccessfulHitProviderTitle : null,
                FinalClampedChance = request.NpcFinalChance,
                RolledValue = request.NpcRoll,
                IsHit = request.NpcIsHit
            };
            CombatIncomingHudOverlay.RecordLastEnemyAttack(enemyHitSnap);
        }

        /// <summary>
        /// Legacy 11-parameter overload forwarding to
        /// <see cref="RecordNpcHitRollSnapshot(in HitEvaluationContext, PlayerEntity, in NpcHitRollSnapshotRequest)"/>.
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
            var request = new NpcHitRollSnapshotRequest
            {
                NpcArmorMod = npcArmorMod,
                NpcAdrenalineMod = npcAdrenalineMod,
                NpcEnchantMod = npcEnchantMod,
                NpcAdjustmentsMod = npcAdjustmentsMod,
                NpcRawUnclamped = npcRawUnclamped,
                NpcFinalChance = npcFinalChance,
                NpcRoll = npcRoll,
                NpcIsHit = npcIsHit,
                NpcDelegated = npcDelegated
            };
            RecordNpcHitRollSnapshot(in ctx, player, in request);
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
            DaggerfallUnityItem effectiveWeapon = ResolveEffectiveFastPathWeapon(enemy, weapon);
            bool isMonsterMulti = effectiveWeapon == null && enemy.EntityType == EntityTypes.EnemyMonster;
            short fastSkillId = effectiveWeapon != null ? effectiveWeapon.GetWeaponSkillIDAsShort() : (short)DFCareer.Skills.HandToHand;

            existing.HasAttack = true;
            existing.AttackerName = enemy.Name ?? LABEL_DEFAULT_ENEMY;
            existing.AttackSourceName = ResolveFastPathAttackSourceName(effectiveWeapon, isMonsterMulti);
            existing.EnemyWeaponMatSource = weaponMat?.DisplayName;
            existing.IsMonsterMultiAttack = isMonsterMulti;
            if (isMonsterMulti && existing.MonsterAttackCount == 0)
                PopulateFastPathMonsterSlots(ref existing, enemy, finalDamage);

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
        /// Returns <paramref name="weapon"/> unless <paramref name="enemy"/>'s natural unarmed average damage
        /// exceeds the equipped weapon's average damage (matching DFU's unarmed preference rule).
        /// </summary>
        private static DaggerfallUnityItem ResolveEffectiveFastPathWeapon(EnemyEntity enemy, DaggerfallUnityItem weapon)
        {
            if (weapon == null)
                return null;

            int wepAvg = (weapon.GetBaseDamageMin() + weapon.GetBaseDamageMax()) / 2;
            int unarmedAvg = (enemy.MobileEnemy.MinDamage + enemy.MobileEnemy.MaxDamage) / 2;
            return unarmedAvg > wepAvg ? null : weapon;
        }

        /// <summary>Resolves the player-facing source label for a fast-path enemy attack.</summary>
        private static string ResolveFastPathAttackSourceName(DaggerfallUnityItem effectiveWeapon, bool isMonsterMulti)
        {
            if (effectiveWeapon != null)
                return effectiveWeapon.shortName;

            return isMonsterMulti ? "Monster Natural Attack" : "Unarmed";
        }

        /// <summary>Populates monster natural attack slot counts on <paramref name="snapshot"/> when uninitialized.</summary>
        private static void PopulateFastPathMonsterSlots(
            ref LastEnemyAttackSnapshot snapshot,
            EnemyEntity enemy,
            int finalDamage)
        {
            int activeSlots = (enemy.MobileEnemy.MinDamage > 0 ? 1 : 0) +
                              (enemy.MobileEnemy.MinDamage2 > 0 ? 1 : 0) +
                              (enemy.MobileEnemy.MinDamage3 > 0 ? 1 : 0);
            snapshot.MonsterAttackCount = Mathf.Max(1, activeSlots);
            snapshot.MonsterHitsLanded = finalDamage > 0 ? 1 : 0;
        }
        /// <summary>
        /// Parameter object grouping direct NPC attack inputs for
        /// <see cref="RecordNpcDirectAttackIncomingSnapshot(in NpcDirectAttackSnapshotRequest)"/>.
        /// </summary>
        internal struct NpcDirectAttackSnapshotRequest
        {
            public DaggerfallEntity Attacker;
            public PlayerEntity Player;
            public short SkillID;
            public int StruckBodyPart;
            public string AttackSourceName;
            public DaggerfallUnityItem Weapon;
            public CustomMaterialDefinition WeaponMat;
            public CustomMaterialDefenseResolver.PhysicalDefenseBreakdown DefBreakdown;
            public bool IsHit;
            public int Damage;
        }

        /// <summary>
        /// Records an enemy-to-player weapon or humanoid hand-to-hand attack snapshot from <paramref name="request"/>
        /// on <see cref="CombatIncomingHudOverlay"/>.
        /// </summary>
        internal static void RecordNpcDirectAttackIncomingSnapshot(in NpcDirectAttackSnapshotRequest request)
        {
            if (request.Player == null || !CombatIncomingHudOverlay.IsVisible)
                return;

            LastEnemyAttackSnapshot prevHit = CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest();
            int wepMatHit = 0;
            int wepVsTargetHit = 0;
            int wepMatDmg = 0;
            int wepVsTargetDmg = 0;
            if (request.Weapon != null)
            {
                wepMatHit = request.WeaponMat != null ? request.WeaponMat.EffectiveToHitModifier : FormulaHelper.CalculateWeaponToHit(request.Weapon);
                wepVsTargetHit = request.WeaponMat != null ? CustomMaterialTargetResolver.ResolveTargetDictionaryValue(request.WeaponMat.ToHitVsTarget, request.Player) : 0;
                wepMatDmg = request.WeaponMat != null ? request.WeaponMat.DamageModifier : request.Weapon.GetWeaponMaterialModifier();
                wepVsTargetDmg = request.WeaponMat != null ? CustomMaterialTargetResolver.ResolveTargetDictionaryValue(request.WeaponMat.DamageVsTarget, request.Player) : 0;
            }

            var enemySnap = new LastEnemyAttackSnapshot
            {
                HasAttack = true,
                IsIneffectiveMaterial = false,
                AttackerName = (request.Attacker as EnemyEntity)?.Name ?? request.Attacker.Name ?? LABEL_DEFAULT_ENEMY,
                AttackSourceName = request.AttackSourceName,
                EnemyWeaponMatSource = request.WeaponMat?.DisplayName,
                IsMonsterMultiAttack = false,
                BodyPart = request.StruckBodyPart,
                PreAcHitChance = prevHit.PreAcHitChance,
                AttackerSkillName = DaggerfallUnity.Instance.TextProvider.GetSkillName((DFCareer.Skills)request.SkillID),
                AttackerSkillValue = request.Attacker.Skills.GetLiveSkillValue(request.SkillID),
                AttackerEnchantHitMod = request.Attacker.ChanceToHitModifier,
                AgiDiffHitMod = (request.Attacker.Stats.LiveAgility - request.Player.Stats.LiveAgility) / 10,
                LuckDiffHitMod = (request.Attacker.Stats.LiveLuck - request.Player.Stats.LiveLuck) / 10,
                PlayerDodgeHitMod = -(request.Player.Skills.GetLiveSkillValue(DFCareer.Skills.Dodging) / 4),
                BaseAdjustmentHitMod = -50 + request.Player.BiographyAvoidHitMod,
                AdrenalineHitMod = FormulaHelper.CalculateAdrenalineRushToHit(request.Attacker, request.Player),
                WeaponMaterialHitMod = wepMatHit,
                EnemyWeaponVsTargetHitMod = wepVsTargetHit,
                PlayerArmorRollMod = FormulaHelper.CalculateArmorToHit(request.Player, request.StruckBodyPart),
                ArmorFormulaProvider = CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.CALCULATE_ARMOR_TO_HIT),
                PlayerAvoidHitBioMod = request.Player.BiographyAvoidHitMod,
                WeaponAdjHitDelta = prevHit.WeaponAdjHitDelta,
                WeaponAdjHitProvider = prevHit.WeaponAdjHitProvider,
                SuccessfulHitProvider = prevHit.SuccessfulHitProvider,
                FinalClampedChance = prevHit.FinalClampedChance,
                RolledValue = prevHit.RolledValue,
                AttackerStrengthDamageMod = request.Weapon != null ? FormulaHelper.DamageModifier(request.Attacker.Stats.LiveStrength) : 0,
                WeaponMaterialDamageMod = wepMatDmg,
                EnemyCareerVsPlayerDamageMod = FormulaHelper.GetBonusOrPenaltyByEnemyType(request.Attacker, request.Player),
                EnemyWeaponVsPlayerDamageMod = wepVsTargetDmg,
                CustomPropsAwareness = request.Weapon != null ? CombatHudFormatter.FormatCustomPropertiesAwareness(request.WeaponMat, request.Player, request.StruckBodyPart) : null,
                ExternalDamageDelta = CustomMaterialCombatHooks.LastExternalWeaponDamageDelta,
                ExternalDamageProvider = ResolveExternalDamageProviderTitle(),
                DamageDealt = request.Damage,
                IsHit = request.IsHit
            };
            enemySnap.ApplyPlayerDefenseBreakdown(request.DefBreakdown);
            CombatIncomingHudOverlay.RecordLastEnemyAttack(enemySnap);
        }

        /// <summary>
        /// Legacy 10-parameter overload forwarding to
        /// <see cref="RecordNpcDirectAttackIncomingSnapshot(in NpcDirectAttackSnapshotRequest)"/>.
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
            var request = new NpcDirectAttackSnapshotRequest
            {
                Attacker = attacker,
                Player = player,
                SkillID = skillID,
                StruckBodyPart = struckBodyPart,
                AttackSourceName = attackSourceName,
                Weapon = weapon,
                WeaponMat = weaponMat,
                DefBreakdown = defBreakdown,
                IsHit = isHit,
                Damage = damage
            };
            RecordNpcDirectAttackIncomingSnapshot(in request);
        }

        /// <summary>
        /// Parameter object grouping 3-slot monster multi-attack telemetry inputs for
        /// <see cref="RecordMonsterMultiAttackIncomingSnapshot(in MonsterMultiAttackSnapshotRequest)"/>.
        /// </summary>
        internal struct MonsterMultiAttackSnapshotRequest
        {
            public EnemyEntity Monster;
            public PlayerEntity Player;
            public short SkillID;
            public int ChanceToHitMod;
            public int StruckBodyPart;
            public int ActiveAttackCount;
            public int HitsLanded;
            public bool AllEvadedByReflexes;
            public List<string> SlotRollEntries;
            public List<string> SlotDmgEntries;
            public CustomMaterialDefenseResolver.PhysicalDefenseBreakdown DefBreakdown;
            public int Damage;
        }

        /// <summary>
        /// Records a 3-slot monster natural multi-attack snapshot from <paramref name="request"/>
        /// on <see cref="CombatIncomingHudOverlay"/>.
        /// </summary>
        internal static void RecordMonsterMultiAttackIncomingSnapshot(in MonsterMultiAttackSnapshotRequest request)
        {
            LastEnemyAttackSnapshot prevHit = CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest();
            var enemySnap = new LastEnemyAttackSnapshot
            {
                HasAttack = true,
                AttackerName = request.Monster.Name ?? "Monster",
                AttackSourceName = "Monster Natural Attack",
                IsMonsterMultiAttack = true,
                MonsterAttackCount = Mathf.Max(1, request.ActiveAttackCount),
                MonsterHitsLanded = request.HitsLanded,
                MonsterSlotRollSummary = request.SlotRollEntries.Count > 0 ? string.Join(", ", request.SlotRollEntries) : null,
                MonsterSlotDamageSummary = request.SlotDmgEntries.Count > 0 ? string.Join(", ", request.SlotDmgEntries) : null,
                PlayerReflexesLabel = request.Player.Reflexes.ToString(),
                PlayerReflexesChance = 50 - (10 * ((int)request.Player.Reflexes - 2)),
                EvadedByReflexes = request.ActiveAttackCount > 0 && request.AllEvadedByReflexes,
                BodyPart = request.StruckBodyPart,
                PreAcHitChance = prevHit.PreAcHitChance,
                AttackerSkillName = DaggerfallUnity.Instance.TextProvider.GetSkillName((DFCareer.Skills)request.SkillID),
                AttackerSkillValue = request.ChanceToHitMod,
                AttackerEnchantHitMod = request.Monster.ChanceToHitModifier,
                AgiDiffHitMod = (request.Monster.Stats.LiveAgility - request.Player.Stats.LiveAgility) / 10,
                LuckDiffHitMod = (request.Monster.Stats.LiveLuck - request.Player.Stats.LiveLuck) / 10,
                PlayerDodgeHitMod = -(request.Player.Skills.GetLiveSkillValue(DFCareer.Skills.Dodging) / 4),
                BaseAdjustmentHitMod = -50 + request.Player.BiographyAvoidHitMod,
                AdrenalineHitMod = FormulaHelper.CalculateAdrenalineRushToHit(request.Monster, request.Player),
                PlayerArmorRollMod = FormulaHelper.CalculateArmorToHit(request.Player, request.StruckBodyPart),
                ArmorFormulaProvider = CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.CALCULATE_ARMOR_TO_HIT),
                PlayerAvoidHitBioMod = request.Player.BiographyAvoidHitMod,
                FinalClampedChance = prevHit.FinalClampedChance,
                RolledValue = prevHit.RolledValue,
                EnemyCareerVsPlayerDamageMod = FormulaHelper.GetBonusOrPenaltyByEnemyType(request.Monster, request.Player),
                ExternalDamageDelta = CustomMaterialCombatHooks.LastExternalWeaponDamageDelta,
                ExternalDamageProvider = ResolveExternalDamageProviderTitle(),
                IsHit = request.HitsLanded > 0,
                DamageDealt = Mathf.Max(0, request.Damage)
            };
            enemySnap.ApplyPlayerDefenseBreakdown(request.DefBreakdown);
            CombatIncomingHudOverlay.RecordLastEnemyAttack(enemySnap);
        }
        /// <summary>
        /// Legacy 12-parameter overload forwarding to
        /// <see cref="RecordMonsterMultiAttackIncomingSnapshot(in MonsterMultiAttackSnapshotRequest)"/>.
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
            var request = new MonsterMultiAttackSnapshotRequest
            {
                Monster = monster,
                Player = player,
                SkillID = skillID,
                ChanceToHitMod = chanceToHitMod,
                StruckBodyPart = struckBodyPart,
                ActiveAttackCount = activeAttackCount,
                HitsLanded = hitsLanded,
                AllEvadedByReflexes = allEvadedByReflexes,
                SlotRollEntries = slotRollEntries,
                SlotDmgEntries = slotDmgEntries,
                DefBreakdown = defBreakdown,
                Damage = damage
            };
            RecordMonsterMultiAttackIncomingSnapshot(in request);
        }
    }
}
