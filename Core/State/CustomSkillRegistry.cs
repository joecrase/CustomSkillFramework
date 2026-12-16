using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;

namespace CustomSkillFramework
{
    /// <summary>
    /// Central runtime registry storing all registered <see cref="CustomSkillDefinition"/> blueprints
    /// and their live per-character <see cref="CustomSkillState"/> progression records.
    /// </summary>
    public static class CustomSkillRegistry
    {
        private static readonly Dictionary<string, CustomSkillDefinition> definitions =
            new Dictionary<string, CustomSkillDefinition>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, CustomSkillState> activeStates =
            new Dictionary<string, CustomSkillState>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Read-only lookup of all registered skill definitions keyed by case-insensitive <c>SkillId</c>.</summary>
        public static IReadOnlyDictionary<string, CustomSkillDefinition> Definitions => definitions;

        /// <summary>Read-only lookup of live per-character skill states keyed by case-insensitive <c>SkillId</c>.</summary>
        public static IReadOnlyDictionary<string, CustomSkillState> ActiveStates => activeStates;

        /// <summary>
        /// Validates and registers a new custom skill definition, initializes its default runtime state,
        /// and registers any configured unlock triggers with <see cref="SkillUnlockManager"/>.
        /// </summary>
        /// <param name="definition">The skill definition to register.</param>
        /// <returns><c>true</c> if registered successfully; otherwise <c>false</c>.</returns>
        public static bool Register(CustomSkillDefinition definition)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillRegistry.Register: enter (SkillId='{definition?.SkillId ?? "null"}', DisplayName='{definition?.DisplayName ?? "null"}').");

            if (definition == null || string.IsNullOrWhiteSpace(definition.SkillId))
            {
                Debug.LogWarning("[CustomSkillFramework] Attempted to register a null or empty SkillId.");
                CustomSkillFrameworkMod.LogTrace("CustomSkillRegistry.Register: early exit (null or empty SkillId).");
                return false;
            }

            if (definition.GoverningStat == DFCareer.Stats.None || !Enum.IsDefined(typeof(DFCareer.Stats), definition.GoverningStat))
            {
                Debug.LogWarning($"[CustomSkillFramework] Skill '{definition.SkillId}' had invalid or None GoverningStat ({definition.GoverningStat}); defaulting to Intelligence.");
                definition.GoverningStat = DFCareer.Stats.Intelligence;
            }

            if (string.IsNullOrWhiteSpace(definition.DisplayName))
            {
                definition.DisplayName = definition.SkillId;
            }

            if (definitions.ContainsKey(definition.SkillId))
            {
                Debug.LogWarning($"[CustomSkillFramework] Skill '{definition.SkillId}' is already registered.");
                CustomSkillFrameworkMod.LogTrace($"CustomSkillRegistry.Register: early exit (duplicate SkillId '{definition.SkillId}').");
                return false;
            }

            foreach (var existing in definitions.Values)
            {
                if (string.Equals(existing.DisplayName, definition.DisplayName, StringComparison.OrdinalIgnoreCase))
                {
                    Debug.LogWarning($"[CustomSkillFramework] Skill '{definition.SkillId}' rejected: DisplayName '{definition.DisplayName}' is already registered by '{existing.SkillId}'.");
                    CustomSkillFrameworkMod.LogTrace($"CustomSkillRegistry.Register: early exit (duplicate DisplayName '{definition.DisplayName}' owned by '{existing.SkillId}').");
                    return false;
                }
            }

            definitions[definition.SkillId] = definition;

            if (!activeStates.ContainsKey(definition.SkillId))
            {
                activeStates[definition.SkillId] = CreateDefaultState(definition);
            }
            if (float.IsNaN(definition.AdvancementMultiplier) || float.IsInfinity(definition.AdvancementMultiplier) || definition.AdvancementMultiplier <= 0f)
            {
                Debug.LogWarning($"[CustomSkillFramework] Skill '{definition.SkillId}' had invalid or non-positive AdvancementMultiplier ({definition.AdvancementMultiplier}); defaulting to 1.0f.");
                definition.AdvancementMultiplier = 1.0f;
            }

