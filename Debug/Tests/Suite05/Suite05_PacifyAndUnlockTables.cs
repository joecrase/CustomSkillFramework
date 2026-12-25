using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Declarative test case for unlock popup message formatting safety (Section 5A.3–5A.4).
    /// </summary>
    internal struct UnlockMessageCase
    {
        public string TestId;
        public string Label;
        public string SkillId;
        public string DisplayName;
        public string UnlockMessage;
    }

    /// <summary>
    /// Declarative test case for invalid AutoPacify registration and unregistration payloads (Section 5D.1).
    /// </summary>
    internal struct InvalidPacifyPayloadCase
    {
        public string Label;
        public bool IsUnregister;
        public object Payload;
    }

    /// <summary>
    /// Declarative test case for <see cref="AutoPacifyTargetKind"/> filtering (<c>EnemyId</c> &amp; <c>HumanEnemy</c>, Section 5D.3).
    /// </summary>
    internal struct PacifyTargetFilterCase
    {
        public string Label;
        public AutoPacifyTargetKind TargetKind;
        public int EnemyId;
        public int TestCareerId;
        public EntityTypes TestEntityType;
        public MobileTeams TestTeam;
        public bool ExpectPacified;
    }

    /// <summary>
    /// Declarative test case for protected teams (<c>CityWatch</c> &amp; <c>PlayerAlly</c>, Section 5D.4).
    /// </summary>
    internal struct ProtectedTeamCase
    {
        public string Label;
        public int CareerId;
        public EntityTypes EntityType;
        public MobileTeams Team;
    }

    /// <summary>
    /// Declarative test case for <c>MinSkillLevel</c>, buff thresholds, scaling chance, and <c>RequirePlayerNotAttacked</c> (Section 5D.5).
    /// </summary>
    internal struct PacifyThresholdScaleCase
    {
        public string Label;
        public short BaseLevel;
        public int ModifierDelta;
        public int MinSkillLevel;
        public float BaseChance;
        public float ChancePerPoint;
        public bool RequireNotAttacked;
        public bool MarkAttacked;
        public bool ExpectPacified;
    }

    /// <summary>
    /// Declarative timeline step for predicated pacify rules (<c>EnabledPredicate</c>, <c>CustomRollFormula</c>, <c>TallyOnFail</c>, Section 5D.6).
    /// </summary>
    internal struct PredicatedPacifyStepCase
    {
        public string Label;
        public bool GateEnabled;
        public bool RollResult;
        public int CareerId;
        public EntityTypes EntityType;
        public MobileTeams Team;
        public bool ExpectPacified;
        public short ExpectedCumulativeUses;
    }

    /// <summary>
    /// Centralized data-driven test tables for Suite 05 (<see cref="Suite05_HiddenSkillUnlockAndVisibilityTests"/>
    /// and <see cref="Suite05_AutoPacifyAndAttributionTests"/>).
    /// </summary>
    internal static class Suite05_PacifyAndUnlockTables
    {
        internal static UnlockMessageCase[] BuildUnlockMessageCases()
        {
            return new[]
            {
                new UnlockMessageCase
                {
                    TestId = "5A.3",
                    Label = "malformed brace UnlockMessage",
                    SkillId = CustomSkillTestHarness.TestSkillB,
                    DisplayName = "CSF SelfTest MalformedMsg",
                    UnlockMessage = "Unlocked {MalformedBrace} skill!"
                },
                new UnlockMessageCase
                {
                    TestId = "5A.4",
                    Label = "{0} positional placeholder UnlockMessage",
                    SkillId = CustomSkillTestConstants.TEST_EXTRA_HIDDEN_SKILL,
                    DisplayName = "CSF SelfTest PositionalMsg",
                    UnlockMessage = "Discovered {0}!"
                }
            };
        }

        internal static InvalidPacifyPayloadCase[] BuildInvalidPacifyCases()
        {
            return new[]
            {
                new InvalidPacifyPayloadCase { Label = "null payload", IsUnregister = false, Payload = null },
                new InvalidPacifyPayloadCase
                {
                    Label = "empty RuleId", IsUnregister = false,
                    Payload = new Dictionary<string, object> { { SkillDefinitionKeys.RULE_ID, "" }, { SkillDefinitionKeys.SKILL_ID, CustomSkillTestHarness.TestSkillA } }
                },
                new InvalidPacifyPayloadCase
                {
                    Label = "empty SkillId", IsUnregister = false,
                    Payload = new Dictionary<string, object> { { SkillDefinitionKeys.RULE_ID, CustomSkillTestHarness.TestPacifyRuleId }, { SkillDefinitionKeys.SKILL_ID, "" } }
                },
                new InvalidPacifyPayloadCase { Label = "non-string unregister int (12345)", IsUnregister = true, Payload = 12345 },
                new InvalidPacifyPayloadCase { Label = "non-existent rule unregister", IsUnregister = true, Payload = "CSF.SelfTest.NonExistentRule" }
            };
        }

        internal static readonly PacifyTargetFilterCase[] TargetFilterCases =
        {
            new PacifyTargetFilterCase { Label = "EnemyId(Imp) matches Imp", TargetKind = AutoPacifyTargetKind.EnemyId, EnemyId = (int)MonsterCareers.Imp, TestCareerId = (int)MonsterCareers.Imp, TestEntityType = EntityTypes.EnemyMonster, TestTeam = MobileTeams.Orcs, ExpectPacified = true },
            new PacifyTargetFilterCase { Label = "EnemyId(Imp) rejects Rat", TargetKind = AutoPacifyTargetKind.EnemyId, EnemyId = (int)MonsterCareers.Imp, TestCareerId = (int)MonsterCareers.Rat, TestEntityType = EntityTypes.EnemyMonster, TestTeam = MobileTeams.Vermin, ExpectPacified = false },
            new PacifyTargetFilterCase { Label = "HumanEnemy matches Rogue", TargetKind = AutoPacifyTargetKind.HumanEnemy, EnemyId = -1, TestCareerId = 128 + (int)ClassCareers.Rogue, TestEntityType = EntityTypes.EnemyClass, TestTeam = MobileTeams.Criminals, ExpectPacified = true },
            new PacifyTargetFilterCase { Label = "HumanEnemy rejects Orc monster", TargetKind = AutoPacifyTargetKind.HumanEnemy, EnemyId = -1, TestCareerId = (int)MonsterCareers.Orc, TestEntityType = EntityTypes.EnemyMonster, TestTeam = MobileTeams.Orcs, ExpectPacified = false }
        };

        internal static readonly ProtectedTeamCase[] ProtectedTeamCases =
        {
            new ProtectedTeamCase { Label = "CityWatch Knight", CareerId = 128 + (int)ClassCareers.Knight, EntityType = EntityTypes.EnemyClass, Team = MobileTeams.CityWatch },
            new ProtectedTeamCase { Label = "PlayerAlly Rat", CareerId = (int)MonsterCareers.Rat, EntityType = EntityTypes.EnemyMonster, Team = MobileTeams.PlayerAlly }
        };

        internal static readonly PacifyThresholdScaleCase[] ThresholdScaleCases =
        {
            new PacifyThresholdScaleCase { Label = "Level 49 < Min 50 blocked", BaseLevel = 49, ModifierDelta = 0, MinSkillLevel = 50, BaseChance = 100f, ChancePerPoint = 0f, RequireNotAttacked = false, MarkAttacked = false, ExpectPacified = false },
            new PacifyThresholdScaleCase { Label = "Level 49 + 1 buff == Min 50 succeeds", BaseLevel = 49, ModifierDelta = 1, MinSkillLevel = 50, BaseChance = 100f, ChancePerPoint = 0f, RequireNotAttacked = false, MarkAttacked = false, ExpectPacified = true },
            new PacifyThresholdScaleCase { Label = "Level 50 with 0% BaseChance blocked", BaseLevel = 50, ModifierDelta = 0, MinSkillLevel = 50, BaseChance = 0f, ChancePerPoint = 2.0f, RequireNotAttacked = false, MarkAttacked = false, ExpectPacified = false },
            new PacifyThresholdScaleCase { Label = "Level 100 with 2%/pt scaling succeeds", BaseLevel = 100, ModifierDelta = 0, MinSkillLevel = 50, BaseChance = 0f, ChancePerPoint = 2.0f, RequireNotAttacked = false, MarkAttacked = false, ExpectPacified = true },
            new PacifyThresholdScaleCase { Label = "RequirePlayerNotAttacked=true blocks attacked", BaseLevel = 60, ModifierDelta = 0, MinSkillLevel = 10, BaseChance = 100f, ChancePerPoint = 0f, RequireNotAttacked = true, MarkAttacked = true, ExpectPacified = false },
            new PacifyThresholdScaleCase { Label = "RequirePlayerNotAttacked=false allows attacked", BaseLevel = 60, ModifierDelta = 0, MinSkillLevel = 10, BaseChance = 100f, ChancePerPoint = 0f, RequireNotAttacked = false, MarkAttacked = true, ExpectPacified = true }
        };

        internal static readonly PredicatedPacifyStepCase[] PredicatedStepCases =
        {
            new PredicatedPacifyStepCase { Label = "Disabled gate suppresses pacify & tallies", GateEnabled = false, RollResult = false, CareerId = (int)MonsterCareers.Rat, EntityType = EntityTypes.EnemyMonster, Team = MobileTeams.Vermin, ExpectPacified = false, ExpectedCumulativeUses = 0 },
            new PredicatedPacifyStepCase { Label = "EntityTypes mismatch suppresses pacify & tallies", GateEnabled = true, RollResult = false, CareerId = 128 + (int)ClassCareers.Rogue, EntityType = EntityTypes.EnemyClass, Team = MobileTeams.Criminals, ExpectPacified = false, ExpectedCumulativeUses = 0 },
            new PredicatedPacifyStepCase { Label = "CustomRollFormula=false awards TallyOnFail (+3)", GateEnabled = true, RollResult = false, CareerId = (int)MonsterCareers.Rat, EntityType = EntityTypes.EnemyMonster, Team = MobileTeams.Vermin, ExpectPacified = false, ExpectedCumulativeUses = 3 },
            new PredicatedPacifyStepCase { Label = "CustomRollFormula=true pacifies & awards TallyOnSuccess (+4)", GateEnabled = true, RollResult = true, CareerId = (int)MonsterCareers.Rat, EntityType = EntityTypes.EnemyMonster, Team = MobileTeams.Vermin, ExpectPacified = true, ExpectedCumulativeUses = 7 }
        };
    }
}
