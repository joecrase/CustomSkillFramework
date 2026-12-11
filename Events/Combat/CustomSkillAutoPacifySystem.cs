using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    public enum AutoPacifyTargetKind
    {
        Any = 0,
        EnemyId = 1,
        MonsterGroup = 2,
        HumanEnemy = 3
    }

    public class AutoPacifyRule
    {
        public string RuleId;
        public string SkillId;
        public DFCareer.Skills VanillaSkill = DFCareer.Skills.None;
        public AutoPacifyTargetKind TargetKind = AutoPacifyTargetKind.Any;
        public int EnemyId = -1;
        public string MonsterGroupName;
        public int[] CareerIndices;
        public EntityTypes[] EntityTypes;
        public int MinSkillLevel = 50;
        public float BaseChance = 100f;
        public float ChancePerSkillPoint = 0f;
        public int Difficulty = 0;
        public bool UseSkillCheckRoll = false;
        public bool RequirePlayerNotAttacked = true;
        public short TallyOnSuccess = 2;
        public short TallyOnFail = 0;
        public string SuccessMessage;
        public Func<bool> EnabledPredicate;
        public Func<PlayerEntity, EnemyEntity, bool> CanPacifyPredicate;
        public Func<PlayerEntity, EnemyEntity, short, bool> CustomRollFormula;
    }

    public static class CustomSkillAutoPacifySystem
    {
        private static readonly Dictionary<string, AutoPacifyRule> rules =
            new Dictionary<string, AutoPacifyRule>(StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<int> evaluatedThisAlertCycle = new HashSet<int>();
        private static readonly Dictionary<string, object> reusableSkillCheckRequest =
            new Dictionary<string, object>(5)
            {
                { "SkillId", string.Empty },
                { "Difficulty", 0 },
                { "TallyOnSuccess", (short)0 },
                { "TallyOnFail", (short)0 },
                { "IncludeStats", false }
            };
        private static bool isInitialized = false;

        public static bool HasRules => rules.Count > 0;

        public static void Initialize()
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.Initialize: enter (alreadyInitialized={isInitialized}).");
            if (isInitialized)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillAutoPacifySystem.Initialize: early exit (already initialized).");
                return;
            }

            isInitialized = true;
            CustomSkillFrameworkMod.LogTrace("CustomSkillAutoPacifySystem.Initialize: exit (initialized=true).");
        }

        public static void ClearCycleCache()
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.ClearCycleCache: enter (cachedEnemies={evaluatedThisAlertCycle.Count}).");
            evaluatedThisAlertCycle.Clear();
            CustomSkillFrameworkMod.LogTrace("CustomSkillAutoPacifySystem.ClearCycleCache: exit.");
        }

        internal static Dictionary<string, AutoPacifyRule> ExportRulesSnapshot()
        {
            return new Dictionary<string, AutoPacifyRule>(rules, StringComparer.OrdinalIgnoreCase);
        }

        internal static void RestoreRulesSnapshot(Dictionary<string, AutoPacifyRule> snapshot)
        {
            rules.Clear();
            if (snapshot != null)
            {
                foreach (var kvp in snapshot)
                {
                    rules[kvp.Key] = kvp.Value;
                }
            }
            evaluatedThisAlertCycle.Clear();
        }


        public static bool RegisterRule(AutoPacifyRule rule)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.RegisterRule: enter (RuleId='{rule?.RuleId ?? "null"}', SkillId='{rule?.SkillId ?? "null"}', VanillaSkill={rule?.VanillaSkill ?? DFCareer.Skills.None}).");

            if (rule == null || string.IsNullOrWhiteSpace(rule.RuleId))
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterAutoPacify rejected: rule is null or missing RuleId.");
                CustomSkillFrameworkMod.LogTrace("CustomSkillAutoPacifySystem.RegisterRule: early exit (null rule or empty RuleId).");
                return false;
            }

            bool hasCustomSkill = !string.IsNullOrWhiteSpace(rule.SkillId);
            bool hasVanillaSkill = rule.VanillaSkill != DFCareer.Skills.None;
            if (!hasCustomSkill && !hasVanillaSkill)
            {
                Debug.LogWarning($"[CustomSkillFramework] RegisterAutoPacify '{rule.RuleId}' rejected: missing both SkillId and VanillaSkill.");
                CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.RegisterRule: early exit (RuleId='{rule.RuleId}' missing SkillId and VanillaSkill).");
                return false;
            }

            if (hasCustomSkill && !CustomSkillRegistry.Definitions.ContainsKey(rule.SkillId))
            {
                Debug.LogWarning($"[CustomSkillFramework] RegisterAutoPacify rule '{rule.RuleId}' references currently unregistered SkillId '{rule.SkillId}' (rule will stay inactive until skill is registered and unlocked).");
            }

            rules[rule.RuleId] = rule;
            string skillLabel = hasCustomSkill ? rule.SkillId : $"Vanilla:{rule.VanillaSkill}";
            CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.RegisterRule: exit (RuleId='{rule.RuleId}' -> Skill='{skillLabel}', Kind={rule.TargetKind}, MinSkill={rule.MinSkillLevel}, UseRoll={rule.UseSkillCheckRoll}, result=true).");
            return true;
        }

        public static bool UnregisterRule(string ruleId)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.UnregisterRule: enter (RuleId='{ruleId ?? "null"}').");

            if (string.IsNullOrWhiteSpace(ruleId))
            {
                Debug.LogWarning("[CustomSkillFramework] UnregisterAutoPacify ignored: RuleId is null or empty.");
                CustomSkillFrameworkMod.LogTrace("CustomSkillAutoPacifySystem.UnregisterRule: early exit (null or empty RuleId).");
                return false;
            }

            bool removed = rules.Remove(ruleId);
            CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.UnregisterRule: exit (RuleId='{ruleId}', removed={removed}).");
            return removed;
        }

        public static bool RegisterRuleFromDictionary(Dictionary<string, object> dict)
        {
            if (dict == null)
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterAutoPacify rejected: payload dictionary is null.");
                return false;
            }

            string ruleId = ModPayloadMapper.GetString(dict, "RuleId", null);
            string skillId = ModPayloadMapper.GetString(dict, "SkillId", null);
            DFCareer.Skills vanillaSkill = ModPayloadMapper.ParseEnum(dict, "VanillaSkill", DFCareer.Skills.None);
            if (string.IsNullOrWhiteSpace(ruleId) || (string.IsNullOrWhiteSpace(skillId) && vanillaSkill == DFCareer.Skills.None))
            {
                Debug.LogWarning("[CustomSkillFramework] RegisterAutoPacify rejected: dictionary missing valid 'RuleId' or 'SkillId'/'VanillaSkill'.");
                return false;
            }

            int[] careerIndices = null;
            if (dict.TryGetValue("CareerIndices", out object ciObj) && ciObj is IEnumerable<int> ciEnum)
            {
                careerIndices = new List<int>(ciEnum).ToArray();
            }

            EntityTypes[] entityTypes = null;
            if (dict.TryGetValue("EntityTypes", out object etObj) && etObj is IEnumerable<EntityTypes> etEnum)
            {
                entityTypes = new List<EntityTypes>(etEnum).ToArray();
            }

            dict.TryGetValue("EnabledPredicate", out object enabledPredObj);
            dict.TryGetValue("CanPacifyPredicate", out object canPacifyPredObj);
            dict.TryGetValue("CustomRollFormula", out object customRollObj);

            int defaultMinSkill = canPacifyPredObj is Func<PlayerEntity, EnemyEntity, bool> ? 0 : 50;

            var rule = new AutoPacifyRule
            {
                RuleId = ruleId,
                SkillId = skillId,
                VanillaSkill = vanillaSkill,
                TargetKind = ModPayloadMapper.ParseEnum(dict, "TargetKind", AutoPacifyTargetKind.Any),
                EnemyId = ModPayloadMapper.GetInt(dict, "EnemyId", -1),
                MonsterGroupName = ModPayloadMapper.GetString(dict, "MonsterGroupName", string.Empty),
                CareerIndices = careerIndices,
                EntityTypes = entityTypes,
                MinSkillLevel = ModPayloadMapper.GetInt(dict, "MinSkillLevel", defaultMinSkill),
                BaseChance = ModPayloadMapper.GetFloat(dict, "BaseChance", 100f),
                ChancePerSkillPoint = ModPayloadMapper.GetFloat(dict, "ChancePerSkillPoint", 0f),
                Difficulty = ModPayloadMapper.GetInt(dict, "Difficulty", 0),
                UseSkillCheckRoll = ModPayloadMapper.GetBool(dict, "UseSkillCheckRoll", false),
                RequirePlayerNotAttacked = ModPayloadMapper.GetBool(dict, "RequirePlayerNotAttacked", true),
                TallyOnSuccess = ModPayloadMapper.GetShort(dict, "TallyOnSuccess", 2),
                TallyOnFail = ModPayloadMapper.GetShort(dict, "TallyOnFail", 0),
                SuccessMessage = ModPayloadMapper.GetString(dict, "SuccessMessage", string.Empty),
                EnabledPredicate = enabledPredObj as Func<bool>,
                CanPacifyPredicate = canPacifyPredObj as Func<PlayerEntity, EnemyEntity, bool>,
                CustomRollFormula = customRollObj as Func<PlayerEntity, EnemyEntity, short, bool>
            };

            return RegisterRule(rule);

        }

        internal static void EvaluateNewlyAlertedEnemy(EnemyMotor motor, EnemyEntity enemyEntity, int enemyInstanceId)
        {
            if (rules.Count == 0 || motor == null || enemyEntity == null)
                return;

            if (!evaluatedThisAlertCycle.Add(enemyInstanceId))
                return;

            CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.EvaluateNewlyAlertedEnemy: enter (enemy='{enemyEntity.Name}', enemyId={enemyEntity.MobileEnemy.ID}, instanceId={enemyInstanceId}, team={enemyEntity.Team}, ruleCount={rules.Count}).");

            if (enemyEntity.Team == MobileTeams.PlayerAlly ||
                enemyEntity.Team == MobileTeams.CityWatch)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.EvaluateNewlyAlertedEnemy: early exit (protected team={enemyEntity.Team}).");
                return;
            }

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillAutoPacifySystem.EvaluateNewlyAlertedEnemy: early exit (player is null).");
                return;
            }

            int enemyId = enemyEntity.MobileEnemy.ID;
            int careerIndex = enemyEntity.CareerIndex;
            bool isHuman = enemyEntity.EntityType == EntityTypes.EnemyClass;
            string groupName = ResolveMonsterGroupName(enemyId);
            DaggerfallEntityBehaviour enemyBehav = enemyEntity.EntityBehaviour ?? motor.GetComponent<DaggerfallEntityBehaviour>();
            int attributionId = enemyBehav != null ? enemyBehav.GetInstanceID() : enemyInstanceId;

            foreach (var kvp in rules)
            {
                AutoPacifyRule rule = kvp.Value;
                if (rule.EnabledPredicate != null && !rule.EnabledPredicate())
                {
                    CustomSkillFrameworkMod.LogTrace($"AutoPacify '{rule.RuleId}': skipped (EnabledPredicate=false).");
                    continue;
                }

                bool isCustomRule = !string.IsNullOrWhiteSpace(rule.SkillId);
                if (isCustomRule && !SkillUnlockManager.IsSkillUnlocked(rule.SkillId))
                {
                    CustomSkillFrameworkMod.LogTrace($"AutoPacify '{rule.RuleId}': skipped (skill '{rule.SkillId}' is locked).");
                    continue;
                }

                if (!DoesRuleMatchTarget(rule, enemyEntity, enemyId, careerIndex, groupName, isHuman))
                    continue;

                if (rule.RequirePlayerNotAttacked &&
                    CombatAttributionTracker.HasPlayerAttackedEnemy(attributionId))
                {
                    CustomSkillFrameworkMod.LogTrace($"AutoPacify '{rule.RuleId}': skipped (player already attacked enemy).");
                    continue;
                }

                short liveSkill = isCustomRule
                    ? CustomSkillModifierSystem.GetLiveSkillLevel(rule.SkillId)
                    : (player.Skills != null ? player.Skills.GetLiveSkillValue(rule.VanillaSkill) : (short)0);

                if (liveSkill < rule.MinSkillLevel)
                {
                    CustomSkillFrameworkMod.LogTrace($"AutoPacify '{rule.RuleId}': skipped (liveSkill={liveSkill} < MinSkillLevel={rule.MinSkillLevel}).");
                    continue;
                }

                if (rule.CanPacifyPredicate != null && !rule.CanPacifyPredicate(player, enemyEntity))
                {
                    CustomSkillFrameworkMod.LogTrace($"AutoPacify '{rule.RuleId}': skipped (CanPacifyPredicate=false).");
                    continue;
                }

                bool pacified = false;
                if (rule.CustomRollFormula != null)
                {
                    pacified = rule.CustomRollFormula(player, enemyEntity, liveSkill);
                }
                else if (rule.UseSkillCheckRoll && isCustomRule)
                {
                    reusableSkillCheckRequest["SkillId"] = rule.SkillId;
                    reusableSkillCheckRequest["Difficulty"] = rule.Difficulty;
                    var res = CustomSkillCheckHelper.RollSkillCheck(reusableSkillCheckRequest);
                    pacified = res.TryGetValue("Success", out object sObj) && sObj is bool b && b;
                }
                else
                {
                    float effectiveChance = Mathf.Clamp(
                        rule.BaseChance + ((liveSkill - rule.MinSkillLevel) * rule.ChancePerSkillPoint),
                        0f,
                        100f
                    );
                    pacified = effectiveChance > 0f &&
                               (effectiveChance >= 100f || (UnityEngine.Random.value * 100f) < effectiveChance);
                }

                if (pacified)
                {
                    ApplyAutoPacify(player, motor, enemyEntity, enemyInstanceId, rule);
                    CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.EvaluateNewlyAlertedEnemy: exit (pacified=true by Rule='{rule.RuleId}').");
                    return;
                }
                else
                {
                    if (rule.TallyOnFail > 0)
                    {
                        if (isCustomRule)
                            CustomSkillRegistry.TallySkill(rule.SkillId, rule.TallyOnFail);
                        else if (rule.VanillaSkill != DFCareer.Skills.None)
                            player.TallySkill(rule.VanillaSkill, rule.TallyOnFail);
                    }
                    CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.EvaluateNewlyAlertedEnemy: rule '{rule.RuleId}' roll failed for '{enemyEntity.Name}' (liveSkill={liveSkill}).");
                }
            }

            CustomSkillFrameworkMod.LogTrace($"CustomSkillAutoPacifySystem.EvaluateNewlyAlertedEnemy: exit (pacified=false for '{enemyEntity.Name}').");
        }


        private static bool DoesRuleMatchTarget(AutoPacifyRule rule, EnemyEntity enemyEntity, int enemyId, int careerIndex, string groupName, bool isHuman)
        {
            if (rule.EntityTypes != null && rule.EntityTypes.Length > 0)
            {
                if (Array.IndexOf(rule.EntityTypes, enemyEntity.EntityType) < 0)
                    return false;
            }

            if (rule.CareerIndices != null && rule.CareerIndices.Length > 0)
            {
                return Array.IndexOf(rule.CareerIndices, careerIndex) >= 0;
            }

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

            string skillLabel = isCustomRule ? rule.SkillId : $"Vanilla:{rule.VanillaSkill}";
            CustomSkillFrameworkMod.LogTrace($"AutoPacify succeeded: Rule='{rule.RuleId}', Enemy='{enemyName}' (ID={enemyEntity.MobileEnemy.ID}), Skill='{skillLabel}'.");
        }

        private static string ResolveMonsterGroupName(int enemyId)
        {
            switch ((MonsterCareers)enemyId)
            {
                case MonsterCareers.Rat:
                case MonsterCareers.GiantBat:
                case MonsterCareers.GrizzlyBear:
                case MonsterCareers.SabertoothTiger:
                case MonsterCareers.Spider:
                case MonsterCareers.GiantScorpion:
                case MonsterCareers.Slaughterfish:
                    return "Animals";

                case MonsterCareers.Centaur:
                case MonsterCareers.Nymph:
                case MonsterCareers.Spriggan:
                case MonsterCareers.Harpy:
                case MonsterCareers.Dragonling:
                case MonsterCareers.Dragonling_Alternate:
                    return "Fey";

                case MonsterCareers.Imp:
                case MonsterCareers.Gargoyle:
                case MonsterCareers.Giant:
                case MonsterCareers.Orc:
                case MonsterCareers.OrcSergeant:
                case MonsterCareers.OrcShaman:
                case MonsterCareers.OrcWarlord:
                    return "Monsters";
                case MonsterCareers.FireAtronach:
                case MonsterCareers.IronAtronach:
                case MonsterCareers.FleshAtronach:
                case MonsterCareers.IceAtronach:
                    return "Atronachs";
                case MonsterCareers.SkeletalWarrior:
                case MonsterCareers.Zombie:
                case MonsterCareers.Ghost:
                case MonsterCareers.Mummy:
                case MonsterCareers.Wraith:
                case MonsterCareers.Vampire:
                case MonsterCareers.VampireAncient:
                case MonsterCareers.Lich:
                case MonsterCareers.AncientLich:
                    return "Undead";
                case MonsterCareers.FireDaedra:
                case MonsterCareers.FrostDaedra:
                case MonsterCareers.Daedroth:
                case MonsterCareers.DaedraSeducer:
                case MonsterCareers.DaedraLord:
                    return "Daedra";
                default:
                    return string.Empty;
            }
        }
    }
}