            SkillUnlockManager.RegisterUnlockConditions(definition);
            SkillUnlockManager.RecomputeLockedSkillCount();

            CustomSkillFrameworkMod.LogTrace($"CustomSkillRegistry.Register: exit (SkillId='{definition.SkillId}', DisplayName='{definition.DisplayName}', Stat={definition.GoverningStat}, Mult={definition.AdvancementMultiplier}, StartHidden={definition.StartHidden}, result=true).");
            return true;
        }

        /// <summary>Creates a fresh default <see cref="CustomSkillState"/> from a skill's definition.</summary>
        /// <param name="def">The source skill definition.</param>
        /// <returns>A newly initialized miscellaneous-tier skill state.</returns>
        internal static CustomSkillState CreateDefaultState(CustomSkillDefinition def)
        {
            return new CustomSkillState
            {
                SkillId = def.SkillId,
                Tier = CustomSkillTier.Miscellaneous,
                Level = def.StartingValueMisc,
                Uses = 0,
                IsUnlocked = !def.StartHidden,
                UnlockStateInitialized = true
            };
        }

        /// <summary>
        /// Looks up a registered <see cref="CustomSkillDefinition"/> by exact <c>SkillId</c> first,
        /// falling back to a case-insensitive <c>DisplayName</c> match.
        /// </summary>
        /// <param name="skillIdOrDisplayName">The skill identifier or player-facing display name.</param>
        /// <returns>The matching definition, or <c>null</c> if not found.</returns>
        public static CustomSkillDefinition FindDefinition(string skillIdOrDisplayName)
        {
            if (string.IsNullOrWhiteSpace(skillIdOrDisplayName))
                return null;

            if (definitions.TryGetValue(skillIdOrDisplayName, out CustomSkillDefinition byId))
                return byId;

            foreach (var kvp in definitions)
            {
                if (string.Equals(kvp.Value.DisplayName, skillIdOrDisplayName, StringComparison.OrdinalIgnoreCase))
                    return kvp.Value;
            }

            return null;
        }

        /// <summary>
        /// Accumulates practice uses toward an unlocked registered custom skill, clamping at <see cref="short.MaxValue"/>.
        /// </summary>
        /// <param name="skillId">The identifier of the custom skill to advance.</param>
        /// <param name="amount">The positive number of practice uses to add.</param>
        public static void TallySkill(string skillId, short amount)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomSkillRegistry.TallySkill: enter (SkillId='{skillId ?? "null"}', amount={amount}).");

