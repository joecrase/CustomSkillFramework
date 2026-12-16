using System;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    public static class CustomSkillPenwickCompat
    {
        private const string SETTINGS_SECTION_ADVANCEMENT = "Advancement";

        private const int DefaultSkillPerLevel = 15;

        private static bool detectionDone = false;
        private static bool isGoverningAttributesActive = false;
        private static int skillPerLevel = DefaultSkillPerLevel;
        internal static bool? ForceGoverningAttributesForTest { get; set; }

        public static bool IsGoverningAttributesActive
        {
            get
            {
                if (ForceGoverningAttributesForTest.HasValue)
                    return ForceGoverningAttributesForTest.Value;
                if (!detectionDone)
                    DetectPenwickPapers();
                return isGoverningAttributesActive;
            }
        }


        public static int SkillPerLevel
        {
            get
            {
                if (!detectionDone)
                    DetectPenwickPapers();
                return skillPerLevel;
            }
        }

        public static void DetectPenwickPapers()
        {
            CustomSkillFrameworkMod.LogTrace("CustomSkillPenwickCompat.DetectPenwickPapers: enter.");
            detectionDone = true;
            isGoverningAttributesActive = false;
            skillPerLevel = DefaultSkillPerLevel;

            Mod penwickMod = ModCompatHelper.FindEnabledMod(null, ModCompatKeys.MOD_PENWICK_PAPERS, "Penwick");
            if (penwickMod == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillPenwickCompat.DetectPenwickPapers: early exit (The Penwick Papers not enabled).");
                return;
            }

            try
            {
                if (ModCompatHelper.TryGetSettings(penwickMod, out var settings))
                {
                    isGoverningAttributesActive = settings.GetBool(SETTINGS_SECTION_ADVANCEMENT, ModCompatKeys.PENWICK_SETTING_GOVERNING_ATTRIBUTES);
                    if (isGoverningAttributesActive)
                    {
                        int configuredSkillPerLevel = settings.GetInt(SETTINGS_SECTION_ADVANCEMENT, ModCompatKeys.PENWICK_SETTING_SKILL_PER_LEVEL);
                        if (configuredSkillPerLevel > 0)
                            skillPerLevel = configuredSkillPerLevel;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[CustomSkillFramework] Failed to read The Penwick Papers settings: " + ex.Message);
            }

            CustomSkillFrameworkMod.LogTrace(
                $"CustomSkillPenwickCompat.DetectPenwickPapers: exit (GoverningAttributes={isGoverningAttributesActive}, SkillPerLevel={skillPerLevel})."
            );
        }


        public static void ResetCache()
        {
            CustomSkillFrameworkMod.LogTrace("CustomSkillPenwickCompat.ResetCache: enter.");
            detectionDone = false;
            isGoverningAttributesActive = false;
            skillPerLevel = DefaultSkillPerLevel;
            CustomSkillFrameworkMod.LogTrace("CustomSkillPenwickCompat.ResetCache: exit.");
        }


        public static bool TryCalculateTalliesNeeded(
            CustomSkillDefinition def,
            CustomSkillState state,
            PlayerEntity player,
            out int talliesNeeded)
        {
            talliesNeeded = 1;
            if (!IsGoverningAttributesActive || def == null || state == null || player == null)
                return false;

            float skillAdvMult = (!float.IsNaN(def.AdvancementMultiplier) && !float.IsInfinity(def.AdvancementMultiplier) && def.AdvancementMultiplier > 0f)
                ? def.AdvancementMultiplier
                : 1.0f;
            float careerAdvMult = (player.Career != null && !float.IsNaN(player.Career.AdvancementMultiplier) && !float.IsInfinity(player.Career.AdvancementMultiplier) && player.Career.AdvancementMultiplier > 0f)
                ? player.Career.AdvancementMultiplier
                : 1.0f;
            int playerLevel = Mathf.Max(1, player.Level);

            double levelMod = Math.Pow(1.04, playerLevel);
            double basic = (state.Level * skillAdvMult * careerAdvMult * levelMod * 2.0 / 5.0) + 1.0;

            double governingAttributeMultiplier = 1.0;
            double exceedingGoverningAttributeMultiplier = 1.0;

            if (def.GoverningStat != DFCareer.Stats.None)
            {
                float statValue = Mathf.Clamp(player.Stats.GetPermanentStatValue(def.GoverningStat), 10, 100);
                governingAttributeMultiplier = 1.0 / Math.Sqrt((statValue - 9.0f) / 50.0f);
                if (state.Level >= statValue)
                    exceedingGoverningAttributeMultiplier = 2.0;
            }

            double total = basic * governingAttributeMultiplier * exceedingGoverningAttributeMultiplier;
            talliesNeeded = Mathf.Max(1, (int)Math.Floor(total));
            return true;
        }

    }
}
