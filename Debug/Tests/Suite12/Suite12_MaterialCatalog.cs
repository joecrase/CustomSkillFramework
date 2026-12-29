using System;
using System.Collections.Generic;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Centralized material IDs and registration helpers for <c>Suite 12</c> physical combat,
    /// defense stacking, isolation, and stocking tests (<c>csf_s12_*</c>).
    /// </summary>
    internal static class Suite12_MaterialCatalog
    {
        internal const string MAT_PVE_WEP = "csf_s12_pve_wep";
        internal const string MAT_PVE_ARMOR = "csf_s12_pve_armor";
        internal const string MAT_PVE_BRITTLE = "csf_s12_pve_brittle";
        internal const string MAT_PVE_ETERNAL = "csf_s12_pve_eternal";

        internal const string MAT_EVP_WEP = "csf_s12_evp_wep";
        internal const string MAT_EVP_ARMOR = "csf_s12_evp_armor";
        internal const string MAT_EVP_SHIELD = "csf_s12_evp_shield";

        internal const string MAT_EVE_WEP = "csf_s12_eve_wep";
        internal const string MAT_EVE_ARMOR = "csf_s12_eve_armor";
        internal const string MAT_EVE_NATURAL_SPAWN = "csf_s12_eve_natural_spawn";

        internal const string MAT_HIT_ACC_WEP = "csf_s12_hit_acc_wep";
        internal const string MAT_HIT_EVADE_ARMOR = "csf_s12_hit_evade_armor";
        internal const string MAT_HIT_TIER_WEP = "csf_s12_hit_tier_wep";
        internal const string MAT_HIT_IGNORE_WEP = "csf_s12_hit_ignore_wep";
        internal const string MAT_HIT_STATS_WEP = "csf_s12_hit_stats_wep";
        internal const string MAT_HIT_TAG_ARMOR = "csf_s12_hit_tag_armor";

        internal const string MAT_ISO_DUAL_ELEM = "csf_s12_iso_dual_elem";
        internal const string MAT_ISO_ELEM_ONLY = "csf_s12_iso_elem_only";
        internal const string MAT_ISO_UNDEAD_WEP = "csf_s12_iso_undead_wep";
        internal const string MAT_ISO_BLUNT_SILVER_ARMOR = "csf_s12_iso_blunt_silver_armor";
        internal const string MAT_ISO_CALLBACKS = "csf_s12_iso_callbacks";
        internal const string MAT_ISO_ENCH_REPAIR = "csf_s12_iso_ench_repair";

        internal const string MAT_EDGE_CURSED_WEP = "csf_s12_edge_cursed_wep";
        internal const string MAT_EDGE_CURSED_ARMOR = "csf_s12_edge_cursed_armor";
        internal const string MAT_EDGE_STACK_ARMOR = "csf_s12_edge_stack_armor";
        internal const string MAT_EDGE_STACK_SHIELD = "csf_s12_edge_stack_shield";
        internal const string MAT_EDGE_POS_PIECE = "csf_s12_edge_pos_piece";
        internal const string MAT_EDGE_GRANULAR_PREC = "csf_s12_edge_granular_prec";
        internal const string MAT_EDGE_POISON_NOBYPASS = "csf_s12_edge_poison_nobypass";
        internal const string MAT_EDGE_POISON_BYPASS = "csf_s12_edge_poison_bypass";
        internal const string MAT_EDGE_POISON_WARD_ARMOR = "csf_s12_edge_poison_ward_armor";
        internal const string MAT_EDGE_EXTREME_WARD = "csf_s12_edge_extreme_ward";
        internal const string MAT_EDGE_EXTREME_WEAK = "csf_s12_edge_extreme_weak";

        internal const string MAT_M1_ALL_POS = "csf_s12_m1_all_pos";
        internal const string MAT_M1_ALL_NEG = "csf_s12_m1_all_neg";
        internal const string MAT_M1_ALL_MIXED = "csf_s12_m1_all_mixed";
        internal const string MAT_M2_MAT_A_HIGH = "csf_s12_m2_matA_high";
        internal const string MAT_M2_MAT_B_CAP = "csf_s12_m2_matB_cap";
        internal const string MAT_M2_MAT_C_CURSED = "csf_s12_m2_matC_cursed";
        internal const string MAT_M2_MAT_D_SHIELD = "csf_s12_m2_matD_shield";
        internal const string MAT_M3_POIS_HALF_PERPIECE = "csf_s12_m3_pois_half_perpiece";
        internal const string MAT_M3_POIS_HALF_HIGHEST = "csf_s12_m3_pois_half_highest";
        internal const string MAT_M3_POIS_CURSE_PERPIECE = "csf_s12_m3_pois_curse_perpiece";
        internal const string MAT_M4_DAEDROTH_COMBO = "csf_s12_m4_daedroth_combo";
        internal const string MAT_M5_SHOP_ONLY = "csf_s12_m5_shop_only";
        internal const string MAT_M5_LOOT_ONLY = "csf_s12_m5_loot_only";
        internal const string MAT_M5_HIGH_LVL_SHOP = "csf_s12_m5_high_lvl_shop";
        internal const string MAT_M5_ZERO_WEIGHT = "csf_s12_m5_zero_weight";
        internal const string MAT_M5_TAG_ARMOR = "csf_s12_m5_tag_armor";
        internal const string MAT_M5_TAG_WEAPON = "csf_s12_m5_tag_weapon";
        internal const string MAT_M5_TAG_SHIELD = "csf_s12_m5_tag_shield";
        internal const string MAT_M5_TAG_LONGSWORD = "csf_s12_m5_tag_longsword";
        internal const string MAT_M6_INTRA_OFF_WEP = "csf_s12_m6_intra_off_wep";
        internal const string MAT_M6_OPPOSING_DEF = "csf_s12_m6_opposing_def";
        internal const string MAT_M6_STACK_PIECE = "csf_s12_m6_stack_piece";
        internal const string MAT_M6_HUM_COMBO_WEP = "csf_s12_m6_hum_combo_wep";

        internal const string MAT_XFORM_HUM_SLAYER = "csf_s12_xform_hum_slayer";
        internal const string MAT_XFORM_UND_SLAYER = "csf_s12_xform_und_slayer";
        internal const string MAT_XFORM_HUM_WARD = "csf_s12_xform_hum_ward";
        internal const string MAT_XFORM_UND_WARD = "csf_s12_xform_und_ward";
        internal const string MAT_XFORM_DUAL_SLAYER = "csf_s12_xform_dual_slayer";
        internal const string MAT_XFORM_DUAL_WARD = "csf_s12_xform_dual_ward";

        internal const string MAT_12P_FRAGILE_ARMOR = "csf_s12_12p_fragile_armor";
        internal const string MAT_12P_REINFORCED_ARMOR = "csf_s12_12p_reinforced_armor";
        internal const string MAT_12P_ETERNAL_SHIELD = "csf_s12_12p_eternal_shield";
        internal const string MAT_12P_POLEARM_WEP = "csf_s12_12p_polearm_wep";
        internal const string MAT_12P_PIERCING_WEP = "csf_s12_12p_piercing_wep";
        internal const string MAT_12P_UNTAGGED_WEP = "csf_s12_12p_untagged_wep";
        internal const string MAT_12P_POLEARM_WARD_ARMOR = "csf_s12_12p_polearm_ward_armor";
        internal const string MAT_12P_POLEARM_VULN_ARMOR = "csf_s12_12p_polearm_vuln_armor";

        private static int GetVanillaSaveSuppressionSentinel()
        {
            return MightyMagickCompat.IsSavingThrowActive ? 0 : -200;
        }

        internal static void RegisterPlayerVsEnemyMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PVE_WEP,
                DisplayName = "Aetherblade",
                EquivalentTier = WeaponMaterialTypes.Silver,
                CanHitTargets = new List<string> { MonsterGroupNames.DAEDRA },
                DamageModifier = 6,
                ToHitModifier = 100,
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.DAEDRA, 8 }, { CombatDomainKeys.TARGET_HUMANOID, 8 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PVE_ARMOR,
                DisplayName = "Prismplate",
                ArmorRating = 10,
                FlatDamageReduction = 3,
                DefenseStackMode = DefenseStackMode.PerPiece,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 4 } },
                DamageReductionVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.WEAPON_WARHAMMER, -12 }, { CombatDomainKeys.WEAPON_BLUNT, -6 },
                    { CombatDomainKeys.WEAPON_SLASHING, 6 }, { CombatDomainKeys.WEAPON_PIERCING, 4 }, { CombatDomainKeys.WEAPON_UNARMED, 5 }
                },
                DamageReductionVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.MATERIAL_SILVER, -5 }, { CombatDomainKeys.MATERIAL_DAEDRIC, 30 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_PVE_BRITTLE, DisplayName = "Glassedge", DamageModifier = 12, ToHitModifier = 100, ConditionLossMultiplier = 3.0f });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_PVE_ETERNAL, DisplayName = "Stariron", ConditionLossMultiplier = 0.0f });
        }

        internal static void RegisterEnemyVsPlayerMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EVP_WEP,
                DisplayName = "Reaversteel",
                EquivalentTier = WeaponMaterialTypes.Ebony,
                DamageModifier = 7,
                ToHitModifier = 100,
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 6 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EVP_ARMOR,
                DisplayName = "Aegisplate",
                ArmorRating = 12,
                FlatDamageReduction = 3,
                DefenseStackMode = DefenseStackMode.PerPiece,
                MaxStackBonus = 20,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 4 }, { MonsterGroupNames.UNDEAD, 5 } },
                DamageReductionVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.WEAPON_SLASHING, 5 }, { CombatDomainKeys.WEAPON_BLUNT, -6 }, { CombatDomainKeys.WEAPON_UNARMED, 4 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_EVP_SHIELD, DisplayName = "Bulwarkite", ArmorRating = 6, FlatDamageReduction = 4, DefenseStackMode = DefenseStackMode.PerPiece, MaxStackBonus = 20 });
        }

        internal static void RegisterEnemyVsEnemyMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EVE_WEP,
                DisplayName = "Dusksteel",
                EquivalentTier = WeaponMaterialTypes.Ebony,
                DamageModifier = 6,
                ToHitModifier = 100,
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 5 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EVE_ARMOR,
                DisplayName = "Ironbark",
                ArmorRating = 10,
                FlatDamageReduction = 3,
                DefenseStackMode = DefenseStackMode.VanillaParity,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 3 } },
                DamageReductionVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.WEAPON_SLASHING, 4 }, { CombatDomainKeys.WEAPON_BLUNT, -5 } }
            });
        }

        internal static void RegisterNaturalSpawnMaterial()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EVE_NATURAL_SPAWN,
                DisplayName = "Spawnforged",
                ArmorRating = 8,
                DamageModifier = 5,
                DropWeight = 100000f,
                AllowLoot = true,
                MinPlayerLevel = 1
            });
        }

        internal static void RegisterRemainingFieldMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_HIT_ACC_WEP,
                DisplayName = "Truestrike",
                DamageModifier = 6,
                ToHitModifier = 45,
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 45 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_HIT_EVADE_ARMOR,
                DisplayName = "Mirageweave",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 45 } },
                DefenseToHitVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.WEAPON_SLASHING, 45 } },
                DefenseToHitVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.MATERIAL_SILVER, 45 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_HIT_TIER_WEP, DisplayName = "Daedrabane", EquivalentTier = WeaponMaterialTypes.Iron, CanHitTiers = new List<WeaponMaterialTypes> { WeaponMaterialTypes.Daedric }, DamageModifier = 8, ToHitModifier = 100 });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_HIT_IGNORE_WEP, DisplayName = "Voidpiercer", EquivalentTier = WeaponMaterialTypes.Iron, IgnoreMaterialCheck = true, DamageModifier = 8, ToHitModifier = 100 });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_HIT_STATS_WEP, DisplayName = "Runegold", ConditionMultiplier = 2.0f, WeightMultiplier = 0.5f, ValueMultiplier = 3.0f, WeaponEnchantmentMultiplier = 2.5f, CanBeRepaired = true, CanBeEnchanted = true, MetalDyeColor = DyeColors.Blue, WeaponTintColor = "#3366FF" });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_HIT_TAG_ARMOR,
                DisplayName = "TaggedPlate",
                ArmorRating = 9,
                DropWeight = 100000f,
                AllowLoot = true,
                MinPlayerLevel = 1,
                TargetWeaponTags = new List<string> { "Armor" }
            });
        }

        internal static void RegisterIsolationMaterials()
        {
            int failSave = GetVanillaSaveSuppressionSentinel();
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_ISO_DUAL_ELEM,
                DisplayName = "Pyrovolt",
                ArmorRating = 8,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, failSave }, { CombatDomainKeys.ELEMENT_SHOCK, failSave }, { CombatDomainKeys.ELEMENT_COLD, failSave }, { CombatDomainKeys.ELEMENT_POISON, failSave }, { CombatDomainKeys.ELEMENT_MAGIC, failSave } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 10 }, { CombatDomainKeys.ELEMENT_SHOCK, 20 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_ISO_ELEM_ONLY,
                DisplayName = "Triward",
                ArmorRating = 8,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, failSave }, { CombatDomainKeys.ELEMENT_SHOCK, failSave }, { CombatDomainKeys.ELEMENT_COLD, failSave }, { CombatDomainKeys.ELEMENT_POISON, failSave }, { CombatDomainKeys.ELEMENT_MAGIC, failSave } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_ELEMENTAL, 12 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_ISO_UNDEAD_WEP,
                DisplayName = "Sunsteel",
                EquivalentTier = WeaponMaterialTypes.Iron,
                CanHitTargets = new List<string> { MonsterGroupNames.UNDEAD },
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 25 } },
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 25 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_ISO_BLUNT_SILVER_ARMOR,
                DisplayName = "Maceward",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                DamageReductionVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.WEAPON_BLUNT, 25 } },
                DefenseToHitVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.WEAPON_BLUNT, 25 } },
                DamageReductionVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.MATERIAL_SILVER, 25 } },
                DefenseToHitVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.MATERIAL_SILVER, 25 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_ISO_ENCH_REPAIR, DisplayName = "Arcanite", WeaponEnchantmentMultiplier = 2.0f, ArmorEnchantmentMultiplier = 1.5f, RepairCostMultiplier = 2.5f, MinPlayerLevel = 25, DropWeight = 100000f, AllowLoot = true });
        }

        internal static void RegisterCallbackMaterial(Action onEquip, Action onUnequip)
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_ISO_CALLBACKS,
                DisplayName = "Callbacksteel",
                ArmorRating = 6,
                CanBeEnchanted = false,
                CanBeRepaired = false,
                OnEquipCallback = _ => onEquip?.Invoke(),
                OnUnequipCallback = _ => onUnequip?.Invoke()
            });
        }

        internal static void RegisterEnemyGroupPair(string wepId, string armId, string targetGroup)
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = wepId,
                DisplayName = $"{targetGroup}Bane",
                EquivalentTier = WeaponMaterialTypes.Iron,
                CanHitTargets = new List<string> { targetGroup },
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { targetGroup, 50 } },
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { targetGroup, 50 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = armId,
                DisplayName = $"{targetGroup}Ward",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { targetGroup, 15 } },
                DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { targetGroup, 50 } }
            });
        }

        internal static void RegisterEdgeCaseMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EDGE_CURSED_WEP,
                DisplayName = "Blightiron",
                DamageModifier = -6,
                ToHitModifier = -35,
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, -25 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EDGE_CURSED_ARMOR,
                DisplayName = "Fragileglass",
                ArmorRating = -6,
                FlatDamageReduction = -8,
                DefenseStackMode = DefenseStackMode.PerPiece,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, -10 } },
                DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, -35 } },
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, -10 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_EDGE_STACK_ARMOR, DisplayName = "Stackplate", ArmorRating = 4, FlatDamageReduction = 5, DefenseStackMode = DefenseStackMode.PerPiece });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_EDGE_STACK_SHIELD, DisplayName = "Stackshield", ArmorRating = 4, FlatDamageReduction = 4, DefenseStackMode = DefenseStackMode.PerPiece });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_EDGE_POS_PIECE, DisplayName = "Wardplate", ArmorRating = 8, FlatDamageReduction = 12, DamageModifier = 6, DefenseStackMode = DefenseStackMode.PerPiece, SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 30 } } });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_EDGE_GRANULAR_PREC,
                DisplayName = "Hammerbane",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                DamageReductionVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.WEAPON_BLUNT, 20 }, { CombatDomainKeys.WEAPON_WARHAMMER, -15 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_EDGE_POISON_NOBYPASS, DisplayName = "Mildfang", DamageModifier = 4, ToHitModifier = 100, ApplyPoisonOnHit = Poisons.Nux_Vomica, PoisonChance = 100, BypassPoisonResistance = false });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_EDGE_POISON_BYPASS, DisplayName = "Soulfang", DamageModifier = 4, ToHitModifier = 100, ApplyPoisonOnHit = Poisons.Nux_Vomica, PoisonChance = 100, BypassPoisonResistance = true });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_EDGE_POISON_WARD_ARMOR, DisplayName = "AntitoxinPlate", ArmorRating = 4, SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_POISON, 100 } } });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_EDGE_EXTREME_WARD, DisplayName = "Omegaward", ArmorRating = 15, DefenseStackMode = DefenseStackMode.HighestOnly, SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, -100 } }, ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 500 } } });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_EDGE_EXTREME_WEAK, DisplayName = "Foamblade", DamageModifier = -50, ToHitModifier = 100 });
        }

        internal static void RegisterEdgeMatrixMaterials()
        {
            int failSave = GetVanillaSaveSuppressionSentinel();
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_M1_ALL_POS, DisplayName = "OmniWard", ArmorRating = 6, DefenseStackMode = DefenseStackMode.HighestOnly, SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_ALL, 100 } } });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_M1_ALL_NEG, DisplayName = "OmniBane", ArmorRating = 6, DefenseStackMode = DefenseStackMode.HighestOnly, SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_ALL, failSave } }, ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_ALL, -15 } } });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M1_ALL_MIXED,
                DisplayName = "OmniExceptFire",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_ALL, 100 }, { CombatDomainKeys.ELEMENT_FIRE, failSave } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_ALL, 10 }, { CombatDomainKeys.ELEMENT_FIRE, -15 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M2_MAT_A_HIGH,
                DisplayName = "StackHighA",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                MaxStackBonus = 12,
                FlatDamageReduction = 8,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 15 } },
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, failSave } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 10 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M2_MAT_B_CAP,
                DisplayName = "StackCapB",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.PerPiece,
                MaxStackBonus = 14,
                FlatDamageReduction = 6,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 10 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 8 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M2_MAT_C_CURSED,
                DisplayName = "StackCurseC",
                ArmorRating = 2,
                DefenseStackMode = DefenseStackMode.PerPiece,
                FlatDamageReduction = -5,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, -7 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, -6 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M2_MAT_D_SHIELD,
                DisplayName = "StackShieldD",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.VanillaParity,
                FlatDamageReduction = 4,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 6 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 5 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_M3_POIS_HALF_PERPIECE, DisplayName = "AntivenomPerPiece", ArmorRating = 4, DefenseStackMode = DefenseStackMode.PerPiece, PoisonDurationMultiplier = 0.5f });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_M3_POIS_HALF_HIGHEST, DisplayName = "AntivenomHighest", ArmorRating = 4, DefenseStackMode = DefenseStackMode.HighestOnly, PoisonDurationMultiplier = 0.5f });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_M3_POIS_CURSE_PERPIECE, DisplayName = "VenomMagnet", ArmorRating = 4, DefenseStackMode = DefenseStackMode.PerPiece, PoisonDurationMultiplier = 1.5f });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M4_DAEDROTH_COMBO,
                DisplayName = "DaedrothSlayer",
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.MONSTER_DAEDROTH, 20 }, { MonsterGroupNames.DAEDRA, 15 } },
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.MONSTER_DAEDROTH, 40 }, { MonsterGroupNames.DAEDRA, 30 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_M5_SHOP_ONLY, DisplayName = "GuildShopAlloy", DamageModifier = 4, ArmorRating = 6, DropWeight = 100000f, AllowShops = true, AllowLoot = false, MinPlayerLevel = 1 });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_M5_LOOT_ONLY, DisplayName = "DungeonLootAlloy", DropWeight = 100000f, AllowShops = false, AllowLoot = true, MinPlayerLevel = 1 });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_M5_HIGH_LVL_SHOP, DisplayName = "MasterworkShopAlloy", DropWeight = 100000f, AllowShops = true, AllowLoot = false, MinPlayerLevel = 25 });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_M5_ZERO_WEIGHT, DisplayName = "ZeroWeightAlloy", DropWeight = 0f, AllowShops = true, AllowLoot = true, MinPlayerLevel = 1 });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_M5_TAG_ARMOR, DisplayName = "TagArmorAlloy", TargetWeaponTags = new List<string> { "Armor" } });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_M5_TAG_WEAPON, DisplayName = "TagWeaponAlloy", TargetWeaponTags = new List<string> { "Weapon" } });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_M5_TAG_SHIELD, DisplayName = "TagShieldAlloy", TargetWeaponTags = new List<string> { "Shield" } });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_M5_TAG_LONGSWORD, DisplayName = "TagLongswordAlloy", TargetWeaponTags = new List<string> { CombatDomainKeys.WEAPON_LONGSWORD } });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M6_INTRA_OFF_WEP,
                DisplayName = "IntraDaedraBlade",
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.DAEDRA, 12 }, { MonsterGroupNames.MONSTER_DAEDROTH, 20 }, { MonsterGroupNames.MONSTER_FIRE_DAEDRA, -18 } },
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.DAEDRA, 30 }, { MonsterGroupNames.MONSTER_DAEDROTH, 40 }, { MonsterGroupNames.MONSTER_FIRE_DAEDRA, -10 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M6_OPPOSING_DEF,
                DisplayName = "OpposingDaedraWard",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.DAEDRA, 15 }, { MonsterGroupNames.MONSTER_DAEDROTH, -22 }, { MonsterGroupNames.MONSTER_FIRE_DAEDRA, 10 } },
                DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.DAEDRA, 15 }, { MonsterGroupNames.MONSTER_DAEDROTH, -22 }, { MonsterGroupNames.MONSTER_FIRE_DAEDRA, 10 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M6_STACK_PIECE,
                DisplayName = "StackDaedraPlate",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.PerPiece,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.DAEDRA, 10 }, { MonsterGroupNames.MONSTER_DAEDROTH, 12 }, { MonsterGroupNames.MONSTER_FIRE_DAEDRA, -16 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_M6_HUM_COMBO_WEP,
                DisplayName = "KnightSlayerBlade",
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 15 }, { MonsterGroupNames.CLASS_KNIGHT, 15 } },
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 25 }, { MonsterGroupNames.CLASS_KNIGHT, 25 } }
            });
        }

        internal static void RegisterTransformationMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_XFORM_HUM_SLAYER,
                DisplayName = "MortalBane",
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 25 } },
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 45 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_XFORM_UND_SLAYER,
                DisplayName = "SunBane",
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 25 } },
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 45 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_XFORM_HUM_WARD,
                DisplayName = "MortalWard",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 15 } },
                DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 45 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_XFORM_UND_WARD,
                DisplayName = "LichWard",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 15 } },
                DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 45 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_XFORM_DUAL_SLAYER,
                DisplayName = "TwilightBane",
                EquivalentTier = WeaponMaterialTypes.Silver,
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 25 }, { MonsterGroupNames.UNDEAD, 25 } },
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 45 }, { MonsterGroupNames.UNDEAD, 45 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_XFORM_DUAL_WARD,
                DisplayName = "TwilightWard",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.PerPiece,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 15 }, { MonsterGroupNames.UNDEAD, 15 } },
                DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 45 }, { MonsterGroupNames.UNDEAD, 45 } }
            });
        }

        internal static void RegisterDurabilityAndDamageTagMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_12P_FRAGILE_ARMOR,
                DisplayName = "Brittleplate",
                ArmorRating = 12,
                FlatDamageReduction = 6,
                DefenseStackMode = DefenseStackMode.PerPiece,
                ConditionLossMultiplier = 4.0f
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_12P_REINFORCED_ARMOR,
                DisplayName = "Temperedplate",
                ArmorRating = 10,
                FlatDamageReduction = 4,
                DefenseStackMode = DefenseStackMode.PerPiece,
                ConditionLossMultiplier = 0.5f
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_12P_ETERNAL_SHIELD,
                DisplayName = "Aegisbulwark",
                ShieldArmorRating = 6,
                FlatDamageReduction = 4,
                DefenseStackMode = DefenseStackMode.PerPiece,
                ConditionLossMultiplier = 0.0f
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_12P_POLEARM_WEP,
                DisplayName = "Glaivesteel",
                EquivalentTier = WeaponMaterialTypes.Ebony,
                DamageModifier = 6,
                ToHitModifier = 100,
                CustomProperties = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.CUSTOM_PROP_DAMAGE_TAGS, new List<string> { CombatDomainKeys.WEAPON_POLEARM } }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_12P_PIERCING_WEP,
                DisplayName = "Bodkinsteel",
                EquivalentTier = WeaponMaterialTypes.Ebony,
                DamageModifier = 6,
                ToHitModifier = 100,
                CustomProperties = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.CUSTOM_PROP_DAMAGE_TAGS, new List<string> { CombatDomainKeys.WEAPON_PIERCING, "Thrust" } }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_12P_UNTAGGED_WEP,
                DisplayName = "Plainalloy",
                EquivalentTier = WeaponMaterialTypes.Ebony,
                DamageModifier = 6,
                ToHitModifier = 100
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_12P_POLEARM_WARD_ARMOR,
                DisplayName = "Pikeward",
                ArmorRating = 8,
                FlatDamageReduction = 2,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                DamageReductionVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.WEAPON_POLEARM, 8 },
                    { CombatDomainKeys.WEAPON_PIERCING, 5 },
                    { CombatDomainKeys.WEAPON_BLUNT, -4 }
                },
                DefenseToHitVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.WEAPON_POLEARM, 15 },
                    { CombatDomainKeys.WEAPON_PIERCING, 10 }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_12P_POLEARM_VULN_ARMOR,
                DisplayName = "Cavalryplate",
                ArmorRating = 8,
                FlatDamageReduction = 2,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                DamageReductionVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.WEAPON_POLEARM, -8 },
                    { CombatDomainKeys.WEAPON_PIERCING, -5 },
                    { CombatDomainKeys.WEAPON_BLUNT, 6 }
                },
                DefenseToHitVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.WEAPON_POLEARM, -15 },
                    { CombatDomainKeys.WEAPON_PIERCING, -10 }
                }
            });
        }
    }
}

