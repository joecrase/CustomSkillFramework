using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;

namespace CustomSkillFramework
{
    /// <summary>
    /// Stores, validates, and indexes direct <see cref="SkillTriggerBinding"/> entries by event key
    /// and target skill, tracks active pacify listener counts, and parses vanilla skill identifiers.
    /// </summary>
    internal static class SkillTriggerBindingIndex
    {
        private const string PACIFY_SUBSTRING = "Pacif";

        private static readonly Dictionary<string, List<SkillTriggerBinding>> bindingsByEvent =
            new Dictionary<string, List<SkillTriggerBinding>>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, HashSet<string>> eventKeysBySkill =
            new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<DFCareer.Skills, HashSet<string>> eventKeysByVanillaSkill =
            new Dictionary<DFCareer.Skills, HashSet<string>>();

        private static int activePacifyTriggerCount;

        /// <summary>
        /// Gets a value indicating whether at least one pacification event trigger is currently registered.
        /// </summary>
        internal static bool HasAnyPacifyTriggers => activePacifyTriggerCount > 0;

        /// <summary>
        /// Validates <paramref name="binding"/> before registration, logging a warning if it targets an unregistered custom skill.
        /// </summary>
        internal static bool ValidateBinding(SkillTriggerBinding binding)
        {
            if (binding == null || string.IsNullOrWhiteSpace(binding.EventKey))
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("SkillTriggerBindingIndex.ValidateBinding: early exit (null binding or empty EventKey).");
                return false;
            }

            if (binding.IsVanillaBinding)
                return true;

            if (string.IsNullOrWhiteSpace(binding.SkillId))
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("SkillTriggerBindingIndex.ValidateBinding: early exit (empty SkillId).");
                return false;
            }

