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

namespace CustomSkillFramework
{
    public static class CustomMaterialConsoleCommands
    {
        private const string PRESET_HYBRID = "hybrid";
        private const string PRESET_ARMOR = "armor";
        private const string PRESET_WEAPON = "weapon";
        private const string PRESET_POISON = "poison";

        public static void RegisterCommands()
        {
            ConsoleCommandsDatabase.RegisterCommand(
                "csf_test_material",
                "Registers a test custom material via ModMessage (presets: hybrid, weapon, armor, poison; defaults to Astral Steel hybrid material).",
                "csf_test_material [optionalMaterialId] [optionalDisplayName...] [optional hybrid|weapon|armor|poison]",
                TestRegisterMaterialCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_apply_material",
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
                "csf_remove_material",
                "Unregisters a custom material by MaterialId or Display Name via ModMessage.",
                "csf_remove_material [materialIdOrName...]",
                RemoveMaterialCommand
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
                "csf_combat_hud",
                "Controls Combat HUD overlays. Usage: csf_combat_hud [all|outgoing|incoming|formulas|off] (no args toggles all three).",
                "csf_combat_hud [all|outgoing|incoming|formulas|off]",
                HandleCombatHudCommand
            );

            ConsoleCommandsDatabase.RegisterCommand(
                "csf_hit_hud",
                "Alias for csf_combat_hud.",
                "csf_hit_hud [all|outgoing|incoming|formulas|off]",
                HandleCombatHudCommand
            );
        }

        internal static string HandleCombatHudCommand(params string[] rawArgs)
        {
            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            string mode = args.Length > 0 ? args[0].Trim().ToLowerInvariant() : "toggle";

            switch (mode)
            {
                case "toggle":
                    bool targetState = !CombatToHitHudOverlay.IsAnyHudVisible;
                    CombatToHitHudOverlay.SetPanelsVisible(outgoing: targetState, formulas: targetState);
                    CombatIncomingHudOverlay.SetVisible(targetState);
                    return $"Combat HUD (Outgoing + Incoming + Formulas) {(targetState ? "OPENED" : "CLOSED")}.";

                case "all":
                case "on":
                    CombatToHitHudOverlay.SetPanelsVisible(outgoing: true, formulas: true);
                    CombatIncomingHudOverlay.SetVisible(true);
                    return "Combat HUD set to ALL (Outgoing + Incoming + Formulas).";

                case "outgoing":
                case "out":
                case "player":
                    CombatToHitHudOverlay.SetPanelsVisible(outgoing: true, formulas: false);
                    CombatIncomingHudOverlay.SetVisible(false);
                    return "Combat HUD set to OUTGOING ONLY (Player -> Enemy).";

                case "incoming":
                case "in":
                case "enemy":
                    CombatToHitHudOverlay.SetPanelsVisible(outgoing: false, formulas: false);
                    CombatIncomingHudOverlay.SetVisible(true);
                    return "Combat HUD set to INCOMING ONLY (Enemy -> Player).";

                case "formulas":
                case "formula":
                    CombatToHitHudOverlay.SetPanelsVisible(outgoing: false, formulas: true);
                    CombatIncomingHudOverlay.SetVisible(false);
                    return "Combat HUD set to FORMULAS ONLY.";

                case "off":
                case "close":
                case "hide":
                    CombatToHitHudOverlay.SetPanelsVisible(outgoing: false, formulas: false);
                    CombatIncomingHudOverlay.SetVisible(false);
                    return "Combat HUD CLOSED.";

                default:
                    return "Unknown mode. Usage: csf_combat_hud [all|outgoing|incoming|formulas|off]";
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

        private static string TestRegisterMaterialCommand(params string[] rawArgs)
        {
            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            string preset = PRESET_HYBRID;
            int effectiveLen = args.Length;

            if (effectiveLen > 0)
            {
                string last = args[effectiveLen - 1];
                if (string.Equals(last, PRESET_HYBRID, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(last, "both", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(last, PRESET_WEAPON, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(last, PRESET_ARMOR, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(last, PRESET_POISON, StringComparison.OrdinalIgnoreCase))
                {
                    preset = string.Equals(last, "both", StringComparison.OrdinalIgnoreCase) ? PRESET_HYBRID : last.ToLowerInvariant();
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

        private static Dictionary<string, object> BuildPresetPayload(string preset)
        {
            if (preset == PRESET_ARMOR)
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

            if (preset == PRESET_POISON)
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

            if (preset == PRESET_WEAPON)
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


        private static string ApplyMaterialCommand(params string[] rawArgs)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return "No active PlayerEntity found.";

            if (!CustomMaterialRegistry.HasAnyMaterials)
                return "No custom materials registered. Run csf_test_material first.";

            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            CustomMaterialDefinition matchedMat = null;
            string requestedItemType = null;

            if (args.Length == 0)
            {
                matchedMat = CustomMaterialRegistry.DefinitionsById.Values.FirstOrDefault();
            }
            else
            {
                // Try matching full argument string as material first, then split trailing item token
                string fullQuery = CustomSkillConsoleCommands.JoinSlice(args, 0, args.Length);
                matchedMat = FindMaterialByIdOrName(fullQuery);

                if (matchedMat == null && args.Length >= 2)
                {
                    string matPrefix = CustomSkillConsoleCommands.JoinSlice(args, 0, args.Length - 1);
                    matchedMat = FindMaterialByIdOrName(matPrefix);
                    if (matchedMat != null)
                        requestedItemType = args[args.Length - 1];
                }
            }
            if (matchedMat == null)
            {
                string query = args.Length > 0 ? CustomSkillConsoleCommands.JoinSlice(args, 0, args.Length) : "";
                return $"No custom material found matching '{query}'.";
            }
            DaggerfallUnityItem targetItem = null;
            bool spawnedNew = false;
            if (!string.IsNullOrWhiteSpace(requestedItemType))
            {
                targetItem = CreateSpawnedItemForType(player, requestedItemType);
                if (targetItem == null)
                    return $"Unknown item type '{requestedItemType}'. Try: sword, dagger, axe, mace, bow, cuirass, helm, shield, boots, gauntlets, greaves, pauldrons.";
                player.Items.AddItem(targetItem);
                spawnedNew = true;
            }
            else
            {
                bool prefersArmor = matchedMat.ArmorRating > 0 && matchedMat.DamageModifier == 0;
                if (prefersArmor)
                    targetItem = FindFirstEquippedArmor(player);
                else
                    targetItem = player.ItemEquipTable?.GetItem(EquipSlots.RightHand);
                if (targetItem == null)
                {
                    targetItem = prefersArmor
                    ? ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron)
                    : ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                    player.Items.AddItem(targetItem);
                    spawnedNew = true;
                }
            }
            bool applied = false;
            ModManager.Instance.SendModMessage(
            CustomSkillFrameworkMod.ModTitle,
            ModMessageNames.APPLY_MATERIAL,
            new Dictionary<string, object>
            {
                { ModPayloadKeys.ITEM, targetItem },
                { MaterialDefinitionKeys.MATERIAL_ID, matchedMat.MaterialId }
            },
            (_, data) => { if (data is bool ok) applied = ok; }
            );
            if (!applied)
                return $"Failed to apply '{matchedMat.DisplayName}' to '{targetItem.shortName}'.";
            return spawnedNew
            ? $"Spawned '{targetItem.shortName}' in inventory with material '{matchedMat.DisplayName}' ({matchedMat.MaterialId})."
            : $"Applied material '{matchedMat.DisplayName}' ({matchedMat.MaterialId}) to equipped '{targetItem.shortName}'.";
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
                    return null;
            }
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
    }
}