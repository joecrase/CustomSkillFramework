using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Implements console commands for testing custom-skill enchanted loot drops (<c>csf_test_loot</c>)
    /// and spawning custom skill books (<c>csf_test_book</c>).
    /// </summary>
    /// <seealso cref="CustomSkillConsoleCommands"/>
    internal static class CustomSkillLootAndBookConsoleCommands
    {
        private const string MSG_NO_PLAYER_ENTITY = "No active PlayerEntity found.";

        /// <summary>
        /// Handles <c>csf_test_loot</c>, either simulating vanilla-parity magic item conversion odds
        /// (<c>sim</c> mode) or spawning a physical loot pile with custom-skill magic items at the player's feet.
        /// </summary>
        /// <param name="rawArgs">Optional arguments: <c>[optionalSkillName | sim] [optionalCount]</c>.</param>
        /// <returns>Summary of simulation rolls or spawned loot items.</returns>
        /// <seealso cref="SimulateLootDrops"/>
        /// <seealso cref="SpawnCustomSkillLootPile"/>
        public static string TestLootDropCommand(params string[] rawArgs)
        {
            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillLootAndBookConsoleCommands.TestLootDropCommand: enter (argCount={args.Length}).");

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillLootAndBookConsoleCommands.TestLootDropCommand: early exit (PlayerEntity null).");
                return MSG_NO_PLAYER_ENTITY;
            }

            List<CustomSkillDefinition> eligible = CustomSkillLootHook.GetLootEligibleSkills();
            if (eligible.Count == 0)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillLootAndBookConsoleCommands.TestLootDropCommand: early exit (0 loot-eligible skills).");
                return "No loot-eligible custom skills are currently registered.";
            }

            if (args.Length >= 1 && string.Equals(args[0], "sim", StringComparison.OrdinalIgnoreCase))
            {
                int rolls = (args.Length >= 2 && int.TryParse(args[1], out int parsedRolls)) ? Mathf.Clamp(parsedRolls, 1, 10000) : 500;
                return SimulateLootDrops(eligible, rolls);
            }

            ParseLootSpawnArgs(args, out string targetSkillName, out int count);
            if (!string.IsNullOrEmpty(targetSkillName) && CustomSkillRegistry.FindDefinition(targetSkillName) == null)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillLootAndBookConsoleCommands.TestLootDropCommand: early exit (no skill matched '{targetSkillName}').");
                return $"No custom skill found matching '{targetSkillName}'.";
            }

            return SpawnCustomSkillLootPile(eligible.Count, targetSkillName, count);
        }

        /// <summary>
        /// Runs <paramref name="rolls"/> Monte Carlo trials using <see cref="CustomSkillLootHook.ComputeVanillaParityConversionProbability"/>
        /// and summarizes custom-skill conversion hits by display name.
        /// </summary>
        private static string SimulateLootDrops(List<CustomSkillDefinition> eligible, int rolls)
        {
            float parityChance = CustomSkillLootHook.ComputeVanillaParityConversionProbability(eligible.Count);
            int hits = 0;
            var hitCountsBySkill = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < rolls; i++)
            {
                if (UnityEngine.Random.value < parityChance)
                {
                    hits++;
                    CustomSkillDefinition chosen = eligible[UnityEngine.Random.Range(0, eligible.Count)];
                    hitCountsBySkill[chosen.DisplayName] = hitCountsBySkill.TryGetValue(chosen.DisplayName, out int c) ? c + 1 : 1;
                }
            }

            string breakdown = hits > 0
                ? string.Join(", ", hitCountsBySkill.Select(kv => $"{kv.Key}: {kv.Value}"))
                : "none";
            CustomSkillFrameworkMod.LogTrace($"CustomSkillLootAndBookConsoleCommands.SimulateLootDrops: exit (rolls={rolls}, hits={hits}, parityChance={parityChance:F4}).");
            return $"Simulated {rolls} magic item drops at vanilla parity ({parityChance * 100f:F2}% per magic item across {eligible.Count} custom skill(s)) -> {hits} custom skill drop(s) [{breakdown}].";
        }

        /// <summary>
        /// Parses optional skill-name filter and item count (<c>[1, 20]</c>) from <c>csf_test_loot</c> arguments.
        /// </summary>
        private static void ParseLootSpawnArgs(string[] args, out string targetSkillName, out int count)
        {
            targetSkillName = null;
            count = 1;

            if (args.Length >= 2 && int.TryParse(args[args.Length - 1], out int parsedCount))
            {
                count = Mathf.Clamp(parsedCount, 1, 20);
                targetSkillName = CustomSkillConsoleCommands.JoinSlice(args, 0, args.Length - 1);
            }
            else if (args.Length == 1)
            {
                if (int.TryParse(args[0], out int singleCount))
                    count = Mathf.Clamp(singleCount, 1, 20);
                else
                    targetSkillName = args[0];
            }
        }

        /// <summary>
        /// Creates a dropped loot container at the player's position and populates it with
        /// <paramref name="count"/> custom-skill enchanted magic items.
        /// </summary>
        private static string SpawnCustomSkillLootPile(int eligibleCount, string targetSkillName, int count)
        {
            DaggerfallLoot lootPile = DaggerfallWorkshop.Utility.GameObjectHelper.CreateDroppedLootContainer(
                GameManager.Instance.PlayerObject,
                DaggerfallUnity.NextUID
            );
            int created = 0;
            var spawnedNames = new List<string>();
            for (int i = 0; i < count; i++)
            {
                DaggerfallUnityItem magicItem = CustomSkillLootHook.CreateCustomSkillMagicItem(targetSkillName);
                if (magicItem != null)
                {
                    lootPile.Items.AddItem(magicItem);
                    spawnedNames.Add(magicItem.shortName);
                    created++;
                }
            }

            float dropPct = CustomSkillLootHook.ComputeVanillaParityConversionProbability(eligibleCount) * 100f;
            CustomSkillFrameworkMod.LogTrace($"CustomSkillLootAndBookConsoleCommands.SpawnCustomSkillLootPile: exit (created={created}, targetSkill='{targetSkillName ?? "any"}').");
            return $"Spawned loot pile at your feet with {created} custom magic item(s) [Vanilla magic-item parity rate: {dropPct:F2}%]: {string.Join(", ", spawnedNames)}";
        }

        /// <summary>
        /// Handles <c>csf_test_book</c>, adding Basic and/or Advanced custom skill books to the player's
        /// inventory when the third-party Skill Books mod is active.
        /// </summary>
        /// <param name="rawArgs">Optional arguments: <c>[optionalSkillName...] [optional basic|adv]</c>.</param>
        /// <returns>Summary of custom skill books added to inventory.</returns>
        /// <seealso cref="SpawnBooksForAllEligibleSkills"/>
        /// <seealso cref="GiveSkillBooksToPlayer"/>
        public static string TestSkillBookCommand(params string[] rawArgs)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillLootAndBookConsoleCommands.TestSkillBookCommand: enter (rawArgCount={rawArgs?.Length ?? 0}).");

            if (!CustomSkillBookService.IsSkillBooksActive)
            {
                Debug.LogWarning("[CustomSkillFramework] Skill Books mod was not found or is disabled; cannot spawn custom skill book.");
                CustomSkillFrameworkMod.LogTrace("CustomSkillLootAndBookConsoleCommands.TestSkillBookCommand: early exit (Skill Books mod inactive).");
                return "Skill Books mod is not active; cannot spawn custom skill books.";
            }

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillLootAndBookConsoleCommands.TestSkillBookCommand: early exit (PlayerEntity null).");
                return MSG_NO_PLAYER_ENTITY;
            }

            string[] args = CustomSkillConsoleCommands.NormalizeArgs(rawArgs);
            if (args.Length == 0)
                return SpawnBooksForAllEligibleSkills(player);

            ParseSkillBookArgs(args, out string skillQuery, out bool spawnBasic, out bool spawnAdv);
            CustomSkillDefinition targetDef = ResolveTargetSkillBookDefinition(skillQuery, out string errorMsg);
            if (targetDef == null)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillLootAndBookConsoleCommands.TestSkillBookCommand: early exit ({errorMsg}).");
                return errorMsg;
            }

            List<string> createdNames = GiveSkillBooksToPlayer(player, targetDef.SkillId, spawnBasic, spawnAdv);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillLootAndBookConsoleCommands.TestSkillBookCommand: exit (skill='{targetDef.SkillId}', created={createdNames.Count}).");
            return $"Added {createdNames.Count} custom skill book(s): {string.Join(", ", createdNames)}";
        }

        /// <summary>
        /// Spawns one Basic and one Advanced custom skill book for every currently book-eligible custom skill.
        /// </summary>
        /// <param name="player">The active <see cref="PlayerEntity"/> receiving the spawned books.</param>
        /// <returns>Formatted summary of all books added to the player's inventory.</returns>
        private static string SpawnBooksForAllEligibleSkills(PlayerEntity player)
        {
            List<CustomSkillDefinition> eligible = CustomSkillBookService.GetBookEligibleSkills();
            if (eligible.Count == 0)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillLootAndBookConsoleCommands.SpawnBooksForAllEligibleSkills: early exit (0 book-eligible skills).");
                return "No book-eligible custom skills are currently registered.";
            }
            var titles = new List<string>();
            for (int i = 0; i < eligible.Count; i++)
                titles.AddRange(GiveSkillBooksToPlayer(player, eligible[i].SkillId, spawnBasic: true, spawnAdv: true));
            CustomSkillFrameworkMod.LogTrace($"CustomSkillLootAndBookConsoleCommands.SpawnBooksForAllEligibleSkills: exit (spawnedCount={titles.Count}, skills={eligible.Count}).");
            return $"Added {titles.Count} custom skill book(s) across {eligible.Count} skill(s): {string.Join(", ", titles)}";
        }
        /// <summary>
        /// Parses optional <c>basic</c>/<c>adv</c> tier keywords and skill query text from <c>csf_test_book</c> arguments.
        /// </summary>
        /// <param name="args">Non-empty normalized console arguments.</param>
        /// <param name="skillQuery">Receives the skill query text, or <see langword="null"/> if only a tier keyword was given.</param>
        /// <param name="spawnBasic">Set to <see langword="true"/> when a Basic skill book should be spawned.</param>
        /// <param name="spawnAdv">Set to <see langword="true"/> when an Advanced skill book should be spawned.</param>
        private static void ParseSkillBookArgs(string[] args, out string skillQuery, out bool spawnBasic, out bool spawnAdv)
        {
            spawnBasic = true;
            spawnAdv = true;
            skillQuery = null;
            string lastToken = args[args.Length - 1];
            bool lastIsBasic = string.Equals(lastToken, "basic", StringComparison.OrdinalIgnoreCase);
            bool lastIsAdv = string.Equals(lastToken, "adv", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(lastToken, "advanced", StringComparison.OrdinalIgnoreCase);
            if (lastIsBasic || lastIsAdv)
            {
                spawnBasic = lastIsBasic;
                spawnAdv = lastIsAdv;
                if (args.Length > 1)
                    skillQuery = CustomSkillConsoleCommands.JoinSlice(args, 0, args.Length - 1);
            }
            else
            {
                skillQuery = CustomSkillConsoleCommands.JoinSlice(args, 0, args.Length);
            }
        }

        /// <summary>
        /// Resolves either the explicitly requested book-eligible <see cref="CustomSkillDefinition"/>
        /// or a random eligible skill when <paramref name="skillQuery"/> is empty.
        /// </summary>
        /// <param name="skillQuery">Optional skill ID or display name query.</param>
        /// <param name="errorMsg">Receives a user-facing error message when resolution fails.</param>
        /// <returns>The resolved <see cref="CustomSkillDefinition"/>, or <see langword="null"/> on failure.</returns>
        private static CustomSkillDefinition ResolveTargetSkillBookDefinition(string skillQuery, out string errorMsg)
        {
            errorMsg = null;
            if (!string.IsNullOrWhiteSpace(skillQuery))
            {
                CustomSkillDefinition targetDef = CustomSkillRegistry.FindDefinition(skillQuery);
                if (targetDef == null)
                {
                    errorMsg = $"No custom skill found matching '{skillQuery}'.";
                    return null;
                }
                if (!targetDef.AllowSkillBook)
                {
                    errorMsg = $"Custom skill '{targetDef.DisplayName}' has AllowSkillBook = false.";
                    return null;
                }
                return targetDef;
            }
            CustomSkillDefinition randomDef = CustomSkillBookService.GetRandomBookEligibleSkill();
            if (randomDef == null)
                errorMsg = "No book-eligible custom skills are currently registered.";
            return randomDef;
        }

        /// <summary>
        /// Instantiates the requested Basic and/or Advanced custom skill book(s) for <paramref name="skillId"/>
        /// and adds them to <paramref name="player"/>'s inventory.
        /// </summary>
        /// <param name="player">The active <see cref="PlayerEntity"/> receiving the books.</param>
        /// <param name="skillId">The target custom skill identifier.</param>
        /// <param name="spawnBasic">Whether to create a Basic skill book.</param>
        /// <param name="spawnAdv">Whether to create an Advanced skill book.</param>
        /// <returns>A list of created book short names.</returns>
        private static List<string> GiveSkillBooksToPlayer(PlayerEntity player, string skillId, bool spawnBasic, bool spawnAdv)
        {
            var createdNames = new List<string>();
            if (spawnBasic)
            {
                DaggerfallUnityItem basicBook = CustomSkillBookService.CreateCustomSkillBook(skillId, isAdvanced: false);
                if (basicBook != null)
                {
                    player.Items.AddItem(basicBook);
                    createdNames.Add(basicBook.shortName);
                }
            }
            if (spawnAdv)
            {
                DaggerfallUnityItem advBook = CustomSkillBookService.CreateCustomSkillBook(skillId, isAdvanced: true);
                if (advBook != null)
                {
                    player.Items.AddItem(advBook);
                    createdNames.Add(advBook.shortName);
                }
            }
            return createdNames;
        }
    }
}