using System;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;

namespace CustomSkillFramework
{
    internal static class CustomMaterialCombatHooks
    {
        private const string LABEL_UNARMED_HAND_TO_HAND = "Unarmed (Hand-to-Hand)";
        private const string LABEL_DEFAULT_TARGET = "Target";
        private const string LABEL_DEFAULT_ENEMY = "Enemy";

        private static bool inCalculateAttackDamage = false;
        private static bool inCalculateSuccessfulHit = false;

        private static readonly System.Collections.Generic.Dictionary<WeaponStates, string> weaponStateNameCache =
            new System.Collections.Generic.Dictionary<WeaponStates, string>();

        private static string GetCachedWeaponStateName(WeaponStates state)
        {
            if (!weaponStateNameCache.TryGetValue(state, out string name))
            {
                name = state.ToString();
                weaponStateNameCache[state] = name;
            }
            return name;
        }


        internal static Func<DaggerfallEntity, DaggerfallEntity, bool, int, DaggerfallUnityItem, int> prevCalculateAttackDamage;
        internal static Func<DaggerfallEntity, DaggerfallEntity, int, int, bool> prevCalculateSuccessfulHit;
        internal static Func<DaggerfallEntity, DaggerfallEntity, int, int, DaggerfallUnityItem, int> prevAdjustWeaponAttackDamage;
        internal static string chainedAttackDamageProviderTitle = null;
        internal static string chainedSuccessfulHitProviderTitle = null;
        internal static string chainedAdjustWeaponAttackDamageProviderTitle = null;
        private static int lastExternalWeaponDamageDelta = 0;

        internal static int OnAdjustWeaponAttackDamageSpy(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            int damage,
            int weaponAnimTime,
            DaggerfallUnityItem weapon)
        {
            if (prevAdjustWeaponAttackDamage == null)
            {
                lastExternalWeaponDamageDelta = 0;
                return damage;
            }

            int adjusted = prevAdjustWeaponAttackDamage(attacker, target, damage, weaponAnimTime, weapon);
            lastExternalWeaponDamageDelta = adjusted - damage;
            return adjusted;
        }

        public static string LastHitCustomMaterialId => CustomMaterialHitEffects.LastHitCustomMaterialId;

        public static string ConsumeKillingMaterialIdForEnemy(int enemyInstanceId)
            => CustomMaterialHitEffects.ConsumeKillingMaterialIdForEnemy(enemyInstanceId);


        internal static int OnCalculateAttackDamage(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            bool isEnemyFacingAwayFromPlayer,
            int weaponAnimTime,
            DaggerfallUnityItem weapon)
        {
            if (attacker == null || target == null)
                return 0;

            if (inCalculateAttackDamage)
            {
                CustomMaterialDefinition reentrantMat = weapon != null ? CustomMaterialRegistry.GetMaterialForItem(weapon) : null;
                bool reentrantDefCustom = EntityHasEquippedCustomMaterialArmor(target);
                return CalculateVanillaAttackDamage(attacker, target, isEnemyFacingAwayFromPlayer, weaponAnimTime, weapon, reentrantMat, reentrantDefCustom);
            }

            inCalculateAttackDamage = true;
            lastExternalWeaponDamageDelta = 0;
            CustomMaterialHitEffects.ResetLastRollState();
            try
            {
                CustomMaterialDefinition weaponMat = weapon != null ? CustomMaterialRegistry.GetMaterialForItem(weapon) : null;
                bool defenderHasCustomArmor = EntityHasEquippedCustomMaterialArmor(target);

                // Fast delegate chain whenever neither weapon nor defender armor involves a custom material.
                // Even when csf_combat_hud is active, we NEVER hijack CalculateAttackDamage for vanilla items;
                // OnCalculateSuccessfulHit passively records the attack roll instead.
                PlayerEntity player = GameManager.Instance?.PlayerEntity;
                bool recordPlayerHud = CombatToHitHudOverlay.IsOutgoingVisible && attacker == player;
                bool recordEnemyHud = CombatIncomingHudOverlay.IsVisible && target == player && attacker != player;

                if (weaponMat == null && !defenderHasCustomArmor)
                {
                    int vanillaDmg;
                    if (prevCalculateAttackDamage != null)
                        vanillaDmg = prevCalculateAttackDamage(attacker, target, isEnemyFacingAwayFromPlayer, weaponAnimTime, weapon);
                    else
                        vanillaDmg = CalculateVanillaAttackDamage(attacker, target, isEnemyFacingAwayFromPlayer, weaponAnimTime, weapon, null, false);

                    if (recordPlayerHud)
                    {
                        if (vanillaDmg == 0 && weapon != null && target.MinMetalToHit > (WeaponMaterialTypes)weapon.NativeMaterialValue)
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
                        else
                        {
                            RecordPlayerWeaponDamageBreakdown(player, target, weapon, null, isEnemyFacingAwayFromPlayer, Mathf.Max(0, vanillaDmg));
                        }
                    }
                    else if (recordEnemyHud)
                    {
                        RecordEnemyAttackSummaryOnFastPath(attacker as EnemyEntity, player, weapon, null, Mathf.Max(0, vanillaDmg));
                    }

                    return vanillaDmg;
                }


                int customDmg = CalculateVanillaAttackDamage(attacker, target, isEnemyFacingAwayFromPlayer, weaponAnimTime, weapon, weaponMat, defenderHasCustomArmor);
                if (recordPlayerHud)
                    RecordPlayerWeaponDamageBreakdown(player, target, weapon, weaponMat, isEnemyFacingAwayFromPlayer, Mathf.Max(0, customDmg));
                return customDmg;
            }
            finally
            {
                inCalculateAttackDamage = false;
            }
        }

