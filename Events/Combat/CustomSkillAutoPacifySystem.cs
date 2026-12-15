using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Evaluates declarative <see cref="AutoPacifyRule"/> entries when enemies become newly hostile,
    /// rolling skill checks or probability curves, awarding success/failure tallies, and pacifying
    /// matching targets without requiring per-mod polling loops.
    /// </summary>
    public static class CustomSkillAutoPacifySystem
    {
        private static readonly Dictionary<string, AutoPacifyRule> rules =
            new Dictionary<string, AutoPacifyRule>(StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<int> evaluatedThisAlertCycle = new HashSet<int>();
        private static readonly Dictionary<string, object> reusableSkillCheckRequest =
            new Dictionary<string, object>(5)
            {
                { ModPayloadKeys.SKILL_ID, string.Empty },
                { ModPayloadKeys.DIFFICULTY, 0 },
                { ModPayloadKeys.TALLY_ON_SUCCESS, (short)0 },
                { ModPayloadKeys.TALLY_ON_FAIL, (short)0 },
                { ModPayloadKeys.INCLUDE_STATS, false }
            };
        private static bool isInitialized;

        /// <summary>
        /// Gets a value indicating whether at least one <see cref="AutoPacifyRule"/> is currently registered.
        /// </summary>
        public static bool HasRules => rules.Count > 0;

        /// <summary>
        /// Marks the auto-pacify subsystem as initialized.
        /// </summary>
        public static void Initialize()
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.Initialize: enter (alreadyInitialized={isInitialized}).");

            if (isInitialized)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("CustomSkillAutoPacifySystem.Initialize: early exit (already initialized).");
                return;
            }

            isInitialized = true;
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("CustomSkillAutoPacifySystem.Initialize: exit (initialized=true).");
        }

        /// <summary>
        /// Clears the per-alert-cycle set of evaluated enemy instance IDs so enemies can be
        /// re-evaluated on subsequent combat encounters.
        /// </summary>
        public static void ClearCycleCache()
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.ClearCycleCache: enter (cachedEnemies={evaluatedThisAlertCycle.Count}).");

            evaluatedThisAlertCycle.Clear();

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("CustomSkillAutoPacifySystem.ClearCycleCache: exit.");
        }

        /// <summary>
        /// Exports a shallow copy of all currently registered auto-pacify rules for test isolation.
        /// </summary>
        internal static Dictionary<string, AutoPacifyRule> ExportRulesSnapshot()
        {
            return new Dictionary<string, AutoPacifyRule>(rules, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Restores a previously exported auto-pacify rule snapshot and clears the alert-cycle cache.
        /// </summary>
        internal static void RestoreRulesSnapshot(Dictionary<string, AutoPacifyRule> snapshot)
        {
            rules.Clear();
            if (snapshot != null)
            {
                foreach (var kvp in snapshot)
                    rules[kvp.Key] = kvp.Value;
            }
            evaluatedThisAlertCycle.Clear();
        }

        /// <summary>
        /// Registers or replaces an <see cref="AutoPacifyRule"/> keyed by <see cref="AutoPacifyRule.RuleId"/>.
        /// </summary>
        /// <param name="rule">The auto-pacify rule definition to register.</param>
        /// <returns><c>true</c> if the rule was valid and registered; otherwise <c>false</c>.</returns>
        public static bool RegisterRule(AutoPacifyRule rule)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.RegisterRule: enter (RuleId='{rule?.RuleId ?? "null"}', SkillId='{rule?.SkillId ?? "null"}', VanillaSkill={rule?.VanillaSkill ?? DFCareer.Skills.None}).");

            if (rule == null || string.IsNullOrWhiteSpace(rule.RuleId))
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterAutoPacify rejected: rule is null or missing RuleId.");
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("CustomSkillAutoPacifySystem.RegisterRule: early exit (null rule or empty RuleId).");
                return false;
            }

            bool hasCustomSkill = !string.IsNullOrWhiteSpace(rule.SkillId);
            bool hasVanillaSkill = rule.VanillaSkill != DFCareer.Skills.None;
            if (!hasCustomSkill && !hasVanillaSkill)
            {
                Debug.LogWarning($"[CustomSkillFramework] RegisterAutoPacify '{rule.RuleId}' rejected: missing both SkillId and VanillaSkill.");
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.RegisterRule: early exit (RuleId='{rule.RuleId}' missing SkillId and VanillaSkill).");
                return false;
            }

            if (hasCustomSkill && !CustomSkillRegistry.Definitions.ContainsKey(rule.SkillId))
            {
                Debug.LogWarning($"[CustomSkillFramework] RegisterAutoPacify rule '{rule.RuleId}' references currently unregistered SkillId '{rule.SkillId}' (rule will stay inactive until skill is registered and unlocked).");
            }

            rules[rule.RuleId] = rule;
            if (CustomSkillFrameworkMod.VerboseLogging)
            {
                string skillLabel = hasCustomSkill ? rule.SkillId : $"Vanilla:{rule.VanillaSkill}";
                CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.RegisterRule: exit (RuleId='{rule.RuleId}' -> Skill='{skillLabel}', Kind={rule.TargetKind}, MinSkill={rule.MinSkillLevel}, UseRoll={rule.UseSkillCheckRoll}, result=true).");
            }
            return true;
        }

        /// <summary>
        /// Unregisters an auto-pacify rule by <paramref name="ruleId"/>.
        /// </summary>
        /// <param name="ruleId">The rule identifier to remove.</param>
        /// <returns><c>true</c> if a matching rule was found and removed; otherwise <c>false</c>.</returns>
        public static bool UnregisterRule(string ruleId)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.UnregisterRule: enter (RuleId='{ruleId ?? "null"}').");

            if (string.IsNullOrWhiteSpace(ruleId))
            {
                Debug.LogWarning("[CustomSkillFramework] UnregisterAutoPacify ignored: RuleId is null or empty.");
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("CustomSkillAutoPacifySystem.UnregisterRule: early exit (null or empty RuleId).");
                return false;
            }

            bool removed = rules.Remove(ruleId);
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.UnregisterRule: exit (RuleId='{ruleId}', removed={removed}).");
            return removed;
        }

        /// <summary>
        /// Parses a ModMessage payload dictionary into an <see cref="AutoPacifyRule"/> and registers it.
        /// </summary>
        /// <param name="dict">The rule configuration dictionary.</param>
        /// <returns><c>true</c> if parsed and registered successfully; otherwise <c>false</c>.</returns>
        public static bool RegisterRuleFromDictionary(Dictionary<string, object> dict)
        {
            if (dict == null)
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterAutoPacify rejected: payload dictionary is null.");
                return false;
            }

            var rule = new AutoPacifyRule
            {
                MonsterGroupName = string.Empty,
                SuccessMessage = string.Empty
            };
            DefinitionFieldMapper<AutoPacifyRule>.ApplyFromDictionary(rule, dict, isPartialUpdate: false);

            if (string.IsNullOrWhiteSpace(rule.RuleId) ||
                (string.IsNullOrWhiteSpace(rule.SkillId) && rule.VanillaSkill == DFCareer.Skills.None))
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterAutoPacify rejected: dictionary missing valid 'RuleId' or 'SkillId'/'VanillaSkill'.");
                return false;
            }

            if (!dict.ContainsKey(SkillDefinitionKeys.MIN_SKILL_LEVEL) && rule.CanPacifyPredicate != null)
                rule.MinSkillLevel = 0;

            return RegisterRule(rule);
        }

        /// <summary>
        /// Evaluates all registered auto-pacify rules once per alert cycle for a newly hostile enemy.
        /// </summary>
        internal static void EvaluateNewlyAlertedEnemy(EnemyMotor motor, EnemyEntity enemyEntity, int enemyInstanceId)
        {
            if (!CanEvaluateEnemyForAutoPacify(motor, enemyEntity, enemyInstanceId, out PlayerEntity player))
                return;

            int enemyId = enemyEntity.MobileEnemy.ID;
            string groupName = EntityTargetClassificationHelper.ResolveMonsterGroupName(enemyId);
            DaggerfallEntityBehaviour enemyBehav = enemyEntity.EntityBehaviour ?? motor.GetComponent<DaggerfallEntityBehaviour>();
            int attributionId = enemyBehav != null ? enemyBehav.GetInstanceID() : enemyInstanceId;

            foreach (var kvp in rules)
            {
                AutoPacifyRule rule = kvp.Value;
                if (TryEvaluateSingleRule(rule, player, motor, enemyEntity, enemyInstanceId, attributionId, groupName))
                {
                    if (CustomSkillFrameworkMod.VerboseLogging)
                        CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.EvaluateNewlyAlertedEnemy: exit (pacified=true by Rule='{rule.RuleId}').");
                    return;
                }
            }

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.EvaluateNewlyAlertedEnemy: exit (pacified=false for '{enemyEntity.Name}').");
        }

        private static bool CanEvaluateEnemyForAutoPacify(
            EnemyMotor motor,
            EnemyEntity enemyEntity,
            int enemyInstanceId,
            out PlayerEntity player)
        {
            player = null;
            if (rules.Count == 0 || motor == null || enemyEntity == null)
                return false;

            if (!evaluatedThisAlertCycle.Add(enemyInstanceId))
                return false;

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.EvaluateNewlyAlertedEnemy: enter (enemy='{enemyEntity.Name}', enemyId={enemyEntity.MobileEnemy.ID}, instanceId={enemyInstanceId}, team={enemyEntity.Team}, ruleCount={rules.Count}).");

            if (enemyEntity.Team == MobileTeams.PlayerAlly || enemyEntity.Team == MobileTeams.CityWatch)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.EvaluateNewlyAlertedEnemy: early exit (protected team={enemyEntity.Team}).");
                return false;
            }

            player = GameManager.Instance?.PlayerEntity;
            if (player == null)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("CustomSkillAutoPacifySystem.EvaluateNewlyAlertedEnemy: early exit (player is null).");
                return false;
            }

            return true;
        }

        private static bool TryEvaluateSingleRule(
            AutoPacifyRule rule,
            PlayerEntity player,
            EnemyMotor motor,
            EnemyEntity enemyEntity,
            int enemyInstanceId,
            int attributionId,
            string groupName)
        {
            if (rule.EnabledPredicate != null && !rule.EnabledPredicate())
                return false;

            bool isCustomRule = !string.IsNullOrWhiteSpace(rule.SkillId);
            if (isCustomRule && !SkillUnlockManager.IsSkillUnlocked(rule.SkillId))
                return false;

            bool isHuman = enemyEntity.EntityType == EntityTypes.EnemyClass;
            if (!DoesRuleMatchTarget(rule, enemyEntity, enemyEntity.MobileEnemy.ID, enemyEntity.CareerIndex, groupName, isHuman))
                return false;

            if (rule.RequirePlayerNotAttacked && CombatAttributionTracker.HasPlayerAttackedEnemy(attributionId))
                return false;

            short liveSkill = GetRuleLiveSkillValue(rule, player, isCustomRule);

            if (liveSkill < rule.MinSkillLevel)
                return false;

            if (rule.CanPacifyPredicate != null && !rule.CanPacifyPredicate(player, enemyEntity))
                return false;

            if (RollRulePacifySuccess(rule, player, enemyEntity, liveSkill, isCustomRule))
            {
                ApplyAutoPacify(player, motor, enemyEntity, enemyInstanceId, rule);
                return true;
            }

            AwardPacifyFailureTally(rule, player, isCustomRule);
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.EvaluateNewlyAlertedEnemy: rule '{rule.RuleId}' roll failed for '{enemyEntity.Name}' (liveSkill={liveSkill}).");
            return false;
        }

        private static short GetRuleLiveSkillValue(AutoPacifyRule rule, PlayerEntity player, bool isCustomRule)
        {
            if (isCustomRule)
                return CustomSkillModifierSystem.GetLiveSkillLevel(rule.SkillId);

            return player.Skills != null ? player.Skills.GetLiveSkillValue(rule.VanillaSkill) : (short)0;
        }

        private static bool RollRulePacifySuccess(
            AutoPacifyRule rule,
            PlayerEntity player,
            EnemyEntity enemyEntity,
            short liveSkill,
            bool isCustomRule)
        {
            if (rule.CustomRollFormula != null)
                return rule.CustomRollFormula(player, enemyEntity, liveSkill);

            if (rule.UseSkillCheckRoll && isCustomRule)
            {
                reusableSkillCheckRequest[ModPayloadKeys.SKILL_ID] = rule.SkillId;
                reusableSkillCheckRequest[ModPayloadKeys.DIFFICULTY] = rule.Difficulty;
                var res = CustomSkillCheckHelper.RollSkillCheck(reusableSkillCheckRequest);
                return res.TryGetValue(ModPayloadKeys.SUCCESS, out object sObj) && sObj is bool b && b;
            }

            float effectiveChance = Mathf.Clamp(
                rule.BaseChance + ((liveSkill - rule.MinSkillLevel) * rule.ChancePerSkillPoint),
                0f,
                100f);
            return effectiveChance > 0f &&
                   (effectiveChance >= 100f || (UnityEngine.Random.value * 100f) < effectiveChance);
        }

        private static void AwardPacifyFailureTally(AutoPacifyRule rule, PlayerEntity player, bool isCustomRule)
        {
            if (rule.TallyOnFail <= 0)
                return;

            if (isCustomRule)
                CustomSkillRegistry.TallySkill(rule.SkillId, rule.TallyOnFail);
            else if (rule.VanillaSkill != DFCareer.Skills.None)
                player.TallySkill(rule.VanillaSkill, rule.TallyOnFail);
        }

        private static bool DoesRuleMatchTarget(AutoPacifyRule rule, EnemyEntity enemyEntity, int enemyId, int careerIndex, string groupName, bool isHuman)
        {
            if (rule.EntityTypes != null && rule.EntityTypes.Length > 0 &&
                Array.IndexOf(rule.EntityTypes, enemyEntity.EntityType) < 0)
            {
                return false;
            }

            if (rule.CareerIndices != null && rule.CareerIndices.Length > 0)
                return Array.IndexOf(rule.CareerIndices, careerIndex) >= 0;

            switch (rule.TargetKind)
            {
                case AutoPacifyTargetKind.Any:
                    return true;
                case AutoPacifyTargetKind.EnemyId:
                    return rule.EnemyId == enemyId;
                case AutoPacifyTargetKind.MonsterGroup:
                    return !string.IsNullOrEmpty(groupName) &&
                           string.Equals(rule.MonsterGroupName, groupName, StringComparison.OrdinalIgnoreCase);
                case AutoPacifyTargetKind.HumanEnemy:
                    return isHuman;
                default:
                    return false;
            }
        }

        private static void ApplyAutoPacify(PlayerEntity player, EnemyMotor motor, EnemyEntity enemyEntity, int enemyInstanceId, AutoPacifyRule rule)
        {
            motor.IsHostile = false;
            enemyEntity.Team = MobileTeams.PlayerAlly;

            CombatAndEnemyEventTracker.MarkAutoPacified(enemyInstanceId);

            bool isCustomRule = !string.IsNullOrWhiteSpace(rule.SkillId);
            if (rule.TallyOnSuccess > 0)
            {
                if (isCustomRule)
                    CustomSkillRegistry.TallySkill(rule.SkillId, rule.TallyOnSuccess);
                else if (player != null && rule.VanillaSkill != DFCareer.Skills.None)
                    player.TallySkill(rule.VanillaSkill, rule.TallyOnSuccess);
            }

            string enemyName = TextManager.Instance.GetLocalizedEnemyName(enemyEntity.MobileEnemy.ID);
            if (string.IsNullOrWhiteSpace(enemyName))
                enemyName = enemyEntity.Name ?? "Creature";

            if (!string.IsNullOrWhiteSpace(rule.SuccessMessage))
            {
                string msg = rule.SuccessMessage.Contains("%s")
                    ? rule.SuccessMessage.Replace("%s", enemyName)
                    : rule.SuccessMessage;
                DaggerfallUI.AddHUDText(msg, 3.5f);
            }

            if (CustomSkillFrameworkMod.VerboseLogging)
            {
                string skillLabel = isCustomRule ? rule.SkillId : $"Vanilla:{rule.VanillaSkill}";
                CustomSkillFrameworkMod.LogTrace($"AutoPacify succeeded: Rule='{rule.RuleId}', Enemy='{enemyName}' (ID={enemyEntity.MobileEnemy.ID}), Skill='{skillLabel}'.");
            }
        }
    }
}