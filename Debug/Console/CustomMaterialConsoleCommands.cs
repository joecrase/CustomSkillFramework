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
            string preset = "hybrid";
            int effectiveLen = args.Length;

            if (effectiveLen > 0)
            {
                string last = args[effectiveLen - 1];
                if (string.Equals(last, "hybrid", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(last, "both", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(last, "weapon", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(last, "armor", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(last, "poison", StringComparison.OrdinalIgnoreCase))
                {
                    preset = string.Equals(last, "both", StringComparison.OrdinalIgnoreCase) ? "hybrid" : last.ToLowerInvariant();
                    effectiveLen--;
                }
            }


            Dictionary<string, object> payload = BuildPresetPayload(preset);

            if (effectiveLen >= 1)
                payload["MaterialId"] = args[0];

            if (effectiveLen >= 2)
                payload["DisplayName"] = CustomSkillConsoleCommands.JoinSlice(args, 1, effectiveLen - 1);
            else if (effectiveLen == 1)
                payload["DisplayName"] = args[0];

            bool success = false;
            ModManager.Instance.SendModMessage(
                CustomSkillFrameworkMod.ModTitle,
                "RegisterMaterial",
                payload,
                (_, data) => { if (data is bool ok) success = ok; }
            );

            string id = payload["MaterialId"] as string;
            string displayName = payload["DisplayName"] as string;
            CustomMaterialDefinition registered = CustomMaterialRegistry.GetById(id);
            CustomSkillFrameworkMod.LogTrace($"Console csf_test_material: preset='{preset}', id='{id}', success={success}.");

            return success
                ? $"Registered '{displayName}' ({id}, MaterialValue={registered?.MaterialValue ?? 0}, preset={preset})."
                : $"Failed to register material '{id}'.";
        }

        private static Dictionary<string, object> BuildPresetPayload(string preset)
        {
            if (preset == "armor")
            {
                return new Dictionary<string, object>
                {
                    { "MaterialId", "TestMod.Wardplate" },
                    { "DisplayName", "Wardplate" },
                    { "TooltipDescription", "Runed alloy that turns aside undead blows and elemental fire." },
                    { "EquivalentTier", WeaponMaterialTypes.Ebony },
                    { "VisualMetalType", MetalTypes.Silver },
                    { "DyeColor", DyeColors.Blue },
                    { "ArmorRating", 12 },
                    { "FlatDamageReduction", 3 },
                    { "DamageReductionVsTarget", new Dictionary<string, int> { { "Undead", 4 } } },
                    { "DefenseToHitVsTarget", new Dictionary<string, int> { { "Undead", 10 } } },
                    { "SavingThrowModifiers", new Dictionary<string, int> { { "Fire", 30 }, { "Poison", 20 } } },
                    { "ElementalDamageReduction", new Dictionary<string, int> { { "Fire", 10 } } },
                    { "PoisonDurationMultiplier", 0.5f },
                    { "DefenseStackMode", "PerPiece" },
                    { "MaxStackBonus", 15 },
                    { "ArmorEnchantmentMultiplier", 1.0f },
                    { "ValueMultiplier", 2.5f },
                    { "WeightMultiplier", 0.85f },
                    { "ConditionMultiplier", 1.5f }
                };
            }

            if (preset == "poison")
            {
                return new Dictionary<string, object>
                {
                    { "MaterialId", "TestMod.Venomsteel" },
                    { "DisplayName", "Venomsteel" },
                    { "TooltipDescription", "Sickly green blade that injects serpent venom on hit." },
                    { "EquivalentTier", WeaponMaterialTypes.Elven },
                    { "VisualMetalType", MetalTypes.Orcish },
                    { "DyeColor", DyeColors.Green },
                    { "DamageModifier", 2 },
                    { "ToHitModifier", 15 },
                    { "ApplyPoisonOnHit", (Poisons)1 },
                    { "PoisonChance", 50 },
                    { "ValueMultiplier", 1.8f },
                    { "ConditionLossMultiplier", 1.25f }
                };
            }

            if (preset == "weapon")
            {
                return new Dictionary<string, object>
                {
                    { "MaterialId", "TestMod.Daedrabane" },
                    { "DisplayName", "Daedrabane" },
                    { "TooltipDescription", "Crimson-tempered silver alloy lethal to Daedra." },
                    { "EquivalentTier", WeaponMaterialTypes.Silver },
                    { "VisualMetalType", MetalTypes.Silver },
                    { "DyeColor", DyeColors.Red },
                    { "DamageModifier", 4 },
                    { "ToHitModifier", 20 },
                    { "CanHitTargets", new List<string> { "Daedra" } },
                    { "DamageVsTarget", new Dictionary<string, int> { { "Daedra", 8 } } },
                    { "ToHitVsTarget", new Dictionary<string, int> { { "Daedra", 15 } } },
                    { "WeaponEnchantmentMultiplier", 0.75f },
                    { "ValueMultiplier", 2.0f },
                    { "WeightMultiplier", 0.9f },
                    { "ConditionMultiplier", 1.25f }
                };
            }

            return new Dictionary<string, object>
            {
                { "MaterialId", "TestMod.AstralSteel" },
                { "DisplayName", "Astral Steel" },
                { "TooltipDescription", "Star-forged alloy suited for both lethal blades and warded plate armor." },
                { "EquivalentTier", WeaponMaterialTypes.Ebony },
                { "VisualMetalType", MetalTypes.Mithril },
                { "DyeColor", DyeColors.Aquamarine },
                { "DamageModifier", 4 },
                { "ToHitModifier", 20 },
                { "CanHitTargets", new List<string> { "Daedra" } },
                { "DamageVsTarget", new Dictionary<string, int> { { "Daedra", 6 }, { "Undead", 4 } } },
                { "ToHitVsTarget", new Dictionary<string, int> { { "Daedra", 15 } } },
                { "ArmorRating", 14 },
                { "FlatDamageReduction", 3 },
                { "DamageReductionVsTarget", new Dictionary<string, int> { { "Undead", 4 } } },
                { "DefenseToHitVsTarget", new Dictionary<string, int> { { "Undead", 10 } } },
                { "SavingThrowModifiers", new Dictionary<string, int> { { "Fire", 25 }, { "Magic", 15 } } },
                { "ElementalDamageReduction", new Dictionary<string, int> { { "Fire", 8 } } },
                { "PoisonDurationMultiplier", 0.75f },
                { "DefenseStackMode", "PerPiece" },
                { "MaxStackBonus", 15 },
                { "WeaponEnchantmentMultiplier", 0.85f },
                { "ArmorEnchantmentMultiplier", 0.85f },
                { "ValueMultiplier", 2.25f },
                { "WeightMultiplier", 0.85f },
                { "ConditionMultiplier", 1.4f }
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
            "ApplyMaterial",
            new Dictionary<string, object>
            {
{ "Item", targetItem },
{ "MaterialId", matchedMat.MaterialId }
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
            "UnregisterMaterial",
            targetId,
            (_, data) => { if (data is bool ok) removed = ok; }
            );
            return removed
            ? $"Unregistered custom material '{targetId}'."
            : $"No custom material found matching '{query}'.";
        }
    }
}