        private static void RecordPlayerWeaponDamageBreakdown(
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

            int matDmg = 0;
            int careerEnemyDmg = FormulaHelper.GetBonusOrPenaltyByEnemyType(player, target);
            int customMatVsDmg = 0;
            string customMatName = weaponMat != null ? weaponMat.DisplayName : null;
            bool isSkeletonEdgedHalf = false;
            bool isSkeletonSilverDouble = false;

            if (weapon != null)
            {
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

            var defBreakdown = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(
                target, player, CombatToHitHudOverlay.LastAttackBodyPart, weapon);
            int backstabMod = isEnemyFacingAwayFromPlayer ? player.Skills.GetLiveSkillValue(DFCareer.Skills.Backstabbing) : 0;
            int maxSingleRoll = weapon != null ? weapon.GetBaseDamageMax() : FormulaHelper.CalculateHandToHandMaxDamage(player.Skills.GetLiveSkillValue(DFCareer.Skills.HandToHand));
            int maxNonBackstabDmg = Mathf.Max(1, maxSingleRoll + swingDmg + profDmg + raceDmg + strDmg + matDmg + careerEnemyDmg + customMatVsDmg - Mathf.Max(0, defBreakdown.TotalDamageReduction));
            bool backstabTriggered = isEnemyFacingAwayFromPlayer && backstabMod > 1 && finalDamage > maxNonBackstabDmg;
            string externalDmgProvider = lastExternalWeaponDamageDelta != 0
                ? (chainedAdjustWeaponAttackDamageProviderTitle ?? CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE))
                : null;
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
                CustomMatName = customMatName,
                DefBreakdown = defBreakdown,
                IsSkeletonEdgedHalf = isSkeletonEdgedHalf,
                IsSkeletonSilverDouble = isSkeletonSilverDouble,
                ExternalDamageDelta = lastExternalWeaponDamageDelta,
                ExternalDamageProvider = externalDmgProvider,
                BackstabMod = backstabMod,
                BackstabTriggered = backstabTriggered
            };
            CombatToHitHudOverlay.UpdateLastPlayerDamage(in damageCtx);
        }

