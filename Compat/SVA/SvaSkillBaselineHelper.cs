using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Resolves un-neutralized skill baselines, SVA career tier multipliers (<c>1.3x</c>/<c>1.2x</c>/
    /// <c>1.1x</c>/<c>1.0x</c>), and Combat Prowess sums across the 6 vanilla weapon skills (<c>28..33</c>)
    /// so custom classes with neutralized placeholder slots retain authentic SVA offense and defense scaling.
    /// </summary>
    /// <seealso cref="SvaDefenseAndSkillHelper"/>
    /// <seealso cref="SvaDodgeMitigationHelper"/>
    internal static class SvaSkillBaselineHelper
    {
        private const float CAREER_MULT_PRIMARY = 1.3f;
        private const float CAREER_MULT_MAJOR = 1.2f;
        private const float CAREER_MULT_MINOR = 1.1f;
        private const float CAREER_MULT_MISC = 1.0f;

        private static readonly short[] vanillaWeaponSkillIds =
        {
            (short)DFCareer.Skills.ShortBlade,
            (short)DFCareer.Skills.LongBlade,
            (short)DFCareer.Skills.HandToHand,
            (short)DFCareer.Skills.Axe,
            (short)DFCareer.Skills.BluntWeapon,
            (short)DFCareer.Skills.Archery
        };
        private static readonly int[] topSixSkillsBuffer = new int[6];

        /// <summary>
        /// Returns the un-neutralized skill value for <paramref name="skill"/> (restoring the pre-neutralization
        /// career baseline when <paramref name="skill"/> is a neutralized placeholder slot on the player).
        /// </summary>
        /// Entity whose skill is queried.</param>
        /// <param name="skill">Daggerfall skill enum value.</param>
        /// <returns>True skill value, or <c>0</c> if  is <see langword="null"/>.</returns>
        internal static int GetTrueSkillValue(DaggerfallEntity entity, DFCareer.Skills skill)
        {
            if (entity == null)
                return 0;
            if (entity is PlayerEntity && CharacterCreationStaging.IsPlaceholderSkill(skill))
                return PlaceholderSkillNeutralizer.GetOriginalPlaceholderBaseValue(skill);
            return entity.Skills.GetLiveSkillValue(skill);
        }

        /// <summary>
        /// Returns SVA's career tier multiplier (<c>1.3x</c> Primary, <c>1.2x</c> Major, <c>1.1x</c> Minor,
        /// <c>1.0x</c> Misc), forcing <c>1.0x</c> for neutralized placeholder slots.
        /// </summary>
        /// Entity whose career is inspected.</param>
        /// <param name="skill">Daggerfall skill enum value.</param>
        /// <returns>SVA career tier multiplier.</returns>
        internal static float GetTrueCareerSkillMultiplier(DaggerfallEntity entity, DFCareer.Skills skill)
        {
            if (entity == null)
                return CAREER_MULT_MISC;
            if (entity is PlayerEntity && CharacterCreationStaging.IsPlaceholderSkill(skill))
                return CAREER_MULT_MISC;

            DFCareer c = entity.Career;
            if (c.PrimarySkill1 == skill || c.PrimarySkill2 == skill || c.PrimarySkill3 == skill)
                return CAREER_MULT_PRIMARY;
            if (c.MajorSkill1 == skill || c.MajorSkill2 == skill || c.MajorSkill3 == skill)
                return CAREER_MULT_MAJOR;
            if (c.MinorSkill1 == skill || c.MinorSkill2 == skill || c.MinorSkill3 == skill ||
                c.MinorSkill4 == skill || c.MinorSkill5 == skill || c.MinorSkill6 == skill)
                return CAREER_MULT_MINOR;
            return CAREER_MULT_MISC;
        }

        /// <summary>
        /// Computes SVA's Combat Prowess sum across the 6 vanilla weapon skills (<c>28..33</c>) using true
        /// un-neutralized baselines.
        /// </summary>
        /// <param name="player">Active player entity.</param>
        /// <returns>Sum of career-scaled weapon skills (<c>0</c> if <paramref name="player"/> is <see langword="null"/>).</returns>
        internal static int ComputeCombatProwessSum(PlayerEntity player)
        {
            if (player == null)
                return 0;

            for (int i = 0; i < vanillaWeaponSkillIds.Length; i++)
            {
                DFCareer.Skills sk = (DFCareer.Skills)vanillaWeaponSkillIds[i];
                topSixSkillsBuffer[i] = (int)(GetTrueSkillValue(player, sk) * GetTrueCareerSkillMultiplier(player, sk));
            }
            int sum = 0;
            for (int i = 0; i < topSixSkillsBuffer.Length; i++)
                sum += topSixSkillsBuffer[i];
            return sum;
        }
    }
}
