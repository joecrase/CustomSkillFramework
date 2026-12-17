using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Centralized material factory and registration catalog for Suite 11
    /// (<see cref="Suite11_MaterialApiTests"/>), keeping inline <see cref="CustomMaterialDefinition"/>
    /// blocks out of test assertion files (<c>Rule 4</c>).
    /// </summary>
    internal static class Suite11_MaterialCatalog
    {
        internal const string MAT_SPELL_WARD = "csf_test_spell_ward";
        internal const string MAT_FMT_DEFAULT = "csf_test_fmt_default";
        internal const string MAT_FMT_RICH = "csf_test_fmt_rich";
        internal const string MAT_VARIANT_LIST = "csf_test_variant_list";
        internal const string MAT_RRI_TEST_ID = "Suite11.RriCompatTestMat";
        internal const string MAT_RRI_NO_ENCH_ID = "Suite11.RriCompatNoEnchMat";
        internal const string MAT_RRI_IRON_DAEDRIC_ID = "Suite11.RriIronDaedricLookMat";

        internal static void RegisterOffensiveDaedrabane()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_DAEDRABANE,
                DisplayName = "Daedrabane",
                EquivalentTier = WeaponMaterialTypes.Daedric,
                DamageModifier = 5,
                ToHitModifier = 25,
                AllowPoison = false,
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.DAEDRA, 8 }, { MonsterGroupNames.MONSTER_DAEDROTH, 4 } },
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.DAEDRA, 15 } }
            });
        }

        internal static CustomMaterialDefinition RegisterWardplateArmor(Action onEquip, Action onUnequip)
        {
            var wardMat = new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_WARDPLATE,
                DisplayName = "Wardplate",
                ArmorRating = 12,
                FlatDamageReduction = 3,
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 4 } },
                DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 10 } },
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 30 }, { CombatDomainKeys.ELEMENT_POISON, 20 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 10 } },
                PoisonDurationMultiplier = 0.5f,
                DefenseStackMode = DefenseStackMode.PerPiece,
                MaxStackBonus = 11,
                OnEquipCallback = _ => onEquip?.Invoke(),
                OnUnequipCallback = _ => onUnequip?.Invoke()
            };
            CustomMaterialRegistry.RegisterMaterial(wardMat);
            return wardMat;
        }

        internal static void RegisterHybridAndEnemyMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_HYBRID_ISOLATION,
                DisplayName = "HybridTest",
                DamageModifier = 5,
                ArmorRating = 15,
                FlatDamageReduction = 6,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 25 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 10 } },
                PoisonDurationMultiplier = 0.5f,
                DefenseStackMode = DefenseStackMode.PerPiece
            });

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_ENEMY_ARMOR,
                DisplayName = "Dreadplate",
                ArmorRating = 15,
                DamageModifier = 6,
                ToHitModifier = 100
            });
        }

        internal static void RegisterDurabilityAndEnchantmentMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_NULLENCHANT,
                DisplayName = "Nullstone",
                WeaponEnchantmentMultiplier = 2.0f,
                CanBeEnchanted = false
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_BRITTLE,
                DisplayName = "Brittle",
                WeaponEnchantmentMultiplier = 1.0f,
                ConditionLossMultiplier = 3.0f,
                RepairCostMultiplier = 2.5f
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_INDESTRUCTIBLE,
                DisplayName = "Eternal",
                ConditionLossMultiplier = 0.0f
            });
        }

        internal static void RegisterLootAndShopPoolMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_LOOT_ONLY,
                DisplayName = "Lootsteel",
                AllowLoot = true,
                AllowShops = false,
                DropWeight = 5.0f,
                MinPlayerLevel = 5,
                TargetWeaponTags = new List<string> { "Longsword" }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_SHOP_ONLY,
                DisplayName = "Shopgold",
                AllowLoot = false,
                AllowShops = true,
                DropWeight = 5.0f,
                MinPlayerLevel = 1
            });
        }

        internal static void RegisterOnHitVenomhexMaterial()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_ONHIT_FX,
                DisplayName = "Venomhex",
                EquivalentTier = WeaponMaterialTypes.Daedric,
                DamageModifier = 5,
                ToHitModifier = 100,
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 6 } },
                ApplyPoisonOnHit = Poisons.Nux_Vomica,
                PoisonChance = 100,
                BypassPoisonResistance = true,
                ApplyEffectOnHit = CombatDomainKeys.SPELL_EFFECT_CONTINUOUS_DAMAGE_HEALTH,
                EffectChance = 100,
                EffectMagnitude = 6,
                EffectDuration = 2
            });
        }

        internal static void RegisterOutgoingHudMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_HUD_WEP,
                DisplayName = "Sunsteel",
                EquivalentTier = WeaponMaterialTypes.Silver,
                DamageModifier = 3,
                ToHitModifier = 100,
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 12 } },
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 5 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_HUD_ARMOR,
                DisplayName = "Boneward",
                ArmorRating = 10,
                FlatDamageReduction = 2,
                DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 8 } },
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 3 } },
                DefenseToHitVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.WEAPON_SLASHING, 4 }, { CombatDomainKeys.WEAPON_BLUNT, -5 } },
                DamageReductionVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.WEAPON_SLASHING, 2 }, { CombatDomainKeys.WEAPON_BLUNT, -3 } },
                DefenseToHitVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.MATERIAL_SILVER, 6 } },
                DamageReductionVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.MATERIAL_SILVER, 4 } }
            });
        }

        internal static void RegisterIncomingHudMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_INCOMING_WEP,
                DisplayName = "Dreadsteel",
                EquivalentTier = WeaponMaterialTypes.Ebony,
                DamageModifier = 4,
                ToHitModifier = 100,
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 10 } },
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 6 } }
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_INCOMING_ARMOR,
                DisplayName = "Runeguard",
                ArmorRating = 12,
                FlatDamageReduction = 2,
                DefenseStackMode = DefenseStackMode.PerPiece,
                DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 7 } },
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 3 } },
                DefenseToHitVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.WEAPON_SLASHING, 5 }, { CombatDomainKeys.WEAPON_BLUNT, -4 } },
                DamageReductionVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.WEAPON_SLASHING, 2 }, { CombatDomainKeys.WEAPON_BLUNT, -2 } }
            });
        }
        internal static void RegisterSaveLoadTintMaterial()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_SAVELOAD_TINT,
                DisplayName = "SaveGlass",
                ArmorRating = 11,
                DamageModifier = 3,
                MetalTintColor = Suite11_MaterialTablesAndContexts.HEX_TINT_SAVE_GLASS,
                WeaponTintColor = Suite11_MaterialTablesAndContexts.HEX_TINT_SAVE_GLASS,
                VisualArmorTypes = new List<string> { CombatDomainKeys.ARMOR_VISUAL_PLATE }
            });
        }

        internal static void RegisterEnemyVsEnemyMatrixMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_EVE_WEP,
                DisplayName = "Blightsteel",
                EquivalentTier = WeaponMaterialTypes.Silver,
                CanHitTargets = new List<string> { MonsterGroupNames.DAEDRA },
                DamageModifier = 6,
                ToHitModifier = 100,
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 15 }, { MonsterGroupNames.UNDEAD, 12 }, { MonsterGroupNames.DAEDRA, 10 } },
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 8 }, { MonsterGroupNames.UNDEAD, 6 }, { MonsterGroupNames.DAEDRA, 5 } },
                ApplyPoisonOnHit = Poisons.Nux_Vomica,
                PoisonChance = 100,
                BypassPoisonResistance = true,
                ApplyEffectOnHit = CombatDomainKeys.SPELL_EFFECT_CONTINUOUS_DAMAGE_HEALTH,
                EffectChance = 100,
                EffectMagnitude = 4,
                EffectDuration = 2
            });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_EVE_ARMOR,
                DisplayName = "Aegisplate",
                ArmorRating = 12,
                FlatDamageReduction = 4,
                DefenseStackMode = DefenseStackMode.PerPiece,
                DefenseToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 10 }, { MonsterGroupNames.UNDEAD, 8 } },
                DamageReductionVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.TARGET_HUMANOID, 5 }, { MonsterGroupNames.UNDEAD, 3 } },
                DefenseToHitVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.WEAPON_SLASHING, 6 }, { CombatDomainKeys.WEAPON_BLUNT, -5 }, { CombatDomainKeys.WEAPON_UNARMED, 7 } },
                DamageReductionVsWeaponType = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.WEAPON_SLASHING, 3 }, { CombatDomainKeys.WEAPON_BLUNT, -2 }, { CombatDomainKeys.WEAPON_UNARMED, 4 } },
                DefenseToHitVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.MATERIAL_SILVER, 8 } },
                DamageReductionVsMaterial = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.MATERIAL_SILVER, 4 } }
            });
        }
        internal static void RegisterSpellWardAndFormatterMaterials(out CustomMaterialDefinition defaultMat, out CustomMaterialDefinition richMat)
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = MAT_SPELL_WARD,
                DisplayName = "Aetherward",
                ArmorRating = 10,
                DefenseStackMode = DefenseStackMode.HighestOnly,
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { "Elemental", 15 },
                    { CombatDomainKeys.ELEMENT_ALL, 5 }
                },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { CombatDomainKeys.ELEMENT_SHOCK, 10 }
                }
            });
            defaultMat = new CustomMaterialDefinition { MaterialId = MAT_FMT_DEFAULT, DisplayName = "DefaultAlloy" };
            richMat = new CustomMaterialDefinition
            {
                MaterialId = MAT_FMT_RICH,
                DisplayName = "RichAlloy",
                CanHitTargets = new List<string> { MonsterGroupNames.DAEDRA },
                CanHitTiers = new List<WeaponMaterialTypes> { WeaponMaterialTypes.Daedric },
                DamageVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.UNDEAD, 4 } },
                ToHitVsTarget = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { MonsterGroupNames.DAEDRA, 15 } },
                SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_FIRE, 20 } },
                ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { CombatDomainKeys.ELEMENT_SHOCK, 10 } },
                ApplyPoisonOnHit = Poisons.Nux_Vomica,
                PoisonChance = 50,
                ApplyEffectOnHit = CombatDomainKeys.SPELL_EFFECT_CONTINUOUS_DAMAGE_HEALTH,
                EffectChance = 25,
                CanBeEnchanted = false,
                AllowPoison = false
            };
        }

        internal static CustomMaterialDefinition BuildSilverDaedrabane()
        {
            return new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_DAEDRABANE,
                DisplayName = "Daedrabane",
                EquivalentTier = WeaponMaterialTypes.Silver
            };
        }

        internal static Dictionary<string, object> BuildWeaponTypeVulnPayload()
        {
            return new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_WEAPONTYPE_VULN },
                { MaterialDefinitionKeys.DISPLAY_NAME, "Crystalglass" },
                { MaterialDefinitionKeys.ARMOR_RATING, 10 },
                {
                    MaterialDefinitionKeys.DAMAGE_REDUCTION_VS_WEAPON_TYPE, new Dictionary<string, int>
                    {
                        { CombatDomainKeys.WEAPON_WARHAMMER, -6 },
                        { CombatDomainKeys.WEAPON_POLEARM, -4 },
                        { CombatDomainKeys.WEAPON_BLUNT, -3 },
                        { CombatDomainKeys.WEAPON_PIERCING, -1 },
                        { CombatDomainKeys.WEAPON_RANGED, 2 },
                        { CombatDomainKeys.WEAPON_EDGED, 1 }
                    }
                },
                {
                    MaterialDefinitionKeys.DEFENSE_TO_HIT_VS_WEAPON_TYPE, new Dictionary<string, int>
                    {
                        { CombatDomainKeys.WEAPON_WARHAMMER, -15 },
                        { CombatDomainKeys.WEAPON_BLUNT, -5 },
                        { CombatDomainKeys.WEAPON_UNARMED, 8 }
                    }
                },
                {
                    MaterialDefinitionKeys.DAMAGE_REDUCTION_VS_MATERIAL, new Dictionary<string, int>
                    {
                        { CombatDomainKeys.MATERIAL_SILVER, -2 },
                        { CustomSkillTestConstants.MAT_CUSTOM_ATTACKER_WEP, -5 }
                    }
                },
                {
                    MaterialDefinitionKeys.DEFENSE_TO_HIT_VS_MATERIAL, new Dictionary<string, int>
                    {
                        { CombatDomainKeys.MATERIAL_DAEDRIC, 10 }
                    }
                }
            };
        }

        internal static void RegisterCustomPolearmWeaponMaterial()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_CUSTOM_ATTACKER_WEP,
                DisplayName = "Voidglass",
                EquivalentTier = WeaponMaterialTypes.Silver,
                CustomProperties = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
                {
                    { "DamageTags", new List<string> { CombatDomainKeys.WEAPON_POLEARM } }
                }
            });
        }

        internal static void RegisterUnrepairableGlassshard()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_UNREPAIRABLE,
                DisplayName = "Glassshard",
                CanBeRepaired = false,
                UnrepairableMessage = "Glassshard weapons shatter if hammered on an anvil."
            });
        }

        internal static Dictionary<string, object> BuildEveLeakGuardSkillPayload(string skillId)
        {
            return new Dictionary<string, object>
            {
                { SkillDefinitionKeys.SKILL_ID, skillId },
                { MaterialDefinitionKeys.DISPLAY_NAME, "CSF SelfTest EvE Player Trigger Leak Guard" },
                { SkillDefinitionKeys.GOVERNING_STAT, "Agility" },
                {
                    SkillDefinitionKeys.TRIGGERS, new List<Dictionary<string, object>>
                    {
                        new Dictionary<string, object> { { SkillDefinitionKeys.EVENT_KEY, CombatDomainKeys.EVENT_ON_MATERIAL_HIT }, { SkillDefinitionKeys.FLAT_AMOUNT, 5 } },
                        new Dictionary<string, object> { { SkillDefinitionKeys.EVENT_KEY, $"{CombatDomainKeys.EVENT_ON_MATERIAL_HIT}:{CustomSkillTestConstants.MAT_EVE_WEP}" }, { SkillDefinitionKeys.FLAT_AMOUNT, 5 } }
                    }
                }
            };
        }

        internal static void RegisterDaedrabaneMultipliers()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_DAEDRABANE,
                DisplayName = "Daedrabane",
                EquivalentTier = WeaponMaterialTypes.Silver,
                MetalDyeColor = DyeColors.Red,
                ValueMultiplier = 2.0f,
                WeightMultiplier = 0.5f,
                ConditionMultiplier = 1.5f
            });
        }

        internal static void RegisterFallbackSaveAndLiveMaterials(bool liveOverride)
        {
            if (liveOverride)
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = CustomSkillTestConstants.MAT_FALLBACK_SAVE,
                    DisplayName = "Voidforged Live",
                    DamageModifier = 11
                });
                return;
            }
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_FALLBACK_SAVE,
                DisplayName = "Voidforged",
                TooltipDescription = "Forged beyond Mundus.",
                EquivalentTier = WeaponMaterialTypes.Ebony,
                DamageModifier = 7,
                ArmorRating = 9,
                FlatDamageReduction = 2
            });
        }

        internal static void RegisterCrossModTagMaterial()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_CROSSMOD_TAG,
                DisplayName = "Hallowed",
                EquivalentTier = WeaponMaterialTypes.Silver,
                DamageModifier = 6,
                CanHitTargets = new List<string> { MonsterGroupNames.DAEDRA },
                Tags = new List<string> { "holy_alloy", "undead_bane" }
            });
        }

        internal static void BuildSchemaRoundTripPayloads(out Dictionary<string, object> registerPayload, out Dictionary<string, object> updatePayload)
        {
            registerPayload = new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_SCHEMA_ROUNDTRIP },
                { MaterialDefinitionKeys.DISPLAY_NAME, "SchemaAlloy" },
                { MaterialDefinitionKeys.CAN_BE_REPAIRED, false },
                { MaterialDefinitionKeys.UNREPAIRABLE_MESSAGE, "Cannot hammer SchemaAlloy." },
                { MaterialDefinitionKeys.ALIAS_DAMAGE_VS_GROUP, new Dictionary<string, int> { { MonsterGroupNames.UNDEAD, 9 } } },
                { MaterialDefinitionKeys.TAGS, new List<string> { "schema_tag" } }
            };
            updatePayload = new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_SCHEMA_ROUNDTRIP },
                { MaterialDefinitionKeys.DISPLAY_NAME, "" },
                { MaterialDefinitionKeys.POISON_CHANCE, 250 },
                { MaterialDefinitionKeys.VALUE_MULTIPLIER, -5.0f }
            };
        }

        internal static Dictionary<string, object> BuildAegisitePayload()
        {
            return new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_ARMOR_ENCH_ART },
                { MaterialDefinitionKeys.DISPLAY_NAME, "Aegisite" },
                { MaterialDefinitionKeys.ARMOR_RATING, 16 },
                { MaterialDefinitionKeys.ARMOR_ENCHANTMENT_MULTIPLIER, 1.5f },
                { MaterialDefinitionKeys.SAVING_THROW_MODIFIERS, new Dictionary<string, int> { { CombatDomainKeys.ELEMENT_FIRE, 100 }, { CombatDomainKeys.ELEMENT_POISON, -100 } } },
                { MaterialDefinitionKeys.POISON_DURATION_MULTIPLIER, 0.5f }
            };
        }

        internal static void RegisterReapplyAlloys()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = CustomSkillTestConstants.MAT_REAPPLY_A, DisplayName = "FirstAlloy", ValueMultiplier = 2.0f });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = CustomSkillTestConstants.MAT_REAPPLY_B, DisplayName = "SecondAlloy", ValueMultiplier = 3.0f });
        }
        internal static Dictionary<string, object> BuildAliasAlloyPayload()
        {
            return new Dictionary<string, object>
{
{ MaterialDefinitionKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_ALIASES_ALL },
{ MaterialDefinitionKeys.DISPLAY_NAME, "AliasAlloy" },
{ MaterialDefinitionKeys.ARMOR_TINT_COLOR, "#336699" },
{ MaterialDefinitionKeys.ALIAS_ARMOR_VARIANT_LIST, "1, 3" }
};
        }
        internal static Dictionary<string, object> BuildScalePlatePayload()
        {
            return new Dictionary<string, object>
{
{ MaterialDefinitionKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_VISUAL_PLATE_SCALE },
{ MaterialDefinitionKeys.DISPLAY_NAME, "Scaleplate" },
{ MaterialDefinitionKeys.ARMOR_RATING, 2 },
{ MaterialDefinitionKeys.VISUAL_ARMOR_TYPES, "Scale, Plate" },
{ MaterialDefinitionKeys.ARMOR_VARIANT, 2 },
{ MaterialDefinitionKeys.VISUAL_METAL_TYPE, MetalTypes.Orcish },
{ MaterialDefinitionKeys.WEAPON_TINT_COLOR, "#40E0D0" },
{ MaterialDefinitionKeys.ITEM_TINT_COLOR, "#40E0D0" }
};
        }
        internal static void RegisterAutoChainAndLeatherMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = CustomSkillTestConstants.MAT_VISUAL_CHAIN_AUTO, DisplayName = "AutoChain", ArmorRating = 6 });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = CustomSkillTestConstants.MAT_VISUAL_LEATHER_AUTO, DisplayName = "AutoLeather", ArmorRating = 3 });
        }
        internal static CustomMaterialDefinition BuildVariantListDefinition()
        {
            return new CustomMaterialDefinition
            {
                MaterialId = MAT_VARIANT_LIST,
                DisplayName = "VariantList",
                VisualArmorTypes = new List<string> { CombatDomainKeys.ARMOR_VISUAL_PLATE },
                ArmorVariants = new List<int> { 1, 3 }
            };
        }

        internal static void RegisterRriCompatMaterials()
        {
            DaggerfallWorkshop.Game.Utility.ModSupport.ModManager.Instance.SendModMessage(
                CustomSkillFrameworkMod.ModTitle,
                ModMessageNames.REGISTER_MATERIAL,
                new Dictionary<string, object>
                {
                    { MaterialDefinitionKeys.MATERIAL_ID, MAT_RRI_TEST_ID },
                    { MaterialDefinitionKeys.DISPLAY_NAME, "Starlight Alloy" },
                    { MaterialDefinitionKeys.EQUIVALENT_TIER, WeaponMaterialTypes.Ebony },
                    { MaterialDefinitionKeys.ARMOR_RATING, 20 },
                    { MaterialDefinitionKeys.ARMOR_ENCHANTMENT_MULTIPLIER, 0.80f },
                    { MaterialDefinitionKeys.WEAPON_ENCHANTMENT_MULTIPLIER, 0.60f },
                    { MaterialDefinitionKeys.CAN_BE_ENCHANTED, true },
                    { MaterialDefinitionKeys.DROP_WEIGHT, 10f },
                    { MaterialDefinitionKeys.ALLOW_LOOT, true },
                    { MaterialDefinitionKeys.ALLOW_SHOPS, true }
                });

            DaggerfallWorkshop.Game.Utility.ModSupport.ModManager.Instance.SendModMessage(
                CustomSkillFrameworkMod.ModTitle,
                ModMessageNames.REGISTER_MATERIAL,
                new Dictionary<string, object>
                {
                    { MaterialDefinitionKeys.MATERIAL_ID, MAT_RRI_NO_ENCH_ID },
                    { MaterialDefinitionKeys.DISPLAY_NAME, "Nullstone" },
                    { MaterialDefinitionKeys.EQUIVALENT_TIER, WeaponMaterialTypes.Iron },
                    { MaterialDefinitionKeys.ARMOR_RATING, 10 },
                    { MaterialDefinitionKeys.CAN_BE_ENCHANTED, false },
                    { MaterialDefinitionKeys.DROP_WEIGHT, 0f },
                    { MaterialDefinitionKeys.ALLOW_LOOT, false },
                    { MaterialDefinitionKeys.ALLOW_SHOPS, false }
                });

            DaggerfallWorkshop.Game.Utility.ModSupport.ModManager.Instance.SendModMessage(
                CustomSkillFrameworkMod.ModTitle,
                ModMessageNames.REGISTER_MATERIAL,
                new Dictionary<string, object>
                {
                    { MaterialDefinitionKeys.MATERIAL_ID, MAT_RRI_IRON_DAEDRIC_ID },
                    { MaterialDefinitionKeys.DISPLAY_NAME, "Ironbound Daedric-Look" },
                    { MaterialDefinitionKeys.EQUIVALENT_TIER, WeaponMaterialTypes.Iron },
                    { MaterialDefinitionKeys.VISUAL_METAL_TYPE, MetalTypes.Daedric },
                    { MaterialDefinitionKeys.ARMOR_RATING, 10 },
                    { MaterialDefinitionKeys.ALLOW_LOOT, false },
                    { MaterialDefinitionKeys.ALLOW_SHOPS, false }
                });
        }

        internal static void UnregisterRriCompatMaterials()
        {
            CustomMaterialRegistry.UnregisterMaterial(MAT_RRI_TEST_ID);
            CustomMaterialRegistry.UnregisterMaterial(MAT_RRI_NO_ENCH_ID);
            CustomMaterialRegistry.UnregisterMaterial(MAT_RRI_IRON_DAEDRIC_ID);
        }
    }
}
