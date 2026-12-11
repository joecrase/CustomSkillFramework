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
        private static bool inCalculateAttackDamage = false;
        private static bool inCalculateSuccessfulHit = false;
        private static string lastHitCustomMaterialId = null;
        private static int lastHitTargetInstanceId = 0;

        internal static Func<DaggerfallEntity, DaggerfallEntity, bool, int, DaggerfallUnityItem, int> prevCalculateAttackDamage;
        internal static Func<DaggerfallEntity, DaggerfallEntity, int, int, bool> prevCalculateSuccessfulHit;
        internal static string chainedAttackDamageProviderTitle = null;
        internal static string chainedSuccessfulHitProviderTitle = null;

        public static string LastHitCustomMaterialId => lastHitCustomMaterialId;

        public static string ConsumeKillingMaterialIdForEnemy(int enemyInstanceId)
        {
            if (lastHitTargetInstanceId == enemyInstanceId && !string.IsNullOrEmpty(lastHitCustomMaterialId))
            {
                string matId = lastHitCustomMaterialId;
                lastHitCustomMaterialId = null;
                lastHitTargetInstanceId = 0;
                return matId;
            }
            return null;
        }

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
            try
            {
                CustomMaterialDefinition weaponMat = weapon != null ? CustomMaterialRegistry.GetMaterialForItem(weapon) : null;
                bool defenderHasCustomArmor = EntityHasEquippedCustomMaterialArmor(target);

                // Fast delegate chain whenever neither weapon nor defender armor involves a custom material.
                // Even when csf_hit_hud is active, we NEVER hijack CalculateAttackDamage for vanilla items;
                // OnCalculateSuccessfulHit passively records the player's attack roll instead.
                PlayerEntity player = GameManager.Instance?.PlayerEntity;
                bool recordPlayerHud = CombatToHitHudOverlay.IsVisible && attacker == player;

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
                                TargetName = (target as EnemyEntity)?.Name ?? target.Name ?? "Target",
                                WeaponName = weapon.shortName,
                                IsHit = false,
                                DamageDealt = 0
                            });
                        }
                        else
                        {
                            RecordPlayerWeaponDamageBreakdown(player, target, weapon, null, Mathf.Max(0, vanillaDmg));
                        }
                    }

                    return vanillaDmg;
                }

                int customDmg = CalculateVanillaAttackDamage(attacker, target, isEnemyFacingAwayFromPlayer, weaponAnimTime, weapon, weaponMat, defenderHasCustomArmor);
                if (recordPlayerHud)
                    RecordPlayerWeaponDamageBreakdown(player, target, weapon, weaponMat, Mathf.Max(0, customDmg));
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
            int finalDamage)
        {
            if (player == null)
                return;

            string wepName = weapon != null ? weapon.shortName : "Unarmed (Hand-to-Hand)";
            int strDmg = FormulaHelper.DamageModifier(player.Stats.LiveStrength);
            int swingDmg = FormulaHelper.CalculateSwingModifiers(GameManager.Instance?.WeaponManager?.ScreenWeapon).damageMod;
            int profDmg = FormulaHelper.CalculateProficiencyModifiers(player, weapon).damageMod;
            int raceDmg = FormulaHelper.CalculateRacialModifiers(player, weapon, player).damageMod;

            int matDmg = 0;
            int targetVsDmg = FormulaHelper.GetBonusOrPenaltyByEnemyType(player, target);
            if (weapon != null)
            {
                if (weaponMat != null)
                {
                    matDmg = weaponMat.DamageModifier;
                    targetVsDmg += CustomMaterialCombatResolver.ResolveTargetDictionaryValue(weaponMat.DamageVsTarget, target);
                }
                else
                {
                    matDmg = weapon.GetWeaponMaterialModifier();
                }
            }

            CombatToHitHudOverlay.UpdateLastPlayerDamage(
                finalDamage,
                wepName,
                strDmg,
                matDmg,
                swingDmg,
                profDmg + raceDmg,
                targetVsDmg);
        }

        private static bool EntityHasEquippedCustomMaterialArmor(DaggerfallEntity entity)
        {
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

            if (weapon != null)
            {
                bool blockedByMaterial = weaponMat != null
                    ? !CustomMaterialCombatResolver.CanMaterialHitTarget(weaponMat, target)
                    : target.MinMetalToHit > (WeaponMaterialTypes)weapon.NativeMaterialValue;

                if (blockedByMaterial)
                {
                    if (attacker == player)
                    {
                        if (DaggerfallUI.Instance != null)
                            DaggerfallUI.Instance.PopupMessage(TextManager.Instance.GetLocalizedText("materialIneffective"));

                        if (CombatToHitHudOverlay.IsVisible)
                        {
                            CombatToHitHudOverlay.RecordLastPlayerAttack(new LastPlayerAttackSnapshot
                            {
                                HasAttack = true,
                                IsIneffectiveMaterial = true,
                                RequiredMaterialTier = target.MinMetalToHit.ToString(),
                                TargetName = (target as EnemyEntity)?.Name ?? target.Name ?? "Target",
                                WeaponName = weapon.shortName,
                                IsHit = false,
                                DamageDealt = 0
                            });
                        }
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
                    swingDirLabel = screenWep.WeaponState.ToString();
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
                    int defenseToHitMod = defenderHasCustomArmor
                    ? CustomMaterialCombatResolver.ComputeDefenderPhysicalToHitMod(target, attacker, struckBodyPart)
                    : 0;
                    matTargetToHitMod = defenseToHitMod;
                    bool hitSuccess = EvaluateAndRecordHit(
                    attacker, target, chanceToHitMod + defenseToHitMod, struckBodyPart,
                    swingDirLabel, swingToHitMod, matTargetToHitMod, backstabChance, out snap);
                    if (hitSuccess)
                    {
                        damage = FormulaHelper.CalculateHandToHandAttackDamage(attacker, target, damageModifiers, attacker == player);
                        damage = FormulaHelper.CalculateBackstabDamage(damage, backstabChance);
                        if (damage > 0 && defenderHasCustomArmor)
                            damage = Mathf.Max(0, damage - CustomMaterialCombatResolver.ComputeDefenderPhysicalDamageReduction(target, attacker, struckBodyPart));
                    }
                    if (attacker == player)
                    {
                        snap.DamageDealt = Mathf.Max(0, damage);
                        CombatToHitHudOverlay.RecordLastPlayerAttack(snap);
                    }
                }
                else if (AIAttacker != null)
                {
                    int minBaseDamage = 0;
                    int maxBaseDamage = 0;
                    int attackNumber = 0;
                    int defenseToHitMod = defenderHasCustomArmor
                    ? CustomMaterialCombatResolver.ComputeDefenderPhysicalToHitMod(target, attacker, struckBodyPart)
                    : 0;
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
                        int reflexesChance = player != null ? 50 - (10 * ((int)player.Reflexes - 2)) : 50;
                        int hitDamage = 0;
                        if (DFRandom.rand() % 100 < reflexesChance && minBaseDamage > 0 &&
                        FormulaHelper.CalculateSuccessfulHit(attacker, target, chanceToHitMod + defenseToHitMod, struckBodyPart))
                        {
                            hitDamage = UnityEngine.Random.Range(minBaseDamage, maxBaseDamage + 1);
                            if (hitDamage > 0)
                                FormulaHelper.OnMonsterHit(AIAttacker, target, hitDamage);
                            damage += hitDamage;
                        }
                        if (hitDamage > 0)
                            damage += FormulaHelper.GetBonusOrPenaltyByEnemyType(attacker, target);
                        ++attackNumber;
                    }
                    if (damage > 0 && defenderHasCustomArmor)
                        damage = Mathf.Max(0, damage - CustomMaterialCombatResolver.ComputeDefenderPhysicalDamageReduction(target, attacker, struckBodyPart));
                }
            }
            else if (weapon != null)
            {
                if (weaponMat != null)
                {
                    chanceToHitMod += weaponMat.EffectiveToHitModifier;
                    int vsBonus = CustomMaterialCombatResolver.ResolveTargetDictionaryValue(weaponMat.ToHitVsTarget, target);
                    chanceToHitMod += vsBonus;
                    matTargetToHitMod += vsBonus;
                }
                else
                {
                    chanceToHitMod += FormulaHelper.CalculateWeaponToHit(weapon);
                }
                if (defenderHasCustomArmor)
                {
                    int defEvade = CustomMaterialCombatResolver.ComputeDefenderPhysicalToHitMod(target, attacker, struckBodyPart);
                    chanceToHitMod += defEvade;
                    matTargetToHitMod += defEvade;
                }
                chanceToHitMod = FormulaHelper.AdjustWeaponHitChanceMod(attacker, target, chanceToHitMod, weaponAnimTime, weapon);
                bool hitSuccess = EvaluateAndRecordHit(
                attacker, target, chanceToHitMod, struckBodyPart,
                swingDirLabel, swingToHitMod, matTargetToHitMod, backstabChance, out snap);
                if (hitSuccess)
                {
                    damage = FormulaHelper.CalculateWeaponAttackDamage(attacker, target, damageModifiers, weaponAnimTime, weapon);
                    if (weaponMat != null)
                    {
                        // Vanilla CalculateWeaponAttackDamage added weapon.GetWeaponMaterialModifier() which is 0 for >= 10;
                        // apply custom DamageModifier + DamageVsTarget cleanly.
                        damage += weaponMat.DamageModifier;
                        damage += CustomMaterialCombatResolver.ResolveTargetDictionaryValue(weaponMat.DamageVsTarget, target);
                        if (damage < 1)
                            damage = 0;
                    }
                    damage = FormulaHelper.CalculateBackstabDamage(damage, backstabChance);
                    if (damage > 0 && defenderHasCustomArmor)
                        damage = Mathf.Max(0, damage - CustomMaterialCombatResolver.ComputeDefenderPhysicalDamageReduction(target, attacker, struckBodyPart));
                    if (damage > 0 && weaponMat != null)
                        HandleCustomMaterialWeaponHitEffects(attacker, target, weaponMat);
                }
                if (weaponMat != null && !weaponMat.AllowPoison && weapon.poisonType != Poisons.None)
                    weapon.poisonType = Poisons.None;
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
                bool recordForHud = CombatToHitHudOverlay.IsVisible && attacker == player;
                if (!recordForHud && prevCalculateSuccessfulHit != null)
                    return prevCalculateSuccessfulHit(attacker, target, chanceToHitMod, struckBodyPart);
                FPSWeapon screenWep = GameManager.Instance?.WeaponManager?.ScreenWeapon;
                string swingDirLabel = (attacker == player && screenWep != null) ? screenWep.WeaponState.ToString() : "None";
                int swingToHitMod = (attacker == player) ? FormulaHelper.CalculateSwingModifiers(screenWep).toHitMod : 0;
                bool isHit = EvaluateAndRecordHit(
                attacker, target, chanceToHitMod, struckBodyPart,
                swingDirLabel, swingToHitMod, 0, 0, out LastPlayerAttackSnapshot snap,
                allowDelegateToPrev: true);
                if (recordForHud)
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
        int matTargetToHitMod,
        int backstabMod,
        out LastPlayerAttackSnapshot snapshot,
        bool allowDelegateToPrev = false)
        {
            snapshot = default(LastPlayerAttackSnapshot);
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (attacker != player)
            {
                if (prevCalculateSuccessfulHit != null)
                    return prevCalculateSuccessfulHit(attacker, target, chanceToHitMod, struckBodyPart);
                int npcChance = chanceToHitMod
                + FormulaHelper.CalculateArmorToHit(target, struckBodyPart)
                + FormulaHelper.CalculateAdrenalineRushToHit(attacker, target)
                + attacker.ChanceToHitModifier
                + FormulaHelper.CalculateStatsToHit(attacker, target)
                + FormulaHelper.CalculateSkillsToHit(attacker, target)
                + FormulaHelper.CalculateAdjustmentsToHit(attacker, target);
                npcChance = Mathf.Clamp(npcChance, 3, 97);
                return UnityEngine.Random.Range(1, 101) <= npcChance;
            }
            int armorMod = FormulaHelper.CalculateArmorToHit(target, struckBodyPart);
            int adrenalineMod = FormulaHelper.CalculateAdrenalineRushToHit(attacker, target);
            int enchantMod = attacker.ChanceToHitModifier;
            int statsMod = FormulaHelper.CalculateStatsToHit(attacker, target);
            int adjustmentsMod = FormulaHelper.CalculateAdjustmentsToHit(attacker, target);
            // Evaluate dodging & critical strike using DFU's exact logic so we capture the exact CritStrike roll
            int critMod = 0;
            int critSkill = attacker.Skills.GetLiveSkillValue(DFCareer.Skills.CriticalStrike);
            if (UnityEngine.Random.Range(1, 101) <= critSkill)
                critMod = critSkill / 10;
            int skillsMod = -(target.Skills.GetLiveSkillValue(DFCareer.Skills.Dodging) / 4) + critMod;
            int finalChance = Mathf.Clamp(
            chanceToHitMod + armorMod + adrenalineMod + enchantMod + statsMod + skillsMod + adjustmentsMod,
            3, 97);
            int roll = UnityEngine.Random.Range(1, 101);
            bool isHit = roll <= finalChance;
            if (allowDelegateToPrev && prevCalculateSuccessfulHit != null)
            {
                isHit = prevCalculateSuccessfulHit(attacker, target, chanceToHitMod, struckBodyPart);
            }
            snapshot = new LastPlayerAttackSnapshot
            {
                HasAttack = true,
                TargetName = (target as EnemyEntity)?.Name ?? target.Name ?? "Target",
                SwingDirection = swingDirection,
                SwingToHitMod = swingToHitMod,
                BodyPart = struckBodyPart,
                TargetArmorMod = armorMod,
                MaterialTargetToHitMod = matTargetToHitMod,
                BackstabMod = backstabMod,
                AdrenalineMod = adrenalineMod,
                CritStrikeMod = critMod,
                FinalClampedChance = finalChance,
                RolledValue = roll,
                IsHit = isHit,
                DamageDealt = 0
            };
            return isHit;
        }
        private static void HandleCustomMaterialWeaponHitEffects(
        DaggerfallEntity attacker,
        DaggerfallEntity target,
        CustomMaterialDefinition weaponMat)
        {
            if (weaponMat.ApplyPoisonOnHit != Poisons.None && weaponMat.PoisonChance > 0)
            {
                if (UnityEngine.Random.Range(1, 101) <= weaponMat.PoisonChance)
                    FormulaHelper.InflictPoison(attacker, target, weaponMat.ApplyPoisonOnHit, weaponMat.BypassPoisonResistance);
            }
            if (!string.IsNullOrWhiteSpace(weaponMat.ApplyEffectOnHit) && weaponMat.EffectChance > 0)
            {
                if (UnityEngine.Random.Range(1, 101) <= weaponMat.EffectChance)
                    ApplyOnHitSpellEffect(attacker, target, weaponMat.ApplyEffectOnHit, weaponMat.EffectMagnitude, weaponMat.EffectDuration);
            }
            if (attacker == GameManager.Instance?.PlayerEntity)
            {
                if (target?.EntityBehaviour != null)
                {
                    lastHitCustomMaterialId = weaponMat.MaterialId;
                    lastHitTargetInstanceId = target.EntityBehaviour.GetInstanceID();
                }
                SkillEventTriggerSystem.FireEvent("OnMaterialHit", 1);
                SkillEventTriggerSystem.FireEvent($"OnMaterialHit:{weaponMat.MaterialId}", 1);
            }
        }
        private static void ApplyOnHitSpellEffect(
        DaggerfallEntity attacker,
        DaggerfallEntity target,
        string effectKey,
        int magnitude,
        int duration)
        {
            try
            {
                EntityEffectBroker broker = GameManager.Instance?.EntityEffectBroker;
                EntityEffectManager targetMgr = target?.EntityBehaviour?.GetComponent<EntityEffectManager>();
                if (broker == null || targetMgr == null)
                    return;
                IEntityEffect template = broker.GetEffectTemplate(effectKey);
                if (template == null)
                    return;
                var settings = new EffectSettings
                {
                    MagnitudeBaseMin = Mathf.Max(1, magnitude),
                    MagnitudeBaseMax = Mathf.Max(1, magnitude),
                    MagnitudePlusMin = 0,
                    MagnitudePlusMax = 0,
                    MagnitudePerLevel = 1,
                    DurationBase = Mathf.Max(1, duration),
                    DurationPlus = 0,
                    DurationPerLevel = 1,
                    ChanceBase = 100,
                    ChancePlus = 0,
                    ChancePerLevel = 1
                };
                var bundleSettings = new EffectBundleSettings
                {
                    Version = EntityEffectBroker.CurrentSpellVersion,
                    BundleType = BundleTypes.Spell,
                    TargetType = TargetTypes.ByTouch,
                    ElementType = ElementTypes.Magic,
                    Effects = new EffectEntry[]
                {
new EffectEntry(effectKey, settings)
                }
                };
                var bundle = new EntityEffectBundle(bundleSettings, attacker?.EntityBehaviour);
                targetMgr.AssignBundle(bundle, AssignBundleFlags.None);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CustomSkillFramework] ApplyEffectOnHit '{effectKey}' failed: {ex.Message}");
            }
        }
    }
}