using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Central event-bus <see cref="MonoBehaviour"/> that hosts gameplay event hook lifecycles,
    /// manages custom and vanilla skill trigger registration via <see cref="SkillTriggerBindingIndex"/>
    /// and <see cref="CompositeEventEvaluator"/>, and dispatches skill advancement tallies when events fire.
    /// </summary>
    public class SkillEventTriggerSystem : MonoBehaviour
    {
        private static SkillEventTriggerSystem instance;

        /// <summary>
        /// Gets a value indicating whether any pacification event trigger is currently registered.
        /// </summary>
        public static bool HasAnyPacifyTriggers => SkillTriggerBindingIndex.HasAnyPacifyTriggers;

        /// <summary>
        /// Attaches <see cref="SkillEventTriggerSystem"/> to <paramref name="host"/> and registers all core event hooks.
        /// </summary>
        /// <param name="host">The persistent mod host <see cref="GameObject"/>.</param>
        public static void Initialize(GameObject host)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.Initialize: enter (alreadyInitialized={instance != null}, hasHost={host != null}).");

            if (instance != null || host == null)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("SkillEventTriggerSystem.Initialize: early exit (already initialized or null host).");
                return;
            }

            instance = host.AddComponent<SkillEventTriggerSystem>();
            RegisterCoreHooks();

            if (CustomSkillFrameworkMod.VerboseLogging)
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

        /// <summary>
        /// Registers a trigger binding that awards tallies to a custom skill when <paramref name="eventKey"/> fires.
        /// </summary>
        /// <param name="skillId">The target custom skill identifier.</param>
        /// <param name="eventKey">The event key or compound expression to listen for.</param>
        /// <param name="flatAmount">Base flat tally amount awarded per trigger.</param>
        /// <param name="multiplier">Optional multiplier scaled by the event's raw numeric value.</param>
        /// <returns><c>true</c> if the binding was valid and registered; otherwise <c>false</c>.</returns>
        public static bool RegisterTrigger(string skillId, string eventKey, short flatAmount = 1, float multiplier = 0.0f)
        {
            return RegisterTrigger(new SkillTriggerBinding
            {
                SkillId = skillId,
                VanillaSkill = DFCareer.Skills.None,
                EventKey = eventKey,
                FlatAmount = flatAmount,
                Multiplier = multiplier
            });
        }

        /// <summary>
        /// Registers or updates a declarative <see cref="SkillTriggerBinding"/> (direct or composite).
        /// </summary>
        /// <param name="binding">The trigger binding definition to register.</param>
        /// <returns><c>true</c> if the binding was valid and registered; otherwise <c>false</c>.</returns>
        public static bool RegisterTrigger(SkillTriggerBinding binding)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.RegisterTrigger: enter (EventKey='{binding?.EventKey ?? "null"}', SkillId='{binding?.SkillId ?? "null"}', VanillaSkill={binding?.VanillaSkill ?? DFCareer.Skills.None}).");

            if (!SkillTriggerBindingIndex.ValidateBinding(binding))
                return false;

            if (CompositeEventEvaluator.IsCompositeExpression(binding.EventKey))
            {
                bool compOk = CompositeEventEvaluator.RegisterCompositeBinding(binding);
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.RegisterTrigger: exit (delegated composite, result={compOk}).");
                return compOk;
            }

            SkillTriggerBindingIndex.RegisterDirectBinding(binding, out bool alreadyExisted);

            if (CustomSkillFrameworkMod.VerboseLogging)
            {
                string targetLabel = binding.IsVanillaBinding ? $"VanillaSkill={binding.VanillaSkill}" : $"SkillId='{binding.SkillId}'";
                CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.RegisterTrigger: exit ({(alreadyExisted ? "updated" : "registered")} EventKey='{binding.EventKey}' -> {targetLabel}, Flat={binding.FlatAmount}, Mult={binding.Multiplier}, result=true).");
            }
            return true;
        }

        /// <summary>
        /// Registers a trigger binding that awards tallies to a vanilla Daggerfall skill when <paramref name="eventKey"/> fires.
        /// </summary>
        /// <param name="vanillaSkill">The target vanilla <see cref="DFCareer.Skills"/> entry.</param>
        /// <param name="eventKey">The event key or compound expression to listen for.</param>
        /// <param name="flatAmount">Base flat tally amount awarded per trigger.</param>
        /// <param name="multiplier">Optional multiplier scaled by the event's raw numeric value.</param>
        /// <returns><c>true</c> if the binding was valid and registered; otherwise <c>false</c>.</returns>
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

        /// <summary>
        /// Unregisters a direct or composite trigger binding for a custom skill on <paramref name="eventKey"/>.
        /// </summary>
        public static bool UnregisterTrigger(string skillId, string eventKey)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.UnregisterTrigger: enter (SkillId='{skillId ?? "null"}', EventKey='{eventKey ?? "null"}').");

            if (string.IsNullOrWhiteSpace(skillId) || string.IsNullOrWhiteSpace(eventKey))
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("SkillEventTriggerSystem.UnregisterTrigger: early exit (empty SkillId or EventKey).");
                return false;
            }

            if (CompositeEventEvaluator.IsCompositeExpression(eventKey))
            {
                bool compRemoved = CompositeEventEvaluator.UnregisterCompositeBinding(skillId, eventKey);
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.UnregisterTrigger: exit (delegated composite, removed={compRemoved}).");
                return compRemoved;
            }

            bool removed = SkillTriggerBindingIndex.UnregisterCustomBinding(skillId, eventKey);
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.UnregisterTrigger: exit (EventKey='{eventKey}', SkillId='{skillId}', removed={removed}).");
            return removed;
        }

        /// <summary>
        /// Removes all direct and composite trigger bindings associated with <paramref name="skillId"/>.
        /// </summary>
        public static int UnregisterAllTriggersForSkill(string skillId)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.UnregisterAllTriggersForSkill: enter (SkillId='{skillId ?? "null"}').");

            if (string.IsNullOrWhiteSpace(skillId))
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("SkillEventTriggerSystem.UnregisterAllTriggersForSkill: early exit (empty SkillId).");
                return 0;
            }

            int totalRemoved = 0;
            List<string> keysCopy = SkillTriggerBindingIndex.GetCustomSkillEventKeysSnapshot(skillId);
            if (keysCopy != null)
            {
                for (int i = 0; i < keysCopy.Count; i++)
                {
                    if (UnregisterTrigger(skillId, keysCopy[i]))
                        totalRemoved++;
                }
            }

            totalRemoved += CompositeEventEvaluator.UnregisterAllCompositesForSkill(skillId);
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.UnregisterAllTriggersForSkill: exit (SkillId='{skillId}', totalRemoved={totalRemoved}).");
            return totalRemoved;
        }

        /// <summary>
        /// Unregisters a direct or composite trigger binding for a vanilla skill on <paramref name="eventKey"/>.
        /// </summary>
        public static bool UnregisterVanillaTrigger(DFCareer.Skills vanillaSkill, string eventKey)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.UnregisterVanillaTrigger: enter (VanillaSkill={vanillaSkill}, EventKey='{eventKey ?? "null"}').");

            if (vanillaSkill == DFCareer.Skills.None || vanillaSkill == DFCareer.Skills.Count || string.IsNullOrWhiteSpace(eventKey))
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("SkillEventTriggerSystem.UnregisterVanillaTrigger: early exit (invalid VanillaSkill or empty EventKey).");
                return false;
            }

            if (CompositeEventEvaluator.IsCompositeExpression(eventKey))
            {
                bool compRemoved = CompositeEventEvaluator.UnregisterVanillaCompositeBinding(vanillaSkill, eventKey);
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.UnregisterVanillaTrigger: exit (delegated composite, removed={compRemoved}).");
                return compRemoved;
            }

            bool removed = SkillTriggerBindingIndex.UnregisterVanillaBinding(vanillaSkill, eventKey);
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.UnregisterVanillaTrigger: exit (EventKey='{eventKey}', VanillaSkill={vanillaSkill}, removed={removed}).");
            return removed;
        }

        /// <summary>
        /// Removes all direct and composite trigger bindings associated with <paramref name="vanillaSkill"/>.
        /// </summary>
        public static int UnregisterAllTriggersForVanillaSkill(DFCareer.Skills vanillaSkill)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.UnregisterAllTriggersForVanillaSkill: enter (VanillaSkill={vanillaSkill}).");

            if (vanillaSkill == DFCareer.Skills.None || vanillaSkill == DFCareer.Skills.Count)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("SkillEventTriggerSystem.UnregisterAllTriggersForVanillaSkill: early exit (invalid VanillaSkill).");
                return 0;
            }

            int totalRemoved = 0;
            List<string> keysCopy = SkillTriggerBindingIndex.GetVanillaSkillEventKeysSnapshot(vanillaSkill);
            if (keysCopy != null)
            {
                for (int i = 0; i < keysCopy.Count; i++)
                {
                    if (UnregisterVanillaTrigger(vanillaSkill, keysCopy[i]))
                        totalRemoved++;
                }
            }

            totalRemoved += CompositeEventEvaluator.UnregisterAllCompositesForVanillaSkill(vanillaSkill);
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.UnregisterAllTriggersForVanillaSkill: exit (VanillaSkill={vanillaSkill}, totalRemoved={totalRemoved}).");
            return totalRemoved;
        }

        /// <summary>
        /// Parses a ModMessage payload dictionary into a <see cref="SkillTriggerBinding"/> and registers it.
        /// </summary>
        public static bool RegisterTriggerFromDictionary(Dictionary<string, object> dict)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.RegisterTriggerFromDictionary: enter (keys={dict?.Count ?? 0}).");

            if (dict == null)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("SkillEventTriggerSystem.RegisterTriggerFromDictionary: early exit (null dictionary).");
                return false;
            }

            string eventKey = ModPayloadMapper.GetString(dict, ModPayloadKeys.EVENT_KEY, null);
            if (string.IsNullOrWhiteSpace(eventKey))
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("SkillEventTriggerSystem.RegisterTriggerFromDictionary: early exit (missing or empty 'EventKey').");
                return false;
            }

            DFCareer.Skills vanillaSkill = dict.TryGetValue(ModPayloadKeys.VANILLA_SKILL, out object vanillaSkillObj)
                ? ParseVanillaSkillObject(vanillaSkillObj)
                : DFCareer.Skills.None;
            string skillId = ModPayloadMapper.GetString(dict, ModPayloadKeys.SKILL_ID, null);
            if (vanillaSkill == DFCareer.Skills.None && string.IsNullOrWhiteSpace(skillId))
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.RegisterTriggerFromDictionary: early exit (missing valid SkillId or VanillaSkill for EventKey='{eventKey}').");
                return false;
            }

            var binding = new SkillTriggerBinding();
            DefinitionFieldMapper<SkillTriggerBinding>.ApplyFromDictionary(binding, dict, isPartialUpdate: false);
            binding.SkillId = skillId;
            binding.VanillaSkill = vanillaSkill;
            binding.EventKey = eventKey;

            bool result = RegisterTrigger(binding);
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.RegisterTriggerFromDictionary: exit (EventKey='{eventKey}', result={result}).");
            return result;
        }
        internal static DFCareer.Skills ParseVanillaSkillObject(object vanillaSkillObj)
        {
            return SkillTriggerBindingIndex.ParseVanillaSkillObject(vanillaSkillObj);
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
        /// <summary>
        /// Fires a gameplay event key, evaluating hidden-skill unlock progress and awarding tallies
        /// to all matching direct and composite trigger listeners.
        /// </summary>
        /// <param name="eventKey">The event key to dispatch.</param>
        /// <param name="rawEventValue">Optional numeric magnitude passed to multiplier-based bindings.</param>
        public static void FireEvent(string eventKey, short rawEventValue = 1)
        {
            if (string.IsNullOrWhiteSpace(eventKey))
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("SkillEventTriggerSystem.FireEvent: early exit (null or whitespace eventKey).");
                return;
            }

            SkillUnlockManager.HandleUnlockEventFired(eventKey);

            bool hasDirect = SkillTriggerBindingIndex.TryGetDirectBindings(eventKey, out List<SkillTriggerBinding> list);
            bool hasComposite = CompositeEventEvaluator.HasCompositeListenersForEvent(eventKey);
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SkillEventTriggerSystem.FireEvent: '{eventKey}' (rawValue={rawEventValue}, direct={hasDirect}, composite={hasComposite}).");
            if (!hasDirect && !hasComposite)
                return;
            if (hasDirect)
            {
                for (int i = 0; i < list.Count; i++)
                    ApplyTriggerBinding(list[i], rawEventValue);
            }
            if (hasComposite)
                CompositeEventEvaluator.EvaluateCompositesForEvent(eventKey, rawEventValue);
        }
    }
}