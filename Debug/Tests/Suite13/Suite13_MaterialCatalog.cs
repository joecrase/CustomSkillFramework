using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Centralized material IDs and registration helpers for <c>Suite 13</c> magic schools,
    /// poisons, diseases, and on-hit effect tests (<c>csf_s13_*</c>).
    /// </summary>
    internal static class Suite13_MaterialCatalog
    {
        internal const string MAT_POISON_WEP = "csf_s13_poison_wep";
        internal const string MAT_NOPOISON_WEP = "csf_s13_nopoison_wep";
        internal const string MAT_ANTIVENOM_ARMOR = "csf_s13_antivenom_armor";
        internal const string MAT_SPELLBLADE_WEP = "csf_s13_spellblade_wep";

        internal const string MAT_DEST_WARD = "csf_s13_dest_ward";
        internal const string MAT_DEST_VULN = "csf_s13_dest_vuln";
        internal const string MAT_UTIL_WARD = "csf_s13_util_ward";

        internal const string MAT_ONHIT_WEP = "csf_s13_mat_onhit_wep";
        internal const string MAT_MAGIC_IMMUNE = "csf_s13_mat_magic_immune";
        internal const string MAT_MAGIC_DR15 = "csf_s13_mat_magic_dr15";
        internal const string MAT_MAGIC_VULN15 = "csf_s13_mat_magic_vuln15";
        internal const string MAT_ELEM_CATCHALL = "csf_s13_mat_elem_catchall";
        internal const string MAT_FIRE_STACK_PIECE = "csf_s13_mat_fire_stack_piece";

        internal const string MAT_PROB_WEP = "csf_s13_prob_wep";
        internal const string MAT_PROB_COMBO_WEP = "csf_s13_prob_combo_wep";
        internal const string MAT_PROB_INVALID_KEY_WEP = "csf_s13_prob_invalid_key_wep";
        internal const string MAT_PROB_DEF_WARD_PIECE = "csf_s13_prob_def_ward_piece";
        internal const string MAT_PROB_DEF_WARD_HIGHEST = "csf_s13_prob_def_ward_highest";
        internal const string MAT_PROB_DEF_POISON_IMMUNE = "csf_s13_prob_def_poison_immune";
        internal const string MAT_PROB_DEF_CURSED = "csf_s13_prob_def_cursed";

        internal const string MAT_STSE_PARALYSIS_IMM = "csf_s13_stse_para_imm";
        internal const string MAT_STSE_MAGIC_IMM = "csf_s13_stse_magic_imm";
        internal const string MAT_STSE_ALL_IMM = "csf_s13_stse_all_imm";
        internal const string MAT_STSE_FIRE_DR15 = "csf_s13_stse_fire_dr15";
        internal const string MAT_STSE_FIRE_VULN15 = "csf_s13_stse_fire_vuln15";
        internal const string MAT_STSE_FIRE_EXTREME = "csf_s13_stse_fire_extreme";
        internal const string MAT_STSE_STACK_PIECE = "csf_s13_stse_stack_piece";
        internal const string MAT_STSE_HIGHEST_PIECE = "csf_s13_stse_highest_piece";

        internal const string MAT_SDO_ALL_ELEM_VULN = "csf_s13_sdo_all_elem_vuln";
        internal const string MAT_SDO_ALL_ELEM_DR_WARD = "csf_s13_sdo_all_elem_dr_ward";
        internal const string MAT_SDO_ALL_ELEM_SAVE_IMM = "csf_s13_sdo_all_elem_save_imm";
        internal const string MAT_SDO_MIXED_POS_NEG = "csf_s13_sdo_mixed_pos_neg";
        internal const string MAT_SDO_PER_PIECE_WARD = "csf_s13_sdo_per_piece_ward";
        internal const string MAT_SDO_PER_PIECE_VULN = "csf_s13_sdo_per_piece_vuln";

        private static int GetVanillaSaveSuppressionSentinel()
        {
            return MightyMagickCompat.IsSavingThrowActive ? 0 : -200;
        }

        internal static void RegisterPoisonAndEffectMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_POISON_WEP,
                DisplayName = "Viperfang",
                DamageModifier = 4,
                ToHitModifier = 100,
                ApplyPoisonOnHit = Poisons.Nux_Vomica,
                PoisonChance = 100,
                BypassPoisonResistance = true,
                ApplyEffectOnHit = CombatDomainKeys.SPELL_EFFECT_CONTINUOUS_DAMAGE_HEALTH,
                EffectChance = 100,
                EffectMagnitude = 10,
                EffectDuration = 3
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_NOPOISON_WEP, DisplayName = "Purelight", DamageModifier = 4, AllowPoison = false });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_ANTIVENOM_ARMOR,
                DisplayName = "Venomward",
                ArmorRating = 10,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_POISON, -100 } },
                PoisonDurationMultiplier = 0.5f
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_SPELLBLADE_WEP,
                DisplayName = "Spellblade",
                DamageModifier = 4,
                ToHitModifier = 100,
                ApplyEffectOnHit = CombatDomainKeys.HIT_EFFECT_PARALYZE,
                EffectChance = 100,
                EffectMagnitude = 100,
                EffectDuration = 3
            });
        }

        internal static void RegisterDestructionMaterials()
        {
            int failSave = GetVanillaSaveSuppressionSentinel();
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_DEST_WARD,
                DisplayName = "Aetherward",
                ArmorRating = 10,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 100 }, { CombatDomainKeys.ELEMENT_SHOCK, failSave }, { CombatDomainKeys.ELEMENT_COLD, failSave } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_SHOCK, 15 }, { CombatDomainKeys.ELEMENT_COLD, 10 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_DEST_VULN,
                DisplayName = "Hexglass",
                ArmorRating = 10,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, failSave }, { CombatDomainKeys.ELEMENT_SHOCK, failSave }, { CombatDomainKeys.ELEMENT_COLD, failSave } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_SHOCK, -15 } }
            });
        }

        internal static void RegisterUtilityWardMaterial()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_UTIL_WARD,
                DisplayName = "Nullward",
                ArmorRating = 10,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_PARALYSIS, 100 }, { CombatDomainKeys.ELEMENT_DISEASE, 100 } }
            });
        }

        internal static void RegisterMatrixMaterials()
        {
            int failSave = GetVanillaSaveSuppressionSentinel();
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_ONHIT_WEP,
                DisplayName = "Arcaneblade",
                DamageModifier = 4,
                ToHitModifier = 100,
                ApplyEffectOnHit = CombatDomainKeys.HIT_EFFECT_PARALYZE,
                EffectChance = 100,
                EffectMagnitude = 60,
                EffectDuration = 3
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_MAGIC_IMMUNE, DisplayName = "Nullplate", ArmorRating = 6, DefenseStackMode = DefenseStackMode.HighestOnly, SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_MAGIC, 100 } } });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_MAGIC_DR15, DisplayName = "Spellward", ArmorRating = 6, DefenseStackMode = DefenseStackMode.HighestOnly, SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_MAGIC, failSave } }, ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_MAGIC, 15 } } });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_MAGIC_VULN15, DisplayName = "Hexplate", ArmorRating = 6, DefenseStackMode = DefenseStackMode.HighestOnly, SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_MAGIC, failSave } }, ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_MAGIC, -15 } } });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_ELEM_CATCHALL,
                DisplayName = "Prismward",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, failSave }, { CombatDomainKeys.ELEMENT_COLD, failSave }, { CombatDomainKeys.ELEMENT_SHOCK, failSave }, { CombatDomainKeys.ELEMENT_POISON, failSave }, { CombatDomainKeys.ELEMENT_MAGIC, failSave } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_ELEMENTAL, 12 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_FIRE_STACK_PIECE,
                DisplayName = "Pyroscale",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.PerPiece,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, failSave } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 10 } }
            });
        }

        internal static void RegisterElementTrialMaterials(string elemName, out string immId, out string drId, out string vulnId)
        {
            int failSave = GetVanillaSaveSuppressionSentinel();
            immId = $"csf_s13_mat_imm_{elemName}";
            drId = $"csf_s13_mat_dr_{elemName}";
            vulnId = $"csf_s13_mat_vuln_{elemName}";

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = immId,
                DisplayName = $"{elemName}Imm",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { elemName, 100 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = drId,
                DisplayName = $"{elemName}Ward",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { elemName, failSave } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { elemName, 15 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = vulnId,
                DisplayName = $"{elemName}Bane",
                ArmorRating = 6,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { elemName, failSave } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { elemName, -15 } }
            });
        }

        internal static void RegisterProbabilityAndScalingMaterials()
        {
            int failSave = GetVanillaSaveSuppressionSentinel();
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PROB_WEP,
                DisplayName = "Fluxblade",
                DamageModifier = 4,
                ToHitModifier = 100,
                ApplyPoisonOnHit = Poisons.Nux_Vomica,
                PoisonChance = 50,
                BypassPoisonResistance = true,
                ApplyEffectOnHit = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH,
                EffectChance = 50,
                EffectMagnitude = 20,
                EffectDuration = 2
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PROB_COMBO_WEP,
                DisplayName = "Chaosfang",
                DamageModifier = 4,
                ToHitModifier = 100,
                ApplyPoisonOnHit = Poisons.Nux_Vomica,
                PoisonChance = 50,
                BypassPoisonResistance = true,
                ApplyEffectOnHit = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH,
                EffectChance = 50,
                EffectMagnitude = 40,
                EffectDuration = 4
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PROB_INVALID_KEY_WEP,
                DisplayName = "Glitchblade",
                DamageModifier = 4,
                ToHitModifier = 100,
                ApplyPoisonOnHit = Poisons.Nux_Vomica,
                PoisonChance = 100,
                BypassPoisonResistance = true,
                ApplyEffectOnHit = "NonExistentSpellKey_XYZ",
                EffectChance = 100,
                EffectMagnitude = 25,
                EffectDuration = 2
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PROB_DEF_WARD_PIECE,
                DisplayName = "Aegisweave",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.PerPiece,
                PoisonDurationMultiplier = 0.5f,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_MAGIC, failSave }, { CombatDomainKeys.ELEMENT_FIRE, 100 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_MAGIC, 10 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PROB_DEF_WARD_HIGHEST,
                DisplayName = "Solowave",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                PoisonDurationMultiplier = 0.5f,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_MAGIC, failSave } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_MAGIC, 10 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PROB_DEF_POISON_IMMUNE,
                DisplayName = "Pureward",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_POISON, 100 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_PROB_DEF_CURSED,
                DisplayName = "Baneplate",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.PerPiece,
                PoisonDurationMultiplier = 1.5f,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_MAGIC, failSave }, { CombatDomainKeys.ELEMENT_POISON, failSave } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_MAGIC, -15 } }
            });
        }

        internal static void RegisterSavingThrowSpellEffectMaterials()
        {
            int failSave = GetVanillaSaveSuppressionSentinel();
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_STSE_PARALYSIS_IMM, DisplayName = "FreeWard", ArmorRating = 4, DefenseStackMode = DefenseStackMode.HighestOnly, SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_PARALYSIS, 100 } } });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_STSE_MAGIC_IMM, DisplayName = "ArcaneNull", ArmorRating = 4, DefenseStackMode = DefenseStackMode.HighestOnly, SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_MAGIC, 100 } } });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_STSE_ALL_IMM, DisplayName = "OmniNull", ArmorRating = 4, DefenseStackMode = DefenseStackMode.HighestOnly, SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_ALL, 100 } } });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_STSE_FIRE_DR15, DisplayName = "PyroAegis", ArmorRating = 4, DefenseStackMode = DefenseStackMode.HighestOnly, SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, failSave } }, ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 15 } } });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_STSE_FIRE_VULN15, DisplayName = "CinderBane", ArmorRating = 4, DefenseStackMode = DefenseStackMode.HighestOnly, SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, failSave } }, ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, -15 } } });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_STSE_FIRE_EXTREME, DisplayName = "SunAegis", ArmorRating = 4, DefenseStackMode = DefenseStackMode.HighestOnly, SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, failSave } }, ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 500 } } });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_STSE_STACK_PIECE, DisplayName = "RunicScale", ArmorRating = 4, DefenseStackMode = DefenseStackMode.PerPiece, SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_MAGIC, failSave } }, ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_MAGIC, 10 } } });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = MAT_STSE_HIGHEST_PIECE, DisplayName = "RunicSolo", ArmorRating = 4, DefenseStackMode = DefenseStackMode.HighestOnly, SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_MAGIC, failSave } }, ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_MAGIC, 10 } } });
        }

        internal static void RegisterSpellDefenseOrderMaterials()
        {
            int failSave = GetVanillaSaveSuppressionSentinel();
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_SDO_ALL_ELEM_VULN,
                DisplayName = "HexShroud",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_FIRE, failSave }, { CombatDomainKeys.ELEMENT_COLD, failSave },
                    { CombatDomainKeys.ELEMENT_SHOCK, failSave }, { CombatDomainKeys.ELEMENT_POISON, failSave },
                    { CombatDomainKeys.ELEMENT_MAGIC, failSave }
                },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_FIRE, -15 }, { CombatDomainKeys.ELEMENT_COLD, -15 },
                    { CombatDomainKeys.ELEMENT_SHOCK, -15 }, { CombatDomainKeys.ELEMENT_POISON, -15 },
                    { CombatDomainKeys.ELEMENT_MAGIC, -15 }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_SDO_ALL_ELEM_DR_WARD,
                DisplayName = "OmniAegis",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_FIRE, failSave }, { CombatDomainKeys.ELEMENT_COLD, failSave },
                    { CombatDomainKeys.ELEMENT_SHOCK, failSave }, { CombatDomainKeys.ELEMENT_POISON, failSave },
                    { CombatDomainKeys.ELEMENT_MAGIC, failSave }
                },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_FIRE, 15 }, { CombatDomainKeys.ELEMENT_COLD, 15 },
                    { CombatDomainKeys.ELEMENT_SHOCK, 15 }, { CombatDomainKeys.ELEMENT_POISON, 15 },
                    { CombatDomainKeys.ELEMENT_MAGIC, 15 }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_SDO_ALL_ELEM_SAVE_IMM,
                DisplayName = "NullMantle",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_FIRE, 100 }, { CombatDomainKeys.ELEMENT_COLD, 100 },
                    { CombatDomainKeys.ELEMENT_SHOCK, 100 }, { CombatDomainKeys.ELEMENT_POISON, 100 },
                    { CombatDomainKeys.ELEMENT_MAGIC, 100 }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_SDO_MIXED_POS_NEG,
                DisplayName = "PrismScales",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_FIRE, 100 }, { CombatDomainKeys.ELEMENT_COLD, failSave },
                    { CombatDomainKeys.ELEMENT_SHOCK, failSave }, { CombatDomainKeys.ELEMENT_POISON, 100 },
                    { CombatDomainKeys.ELEMENT_MAGIC, failSave }
                },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_COLD, 15 },
                    { CombatDomainKeys.ELEMENT_SHOCK, -15 },
                    { CombatDomainKeys.ELEMENT_MAGIC, -15 }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_SDO_PER_PIECE_WARD,
                DisplayName = "VoltWeave",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.PerPiece,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_SHOCK, failSave }, { CombatDomainKeys.ELEMENT_MAGIC, failSave }
                },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_SHOCK, 10 }
                }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_SDO_PER_PIECE_VULN,
                DisplayName = "StaticBane",
                ArmorRating = 4,
                DefenseStackMode = DefenseStackMode.PerPiece,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_SHOCK, failSave }, { CombatDomainKeys.ELEMENT_MAGIC, failSave }
                },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_SHOCK, -10 }
                }
            });
        }
    }
}
