using System;
using System.Collections.Generic;
using System.Reflection;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Kind of reflected CLR member audited by <see cref="ReflectionMemberSpec"/>.
    /// </summary>
    internal enum ReflectionMemberKind
    {
        Field = 0,
        Property = 1,
        Method = 2
    }

    /// <summary>
    /// Declarative descriptor for a single private or third-party reflection binding
    /// audited in Suite 08 (Sections 8A &amp; 8B).
    /// </summary>
    internal struct ReflectionMemberSpec
    {
        public Type TargetType;
        public ReflectionMemberKind Kind;
        public string MemberName;
        public BindingFlags Flags;

        public ReflectionMemberSpec(Type targetType, ReflectionMemberKind kind, string memberName, BindingFlags flags)
        {
            TargetType = targetType;
            Kind = kind;
            MemberName = memberName;
            Flags = flags;
        }
    }

    /// <summary>
    /// Centralized reflection binding tables and evaluator helpers for Suite 08
    /// (<see cref="Suite08_DfuAndThirdPartyReflectionTests"/>).
    /// </summary>
    internal static class Suite08_ReflectionTables
    {
        internal const BindingFlags InstNonPub = BindingFlags.Instance | BindingFlags.NonPublic;
        internal const BindingFlags PubInst = BindingFlags.Public | BindingFlags.Instance;
        internal const BindingFlags PubStatic = BindingFlags.Public | BindingFlags.Static;
        internal const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private const string FIELD_SKILLS_ROLLOUT = "skillsRollout";

        /// <summary>
        /// All 34 private Daggerfall Unity fields, properties, and methods relied upon by CSF hooks (Section 8A.1–8A.5).
        /// </summary>
        internal static readonly ReflectionMemberSpec[] DfuReflectionBindings =
        {
            // 8A.1: PlayerEntity level-up & skill storage fields
            new ReflectionMemberSpec(typeof(PlayerEntity), ReflectionMemberKind.Field, DfuReflectionKeys.FIELD_CURRENT_LEVEL_UP_SKILL_SUM, InstNonPub),
            new ReflectionMemberSpec(typeof(PlayerEntity), ReflectionMemberKind.Field, DfuReflectionKeys.FIELD_STARTING_LEVEL_UP_SKILL_SUM, InstNonPub),
            new ReflectionMemberSpec(typeof(PlayerEntity), ReflectionMemberKind.Field, "skills", InstNonPub),

            // 8A.2: Character creation summary, bonus skills, SkillsRollout & custom class creation fields
            new ReflectionMemberSpec(typeof(CreateCharSummary), ReflectionMemberKind.Field, FIELD_SKILLS_ROLLOUT, InstNonPub),
            new ReflectionMemberSpec(typeof(CreateCharAddBonusSkills), ReflectionMemberKind.Field, FIELD_SKILLS_ROLLOUT, InstNonPub),
            new ReflectionMemberSpec(typeof(SkillsRollout), ReflectionMemberKind.Field, "primarySkills", InstNonPub),
            new ReflectionMemberSpec(typeof(SkillsRollout), ReflectionMemberKind.Field, "majorSkills", InstNonPub),
            new ReflectionMemberSpec(typeof(SkillsRollout), ReflectionMemberKind.Field, "minorSkills", InstNonPub),
            new ReflectionMemberSpec(typeof(SkillsRollout), ReflectionMemberKind.Field, "primarySkillLabels", InstNonPub),
            new ReflectionMemberSpec(typeof(SkillsRollout), ReflectionMemberKind.Field, "majorSkillLabels", InstNonPub),
            new ReflectionMemberSpec(typeof(SkillsRollout), ReflectionMemberKind.Field, "minorSkillLabels", InstNonPub),
            new ReflectionMemberSpec(typeof(CreateCharCustomClass), ReflectionMemberKind.Field, "skillButtons", InstNonPub),
            new ReflectionMemberSpec(typeof(CreateCharCustomClass), ReflectionMemberKind.Field, "skillLabels", InstNonPub),
            new ReflectionMemberSpec(typeof(CreateCharCustomClass), ReflectionMemberKind.Field, "skillsDict", InstNonPub),
            new ReflectionMemberSpec(typeof(CreateCharCustomClass), ReflectionMemberKind.Field, "skillsList", InstNonPub),
            new ReflectionMemberSpec(typeof(CreateCharCustomClass), ReflectionMemberKind.Field, "lastSkillButtonId", InstNonPub),
            new ReflectionMemberSpec(typeof(CreateCharCustomClass), ReflectionMemberKind.Field, "skillPicker", InstNonPub),
            new ReflectionMemberSpec(typeof(CreateCharCustomClass), ReflectionMemberKind.Field, "exitButton", InstNonPub),

            // 8A.3 - 8A.5: Guild, Item Maker, UI components, GPS, Missile & Guild cooldown bindings
            new ReflectionMemberSpec(typeof(DaggerfallGuildServicePopupWindow), ReflectionMemberKind.Field, "guild", InstNonPub),
            new ReflectionMemberSpec(typeof(DaggerfallGuildServiceTraining), ReflectionMemberKind.Property, "Guild", InstNonPub),
            new ReflectionMemberSpec(typeof(DaggerfallItemMakerWindow), ReflectionMemberKind.Field, "powersList", InstNonPub),
            new ReflectionMemberSpec(typeof(DaggerfallItemMakerWindow), ReflectionMemberKind.Field, "enchantmentPrimaryPicker", InstNonPub),
            new ReflectionMemberSpec(typeof(DaggerfallItemMakerWindow), ReflectionMemberKind.Field, "enchantmentSecondaryPicker", InstNonPub),
            new ReflectionMemberSpec(typeof(DaggerfallItemMakerWindow), ReflectionMemberKind.Method, "AddEnchantmentSettings", InstNonPub),
            new ReflectionMemberSpec(typeof(DaggerfallItemMakerWindow), ReflectionMemberKind.Method, "Refresh", InstNonPub),
            new ReflectionMemberSpec(typeof(DaggerfallMessageBox), ReflectionMemberKind.Field, "label", InstNonPub),
            new ReflectionMemberSpec(typeof(DaggerfallMessageBox), ReflectionMemberKind.Field, "nextMessageBox", InstNonPub),
            new ReflectionMemberSpec(typeof(ListBox), ReflectionMemberKind.Field, "OnUseSelectedItem", InstNonPub),
            new ReflectionMemberSpec(typeof(BaseScreenComponent), ReflectionMemberKind.Field, "OnMouseClick", InstNonPub),
            new ReflectionMemberSpec(typeof(PlayerGPS), ReflectionMemberKind.Field, "discoveredLocations", InstNonPub),
            new ReflectionMemberSpec(typeof(DaggerfallMissile), ReflectionMemberKind.Field, "impactDetected", InstNonPub),
            new ReflectionMemberSpec(typeof(DaggerfallMissile), ReflectionMemberKind.Field, "impactAssigned", InstNonPub),
            new ReflectionMemberSpec(typeof(Guild), ReflectionMemberKind.Field, "lastRankChange", InstNonPub)
        };

        /// <summary>
        /// Builds the 10 Training Service Overhaul window and main-class reflection specs (Section 8B.3).
        /// </summary>
        internal static ReflectionMemberSpec[] BuildTrainingServiceOverhaulSpecs(Type tsoWinType, Type tsoMainType)
        {
            var specs = new List<ReflectionMemberSpec>();
            if (tsoWinType != null)
            {
                specs.Add(new ReflectionMemberSpec(tsoWinType, ReflectionMemberKind.Property, "SkillToTrain", PubStatic));
                specs.Add(new ReflectionMemberSpec(tsoWinType, ReflectionMemberKind.Method, "CalculateTrainingPrice", PubInst));
                specs.Add(new ReflectionMemberSpec(tsoWinType, ReflectionMemberKind.Method, "CalculateTrainingMaximum", PubInst));
                specs.Add(new ReflectionMemberSpec(tsoWinType, ReflectionMemberKind.Method, "CalculateTrainingAmount", PubInst));
                specs.Add(new ReflectionMemberSpec(tsoWinType, ReflectionMemberKind.Method, "HealthDecreaseAmount", PubInst));
                specs.Add(new ReflectionMemberSpec(tsoWinType, ReflectionMemberKind.Method, "MagickaDecreaseAmount", PubInst));
                specs.Add(new ReflectionMemberSpec(tsoWinType, ReflectionMemberKind.Method, "GetTrainedSkillText", PubInst));
            }
            if (tsoMainType != null)
            {
                specs.Add(new ReflectionMemberSpec(tsoMainType, ReflectionMemberKind.Method, "GetMaxPossibleTrain", PubStatic));
                specs.Add(new ReflectionMemberSpec(tsoMainType, ReflectionMemberKind.Method, "GetHoursPassedTraining", PubStatic));
                specs.Add(new ReflectionMemberSpec(tsoMainType, ReflectionMemberKind.Method, "GetAllowHPMPDamage", PubStatic));
            }
            return specs.ToArray();
        }

        /// <summary>
        /// Evaluates every <see cref="ReflectionMemberSpec"/> in <paramref name="specs"/> via <see cref="CustomSkillTestHarness"/>.
        /// </summary>
        internal static void VerifySpecs(ReflectionMemberSpec[] specs, ref int passed, ref int total, List<string> failures)
        {
            for (int i = 0; i != specs.Length; i++)
            {
                ReflectionMemberSpec s = specs[i];
                if (s.Kind == ReflectionMemberKind.Field)
                    CustomSkillTestHarness.CheckField(s.TargetType, s.MemberName, s.Flags, ref passed, ref total, failures);
                else if (s.Kind == ReflectionMemberKind.Property)
                    CustomSkillTestHarness.CheckProperty(s.TargetType, s.MemberName, s.Flags, ref passed, ref total, failures);
                else
                    CustomSkillTestHarness.CheckMethod(s.TargetType, s.MemberName, s.Flags, ref passed, ref total, failures);
            }
        }
    }
}
