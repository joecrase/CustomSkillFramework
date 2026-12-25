using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Parses, indexes, and evaluates composite event trigger expressions of the form
    /// <c>"AnchorEvent + Condition1 + !Condition2"</c> (as well as all 29 documented named composite
    /// aliases from <see cref="EventTriggerKeys"/>) against live player and world state.
    /// </summary>
    /// <seealso cref="SkillEventTriggerSystem"/>
    /// <seealso cref="CompositeContextHelper"/>
    /// <seealso cref="EventTriggerKeys"/>
    internal static class CompositeEventEvaluator
    {
        private struct ParsedCondition
        {
            public string Token;
            public bool Negate;
        }

        private sealed class CompositeTriggerEntry
        {
            public SkillTriggerBinding Binding;
            public string NormalizedKey;
            public string AnchorEvent;
            public List<ParsedCondition> Conditions = new List<ParsedCondition>();
        }

        /// <summary>
        /// Single-source-of-truth case-insensitive dispatch table mapping all supported context
        /// condition tokens and aliases to their live boolean evaluators.
        /// </summary>
        private static readonly Dictionary<string, Func<bool>> conditionEvaluators =
            new Dictionary<string, Func<bool>>(StringComparer.OrdinalIgnoreCase)
            {
                { "ismounted", () => CompositeContextHelper.IsMounted() },
                { "mounted", () => CompositeContextHelper.IsMounted() },
                { "isonship", () => CompositeContextHelper.IsOnShip() },
                { "onship", () => CompositeContextHelper.IsOnShip() },
                { "isinwilderness", () => CompositeContextHelper.IsInWilderness() },
                { "inwilderness", () => CompositeContextHelper.IsInWilderness() },
                { "wilderness", () => CompositeContextHelper.IsInWilderness() },
                { "isindungeon", () => CompositeContextHelper.IsInDungeon() },
                { "indungeon", () => CompositeContextHelper.IsInDungeon() },
                { "dungeon", () => CompositeContextHelper.IsInDungeon() },
                { "isintown", () => CompositeContextHelper.IsInTownExterior() },
                { "intown", () => CompositeContextHelper.IsInTownExterior() },
                { "town", () => CompositeContextHelper.IsInTownExterior() },
                { "isnight", () => CompositeContextHelper.IsNight() },
                { "night", () => CompositeContextHelper.IsNight() },
                { "iswinter", () => CompositeContextHelper.IsWinter() },
                { "winter", () => CompositeContextHelper.IsWinter() },
                { "isfullmoon", () => CompositeContextHelper.IsFullMoon() },
                { "fullmoon", () => CompositeContextHelper.IsFullMoon() },
                { "isharshweather", () => CompositeContextHelper.IsHarshWeather() },
                { "harshweather", () => CompositeContextHelper.IsHarshWeather() },
                { "isoffroad", () => CompositeContextHelper.IsOffRoad() },
                { "offroad", () => CompositeContextHelper.IsOffRoad() },
                { "isunderwater", () => CompositeContextHelper.IsUnderwater() },
                { "underwater", () => CompositeContextHelper.IsUnderwater() },
                { "iscrouching", () => CompositeContextHelper.IsCrouching() },
                { "crouching", () => CompositeContextHelper.IsCrouching() },
                { "sneaking", () => CompositeContextHelper.IsCrouching() },
                { "islowhealth", () => CompositeContextHelper.IsLowHealth() },
                { "lowhealth", () => CompositeContextHelper.IsLowHealth() },
                { "isunarmored", () => CompositeContextHelper.IsUnarmored() },
                { "unarmored", () => CompositeContextHelper.IsUnarmored() },
                { "hasnolightsource", () => CompositeContextHelper.HasNoLightSource() },
                { "nolight", () => CompositeContextHelper.HasNoLightSource() },
                { "indarkness", () => CompositeContextHelper.HasNoLightSource() },
                { "incombat", () => GameManager.Instance?.PlayerEntity?.EnemyAlertActive ?? false },
                { "enemyalert", () => GameManager.Instance?.PlayerEntity?.EnemyAlertActive ?? false }
            };

        /// <summary>
        /// Splits a raw condition segment into its trimmed token and optional <c>!</c> negation flag.
        /// </summary>
        private static ParsedCondition ParseCondition(string rawCondition)
        {
            if (string.IsNullOrWhiteSpace(rawCondition))
                return new ParsedCondition { Token = string.Empty, Negate = false };

            bool negate = false;
            string token = rawCondition.Trim();
            if (token.StartsWith("!", StringComparison.Ordinal))
            {
                negate = true;
                token = token.Substring(1).Trim();
            }

            return new ParsedCondition
            {
                Token = token,
                Negate = negate
            };
        }

        /// <summary>
        /// Maps documented named composite event aliases (from <c>EventKeys.md</c> Section 7)
        /// to their canonical <c>"AnchorEvent + Condition"</c> composite expressions.
        /// </summary>
        private static readonly Dictionary<string, string> namedCompositeAliases =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { EventTriggerKeys.ON_MOUNTED_COMBAT_KILL, EventTriggerKeys.ON_ENEMY_KILLED + " + " + EventTriggerKeys.COND_IS_MOUNTED },
                { EventTriggerKeys.ON_SNEAK_ATTACK_KILL, EventTriggerKeys.ON_ENEMY_KILLED + " + " + EventTriggerKeys.COND_IS_CROUCHING },
                { EventTriggerKeys.ON_DUNGEON_KILL, EventTriggerKeys.ON_ENEMY_KILLED + " + " + EventTriggerKeys.COND_IS_IN_DUNGEON },
                { EventTriggerKeys.ON_DARKNESS_KILL, EventTriggerKeys.ON_ENEMY_KILLED + " + " + EventTriggerKeys.COND_IS_IN_DUNGEON + " + " + EventTriggerKeys.COND_HAS_NO_LIGHT_SOURCE },
                { EventTriggerKeys.ON_NIGHT_KILL, EventTriggerKeys.ON_ENEMY_KILLED + " + !" + EventTriggerKeys.COND_IS_IN_DUNGEON + " + " + EventTriggerKeys.COND_IS_NIGHT },
                { EventTriggerKeys.ON_UNDERWATER_KILL, EventTriggerKeys.ON_ENEMY_KILLED + " + " + EventTriggerKeys.COND_IS_UNDERWATER },
                { EventTriggerKeys.ON_LOW_HEALTH_KILL, EventTriggerKeys.ON_ENEMY_KILLED + " + " + EventTriggerKeys.COND_IS_LOW_HEALTH },
                { EventTriggerKeys.ON_UNARMORED_COMBAT_KILL, EventTriggerKeys.ON_ENEMY_KILLED + " + " + EventTriggerKeys.COND_IS_UNARMORED },
                { EventTriggerKeys.ON_MOUNTED_WEAPON_HIT, EventTriggerKeys.ON_WEAPON_HIT + " + " + EventTriggerKeys.COND_IS_MOUNTED },
                { EventTriggerKeys.ON_UNARMORED_HIT_TAKEN, EventTriggerKeys.ON_PLAYER_DAMAGED + " + " + EventTriggerKeys.COND_IS_UNARMORED },
                { EventTriggerKeys.ON_DUNGEON_REST, EventTriggerKeys.ON_REST_COMPLETED + " + " + EventTriggerKeys.COND_IS_IN_DUNGEON },
                { EventTriggerKeys.ON_WILDERNESS_CAMP_REST, EventTriggerKeys.ON_REST_COMPLETED + " + " + EventTriggerKeys.COND_IS_IN_WILDERNESS },
                { EventTriggerKeys.ON_HARSH_WEATHER_REST, EventTriggerKeys.ON_REST_COMPLETED + " + " + EventTriggerKeys.COND_IS_IN_WILDERNESS + " + " + EventTriggerKeys.COND_IS_HARSH_WEATHER },
                { EventTriggerKeys.ON_HARSH_WEATHER_TRAVEL_MINUTE, EventTriggerKeys.ON_WILDERNESS_TRAVEL_MINUTE + " + " + EventTriggerKeys.COND_IS_HARSH_WEATHER },
                { EventTriggerKeys.ON_NIGHT_WILDERNESS_TRAVEL_MINUTE, EventTriggerKeys.ON_WILDERNESS_TRAVEL_MINUTE + " + " + EventTriggerKeys.COND_IS_NIGHT },
                { EventTriggerKeys.ON_WINTER_WILDERNESS_TRAVEL_MINUTE, EventTriggerKeys.ON_WILDERNESS_TRAVEL_MINUTE + " + " + EventTriggerKeys.COND_IS_WINTER },
                { EventTriggerKeys.ON_OFF_ROAD_WILDERNESS_MINUTE, EventTriggerKeys.ON_WILDERNESS_TRAVEL_MINUTE + " + " + EventTriggerKeys.COND_IS_OFF_ROAD },
                { EventTriggerKeys.ON_STORM_SAILING_MINUTE, EventTriggerKeys.ON_SAILING_MINUTE + " + " + EventTriggerKeys.COND_IS_HARSH_WEATHER },
                { EventTriggerKeys.ON_DUNGEON_SNEAK_MINUTE, EventTriggerKeys.ON_CROUCHING_MINUTE + " + " + EventTriggerKeys.COND_IS_IN_DUNGEON },
                { EventTriggerKeys.ON_TOWN_NIGHT_SNEAK_MINUTE, EventTriggerKeys.ON_CROUCHING_MINUTE + " + " + EventTriggerKeys.COND_IS_IN_TOWN + " + " + EventTriggerKeys.COND_IS_NIGHT },
                { EventTriggerKeys.ON_DUNGEON_LOOT_OPENED, EventTriggerKeys.ON_LOOT_OPENED + " + " + EventTriggerKeys.COND_IS_IN_DUNGEON },
                { EventTriggerKeys.ON_NIGHT_SHOP_STOLEN, EventTriggerKeys.ON_SHOP_STOLEN + " + " + EventTriggerKeys.COND_IS_NIGHT },
                { EventTriggerKeys.ON_NIGHT_CRIME_COMMITTED, EventTriggerKeys.ON_CRIME_COMMITTED + " + " + EventTriggerKeys.COND_IS_NIGHT },
                { EventTriggerKeys.ON_COMBAT_SPELL_CAST, EventTriggerKeys.ON_SPELL_CAST + " + " + EventTriggerKeys.COND_IN_COMBAT },
                { EventTriggerKeys.ON_FULL_MOON_SPELL_CAST, EventTriggerKeys.ON_SPELL_CAST + " + !" + EventTriggerKeys.COND_IS_IN_DUNGEON + " + " + EventTriggerKeys.COND_IS_NIGHT + " + " + EventTriggerKeys.COND_IS_FULL_MOON },
                { EventTriggerKeys.ON_NIGHT_DAEDRA_SUMMONED, EventTriggerKeys.ON_DAEDRA_SUMMONED + " + " + EventTriggerKeys.COND_IS_NIGHT },
                { EventTriggerKeys.ON_DUNGEON_BOOK_READ, EventTriggerKeys.ON_BOOK_READ + " + " + EventTriggerKeys.COND_IS_IN_DUNGEON },
                { EventTriggerKeys.ON_DUNGEON_POTION_BREWED, EventTriggerKeys.ON_POTION_BREWED + " + " + EventTriggerKeys.COND_IS_IN_DUNGEON },
                { EventTriggerKeys.ON_WILDERNESS_INGREDIENT_COLLECTED, EventTriggerKeys.ON_INGREDIENT_COLLECTED + " + " + EventTriggerKeys.COND_IS_IN_WILDERNESS }
            };

        private static readonly Dictionary<string, List<CompositeTriggerEntry>> compositesByAnchorEvent =
            new Dictionary<string, List<CompositeTriggerEntry>>(StringComparer.OrdinalIgnoreCase);

        private static readonly List<CompositeTriggerEntry> allComposites = new List<CompositeTriggerEntry>();

        /// <summary>
        /// Resolves a documented named composite alias (such as <c>"OnMountedCombatKill"</c>)
        /// to its canonical <c>"Anchor + Condition"</c> expression, or returns <paramref name="eventKey"/> unchanged.
        /// </summary>
        internal static string ResolveAliasOrSelf(string eventKey)
        {
            if (string.IsNullOrWhiteSpace(eventKey))
                return eventKey;

            string trimmed = eventKey.Trim();
            return namedCompositeAliases.TryGetValue(trimmed, out string expanded) ? expanded : eventKey;
        }

        public static bool IsCompositeExpression(string eventKey)
        {
            if (string.IsNullOrWhiteSpace(eventKey))
                return false;

            string resolved = ResolveAliasOrSelf(eventKey);
            return resolved.IndexOf('+') >= 0;
        }

        public static bool HasCompositeListenersForEvent(string eventKey)
        {
            return !string.IsNullOrWhiteSpace(eventKey) &&
                   compositesByAnchorEvent.TryGetValue(eventKey, out List<CompositeTriggerEntry> list) &&
                   list != null && list.Count > 0;
        }

        public static bool RegisterCompositeBinding(SkillTriggerBinding binding)
        {
            CustomSkillFrameworkMod.LogTrace($"CompositeEventEvaluator.RegisterCompositeBinding: enter (EventKey='{binding?.EventKey ?? "null"}').");

            if (binding == null || string.IsNullOrWhiteSpace(binding.EventKey))
            {
                CustomSkillFrameworkMod.LogTrace("CompositeEventEvaluator.RegisterCompositeBinding: early exit (null binding or empty EventKey).");
                return false;
            }

            string resolvedKey = ResolveAliasOrSelf(binding.EventKey);
            string[] rawParts = resolvedKey.Split('+');
            var parts = new List<string>(rawParts.Length);
            for (int i = 0; i < rawParts.Length; i++)
            {
                string trimmed = rawParts[i].Trim();
                if (!string.IsNullOrEmpty(trimmed))
                    parts.Add(trimmed);
            }

            if (parts.Count < 2)
            {
                CustomSkillFrameworkMod.LogTrace($"CompositeEventEvaluator.RegisterCompositeBinding: early exit (fewer than 2 parts in '{binding.EventKey}').");
                return false;
            }

            string targetLabel = binding.IsVanillaBinding
                ? $"VanillaSkill={binding.VanillaSkill}"
                : $"SkillId='{binding.SkillId}'";

            string anchor = parts[0];
            var conditions = new List<ParsedCondition>(parts.Count - 1);
            for (int i = 1; i < parts.Count; i++)
            {
                string cond = parts[i];
                if (!IsKnownConditionToken(cond))
                {
                    Debug.LogWarning($"[CustomSkillFramework] Composite trigger '{binding.EventKey}' for {targetLabel} contains unrecognized condition token '{cond}' (will always evaluate false).");
                }
                conditions.Add(ParseCondition(cond));
            }

            string normalizedKey = string.Join(" + ", parts);

            bool replacedExisting = binding.IsVanillaBinding
                ? UnregisterVanillaCompositeBinding(binding.VanillaSkill, normalizedKey)
                : UnregisterCompositeBinding(binding.SkillId, normalizedKey);

            var entry = new CompositeTriggerEntry
            {
                Binding = binding,
                NormalizedKey = normalizedKey,
                AnchorEvent = anchor,
                Conditions = conditions
            };

            allComposites.Add(entry);
            if (!compositesByAnchorEvent.TryGetValue(anchor, out List<CompositeTriggerEntry> list))
            {
                list = new List<CompositeTriggerEntry>();
                compositesByAnchorEvent[anchor] = list;
            }
            list.Add(entry);

            CustomSkillFrameworkMod.LogTrace($"CompositeEventEvaluator.RegisterCompositeBinding: exit ({(replacedExisting ? "updated" : "registered")} '{normalizedKey}' -> {targetLabel}, Flat={binding.FlatAmount}, Mult={binding.Multiplier}, result=true).");

            return true;
        }

        public static bool UnregisterCompositeBinding(string skillId, string eventKey)
        {
            CustomSkillFrameworkMod.LogTrace($"CompositeEventEvaluator.UnregisterCompositeBinding: enter (SkillId='{skillId ?? "null"}', EventKey='{eventKey ?? "null"}').");
            if (string.IsNullOrWhiteSpace(skillId) || string.IsNullOrWhiteSpace(eventKey))
            {
                CustomSkillFrameworkMod.LogTrace("CompositeEventEvaluator.UnregisterCompositeBinding: early exit (empty SkillId or EventKey).");
                return false;
            }

            string normalized = NormalizeExpression(eventKey);
            int removed = allComposites.RemoveAll(e =>
                !e.Binding.IsVanillaBinding &&
                string.Equals(e.Binding.SkillId, skillId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(e.NormalizedKey, normalized, StringComparison.OrdinalIgnoreCase));

            if (removed > 0)
                RebuildAnchorIndex();

            CustomSkillFrameworkMod.LogTrace($"CompositeEventEvaluator.UnregisterCompositeBinding: exit (SkillId='{skillId}', normalized='{normalized}', removed={removed > 0}).");
            return removed > 0;
        }

        public static int UnregisterAllCompositesForSkill(string skillId)
        {
            CustomSkillFrameworkMod.LogTrace($"CompositeEventEvaluator.UnregisterAllCompositesForSkill: enter (SkillId='{skillId ?? "null"}').");
            if (string.IsNullOrWhiteSpace(skillId))
            {
                CustomSkillFrameworkMod.LogTrace("CompositeEventEvaluator.UnregisterAllCompositesForSkill: early exit (empty SkillId).");
                return 0;
            }

            int removed = allComposites.RemoveAll(e =>
                !e.Binding.IsVanillaBinding &&
                string.Equals(e.Binding.SkillId, skillId, StringComparison.OrdinalIgnoreCase));

            if (removed > 0)
                RebuildAnchorIndex();

            CustomSkillFrameworkMod.LogTrace($"CompositeEventEvaluator.UnregisterAllCompositesForSkill: exit (SkillId='{skillId}', removed={removed}).");
            return removed;
        }

        public static bool UnregisterVanillaCompositeBinding(DFCareer.Skills vanillaSkill, string eventKey)
        {
            CustomSkillFrameworkMod.LogTrace($"CompositeEventEvaluator.UnregisterVanillaCompositeBinding: enter (VanillaSkill={vanillaSkill}, EventKey='{eventKey ?? "null"}').");
            if (vanillaSkill == DFCareer.Skills.None || vanillaSkill == DFCareer.Skills.Count || string.IsNullOrWhiteSpace(eventKey))
            {
                CustomSkillFrameworkMod.LogTrace("CompositeEventEvaluator.UnregisterVanillaCompositeBinding: early exit (invalid VanillaSkill or empty EventKey).");
                return false;
            }

            string normalized = NormalizeExpression(eventKey);
            int removed = allComposites.RemoveAll(e =>
                e.Binding.IsVanillaBinding &&
                e.Binding.VanillaSkill == vanillaSkill &&
                string.Equals(e.NormalizedKey, normalized, StringComparison.OrdinalIgnoreCase));

            if (removed > 0)
                RebuildAnchorIndex();

            CustomSkillFrameworkMod.LogTrace($"CompositeEventEvaluator.UnregisterVanillaCompositeBinding: exit (VanillaSkill={vanillaSkill}, normalized='{normalized}', removed={removed > 0}).");
            return removed > 0;
        }

        public static int UnregisterAllCompositesForVanillaSkill(DFCareer.Skills vanillaSkill)
        {
            CustomSkillFrameworkMod.LogTrace($"CompositeEventEvaluator.UnregisterAllCompositesForVanillaSkill: enter (VanillaSkill={vanillaSkill}).");
            if (vanillaSkill == DFCareer.Skills.None || vanillaSkill == DFCareer.Skills.Count)
            {
                CustomSkillFrameworkMod.LogTrace("CompositeEventEvaluator.UnregisterAllCompositesForVanillaSkill: early exit (invalid VanillaSkill).");
                return 0;
            }

            int removed = allComposites.RemoveAll(e =>
                e.Binding.IsVanillaBinding &&
                e.Binding.VanillaSkill == vanillaSkill);

            if (removed > 0)
                RebuildAnchorIndex();

            CustomSkillFrameworkMod.LogTrace($"CompositeEventEvaluator.UnregisterAllCompositesForVanillaSkill: exit (VanillaSkill={vanillaSkill}, removed={removed}).");
            return removed;
        }


        public static void EvaluateCompositesForEvent(string anchorEventKey, short rawEventValue)
        {
            if (!compositesByAnchorEvent.TryGetValue(anchorEventKey, out List<CompositeTriggerEntry> list) || list == null)
                return;

            for (int i = 0; i < list.Count; i++)
            {
                CompositeTriggerEntry entry = list[i];
                if (AreAllConditionsMet(entry.Conditions))
                {
                    SkillEventTriggerSystem.ApplyTriggerBinding(entry.Binding, rawEventValue);
                }
            }
        }

        /// <summary>
        /// Checks whether <paramref name="condition"/> (with optional leading <c>!</c> negation)
        /// maps to a registered predicate token in <see cref="conditionEvaluators"/>.
        /// </summary>
        internal static bool IsKnownConditionToken(string condition)
        {
            if (string.IsNullOrWhiteSpace(condition))
                return false;

            string token = condition.Trim();
            if (token.StartsWith("!", StringComparison.Ordinal))
                token = token.Substring(1).Trim();

            return conditionEvaluators.ContainsKey(token);
        }

        /// <summary>
        /// Evaluates a single condition token (including optional leading <c>!</c> negation)
        /// against current game state.
        /// </summary>
        internal static bool EvaluateSingleCondition(string condition)
        {
            if (string.IsNullOrWhiteSpace(condition))
                return true;

            ParsedCondition parsed = ParseCondition(condition);
            bool result = EvaluateLowerConditionToken(parsed.Token);
            return parsed.Negate ? !result : result;
        }

        /// <summary>
        /// Evaluates every parsed condition in <paramref name="conditions"/> using short-circuit
        /// logical AND semantics.
        /// </summary>
        private static bool AreAllConditionsMet(List<ParsedCondition> conditions)
        {
            for (int i = 0; i < conditions.Count; i++)
            {
                ParsedCondition parsed = conditions[i];
                bool result = string.IsNullOrEmpty(parsed.Token) || EvaluateLowerConditionToken(parsed.Token);
                if (parsed.Negate)
                    result = !result;
                if (!result)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Evaluates a normalized condition token without negation, returning <see langword="false"/>
        /// for unknown tokens.
        /// </summary>
        private static bool EvaluateLowerConditionToken(string lowerToken)
        {
            TryEvaluateLowerConditionToken(lowerToken, evaluateValue: true, out bool result);
            return result;
        }

        /// <summary>
        /// Looks up <paramref name="lowerToken"/> in <see cref="conditionEvaluators"/> and
        /// optionally invokes its predicate when <paramref name="evaluateValue"/> is <see langword="true"/>.
        /// </summary>
        private static void TryEvaluateLowerConditionToken(string lowerToken, bool evaluateValue, out bool result)
        {
            result = false;
            if (string.IsNullOrEmpty(lowerToken) || !conditionEvaluators.TryGetValue(lowerToken, out Func<bool> evaluator))
                return;

            if (evaluateValue)
                result = evaluator();
        }
        private static string NormalizeExpression(string expression)
        {
            string resolved = ResolveAliasOrSelf(expression);
            string[] rawParts = resolved.Split('+');
            var parts = new List<string>(rawParts.Length);
            for (int i = 0; i < rawParts.Length; i++)
            {
                string trimmed = rawParts[i].Trim();
                if (!string.IsNullOrEmpty(trimmed))
                    parts.Add(trimmed);
            }
            return string.Join(" + ", parts);
        }
        private static void RebuildAnchorIndex()
        {
            compositesByAnchorEvent.Clear();
            for (int i = 0; i < allComposites.Count; i++)
            {
                CompositeTriggerEntry entry = allComposites[i];
                if (!compositesByAnchorEvent.TryGetValue(entry.AnchorEvent, out List<CompositeTriggerEntry> list))
                {
                    list = new List<CompositeTriggerEntry>();
                    compositesByAnchorEvent[entry.AnchorEvent] = list;
                }
                list.Add(entry);
            }
        }
    }
}