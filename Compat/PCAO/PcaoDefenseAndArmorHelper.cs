using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop;

namespace CustomSkillFramework
{
    /// <summary>
    /// Facade orchestrating PCAO armor/shield percentage reduction and CSF flat DR/multipliers,
    /// delegating tier lookups to <see cref="PcaoArmorTierTable"/>, shield blocking to
    /// <see cref="PcaoShieldBlockHelper"/>, and equipment wear to <see cref="PcaoEquipmentWearHelper"/>.
    /// </summary>
    /// <seealso cref="PcaoArmorTierTable"/>
    /// <seealso cref="PcaoShieldBlockHelper"/>
    /// <seealso cref="PcaoEquipmentWearHelper"/>
    internal static class PcaoDefenseAndArmorHelper
    {
        private const int STAT_BASELINE = 50;
        private const float ENDURANCE_NAT_RES_PER_POINT = 0.002f;
        private const float STR_WILL_NAT_RES_PER_POINT = 0.001f;
        private const float MAX_NATURAL_RESIST = 0.2f;

        private const float BLUNT_PENETRATION_BASE = 0.06f;
        private const float BLUNT_PENETRATION_PER_KG = 0.01f;
        private const float BLUNT_PENETRATION_MAX = 0.14f;

        /// <summary>
        /// Bundles parameters for <see cref="ApplyArmorAndCustomMitigation"/> so callers avoid
        /// long positional argument lists.
        /// </summary>
        internal struct PcaoMitigationInput
        {
            public DaggerfallEntity Attacker;
            public DaggerfallEntity Target;
            public DaggerfallUnityItem Weapon;
            public int StruckBodyPart;
            public int Damage;
            public bool IsUnarmed;
            public bool IsBluntWeapon;
            public bool ShieldBlocked;
            public float NaturalDamResist;
        }

        private struct PcaoWeaponReductionParams
        {
            public DaggerfallUnityItem DefenseItem;
            public int Tier;
            public int AttackerStrength;
            public int Damage;
            public bool IsBluntWeapon;
            public int WeaponWeightKg;
            public bool ShieldBlocked;
            public float NaturalDamResist;
        }

        /// <summary>
        /// Estimates AC-equivalent points (<c>10..100</c>) from equipped custom armor/shields on
        /// <paramref name="struckBodyPart"/> when PCAO skips writing <c>PlayerEntity.ArmorValues</c>.
        /// </summary>
        internal static int EstimateAcEquivalentPoints(PlayerEntity player, int struckBodyPart)
        {
            return PcaoArmorTierTable.EstimateAcEquivalentPoints(player, struckBodyPart);
        }

        /// <summary>
        /// Computes PCAO's clamped <c>[-0.2, 0.2]</c> natural resistance from Endurance, Strength, and Willpower.
        /// </summary>
        /// <param name="target">Defending entity.</param>
        /// <returns>Clamped natural damage-resistance modifier in <c>[-0.2, 0.2]</c>.</returns>
        internal static float ComputeNaturalDamageResist(DaggerfallEntity target)
        {
            if (target == null)
                return 0f;

            float natRes = (target.Stats.LiveEndurance - STAT_BASELINE) * ENDURANCE_NAT_RES_PER_POINT
                + (target.Stats.LiveStrength - STAT_BASELINE) * STR_WILL_NAT_RES_PER_POINT
                + (target.Stats.LiveWillpower - STAT_BASELINE) * STR_WILL_NAT_RES_PER_POINT;
            return Mathf.Clamp(natRes, -MAX_NATURAL_RESIST, MAX_NATURAL_RESIST);
        }

        /// <summary>
        /// Maps any vanilla or custom-material armor/shield to PCAO's <c>1..10</c> mitigation tier.
        /// </summary>
        internal static int ResolvePcaoArmorTier(DaggerfallUnityItem item)
        {
            return PcaoArmorTierTable.ResolvePcaoArmorTier(item);
        }

        /// <summary>
        /// Evaluates whether <paramref name="target"/> blocks the hit with an equipped shield and beats under-armor DR.
        /// </summary>
        internal static bool EvaluateShieldBlock(DaggerfallEntity target, int struckBodyPart, float naturalDamResist)
        {
            return PcaoShieldBlockHelper.EvaluateShieldBlock(target, struckBodyPart, naturalDamResist);
        }

        /// <summary>
        /// Compares resolved shield mitigation vs. struck under-armor mitigation using PCAO's average DR tables.
        /// </summary>
        internal static bool CompareShieldToUnderArmor(DaggerfallEntity target, DaggerfallUnityItem shield, int struckBodyPart, float naturalDamResist)
        {
            return PcaoShieldBlockHelper.CompareShieldToUnderArmor(target, shield, struckBodyPart, naturalDamResist);
        }

        /// <summary>
        /// Applies PCAO percentage armor/shield/monster mitigation followed by CSF flat DR and multipliers.
        /// </summary>
        /// <param name="input">Bundled strike and defender mitigation parameters.</param>
        /// <returns>Final post-mitigation damage (clamped to <c>&gt;= 0</c>).</returns>
        internal static int ApplyArmorAndCustomMitigation(in PcaoMitigationInput input)
        {
            if (input.Damage < 1 || input.Target == null)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("PcaoDefenseAndArmorHelper.ApplyArmorAndCustomMitigation: early exit (damage < 1 or target is null).");
                return input.Damage;
            }

