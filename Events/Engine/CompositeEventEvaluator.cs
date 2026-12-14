using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    internal static class CompositeEventEvaluator
    {
        private struct ParsedCondition
        {
            public string LowerToken;
            public bool Negate;
        }

        private sealed class CompositeTriggerEntry
        {
            public SkillTriggerBinding Binding;
            public string NormalizedKey;
            public string AnchorEvent;
            public List<ParsedCondition> Conditions = new List<ParsedCondition>();
        }

        private static ParsedCondition ParseCondition(string rawCondition)
        {
            if (string.IsNullOrWhiteSpace(rawCondition))
                return new ParsedCondition { LowerToken = string.Empty, Negate = false };

            bool negate = false;
            string token = rawCondition.Trim();
            if (token.StartsWith("!", StringComparison.Ordinal))
            {
                negate = true;
                token = token.Substring(1).Trim();
            }

            return new ParsedCondition
            {
                LowerToken = token.ToLowerInvariant(),
                Negate = negate
            };
        }

        private static readonly Dictionary<string, List<CompositeTriggerEntry>> compositesByAnchorEvent =
            new Dictionary<string, List<CompositeTriggerEntry>>(StringComparer.OrdinalIgnoreCase);

        private static readonly List<CompositeTriggerEntry> allComposites = new List<CompositeTriggerEntry>();

        public static bool IsCompositeExpression(string eventKey)
        {
            return !string.IsNullOrWhiteSpace(eventKey) && eventKey.IndexOf('+') >= 0;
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

            string[] rawParts = binding.EventKey.Split('+');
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

        internal static bool IsKnownConditionToken(string condition)
        {
            if (string.IsNullOrWhiteSpace(condition))
                return false;

            string token = condition.Trim();
            if (token.StartsWith("!", StringComparison.Ordinal))
                token = token.Substring(1).Trim();

            return TryEvaluateLowerConditionToken(token.ToLowerInvariant(), evaluateValue: false, out _);
        }

        internal static bool EvaluateSingleCondition(string condition)
        {
            if (string.IsNullOrWhiteSpace(condition))
                return true;

            ParsedCondition parsed = ParseCondition(condition);
            bool result = EvaluateLowerConditionToken(parsed.LowerToken);
            return parsed.Negate ? !result : result;
        }

        private static bool AreAllConditionsMet(List<ParsedCondition> conditions)
        {
            for (int i = 0; i < conditions.Count; i++)
            {
                ParsedCondition parsed = conditions[i];
                bool result = string.IsNullOrEmpty(parsed.LowerToken) || EvaluateLowerConditionToken(parsed.LowerToken);
                if (parsed.Negate)
                    result = !result;
                if (!result)
                    return false;
            }
            return true;
        }

        private static bool EvaluateLowerConditionToken(string lowerToken)
        {
            TryEvaluateLowerConditionToken(lowerToken, evaluateValue: true, out bool result);
            return result;
        }

        private static bool TryEvaluateLowerConditionToken(string lowerToken, bool evaluateValue, out bool result)
        {
            result = false;
            switch (lowerToken)
            {
                case "ismounted":
                case "mounted":
                    if (evaluateValue) result = CompositeContextHelper.IsMounted();
                    return true;
                case "isonship":
                case "onship":
                    if (evaluateValue) result = CompositeContextHelper.IsOnShip();
                    return true;
                case "isinwilderness":
                case "inwilderness":
                case "wilderness":
                    if (evaluateValue) result = CompositeContextHelper.IsInWilderness();
                    return true;
                case "isindungeon":
                case "indungeon":
                case "dungeon":
                    if (evaluateValue) result = CompositeContextHelper.IsInDungeon();
                    return true;
                case "isintown":
                case "intown":
                case "town":
                    if (evaluateValue) result = CompositeContextHelper.IsInTownExterior();
                    return true;
                case "isnight":
                case "night":
                    if (evaluateValue) result = CompositeContextHelper.IsNight();
                    return true;
                case "iswinter":
                case "winter":
                    if (evaluateValue) result = CompositeContextHelper.IsWinter();
                    return true;
                case "isfullmoon":
                case "fullmoon":
                    if (evaluateValue) result = CompositeContextHelper.IsFullMoon();
                    return true;
                case "isharshweather":
                case "harshweather":
                    if (evaluateValue) result = CompositeContextHelper.IsHarshWeather();
                    return true;
                case "isoffroad":
                case "offroad":
                    if (evaluateValue) result = CompositeContextHelper.IsOffRoad();
                    return true;
                case "isunderwater":
                case "underwater":
                    if (evaluateValue) result = CompositeContextHelper.IsUnderwater();
                    return true;
                case "iscrouching":
                case "crouching":
                case "sneaking":
                    if (evaluateValue) result = CompositeContextHelper.IsCrouching();
                    return true;
                case "islowhealth":
                case "lowhealth":
                    if (evaluateValue) result = CompositeContextHelper.IsLowHealth();
                    return true;
                case "isunarmored":
                case "unarmored":
                    if (evaluateValue) result = CompositeContextHelper.IsUnarmored();
                    return true;
                case "hasnolightsource":
                case "nolight":
                case "indarkness":
                    if (evaluateValue) result = CompositeContextHelper.HasNoLightSource();
                    return true;
                case "incombat":
                case "enemyalert":
                    if (evaluateValue) result = GameManager.Instance?.PlayerEntity?.EnemyAlertActive ?? false;
                    return true;
                default:
                    return false;
            }
        }
        private static string NormalizeExpression(string expression)
        {
            string[] rawParts = expression.Split('+');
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