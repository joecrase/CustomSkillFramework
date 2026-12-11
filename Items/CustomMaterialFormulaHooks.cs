using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.MagicAndEffects.MagicEffects;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    public static class CustomMaterialFormulaHooks
    {
        private static readonly FieldInfo formulaOverridesField =
            typeof(FormulaHelper).GetField("overrides", BindingFlags.Static | BindingFlags.NonPublic);

        private static readonly Dictionary<Type, bool> isDamageEffectCache =
            new Dictionary<Type, bool>();

        private static readonly List<string> reusableElementKeys =
            new List<string>(4);

        private static bool overridesInstalled = false;
        private static bool repairWindowHooked = false;
        private static bool inCalculateAttackDamage = false;
        private static bool inCalculateSuccessfulHit = false;
        private static DaggerfallUnityItem lastHoveredRepairItem = null;
        private static string lastHitCustomMaterialId = null;
        private static int lastHitTargetInstanceId = 0;

        private static Func<DaggerfallEntity, DaggerfallEntity, bool, int, DaggerfallUnityItem, int> prevCalculateAttackDamage;
        private static Func<DaggerfallEntity, DaggerfallEntity, int, int, bool> prevCalculateSuccessfulHit;
        private static string chainedAttackDamageProviderTitle = null;
        private static string chainedSuccessfulHitProviderTitle = null;
        private static Func<DaggerfallUnityItem, int> prevGetItemEnchantmentPower;
        private static Func<DaggerfallUnityItem, DaggerfallEntity, int, bool> prevApplyConditionDamage;
        private static Func<DFCareer.Elements, DFCareer.EffectFlags, DaggerfallEntity, int, int> prevSavingThrow;
        private static Func<IEntityEffect, DaggerfallEntity, int> prevSavingThrowSpellEffect;
        private static Func<int, int, int, int, IGuild, int> prevCalculateItemRepairCost;

        public static bool AreOverridesInstalled => overridesInstalled;
        public static string LastHitCustomMaterialId => lastHitCustomMaterialId;
        public static string ChainedAttackDamageProviderTitle => chainedAttackDamageProviderTitle;
        public static string ChainedSuccessfulHitProviderTitle => chainedSuccessfulHitProviderTitle;


        public static void EnsureOverridesInstalledForHud()
        {
            if (!overridesInstalled)
                InstallOrWrapAll();
        }

        public static void InitializeRepairWindowTracker()
        {
            if (repairWindowHooked)
                return;

            WindowRouter.OnWindowPushed<DaggerfallTradeWindow>(AttachTradeRepairHoverTracker);
            WindowRouter.OnWindowPushed<DaggerfallInventoryWindow>(AttachInventoryRepairHoverTracker);
            repairWindowHooked = true;
        }

        private static void AttachTradeRepairHoverTracker(DaggerfallTradeWindow tradeWin)
        {
            if (tradeWin == null)
                return;

            lastHoveredRepairItem = null;
            tradeWin.OnItemHover -= OnRepairItemHover;
            tradeWin.OnItemHover += OnRepairItemHover;
        }

        private static void AttachInventoryRepairHoverTracker(DaggerfallInventoryWindow invWin)
        {
            if (invWin == null)
                return;

            invWin.OnItemHover -= OnRepairItemHover;
            invWin.OnItemHover += OnRepairItemHover;
        }

        private static void OnRepairItemHover(DaggerfallUnityItem item, DaggerfallInventoryWindow.ItemHoverLocation loc)
        {
            if (item != null)
                lastHoveredRepairItem = item;
        }

        public static void EnsureOverridesInstalled()
        {
            if (overridesInstalled || !CustomMaterialRegistry.HasAnyMaterials)
                return;

            InstallOrWrapAll();
        }

        public static void ReverifyOverrides()
        {
            if (!CustomMaterialRegistry.HasAnyMaterials)
                return;

            InstallOrWrapAll();
            CombatToHitHudOverlay.InvalidateFormulaCache();
        }

        private static void InstallOrWrapAll()
        {
            var mod = CustomSkillFrameworkMod.ModInstance;
            if (mod == null)
                return;

            InstallOrChainFormula<Func<DaggerfallEntity, DaggerfallEntity, bool, int, DaggerfallUnityItem, int>>(
                mod, "CalculateAttackDamage", OnCalculateAttackDamage, ref prevCalculateAttackDamage);

            InstallOrChainFormula<Func<DaggerfallEntity, DaggerfallEntity, int, int, bool>>(
                mod, "CalculateSuccessfulHit", OnCalculateSuccessfulHit, ref prevCalculateSuccessfulHit);

            InstallOrChainFormula<Func<DaggerfallUnityItem, int>>(
                mod, "GetItemEnchantmentPower", OnGetItemEnchantmentPower, ref prevGetItemEnchantmentPower);

            InstallOrChainFormula<Func<DaggerfallUnityItem, DaggerfallEntity, int, bool>>(
                mod, "ApplyConditionDamageThroughPhysicalHit", OnApplyConditionDamageThroughPhysicalHit, ref prevApplyConditionDamage);

            InstallOrChainFormula<Func<DFCareer.Elements, DFCareer.EffectFlags, DaggerfallEntity, int, int>>(
                mod, "SavingThrow", OnSavingThrow, ref prevSavingThrow);

            InstallOrChainFormula<Func<IEntityEffect, DaggerfallEntity, int>>(
                mod, "SavingThrowSpellEffect", OnSavingThrowSpellEffect, ref prevSavingThrowSpellEffect);

            InstallOrChainFormula<Func<int, int, int, int, IGuild, int>>(
                mod, "CalculateItemRepairCost", OnCalculateItemRepairCost, ref prevCalculateItemRepairCost);

            overridesInstalled = true;
            CustomSkillFrameworkMod.LogTrace("CustomMaterialFormulaHooks.InstallOrWrapAll: FormulaHelper overrides installed/verified.");
        }

        private static void InstallOrChainFormula<TDelegate>(
            DaggerfallWorkshop.Game.Utility.ModSupport.Mod mod,
            string formulaName,
            TDelegate ourDelegate,
            ref TDelegate prevDelegate) where TDelegate : class
        {
            TDelegate current = GetCurrentOverride<TDelegate>(formulaName);
            if (ReferenceEquals(current, ourDelegate))
                return;

            if (!ReferenceEquals(current, ourDelegate))
            {
                if (formulaName == "CalculateAttackDamage" && current != null)
                    chainedAttackDamageProviderTitle = GetCurrentOverrideProviderTitle(formulaName);
                else if (formulaName == "CalculateSuccessfulHit" && current != null)
                    chainedSuccessfulHitProviderTitle = GetCurrentOverrideProviderTitle(formulaName);

                prevDelegate = current;
            }
            FormulaHelper.RegisterOverride(mod, formulaName, ourDelegate);

            // If a higher-LoadPriority mod already registered this formula, FormulaHelper.RegisterOverride
            // will leave its entry in place. Chain our delegate on top while preserving its Provider
            // so custom materials execute first and delegate non-custom items to prevDelegate.
            TDelegate afterRegister = GetCurrentOverride<TDelegate>(formulaName);
            if (!ReferenceEquals(afterRegister, ourDelegate) && formulaOverridesField != null)
            {
                if (formulaOverridesField.GetValue(null) is IDictionary dict && dict.Contains(formulaName))
                {
                    object existingEntry = dict[formulaName];
                    if (existingEntry != null)
                    {
                        Type entryType = existingEntry.GetType();
                        FieldInfo providerField = entryType.GetField("Provider", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        object existingProvider = providerField?.GetValue(existingEntry);
                        object wrappedEntry = Activator.CreateInstance(
                            entryType,
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                            null,
                            new object[] { ourDelegate as Delegate, existingProvider ?? mod },
                            null);
                        if (wrappedEntry != null)
                            dict[formulaName] = wrappedEntry;
                    }
                }
            }
        }

        private static TDelegate GetCurrentOverride<TDelegate>(string formulaName) where TDelegate : class
        {
            if (formulaOverridesField == null)
                return null;

            if (formulaOverridesField.GetValue(null) is IDictionary dict && dict.Contains(formulaName))
            {
                object entry = dict[formulaName];
                if (entry != null)
                {
                    FieldInfo formulaField = entry.GetType().GetField("Formula", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (formulaField?.GetValue(entry) is TDelegate typed)
                        return typed;
                }
            }
            return null;
        }

        private static string GetCurrentOverrideProviderTitle(string formulaName)
        {
            if (formulaOverridesField != null && formulaOverridesField.GetValue(null) is IDictionary dict && dict.Contains(formulaName))
            {
                object entry = dict[formulaName];
                if (entry != null)
                {
                    FieldInfo providerField = entry.GetType().GetField("Provider", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    var provider = providerField?.GetValue(entry) as DaggerfallWorkshop.Game.Utility.ModSupport.Mod;
                    return provider?.Title;
                }
            }
            return null;
        }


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

        private static int OnCalculateAttackDamage(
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
                    targetVsDmg += CustomMaterialRegistry.ResolveTargetDictionaryValue(weaponMat.DamageVsTarget, target);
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
                    ? !CustomMaterialRegistry.CanMaterialHitTarget(weaponMat, target)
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
                    ? ComputeDefenderPhysicalToHitMod(target, attacker, struckBodyPart)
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
                            damage = Mathf.Max(0, damage - ComputeDefenderPhysicalDamageReduction(target, attacker, struckBodyPart));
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
                    ? ComputeDefenderPhysicalToHitMod(target, attacker, struckBodyPart)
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
                        damage = Mathf.Max(0, damage - ComputeDefenderPhysicalDamageReduction(target, attacker, struckBodyPart));
                }
            }
            else if (weapon != null)
            {
                if (weaponMat != null)
                {
                    chanceToHitMod += weaponMat.EffectiveToHitModifier;
                    int vsBonus = CustomMaterialRegistry.ResolveTargetDictionaryValue(weaponMat.ToHitVsTarget, target);
                    chanceToHitMod += vsBonus;
                    matTargetToHitMod += vsBonus;
                }
                else
                {
                    chanceToHitMod += FormulaHelper.CalculateWeaponToHit(weapon);
                }
                if (defenderHasCustomArmor)
                {
                    int defEvade = ComputeDefenderPhysicalToHitMod(target, attacker, struckBodyPart);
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
                        damage += CustomMaterialRegistry.ResolveTargetDictionaryValue(weaponMat.DamageVsTarget, target);
                        if (damage < 1)
                            damage = 0;
                    }
                    damage = FormulaHelper.CalculateBackstabDamage(damage, backstabChance);
                    if (damage > 0 && defenderHasCustomArmor)
                        damage = Mathf.Max(0, damage - ComputeDefenderPhysicalDamageReduction(target, attacker, struckBodyPart));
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

        private static bool OnCalculateSuccessfulHit(DaggerfallEntity attacker, DaggerfallEntity target, int chanceToHitMod, int struckBodyPart)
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
        public static int ComputeDefenderPhysicalToHitMod(DaggerfallEntity defender, DaggerfallEntity attacker, int struckBodyPart)
        {
            int totalDefenseEvasion = CustomMaterialRegistry.EvaluateStackedDefenseBonus(
                defender,
                struckBodyPart,
                isPhysicalSlotScoped: true,
                mat => CustomMaterialRegistry.ResolveTargetDictionaryValue(mat.DefenseToHitVsTarget, attacker));

            // Positive DefenseToHitVsTarget = harder to hit = negative to-hit modifier for attacker
            return -totalDefenseEvasion;
        }
        public static int ComputeDefenderPhysicalDamageReduction(DaggerfallEntity defender, DaggerfallEntity attacker, int struckBodyPart)
        {
            return CustomMaterialRegistry.EvaluateStackedDefenseBonus(
                defender,
                struckBodyPart,
                isPhysicalSlotScoped: true,
                mat => mat.FlatDamageReduction + CustomMaterialRegistry.ResolveTargetDictionaryValue(mat.DamageReductionVsTarget, attacker));
        }
        private static int OnGetItemEnchantmentPower(DaggerfallUnityItem item)
        {
            if (item == null)
                throw new Exception("GetItemEnchantmentPower: item is null");
            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat == null)
            {
                if (prevGetItemEnchantmentPower != null)
                    return prevGetItemEnchantmentPower(item);
                float vanillaMult = 0f;
                if (item.ItemGroup == ItemGroups.Weapons)
                    vanillaMult = FormulaHelper.GetWeaponEnchantmentMultiplier((WeaponMaterialTypes)item.NativeMaterialValue);
                else if (item.ItemGroup == ItemGroups.Armor)
                    vanillaMult = FormulaHelper.GetArmorEnchantmentMultiplier((ArmorMaterialTypes)item.NativeMaterialValue);
                int vanillaBase = item.ItemTemplate.enchantmentPoints;
                return vanillaBase + Mathf.FloorToInt(vanillaBase * vanillaMult);
            }
            if (!mat.CanBeEnchanted)
                return 0;
            float mult = item.ItemGroup == ItemGroups.Armor
                ? mat.EffectiveArmorEnchantmentMultiplier
                : mat.WeaponEnchantmentMultiplier;
            int basePower = item.ItemTemplate.enchantmentPoints;
            return Mathf.Max(0, basePower + Mathf.FloorToInt(basePower * mult));
        }
        private static bool OnApplyConditionDamageThroughPhysicalHit(DaggerfallUnityItem item, DaggerfallEntity owner, int damage)
        {
            if (item == null)
                return false;
            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat == null)
            {
                if (prevApplyConditionDamage != null)
                    return prevApplyConditionDamage(item, owner, damage);
                return false; // Let vanilla execute
            }
            int baseAmount = (10 * damage + 50) / 100;
            if ((baseAmount == 0) && UnityEngine.Random.Range(1, 101) <= 20)
                baseAmount = 1;
            int scaledAmount = Mathf.RoundToInt(baseAmount * mat.ConditionLossMultiplier);
            if (scaledAmount <= 0)
                return true; // Handled (0 condition loss)
            if (item.IsEnchanted && owner is PlayerEntity playerOwner)
                item.LowerCondition(scaledAmount, owner, playerOwner.Items);
            else
                item.LowerCondition(scaledAmount, owner);
            return true;
        }
        private static int OnSavingThrow(DFCareer.Elements elementType, DFCareer.EffectFlags effectFlags, DaggerfallEntity target, int modifier)
        {
            int matSaveBonus = ComputeSavingThrowMaterialBonus(target, elementType, effectFlags);
            int adjustedMod = modifier + matSaveBonus;
            int result;
            if (prevSavingThrow != null)
                result = prevSavingThrow(elementType, effectFlags, target, adjustedMod);
            else
                result = EvaluateVanillaSavingThrow(elementType, effectFlags, target, adjustedMod);
            if ((effectFlags & DFCareer.EffectFlags.Poison) != 0 && result > 0)
            {
                float poisonMult = ComputePoisonDurationMaterialMultiplier(target);
                if (!Mathf.Approximately(poisonMult, 1.0f))
                    result = Mathf.Max(0, Mathf.RoundToInt(result * poisonMult));
            }
            return result;
        }
        private static bool IsDamageSpellEffect(IEntityEffect sourceEffect)
        {
            if (sourceEffect == null)
                return false;

            Type effectType = sourceEffect.GetType();
            if (!isDamageEffectCache.TryGetValue(effectType, out bool isDamage))
            {
                isDamage = effectType.Name.IndexOf("Damage", StringComparison.OrdinalIgnoreCase) >= 0;
                isDamageEffectCache[effectType] = isDamage;
            }
            return isDamage;
        }

        private static int OnSavingThrowSpellEffect(IEntityEffect sourceEffect, DaggerfallEntity target)
        {
            if (sourceEffect == null || sourceEffect.ParentBundle == null)
                return 100;
            DFCareer.EffectFlags effectFlags = FormulaHelper.GetEffectFlags(sourceEffect);
            DFCareer.Elements elementType = FormulaHelper.GetElementType(sourceEffect);
            int baseMod = FormulaHelper.GetResistanceModifier(effectFlags, target);
            int percentDamageOrDuration = OnSavingThrow(elementType, effectFlags, target, baseMod);
            // Apply flat ElementalDamageReduction for incoming direct-damage spell effects
            if (percentDamageOrDuration > 0 && IsDamageSpellEffect(sourceEffect))
            {
                int flatReduction = ComputeElementalDamageReduction(target, elementType, effectFlags);
                if (flatReduction != 0)
                {
                    int rolledEst = Mathf.Max(1, sourceEffect.Settings.MagnitudeBaseMax);
                    int afterSave = Mathf.Max(1, (int)(rolledEst * (percentDamageOrDuration / 100f)));
                    int targetAfterDr = Mathf.Max(0, afterSave - flatReduction);
                    percentDamageOrDuration = Mathf.Max(0, Mathf.RoundToInt((targetAfterDr / (float)rolledEst) * 100f));
                }
            }
            return percentDamageOrDuration;
        }

        private static int EvaluateVanillaSavingThrow(DFCareer.Elements elementType, DFCareer.EffectFlags effectFlags, DaggerfallEntity target, int modifier)
        {
            if (target == null)
                return 100;
            if (target.HasResistanceFlag(elementType))
            {
                int chance = target.GetResistanceChance(elementType);
                if (UnityEngine.Random.Range(1, 101) <= chance)
                    return 0;
            }
            int savingThrow = 50;
            DFCareer.ToleranceFlags toleranceFlags = DFCareer.ToleranceFlags.Normal;
            int biographyMod = 0;
            PlayerEntity playerEntity = GameManager.Instance?.PlayerEntity;
            if (target == playerEntity && playerEntity != null)
            {
                var raceTemplate = playerEntity.GetLiveRaceTemplate();
                if (elementType == DFCareer.Elements.Fire && (raceTemplate.ResistanceFlags & DFCareer.EffectFlags.Fire) != 0) savingThrow += 30;
                if (elementType == DFCareer.Elements.Frost && (raceTemplate.ResistanceFlags & DFCareer.EffectFlags.Frost) != 0) savingThrow += 30;
                if (elementType == DFCareer.Elements.Shock && (raceTemplate.ResistanceFlags & DFCareer.EffectFlags.Shock) != 0) savingThrow += 30;
                if (elementType == DFCareer.Elements.Magic && (raceTemplate.ResistanceFlags & DFCareer.EffectFlags.Magic) != 0) savingThrow += 30;
                if (elementType == DFCareer.Elements.DiseaseOrPoison && (raceTemplate.ResistanceFlags & effectFlags & (DFCareer.EffectFlags.Disease | DFCareer.EffectFlags.Poison)) != 0) savingThrow += 30;
                if ((effectFlags & DFCareer.EffectFlags.Paralysis) != 0 && (raceTemplate.ResistanceFlags & DFCareer.EffectFlags.Paralysis) != 0) savingThrow += 30;
                if (elementType == DFCareer.Elements.Fire && (raceTemplate.ImmunityFlags & DFCareer.EffectFlags.Fire) != 0) savingThrow = 100;
                if (elementType == DFCareer.Elements.Frost && (raceTemplate.ImmunityFlags & DFCareer.EffectFlags.Frost) != 0) savingThrow = 100;
                if (elementType == DFCareer.Elements.Shock && (raceTemplate.ImmunityFlags & DFCareer.EffectFlags.Shock) != 0) savingThrow = 100;
                if (elementType == DFCareer.Elements.Magic && (raceTemplate.ImmunityFlags & DFCareer.EffectFlags.Magic) != 0) savingThrow = 100;
                if (elementType == DFCareer.Elements.DiseaseOrPoison && (raceTemplate.ImmunityFlags & effectFlags & (DFCareer.EffectFlags.Disease | DFCareer.EffectFlags.Poison)) != 0) savingThrow = 100;
                if ((effectFlags & DFCareer.EffectFlags.Paralysis) != 0 && (raceTemplate.ImmunityFlags & DFCareer.EffectFlags.Paralysis) != 0) savingThrow = 100;
            }
            if ((effectFlags & DFCareer.EffectFlags.Paralysis) != 0)
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Paralysis);
            if ((effectFlags & DFCareer.EffectFlags.Magic) != 0)
            {
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Magic);
                if (target == playerEntity && playerEntity != null)
                    biographyMod += playerEntity.BiographyResistMagicMod;
            }
            if ((effectFlags & DFCareer.EffectFlags.Poison) != 0)
            {
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Poison);
                if (target == playerEntity && playerEntity != null)
                    biographyMod += playerEntity.BiographyResistPoisonMod;
            }
            if ((effectFlags & DFCareer.EffectFlags.Fire) != 0)
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Fire);
            if ((effectFlags & DFCareer.EffectFlags.Frost) != 0)
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Frost);
            if ((effectFlags & DFCareer.EffectFlags.Shock) != 0)
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Shock);
            if ((effectFlags & DFCareer.EffectFlags.Disease) != 0)
            {
                toleranceFlags |= FormulaHelper.GetToleranceFlag(target.Career.Disease);
                if (target == playerEntity && playerEntity != null)
                    biographyMod += playerEntity.BiographyResistDiseaseMod;
            }
            if ((toleranceFlags & DFCareer.ToleranceFlags.Immune) != 0) savingThrow += 50;
            if ((toleranceFlags & DFCareer.ToleranceFlags.CriticalWeakness) != 0) savingThrow -= 50;
            if ((toleranceFlags & DFCareer.ToleranceFlags.LowTolerance) != 0) savingThrow -= 25;
            if ((toleranceFlags & DFCareer.ToleranceFlags.Resistant) != 0) savingThrow += 25;
            savingThrow += biographyMod + modifier;
            if (savingThrow >= 100)
                return 0;
            savingThrow += target.MagicResist;
            savingThrow = Mathf.Clamp(savingThrow, 5, 95);
            int percentDamageOrDuration = 100;
            int roll = UnityEngine.Random.Range(1, 101);
            if (roll <= savingThrow)
            {
                if (savingThrow - 20 <= roll)
                    percentDamageOrDuration = 100 - 5 * (savingThrow - roll);
                else
                    percentDamageOrDuration = 0;
            }
            return Mathf.Clamp(percentDamageOrDuration, 0, 100);
        }
        public static int ComputeSavingThrowMaterialBonus(DaggerfallEntity target, DFCareer.Elements elementType, DFCareer.EffectFlags effectFlags)
        {
            if (!CustomMaterialRegistry.HasAnyMaterials)
                return 0;

            FillElementDictionaryKeys(elementType, effectFlags, reusableElementKeys);
            return CustomMaterialRegistry.EvaluateStackedDefenseBonus(
                target,
                -1,
                isPhysicalSlotScoped: false,
                mat => LookupBestElementValue(mat.SavingThrowModifiers, reusableElementKeys));
        }

        public static int ComputeElementalDamageReduction(DaggerfallEntity target, DFCareer.Elements elementType, DFCareer.EffectFlags effectFlags)
        {
            if (!CustomMaterialRegistry.HasAnyMaterials)
                return 0;

            FillElementDictionaryKeys(elementType, effectFlags, reusableElementKeys);
            return CustomMaterialRegistry.EvaluateStackedDefenseBonus(
                target,
                -1,
                isPhysicalSlotScoped: false,
                mat => LookupBestElementValue(mat.ElementalDamageReduction, reusableElementKeys));
        }

        public static float ComputePoisonDurationMaterialMultiplier(DaggerfallEntity target)
        {
            if (!CustomMaterialRegistry.HasAnyMaterials)
                return 1.0f;

            return CustomMaterialRegistry.EvaluatePoisonDurationMultiplier(target);
        }

        private static void FillElementDictionaryKeys(DFCareer.Elements elementType, DFCareer.EffectFlags effectFlags, List<string> targetList)
        {
            targetList.Clear();
            if ((effectFlags & DFCareer.EffectFlags.Paralysis) != 0)
                targetList.Add("Paralysis");
            if ((effectFlags & DFCareer.EffectFlags.Disease) != 0)
                targetList.Add("Disease");
            if ((effectFlags & DFCareer.EffectFlags.Poison) != 0 || elementType == DFCareer.Elements.DiseaseOrPoison)
                targetList.Add("Poison");
            if ((effectFlags & DFCareer.EffectFlags.Fire) != 0 || elementType == DFCareer.Elements.Fire)
                targetList.Add("Fire");
            if ((effectFlags & DFCareer.EffectFlags.Frost) != 0 || elementType == DFCareer.Elements.Frost)
                targetList.Add("Frost");
            if ((effectFlags & DFCareer.EffectFlags.Shock) != 0 || elementType == DFCareer.Elements.Shock)
                targetList.Add("Shock");
            if ((effectFlags & DFCareer.EffectFlags.Magic) != 0 || elementType == DFCareer.Elements.Magic)
                targetList.Add("Magic");
        }

        private static int LookupBestElementValue(Dictionary<string, int> dict, List<string> keys)
        {
            if (dict == null || dict.Count == 0 || keys == null)
                return 0;
            for (int i = 0; i < keys.Count; i++)
            {
                if (dict.TryGetValue(keys[i], out int val))
                    return val;
            }
            return 0;
        }

        private static int OnCalculateItemRepairCost(int baseItemValue, int shopQuality, int condition, int max, IGuild guild)
        {
            int baseCost;
            if (prevCalculateItemRepairCost != null)
            {
                baseCost = prevCalculateItemRepairCost(baseItemValue, shopQuality, condition, max, guild);
            }
            else
            {
                if (condition == max)
                    return 0;
                int cost = 10 * baseItemValue / 100;
                if (cost < 1)
                    cost = 1;
                cost = FormulaHelper.CalculateCost(cost, shopQuality);
                if (guild != null)
                    cost = guild.ReducedRepairCost(cost);
                baseCost = cost;
            }
            if (baseCost <= 0)
                return baseCost;
            CustomMaterialDefinition hoveredMat = lastHoveredRepairItem != null && lastHoveredRepairItem.value == baseItemValue
            ? CustomMaterialRegistry.GetMaterialForItem(lastHoveredRepairItem)
            : null;
            if (hoveredMat != null && !Mathf.Approximately(hoveredMat.RepairCostMultiplier, 1.0f))
                return Mathf.Max(1, Mathf.RoundToInt(baseCost * hoveredMat.RepairCostMultiplier));
            return baseCost;
        }
        public static int GetEffectiveRepairCost(DaggerfallUnityItem item, int shopQuality, IGuild guild = null)
        {
            if (item == null)
                return 0;
            int baseCost = FormulaHelper.CalculateItemRepairCost(item.value, shopQuality, item.currentCondition, item.maxCondition, guild);
            if (baseCost <= 0)
                return baseCost;
            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat != null && !Mathf.Approximately(mat.RepairCostMultiplier, 1.0f))
            {
                // Avoid double-multiplying if OnCalculateItemRepairCost already applied hoveredMat
                if (lastHoveredRepairItem == null || lastHoveredRepairItem.UID != item.UID)
                    return Mathf.Max(1, Mathf.RoundToInt(baseCost * mat.RepairCostMultiplier));
            }
            return baseCost;
        }
    }
}