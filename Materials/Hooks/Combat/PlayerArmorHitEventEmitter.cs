using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Emits incoming armor, armor-type (including <c>Shield</c> and R&amp;R-Items <c>Mail</c>/<c>Brigandine</c>),
    /// armor-material, per-slot/per-type damage mitigation (guarded on <c>mitigated &gt; 0</c>), and
    /// unarmored-slot combat events into <see cref="SkillEventTriggerSystem"/> whenever the player is struck.
    /// </summary>
    /// <seealso cref="MaterialAttackPipeline"/>
    /// <seealso cref="CustomMaterialCombatHooks"/>
    /// <seealso cref="EventTriggerKeys"/>
    internal static class PlayerArmorHitEventEmitter
    {
        private const string LABEL_SHIELD = "Shield";

        // DFU AC baseline & estimated mitigation constants
        private const int UNARMORED_AC_BASELINE = 100;
        private const int MAX_AC_POINTS = 120;
        private const float MITIGATION_PER_AC_POINT = 0.005f;
        private const float MAX_AC_MITIGATION_RATIO = 0.60f;

        private static readonly HashSet<string> emittedTypesThisHit =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, int> mitigatedByTypeThisHit =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Evaluates protecting armor/shields on <paramref name="struckBodyPart"/> for
        /// <paramref name="player"/> and dispatches incoming armor, mitigation, armor-material,
        /// or unarmored-slot events.
        /// </summary>
        /// <param name="player">Defending player entity.</param>
        /// <param name="attacker">Attacking entity.</param>
        /// <param name="attackerWeapon">Attacking weapon item, or <see langword="null"/> if unarmed.</param>
        /// <param name="struckBodyPart">Struck <see cref="BodyParts"/> integer index.</param>
        /// <param name="finalDamageTaken">Net post-mitigation damage dealt to <paramref name="player"/>.</param>
        internal static void EmitPlayerStruckArmorEvents(
            PlayerEntity player,
            DaggerfallEntity attacker,
            DaggerfallUnityItem attackerWeapon,
            int struckBodyPart,
            int finalDamageTaken)
        {
            if (player == null || finalDamageTaken <= 0)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents: early exit (player null or finalDamageTaken <= 0).");
                return;
            }

            short damageTakenShort = (short)Mathf.Clamp(finalDamageTaken, 1, short.MaxValue);
            string slotName = ResolveBodyPartName(struckBodyPart);
            List<DaggerfallUnityItem> protectingItems =
                CustomMaterialDefenseResolver.GetPhysicalDefenseItemsForBodyPart(player, struckBodyPart);

            if (protectingItems == null || protectingItems.Count == 0)
            {
                EmitUnarmoredHitEvents(slotName, damageTakenShort);
                return;
            }

            SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_ARMOR_HIT, damageTakenShort);
            if (!string.IsNullOrEmpty(slotName))
                SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_ARMOR_HIT_SLOT}:{slotName}", damageTakenShort);

            int slotAcMitigation = EstimateSlotAcMitigation(player, struckBodyPart, finalDamageTaken);
            int perPieceAcShare = protectingItems.Count > 1 ? slotAcMitigation / protectingItems.Count : slotAcMitigation;
            int totalMitigatedAllPieces = 0;

            emittedTypesThisHit.Clear();
            for (int i = 0; i < protectingItems.Count; i++)
            {
                totalMitigatedAllPieces += EmitSinglePieceArmorEvents(
                    protectingItems[i], attacker, attackerWeapon, damageTakenShort, perPieceAcShare);
            }

            if (totalMitigatedAllPieces > 0)
            {
                short clampedTotalMitigated = (short)Mathf.Clamp(totalMitigatedAllPieces, 1, short.MaxValue);
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_ARMOR_MITIGATED, clampedTotalMitigated);
                EmitMitigatedByType(protectingItems, attacker, attackerWeapon, perPieceAcShare);
            }

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents: slot='{slotName}', dmgTaken={damageTakenShort}, totalMitigated={totalMitigatedAllPieces}, pieces={protectingItems.Count}.");
        }

        private static void EmitUnarmoredHitEvents(string slotName, short damageTakenShort)
        {
            SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_UNARMORED_HIT, damageTakenShort);
            if (!string.IsNullOrEmpty(slotName))
                SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_UNARMORED_HIT_SLOT}:{slotName}", damageTakenShort);
        }

        private static int EmitSinglePieceArmorEvents(
            DaggerfallUnityItem piece,
            DaggerfallEntity attacker,
            DaggerfallUnityItem attackerWeapon,
            short damageTakenShort,
            int perPieceAcShare)
        {
            CustomMaterialDefinition pieceMat = CustomMaterialRegistry.GetMaterialForItem(piece);
            int pieceDr = ComputeSingleItemDamageReduction(pieceMat, attacker, attackerWeapon);
            int pieceMitigated = Mathf.Clamp(pieceDr + perPieceAcShare, 0, short.MaxValue);

            string armorTypeLabel = ResolveArmorTypeLabel(piece, pieceMat);
            if (!string.IsNullOrEmpty(armorTypeLabel) && emittedTypesThisHit.Add(armorTypeLabel))
                SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_ARMOR_HIT_TYPE}:{armorTypeLabel}", damageTakenShort);

            if (pieceMat != null)
            {
                EmitCustomArmorMaterialEvents(pieceMat.MaterialId, damageTakenShort, (short)pieceMitigated);
            }
            else
            {
                string vanillaMaterialName = ResolveVanillaArmorMaterialName(piece);
                if (!string.IsNullOrEmpty(vanillaMaterialName))
                    EmitVanillaArmorMaterialEvents(vanillaMaterialName, damageTakenShort, (short)pieceMitigated);
            }

            return pieceMitigated;
        }

        private static void EmitCustomArmorMaterialEvents(string materialId, short damageTaken, short damageMitigated)
        {
            SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_ARMOR_MATERIAL_HIT, damageTaken);
            SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_ARMOR_MATERIAL_HIT}:{materialId}", damageTaken);
            if (damageMitigated > 0)
            {
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_ARMOR_MATERIAL_MITIGATED, damageMitigated);
                SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_ARMOR_MATERIAL_MITIGATED}:{materialId}", damageMitigated);
            }
        }

        /// <summary>
        /// Emits material-scoped incoming hit and mitigation events for vanilla armor/shields
        /// (<c>OnArmorMaterialHit:&lt;Material&gt;</c> and <c>OnArmorMaterialMitigated:&lt;Material&gt;</c>)
        /// without firing un-suffixed custom-material events.
        /// </summary>
        private static void EmitVanillaArmorMaterialEvents(string vanillaMaterialName, short damageTaken, short damageMitigated)
        {
            SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_ARMOR_MATERIAL_HIT}:{vanillaMaterialName}", damageTaken);
            if (damageMitigated > 0)
                SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_ARMOR_MATERIAL_MITIGATED}:{vanillaMaterialName}", damageMitigated);
        }

        /// <summary>
        /// Maps a vanilla armor or shield <see cref="DaggerfallUnityItem"/> to its canonical material name
        /// (<c>Leather</c>, <c>Chain</c>, or <c>Iron..Daedric</c>), using raw <c>nativeMaterialValue</c>
        /// so <c>RoleplayRealism-Items</c> Mail/Brigandine offset overrides still resolve their metal tier.
        /// </summary>
        private static string ResolveVanillaArmorMaterialName(DaggerfallUnityItem piece)
        {
            if (piece == null)
                return string.Empty;

            ArmorMaterialTypes armorMat = (ArmorMaterialTypes)piece.nativeMaterialValue;
            switch (armorMat)
            {
                case ArmorMaterialTypes.Leather:
                    return CombatDomainKeys.ARMOR_VISUAL_LEATHER;
                case ArmorMaterialTypes.Chain:
                case ArmorMaterialTypes.Chain2:
                    return CombatDomainKeys.ARMOR_VISUAL_CHAIN;
                case ArmorMaterialTypes.Iron:
                    return CombatDomainKeys.MATERIAL_IRON;
                case ArmorMaterialTypes.Steel:
                    return CombatDomainKeys.MATERIAL_STEEL;
                case ArmorMaterialTypes.Silver:
                    return CombatDomainKeys.MATERIAL_SILVER;
                case ArmorMaterialTypes.Elven:
                    return CombatDomainKeys.MATERIAL_ELVEN;
                case ArmorMaterialTypes.Dwarven:
                    return CombatDomainKeys.MATERIAL_DWARVEN;
                case ArmorMaterialTypes.Mithril:
                    return CombatDomainKeys.MATERIAL_MITHRIL;
                case ArmorMaterialTypes.Adamantium:
                    return CombatDomainKeys.MATERIAL_ADAMANTIUM;
                case ArmorMaterialTypes.Ebony:
                    return CombatDomainKeys.MATERIAL_EBONY;
                case ArmorMaterialTypes.Orcish:
                    return CombatDomainKeys.MATERIAL_ORCISH;
                case ArmorMaterialTypes.Daedric:
                    return CombatDomainKeys.MATERIAL_DAEDRIC;
                default:
                    return string.Empty;
            }
        }

        private static void EmitMitigatedByType(
            List<DaggerfallUnityItem> protectingItems,
            DaggerfallEntity attacker,
            DaggerfallUnityItem attackerWeapon,
            int perPieceAcShare)
        {
            mitigatedByTypeThisHit.Clear();
            for (int i = 0; i < protectingItems.Count; i++)
            {
                DaggerfallUnityItem piece = protectingItems[i];
                CustomMaterialDefinition pieceMat = CustomMaterialRegistry.GetMaterialForItem(piece);
                string armorTypeLabel = ResolveArmorTypeLabel(piece, pieceMat);
                if (string.IsNullOrEmpty(armorTypeLabel))
                    continue;

                int pieceDr = ComputeSingleItemDamageReduction(pieceMat, attacker, attackerWeapon);
                int pieceMitigated = Mathf.Max(0, pieceDr + perPieceAcShare);
                if (pieceMitigated <= 0)
                    continue;

                mitigatedByTypeThisHit.TryGetValue(armorTypeLabel, out int existing);
                mitigatedByTypeThisHit[armorTypeLabel] = existing + pieceMitigated;
            }

            foreach (var kvp in mitigatedByTypeThisHit)
            {
                short typeMitigated = (short)Mathf.Clamp(kvp.Value, 1, short.MaxValue);
                SkillEventTriggerSystem.FireEvent($"{EventTriggerKeys.ON_ARMOR_MITIGATED_TYPE}:{kvp.Key}", typeMitigated);
            }
        }

        private static int ComputeSingleItemDamageReduction(
            CustomMaterialDefinition mat,
            DaggerfallEntity attacker,
            DaggerfallUnityItem attackerWeapon)
        {
            if (mat == null)
                return 0;

            int rawDr = mat.FlatDamageReduction
                + CustomMaterialTargetResolver.ResolveTargetDictionaryValue(mat.DamageReductionVsTarget, attacker)
                + CustomMaterialWeaponAttackResolver.ResolveWeaponTypeDictionaryValue(mat.DamageReductionVsWeaponType, attackerWeapon)
                + CustomMaterialWeaponAttackResolver.ResolveWeaponMaterialDictionaryValue(mat.DamageReductionVsMaterial, attackerWeapon);
            return Mathf.Max(0, rawDr);
        }

        private static int EstimateSlotAcMitigation(PlayerEntity player, int struckBodyPart, int finalDamageTaken)
        {
            sbyte[] armorValues = player.ArmorValues;
            if (armorValues == null || struckBodyPart < 0 || struckBodyPart >= armorValues.Length)
                return 0;

            int acPoints = Mathf.Clamp(UNARMORED_AC_BASELINE - armorValues[struckBodyPart], 0, MAX_AC_POINTS);
            if (acPoints <= 0)
                acPoints = PcaoDefenseAndArmorHelper.EstimateAcEquivalentPoints(player, struckBodyPart);
            if (acPoints <= 0)
                return 0;

            float mitigationRatio = Mathf.Clamp(acPoints * MITIGATION_PER_AC_POINT, 0f, MAX_AC_MITIGATION_RATIO);
            return Mathf.Max(1, Mathf.RoundToInt(finalDamageTaken * (mitigationRatio / (1f - mitigationRatio))));
        }

        private static string ResolveArmorTypeLabel(DaggerfallUnityItem piece, CustomMaterialDefinition mat)
        {
            if (piece == null)
                return string.Empty;

            if (piece.IsShield)
                return LABEL_SHIELD;

            if (CustomMaterialCapCompat.TryResolveArmorHitTypeLabel(piece, out string capLabel))
                return capLabel;

            if (CustomMaterialRriCompat.TryResolveArmorHitTypeLabel(piece, mat, out string rriLabel))
                return rriLabel;

            ArmorMaterialTypes armorMat = mat != null
                ? CustomMaterialArmorSilhouetteResolver.ResolveTargetArmorMaterialType(mat)
                : (ArmorMaterialTypes)piece.NativeMaterialValue;

            if (armorMat == ArmorMaterialTypes.Leather)
                return CombatDomainKeys.ARMOR_VISUAL_LEATHER;
            if (armorMat == ArmorMaterialTypes.Chain || armorMat == ArmorMaterialTypes.Chain2)
                return CombatDomainKeys.ARMOR_VISUAL_CHAIN;
            return CombatDomainKeys.ARMOR_VISUAL_PLATE;
        }

        private static string ResolveBodyPartName(int struckBodyPart)
        {
            return Enum.IsDefined(typeof(BodyParts), struckBodyPart)
                ? ((BodyParts)struckBodyPart).ToString()
                : string.Empty;
        }
    }
}