            if (string.IsNullOrWhiteSpace(skillId) || amount <= 0)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"CustomSkillRegistry.TallySkill: early exit (empty SkillId or non-positive amount={amount}).");
                return;
            }

            if (!activeStates.TryGetValue(skillId, out CustomSkillState state))
            {
                Debug.LogWarning($"[CustomSkillFramework] TallySkill ignored: '{skillId}' is not registered.");
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"CustomSkillRegistry.TallySkill: early exit ('{skillId}' not registered).");
                return;
            }

            if (!state.IsUnlocked)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"CustomSkillRegistry.TallySkill: early exit (skill '{skillId}' is locked; +{amount} suppressed).");
                return;
            }

            state.Uses = (short)Mathf.Clamp(state.Uses + amount, 0, short.MaxValue);
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomSkillRegistry.TallySkill: exit (SkillId='{skillId}', +{amount} uses, totalUses={state.Uses}, level={state.Level}%).");
        }


        /// <summary>Returns the current <see cref="CustomSkillTier"/> for a skill, or <see cref="CustomSkillTier.Miscellaneous"/> if unregistered.</summary>
        /// <param name="skillId">The skill identifier to query.</param>
        /// <returns>The active skill tier.</returns>
        public static CustomSkillTier GetSkillTier(string skillId)
        {
            if (!string.IsNullOrWhiteSpace(skillId) && activeStates.TryGetValue(skillId, out CustomSkillState state))
                return state.Tier;
            return CustomSkillTier.Miscellaneous;
        }

        /// <summary>Returns the current skill level percentage (0–100) for a skill, or <c>0</c> if unregistered.</summary>
        /// <param name="skillId">The skill identifier to query.</param>
        /// <returns>The active skill level percentage.</returns>
        public static short GetSkillLevel(string skillId)
        {
            if (!string.IsNullOrWhiteSpace(skillId) && activeStates.TryGetValue(skillId, out CustomSkillState state))
                return state.Level;
            return 0;
        }

        /// <summary>
        /// Assigns a character creation or career <see cref="CustomSkillTier"/> to a registered skill,
        /// resetting its level to that tier's configured starting value and clearing accumulated uses.
        /// </summary>
        /// <param name="skillId">The skill identifier to update.</param>
        /// <param name="tier">The new tier to assign.</param>
        public static void SetSkillTier(string skillId, CustomSkillTier tier)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillRegistry.SetSkillTier: enter (SkillId='{skillId ?? "null"}', tier={tier}).");

            if (string.IsNullOrWhiteSpace(skillId) || !definitions.TryGetValue(skillId, out CustomSkillDefinition def))
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillRegistry.SetSkillTier: early exit ('{skillId ?? "null"}' not registered).");
                return;
            }

            if (!activeStates.TryGetValue(skillId, out CustomSkillState state))
            {
                state = CreateDefaultState(def);
                activeStates[skillId] = state;
            }

            if (!state.IsUnlocked)
            {
                Debug.LogWarning($"[CustomSkillFramework] SetSkillTier called on locked hidden skill '{skillId}' (Tier={tier}); skill remains locked and excluded from level-up pool until unlocked.");
            }

            state.Tier = tier;
            switch (tier)
            {
                case CustomSkillTier.Primary:
                    state.Level = def.StartingValuePrimary;
                    break;
                case CustomSkillTier.Major:
                    state.Level = def.StartingValueMajor;
                    break;
                case CustomSkillTier.Minor:
                    state.Level = def.StartingValueMinor;
                    break;
                default:
                    state.Level = def.StartingValueMisc;
                    break;
            }
            state.Uses = 0;
            CustomSkillFrameworkMod.LogTrace($"CustomSkillRegistry.SetSkillTier: exit (SkillId='{skillId}', Tier={tier}, StartingLevel={state.Level}%).");
        }

        /// <summary>
        /// Exports deep-cloned <see cref="CustomSkillState"/> snapshots of all active skills for save-game persistence.
        /// </summary>
        /// <returns>A list of isolated state clones safe from live reference aliasing.</returns>
        public static List<CustomSkillState> ExportActiveStates()
        {
            var exported = new List<CustomSkillState>(activeStates.Count);
            foreach (var s in activeStates.Values)
            {
                if (s == null)
                    continue;
                exported.Add(new CustomSkillState
                {
                    SkillId = s.SkillId,
                    Tier = s.Tier,
                    Level = s.Level,
                    Uses = s.Uses,
                    IsUnlocked = s.IsUnlocked,
                    UnlockStateInitialized = s.UnlockStateInitialized,
                    CompletedUnlockEvents = s.CompletedUnlockEvents != null
                        ? new List<string>(s.CompletedUnlockEvents)
                        : new List<string>()
                });
            }
            return exported;
        }


        /// <summary>
        /// Restores active custom skill states from save-game data, migrating legacy saves whose unlock state
        /// was uninitialized and recomputing locked skill counts.
        /// </summary>
        /// <param name="savedStates">Saved skill states loaded from disk, or <c>null</c> to reset to defaults.</param>
        public static void ImportActiveStates(List<CustomSkillState> savedStates)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillRegistry.ImportActiveStates: enter (savedCount={savedStates?.Count ?? 0}, registeredDefs={definitions.Count}).");

            activeStates.Clear();
            foreach (var kvp in definitions)
            {
                activeStates[kvp.Key] = CreateDefaultState(kvp.Value);
            }

            if (savedStates == null)
            {
                SkillUnlockManager.RecomputeLockedSkillCount();
                CustomSkillFrameworkMod.LogTrace("CustomSkillRegistry.ImportActiveStates: early exit (savedStates is null; reset to defaults).");
                return;
            }

            int restoredCount = 0;
            foreach (var saved in savedStates)
            {
                if (saved == null || string.IsNullOrWhiteSpace(saved.SkillId))
                    continue;

                if (!saved.UnlockStateInitialized)
                {
                    // Legacy save migration: default to unlocked unless a registered definition marks StartHidden.
                    saved.IsUnlocked = !definitions.TryGetValue(saved.SkillId, out CustomSkillDefinition def) || !def.StartHidden;
                    saved.UnlockStateInitialized = true;
                }

                if (saved.CompletedUnlockEvents == null)
                    saved.CompletedUnlockEvents = new List<string>();

                activeStates[saved.SkillId] = saved;
                restoredCount++;
            }

            SkillUnlockManager.RecomputeLockedSkillCount();
            CustomSkillFrameworkMod.LogTrace($"CustomSkillRegistry.ImportActiveStates: exit (restoredCount={restoredCount}, totalActiveStates={activeStates.Count}).");
        }

        /// <summary>
        /// Applies partial skill-book configuration fields from a ModMessage payload onto an existing registered skill.
        /// </summary>
        /// <param name="dict">Dictionary payload containing <c>SkillId</c> and skill-book properties.</param>
        /// <returns><c>true</c> if the skill exists and was updated; otherwise <c>false</c>.</returns>
        public static bool ConfigureSkillBookFromDictionary(Dictionary<string, object> dict)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillRegistry.ConfigureSkillBookFromDictionary: enter (keys={dict?.Count ?? 0}).");

            if (dict == null || !dict.TryGetValue(ModPayloadKeys.SKILL_ID, out object idObj) || !(idObj is string skillId) || string.IsNullOrWhiteSpace(skillId))
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillRegistry.ConfigureSkillBookFromDictionary: early exit (missing or invalid 'SkillId').");
                return false;
            }

            if (!definitions.TryGetValue(skillId, out CustomSkillDefinition def))
            {
                Debug.LogWarning($"[CustomSkillFramework] RegisterSkillBook ignored: '{skillId}' is not registered.");
                CustomSkillFrameworkMod.LogTrace($"CustomSkillRegistry.ConfigureSkillBookFromDictionary: early exit ('{skillId}' not registered).");
                return false;
            }

            DefinitionFieldMapper<CustomSkillDefinition>.ApplyFromDictionary(def, dict, isPartialUpdate: true);
            def.SkillId = skillId;

            CustomSkillFrameworkMod.LogTrace($"CustomSkillRegistry.ConfigureSkillBookFromDictionary: exit (SkillId='{skillId}', Allow={def.AllowSkillBook}, AllowWhileHidden={def.AllowBookWhileHidden}, IsMagic={def.IsMagicSkill}, Basic='{def.BasicBookTitle}', Adv='{def.AdvancedBookTitle}', result=true).");
            return true;
        }

        /// <summary>
        /// Removes a registered skill definition, its active state, and its unlock triggers (used by automated test cleanup).
        /// </summary>
        /// <param name="skillId">The skill identifier to remove.</param>
        /// <returns><c>true</c> if a definition or active state was removed; otherwise <c>false</c>.</returns>
        internal static bool Unregister(string skillId)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillRegistry.Unregister: enter (SkillId='{skillId ?? "null"}').");

            if (string.IsNullOrWhiteSpace(skillId))
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillRegistry.Unregister: early exit (null or empty SkillId).");
                return false;
            }

            bool removedDef = definitions.Remove(skillId);
            bool removedState = activeStates.Remove(skillId);
            SkillUnlockManager.UnregisterUnlockConditions(skillId);
            SkillUnlockManager.RecomputeLockedSkillCount();

            bool removed = removedDef || removedState;
            CustomSkillFrameworkMod.LogTrace($"CustomSkillRegistry.Unregister: exit (SkillId='{skillId}', removedDef={removedDef}, removedState={removedState}, result={removed}).");
            return removed;
        }

    }
}
