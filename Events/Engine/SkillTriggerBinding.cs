using System;
using DaggerfallConnect;

namespace CustomSkillFramework
{
    /// <summary>
    /// Declarative binding mapping a named gameplay event (<see cref="EventKey"/>) to either a
    /// custom skill (<see cref="SkillId"/>) or a vanilla Daggerfall skill (<see cref="VanillaSkill"/>),
    /// awarding <see cref="FlatAmount"/> plus scaled <see cref="Multiplier"/> tallies when fired.
    /// </summary>
    [Serializable]
    public class SkillTriggerBinding
    {
        /// <summary>
        /// Target custom skill identifier (used when <see cref="IsVanillaBinding"/> is <see langword="false"/>).
        /// </summary>
        [DefinitionField]
        public string SkillId;

        /// <summary>
        /// Target vanilla Daggerfall skill (used when set to a valid skill other than <see cref="DFCareer.Skills.None"/>).
        /// </summary>
        [DefinitionField]
        public DFCareer.Skills VanillaSkill = DFCareer.Skills.None;

        /// <summary>
        /// Event key or compound event expression that activates this trigger.
        /// </summary>
        [DefinitionField]
        public string EventKey;

        /// <summary>
        /// Base flat tally amount awarded each time the trigger fires.
        /// </summary>
        [DefinitionField]
        public short FlatAmount = 1;

        /// <summary>
        /// Optional multiplier applied to the raw numeric event value (<c>rawEventValue * Multiplier</c>).
        /// </summary>
        [DefinitionField]
        public float Multiplier = 0.0f;

        /// <summary>
        /// Gets a value indicating whether this binding targets a valid vanilla <see cref="DFCareer.Skills"/> entry.
        /// </summary>
        public bool IsVanillaBinding =>
            VanillaSkill != DFCareer.Skills.None && VanillaSkill != DFCareer.Skills.Count;
    }
}