        private static void RecordEnemyAttackSummaryOnFastPath(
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
            int armorRollMod = FormulaHelper.CalculateArmorToHit(player, bodyPart);
            var defBreakdown = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(player, enemy, bodyPart, weapon);

            // Check if AI actually used its weapon or discarded it for stronger natural monster attacks
            DaggerfallUnityItem effectiveWeapon = weapon;
            if (effectiveWeapon != null)
            {
                int wepAvg = (effectiveWeapon.GetBaseDamageMin() + effectiveWeapon.GetBaseDamageMax()) / 2;
                int unarmedAvg = (enemy.MobileEnemy.MinDamage + enemy.MobileEnemy.MaxDamage) / 2;
                if (unarmedAvg > wepAvg)
                    effectiveWeapon = null;
            }

            bool isMonsterMulti = effectiveWeapon == null && enemy.EntityType == EntityTypes.EnemyMonster;
            int reflexesChance = 50 - (10 * ((int)player.Reflexes - 2));
            int careerVsPlayer = FormulaHelper.GetBonusOrPenaltyByEnemyType(enemy, player);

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
            short fastSkillId = effectiveWeapon != null ? effectiveWeapon.GetWeaponSkillIDAsShort() : (short)DFCareer.Skills.HandToHand;
            existing.PlayerReflexesLabel = player.Reflexes.ToString();
            existing.PlayerReflexesChance = reflexesChance;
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
            existing.PlayerArmorRollMod = armorRollMod;
            existing.ArmorFormulaProvider = CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.CALCULATE_ARMOR_TO_HIT);
            existing.PlayerAvoidHitBioMod = player.BiographyAvoidHitMod;
            existing.ApplyPlayerDefenseBreakdown(defBreakdown);
            existing.AttackerStrengthDamageMod = effectiveWeapon != null ? FormulaHelper.DamageModifier(enemy.Stats.LiveStrength) : 0;
            existing.WeaponMaterialDamageMod = effectiveWeapon != null ? effectiveWeapon.GetWeaponMaterialModifier() : 0;
            existing.EnemyCareerVsPlayerDamageMod = careerVsPlayer;
            existing.ExternalDamageDelta = lastExternalWeaponDamageDelta;
            existing.ExternalDamageProvider = lastExternalWeaponDamageDelta != 0
                ? (chainedAdjustWeaponAttackDamageProviderTitle ?? CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE))
                : null;
            existing.DamageDealt = finalDamage;
            if (finalDamage > 0)
                existing.IsHit = true;

            CombatIncomingHudOverlay.RecordLastEnemyAttack(existing);
        }
        private static bool EntityHasEquippedCustomMaterialArmor(DaggerfallEntity entity)
        {
            if (!CustomMaterialRegistry.HasAnyMaterials)
                return false;

            DaggerfallUnityItem[] equipTable = entity?.ItemEquipTable?.EquipTable;
            if (equipTable == null)
                return false;


            for (int i = 0; i < equipTable.Length; i++)
            {
                DaggerfallUnityItem item = equipTable[i];
                if (item != null && item.currentCondition > 0 && (item.ItemGroup == ItemGroups.Armor || item.IsShield))
                {
                    if (CustomMaterialRegistry.GetMaterialForItem(item) != null)
                        return true;
                }
            }
            return false;
        }

        private static int CalculateVanillaAttackDamage(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            bool isEnemyFacingAwayFromPlayer,
            int weaponAnimTime,
            DaggerfallUnityItem weapon,
            CustomMaterialDefinition weaponMat,
            bool defenderHasCustomArmor)
        {
            int damageModifiers = 0;
            int damage = 0;
            int chanceToHitMod = 0;
            int backstabChance = 0;
            LastPlayerAttackSnapshot snap = default(LastPlayerAttackSnapshot);
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            short skillID = 0;
            EnemyEntity AIAttacker = attacker as EnemyEntity;

            if (AIAttacker != null && weapon != null)
            {
                int weaponAverage = (weapon.GetBaseDamageMin() + weapon.GetBaseDamageMax()) / 2;
                int noWeaponAverage = (AIAttacker.MobileEnemy.MinDamage + AIAttacker.MobileEnemy.MaxDamage) / 2;
                if (noWeaponAverage > weaponAverage)
                {
                    weapon = null;
                    weaponMat = null;
                }
            }

            bool tierBypassedByMaterial = false;
            if (weapon != null)
            {
                bool blockedByMaterial = weaponMat != null
                    ? !CustomMaterialTargetResolver.CanMaterialHitTarget(weaponMat, target)
                    : target.MinMetalToHit > (WeaponMaterialTypes)weapon.NativeMaterialValue;

                if (!blockedByMaterial && weaponMat != null && target.MinMetalToHit > weaponMat.EquivalentTier)
                    tierBypassedByMaterial = true;

                if (blockedByMaterial)
                {
                    if (attacker == player)
                    {
                        if (DaggerfallUI.Instance != null)
                            DaggerfallUI.Instance.PopupMessage(TextManager.Instance.GetLocalizedText("materialIneffective"));

                        if (CombatToHitHudOverlay.IsOutgoingVisible)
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
                    return 0;
                }
                skillID = weapon.GetWeaponSkillIDAsShort();
            }
            else
            {
                skillID = (short)DFCareer.Skills.HandToHand;
            }
            chanceToHitMod = attacker.Skills.GetLiveSkillValue(skillID);
            string swingDirLabel = "None";
            int swingToHitMod = 0;
            if (attacker == player)
            {
                FPSWeapon screenWep = GameManager.Instance?.WeaponManager?.ScreenWeapon;
                if (screenWep != null)
                    swingDirLabel = GetCachedWeaponStateName(screenWep.WeaponState);
                var swingMods = FormulaHelper.CalculateSwingModifiers(screenWep);
                damageModifiers += swingMods.damageMod;
                swingToHitMod = swingMods.toHitMod;
                chanceToHitMod += swingMods.toHitMod;
                var proficiencyMods = FormulaHelper.CalculateProficiencyModifiers(attacker, weapon);
                damageModifiers += proficiencyMods.damageMod;
                chanceToHitMod += proficiencyMods.toHitMod;
                var racialMods = FormulaHelper.CalculateRacialModifiers(attacker, weapon, player);
                damageModifiers += racialMods.damageMod;
                chanceToHitMod += racialMods.toHitMod;
                backstabChance = FormulaHelper.CalculateBackstabChance(player, null, isEnemyFacingAwayFromPlayer);
                chanceToHitMod += backstabChance;
            }
            int struckBodyPart = FormulaHelper.CalculateStruckBodyPart();
            int matTargetToHitMod = 0;
            if (skillID == (short)DFCareer.Skills.HandToHand)
            {
                if (attacker == player || (AIAttacker != null && AIAttacker.EntityType == EntityTypes.EnemyClass))
                {
                    var defBreakdown = defenderHasCustomArmor
                        ? CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(target, attacker, struckBodyPart, null)
                        : default(CustomMaterialDefenseResolver.PhysicalDefenseBreakdown);
                    int defenseToHitMod = defBreakdown.TotalToHitMod;
                    matTargetToHitMod = defenseToHitMod;
                    bool hitSuccess = EvaluateAndRecordHit(
                        attacker, target, chanceToHitMod + defenseToHitMod, struckBodyPart,
                        swingDirLabel, swingToHitMod, 0, null, defBreakdown,
                        0, null, backstabChance, out snap);
                    if (attacker == player)
                        snap.WeaponName = LABEL_UNARMED_HAND_TO_HAND;
                    if (hitSuccess)
                    {
                        damage = FormulaHelper.CalculateHandToHandAttackDamage(attacker, target, damageModifiers, attacker == player);
                        int preBackstabDmg = damage;
                        damage = FormulaHelper.CalculateBackstabDamage(damage, backstabChance);
                        bool backstabTriggered = backstabChance > 1 && preBackstabDmg > 0 && damage >= preBackstabDmg * 3;
                        if (damage > 0 && defenderHasCustomArmor)
                            damage = Mathf.Max(0, damage - defBreakdown.TotalDamageReduction);
                        if (attacker == player)
                        {
                            snap.BackstabTriggered = backstabTriggered;
                            snap.ApplyDamageDefenseBreakdown(defBreakdown);
                        }
                    }
                    if (attacker == player)
                    {
                        snap.DamageDealt = Mathf.Max(0, damage);
                        CombatToHitHudOverlay.RecordLastPlayerAttack(snap);
                    }
                    else if (target == player && CombatIncomingHudOverlay.IsVisible)
                    {
                        LastEnemyAttackSnapshot prevHit = CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest();
                        var enemySnap = new LastEnemyAttackSnapshot
                        {
                            HasAttack = true,
                            IsIneffectiveMaterial = false,
                            AttackerName = (attacker as EnemyEntity)?.Name ?? attacker.Name ?? LABEL_DEFAULT_ENEMY,
                            AttackSourceName = LABEL_UNARMED_HAND_TO_HAND,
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
                            PlayerArmorRollMod = FormulaHelper.CalculateArmorToHit(player, struckBodyPart),
                            ArmorFormulaProvider = CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.CALCULATE_ARMOR_TO_HIT),
                            PlayerAvoidHitBioMod = player.BiographyAvoidHitMod,
                            WeaponAdjHitDelta = prevHit.WeaponAdjHitDelta,
                            WeaponAdjHitProvider = prevHit.WeaponAdjHitProvider,
                            SuccessfulHitProvider = prevHit.SuccessfulHitProvider,
                            FinalClampedChance = prevHit.FinalClampedChance,
                            RolledValue = prevHit.RolledValue,
                            EnemyCareerVsPlayerDamageMod = FormulaHelper.GetBonusOrPenaltyByEnemyType(attacker, target),
                            ExternalDamageDelta = lastExternalWeaponDamageDelta,
                            ExternalDamageProvider = lastExternalWeaponDamageDelta != 0
                                ? (chainedAdjustWeaponAttackDamageProviderTitle ?? CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE))
                                : null,
                            IsHit = hitSuccess,
                            DamageDealt = Mathf.Max(0, damage)
                        };
                        enemySnap.ApplyPlayerDefenseBreakdown(defBreakdown);
                        CombatIncomingHudOverlay.RecordLastEnemyAttack(enemySnap);
                    }
                }
                else if (AIAttacker != null)
                {
                    int minBaseDamage = 0;
                    int maxBaseDamage = 0;
                    int attackNumber = 0;
                    var defBreakdown = defenderHasCustomArmor
                        ? CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(target, attacker, struckBodyPart, null)
                        : default(CustomMaterialDefenseResolver.PhysicalDefenseBreakdown);
                    int defenseToHitMod = defBreakdown.TotalToHitMod;
                    int activeAttackCount = 0;
                    int hitsLanded = 0;
                    bool allEvadedByReflexes = true;
                    bool recordMonsterSlots = target == player && CombatIncomingHudOverlay.IsVisible;
                    System.Collections.Generic.List<string> slotRollEntries = recordMonsterSlots ? new System.Collections.Generic.List<string>(3) : null;
                    System.Collections.Generic.List<string> slotDmgEntries = recordMonsterSlots ? new System.Collections.Generic.List<string>(3) : null;

                    while (attackNumber < 3)
                    {
                        if (attackNumber == 0)
                        {
                            minBaseDamage = AIAttacker.MobileEnemy.MinDamage;
                            maxBaseDamage = AIAttacker.MobileEnemy.MaxDamage;
                        }
                        else if (attackNumber == 1)
                        {
                            minBaseDamage = AIAttacker.MobileEnemy.MinDamage2;
                            maxBaseDamage = AIAttacker.MobileEnemy.MaxDamage2;
                        }
                        else if (attackNumber == 2)
                        {
                            minBaseDamage = AIAttacker.MobileEnemy.MinDamage3;
                            maxBaseDamage = AIAttacker.MobileEnemy.MaxDamage3;
                        }
                        if (minBaseDamage > 0)
                            activeAttackCount++;

                        int reflexesChance = player != null ? 50 - (10 * ((int)player.Reflexes - 2)) : 50;
                        int hitDamage = 0;
                        bool passedReflexes = minBaseDamage > 0 && (DFRandom.rand() % 100 < reflexesChance);
                        if (passedReflexes)
                            allEvadedByReflexes = false;

                        if (passedReflexes)
                        {
                            bool slotHit = FormulaHelper.CalculateSuccessfulHit(attacker, target, chanceToHitMod + defenseToHitMod, struckBodyPart);
                            int slotRollVal = recordMonsterSlots ? CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest().RolledValue : 0;
                            if (slotHit)
                            {
                                hitsLanded++;
                                hitDamage = UnityEngine.Random.Range(minBaseDamage, maxBaseDamage + 1);
                                if (hitDamage > 0)
                                    FormulaHelper.OnMonsterHit(AIAttacker, target, hitDamage);
                                damage += hitDamage;
                                if (recordMonsterSlots)
                                {
                                    slotRollEntries.Add($"#{activeAttackCount}: {slotRollVal} (HIT)");
                                    slotDmgEntries.Add($"#{activeAttackCount}: {hitDamage}");
                                }
                            }
                            else if (recordMonsterSlots)
                            {
                                slotRollEntries.Add($"#{activeAttackCount}: {slotRollVal} (MISS)");
                                slotDmgEntries.Add($"#{activeAttackCount}: Missed");
                            }
                        }
                        else if (minBaseDamage > 0 && recordMonsterSlots)
                        {
                            slotRollEntries.Add($"#{activeAttackCount}: Reflexes (EVADED)");
                            slotDmgEntries.Add($"#{activeAttackCount}: Evaded");
                        }

                        if (hitDamage > 0)
                            damage += FormulaHelper.GetBonusOrPenaltyByEnemyType(attacker, target);
                        ++attackNumber;
                    }
                    if (damage > 0 && defenderHasCustomArmor)
                        damage = Mathf.Max(0, damage - defBreakdown.TotalDamageReduction);

                    if (recordMonsterSlots)
                    {
                        LastEnemyAttackSnapshot prevHit = CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest();
                        var enemySnap = new LastEnemyAttackSnapshot
                        {
                            HasAttack = true,
                            AttackerName = AIAttacker.Name ?? "Monster",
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
                            AttackerEnchantHitMod = attacker.ChanceToHitModifier,
                            AgiDiffHitMod = (attacker.Stats.LiveAgility - player.Stats.LiveAgility) / 10,
                            LuckDiffHitMod = (attacker.Stats.LiveLuck - player.Stats.LiveLuck) / 10,
                            PlayerDodgeHitMod = -(player.Skills.GetLiveSkillValue(DFCareer.Skills.Dodging) / 4),
                            BaseAdjustmentHitMod = -50 + player.BiographyAvoidHitMod,
                            AdrenalineHitMod = FormulaHelper.CalculateAdrenalineRushToHit(attacker, player),
                            PlayerArmorRollMod = FormulaHelper.CalculateArmorToHit(player, struckBodyPart),
                            ArmorFormulaProvider = CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.CALCULATE_ARMOR_TO_HIT),
                            PlayerAvoidHitBioMod = player.BiographyAvoidHitMod,
                            FinalClampedChance = prevHit.FinalClampedChance,
                            RolledValue = prevHit.RolledValue,
                            EnemyCareerVsPlayerDamageMod = FormulaHelper.GetBonusOrPenaltyByEnemyType(attacker, target),
                            ExternalDamageDelta = lastExternalWeaponDamageDelta,
                            ExternalDamageProvider = lastExternalWeaponDamageDelta != 0
                                ? (chainedAdjustWeaponAttackDamageProviderTitle ?? CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE))
                                : null,
                            IsHit = hitsLanded > 0,
                            DamageDealt = Mathf.Max(0, damage)
                        };
                        enemySnap.ApplyPlayerDefenseBreakdown(defBreakdown);
                        CombatIncomingHudOverlay.RecordLastEnemyAttack(enemySnap);
                    }
                }
            }
            else if (weapon != null)
            {
                int weaponVsTargetHit = 0;
                string weaponMatSource = weaponMat != null ? weaponMat.DisplayName : null;
                if (weaponMat != null)
                {
                    chanceToHitMod += weaponMat.EffectiveToHitModifier;
                    weaponVsTargetHit = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(weaponMat.ToHitVsTarget, target);
                    chanceToHitMod += weaponVsTargetHit;
                    matTargetToHitMod += weaponVsTargetHit;
                }
                else
                {
                    chanceToHitMod += FormulaHelper.CalculateWeaponToHit(weapon);
                }
                var defBreakdown = defenderHasCustomArmor
                    ? CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(target, attacker, struckBodyPart, weapon)
                    : default(CustomMaterialDefenseResolver.PhysicalDefenseBreakdown);
                if (defenderHasCustomArmor)
                {
                    chanceToHitMod += defBreakdown.TotalToHitMod;
                    matTargetToHitMod += defBreakdown.TotalToHitMod;
                }
                int preAdjHitMod = chanceToHitMod;
                chanceToHitMod = FormulaHelper.AdjustWeaponHitChanceMod(attacker, target, chanceToHitMod, weaponAnimTime, weapon);
                int weaponAdjHitDelta = chanceToHitMod - preAdjHitMod;
                string weaponAdjHitProvider = weaponAdjHitDelta != 0
                    ? CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD)
                    : null;

                bool hitSuccess = EvaluateAndRecordHit(
                    attacker, target, chanceToHitMod, struckBodyPart,
                    swingDirLabel, swingToHitMod,
                    weaponVsTargetHit, weaponMatSource,
                    defBreakdown,
                    weaponAdjHitDelta, weaponAdjHitProvider,
                    backstabChance, out snap);
                if (attacker == player)
                    snap.WeaponName = weapon.shortName;
                if (hitSuccess)
                {
                    damage = FormulaHelper.CalculateWeaponAttackDamage(attacker, target, damageModifiers, weaponAnimTime, weapon);
                    int customMatVsDmg = 0;
                    if (weaponMat != null)
                    {
                        // Vanilla CalculateWeaponAttackDamage added weapon.GetWeaponMaterialModifier() which is 0 for >= 10;
                        // apply custom DamageModifier + DamageVsTarget cleanly.
                        damage += weaponMat.DamageModifier;
                        customMatVsDmg = CustomMaterialTargetResolver.ResolveTargetDictionaryValue(weaponMat.DamageVsTarget, target);
                        damage += customMatVsDmg;
                        if (damage < 1)
                            damage = 1;
                    }
                    int preBackstabDmg = damage;
                    damage = FormulaHelper.CalculateBackstabDamage(damage, backstabChance);
                    bool backstabTriggered = backstabChance > 1 && preBackstabDmg > 0 && damage >= preBackstabDmg * 3;
                    if (damage > 0 && defenderHasCustomArmor)
                        damage = Mathf.Max(0, damage - defBreakdown.TotalDamageReduction);
                    if (damage > 0 && weaponMat != null)
                        CustomMaterialHitEffects.HandleCustomMaterialWeaponHitEffects(attacker, target, weaponMat);

                    if (attacker == player)
                    {
                        bool isSkeleton = target is EnemyEntity enemyTarget && enemyTarget.CareerIndex == (int)MonsterCareers.SkeletalWarrior;
                        snap.TierBypassedByMaterial = tierBypassedByMaterial;
                        snap.CustomMaterialVsDamage = customMatVsDmg;
                        snap.CustomMaterialName = weaponMatSource;
                        snap.BackstabTriggered = backstabTriggered;
                        snap.ApplyDamageDefenseBreakdown(defBreakdown);
                        snap.IsSkeletonEdgedHalf = isSkeleton && (weapon.flags & 0x10) == 0;
                        snap.IsSkeletonSilverDouble = isSkeleton && weapon.NativeMaterialValue == (int)WeaponMaterialTypes.Silver;
                        snap.OnHitPoisonName = CustomMaterialHitEffects.lastRolledPoisonName;
                        snap.OnHitPoisonSucceeded = CustomMaterialHitEffects.lastRolledPoisonSucceeded;
                        snap.OnHitEffectName = CustomMaterialHitEffects.lastRolledEffectName;
                        snap.OnHitEffectSucceeded = CustomMaterialHitEffects.lastRolledEffectSucceeded;
                        snap.CustomPropsAwareness = CombatHudFormatter.FormatCustomPropertiesAwareness(weaponMat, target, struckBodyPart);
                        snap.ExternalDamageDelta = lastExternalWeaponDamageDelta;
                        snap.ExternalDamageProvider = lastExternalWeaponDamageDelta != 0
                            ? (chainedAdjustWeaponAttackDamageProviderTitle ?? CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE))
                            : null;
                    }
                }
                if (weaponMat != null && !weaponMat.AllowPoison && weapon.poisonType != Poisons.None)
                {
                    weapon.poisonType = Poisons.None;
                    if (attacker == player)
                        snap.PoisonSuppressedByMaterial = true;
                }
                if (damage > 0 && weapon.poisonType != Poisons.None)
                {
                    FormulaHelper.InflictPoison(attacker, target, weapon.poisonType, false);
                    weapon.poisonType = Poisons.None;
                }
            }
            damage = Mathf.Max(0, damage);
            if (attacker == player && skillID != (short)DFCareer.Skills.HandToHand && weapon != null)
            {
                snap.DamageDealt = damage;
                CombatToHitHudOverlay.RecordLastPlayerAttack(snap);
            }
            else if (target == player && skillID != (short)DFCareer.Skills.HandToHand && weapon != null && CombatIncomingHudOverlay.IsVisible)
            {
                LastEnemyAttackSnapshot prevHit = CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest();
                var defBreakdown = defenderHasCustomArmor
                    ? CustomMaterialDefenseResolver.ComputeDefenderPhysicalDefenseBreakdown(player, attacker, struckBodyPart, weapon)
                    : default(CustomMaterialDefenseResolver.PhysicalDefenseBreakdown);
                int wepMatHit = weaponMat != null ? weaponMat.EffectiveToHitModifier : FormulaHelper.CalculateWeaponToHit(weapon);
                int wepVsTargetHit = weaponMat != null ? CustomMaterialTargetResolver.ResolveTargetDictionaryValue(weaponMat.ToHitVsTarget, player) : 0;
                int wepMatDmg = weaponMat != null ? weaponMat.DamageModifier : weapon.GetWeaponMaterialModifier();
                int wepVsTargetDmg = weaponMat != null ? CustomMaterialTargetResolver.ResolveTargetDictionaryValue(weaponMat.DamageVsTarget, player) : 0;

                var enemySnap = new LastEnemyAttackSnapshot
                {
                    HasAttack = true,
                    IsIneffectiveMaterial = false,
                    AttackerName = (attacker as EnemyEntity)?.Name ?? attacker.Name ?? LABEL_DEFAULT_ENEMY,
                    AttackSourceName = weapon.shortName,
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
                    AttackerStrengthDamageMod = FormulaHelper.DamageModifier(attacker.Stats.LiveStrength),
                    WeaponMaterialDamageMod = wepMatDmg,
                    EnemyCareerVsPlayerDamageMod = FormulaHelper.GetBonusOrPenaltyByEnemyType(attacker, player),
                    EnemyWeaponVsPlayerDamageMod = wepVsTargetDmg,
                    CustomPropsAwareness = CombatHudFormatter.FormatCustomPropertiesAwareness(weaponMat, player, struckBodyPart),
                    ExternalDamageDelta = lastExternalWeaponDamageDelta,
                    ExternalDamageProvider = lastExternalWeaponDamageDelta != 0
                        ? (chainedAdjustWeaponAttackDamageProviderTitle ?? CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.ADJUST_WEAPON_ATTACK_DAMAGE))
                        : null,
                    DamageDealt = damage,
                    IsHit = damage > 0 || prevHit.IsHit
                };
                enemySnap.ApplyPlayerDefenseBreakdown(defBreakdown);
                CombatIncomingHudOverlay.RecordLastEnemyAttack(enemySnap);
            }
            FormulaHelper.DamageEquipment(attacker, target, damage, weapon, struckBodyPart);
            return damage;
        }
        internal static bool OnCalculateSuccessfulHit(DaggerfallEntity attacker, DaggerfallEntity target, int chanceToHitMod, int struckBodyPart)
        {
            if (attacker == null || target == null)
                return false;
            if (inCalculateSuccessfulHit)
            {
                int fallbackChance = chanceToHitMod
                + FormulaHelper.CalculateArmorToHit(target, struckBodyPart)
                + FormulaHelper.CalculateAdrenalineRushToHit(attacker, target)
                + attacker.ChanceToHitModifier
                + FormulaHelper.CalculateStatsToHit(attacker, target)
                + FormulaHelper.CalculateSkillsToHit(attacker, target)
                + FormulaHelper.CalculateAdjustmentsToHit(attacker, target);
                fallbackChance = Mathf.Clamp(fallbackChance, 3, 97);
                return UnityEngine.Random.Range(1, 101) <= fallbackChance;
            }
            inCalculateSuccessfulHit = true;
            try
            {
                PlayerEntity player = GameManager.Instance?.PlayerEntity;
                bool recordPlayerForHud = CombatToHitHudOverlay.IsOutgoingVisible && attacker == player;
                bool recordEnemyForHud = CombatIncomingHudOverlay.IsVisible && target == player && attacker != player;
                if (!recordPlayerForHud && !recordEnemyForHud && prevCalculateSuccessfulHit != null)
                    return prevCalculateSuccessfulHit(attacker, target, chanceToHitMod, struckBodyPart);
                FPSWeapon screenWep = GameManager.Instance?.WeaponManager?.ScreenWeapon;
                string swingDirLabel = (attacker == player && screenWep != null) ? GetCachedWeaponStateName(screenWep.WeaponState) : "None";
                int swingToHitMod = (attacker == player) ? FormulaHelper.CalculateSwingModifiers(screenWep).toHitMod : 0;
                string externalAdjHitProvider = CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.ADJUST_WEAPON_HIT_CHANCE_MOD);
                bool isHit = EvaluateAndRecordHit(
                    attacker, target, chanceToHitMod, struckBodyPart,
                    swingDirLabel, swingToHitMod, 0, null, default(CustomMaterialDefenseResolver.PhysicalDefenseBreakdown),
                    0, externalAdjHitProvider, 0, out LastPlayerAttackSnapshot snap,
                    allowDelegateToPrev: true);
                if (recordPlayerForHud)
                    CombatToHitHudOverlay.RecordLastPlayerAttack(snap);
                return isHit;
            }
            finally
            {
                inCalculateSuccessfulHit = false;
            }
        }
        private static bool EvaluateAndRecordHit(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            int chanceToHitMod,
            int struckBodyPart,
            string swingDirection,
            int swingToHitMod,
            int weaponVsTargetHitMod,
            string weaponMatSource,
            CustomMaterialDefenseResolver.PhysicalDefenseBreakdown defBreakdown,
            int weaponAdjHitDelta,
            string weaponAdjHitProvider,
            int backstabMod,
            out LastPlayerAttackSnapshot snapshot,
            bool allowDelegateToPrev = false)
        {
            snapshot = default(LastPlayerAttackSnapshot);
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (attacker != player)
            {
                int npcArmorMod = FormulaHelper.CalculateArmorToHit(target, struckBodyPart);
                int npcAdrenalineMod = FormulaHelper.CalculateAdrenalineRushToHit(attacker, target);
                int npcEnchantMod = attacker.ChanceToHitModifier;
                int npcStatsMod = FormulaHelper.CalculateStatsToHit(attacker, target);
                int npcSkillsMod = FormulaHelper.CalculateSkillsToHit(attacker, target);
                int npcAdjustmentsMod = FormulaHelper.CalculateAdjustmentsToHit(attacker, target);
                int npcFinalChance = Mathf.Clamp(
                    chanceToHitMod + npcArmorMod + npcAdrenalineMod + npcEnchantMod + npcStatsMod + npcSkillsMod + npcAdjustmentsMod,
                    3, 97);
                int npcRoll = UnityEngine.Random.Range(1, 101);
                bool npcIsHit = npcRoll <= npcFinalChance;
                bool npcDelegated = allowDelegateToPrev && prevCalculateSuccessfulHit != null;
                if (npcDelegated)
                    npcIsHit = prevCalculateSuccessfulHit(attacker, target, chanceToHitMod, struckBodyPart);

                if (target == player && CombatIncomingHudOverlay.IsVisible)
                {
                    int npcRawUnclamped = chanceToHitMod + npcArmorMod + npcAdrenalineMod + npcEnchantMod + npcStatsMod + npcSkillsMod + npcAdjustmentsMod;
                    var enemyHitSnap = new LastEnemyAttackSnapshot
                    {
                        HasAttack = true,
                        IsIneffectiveMaterial = false,
                        AttackerName = (attacker as EnemyEntity)?.Name ?? attacker.Name ?? LABEL_DEFAULT_ENEMY,
                        BodyPart = struckBodyPart,
                        PreAcHitChance = npcRawUnclamped - npcArmorMod,
                        AttackerSkillValue = chanceToHitMod,
                        AttackerEnchantHitMod = npcEnchantMod,
                        AgiDiffHitMod = (attacker.Stats.LiveAgility - player.Stats.LiveAgility) / 10,
                        LuckDiffHitMod = (attacker.Stats.LiveLuck - player.Stats.LiveLuck) / 10,
                        PlayerDodgeHitMod = -(player.Skills.GetLiveSkillValue(DFCareer.Skills.Dodging) / 4),
                        BaseAdjustmentHitMod = npcAdjustmentsMod,
                        AdrenalineHitMod = npcAdrenalineMod,
                        PlayerArmorRollMod = npcArmorMod,
                        ArmorFormulaProvider = CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.CALCULATE_ARMOR_TO_HIT),
                        PlayerAvoidHitBioMod = player.BiographyAvoidHitMod,
                        WeaponAdjHitDelta = weaponAdjHitDelta,
                        WeaponAdjHitProvider = weaponAdjHitProvider,
                        SuccessfulHitProvider = npcDelegated ? chainedSuccessfulHitProviderTitle : null,
                        FinalClampedChance = npcFinalChance,
                        RolledValue = npcRoll,
                        IsHit = npcIsHit
                    };
                    CombatIncomingHudOverlay.RecordLastEnemyAttack(enemyHitSnap);
                }

                return npcIsHit;
            }
            int armorMod = FormulaHelper.CalculateArmorToHit(target, struckBodyPart);
            int adrenalineMod = FormulaHelper.CalculateAdrenalineRushToHit(attacker, target);
            int enchantMod = attacker.ChanceToHitModifier;
            int statsMod = FormulaHelper.CalculateStatsToHit(attacker, target);
            int adjustmentsMod = FormulaHelper.CalculateAdjustmentsToHit(attacker, target);
            // Evaluate dodging & critical strike using DFU's exact logic so we capture the exact CritStrike roll
            int critMod = 0;
            int critSkill = attacker.Skills.GetLiveSkillValue(DFCareer.Skills.CriticalStrike);
            bool critRolled = critSkill > 0;
            if (critRolled && UnityEngine.Random.Range(1, 101) <= critSkill)
                critMod = critSkill / 10;
            int skillsMod = -(target.Skills.GetLiveSkillValue(DFCareer.Skills.Dodging) / 4) + critMod;
            int finalChance = Mathf.Clamp(
                chanceToHitMod + armorMod + adrenalineMod + enchantMod + statsMod + skillsMod + adjustmentsMod,
                3, 97);
            int roll = UnityEngine.Random.Range(1, 101);
            bool isHit = roll <= finalChance;
            bool delegatedToExternal = allowDelegateToPrev && prevCalculateSuccessfulHit != null;
            if (delegatedToExternal)
            {
                isHit = prevCalculateSuccessfulHit(attacker, target, chanceToHitMod, struckBodyPart);
            }
            int specialAccuracySum = weaponVsTargetHitMod + defBreakdown.TotalToHitMod + weaponAdjHitDelta +
                                     backstabMod + adrenalineMod + critMod;
            int rawUnclampedChance = chanceToHitMod + armorMod + adrenalineMod + enchantMod + statsMod + skillsMod + adjustmentsMod;
            int preSwingPreAcChance = rawUnclampedChance - armorMod - swingToHitMod - specialAccuracySum;

            snapshot = new LastPlayerAttackSnapshot
            {
                HasAttack = true,
                TargetName = (target as EnemyEntity)?.Name ?? target.Name ?? LABEL_DEFAULT_TARGET,
                SwingDirection = swingDirection,
                SwingToHitMod = swingToHitMod,
                BodyPart = struckBodyPart,
                PreSwingPreAcChance = preSwingPreAcChance,
                TargetArmorMod = armorMod,
                ArmorFormulaProvider = CombatToHitHudOverlay.GetFormulaOverrideProviderTitle(FormulaHookNames.CALCULATE_ARMOR_TO_HIT),
                MaterialTargetToHitMod = weaponVsTargetHitMod + defBreakdown.TotalToHitMod,
                WeaponVsTargetHitMod = weaponVsTargetHitMod,
                WeaponMatSource = weaponMatSource,
                DefenderEvadeHitMod = defBreakdown.TotalToHitMod,
                DefenderTargetEvadeHitMod = defBreakdown.TargetToHitMod,
                DefenderWeaponTypeEvadeHitMod = defBreakdown.WeaponTypeToHitMod,
                DefenderWeaponMatEvadeHitMod = defBreakdown.WeaponMaterialToHitMod,
                DefenderArmorSource = defBreakdown.ContributingMaterials,
                WeaponAdjHitDelta = weaponAdjHitDelta,
                WeaponAdjHitProvider = weaponAdjHitProvider,
                SuccessfulHitProvider = delegatedToExternal ? chainedSuccessfulHitProviderTitle : null,
                BackstabMod = backstabMod,
                AdrenalineMod = adrenalineMod,
                CritStrikeRolled = critRolled,
                CritStrikeMod = critMod,
                FinalClampedChance = finalChance,
                RolledValue = roll,
                IsHit = isHit,
                DamageDealt = 0
            };
            return isHit;
        }
    }
}
