using System;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Maps CSF custom armor and shield materials into PCAO's <c>1..10</c> mitigation tiers and
    /// <c>1..8</c> durability hardness tiers, evaluates shield block and under-armor comparison,
    /// applies PCAO percentage reduction plus CSF flat DR/multipliers, and executes PCAO
    /// equipment condition damage with <see cref="CustomMaterialDefinition.ConditionLossMultiplier"/>.
    /// </summary>
    internal static class PcaoDefenseAndArmorHelper
    {
        /// <summary>
        /// Estimates AC-equivalent points (<c>10..100</c>) from equipped custom armor/shields on
        /// <paramref name="struckBodyPart"/> when PCAO skips writing <c>PlayerEntity.ArmorValues</c>.
        /// </summary>
        internal static int EstimateAcEquivalentPoints(PlayerEntity player, int struckBodyPart)
        {
            if (player == null || !PcaoCompatBridge.IsArmorHitFormulaActive)
                return 0;

            var items = CustomMaterialDefenseResolver.GetPhysicalDefenseItemsForBodyPart(player, struckBodyPart);
            int maxTier = 0;
            for (int i = 0; i < items.Count; i++)
            {
                if (CustomMaterialRegistry.GetMaterialForItem(items[i]) != null)
                    maxTier = Mathf.Max(maxTier, ResolvePcaoArmorTier(items[i]));
            }
            return Mathf.Clamp(maxTier * 10, 0, 100);
        }

        /// <summary>Computes PCAO's clamped <c>[-0.2, 0.2]</c> natural resistance from Endurance, Strength, and Willpower.</summary>
        internal static float ComputeNaturalDamageResist(DaggerfallEntity target)
        {
            if (target == null)
                return 0f;
            float natRes = (target.Stats.LiveEndurance - 50) * 0.002f
                + (target.Stats.LiveStrength - 50) * 0.001f
                + (target.Stats.LiveWillpower - 50) * 0.001f;
            return Mathf.Clamp(natRes, -0.2f, 0.2f);
        }

        /// <summary>Maps any vanilla or custom-material armor/shield to PCAO's <c>1..10</c> mitigation tier.</summary>
        internal static int ResolvePcaoArmorTier(DaggerfallUnityItem item)
        {
            if (item == null)
                return 1;

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat != null)
            {
                if (item.IsShield)
                {
                    int baseTier = MapEquivalentTierToShieldTier(mat.EquivalentTier);
                    int arBonus = (item.IsArtifact ? mat.ShieldArmorRating / 2 : mat.ShieldArmorRating) / 2;
                    return Mathf.Clamp(baseTier + arBonus, 1, 10);
                }

                int scaledBaseAr = CustomMaterialRriCompat.ResolveEffectiveArmorRating(item, mat.ArmorRating);
                int effectiveAr = item.IsArtifact ? scaledBaseAr / 2 : scaledBaseAr;
                return effectiveAr > 0
                    ? Mathf.Clamp(effectiveAr / 2, 1, 10)
                    : MapEquivalentTierToArmorTier(mat.EquivalentTier);
            }

            if (!item.IsShield)
                return Mathf.Clamp(item.GetMaterialArmorValue() / 2, 1, 10);

            switch (item.NativeMaterialValue)
            {
                case 0: return 1;
                case 256:
                case 259: return 2;
                case 512: return 3;
                case 513:
                case 514: return 4;
                case 515: return 5;
                case 516: return 6;
                case 517:
                case 518: return 7;
                case 519: return 8;
                case 520: return 9;
                case 521: return 10;
                default: return 1;
            }
        }

        /// <summary>Evaluates whether <paramref name="target"/> blocks the hit with an equipped shield and beats under-armor DR.</summary>
        internal static bool EvaluateShieldBlock(DaggerfallEntity target, int struckBodyPart, float naturalDamResist)
        {
            if (target?.ItemEquipTable == null)
                return false;

            DaggerfallUnityItem shield = target.ItemEquipTable.GetItem(EquipSlots.LeftHand);
            if (shield == null || !shield.IsShield)
                return false;

            bool strongSpot = false;
            BodyParts[] covered = SvaImprovedShieldsHelper.ResolveEffectiveShieldBodyParts(shield);
            for (int i = 0; i < covered.Length; i++)
            {
                if (covered[i] == (BodyParts)struckBodyPart)
                {
                    strongSpot = true;
                    break;
                }
            }

            bool rolledBlock = PcaoReflectionCache.ShieldBlockChanceDelegate != null
                ? PcaoReflectionCache.ShieldBlockChanceDelegate(target, strongSpot, shield)
                : RollShieldBlockFallback(target, strongSpot, shield);

            if (!rolledBlock)
                return false;

            return CompareShieldToUnderArmor(target, shield, struckBodyPart, naturalDamResist);
        }

        /// <summary>Compares resolved shield mitigation vs. struck under-armor mitigation using PCAO's average DR tables.</summary>
        internal static bool CompareShieldToUnderArmor(DaggerfallEntity target, DaggerfallUnityItem shield, int struckBodyPart, float naturalDamResist)
        {
            int shieldTier = ResolvePcaoArmorTier(shield);
            int shieldDmgTaken = ComputePercentageReductionAverage(shield, shieldTier, 100, naturalDamResist, isShield: true);

            EquipSlots slot = DaggerfallUnityItem.GetEquipSlotForBodyPart((BodyParts)struckBodyPart);
            DaggerfallUnityItem underArmor = target.ItemEquipTable.GetItem(slot);
            int armorDmgTaken = underArmor != null
                ? ComputePercentageReductionAverage(underArmor, ResolvePcaoArmorTier(underArmor), 100, naturalDamResist, isShield: false)
                : (int)Mathf.Round(100f * (1f - naturalDamResist));

            return shieldDmgTaken <= armorDmgTaken;
        }
        /// <summary>Applies PCAO percentage armor/shield/monster mitigation followed by CSF flat DR and multipliers.</summary>
        internal static int ApplyArmorAndCustomMitigation(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            DaggerfallUnityItem weapon,
            int struckBodyPart,
            int damage,
            bool isUnarmed,
            bool bluntWep,
            bool shieldBlocked,
            float naturalDamResist)
        {
            if (damage < 1 || target == null)
                return damage;

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            EnemyEntity enemyTarget = target as EnemyEntity;
            EquipSlots struckSlot = DaggerfallUnityItem.GetEquipSlotForBodyPart((BodyParts)struckBodyPart);
            DaggerfallUnityItem struckArmor = target.ItemEquipTable?.GetItem(struckSlot);
            bool armorStruck = shieldBlocked || struckArmor != null;

            if (target != player && enemyTarget != null && enemyTarget.EntityType == EntityTypes.EnemyMonster && !armorStruck)
            {
                damage = PcaoReflectionCache.PctReducMonstersDelegate != null
                    ? PcaoReflectionCache.PctReducMonstersDelegate(attacker, target, damage, bluntWep, naturalDamResist)
                    : (int)Mathf.Round(damage * (1f - naturalDamResist));
            }
            else if (shieldBlocked)
            {
                DaggerfallUnityItem shield = target.ItemEquipTable.GetItem(EquipSlots.LeftHand);
                int tier = ResolvePcaoArmorTier(shield);
                int wepWeight = weapon != null && bluntWep ? (int)Mathf.Ceil(weapon.EffectiveUnitWeightInKg()) : 1;
                damage = isUnarmed
                    ? InvokePctReducUnarmed(shield, tier, attacker.Stats.LiveStrength, damage, true, naturalDamResist)
                    : InvokePctReducWeapon(shield, tier, attacker.Stats.LiveStrength, damage, bluntWep, wepWeight, true, naturalDamResist);
            }
            else if (struckArmor != null)
            {
                int tier = ResolvePcaoArmorTier(struckArmor);
                int wepWeight = weapon != null && bluntWep ? (int)Mathf.Ceil(weapon.EffectiveUnitWeightInKg()) : 1;
                damage = isUnarmed
                    ? InvokePctReducUnarmed(struckArmor, tier, attacker.Stats.LiveStrength, damage, false, naturalDamResist)
                    : InvokePctReducWeapon(struckArmor, tier, attacker.Stats.LiveStrength, damage, bluntWep, wepWeight, false, naturalDamResist);
            }
            else
            {
                damage = (int)Mathf.Round(damage * (1f - naturalDamResist));
            }

            int flatDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(target, attacker, struckBodyPart, weapon);
            if (flatDr != 0)
                damage = Mathf.Max(0, damage - flatDr);

            float defTypeMult = CustomMaterialMultiplierResolver.ComputeDefenderWeaponTypeDamageMultiplier(target, struckBodyPart, weapon);
            if (!Mathf.Approximately(defTypeMult, 1f))
                damage = Mathf.Max(0, (int)Mathf.Round(damage * defTypeMult));

            return Mathf.Max(0, damage);
        }

        /// <summary>Executes PCAO's <c>DamageEquipment</c> hardness/weight wear scaled by CSF <see cref="CustomMaterialDefinition.ConditionLossMultiplier"/>.</summary>
        internal static void ApplyEquipmentWear(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            int damage,
            DaggerfallUnityItem weapon,
            int struckBodyPart,
            bool shieldBlocked)
        {
            if (damage <= 0 || attacker == null || target == null)
                return;

            int atkStr = attacker.Stats.LiveStrength;
            bool bluntWep = weapon != null && weapon.GetWeaponSkillIDAsShort() == 32;
            bool missileWep = weapon != null && weapon.GetWeaponSkillIDAsShort() == 33;
            int wepWeight = weapon != null && bluntWep ? (int)Mathf.Ceil(weapon.EffectiveUnitWeightInKg()) : 1;

            if (weapon != null)
            {
                int wepMatMod = ResolveWeaponMaterialMod(weapon);
                int wepEq = ResolveEqualizeConditionTier(weapon);
                int wepDmg = ComputeWeaponSelfWearDamage(weapon, damage, atkStr, wepEq, bluntWep, missileWep);
                int startPct = weapon.ConditionPercentage;
                ApplyConditionLoss(weapon, attacker, wepDmg, weapon, isArmor: false);
                if (attacker == GameManager.Instance?.PlayerEntity)
                    PcaoReflectionCache.WarnPlayerEquipCondDelegate?.Invoke(weapon, startPct);

                DaggerfallUnityItem defItem = shieldBlocked
                    ? target.ItemEquipTable?.GetItem(EquipSlots.LeftHand)
                    : target.ItemEquipTable?.GetItem(DaggerfallUnityItem.GetEquipSlotForBodyPart((BodyParts)struckBodyPart));
                if (defItem != null)
                {
                    int scaled = damage * ResolveEqualizeConditionTier(defItem);
                    int matDiff = ResolveArmorHardnessMod(defItem) - (wepMatMod + 2);
                    int defWear = PcaoReflectionCache.MatDiffDamageCalcDelegate != null
                        ? PcaoReflectionCache.MatDiffDamageCalcDelegate(defItem, matDiff, atkStr, scaled, bluntWep, wepWeight, shieldBlocked)
                        : Mathf.Max(1, scaled / 2);
                    int defStartPct = defItem.ConditionPercentage;
                    ApplyConditionLoss(defItem, target, defWear, weapon, isArmor: true);
                    if (target == GameManager.Instance?.PlayerEntity)
                        PcaoReflectionCache.WarnPlayerEquipCondDelegate?.Invoke(defItem, defStartPct);
                }
            }
            else
            {
                DaggerfallUnityItem defItem = shieldBlocked
                    ? target.ItemEquipTable?.GetItem(EquipSlots.LeftHand)
                    : target.ItemEquipTable?.GetItem(DaggerfallUnityItem.GetEquipSlotForBodyPart((BodyParts)struckBodyPart));
                if (defItem != null)
                {
                    int scaled = damage * ResolveEqualizeConditionTier(defItem);
                    float div = ResolveArmorHardnessMod(defItem) * (shieldBlocked ? 0.4f : 0.2f) + 1f;
                    int defWear = (int)Mathf.Ceil((scaled + atkStr / 5) / div);
                    int defStartPct = defItem.ConditionPercentage;
                    ApplyConditionLoss(defItem, target, defWear, null, isArmor: true);
                    if (target == GameManager.Instance?.PlayerEntity)
                        PcaoReflectionCache.WarnPlayerEquipCondDelegate?.Invoke(defItem, defStartPct);
                }
            }
        }
        private static int ComputeWeaponSelfWearDamage(
            DaggerfallUnityItem weapon,
            int damage,
            int atkStr,
            int wepEq,
            bool bluntWep,
            bool missileWep)
        {
            int scaled = damage * wepEq;
            short skillId = weapon.GetWeaponSkillIDAsShort();
            if (skillId == 28)
            {
                float mult = (weapon.TemplateIndex == 113 || weapon.TemplateIndex == 114) ? 0.9f : 0.3f;
                scaled = (int)Mathf.Ceil((scaled + atkStr / 30) / (wepEq * mult + 1f));
            }
            else if (skillId != 33)
            {
                scaled = (int)Mathf.Ceil((scaled + atkStr / 10) / (wepEq * 0.2f + 1f));
            }

            int amount = 10 * scaled / 50;
            if (amount == 0 && Dice100.SuccessRoll(40))
                amount = 1;

            if (missileWep)
            {
                if (weapon.TemplateIndex == 130)
                    amount = wepEq == 1 ? 1 : (wepEq == 2 ? 2 : 3);
                else if (weapon.TemplateIndex == 129)
                    amount = wepEq == 1 ? 1 : 2;
            }
            return amount;
        }

        private static void ApplyConditionLoss(
            DaggerfallUnityItem item,
            DaggerfallEntity owner,
            int baseAmount,
            DaggerfallUnityItem attackingWeapon,
            bool isArmor)
        {
            if (item == null || owner == null)
                return;

            int amount = isArmor
                ? (attackingWeapon != null
                    ? (item.IsShield ? baseAmount : baseAmount * 2)
                    : (item.IsShield ? baseAmount / 2 : baseAmount))
                : baseAmount;

            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat != null)
            {
                float mult = CustomMaterialMultiplierResolver.ResolvePhysicalConditionLossMultiplier(item, mat, attackingWeapon);
                amount = mult <= 0f ? 0 : Mathf.Max(0, (int)Mathf.Round(amount * mult));
            }
            if (amount <= 0)
                return;

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            bool fadeEnchanted = PcaoReflectionCache.FadingEnchantedItemsModule && owner == player && item.IsEnchanted;
            if (fadeEnchanted)
                item.LowerCondition(amount, owner, player.Items);
            else
                item.LowerCondition(amount, owner);

            if (item.currentCondition <= 0 && owner == player && mat != null)
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(player);
        }

        private static int ResolveWeaponMaterialMod(DaggerfallUnityItem weapon)
        {
            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(weapon);
            return mat != null ? mat.DamageModifier : weapon.GetWeaponMaterialModifier();
        }

        private static int ResolveEqualizeConditionTier(DaggerfallUnityItem item)
        {
            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(item);
            if (mat != null)
                return MapEquivalentTierToHardness(mat.EquivalentTier);

            int val = item.NativeMaterialValue;
            if (val >= 0 && val <= 9)
                return val <= 2 ? 1 : Mathf.Clamp(val - 1, 1, 8);
            if (val >= 256 && val <= 521)
                return val <= 514 ? 1 : Mathf.Clamp(val - 513, 1, 8);
            return 1;
        }

        private static int ResolveArmorHardnessMod(DaggerfallUnityItem armor)
        {
            CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(armor);
            if (mat != null)
                return MapEquivalentTierToHardness(mat.EquivalentTier);

            switch (armor.NativeMaterialValue)
            {
                case 0: return 1;
                case 256:
                case 259:
                case 512: return 2;
                case 513:
                case 514: return 3;
                case 515: return 4;
                case 516:
                case 517:
                case 518: return 5;
                case 519: return 6;
                case 520: return 7;
                case 521: return 8;
                default: return 1;
            }
        }
        private static int ComputePercentageReductionAverage(
            DaggerfallUnityItem item,
            int tier,
            int damage,
            float naturalDamResist,
            bool isShield)
        {
            float condMult = PcaoReflectionCache.CondBasedEffectModule ? ResolveConditionFactor(item) : 1f;
            float basePct;
            float capPct;
            if (isShield)
            {
                switch (tier)
                {
                    case 1: basePct = 0.68f; capPct = 0.81f; break;
                    case 2: basePct = 0.64f; capPct = 0.77f; break;
                    case 3: basePct = 0.58f; capPct = 0.70f; break;
                    case 4: basePct = 0.52f; capPct = 0.66f; break;
                    case 5: basePct = 0.49f; capPct = 0.62f; break;
                    case 6: basePct = 0.45f; capPct = 0.61f; break;
                    case 7: basePct = 0.41f; capPct = 0.54f; break;
                    case 8: basePct = 0.38f; capPct = 0.47f; break;
                    case 9: basePct = 0.34f; capPct = 0.41f; break;
                    case 10: basePct = 0.30f; capPct = 0.35f; break;
                    default: basePct = 1.00f; capPct = 1.00f; break;
                }
            }
            else
            {
                switch (tier)
                {
                    case 1: basePct = 0.83f; capPct = 0.93f; break;
                    case 2: basePct = 0.81f; capPct = 0.93f; break;
                    case 3: basePct = 0.86f; capPct = 0.92f; break;
                    case 4: basePct = 0.78f; capPct = 0.90f; break;
                    case 5: basePct = 0.73f; capPct = 0.87f; break;
                    case 6: basePct = 0.65f; capPct = 0.84f; break;
                    case 7: basePct = 0.58f; capPct = 0.81f; break;
                    case 8: basePct = 0.51f; capPct = 0.76f; break;
                    case 9: basePct = 0.42f; capPct = 0.65f; break;
                    case 10: basePct = 0.35f; capPct = 0.56f; break;
                    default: basePct = 1.00f; capPct = 1.00f; break;
                }
            }
            return (int)Mathf.Round(damage * (Mathf.Min(basePct * condMult, capPct) - naturalDamResist));
        }

        private static float ResolveConditionFactor(DaggerfallUnityItem armor)
        {
            if (armor == null)
                return 1f;
            int pct = armor.ConditionPercentage;
            if (pct >= 92) return 0.85f;
            if (pct >= 76) return 0.95f;
            if (pct >= 61) return 1.00f;
            if (pct >= 41) return 1.10f;
            if (pct >= 16) return 1.20f;
            if (pct >= 6) return 1.35f;
            return 1.50f;
        }

        private static int InvokePctReducWeapon(
            DaggerfallUnityItem item, int tier, int atkStr, int damage, bool bluntWep, int wepWeight, bool shieldBlocked, float natRes)
        {
            if (PcaoReflectionCache.PctReducWeaponDelegate != null)
                return PcaoReflectionCache.PctReducWeaponDelegate(item, tier, atkStr, damage, bluntWep, wepWeight, shieldBlocked, natRes);

            int baseDmgTaken = ComputePercentageReductionAverage(item, tier, damage, natRes, shieldBlocked);
            if (!bluntWep)
                return baseDmgTaken;

            float bluntBonus = Mathf.Clamp(0.06f + (wepWeight * 0.01f), 0.06f, 0.14f);
            return Mathf.Max(0, baseDmgTaken + (int)Mathf.Round(damage * bluntBonus));
        }


        private static int InvokePctReducUnarmed(
            DaggerfallUnityItem item, int tier, int atkStr, int damage, bool shieldBlocked, float natRes)
        {
            return PcaoReflectionCache.PctReducUnarmedDelegate != null
                ? PcaoReflectionCache.PctReducUnarmedDelegate(item, tier, atkStr, damage, shieldBlocked, natRes)
                : (int)Mathf.Round(damage * (1f - natRes));
        }

        private static bool RollShieldBlockFallback(DaggerfallEntity target, bool strongSpot, DaggerfallUnityItem shield)
        {
            float baseChance = shield.TemplateIndex == 109 ? (strongSpot ? 30f : 20f)
                : shield.TemplateIndex == 110 ? (strongSpot ? 35f : 10f)
                : shield.TemplateIndex == 111 ? (strongSpot ? 45f : 5f)
                : shield.TemplateIndex == 112 ? (strongSpot ? 55f : -5f)
                : (strongSpot ? 40f : 0f);
            float statBonus = (target.Stats.LiveAgility - 50) * 0.3f
                + (target.Stats.LiveSpeed - 50) * (strongSpot ? 0.3f : 0.2f)
                + (target.Stats.LiveStrength - 50) * (strongSpot ? 0.3f : 0.2f)
                + (target.Stats.LiveEndurance - 50) * (strongSpot ? 0.2f : 0.1f)
                + (target.Stats.LiveWillpower - 50) * 0.1f
                + (target.Stats.LiveLuck - 50) * 0.1f;
            return Dice100.SuccessRoll((int)Mathf.Round(baseChance + statBonus));
        }

        private static int MapEquivalentTierToArmorTier(WeaponMaterialTypes tier)
        {
            switch (tier)
            {
                case WeaponMaterialTypes.Iron: return 4;
                case WeaponMaterialTypes.Steel: return 5;
                case WeaponMaterialTypes.Silver:
                case WeaponMaterialTypes.Elven: return 6;
                case WeaponMaterialTypes.Dwarven: return 7;
                case WeaponMaterialTypes.Mithril:
                case WeaponMaterialTypes.Adamantium: return 8;
                case WeaponMaterialTypes.Ebony: return 9;
                case WeaponMaterialTypes.Orcish:
                case WeaponMaterialTypes.Daedric: return 10;
                default: return 1;
            }
        }

        private static int MapEquivalentTierToShieldTier(WeaponMaterialTypes tier)
        {
            switch (tier)
            {
                case WeaponMaterialTypes.Iron: return 3;
                case WeaponMaterialTypes.Steel: return 4;
                case WeaponMaterialTypes.Silver: return 5;
                case WeaponMaterialTypes.Elven: return 6;
                case WeaponMaterialTypes.Dwarven: return 7;
                case WeaponMaterialTypes.Mithril: return 8;
                case WeaponMaterialTypes.Adamantium:
                case WeaponMaterialTypes.Ebony: return 9;
                case WeaponMaterialTypes.Orcish:
                case WeaponMaterialTypes.Daedric: return 10;
                default: return 1;
            }
        }

        private static int MapEquivalentTierToHardness(WeaponMaterialTypes tier)
        {
            switch (tier)
            {
                case WeaponMaterialTypes.Iron: return 1;
                case WeaponMaterialTypes.Steel:
                case WeaponMaterialTypes.Silver: return 2;
                case WeaponMaterialTypes.Elven: return 3;
                case WeaponMaterialTypes.Dwarven: return 4;
                case WeaponMaterialTypes.Mithril: return 5;
                case WeaponMaterialTypes.Adamantium: return 6;
                case WeaponMaterialTypes.Ebony: return 7;
                case WeaponMaterialTypes.Orcish:
                case WeaponMaterialTypes.Daedric: return 8;
                default: return 1;
            }
        }
    }
}
