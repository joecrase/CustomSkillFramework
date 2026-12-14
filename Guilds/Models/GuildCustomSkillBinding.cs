using DaggerfallConnect.Arena2;

namespace CustomSkillFramework
{
    /// <summary>
    /// Defines how a registered custom skill binds to a vanilla or custom guild for
    /// rank/joining qualification and guild-hall training services.
    /// </summary>
    /// <seealso cref="CustomGuildRegistry"/>
    /// <seealso cref="CustomGuildMatcher"/>
    public class GuildCustomSkillBinding
    {
        /// <summary>Unique identifier of the target custom skill.</summary>
        [DefinitionField]
        public string SkillId;

        /// <summary>Target guild group (<see cref="FactionFile.GuildGroups.None"/> when matching by <see cref="GuildName"/>).</summary>
        [DefinitionField]
        public FactionFile.GuildGroups GuildGroup = FactionFile.GuildGroups.None;

        /// <summary>Optional guild display or enum name used when <see cref="GuildGroup"/> is <see cref="FactionFile.GuildGroups.None"/> or for custom guilds.</summary>
        [DefinitionField]
        public string GuildName;

        /// <summary>Whether guild trainers offer this skill for training sessions.</summary>
        [DefinitionField]
        public bool AvailableForTraining = true;

        /// <summary>Whether this skill counts toward guild rank promotion and join eligibility checks.</summary>
        [DefinitionField]
        public bool CountsForRank = true;

        /// <summary>Maximum skill level trainers for this guild can train the player up to (default <c>50</c>).</summary>
        [DefinitionField]
        public int MaxTrainingSkill = 50;

        /// <summary>Optional flat gold cost override for Training Service Overhaul (TSO) compatibility (<c>-1</c> = disabled).</summary>
        [DefinitionField]
        public int TrainingPriceOverride = -1;

        /// <summary>Optional per-binding training level cap override (<c>-1</c> = disabled).</summary>
        [DefinitionField]
        public int TrainingMaxOverride = -1;

        /// <summary>Optional training session duration override in hours (<c>-1</c> = disabled).</summary>
        [DefinitionField]
        public float HoursPassedOverride = -1f;

        /// <summary>Optional fatigue cost override per training session (<c>-1</c> = disabled).</summary>
        [DefinitionField]
        public int FatigueCostOverride = -1;
    }
}