            if (!CustomSkillRegistry.Definitions.ContainsKey(binding.SkillId))
            {
                Debug.LogWarning($"[CustomSkillFramework] Attempted to bind event '{binding.EventKey}' to unregistered skill '{binding.SkillId}'.");
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"SkillTriggerBindingIndex.ValidateBinding: early exit (unregistered SkillId '{binding.SkillId}').");
                return false;
            }

            return true;
        }

        /// <summary>
        /// Indexes a non-composite <see cref="SkillTriggerBinding"/>, replacing any prior binding on the same event for that skill.
        /// </summary>
        internal static void RegisterDirectBinding(SkillTriggerBinding binding, out bool alreadyExisted)
        {
            if (!bindingsByEvent.TryGetValue(binding.EventKey, out List<SkillTriggerBinding> list))
            {
                list = new List<SkillTriggerBinding>();
                bindingsByEvent[binding.EventKey] = list;
            }

            alreadyExisted = ReplaceExistingSkillBinding(list, binding);
            IndexEventKeyForSkill(binding);

            if (!alreadyExisted && IsPacifyEventKey(binding.EventKey))
                activePacifyTriggerCount++;
        }

        /// <summary>
        /// Removes a direct trigger binding for a custom skill on <paramref name="eventKey"/>.
        /// </summary>
        internal static bool UnregisterCustomBinding(string skillId, string eventKey)
        {
            bool removed = RemoveFromEventList(
                eventKey,
                b => !b.IsVanillaBinding && string.Equals(b.SkillId, skillId, StringComparison.OrdinalIgnoreCase));

            if (eventKeysBySkill.TryGetValue(skillId, out HashSet<string> skillEvents))
            {
                skillEvents.Remove(eventKey);
                if (skillEvents.Count == 0)
                    eventKeysBySkill.Remove(skillId);
            }

            return removed;
        }

        /// <summary>
        /// Removes a direct trigger binding for a vanilla skill on <paramref name="eventKey"/>.
        /// </summary>
        internal static bool UnregisterVanillaBinding(DFCareer.Skills vanillaSkill, string eventKey)
        {
            bool removed = RemoveFromEventList(
                eventKey,
                b => b.IsVanillaBinding && b.VanillaSkill == vanillaSkill);

            if (eventKeysByVanillaSkill.TryGetValue(vanillaSkill, out HashSet<string> vanillaEvents))
            {
                vanillaEvents.Remove(eventKey);
                if (vanillaEvents.Count == 0)
                    eventKeysByVanillaSkill.Remove(vanillaSkill);
            }

            return removed;
        }

        /// <summary>
        /// Returns a snapshot of direct event keys bound to <paramref name="skillId"/>, or <see langword="null"/> if none exist.
        /// </summary>
        internal static List<string> GetCustomSkillEventKeysSnapshot(string skillId)
        {
            return eventKeysBySkill.TryGetValue(skillId, out HashSet<string> skillEvents)
                ? new List<string>(skillEvents)
                : null;
        }

        /// <summary>
        /// Returns a snapshot of direct event keys bound to <paramref name="vanillaSkill"/>, or <see langword="null"/> if none exist.
        /// </summary>
        internal static List<string> GetVanillaSkillEventKeysSnapshot(DFCareer.Skills vanillaSkill)
        {
            return eventKeysByVanillaSkill.TryGetValue(vanillaSkill, out HashSet<string> vanillaEvents)
                ? new List<string>(vanillaEvents)
                : null;
        }

        /// <summary>
        /// Looks up the list of direct <see cref="SkillTriggerBinding"/> entries subscribed to <paramref name="eventKey"/>.
        /// </summary>
        internal static bool TryGetDirectBindings(string eventKey, out List<SkillTriggerBinding> bindings)
        {
            return bindingsByEvent.TryGetValue(eventKey, out bindings) && bindings != null && bindings.Count > 0;
        }

        /// <summary>
        /// Parses a <see cref="DFCareer.Skills"/> value from an enum instance, skill name string, or numeric enum code.
        /// </summary>
        internal static DFCareer.Skills ParseVanillaSkillObject(object vanillaSkillObj)
        {
            if (vanillaSkillObj == null)
                return DFCareer.Skills.None;
            if (vanillaSkillObj is DFCareer.Skills enumSkill)
                return enumSkill;
            if (vanillaSkillObj is string skillStr)
                return ParseVanillaSkillString(skillStr);

            try
            {
                int intVal = Convert.ToInt32(vanillaSkillObj);
                if (Enum.IsDefined(typeof(DFCareer.Skills), intVal))
                    return (DFCareer.Skills)intVal;
            }
            catch (Exception ex)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"SkillTriggerBindingIndex.ParseVanillaSkillObject: invalid numeric skill '{vanillaSkillObj}' ({ex.Message}).");
            }

            return DFCareer.Skills.None;
        }

        private static DFCareer.Skills ParseVanillaSkillString(string skillStr)
        {
            if (string.IsNullOrWhiteSpace(skillStr))
                return DFCareer.Skills.None;

            string trimmed = skillStr.Trim();
            if (Enum.TryParse(trimmed, true, out DFCareer.Skills parsed))
                return parsed;

            string compact = trimmed.Replace(" ", string.Empty);
            return Enum.TryParse(compact, true, out DFCareer.Skills parsedCompact)
                ? parsedCompact
                : DFCareer.Skills.None;
        }

        private static bool ReplaceExistingSkillBinding(List<SkillTriggerBinding> list, SkillTriggerBinding binding)
        {
            int removedCount = binding.IsVanillaBinding
                ? list.RemoveAll(b => b.IsVanillaBinding && b.VanillaSkill == binding.VanillaSkill)
                : list.RemoveAll(b => !b.IsVanillaBinding && string.Equals(b.SkillId, binding.SkillId, StringComparison.OrdinalIgnoreCase));

            list.Add(binding);
            return removedCount > 0;
        }

        private static void IndexEventKeyForSkill(SkillTriggerBinding binding)
        {
            if (binding.IsVanillaBinding)
            {
                if (!eventKeysByVanillaSkill.TryGetValue(binding.VanillaSkill, out HashSet<string> vanillaEvents))
                {
                    vanillaEvents = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    eventKeysByVanillaSkill[binding.VanillaSkill] = vanillaEvents;
                }
                vanillaEvents.Add(binding.EventKey);
            }
            else
            {
                if (!eventKeysBySkill.TryGetValue(binding.SkillId, out HashSet<string> skillEvents))
                {
                    skillEvents = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    eventKeysBySkill[binding.SkillId] = skillEvents;
                }
                skillEvents.Add(binding.EventKey);
            }
        }

        private static bool RemoveFromEventList(string eventKey, Predicate<SkillTriggerBinding> match)
        {
            if (!bindingsByEvent.TryGetValue(eventKey, out List<SkillTriggerBinding> list))
                return false;

            int count = list.RemoveAll(match);
            if (count > 0 && IsPacifyEventKey(eventKey))
                activePacifyTriggerCount = Mathf.Max(0, activePacifyTriggerCount - count);
            if (list.Count == 0)
                bindingsByEvent.Remove(eventKey);
            return count > 0;
        }
        private static bool IsPacifyEventKey(string eventKey)
        {
            return !string.IsNullOrEmpty(eventKey) &&
            eventKey.IndexOf(PACIFY_SUBSTRING, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}