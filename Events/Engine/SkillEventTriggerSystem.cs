using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    [Serializable]
    public class SkillTriggerBinding
    {
        [DefinitionField]
        public string SkillId;

        [DefinitionField]
        public DFCareer.Skills VanillaSkill = DFCareer.Skills.None;

        [DefinitionField]
        public string EventKey;

        [DefinitionField]
        public short FlatAmount = 1;

        [DefinitionField]
        public float Multiplier = 0.0f;

        public bool IsVanillaBinding =>
            VanillaSkill != DFCareer.Skills.None && VanillaSkill != DFCareer.Skills.Count;
    }

    public class SkillEventTriggerSystem : MonoBehaviour
    {
        private static readonly Dictionary<string, List<SkillTriggerBinding>> bindingsByEvent =
            new Dictionary<string, List<SkillTriggerBinding>>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, HashSet<string>> eventKeysBySkill =
            new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<DFCareer.Skills, HashSet<string>> eventKeysByVanillaSkill =
            new Dictionary<DFCareer.Skills, HashSet<string>>();

        private static SkillEventTriggerSystem instance;
        private static int activePacifyTriggerCount = 0;

        public static bool HasAnyPacifyTriggers => activePacifyTriggerCount > 0;

        public static void Initialize(GameObject host)
        {
            CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.Initialize: enter (alreadyInitialized={instance != null}, hasHost={host != null}).");
            if (instance != null || host == null)
            {
                CustomSkillFrameworkMod.LogTrace("SkillEventTriggerSystem.Initialize: early exit (already initialized or null host).");
                return;
            }

            instance = host.AddComponent<SkillEventTriggerSystem>();
            RegisterCoreHooks();
            CustomSkillFrameworkMod.LogTrace("SkillEventTriggerSystem.Initialize: exit (initialized=true).");
        }


        private static void RegisterCoreHooks()
        {
            CombatAndEnemyEventTracker.RegisterAll();
            PlayerActivityAndVitalsTicker.RegisterAll();
            ProgressionAndInventoryTicker.RegisterAll();
            WorldAndEconomyEventHooks.RegisterAll();
            UiWindowEventHooks.RegisterAll();
            QuestEventHooks.RegisterAll();
        }

        private void OnDestroy()
        {
            CombatAndEnemyEventTracker.UnregisterAll();
            WorldAndEconomyEventHooks.UnregisterAll();
            UiWindowEventHooks.UnregisterAll();
            QuestEventHooks.UnregisterAll();
        }

        private void Update()
        {
            PlayerActivityAndVitalsTicker.TickUpdate();
            CombatAndEnemyEventTracker.TickUpdate();
        }

        private void FixedUpdate()
        {
            ProgressionAndInventoryTicker.TickFixedUpdate();
        }

        public static bool RegisterTrigger(string skillId, string eventKey, short flatAmount = 1, float multiplier = 0.0f)
        {
            return RegisterTrigger(new SkillTriggerBinding
            {
                SkillId = skillId,
                EventKey = eventKey,
                FlatAmount = flatAmount,
                Multiplier = multiplier
            });
        }

        public static bool RegisterVanillaTrigger(DFCareer.Skills vanillaSkill, string eventKey, short flatAmount = 1, float multiplier = 0.0f)
        {
            return RegisterTrigger(new SkillTriggerBinding
            {
                VanillaSkill = vanillaSkill,
                EventKey = eventKey,
                FlatAmount = flatAmount,
                Multiplier = multiplier
            });
        }

        public static bool RegisterTrigger(SkillTriggerBinding binding)
        {
            CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.RegisterTrigger: enter (EventKey='{binding?.EventKey ?? "null"}', SkillId='{binding?.SkillId ?? "null"}', VanillaSkill={binding?.VanillaSkill ?? DFCareer.Skills.None}).");

            if (binding == null || string.IsNullOrWhiteSpace(binding.EventKey))
            {
                CustomSkillFrameworkMod.LogTrace("SkillEventTriggerSystem.RegisterTrigger: early exit (null binding or empty EventKey).");
                return false;
            }

            bool isVanilla = binding.IsVanillaBinding;
            if (!isVanilla)
            {
                if (string.IsNullOrWhiteSpace(binding.SkillId))
                {
                    CustomSkillFrameworkMod.LogTrace("SkillEventTriggerSystem.RegisterTrigger: early exit (empty SkillId).");
                    return false;
                }

                if (!CustomSkillRegistry.Definitions.ContainsKey(binding.SkillId))
                {
                    Debug.LogWarning($"[CustomSkillFramework] Attempted to bind event '{binding.EventKey}' to unregistered skill '{binding.SkillId}'.");
                    CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.RegisterTrigger: early exit (unregistered SkillId '{binding.SkillId}').");
                    return false;
                }
            }

            if (CompositeEventEvaluator.IsCompositeExpression(binding.EventKey))
            {
                bool compOk = CompositeEventEvaluator.RegisterCompositeBinding(binding);
                CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.RegisterTrigger: exit (delegated composite, result={compOk}).");
                return compOk;
            }

            if (!bindingsByEvent.TryGetValue(binding.EventKey, out List<SkillTriggerBinding> list))
            {
                list = new List<SkillTriggerBinding>();
                bindingsByEvent[binding.EventKey] = list;
            }

            bool alreadyExisted = false;
            if (isVanilla)
            {
                alreadyExisted = list.RemoveAll(b => b.IsVanillaBinding && b.VanillaSkill == binding.VanillaSkill) > 0;
            }
            else
            {
                alreadyExisted = list.RemoveAll(b => !b.IsVanillaBinding && string.Equals(b.SkillId, binding.SkillId, StringComparison.OrdinalIgnoreCase)) > 0;
            }

            list.Add(binding);

            if (isVanilla)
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

            if (!alreadyExisted && IsPacifyEventKey(binding.EventKey))
                activePacifyTriggerCount++;

            string targetLabel = isVanilla ? $"VanillaSkill={binding.VanillaSkill}" : $"SkillId='{binding.SkillId}'";
            CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.RegisterTrigger: exit ({(alreadyExisted ? "updated" : "registered")} EventKey='{binding.EventKey}' -> {targetLabel}, Flat={binding.FlatAmount}, Mult={binding.Multiplier}, result=true).");

            return true;
        }


        public static bool UnregisterTrigger(string skillId, string eventKey)
        {
            CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.UnregisterTrigger: enter (SkillId='{skillId ?? "null"}', EventKey='{eventKey ?? "null"}').");

            if (string.IsNullOrWhiteSpace(skillId) || string.IsNullOrWhiteSpace(eventKey))
            {
                CustomSkillFrameworkMod.LogTrace("SkillEventTriggerSystem.UnregisterTrigger: early exit (empty SkillId or EventKey).");
                return false;
            }

            if (CompositeEventEvaluator.IsCompositeExpression(eventKey))
            {
                bool compRemoved = CompositeEventEvaluator.UnregisterCompositeBinding(skillId, eventKey);
                CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.UnregisterTrigger: exit (delegated composite, removed={compRemoved}).");
                return compRemoved;
            }

            bool removed = false;
            if (bindingsByEvent.TryGetValue(eventKey, out List<SkillTriggerBinding> list))
            {
                int count = list.RemoveAll(b => !b.IsVanillaBinding && string.Equals(b.SkillId, skillId, StringComparison.OrdinalIgnoreCase));
                if (count > 0)
                {
                    removed = true;
                    if (IsPacifyEventKey(eventKey))
                        activePacifyTriggerCount = Mathf.Max(0, activePacifyTriggerCount - count);
                }

                if (list.Count == 0)
                    bindingsByEvent.Remove(eventKey);
            }

            if (eventKeysBySkill.TryGetValue(skillId, out HashSet<string> skillEvents))
            {
                skillEvents.Remove(eventKey);
                if (skillEvents.Count == 0)
                    eventKeysBySkill.Remove(skillId);
            }

            CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.UnregisterTrigger: exit (EventKey='{eventKey}', SkillId='{skillId}', removed={removed}).");
            return removed;
        }

        public static int UnregisterAllTriggersForSkill(string skillId)
        {
            CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.UnregisterAllTriggersForSkill: enter (SkillId='{skillId ?? "null"}').");

            if (string.IsNullOrWhiteSpace(skillId))
            {
                CustomSkillFrameworkMod.LogTrace("SkillEventTriggerSystem.UnregisterAllTriggersForSkill: early exit (empty SkillId).");
                return 0;
            }

            int totalRemoved = 0;

            if (eventKeysBySkill.TryGetValue(skillId, out HashSet<string> skillEvents))
            {
                var keysCopy = new List<string>(skillEvents);
                for (int i = 0; i < keysCopy.Count; i++)
                {
                    if (UnregisterTrigger(skillId, keysCopy[i]))
                        totalRemoved++;
                }
            }

            totalRemoved += CompositeEventEvaluator.UnregisterAllCompositesForSkill(skillId);

            CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.UnregisterAllTriggersForSkill: exit (SkillId='{skillId}', totalRemoved={totalRemoved}).");
            return totalRemoved;
        }


        public static bool UnregisterVanillaTrigger(DFCareer.Skills vanillaSkill, string eventKey)
        {
            CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.UnregisterVanillaTrigger: enter (VanillaSkill={vanillaSkill}, EventKey='{eventKey ?? "null"}').");

            if (vanillaSkill == DFCareer.Skills.None || vanillaSkill == DFCareer.Skills.Count || string.IsNullOrWhiteSpace(eventKey))
            {
                CustomSkillFrameworkMod.LogTrace("SkillEventTriggerSystem.UnregisterVanillaTrigger: early exit (invalid VanillaSkill or empty EventKey).");
                return false;
            }

            if (CompositeEventEvaluator.IsCompositeExpression(eventKey))
            {
                bool compRemoved = CompositeEventEvaluator.UnregisterVanillaCompositeBinding(vanillaSkill, eventKey);
                CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.UnregisterVanillaTrigger: exit (delegated composite, removed={compRemoved}).");
                return compRemoved;
            }

            bool removed = false;
            if (bindingsByEvent.TryGetValue(eventKey, out List<SkillTriggerBinding> list))
            {
                int count = list.RemoveAll(b => b.IsVanillaBinding && b.VanillaSkill == vanillaSkill);
                if (count > 0)
                {
                    removed = true;
                    if (IsPacifyEventKey(eventKey))
                        activePacifyTriggerCount = Mathf.Max(0, activePacifyTriggerCount - count);
                }
                if (list.Count == 0)
                    bindingsByEvent.Remove(eventKey);
            }
            if (eventKeysByVanillaSkill.TryGetValue(vanillaSkill, out HashSet<string> vanillaEvents))
            {
                vanillaEvents.Remove(eventKey);
                if (vanillaEvents.Count == 0)
                    eventKeysByVanillaSkill.Remove(vanillaSkill);
            }
            CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.UnregisterVanillaTrigger: exit (EventKey='{eventKey}', VanillaSkill={vanillaSkill}, removed={removed}).");
            return removed;
        }
        public static int UnregisterAllTriggersForVanillaSkill(DFCareer.Skills vanillaSkill)
        {
            CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.UnregisterAllTriggersForVanillaSkill: enter (VanillaSkill={vanillaSkill}).");

            if (vanillaSkill == DFCareer.Skills.None || vanillaSkill == DFCareer.Skills.Count)
            {
                CustomSkillFrameworkMod.LogTrace("SkillEventTriggerSystem.UnregisterAllTriggersForVanillaSkill: early exit (invalid VanillaSkill).");
                return 0;
            }

            int totalRemoved = 0;
            if (eventKeysByVanillaSkill.TryGetValue(vanillaSkill, out HashSet<string> vanillaEvents))
            {
                var keysCopy = new List<string>(vanillaEvents);
                for (int i = 0; i < keysCopy.Count; i++)
                {
                    if (UnregisterVanillaTrigger(vanillaSkill, keysCopy[i]))
                        totalRemoved++;
                }
            }
            totalRemoved += CompositeEventEvaluator.UnregisterAllCompositesForVanillaSkill(vanillaSkill);
            CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.UnregisterAllTriggersForVanillaSkill: exit (VanillaSkill={vanillaSkill}, totalRemoved={totalRemoved}).");
            return totalRemoved;
        }

        private static bool IsPacifyEventKey(string eventKey)
        {
            return !string.IsNullOrEmpty(eventKey) &&
            eventKey.IndexOf("Pacif", StringComparison.OrdinalIgnoreCase) >= 0;
        }
        public static bool RegisterTriggerFromDictionary(Dictionary<string, object> dict)
        {
            CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.RegisterTriggerFromDictionary: enter (keys={dict?.Count ?? 0}).");
            if (dict == null)
            {
                CustomSkillFrameworkMod.LogTrace("SkillEventTriggerSystem.RegisterTriggerFromDictionary: early exit (null dictionary).");
                return false;
            }
            string eventKey = ModPayloadMapper.GetString(dict, ModPayloadKeys.EVENT_KEY, null);
            if (string.IsNullOrWhiteSpace(eventKey))
            {
                CustomSkillFrameworkMod.LogTrace("SkillEventTriggerSystem.RegisterTriggerFromDictionary: early exit (missing or empty 'EventKey').");
                return false;
            }
            DFCareer.Skills vanillaSkill = dict.TryGetValue(ModPayloadKeys.VANILLA_SKILL, out object vanillaSkillObj)
            ? ParseVanillaSkillObject(vanillaSkillObj)
            : DFCareer.Skills.None;
            string skillId = ModPayloadMapper.GetString(dict, ModPayloadKeys.SKILL_ID, null);
            if (vanillaSkill == DFCareer.Skills.None && string.IsNullOrWhiteSpace(skillId))
            {
                CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.RegisterTriggerFromDictionary: early exit (missing valid SkillId or VanillaSkill for EventKey='{eventKey}').");
                return false;
            }
            var binding = new SkillTriggerBinding();
            DefinitionFieldMapper<SkillTriggerBinding>.ApplyFromDictionary(binding, dict, isPartialUpdate: false);
            binding.SkillId = skillId;
            binding.VanillaSkill = vanillaSkill;
            binding.EventKey = eventKey;
            bool result = RegisterTrigger(binding);
            CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.RegisterTriggerFromDictionary: exit (EventKey='{eventKey}', result={result}).");
            return result;
        }

        internal static DFCareer.Skills ParseVanillaSkillObject(object vanillaSkillObj)
        {
            if (vanillaSkillObj == null)
                return DFCareer.Skills.None;
            if (vanillaSkillObj is DFCareer.Skills enumSkill)
                return enumSkill;
            if (vanillaSkillObj is string skillStr && !string.IsNullOrWhiteSpace(skillStr))
            {
                string trimmed = skillStr.Trim();
                if (Enum.TryParse(trimmed, true, out DFCareer.Skills parsed))
                    return parsed;
                string compact = trimmed.Replace(" ", string.Empty);
                if (Enum.TryParse(compact, true, out DFCareer.Skills parsedCompact))
                    return parsedCompact;
                return DFCareer.Skills.None;
            }
            try
            {
                int intVal = Convert.ToInt32(vanillaSkillObj);
                if (Enum.IsDefined(typeof(DFCareer.Skills), intVal))
                    return (DFCareer.Skills)intVal;
            }
            catch
            {
            }
            return DFCareer.Skills.None;
        }
        internal static void TallyVanillaSkill(DFCareer.Skills skill, short amount)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.TallyVanillaSkill: enter (skill={skill}, amount={amount}).");

            if (skill == DFCareer.Skills.None || skill == DFCareer.Skills.Count || amount <= 0)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.TallyVanillaSkill: early exit (invalid skill={skill} or non-positive amount={amount}).");
                return;
            }
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("SkillEventTriggerSystem.TallyVanillaSkill: early exit (player is null).");
                return;
            }
            player.TallySkill(skill, amount);
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.TallyVanillaSkill: exit (skill={skill}, +{amount} uses, totalUses={player.SkillUses[(int)skill]}).");
        }


        internal static void ApplyTriggerBinding(SkillTriggerBinding binding, short rawEventValue)
        {
            if (binding == null)
                return;
            int scaled = binding.Multiplier > 0f
            ? Mathf.Max(1, Mathf.RoundToInt(rawEventValue * binding.Multiplier))
            : 0;
            short totalAward = (short)Mathf.Clamp(binding.FlatAmount + scaled, 0, short.MaxValue);
            if (totalAward <= 0)
                return;
            if (binding.IsVanillaBinding)
                TallyVanillaSkill(binding.VanillaSkill, totalAward);
            else
                CustomSkillRegistry.TallySkill(binding.SkillId, totalAward);
        }
        public static void FireEvent(string eventKey, short rawEventValue = 1)
        {
            if (string.IsNullOrWhiteSpace(eventKey))
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("SkillEventTriggerSystem.FireEvent: early exit (null or whitespace eventKey).");
                return;
            }

            SkillUnlockManager.HandleUnlockEventFired(eventKey);

            bool hasDirect = bindingsByEvent.TryGetValue(eventKey, out List<SkillTriggerBinding> list) && list.Count > 0;
            bool hasComposite = CompositeEventEvaluator.HasCompositeListenersForEvent(eventKey);

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.FireEvent: '{eventKey}' (rawValue={rawEventValue}, direct={hasDirect}, composite={hasComposite}).");

            if (!hasDirect && !hasComposite)
                return;

            if (hasDirect)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    ApplyTriggerBinding(list[i], rawEventValue);
                }
            }

            if (hasComposite)
            {
                CompositeEventEvaluator.EvaluateCompositesForEvent(eventKey, rawEventValue);
            }
        }

    }
}