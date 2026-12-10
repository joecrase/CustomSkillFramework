using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DaggerfallConnect;

namespace CustomSkillFramework
{
    public static class CustomSkillRegistry
    {
        private static readonly Dictionary<string, CustomSkillDefinition> definitions =
            new Dictionary<string, CustomSkillDefinition>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, CustomSkillState> activeStates =
            new Dictionary<string, CustomSkillState>(StringComparer.OrdinalIgnoreCase);

        public static IReadOnlyDictionary<string, CustomSkillDefinition> Definitions => definitions;
        public static IReadOnlyDictionary<string, CustomSkillState> ActiveStates => activeStates;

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


        public static CustomSkillTier GetSkillTier(string skillId)
        {
            if (!string.IsNullOrWhiteSpace(skillId) && activeStates.TryGetValue(skillId, out CustomSkillState state))
                return state.Tier;
            return CustomSkillTier.Miscellaneous;
        }

        public static short GetSkillLevel(string skillId)
        {
            if (!string.IsNullOrWhiteSpace(skillId) && activeStates.TryGetValue(skillId, out CustomSkillState state))
                return state.Level;
            return 0;
        }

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
                    saved.IsUnlocked = definitions.TryGetValue(saved.SkillId, out CustomSkillDefinition def)
                        ? !def.StartHidden
                        : true;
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
        public static bool ConfigureSkillBookFromDictionary(Dictionary<string, object> dict)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillRegistry.ConfigureSkillBookFromDictionary: enter (keys={dict?.Count ?? 0}).");

            if (dict == null || !dict.TryGetValue("SkillId", out object idObj) || !(idObj is string skillId) || string.IsNullOrWhiteSpace(skillId))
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

            if (dict.TryGetValue("AllowSkillBook", out object allowObj))
                def.AllowSkillBook = Convert.ToBoolean(allowObj);
            if (dict.TryGetValue("AllowBookWhileHidden", out object allowHiddenObj))
                def.AllowBookWhileHidden = Convert.ToBoolean(allowHiddenObj);
            if (dict.TryGetValue("BasicBookTitle", out object basicObj) && basicObj is string basicTitle)
                def.BasicBookTitle = basicTitle;
            if (dict.TryGetValue("AdvancedBookTitle", out object advObj) && advObj is string advTitle)
                def.AdvancedBookTitle = advTitle;
            if (dict.TryGetValue("IsMagicSkill", out object magicObj))
                def.IsMagicSkill = Convert.ToBoolean(magicObj);

            CustomSkillFrameworkMod.LogTrace($"CustomSkillRegistry.ConfigureSkillBookFromDictionary: exit (SkillId='{skillId}', Allow={def.AllowSkillBook}, AllowWhileHidden={def.AllowBookWhileHidden}, IsMagic={def.IsMagicSkill}, Basic='{def.BasicBookTitle}', Adv='{def.AdvancedBookTitle}', result=true).");
            return true;
        }

        // Backward-compatible forwarding wrappers for callers outside Core/
        public static bool IsSkillUnlocked(string skillId) => SkillUnlockManager.IsSkillUnlocked(skillId);
        public static bool UnlockSkill(string skillId, bool showNotification = true) => SkillUnlockManager.UnlockSkill(skillId, showNotification);
        public static bool RegisterFromDictionary(Dictionary<string, object> dict) => ModPayloadMapper.RegisterSkillFromDictionary(dict);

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
