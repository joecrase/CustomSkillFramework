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
    /// Coordinates the custom-material physical attack pipeline: validates weapon material
    /// penetration against target immunities, computes player swing/proficiency/racial/backstab
    /// modifiers, dispatches to <see cref="MaterialHandToHandCombatResolver"/> or
    /// <see cref="MaterialWeaponCombatResolver"/>, and applies equipment wear.
    /// </summary>
    /// <seealso cref="CustomMaterialCombatHooks"/>
    /// <seealso cref="MaterialHandToHandCombatResolver"/>
    /// <seealso cref="MaterialWeaponCombatResolver"/>
    /// <summary>
    /// Shared parameter object grouping resolved attacker, target, weapon, material, body-part,
    /// and modifier context passed from <see cref="MaterialAttackPipeline"/> to
    /// <see cref="MaterialHandToHandCombatResolver"/> and <see cref="MaterialWeaponCombatResolver"/>.
    /// </summary>
    internal struct PhysicalAttackContext
    {
        public DaggerfallEntity Attacker;
        public DaggerfallEntity Target;
        public PlayerEntity Player;
        public EnemyEntity AiAttacker;
        public DaggerfallUnityItem Weapon;
        public CustomMaterialDefinition WeaponMat;
        public bool TierBypassedByMaterial;
        public short SkillID;
        public int ChanceToHitMod;
        public int DamageModifiers;
        public int WeaponAnimTime;
        public int BackstabChance;
        public int StruckBodyPart;
        public string SwingDirLabel;
        public int SwingToHitMod;
        public bool DefenderHasCustomArmor;
    }

    internal static class MaterialAttackPipeline
    {
        private struct PlayerAttackModifierResult
        {
            public int ChanceToHitMod;
            public int DamageModifiers;
            public int BackstabChance;
            public string SwingDirLabel;
            public int SwingToHitMod;
        }

        /// <summary>
        /// Evaluates full attack damage across weapon and hand-to-hand/monster paths by resolving
        /// weapon and defender armor material states from <paramref name="weapon"/> and <paramref name="target"/>.
        /// </summary>
        internal static int EvaluateCombatAttackDamage(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            bool isEnemyFacingAwayFromPlayer,
            int weaponAnimTime,
            DaggerfallUnityItem weapon)
        {
            CustomMaterialDefinition weaponMat = weapon != null ? CustomMaterialRegistry.GetMaterialForItem(weapon) : null;
            bool defenderHasCustomArmor = EntityHasEquippedCustomMaterialArmor(target);
            return EvaluateCombatAttackDamage(
                attacker, target, isEnemyFacingAwayFromPlayer, weaponAnimTime, weapon, weaponMat, defenderHasCustomArmor);
        }

        /// <summary>
        /// Evaluates full attack damage across weapon and hand-to-hand/monster paths for explicit material states.
        /// </summary>
        internal static int EvaluateCombatAttackDamage(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            bool isEnemyFacingAwayFromPlayer,
            int weaponAnimTime,
            DaggerfallUnityItem weapon,
            CustomMaterialDefinition weaponMat,
            bool defenderHasCustomArmor)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            EnemyEntity aiAttacker = attacker as EnemyEntity;
            if (aiAttacker != null && weapon != null && IsMonsterNaturalAttackStrongerThanWeapon(aiAttacker, weapon))
            {
                weapon = null;
                weaponMat = null;
            }

            if (!TryValidateWeaponMaterialPenetration(attacker, target, player, weapon, weaponMat, out bool tierBypassedByMaterial))
            {
                CustomCombatEventHandlerCompat.NotifyAttackDamageCalculated(attacker, target, weapon, 0, -1);
                return 0;
            }

            short skillID = weapon != null ? weapon.GetWeaponSkillIDAsShort() : (short)DFCareer.Skills.HandToHand;
            int baseChanceToHit = attacker.Skills.GetLiveSkillValue(skillID);
            PlayerAttackModifierResult playerMods = attacker == player
                ? ComputePlayerAttackModifiers(player, weapon, isEnemyFacingAwayFromPlayer, baseChanceToHit)
                : new PlayerAttackModifierResult { ChanceToHitMod = baseChanceToHit, SwingDirLabel = "None" };

            int struckBodyPart = FormulaHelper.CalculateStruckBodyPart();
            var attackCtx = new PhysicalAttackContext
            {
                Attacker = attacker,
                Target = target,
                Player = player,
                AiAttacker = aiAttacker,
                Weapon = weapon,
                WeaponMat = weaponMat,
                TierBypassedByMaterial = tierBypassedByMaterial,
                SkillID = skillID,
                ChanceToHitMod = playerMods.ChanceToHitMod,
                DamageModifiers = playerMods.DamageModifiers,
                WeaponAnimTime = weaponAnimTime,
                BackstabChance = playerMods.BackstabChance,
                StruckBodyPart = struckBodyPart,
                SwingDirLabel = playerMods.SwingDirLabel,
                SwingToHitMod = playerMods.SwingToHitMod,
                DefenderHasCustomArmor = defenderHasCustomArmor
            };

            int damage = (skillID == (short)DFCareer.Skills.HandToHand || weapon == null)
                ? MaterialHandToHandCombatResolver.ResolveHandToHandOrMonsterAttack(in attackCtx)
                : MaterialWeaponCombatResolver.ResolveWeaponAttack(in attackCtx);

            if (target == player && attacker != player && damage > 0)
                PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(player, attacker, weapon, struckBodyPart, damage);

            CustomMaterialItemHooks.ActivePhysicalAttackWeapon = weapon;
            try
            {
                FormulaHelper.DamageEquipment(attacker, target, damage, weapon, struckBodyPart);
            }
            finally
            {
                CustomMaterialItemHooks.ActivePhysicalAttackWeapon = null;
            }
            CustomCombatEventHandlerCompat.NotifyAttackDamageCalculated(attacker, target, weapon, struckBodyPart, damage);
            return damage;
        }

        /// <summary>
        /// Evaluates a re-entrant fallback hit roll when <see cref="CustomMaterialCombatHooks.OnCalculateSuccessfulHit"/>
        /// is already active on the call stack.
        /// </summary>
        internal static bool RollFallbackSuccessfulHit(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            int chanceToHitMod,
            int struckBodyPart)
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

        /// <summary>
        /// Returns whether  has at least one unbroken custom-material armor piece or shield equipped.
        /// </summary>
        internal static bool EntityHasEquippedCustomMaterialArmor(DaggerfallEntity entity)
        {
            if (!CustomMaterialRegistry.HasAnyMaterials)
                return false;

            DaggerfallUnityItem[] equipTable = entity?.ItemEquipTable?.EquipTable;
            if (equipTable == null)
                return false;

            for (int i = 0; i < equipTable.Length; i++)
            {
                DaggerfallUnityItem item = equipTable[i];
                if (item != null && item.currentCondition > 0 && (item.ItemGroup == ItemGroups.Armor || item.IsShield) &&
                    CustomMaterialRegistry.GetMaterialForItem(item) != null)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Validates that <paramref name="weapon"/> can bypass <paramref name="target"/>'s material immunity,
        /// displaying the localized ineffective-material message and recording HUD telemetry if blocked.
        /// </summary>
        private static bool TryValidateWeaponMaterialPenetration(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            PlayerEntity player,
            DaggerfallUnityItem weapon,
            CustomMaterialDefinition weaponMat,
            out bool tierBypassedByMaterial)
        {
            tierBypassedByMaterial = false;
            if (weapon == null)
                return true;

            bool blockedByMaterial = weaponMat != null
                ? !CustomMaterialTargetResolver.CanMaterialHitTarget(weaponMat, target)
                : target.MinMetalToHit > (WeaponMaterialTypes)weapon.NativeMaterialValue;

            if (blockedByMaterial)
            {
                if (attacker == player && DaggerfallUI.Instance != null)
                    DaggerfallUI.Instance.PopupMessage(TextManager.Instance.GetLocalizedText("materialIneffective"));
                CombatHudTelemetryRecorder.RecordIneffectiveMaterialAttack(attacker, target, weapon, weaponMat, player);
                return false;
            }

            if (weaponMat != null && target.MinMetalToHit > weaponMat.EquivalentTier)
                tierBypassedByMaterial = true;

            return true;
        }

        /// <summary>
        /// Returns whether an AI monster's unarmed natural attack average exceeds its equipped weapon average.
        /// </summary>
        private static bool IsMonsterNaturalAttackStrongerThanWeapon(EnemyEntity aiAttacker, DaggerfallUnityItem weapon)
        {
            int weaponAverage = (weapon.GetBaseDamageMin() + weapon.GetBaseDamageMax()) / 2;
            int noWeaponAverage = (aiAttacker.MobileEnemy.MinDamage + aiAttacker.MobileEnemy.MaxDamage) / 2;
            return noWeaponAverage > weaponAverage;
        }

        /// <summary>
        /// Computes swing, proficiency, racial, and backstab hit/damage modifiers for a player attack.
        /// </summary>
        private static PlayerAttackModifierResult ComputePlayerAttackModifiers(
            PlayerEntity player,
            DaggerfallUnityItem weapon,
            bool isEnemyFacingAwayFromPlayer,
            int baseChanceToHit)
        {
            FPSWeapon screenWep = GameManager.Instance?.WeaponManager?.ScreenWeapon;
            var swingMods = FormulaHelper.CalculateSwingModifiers(screenWep);
            var proficiencyMods = FormulaHelper.CalculateProficiencyModifiers(player, weapon);
            var racialMods = FormulaHelper.CalculateRacialModifiers(player, weapon, player);
            int backstabChance = FormulaHelper.CalculateBackstabChance(player, null, isEnemyFacingAwayFromPlayer);

            return new PlayerAttackModifierResult
            {
                SwingDirLabel = screenWep != null ? MaterialHitChanceEvaluator.GetCachedWeaponStateName(screenWep.WeaponState) : "None",
                SwingToHitMod = swingMods.toHitMod,
                DamageModifiers = swingMods.damageMod + proficiencyMods.damageMod + racialMods.damageMod,
                BackstabChance = backstabChance,
                ChanceToHitMod = baseChanceToHit + swingMods.toHitMod + proficiencyMods.toHitMod + racialMods.toHitMod + backstabChance
            };
        }
    }
}