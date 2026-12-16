using System;
using DaggerfallConnect;
using DaggerfallWorkshop;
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
        [DefinitionField]
        public string RuleId;

        [DefinitionField]
        public string SkillId;

        [DefinitionField]
        public DFCareer.Skills VanillaSkill = DFCareer.Skills.None;

        [DefinitionField]
        public AutoPacifyTargetKind TargetKind = AutoPacifyTargetKind.Any;

        [DefinitionField]
        public int EnemyId = -1;

        [DefinitionField]
        public string MonsterGroupName;

        [DefinitionField]
        public int[] CareerIndices;

        [DefinitionField]
        public EntityTypes[] EntityTypes;

        [DefinitionField]
        public int MinSkillLevel = 50;

        [DefinitionField]
        public float BaseChance = 100f;

        [DefinitionField]
        public float ChancePerSkillPoint = 0f;

        [DefinitionField]
        public int Difficulty = 0;

        [DefinitionField]
        public bool UseSkillCheckRoll = false;

        [DefinitionField]
        public bool RequirePlayerNotAttacked = true;

        [DefinitionField]
        public short TallyOnSuccess = 2;

        [DefinitionField]
        public short TallyOnFail = 0;

        [DefinitionField]
        public string SuccessMessage;

        [DefinitionField]
        public Func<bool> EnabledPredicate;

        [DefinitionField]
        public Func<PlayerEntity, EnemyEntity, bool> CanPacifyPredicate;

        [DefinitionField]
        public Func<PlayerEntity, EnemyEntity, short, bool> CustomRollFormula;
    }
}