            int damage = ApplyPrimaryArmorOrShieldReduction(in input);

            int flatDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(
                input.Target, input.Attacker, input.StruckBodyPart, input.Weapon);
            if (flatDr != 0)
                damage = Mathf.Max(0, damage - flatDr);

            float defTypeMult = CustomMaterialMultiplierResolver.ComputeDefenderWeaponTypeDamageMultiplier(
                input.Target, input.StruckBodyPart, input.Weapon);
            if (!Mathf.Approximately(defTypeMult, 1f))
                damage = Mathf.Max(0, (int)Mathf.Round(damage * defTypeMult));

            int finalDamage = Mathf.Max(0, damage);
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"PcaoDefenseAndArmorHelper.ApplyArmorAndCustomMitigation: preMit={input.Damage}, flatDr={flatDr}, defTypeMult={defTypeMult:F2}x -> finalDamage={finalDamage}.");

            return finalDamage;
        }

        /// <summary>
        /// Executes PCAO's <c>DamageEquipment</c> hardness/weight wear scaled by CSF
        /// <see cref="CustomMaterialDefinition.ConditionLossMultiplier"/>.
        /// </summary>
        internal static void ApplyEquipmentWear(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            int damage,
            DaggerfallUnityItem weapon,
            int struckBodyPart,
            bool shieldBlocked)
        {
            PcaoEquipmentWearHelper.ApplyEquipmentWear(attacker, target, damage, weapon, struckBodyPart, shieldBlocked);
        }

        private static int ApplyPrimaryArmorOrShieldReduction(in PcaoMitigationInput input)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            EnemyEntity enemyTarget = input.Target as EnemyEntity;
            EquipSlots struckSlot = DaggerfallUnityItem.GetEquipSlotForBodyPart((BodyParts)input.StruckBodyPart);
            DaggerfallUnityItem struckArmor = input.Target.ItemEquipTable?.GetItem(struckSlot);
            bool armorStruck = input.ShieldBlocked || struckArmor != null;

            if (input.Target != player && enemyTarget != null && enemyTarget.EntityType == EntityTypes.EnemyMonster && !armorStruck)
            {
                return PcaoReflectionCache.PctReducMonstersDelegate != null
                    ? PcaoReflectionCache.PctReducMonstersDelegate(input.Attacker, input.Target, input.Damage, input.IsBluntWeapon, input.NaturalDamResist)
                    : (int)Mathf.Round(input.Damage * (1f - input.NaturalDamResist));
            }

            DaggerfallUnityItem activeDefenseItem = input.ShieldBlocked
                ? input.Target.ItemEquipTable?.GetItem(EquipSlots.LeftHand)
                : struckArmor;

            if (activeDefenseItem != null)
            {
                int tier = PcaoArmorTierTable.ResolvePcaoArmorTier(activeDefenseItem);
                int wepWeight = (input.Weapon != null && input.IsBluntWeapon)
                    ? (int)Mathf.Ceil(input.Weapon.EffectiveUnitWeightInKg())
                    : 1;

                if (input.IsUnarmed)
                {
                    return PcaoReflectionCache.PctReducUnarmedDelegate != null
                        ? PcaoReflectionCache.PctReducUnarmedDelegate(activeDefenseItem, tier, input.Attacker.Stats.LiveStrength, input.Damage, input.ShieldBlocked, input.NaturalDamResist)
                        : (int)Mathf.Round(input.Damage * (1f - input.NaturalDamResist));
                }

                var wepParams = new PcaoWeaponReductionParams
                {
                    DefenseItem = activeDefenseItem,
                    Tier = tier,
                    AttackerStrength = input.Attacker.Stats.LiveStrength,
                    Damage = input.Damage,
                    IsBluntWeapon = input.IsBluntWeapon,
                    WeaponWeightKg = wepWeight,
                    ShieldBlocked = input.ShieldBlocked,
                    NaturalDamResist = input.NaturalDamResist
                };
                return InvokePctReducWeapon(in wepParams);
            }

            return (int)Mathf.Round(input.Damage * (1f - input.NaturalDamResist));
        }

        private static int InvokePctReducWeapon(in PcaoWeaponReductionParams p)
        {
            if (PcaoReflectionCache.PctReducWeaponDelegate != null)
            {
                return PcaoReflectionCache.PctReducWeaponDelegate(
                    p.DefenseItem, p.Tier, p.AttackerStrength, p.Damage, p.IsBluntWeapon, p.WeaponWeightKg, p.ShieldBlocked, p.NaturalDamResist);
            }
            int baseDmgTaken = PcaoArmorTierTable.ComputePercentageReductionAverage(
            p.DefenseItem, p.Tier, p.Damage, p.NaturalDamResist, p.ShieldBlocked);
            if (!p.IsBluntWeapon)
                return baseDmgTaken;
            // Blunt weapons bypass an extra 6%..14% of armor mitigation scaled by weapon weight in kg
            float bluntBonus = Mathf.Clamp(
            BLUNT_PENETRATION_BASE + (p.WeaponWeightKg * BLUNT_PENETRATION_PER_KG),
            BLUNT_PENETRATION_BASE,
            BLUNT_PENETRATION_MAX);
            return Mathf.Max(0, baseDmgTaken + (int)Mathf.Round(p.Damage * bluntBonus));
        }
    }
}