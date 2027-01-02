using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using Wenzil.Console;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Registers and implements developer console commands for inspecting, testing, applying,
    /// and removing custom materials as well as toggling live Combat HUD overlays.
    /// </summary>
    public static class CustomMaterialConsoleCommands
    {
        /// <summary>Registers all custom-material and Combat HUD commands with Daggerfall Unity's console database.</summary>
        public static void RegisterCommands()
        {
            ConsoleCommandsDatabase.RegisterCommand(
                ConsoleCommandNames.CSF_TEST_MATERIAL,
                "Registers a test custom material via ModMessage (presets: hybrid, weapon, armor, poison; defaults to Astral Steel hybrid material).",
                "csf_test_material [optionalMaterialId] [optionalDisplayName...] [optional hybrid|weapon|armor|poison]",
                TestRegisterMaterialCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                ConsoleCommandNames.CSF_APPLY_MATERIAL,
                "Applies a registered custom material to your equipped weapon/armor or spawns a new item with it.",
                "csf_apply_material [materialIdOrName...] [optionalItemType]",
                ApplyMaterialCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_materials",
                "Displays all registered custom materials, stats, multipliers, and equipped piece counts.",
                "csf_materials",
                ShowMaterialsStatusCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                ConsoleCommandNames.CSF_REMOVE_MATERIAL,
                "Unregisters a custom material by MaterialId or Display Name via ModMessage.",
                "csf_remove_material [materialIdOrName...]",
                RemoveMaterialCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                ConsoleCommandNames.CSF_TEST_RRI_ARMOR,
                "Spawns RoleplayRealism-Items armors: no args spawns 12 custom-material + 7 Leather + 7 Fur pieces; or specify 'leather', 'fur', or a custom material name.",
                "csf_test_rri_armor [leather|fur|materialIdOrName...] [all]",
                SpawnRriTestArmorSetCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_material_ui",
                "Opens the live Debug Inspector directly on the Materials tab.",
                "csf_material_ui",
                args =>
                {
                    bool opened = CustomSkillDebugOverlay.OpenMaterialsTab();
                    return $"Material Debug Inspector {(opened ? "OPENED" : "UNAVAILABLE")}.";
                }
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_equipped_ui",
                "Opens the live Debug Inspector directly on the Equipped Gear & Combat Modifiers tab.",
                "csf_equipped_ui",
                args =>
                {
                    bool opened = CustomSkillDebugOverlay.OpenEquippedGearTab();
                    return $"Equipped Gear Debug Inspector {(opened ? "OPENED" : "UNAVAILABLE")}.";
                }
            );

            ConsoleCommandsDatabase.RegisterCommand(
                ConsoleCommandNames.CSF_COMBAT_HUD,
                "Controls Combat HUD overlays. Usage: csf_combat_hud [all|outgoing|incoming|formulas|magic|off] (no args toggles all four).",
                "csf_combat_hud [all|outgoing|incoming|formulas|magic|off]",
                HandleCombatHudCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                ConsoleCommandNames.CSF_HIT_HUD,
                "Alias for csf_combat_hud.",
                "csf_hit_hud [all|outgoing|incoming|formulas|magic|off]",
                HandleCombatHudCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                ConsoleCommandNames.TEST_LEATHER_DYE,
                "Spawns a full set of Custom Leather/Fur armor in your inventory to preview two-tone LeatherTintColor vs MetalTintColor dyeing.",
                ConsoleCommandNames.TEST_LEATHER_DYE,
                SpawnDyedLeatherAndRriSetsCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                ConsoleCommandNames.TEST_MAT_EFFECTS,
                "Registers and spawns 'Titanweave Cuirass' (Equipped: +15 Strength, WaterBreathing) and 'Trihexblade Longsword' (On-Hit: Damage-Health, Silence, Paralyze).",
                ConsoleCommandNames.TEST_MAT_EFFECTS,
                SpawnMaterialEffectsDemoCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                ConsoleCommandNames.CSF_SPAWN_WARDED_ORC,
                "Spawns an Orc in front of you wearing custom Fire-warded Cuirass (+40 Fire save, +12 Fire DR) and Paralysis-warded Helm (+40 Paralysis save) to test MM + CSF magic telemetry.",
                ConsoleCommandNames.CSF_SPAWN_WARDED_ORC,
                MightyMagickDemoSpawner.SpawnWardedOrcCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                ConsoleCommandNames.CSF_CAP_VARIANTS,
                "Audits Configurable Armor Progression (CAP) runtime variant arrays (no args = summary table; pass slot, material, or 'all' for per-material breakdowns).",
                "csf_cap_variants [optional: boots|cuirass|gauntlets|greaves|helm|lpauldron|rpauldron|materialName|all]",
                CapVariantWatchdog.HandleConsoleCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_probe_blood",
                "Temporary diagnostic command inspecting the nearest enemy's BloodOverlay component, MaterialPropertyBlock, and MeshRenderer state.",
                "csf_probe_blood [fix|mat|red|unlit]",
                ProbeNearestEnemyBloodOverlayCommand
            );

        }

        internal static string HandleCombatHudCommand(params string[] rawArgs)
        {
            string mode = (rawArgs != null && rawArgs.Length > 0 && !string.IsNullOrWhiteSpace(rawArgs[0]))
                ? rawArgs[0].Trim().ToLowerInvariant()
                : ConsoleCommandNames.HUD_MODE_TOGGLE;

            switch (mode)
            {
                case ConsoleCommandNames.HUD_MODE_TOGGLE:
                    bool targetState = !CombatToHitHudOverlay.IsAnyHudVisible;
                    CombatToHitHudOverlay.SetPanelsVisible(outgoing: targetState, formulas: targetState, magic: targetState);
                    CombatIncomingHudOverlay.SetVisible(targetState);
                    return $"Combat HUD (Outgoing + Incoming + Formulas + Magic) {(targetState ? "OPENED" : "CLOSED")}.";

                case ConsoleCommandNames.HUD_MODE_ALL:
                case ConsoleCommandNames.HUD_MODE_ON:
                    CombatToHitHudOverlay.SetPanelsVisible(outgoing: true, formulas: true, magic: true);
                    CombatIncomingHudOverlay.SetVisible(true);
                    return "Combat HUD set to ALL (Outgoing + Incoming + Formulas + Magic).";

                case ConsoleCommandNames.HUD_MODE_OUTGOING:
                case ConsoleCommandNames.HUD_MODE_OUT:
                case ConsoleCommandNames.HUD_MODE_PLAYER:
                    CombatToHitHudOverlay.SetPanelsVisible(outgoing: true, formulas: false, magic: false);
                    CombatIncomingHudOverlay.SetVisible(false);
                    return "Combat HUD set to OUTGOING ONLY (Player -> Enemy).";

                case ConsoleCommandNames.HUD_MODE_INCOMING:
                case ConsoleCommandNames.HUD_MODE_IN:
                case ConsoleCommandNames.HUD_MODE_ENEMY:
                    CombatToHitHudOverlay.SetPanelsVisible(outgoing: false, formulas: false, magic: false);
                    CombatIncomingHudOverlay.SetVisible(true);
                    return "Combat HUD set to INCOMING ONLY (Enemy -> Player).";

                case ConsoleCommandNames.HUD_MODE_FORMULAS:
                case ConsoleCommandNames.HUD_MODE_FORMULA:
                    CombatToHitHudOverlay.SetPanelsVisible(outgoing: false, formulas: true, magic: false);
                    CombatIncomingHudOverlay.SetVisible(false);
                    return "Combat HUD set to FORMULAS ONLY.";

                case ConsoleCommandNames.HUD_MODE_MAGIC:
                case ConsoleCommandNames.HUD_MODE_SPELL:
                    CombatToHitHudOverlay.SetPanelsVisible(outgoing: false, formulas: false, magic: true);
                    CombatIncomingHudOverlay.SetVisible(false);
                    return "Combat HUD set to MAGIC & MIGHTYMAGICK ONLY.";

                case ConsoleCommandNames.HUD_MODE_OFF:
                case ConsoleCommandNames.HUD_MODE_CLOSE:
                case ConsoleCommandNames.HUD_MODE_HIDE:
                    CombatToHitHudOverlay.SetPanelsVisible(outgoing: false, formulas: false, magic: false);
                    CombatIncomingHudOverlay.SetVisible(false);
                    return "Combat HUD CLOSED.";

                default:
                    return "Unknown mode. Usage: csf_combat_hud [all|outgoing|incoming|formulas|magic|off]";
            }
        }



        internal static CustomMaterialDefinition FindMaterialByIdOrName(string query)
        {
            if (string.IsNullOrWhiteSpace(query))
                return null;

            string trimmed = query.Trim();
            CustomMaterialDefinition byId = CustomMaterialRegistry.GetById(trimmed);
            if (byId != null)
                return byId;

            if (int.TryParse(trimmed, out int numericVal))
            {
                CustomMaterialDefinition byVal = CustomMaterialRegistry.GetByValue(numericVal);
                if (byVal != null)
                    return byVal;
            }

            foreach (var kvp in CustomMaterialRegistry.DefinitionsById)
            {
                if (string.Equals(kvp.Value.DisplayName, trimmed, StringComparison.OrdinalIgnoreCase))
                    return kvp.Value;
            }

            foreach (var kvp in CustomMaterialRegistry.DefinitionsById)
            {
                if (!string.IsNullOrEmpty(kvp.Value.DisplayName) &&
                    kvp.Value.DisplayName.IndexOf(trimmed, StringComparison.OrdinalIgnoreCase) >= 0)
                    return kvp.Value;
            }

            return null;
        }

        /// <summary>Registers a sample custom material preset (<c>hybrid</c>, <c>weapon</c>, <c>armor</c>, or <c>poison</c>) via <c>ModMessage</c>.</summary>
        private static string TestRegisterMaterialCommand(params string[] rawArgs)
        {
            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            string preset = ConsoleCommandNames.PRESET_HYBRID;
            int effectiveLen = args.Length;

            if (effectiveLen > 0)
            {
                string last = args[effectiveLen - 1];
                if (string.Equals(last, ConsoleCommandNames.PRESET_HYBRID, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(last, ConsoleCommandNames.PRESET_BOTH, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(last, ConsoleCommandNames.PRESET_WEAPON, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(last, ConsoleCommandNames.PRESET_ARMOR, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(last, ConsoleCommandNames.PRESET_POISON, StringComparison.OrdinalIgnoreCase))
                {
                    preset = string.Equals(last, ConsoleCommandNames.PRESET_BOTH, StringComparison.OrdinalIgnoreCase)
                        ? ConsoleCommandNames.PRESET_HYBRID
                        : last.ToLowerInvariant();
                    effectiveLen--;
                }
            }

            Dictionary<string, object> payload = BuildPresetPayload(preset);

            if (effectiveLen >= 1)
                payload[MaterialDefinitionKeys.MATERIAL_ID] = args[0];

            if (effectiveLen >= 2)
                payload[MaterialDefinitionKeys.DISPLAY_NAME] = CustomSkillConsoleCommands.JoinSlice(args, 1, effectiveLen - 1);
            else if (effectiveLen == 1)
                payload[MaterialDefinitionKeys.DISPLAY_NAME] = args[0];

            bool success = false;
            ModManager.Instance.SendModMessage(
                CustomSkillFrameworkMod.ModTitle,
                ModMessageNames.REGISTER_MATERIAL,
                payload,
                (_, data) => { if (data is bool ok) success = ok; }
            );

            string id = payload[MaterialDefinitionKeys.MATERIAL_ID] as string;
            string displayName = payload[MaterialDefinitionKeys.DISPLAY_NAME] as string;
            CustomMaterialDefinition registered = CustomMaterialRegistry.GetById(id);
            CustomSkillFrameworkMod.LogTrace($"Console csf_test_material: preset='{preset}', id='{id}', success={success}.");

            return success
                ? $"Registered '{displayName}' ({id}, MaterialValue={registered?.MaterialValue ?? 0}, preset={preset})."
                : $"Failed to register material '{id}'.";
        }

        /// <summary>Builds the <c>RegisterMaterial</c> dictionary payload for a named test material preset.</summary>
        private static Dictionary<string, object> BuildPresetPayload(string preset)
        {
            if (preset == ConsoleCommandNames.PRESET_ARMOR)
            {
                return new Dictionary<string, object>
                {
                    { MaterialDefinitionKeys.MATERIAL_ID, "TestMod.Wardplate" },
                    { MaterialDefinitionKeys.DISPLAY_NAME, "Wardplate" },
                    { MaterialDefinitionKeys.TOOLTIP_DESCRIPTION, "Runed alloy that turns aside undead blows and elemental fire." },
                    { MaterialDefinitionKeys.EQUIVALENT_TIER, WeaponMaterialTypes.Ebony },
                    { MaterialDefinitionKeys.VISUAL_METAL_TYPE, MetalTypes.Silver },
                    { MaterialDefinitionKeys.DYE_COLOR, DyeColors.Blue },
                    { MaterialDefinitionKeys.ARMOR_RATING, 12 },
                    { MaterialDefinitionKeys.FLAT_DAMAGE_REDUCTION, 3 },
                    { MaterialDefinitionKeys.DAMAGE_REDUCTION_VS_TARGET, new Dictionary<string, int> { { MonsterGroupNames.UNDEAD, 4 } } },
                    { MaterialDefinitionKeys.DEFENSE_TO_HIT_VS_TARGET, new Dictionary<string, int> { { MonsterGroupNames.UNDEAD, 10 } } },
                    { MaterialDefinitionKeys.SAVING_THROW_MODIFIERS, new Dictionary<string, int> { { CombatDomainKeys.ELEMENT_FIRE, 30 }, { CombatDomainKeys.ELEMENT_POISON, 20 } } },
                    { MaterialDefinitionKeys.ELEMENTAL_DAMAGE_REDUCTION, new Dictionary<string, int> { { CombatDomainKeys.ELEMENT_FIRE, 10 } } },
                    { MaterialDefinitionKeys.POISON_DURATION_MULTIPLIER, 0.5f },
                    { MaterialDefinitionKeys.DEFENSE_STACK_MODE, CombatDomainKeys.STACK_MODE_PER_PIECE },
                    { MaterialDefinitionKeys.MAX_STACK_BONUS, 15 },
                    { MaterialDefinitionKeys.ARMOR_ENCHANTMENT_MULTIPLIER, 1.0f },
                    { MaterialDefinitionKeys.VALUE_MULTIPLIER, 2.5f },
                    { MaterialDefinitionKeys.WEIGHT_MULTIPLIER, 0.85f },
                    { MaterialDefinitionKeys.CONDITION_MULTIPLIER, 1.5f }
                };
            }

            if (preset == ConsoleCommandNames.PRESET_POISON)
            {
                return new Dictionary<string, object>
                {
                    { MaterialDefinitionKeys.MATERIAL_ID, "TestMod.Venomsteel" },
                    { MaterialDefinitionKeys.DISPLAY_NAME, "Venomsteel" },
                    { MaterialDefinitionKeys.TOOLTIP_DESCRIPTION, "Sickly green blade that injects serpent venom on hit." },
                    { MaterialDefinitionKeys.EQUIVALENT_TIER, WeaponMaterialTypes.Elven },
                    { MaterialDefinitionKeys.VISUAL_METAL_TYPE, MetalTypes.Orcish },
                    { MaterialDefinitionKeys.DYE_COLOR, DyeColors.Green },
                    { MaterialDefinitionKeys.DAMAGE_MODIFIER, 2 },
                    { MaterialDefinitionKeys.TO_HIT_MODIFIER, 15 },
                    { MaterialDefinitionKeys.APPLY_POISON_ON_HIT, (Poisons)1 },
                    { MaterialDefinitionKeys.POISON_CHANCE, 50 },
                    { MaterialDefinitionKeys.VALUE_MULTIPLIER, 1.8f },
                    { MaterialDefinitionKeys.CONDITION_LOSS_MULTIPLIER, 1.25f }
                };
            }

            if (preset == ConsoleCommandNames.PRESET_WEAPON)
            {
                return new Dictionary<string, object>
                {
                    { MaterialDefinitionKeys.MATERIAL_ID, "TestMod.Daedrabane" },
                    { MaterialDefinitionKeys.DISPLAY_NAME, "Daedrabane" },
                    { MaterialDefinitionKeys.TOOLTIP_DESCRIPTION, "Crimson-tempered silver alloy lethal to Daedra." },
                    { MaterialDefinitionKeys.EQUIVALENT_TIER, WeaponMaterialTypes.Silver },
                    { MaterialDefinitionKeys.VISUAL_METAL_TYPE, MetalTypes.Silver },
                    { MaterialDefinitionKeys.DYE_COLOR, DyeColors.Red },
                    { MaterialDefinitionKeys.DAMAGE_MODIFIER, 4 },
                    { MaterialDefinitionKeys.TO_HIT_MODIFIER, 20 },
                    { MaterialDefinitionKeys.CAN_HIT_TARGETS, new List<string> { MonsterGroupNames.DAEDRA } },
                    { MaterialDefinitionKeys.DAMAGE_VS_TARGET, new Dictionary<string, int> { { MonsterGroupNames.DAEDRA, 8 } } },
                    { MaterialDefinitionKeys.TO_HIT_VS_TARGET, new Dictionary<string, int> { { MonsterGroupNames.DAEDRA, 15 } } },
                    { MaterialDefinitionKeys.WEAPON_ENCHANTMENT_MULTIPLIER, 0.75f },
                    { MaterialDefinitionKeys.VALUE_MULTIPLIER, 2.0f },
                    { MaterialDefinitionKeys.WEIGHT_MULTIPLIER, 0.9f },
                    { MaterialDefinitionKeys.CONDITION_MULTIPLIER, 1.25f }
                };
            }

            return new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.MATERIAL_ID, "TestMod.AstralSteel" },
                { MaterialDefinitionKeys.DISPLAY_NAME, "Astral Steel" },
                { MaterialDefinitionKeys.TOOLTIP_DESCRIPTION, "Star-forged alloy suited for both lethal blades and warded plate armor." },
                { MaterialDefinitionKeys.EQUIVALENT_TIER, WeaponMaterialTypes.Ebony },
                { MaterialDefinitionKeys.VISUAL_METAL_TYPE, MetalTypes.Mithril },
                { MaterialDefinitionKeys.DYE_COLOR, DyeColors.Aquamarine },
                { MaterialDefinitionKeys.DAMAGE_MODIFIER, 4 },
                { MaterialDefinitionKeys.TO_HIT_MODIFIER, 20 },
                { MaterialDefinitionKeys.CAN_HIT_TARGETS, new List<string> { MonsterGroupNames.DAEDRA } },
                { MaterialDefinitionKeys.DAMAGE_VS_TARGET, new Dictionary<string, int> { { MonsterGroupNames.DAEDRA, 6 }, { MonsterGroupNames.UNDEAD, 4 } } },
                { MaterialDefinitionKeys.TO_HIT_VS_TARGET, new Dictionary<string, int> { { MonsterGroupNames.DAEDRA, 15 } } },
                { MaterialDefinitionKeys.ARMOR_RATING, 14 },
                { MaterialDefinitionKeys.FLAT_DAMAGE_REDUCTION, 3 },
                { MaterialDefinitionKeys.DAMAGE_REDUCTION_VS_TARGET, new Dictionary<string, int> { { MonsterGroupNames.UNDEAD, 4 } } },
                { MaterialDefinitionKeys.DEFENSE_TO_HIT_VS_TARGET, new Dictionary<string, int> { { MonsterGroupNames.UNDEAD, 10 } } },
                { MaterialDefinitionKeys.SAVING_THROW_MODIFIERS, new Dictionary<string, int> { { CombatDomainKeys.ELEMENT_FIRE, 25 }, { CombatDomainKeys.ELEMENT_MAGIC, 15 } } },
                { MaterialDefinitionKeys.ELEMENTAL_DAMAGE_REDUCTION, new Dictionary<string, int> { { CombatDomainKeys.ELEMENT_FIRE, 8 } } },
                { MaterialDefinitionKeys.POISON_DURATION_MULTIPLIER, 0.75f },
                { MaterialDefinitionKeys.DEFENSE_STACK_MODE, CombatDomainKeys.STACK_MODE_PER_PIECE },
                { MaterialDefinitionKeys.MAX_STACK_BONUS, 15 },
                { MaterialDefinitionKeys.WEAPON_ENCHANTMENT_MULTIPLIER, 0.85f },
                { MaterialDefinitionKeys.ARMOR_ENCHANTMENT_MULTIPLIER, 0.85f },
                { MaterialDefinitionKeys.VALUE_MULTIPLIER, 2.25f },
                { MaterialDefinitionKeys.WEIGHT_MULTIPLIER, 0.85f },
                { MaterialDefinitionKeys.CONDITION_MULTIPLIER, 1.4f }
            };
        }


        /// <summary>
        /// Applies a registered custom material to an equipped piece of gear or spawns a matching
        /// base item in the player's inventory when an item type is specified or nothing is equipped.
        /// </summary>
        private static string ApplyMaterialCommand(params string[] rawArgs)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return "No active PlayerEntity found.";

            if (!CustomMaterialRegistry.HasAnyMaterials)
                return "No custom materials registered. Run csf_test_material first.";

            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            CustomMaterialDefinition matchedMat = ResolveMaterialAndItemType(args, out string requestedItemType);
            if (matchedMat == null)
            {
                string query = args.Length > 0 ? CustomSkillConsoleCommands.JoinSlice(args, 0, args.Length) : string.Empty;
                return $"No custom material found matching '{query}'.";
            }

            DaggerfallUnityItem targetItem = ResolveOrSpawnTargetItem(player, matchedMat, requestedItemType, out bool spawnedNew, out string itemError);
            if (targetItem == null)
                return itemError;

            if (!SendApplyMaterialMessage(targetItem, matchedMat.MaterialId))
                return $"Failed to apply '{matchedMat.DisplayName}' to '{targetItem.shortName}'.";

            return spawnedNew
                ? $"Spawned '{targetItem.shortName}' in inventory with material '{matchedMat.DisplayName}' ({matchedMat.MaterialId})."
                : $"Applied material '{matchedMat.DisplayName}' ({matchedMat.MaterialId}) to equipped '{targetItem.shortName}'.";
        }

        /// <summary>
        /// Parses normalized console arguments into a target <see cref="CustomMaterialDefinition"/>
        /// and an optional trailing item-type token.
        /// </summary>
        private static CustomMaterialDefinition ResolveMaterialAndItemType(string[] args, out string requestedItemType)
        {
            requestedItemType = null;
            if (args.Length == 0)
                return CustomMaterialRegistry.DefinitionsById.Values.FirstOrDefault();

            // Match the full argument string as a material name first before splitting a trailing item token.
            string fullQuery = CustomSkillConsoleCommands.JoinSlice(args, 0, args.Length);
            CustomMaterialDefinition matchedMat = FindMaterialByIdOrName(fullQuery);
            if (matchedMat != null || args.Length < 2)
                return matchedMat;

            string matPrefix = CustomSkillConsoleCommands.JoinSlice(args, 0, args.Length - 1);
            matchedMat = FindMaterialByIdOrName(matPrefix);
            if (matchedMat != null)
                requestedItemType = args[args.Length - 1];

            return matchedMat;
        }

        /// <summary>
        /// Finds an equipped item suited for <paramref name="matchedMat"/> or spawns a new item into
        /// <paramref name="player"/>'s inventory when <paramref name="requestedItemType"/> is provided or no item is equipped.
        /// </summary>
        private static DaggerfallUnityItem ResolveOrSpawnTargetItem(
            PlayerEntity player,
            CustomMaterialDefinition matchedMat,
            string requestedItemType,
            out bool spawnedNew,
            out string errorMessage)
        {
            spawnedNew = false;
            errorMessage = null;

            if (!string.IsNullOrWhiteSpace(requestedItemType))
            {
                DaggerfallUnityItem explicitItem = CreateSpawnedItemForType(player, requestedItemType);
                if (explicitItem == null)
                {
                    errorMessage = $"Unknown item type '{requestedItemType}'. Try: sword, dagger, axe, mace, bow, cuirass, helm, shield, boots, gauntlets, greaves, pauldrons.";
                    return null;
                }

                player.Items.AddItem(explicitItem);
                spawnedNew = true;
                return explicitItem;
            }

            bool prefersArmor = matchedMat.ArmorRating > 0 && matchedMat.DamageModifier == 0;
            DaggerfallUnityItem equippedItem = prefersArmor
                ? FindFirstEquippedArmor(player)
                : player.ItemEquipTable?.GetItem(EquipSlots.RightHand);

            if (equippedItem != null)
                return equippedItem;

            DaggerfallUnityItem fallbackItem = prefersArmor
                ? ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron)
                : ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            player.Items.AddItem(fallbackItem);
            spawnedNew = true;
            return fallbackItem;
        }

        /// <summary>Dispatches <see cref="ModMessageNames.APPLY_MATERIAL"/> for <paramref name="targetItem"/> and returns whether it succeeded.</summary>
        internal static bool SendApplyMaterialMessage(DaggerfallUnityItem targetItem, string materialId)

        {
            bool applied = false;
            ModManager.Instance.SendModMessage(
                CustomSkillFrameworkMod.ModTitle,
                ModMessageNames.APPLY_MATERIAL,
                new Dictionary<string, object>
                {
                    { ModPayloadKeys.ITEM, targetItem },
                    { MaterialDefinitionKeys.MATERIAL_ID, materialId }
                },
                (_, data) => { if (data is bool ok) applied = ok; }
            );
            return applied;
        }
        internal static DaggerfallUnityItem CreateSpawnedItemForType(PlayerEntity player, string itemType)
        {
            string key = itemType.Trim().ToLowerInvariant();
            switch (key)
            {
                case "sword":
                case "longsword":
                    return ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                case "dagger":
                    return ItemBuilder.CreateWeapon(Weapons.Dagger, WeaponMaterialTypes.Iron);
                case "axe":
                case "battleaxe":
                    return ItemBuilder.CreateWeapon(Weapons.Battle_Axe, WeaponMaterialTypes.Iron);
                case "mace":
                    return ItemBuilder.CreateWeapon(Weapons.Mace, WeaponMaterialTypes.Iron);
                case "bow":
                case "longbow":
                    return ItemBuilder.CreateWeapon(Weapons.Long_Bow, WeaponMaterialTypes.Iron);
                case "cuirass":
                case "armor":
                    return ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
                case "helm":
                case "helmet":
                    return ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Helm, ArmorMaterialTypes.Iron);
                case "shield":
                case "kiteshield":
                    return ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Kite_Shield, ArmorMaterialTypes.Iron);
                case "boots":
                    return ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Boots, ArmorMaterialTypes.Iron);
                case "gauntlets":
                case "gloves":
                    return ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Gauntlets, ArmorMaterialTypes.Iron);
                case "greaves":
                case "legs":
                    return ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Greaves, ArmorMaterialTypes.Iron);
                case "pauldrons":
                    return ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Left_Pauldron, ArmorMaterialTypes.Iron);
                default:
                    return TryCreateRriItemByAlias(key);
            }
        }

        /// <summary>Spawns a RoleplayRealism-Items custom weapon or armor when <paramref name="aliasKey"/> matches an entry in <see cref="CustomMaterialRriClassifier.RriTemplateTable"/>.</summary>
        private static DaggerfallUnityItem TryCreateRriItemByAlias(string aliasKey)
        {
            if (!CustomMaterialRriClassifier.IsRoleplayRealismItemsActive())
                return null;

            foreach (var kvp in CustomMaterialRriClassifier.RriTemplateTable)
            {
                RriTemplateSpec spec = kvp.Value;
                for (int i = 0; i < spec.ConsoleAliases.Length; i++)
                {
                    if (string.Equals(spec.ConsoleAliases[i], aliasKey, StringComparison.OrdinalIgnoreCase))
                        return ItemBuilder.CreateItem(spec.ItemGroup, spec.TemplateIndex);
                }
            }
            return null;
        }

        /// <summary>
        /// Spawns RoleplayRealism-Items armor sets:
        /// no args spawns all 12 custom-material pieces (<c>515..526</c>) plus 7 Leather and 7 Fur pieces (<c>520..526</c>);
        /// <c>leather</c> or <c>fur</c> spawns only that variant set; or pass a custom material name (optionally followed by <c>all</c>).
        /// </summary>
        private static string SpawnRriTestArmorSetCommand(params string[] rawArgs)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return "No active PlayerEntity found.";

            if (!CustomMaterialRriClassifier.IsRoleplayRealismItemsActive())
                return "RoleplayRealism-Items mod is not active.";

            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            if (args.Length == 1 && string.Equals(args[0], "leather", StringComparison.OrdinalIgnoreCase))
            {
                int count = SpawnRriFurOrLeatherSet(player, isFur: false);
                return $"Spawned {count} RoleplayRealism-Items Leather armor pieces.";
            }

            if (args.Length == 1 && string.Equals(args[0], "fur", StringComparison.OrdinalIgnoreCase))
            {
                int count = SpawnRriFurOrLeatherSet(player, isFur: true);
                return $"Spawned {count} RoleplayRealism-Items Fur armor pieces.";
            }

            bool includeLeatherAndFur = args.Length == 0;
            int matArgEnd = args.Length;
            if (matArgEnd > 0 && string.Equals(args[matArgEnd - 1], "all", StringComparison.OrdinalIgnoreCase))
            {
                includeLeatherAndFur = true;
                matArgEnd--;
            }

            CustomMaterialDefinition mat = matArgEnd > 0
                ? FindMaterialByIdOrName(CustomSkillConsoleCommands.JoinSlice(args, 0, matArgEnd))
                : GetOrRegisterRriPlainTestMaterial();

            if (mat == null)
                return "No matching custom material found.";

            int customCount = SpawnRriCustomArmorSet(player, mat);
            if (!includeLeatherAndFur)
                return $"Spawned {customCount} RoleplayRealism-Items armor pieces with '{mat.DisplayName}' ({mat.MaterialId}).";

            int leatherCount = SpawnRriFurOrLeatherSet(player, isFur: false);
            int furCount = SpawnRriFurOrLeatherSet(player, isFur: true);
            return $"Spawned {customCount} '{mat.DisplayName}' ({mat.MaterialId}) + {leatherCount} Leather + {furCount} Fur RoleplayRealism-Items armor pieces.";
        }

        /// <summary>Spawns all 12 R&amp;R-Items armor pieces (<c>515..526</c>) formatted with <paramref name="mat"/>.</summary>
        private static int SpawnRriCustomArmorSet(PlayerEntity player, CustomMaterialDefinition mat)
        {
            int customCount = 0;
            foreach (var kvp in CustomMaterialRriClassifier.RriTemplateTable)
            {
                RriTemplateSpec spec = kvp.Value;
                if (spec.ItemGroup != ItemGroups.Armor)
                    continue;

                DaggerfallUnityItem armor = ItemBuilder.CreateItem(ItemGroups.Armor, spec.TemplateIndex);
                if (armor != null && SendApplyMaterialMessage(armor, mat.MaterialId))
                {
                    player.Items.AddItem(armor);
                    customCount++;
                }
            }
            return customCount;
        }

        /// <summary>Spawns the 7 R&amp;R-Items Leather (<c>CurrentVariant = 0</c>) or Fur (<c>CurrentVariant = 1</c>) armors (<c>520..526</c>).</summary>
        private static int SpawnRriFurOrLeatherSet(PlayerEntity player, bool isFur)
        {
            int spawned = 0;
            foreach (var kvp in CustomMaterialRriClassifier.RriTemplateTable)
            {
                RriTemplateSpec spec = kvp.Value;
                if (spec.ItemGroup != ItemGroups.Armor || !spec.SupportsFurAndLeatherVariants)
                    continue;

                DaggerfallUnityItem armor = ItemBuilder.CreateItem(ItemGroups.Armor, spec.TemplateIndex);
                if (armor == null)
                    continue;

                CustomMaterialArmorVisualHelper.EnsureValidPlayerGenderRaceArchive(armor);
                armor.nativeMaterialValue = (int)ArmorMaterialTypes.Leather;
                armor.CurrentVariant = isFur ? 1 : 0;
                player.Items.AddItem(armor);
                spawned++;
            }
            return spawned;
        }

        /// <summary>Gets or registers a dedicated zero-dye, zero-tint custom material for testing R&amp;R-Items armor stats and spawning.</summary>
        private static CustomMaterialDefinition GetOrRegisterRriPlainTestMaterial()
        {
            const string rriPlainTestId = "CSF.RriTestAlloy";
            CustomMaterialDefinition existing = CustomMaterialRegistry.GetById(rriPlainTestId);
            if (existing != null)
                return existing;

            var payload = new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.MATERIAL_ID, rriPlainTestId },
                { MaterialDefinitionKeys.DISPLAY_NAME, "R&R Test Alloy" },
                { MaterialDefinitionKeys.TOOLTIP_DESCRIPTION, "Un-dyed test alloy for verifying RoleplayRealism-Items armor spawning and AC scaling." },
                { MaterialDefinitionKeys.EQUIVALENT_TIER, WeaponMaterialTypes.Ebony },
                { MaterialDefinitionKeys.DYE_COLOR, DyeColors.Unchanged },
                { MaterialDefinitionKeys.ARMOR_RATING, 20 },
                { MaterialDefinitionKeys.ARMOR_ENCHANTMENT_MULTIPLIER, 0.85f },
                { MaterialDefinitionKeys.VALUE_MULTIPLIER, 2.0f },
                { MaterialDefinitionKeys.WEIGHT_MULTIPLIER, 0.90f },
                { MaterialDefinitionKeys.CONDITION_MULTIPLIER, 1.25f },
                { MaterialDefinitionKeys.ALLOW_LOOT, false },
                { MaterialDefinitionKeys.ALLOW_SHOPS, false }
            };

            ModManager.Instance.SendModMessage(
                CustomSkillFrameworkMod.ModTitle,
                ModMessageNames.REGISTER_MATERIAL,
                payload
            );

            return CustomMaterialRegistry.GetById(rriPlainTestId);
        }

        private static DaggerfallUnityItem FindFirstEquippedArmor(PlayerEntity player)
        {
            DaggerfallUnityItem[] equipTable = player?.ItemEquipTable?.EquipTable;
            if (equipTable == null)
                return null;
            for (int i = 0; i < equipTable.Length; i++)
            {
                DaggerfallUnityItem item = equipTable[i];
                if (item != null && (item.ItemGroup == ItemGroups.Armor || item.IsShield))
                    return item;
            }
            return null;
        }
        private static string ShowMaterialsStatusCommand(params string[] rawArgs)
        {
            if (!CustomMaterialRegistry.HasAnyMaterials)
                return "No custom materials registered.";
            Dictionary<string, int> equipped = CustomMaterialEquipmentTracker.GetEquippedCustomMaterials();
            var sb = new StringBuilder();
            sb.AppendLine($"Registered Custom Materials ({CustomMaterialRegistry.DefinitionsById.Count}):");
            foreach (var kvp in CustomMaterialRegistry.DefinitionsById)
            {
                CustomMaterialDefinition mat = kvp.Value;
                int eqCount = equipped.TryGetValue(mat.MaterialId, out int c) ? c : 0;
                string eqStr = eqCount > 0 ? $" [EQUIPPED x{eqCount}]" : string.Empty;
                sb.AppendLine(
                $"- {mat.DisplayName} ({mat.MaterialId}, Val={mat.MaterialValue}){eqStr} | " +
                $"Tier: {mat.EquivalentTier} | Dmg: {mat.DamageModifier:+#;-#;0}, Hit: {mat.EffectiveToHitModifier:+#;-#;0} | " +
                $"AR: {mat.ArmorRating:+#;-#;0}, DR: {mat.FlatDamageReduction:+#;-#;0} | " +
                $"Mults (Val/Wt/EnchW/EnchA): {mat.ValueMultiplier:F2}x / {mat.WeightMultiplier:F2}x / {mat.WeaponEnchantmentMultiplier:+#0.##;-#0.##;0} / {mat.EffectiveArmorEnchantmentMultiplier:+#0.##;-#0.##;0}"
                );
            }
            return sb.ToString();
        }
        private static string RemoveMaterialCommand(params string[] rawArgs)
        {
            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            if (args.Length < 1)
                return "Usage: csf_remove_material [materialIdOrName...]";
            string query = CustomSkillConsoleCommands.JoinSlice(args, 0, args.Length);
            CustomMaterialDefinition matched = FindMaterialByIdOrName(query);
            string targetId = matched != null ? matched.MaterialId : query;
            bool removed = false;
            ModManager.Instance.SendModMessage(
            CustomSkillFrameworkMod.ModTitle,
            ModMessageNames.UNREGISTER_MATERIAL,
            targetId,
            (_, data) => { if (data is bool ok) removed = ok; }
            );
            return removed
            ? $"Unregistered custom material '{targetId}'."
            : $"No custom material found matching '{query}'.";
        }

        private static readonly Armor[] VANILLA_LEATHER_ARMOR_SLOTS =
        {
            Armor.Cuirass,
            Armor.Greaves,
            Armor.Gauntlets,
            Armor.Helm,
            Armor.Left_Pauldron,
            Armor.Right_Pauldron
        };

        /// <summary>
        /// Registers 5 distinctly dyed test materials and spawns full armor sets for
        /// Vanilla Leather plus all 4 RoleplayRealism-Items base sets (Mail, Brigandine, Leather, Fur).
        /// </summary>
        private static string SpawnDyedLeatherAndRriSetsCommand(params string[] args)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return "No active player found.";

            const string matVanillaLeather = "csf_dye_vanilla_leather";
            const string matRriMail = "csf_dye_rri_mail";
            const string matRriBrig = "csf_dye_rri_brig";
            const string matRriLeather = "csf_dye_rri_leather";
            const string matRriFur = "csf_dye_rri_fur";

            RegisterDyePreviewMaterial(matVanillaLeather, "Emerald Hide", new List<string> { "Leather:0" }, leatherTint: "#2E8B57");
            RegisterDyePreviewMaterial(matRriMail, "Cobalt Mail", new List<string> { CombatDomainKeys.ARMOR_VISUAL_MAIL }, metalTint: "#2B65EC", leatherTint: "#FF69B4");
            RegisterDyePreviewMaterial(matRriBrig, "Crimson-Gilt Brigandine", new List<string> { CombatDomainKeys.ARMOR_VISUAL_BRIGANDINE }, metalTint: "#FFD700", leatherTint: "#9B111E");
            RegisterDyePreviewMaterial(matRriLeather, "Amethyst Leather", new List<string> { "Leather:RRI" }, leatherTint: "#7B3F98");
            RegisterDyePreviewMaterial(matRriFur, "Glacier Pelt", new List<string> { CombatDomainKeys.ARMOR_VISUAL_FUR }, leatherTint: "#38B6FF");

            // 1. Vanilla Leather set (6 pieces; vanilla DFU has no Leather Boots)
            int vanillaCount = 0;
            for (int i = 0; i < VANILLA_LEATHER_ARMOR_SLOTS.Length; i++)
            {
                DaggerfallUnityItem piece = ItemBuilder.CreateArmor(player.Gender, player.Race, VANILLA_LEATHER_ARMOR_SLOTS[i], ArmorMaterialTypes.Leather);
                if (piece != null && SendApplyMaterialMessage(piece, matVanillaLeather))
                {
                    player.Items.AddItem(piece);
                    vanillaCount++;
                }
            }

            if (!CustomMaterialRriClassifier.IsRoleplayRealismItemsActive())
                return $"Spawned {vanillaCount} Vanilla Emerald Hide pieces (RoleplayRealism-Items is not active).";

            // 2..5. All 4 R&R-Items base armor sets
            int mailCount = SpawnRriArmorTierRange(player, 515, 519, matRriMail);
            int brigCount = SpawnRriArmorTierRange(player, 520, 526, matRriBrig);
            int rriLeatherCount = SpawnRriArmorTierRange(player, 520, 526, matRriLeather);
            int rriFurCount = SpawnRriArmorTierRange(player, 520, 526, matRriFur);

            return $"Spawned dyed sets: Vanilla Leather ({vanillaCount}, Emerald), R&R Mail ({mailCount}, Cobalt), " +
                   $"R&R Brigandine ({brigCount}, Crimson+Gold), R&R Leather ({rriLeatherCount}, Amethyst), R&R Fur ({rriFurCount}, Glacier).";
        }

        private static void RegisterDyePreviewMaterial(
            string id,
            string displayName,
            List<string> visualArmorTypes,
            string metalTint = "",
            string leatherTint = "")
        {
            ModManager.Instance.SendModMessage(
                CustomSkillFrameworkMod.ModTitle,
                ModMessageNames.REGISTER_MATERIAL,
                new Dictionary<string, object>
                {
                    { MaterialDefinitionKeys.MATERIAL_ID, id },
                    { MaterialDefinitionKeys.DISPLAY_NAME, displayName },
                    { MaterialDefinitionKeys.ARMOR_RATING, 12 },
                    { MaterialDefinitionKeys.VISUAL_ARMOR_TYPES, visualArmorTypes },
                    { MaterialDefinitionKeys.METAL_TINT_COLOR, metalTint },
                    { MaterialDefinitionKeys.LEATHER_TINT_COLOR, leatherTint },
                    { MaterialDefinitionKeys.ALLOW_LOOT, false },
                    { MaterialDefinitionKeys.ALLOW_SHOPS, false }
                });
        }

        private static int SpawnRriArmorTierRange(PlayerEntity player, int startTemplate, int endTemplate, string materialId)
        {
            int count = 0;
            for (int tpl = startTemplate; tpl <= endTemplate; tpl++)
            {
                DaggerfallUnityItem piece = ItemBuilder.CreateItem(ItemGroups.Armor, tpl);
                if (piece != null && SendApplyMaterialMessage(piece, materialId))
                {
                    player.Items.AddItem(piece);
                    count++;
                }
            }
            return count;
        }

        /// <summary>
        /// Temporary diagnostic command that reflects the nearest enemy's <c>BloodOverlay</c> component,
        /// <see cref="MaterialPropertyBlock"/> floats, and child <see cref="MeshRenderer"/> state.
        /// </summary>
        private static string ProbeNearestEnemyBloodOverlayCommand(params string[] args)
        {
            GameObject playerObj = GameManager.Instance?.PlayerObject;
            if (playerObj == null)
                return "No active PlayerObject found.";

            DaggerfallEnemy nearestEnemy = null;
            float bestDistSq = float.MaxValue;
            Vector3 playerPos = playerObj.transform.position;

            DaggerfallEnemy[] enemies = UnityEngine.Object.FindObjectsOfType<DaggerfallEnemy>();
            for (int i = 0; i < enemies.Length; i++)
            {
                DaggerfallEnemy cand = enemies[i];
                if (cand == null)
                    continue;
                float dSq = (cand.transform.position - playerPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    nearestEnemy = cand;
                }
            }

            if (nearestEnemy == null)
                return "No DaggerfallEnemy found in scene.";

            var sb = new StringBuilder();
            float dist = Mathf.Sqrt(bestDistSq);
            DaggerfallEntityBehaviour beh = nearestEnemy.GetComponent<DaggerfallEntityBehaviour>();
            EnemyEntity ent = beh?.Entity as EnemyEntity;
            sb.AppendLine($"[BloodProbe] Enemy='{nearestEnemy.name}' dist={dist:F1}m HP={ent?.CurrentHealth ?? -1}/{ent?.MaxHealth ?? -1} HasMaterials={CustomMaterialRegistry.HasAnyMaterials}");

            // Scan all MonoBehaviours by type name since Unity's string-based GetComponent skips dynamic .dfmod assemblies
            MonoBehaviour bloodComp = null;
            MonoBehaviour[] allBehaviours = nearestEnemy.GetComponents<MonoBehaviour>();
            for (int b = 0; b < allBehaviours.Length; b++)
            {
                if (allBehaviours[b] != null && allBehaviours[b].GetType().Name == "BloodOverlay")
                {
                    bloodComp = allBehaviours[b];
                    break;
                }
            }

            if (bloodComp == null)
            {
                sb.AppendLine("  BloodOverlay component: NULL (attached MonoBehaviours: " +
                    string.Join(", ", System.Array.ConvertAll(allBehaviours, x => x != null ? x.GetType().Name : "null")) + ")");
                Debug.Log(sb.ToString());
                return sb.ToString();
            }

            Type boType = bloodComp.GetType();
            const System.Reflection.BindingFlags allFlags =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;

            object ReadMember(string name)
            {
                var prop = boType.GetProperty(name, allFlags);
                if (prop != null)
                    return prop.GetValue(bloodComp, null);
                var field = boType.GetField(name, allFlags);
                return field?.GetValue(bloodComp);
            }

            bool compEnabled = (bloodComp as Behaviour)?.enabled ?? false;
            object dmgVal = ReadMember("Damage");
            object dirtVal = ReadMember("Dirt");
            object lastDmgVal = ReadMember("lastDamage");
            object lastDirtVal = ReadMember("lastDirt");
            object bleedsVal = ReadMember("bleeds");
            object anpcVal = ReadMember("Anpc");
            sb.AppendLine($"  BloodOverlay: enabled={compEnabled}, bleeds={bleedsVal}, Anpc={anpcVal}, Damage={dmgVal} (last={lastDmgVal}), Dirt={dirtVal} (last={lastDirtVal})");

            MeshRenderer targetMr = ReadMember("target") as MeshRenderer;
            MeshRenderer overlayMr = ReadMember("overlay") as MeshRenderer;
            MaterialPropertyBlock block = ReadMember("block") as MaterialPropertyBlock;

            if (targetMr != null)
            {
                Material tMat = targetMr.sharedMaterial;
                Texture tTex = tMat != null ? tMat.mainTexture : null;
                sb.AppendLine($"  targetRenderer: name='{targetMr.name}', enabled={targetMr.enabled}, forceOff={targetMr.forceRenderingOff}, shader='{tMat?.shader?.name ?? "null"}', tex='{tTex?.name ?? "null"}' ({tTex?.width ?? 0}x{tTex?.height ?? 0})");
            }
            else
            {
                sb.AppendLine("  targetRenderer: NULL");
            }

            if (overlayMr != null)
            {
                Material oMat = overlayMr.sharedMaterial;
                float matBloodOp = oMat != null && oMat.HasProperty("_BloodOpacity") ? oMat.GetFloat("_BloodOpacity") : -1f;
                float matDirtOp = oMat != null && oMat.HasProperty("_DirtOpacity") ? oMat.GetFloat("_DirtOpacity") : -1f;
                float matMode = oMat != null && oMat.HasProperty("_Mode") ? oMat.GetFloat("_Mode") : -1f;
                float matDirtMode = oMat != null && oMat.HasProperty("_DirtMode") ? oMat.GetFloat("_DirtMode") : -1f;

                var liveBlock = new MaterialPropertyBlock();
                overlayMr.GetPropertyBlock(liveBlock);
                float liveDmg = liveBlock.GetFloat("_Damage");
                float liveDirt = liveBlock.GetFloat("_Dirt");
                Texture liveMask = liveBlock.GetTexture("_Mask");
                Texture liveMainTex = liveBlock.GetTexture("_MainTex");
                Vector4 livePixels = liveBlock.GetVector("_Pixels");
                Vector4 liveSt = liveBlock.GetVector("_MainTex_ST");
                float liveCell = liveBlock.GetFloat("_Cell");
                float liveRow = liveBlock.GetFloat("_Row");
                float liveRows = liveBlock.GetFloat("_Rows");
                float liveSign = liveBlock.GetFloat("_QuadSign");
                float liveBob = liveBlock.GetFloat("_Bob");
                float cachedBlockDmg = block != null ? block.GetFloat("_Damage") : -1f;

                MeshFilter oMf = overlayMr.GetComponent<MeshFilter>();
                Mesh sharedMesh = oMf?.sharedMesh;
                int verts = sharedMesh != null ? sharedMesh.vertexCount : -1;
                string uvSummary = "none";
                if (sharedMesh != null && sharedMesh.uv != null && sharedMesh.uv.Length >= 4)
                {
                    Vector2[] u = sharedMesh.uv;
                    uvSummary = $"({u[0].x:F3},{u[0].y:F3}) ({u[1].x:F3},{u[1].y:F3}) ({u[2].x:F3},{u[2].y:F3}) ({u[3].x:F3},{u[3].y:F3})";
                }

                int targetLayer = targetMr != null ? targetMr.gameObject.layer : -1;
                int overlayLayer = overlayMr.gameObject.layer;
                int camMask = GameManager.Instance?.MainCamera != null ? GameManager.Instance.MainCamera.cullingMask : -1;
                sb.AppendLine($"  overlayRenderer: active={overlayMr.gameObject.activeInHierarchy}, enabled={overlayMr.enabled}, verts={verts}, layer={overlayLayer} (targetLayer={targetLayer}, camMask=0x{camMask:X}), shader='{oMat?.shader?.name ?? "null"}'");
                sb.AppendLine($"  overlayTransform: localPos={overlayMr.transform.localPosition}, lossyScale={overlayMr.transform.lossyScale}, boundsCenter={overlayMr.bounds.center}, boundsSize={overlayMr.bounds.size}");
                sb.AppendLine($"  overlayMat: _Mode={matMode}, _DirtMode={matDirtMode}, _BloodOpacity={matBloodOp:F2}, _DirtOpacity={matDirtOp:F2}");
                sb.AppendLine($"  overlayBlock: live_Damage={liveDmg:F3} (cached={cachedBlockDmg:F3}), live_Dirt={liveDirt:F3}, _Mask='{liveMask?.name ?? "null"}', _MainTex='{liveMainTex?.name ?? "null"}'");
                sb.AppendLine($"  overlayBlock2: _Pixels=({livePixels.x:F1},{livePixels.y:F1}), _ST=({liveSt.x:F2},{liveSt.y:F2},{liveSt.z:F2},{liveSt.w:F2}), Cell={liveCell:F0}, Row={liveRow:F0}/{liveRows:F0}, Sign={liveSign:F1}, Bob={liveBob:F4}");
                sb.AppendLine($"  meshUVs: {uvSummary}");

                string modeArg = (args != null && args.Length > 0) ? args[0]?.ToLowerInvariant() : string.Empty;
                if (modeArg == "fix")
                {
                    overlayMr.enabled = false;
                    overlayMr.SetPropertyBlock(liveBlock);
                    overlayMr.enabled = true;
                    sb.AppendLine("  [ACTION] Toggled overlayMr.enabled and re-applied MaterialPropertyBlock.");
                }
                else if (modeArg == "unlit")
                {
                    if (bloodComp is Behaviour bh)
                        bh.enabled = false;
                    if (targetMr != null)
                        overlayMr.gameObject.layer = targetMr.gameObject.layer;
                    Camera mainCam = GameManager.Instance?.MainCamera;
                    if (mainCam != null)
                    {
                        Vector3 toCam = (mainCam.transform.position - overlayMr.transform.position).normalized;
                        overlayMr.transform.position += toCam * 0.03f;
                    }
                    Shader billboardShader = Shader.Find("Daggerfall/Billboard");
                    if (billboardShader != null)
                    {
                        Material redMat = new Material(billboardShader);
                        redMat.color = Color.red;
                        overlayMr.sharedMaterial = redMat;
                        overlayMr.SetPropertyBlock(null);
                        sb.AppendLine("  [ACTION] Disabled BloodOverlay, matched target layer, nudged 0.03m toward camera, and set Daggerfall/Billboard (solid red).");
                    }
                    else
                    {
                        sb.AppendLine("  [ACTION] Shader.Find('Daggerfall/Billboard') returned null.");
                    }
                }
                else if (modeArg == "mat" || modeArg == "red")
                {
                    bool forceMaxRed = modeArg == "red";
                    if (forceMaxRed && bloodComp is Behaviour bh)
                        bh.enabled = false;

                    Material instMat = overlayMr.material;
                    if (liveMainTex != null) instMat.SetTexture("_MainTex", liveMainTex);
                    instMat.SetVector("_MainTex_ST", liveSt);
                    if (liveMask != null) instMat.SetTexture("_Mask", liveMask);
                    instMat.SetFloat("_Damage", forceMaxRed ? 0.99f : liveDmg);
                    instMat.SetFloat("_Dirt", forceMaxRed ? 0f : liveDirt);
                    instMat.SetFloat("_Cell", liveCell);
                    instMat.SetFloat("_Row", liveRow);
                    instMat.SetFloat("_Rows", liveRows);
                    instMat.SetFloat("_QuadSign", liveSign);
                    instMat.SetVector("_Pixels", livePixels);
                    instMat.SetFloat("_Bob", forceMaxRed ? 0f : liveBob);
                    if (forceMaxRed)
                    {
                        instMat.SetFloat("_Mode", 0f);
                        instMat.SetFloat("_BloodOpacity", 1f);
                        instMat.SetFloat("_DirtOpacity", 0f);
                    }
                    overlayMr.SetPropertyBlock(null);
                    sb.AppendLine(forceMaxRed
                        ? "  [ACTION] Disabled BloodOverlay updates and forced _Damage=0.99, _Mode=0 (Tint), _BloodOpacity=1.0 on overlayMr.material."
                        : "  [ACTION] Copied liveBlock properties onto dedicated overlayMr.material and cleared PropertyBlock.");
                }
            }
            else
            {
                sb.AppendLine("  overlayRenderer: NULL");
            }

            // Also list all MeshRenderers under nearestEnemy to detect any duplicate/occluding quads
            MeshRenderer[] allRenderers = nearestEnemy.GetComponentsInChildren<MeshRenderer>(true);
            sb.AppendLine($"  Child MeshRenderers ({allRenderers.Length}):");
            for (int r = 0; r < allRenderers.Length; r++)
            {
                MeshRenderer mr = allRenderers[r];
                sb.AppendLine($"    [{r}] '{mr.name}' active={mr.gameObject.activeInHierarchy} enabled={mr.enabled} forceOff={mr.forceRenderingOff} mat='{mr.sharedMaterial?.name ?? "null"}' shader='{mr.sharedMaterial?.shader?.name ?? "null"}'");
            }

            string report = sb.ToString();
            Debug.Log(report);
            return report;
        }

        /// <summary>
        /// Registers two showcase materials demonstrating constant <see cref="CustomMaterialDefinition.EquippedEffects"/>
        /// and multi-entry <see cref="CustomMaterialDefinition.OnHitEffects"/>, then spawns a sample Cuirass and Longsword.
        /// </summary>
        private static string SpawnMaterialEffectsDemoCommand(params string[] args)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return "No active PlayerEntity found.";

            const string armorMatId = "csf_demo_titanweave";
            const string weaponMatId = "csf_demo_trihexblade";

            if (CustomMaterialRegistry.GetById(armorMatId) == null)
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = armorMatId,
                    DisplayName = "Titanweave",
                    ArmorRating = 6,
                    EquippedEffects = new List<CustomMaterialEquippedEffect>
                    {
                        new CustomMaterialEquippedEffect { EffectKey = "Fortify-Strength", Magnitude = 15, StackAcrossPieces = false },
                        new CustomMaterialEquippedEffect { EffectKey = "WaterBreathing", Magnitude = 1, StackAcrossPieces = true }
                    },
                    AllowLoot = false,
                    AllowShops = false
                });
            }

            if (CustomMaterialRegistry.GetById(weaponMatId) == null)
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = weaponMatId,
                    DisplayName = "Trihexblade",
                    EquivalentTier = WeaponMaterialTypes.Daedric,
                    DamageModifier = 5,
                    OnHitEffects = new List<CustomMaterialOnHitEffect>
                    {
                        new CustomMaterialOnHitEffect { EffectKey = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH, Chance = 100, Magnitude = 12, Duration = 1 },
                        new CustomMaterialOnHitEffect { EffectKey = "Silence", Chance = 75, Magnitude = 5, Duration = 2 },
                        new CustomMaterialOnHitEffect { EffectKey = "Paralyze", Chance = 50, Magnitude = 5, Duration = 2 }
                    },
                    AllowLoot = false,
                    AllowShops = false
                });
            }

            DaggerfallUnityItem cuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Steel);
            if (cuirass != null && SendApplyMaterialMessage(cuirass, armorMatId))
                player.Items.AddItem(cuirass);

            DaggerfallUnityItem sword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Steel);
            if (sword != null && SendApplyMaterialMessage(sword, weaponMatId))
                player.Items.AddItem(sword);

            return "Spawned 'Titanweave Cuirass' (Equipped: +15 Strength, WaterBreathing) and 'Trihexblade Longsword' (On-Hit: Damage-Health, Silence, Paralyze) into your inventory.";
        }
    }
}
