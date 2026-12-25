using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace ExampleCustomMaterialMod
{
    /// <summary>
    /// Comprehensive, zero-dependency reference template demonstrating every feature of
    /// CustomSkillFramework's Custom Materials API (v1.3).
    ///
    /// Notice this mod requires NO compile-time .dll reference to CustomSkillFramework—all communication
    /// happens through Daggerfall Unity's built-in ModManager.Instance.SendModMessage(...) API.
    ///
    /// Covered Features:
    ///   1. RegisterMaterial (visual tints/silhouettes/variants, offense, tier/target penetration,
    ///      target/weapon-type/material defenses, elemental/poison wards, on-hit poison & spells,
    ///      durability/repair rules, loot/shop weights, tags, custom metadata & equip callbacks)
    ///   2. CreateCustomMaterialItem & ApplyMaterial (spawning new items, stacked ammo, & formatting existing gear)
    ///   3. RollCustomMaterialLoot (weighted dungeon/enemy loot & merchant shelf conversion)
    ///   4. Runtime Queries (GetMaterial, GetRegisteredMaterials, GetMaterialsByTag, GetItemMaterial,
    ///      HasMaterial, GetEquippedCustomMaterials & CanMaterialHitTarget)
    ///   5. Runtime Updates & Removal (UpdateMaterial & UnregisterMaterial)
    /// </summary>
    public class ExampleCustomMaterialMod : MonoBehaviour
    {
        public const string FrameworkModTitle = "CustomSkillFramework";

        // Always namespace your MaterialIds (e.g., "YourModName.MaterialName") to guarantee global uniqueness
        public const string DaedrabaneMaterialId = "ExoticMaterials.Daedrabane";
        public const string VoidglassMaterialId = "ExoticMaterials.Voidglass";
        public const string SunbronzeMaterialId = "ExoticMaterials.Sunbronze";

        private static Mod mod;

        [Invoke(StateManager.StateTypes.Start, 0)]
        public static void Init(InitParams initParams)
        {
            mod = initParams.Mod;

            var go = new GameObject("ExampleCustomMaterialModHost");
            DontDestroyOnLoad(go);
            go.AddComponent<ExampleCustomMaterialMod>();

            // 1. Register custom materials (full-featured alloy, brittle ethereal glass, and tag-filtered bronze)
            RegisterDaedrabaneMaterial();
            RegisterVoidglassAndSunbronzeMaterials();

            mod.IsReady = true;
        }
        #region REGISTERING CUSTOM MATERIALS (FULL SCHEMA & ARCHETYPES)
        // =====================================================================
        // 1. REGISTERING CUSTOM MATERIALS (FULL SCHEMA & ARCHETYPES)
        // =====================================================================

        private static void RegisterDaedrabaneMaterial()
        {
            var daedrabanePayload = new Dictionary<string, object>
            {
                // Identity & Visuals
                { "MaterialId", DaedrabaneMaterialId },
                { "MaterialValue", 105 }, // Must be >= 10, or omit for deterministic auto-hash >= 1000
                { "DisplayName", "Daedrabane" },
                { "TooltipDescription", "Forged to pierce Daedric hides and resist hellfire." },
                { "EquivalentTier", "Iron" }, // Baseline MinMetalToHit tier
                { "WeaponTintColor", "#7CF28E" }, // Blade-only FPSWeapon tint (hands/hilts stay untinted)
                { "MetalTintColor", "#7CF28E" }, // Metallic inventory & paperdoll RGB tint
                { "LeatherTintColor", "#2E8B57" }, // Optional leather/fur/strap RGB tint (supports two-tone metal + leather)
                { "VisualArmorTypes", new List<string> { "Plate" } }, // Armor silhouette family
                { "ArmorVariant", 2 }, // Pinned silhouette variant index (-1 = random or ArmorVariants list)
                { "VisualMetalType", "Silver" }, // Fallback FPSWeapon metal palette if WeaponTintColor is omitted
                { "MetalDyeColor", "Silver" }, // Fallback palette dye if MetalTintColor is omitted

                // Core Weapon, Armor, Repair & Loot/Shop Scaling
                { "DamageModifier", 2 },
                { "ToHitModifier", 15 },
                { "ArmorRating", 14 },
                { "ShieldArmorRating", 2 }, // Optional bonus added on top of vanilla +1..+4 shield AC
                { "WeaponEnchantmentMultiplier", 0.75f },
                { "ArmorEnchantmentMultiplier", 0.75f },
                { "CanBeEnchanted", true },
                { "ValueMultiplier", 2.5f },
                { "WeightMultiplier", 0.9f },
                { "ConditionMultiplier", 1.25f },
                { "ConditionLossMultiplier", 0.8f },
                { "WeaponConditionLossMultiplier", 0.65f },
                { "ConditionLossMultiplierVsWeaponType", new Dictionary<string, float> { { "Blunt", 1.5f }, { "Slashing", 0.85f } } },
                { "ConditionLossMultiplierVsElement", new Dictionary<string, float> { { "Fire", 0.5f }, { "Frost", 2.0f } } },
                { "RepairCostMultiplier", 1.5f },
                { "SpellCostPenaltyMultiplier", 0.85f },
                { "CanBeRepaired", true },
                { "UnrepairableMessage", "Only a master smith can reforge Daedrabane." },
                { "MinPlayerLevel", 8 },
                { "DropWeight", 0.75f },
                { "AllowLoot", true },
                { "AllowShops", true },

                // Offensive Tier Penetration & Target Modifiers (+ and -)
                { "IgnoreMaterialCheck", false },
                { "CanHitTiers", new List<string> { "Silver" } },
                { "CanHitTargets", new List<string> { "Daedra", "VampireAncient" } },
                { "DamageVsTarget", new Dictionary<string, int> { { "Daedra", 6 }, { "Animals", -2 } } },
                { "DamageMultiplierVsTarget", new Dictionary<string, float> { { "Daedra", 1.25f }, { "Animals", 0.75f } } },
                { "ToHitVsTarget", new Dictionary<string, int> { { "Daedra", 15 }, { "Animals", -5 } } },

                // Innate Poison & On-Hit / Equipped Spell Effects
                { "AllowPoison", true },
                { "ApplyPoisonOnHit", "Serpent_Venom" },
                { "PoisonChance", 20 },
                { "BypassPoisonResistance", false },
                { "ApplyEffectOnHit", "Drain-Health" },
                { "EffectChance", 15 },
                { "EffectMagnitude", 5 },
                { "EffectDuration", 1 },
                {
                    "OnHitEffects", new List<Dictionary<string, object>>
                    {
                        new Dictionary<string, object> { { "EffectKey", "Silence" }, { "Chance", 35 }, { "Magnitude", 5 }, { "Duration", 2 }, { "BypassSavingThrows", true } }
                    }
                },
                {
                    "EquippedEffects", new List<Dictionary<string, object>>
                    {
                        new Dictionary<string, object> { { "EffectKey", "Fortify-Strength" }, { "Magnitude", 10 }, { "StackAcrossPieces", false } }
                    }
                },

                // Defensive, Weapon-Type, Material, Elemental & Poison Resistances
                { "DefenseToHitVsTarget", new Dictionary<string, int> { { "Daedra", 12 }, { "Undead", -5 } } },
                { "DamageReductionVsTarget", new Dictionary<string, int> { { "Daedra", 4 }, { "Undead", -2 } } },
                { "DefenseToHitVsWeaponType", new Dictionary<string, int> { { "Warhammer", -10 }, { "Blunt", -4 }, { "Unarmed", 5 } } },
                { "DamageReductionVsWeaponType", new Dictionary<string, int> { { "Warhammer", -4 }, { "Blunt", -2 }, { "Edged", 1 } } },
                { "DamageMultiplierVsWeaponType", new Dictionary<string, float> { { "Warhammer", 1.5f }, { "Piercing", 0.8f } } },
                { "DefenseToHitVsMaterial", new Dictionary<string, int> { { "Daedric", 8 } } },
                { "DamageReductionVsMaterial", new Dictionary<string, int> { { "Silver", -2 } } },
                { "FlatDamageReduction", 1 },
                { "SavingThrowModifiers", new Dictionary<string, int> { { "Fire", 25 }, { "Frost", -15 }, { "Poison", 15 } } },
                { "ElementalDamageReduction", new Dictionary<string, int> { { "Fire", 4 }, { "Frost", -2 } } },
                { "ElementalDamageMultiplier", new Dictionary<string, float> { { "Fire", 0.6f }, { "Frost", 1.25f } } },
                { "PoisonDurationMultiplier", 0.75f },
                { "DefenseStackMode", "VanillaParity" }, // "VanillaParity", "PerPiece", or "HighestOnly"
                { "MaxStackBonus", 50 },

                // Cross-Mod Tagging, Callbacks & Open Metadata
                { "Tags", new List<string> { "Metallic", "Blessed", "AntiDaedra" } },
                { "TargetWeaponTags", new List<string> { "Polearm", "Blade" } },
                { "TargetArmorTags", new List<string> { "Plate", "Mail", "Shield" } },
                { "ExcludeWeaponTags", new List<string> { "Dagger" } },
                { "ExcludeArmorTags", new List<string> { "Buckler" } },
                {
                    "CustomProperties", new Dictionary<string, object>
                    {
                        { "Conductive", true },
                        { "Consecrated", true },
                        { "ForgeTier", 3 }
                    }
                },
                {
                    "OnEquipCallback", (Action<Dictionary<string, object>>)(ctx =>
                    {
                        DaggerfallUI.AddHUDText("Your Daedrabane gear hums with warded warmth.");
                    })
                },
                {
                    "OnUnequipCallback", (Action<Dictionary<string, object>>)(ctx =>
                    {
                        DaggerfallUI.AddHUDText("The warded warmth of Daedrabane fades.");
                    })
                }
            };

            ModManager.Instance.SendModMessage(
                FrameworkModTitle,
                "RegisterMaterial",
                daedrabanePayload,
                (msg, data) =>
                {
                    bool success = data is bool b && b;
                    Debug.Log($"[ExampleCustomMaterialMod] Registered '{DaedrabaneMaterialId}': {success}");
                }
            );
        }

        private static void RegisterVoidglassAndSunbronzeMaterials()
        {
            // Brittle, unrepairable ethereal weapon material that bypasses all MinMetalToHit checks
            var voidglassPayload = new Dictionary<string, object>
            {
                { "MaterialId", VoidglassMaterialId },
                { "DisplayName", "Voidglass" },
                { "TooltipDescription", "Razor-sharp obsidian glass that ignores material resistances but cannot be repaired." },
                { "WeaponTintColor", "#9D6BFF" },
                { "MetalTintColor", "#9D6BFF" },
                { "DamageModifier", 4 },
                { "ToHitModifier", 20 },
                { "IgnoreMaterialCheck", true },
                { "AllowPoison", false },
                { "CanBeEnchanted", false },
                { "ConditionMultiplier", 0.5f },
                { "ConditionLossMultiplier", 2.0f },
                { "CanBeRepaired", false },
                { "UnrepairableMessage", "Voidglass fractures under a smith's hammer and cannot be repaired." },
                { "MinPlayerLevel", 12 },
                { "DropWeight", 0.35f },
                { "Tags", new List<string> { "Glass", "Brittle", "Ethereal" } }
            };

            // Tag-restricted early-game bronze that only spawns on blades, polearms, and chain/plate armor
            var sunbronzePayload = new Dictionary<string, object>
            {
                { "MaterialId", SunbronzeMaterialId },
                { "DisplayName", "Sunbronze" },
                { "EquivalentTier", "Iron" },
                { "WeaponTintColor", "#D99B4E" },
                { "MetalTintColor", "#D99B4E" },
                { "VisualArmorTypes", new List<string> { "Chain", "Plate" } },
                { "ArmorVariants", new List<int> { 0, 1 } },
                { "DamageModifier", 0 },
                { "ToHitModifier", 5 },
                { "ArmorRating", 5 },
                { "MinPlayerLevel", 1 },
                { "DropWeight", 1.25f },
                { "TargetWeaponTags", new List<string> { "Blade", "Polearm" } },
                { "TargetArmorTags", new List<string> { "Armor" } },
                { "Tags", new List<string> { "Metallic", "Bronze" } }
            };
            ModManager.Instance.SendModMessage(FrameworkModTitle, "RegisterMaterial", voidglassPayload);
            ModManager.Instance.SendModMessage(FrameworkModTitle, "RegisterMaterial", sunbronzePayload);
        }
        #endregion
        #region CREATING & FORMATTING CUSTOM MATERIAL ITEMS
        // =====================================================================
        // 2. CREATING & FORMATTING CUSTOM MATERIAL ITEMS
        // =====================================================================

        /// <summary>
        /// Demonstrates creating a new custom-material weapon, stacked arrows, and formatting
        /// an existing armor piece with <c>CreateCustomMaterialItem</c> and <c>ApplyMaterial</c>.
        /// </summary>
        public static void GrantSampleDaedrabaneGear(PlayerEntity player)
        {
            if (player == null)
                return;

            // Create a new Daedrabane Longsword directly in one ModMessage call
            ModManager.Instance.SendModMessage(
                FrameworkModTitle,
                "CreateCustomMaterialItem",
                new Dictionary<string, object>
                {
                    { "ItemGroup", ItemGroups.Weapons },
                    { "TemplateIndex", (int)Weapons.Longsword },
                    { "MaterialId", DaedrabaneMaterialId }
                },
                (msg, data) =>
                {
                    if (data is DaggerfallUnityItem sword)
                        player.Items.AddItem(sword);
                }
            );

            // Create a stack of 25 Daedrabane Arrows using optional Count
            ModManager.Instance.SendModMessage(
                FrameworkModTitle,
                "CreateCustomMaterialItem",
                new Dictionary<string, object>
                {
                    { "ItemGroup", ItemGroups.Weapons },
                    { "TemplateIndex", (int)Weapons.Arrow },
                    { "MaterialId", DaedrabaneMaterialId },
                    { "Count", 25 }
                },
                (msg, data) =>
                {
                    if (data is DaggerfallUnityItem arrows)
                        player.Items.AddItem(arrows);
                }
            );

            // Or apply a custom material onto an existing vanilla item instance
            DaggerfallUnityItem cuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Steel);
            ModManager.Instance.SendModMessage(
                FrameworkModTitle,
                "ApplyMaterial",
                new Dictionary<string, object>
                {
                    { "Item", cuirass },
                    { "MaterialId", DaedrabaneMaterialId }
                },
                (msg, data) =>
                {
                    if (data is bool ok && ok)
                        player.Items.AddItem(cuirass);
                }
            );
        }
        #endregion
        #region ROLLING CUSTOM MATERIALS INTO LOOT OR MERCHANT COLLECTIONS
        // =====================================================================
        // 3. ROLLING CUSTOM MATERIALS INTO LOOT OR MERCHANT COLLECTIONS
        // =====================================================================

        /// <summary>
        /// Converts eligible items in a custom container or merchant <see cref="ItemCollection"/>
        /// using CSF's weighted level-gated material pool (deduplicated by <c>item.UID</c>).
        /// </summary>
        public static void PopulateCustomContainerWithMaterials(ItemCollection containerItems, bool forShop = false, float conversionChance = 0.25f)
        {
            if (containerItems == null)
                return;

            ModManager.Instance.SendModMessage(
                FrameworkModTitle,
                "RollCustomMaterialLoot",
                new Dictionary<string, object>
                {
                    { "Items", containerItems },
                    { "ForShop", forShop },
                    { "ConversionChance", conversionChance }
                },
                (msg, data) =>
                {
                    int convertedCount = data is int c ? c : 0;
                    Debug.Log($"[ExampleCustomMaterialMod] Converted {convertedCount} item(s) in collection (forShop={forShop}).");
                }
            );
        }
        #endregion
        #region RUNTIME QUERIES & TARGET PENETRATION CHECKS
        // =====================================================================
        // 4. RUNTIME QUERIES & TARGET PENETRATION CHECKS
        // =====================================================================

        /// <summary>
        /// Queries registered material metadata, tag matches, equipped piece counts, item material
        /// state, and <c>MinMetalToHit</c> target penetration at runtime.
        /// </summary>
        public static void InspectMaterialsAndTarget(DaggerfallUnityItem sampleItem, DaggerfallEntity targetEnemy)
        {
            ModManager.Instance.SendModMessage(FrameworkModTitle, "GetMaterial", DaedrabaneMaterialId, (msg, data) =>
            {
                if (data is Dictionary<string, object> matInfo)
                    Debug.Log($"[ExampleCustomMaterialMod] Queried '{matInfo["DisplayName"]}' (DamageModifier={matInfo["DamageModifier"]}).");
            });

            ModManager.Instance.SendModMessage(FrameworkModTitle, "GetMaterialsByTag", "AntiDaedra", (msg, data) =>
            {
                if (data is List<Dictionary<string, object>> tagged)
                    Debug.Log($"[ExampleCustomMaterialMod] Found {tagged.Count} 'AntiDaedra' material(s).");
            });

            ModManager.Instance.SendModMessage(FrameworkModTitle, "GetRegisteredMaterials", null, (msg, data) =>
            {
                if (data is List<Dictionary<string, object>> allMats)
                    Debug.Log($"[ExampleCustomMaterialMod] Total registered custom materials: {allMats.Count}.");
            });

            ModManager.Instance.SendModMessage(FrameworkModTitle, "GetEquippedCustomMaterials", null, (msg, data) =>
            {
                if (data is Dictionary<string, int> equippedCounts)
                    Debug.Log($"[ExampleCustomMaterialMod] Equipped custom material types: {equippedCounts.Count}.");
            });

            if (sampleItem != null)
            {
                ModManager.Instance.SendModMessage(FrameworkModTitle, "HasMaterial", sampleItem, (msg, data) =>
                {
                    bool isCustom = data is bool b && b;
                    Debug.Log($"[ExampleCustomMaterialMod] Item '{sampleItem.LongName}' has custom material: {isCustom}.");
                });

                ModManager.Instance.SendModMessage(FrameworkModTitle, "GetItemMaterial", sampleItem, (msg, data) =>
                {
                    if (data is Dictionary<string, object> itemMat)
                        Debug.Log($"[ExampleCustomMaterialMod] Item material ID: {itemMat["MaterialId"]}.");
                });
            }

            if (targetEnemy != null)
            {
                ModManager.Instance.SendModMessage(
                    FrameworkModTitle,
                    "CanMaterialHitTarget",
                    new Dictionary<string, object>
                    {
                        { "MaterialId", DaedrabaneMaterialId },
                        { "Target", targetEnemy }
                    },
                    (msg, data) =>
                    {
                        bool canHit = data is bool b && b;
                        Debug.Log($"[ExampleCustomMaterialMod] Daedrabane can penetrate '{targetEnemy.Name}': {canHit}.");
                    }
                );
            }
        }
        #endregion
        #region RUNTIME PARTIAL UPDATES & UNREGISTRATION 
        // =====================================================================
        // 5. RUNTIME PARTIAL UPDATES & UNREGISTRATION
        // =====================================================================

        /// <summary>
        /// Partially patches properties on an existing custom material in place without re-registering.
        /// </summary>
        public static void UpgradeDaedrabaneDamage(int newDamageModifier = 3)
        {
            ModManager.Instance.SendModMessage(
                FrameworkModTitle,
                "UpdateMaterial",
                new Dictionary<string, object>
                {
                    { "MaterialId", DaedrabaneMaterialId },
                    { "DamageModifier", newDamageModifier }
                }
            );
        }

        /// <summary>
        /// Removes a registered custom material definition from <c>CustomMaterialRegistry</c>.
        /// </summary>
        public static void UnregisterSunbronzeMaterial()
        {
            ModManager.Instance.SendModMessage(FrameworkModTitle, "UnregisterMaterial", SunbronzeMaterialId);
        }
    }
}
        #endregion