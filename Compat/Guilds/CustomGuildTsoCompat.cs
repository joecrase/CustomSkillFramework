using System;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    public static class CustomGuildTsoCompat
    {
        private const string TSO_WINDOW_FULL_NAME = "DaggerfallWorkshop.Game.UserInterfaceWindows.TrainingServiceOverhaulWindow";
        private const string TSO_MAIN_FULL_NAME = "TrainingServiceOverhaul.TrainingServiceOverhaulMain";

        private static bool reflectionResolved = false;
        private static Type tsoWindowType;
        private static Type tsoMainType;
        private static PropertyInfo skillToTrainProp;
        private static MethodInfo calcPriceMethod;
        private static MethodInfo calcMaxMethod;
        private static MethodInfo calcAmountMethod;
        private static MethodInfo healthDecreaseMethod;
        private static MethodInfo magickaDecreaseMethod;
        private static MethodInfo getTrainedTextMethod;
        private static MethodInfo getMaxPossibleTrainMethod;
        private static MethodInfo getHoursPassedMethod;
        private static MethodInfo getAllowHpMpDamageMethod;

        public static bool IsTrainingServiceOverhaulWindow(DaggerfallGuildServiceTraining trainingWindow)
        {
            if (trainingWindow == null)
                return false;

            Type runtimeType = trainingWindow.GetType();
            if (!reflectionResolved)
                ResolveReflection(runtimeType);

            return tsoWindowType != null && runtimeType == tsoWindowType;
        }

        private static void ResolveReflection(Type runtimeWindowType)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomGuildTsoCompat.ResolveReflection: enter (runtimeWindowType='{runtimeWindowType?.FullName ?? "null"}').");
            reflectionResolved = true;
            if (runtimeWindowType == null || !string.Equals(runtimeWindowType.FullName, TSO_WINDOW_FULL_NAME, StringComparison.Ordinal))
            {
                CustomSkillFrameworkMod.LogTrace("CustomGuildTsoCompat.ResolveReflection: early exit (not TrainingServiceOverhaulWindow).");
                return;
            }

            tsoWindowType = runtimeWindowType;
            tsoMainType = runtimeWindowType.Assembly.GetType(TSO_MAIN_FULL_NAME);

            skillToTrainProp = tsoWindowType.GetProperty("SkillToTrain", BindingFlags.Public | BindingFlags.Static);
            calcPriceMethod = tsoWindowType.GetMethod("CalculateTrainingPrice", BindingFlags.Public | BindingFlags.Instance);
            calcMaxMethod = tsoWindowType.GetMethod("CalculateTrainingMaximum", BindingFlags.Public | BindingFlags.Instance);
            calcAmountMethod = tsoWindowType.GetMethod("CalculateTrainingAmount", BindingFlags.Public | BindingFlags.Instance);
            healthDecreaseMethod = tsoWindowType.GetMethod("HealthDecreaseAmount", BindingFlags.Public | BindingFlags.Instance);
            magickaDecreaseMethod = tsoWindowType.GetMethod("MagickaDecreaseAmount", BindingFlags.Public | BindingFlags.Instance);
            getTrainedTextMethod = tsoWindowType.GetMethod("GetTrainedSkillText", BindingFlags.Public | BindingFlags.Instance);

            if (tsoMainType != null)
            {
                getMaxPossibleTrainMethod = tsoMainType.GetMethod("GetMaxPossibleTrain", BindingFlags.Public | BindingFlags.Static);
                getHoursPassedMethod = tsoMainType.GetMethod("GetHoursPassedTraining", BindingFlags.Public | BindingFlags.Static);
                getAllowHpMpDamageMethod = tsoMainType.GetMethod("GetAllowHPMPDamage", BindingFlags.Public | BindingFlags.Static);
            }

            bool ready = skillToTrainProp != null &&
                         calcPriceMethod != null &&
                         calcMaxMethod != null &&
                         calcAmountMethod != null &&
                         tsoMainType != null;

            CustomSkillFrameworkMod.LogTrace($"CustomGuildTsoCompat.ResolveReflection: exit (ready={ready}).");
            if (!ready)
                tsoWindowType = null;
        }

        private static T WithTsoProxySkill<T>(PlayerEntity playerEntity, short customSkillLevel, Func<T> action)
        {
            const DFCareer.Skills proxySkill = DFCareer.Skills.Centaurian;
            short savedBase = playerEntity.Skills.GetPermanentSkillValue(proxySkill);
            object savedTsoSkill = skillToTrainProp.GetValue(null);

            try
            {
                playerEntity.Skills.SetPermanentSkillValue(proxySkill, customSkillLevel);
                skillToTrainProp.SetValue(null, proxySkill);
                return action();
            }
            finally
            {
                playerEntity.Skills.SetPermanentSkillValue(proxySkill, savedBase);
                skillToTrainProp.SetValue(null, savedTsoSkill);
            }
        }

        public static void HandleCustomSkillTraining(
            IUserInterfaceManager uiManager,
            DaggerfallGuildServiceTraining trainingWindow,
            IGuild guild,
            CustomSkillDefinition customDef,
            GuildCustomSkillBinding binding)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomGuildTsoCompat.HandleCustomSkillTraining: enter (SkillId='{customDef?.SkillId ?? "null"}', DisplayName='{customDef?.DisplayName ?? "null"}').");

            PlayerEntity playerEntity = GameManager.Instance.PlayerEntity;
            int quality = GameManager.Instance.PlayerEnterExit.BuildingDiscoveryData.quality;
            short currentLevel = CustomSkillRegistry.GetSkillLevel(customDef.SkillId);

            int trainingPrice = binding.TrainingPriceOverride >= 0
                ? binding.TrainingPriceOverride
                : WithTsoProxySkill(playerEntity, currentLevel, () =>
                    Mathf.CeilToInt((int)calcPriceMethod.Invoke(trainingWindow, new object[] { quality, playerEntity }) * CustomGuildTrainingConfig.GlobalPriceMultiplier));

            string title = (guild != null && guild.IsMember()) ? guild.GetTitle() : "Stranger";

            DaggerfallMessageBox confirmBox = new DaggerfallMessageBox(uiManager, uiManager.TopWindow);
            TextFile.Token[] confirmTokens = DaggerfallUnity.Instance.TextProvider.CreateTokens(
                TextFile.Formatting.JustifyCenter,
                "For a session in " + customDef.DisplayName + ",",
                "it will cost you " + trainingPrice + " gold.",
                "Still interested, " + title + "?"
            );
            confirmBox.SetTextTokens(confirmTokens, guild);
            confirmBox.AddButton(DaggerfallMessageBox.MessageBoxButtons.Yes);
            confirmBox.AddButton(DaggerfallMessageBox.MessageBoxButtons.No);
            confirmBox.OnButtonClick += (sender, button) =>
            {
                sender.CloseWindow();
                if (button != DaggerfallMessageBox.MessageBoxButtons.Yes)
                {
                    CustomSkillFrameworkMod.LogTrace($"CustomGuildTsoCompat.HandleCustomSkillTraining (OnButtonClick): early exit (player declined training for '{customDef.SkillId}').");
                    return;
                }

                if (playerEntity.GetGoldAmount() < trainingPrice)
                {
                    CustomSkillFrameworkMod.LogTrace($"CustomGuildTsoCompat.HandleCustomSkillTraining (OnButtonClick): early exit (insufficient gold: has={playerEntity.GetGoldAmount()}, needed={trainingPrice}).");
                    DaggerfallUI.MessageBox(454);
                    return;
                }

                int hallCap = binding.TrainingMaxOverride > 0
                    ? binding.TrainingMaxOverride
                    : (CustomGuildTrainingConfig.GlobalTrainingMax ?? (int)calcMaxMethod.Invoke(trainingWindow, new object[] { quality }));

                int maxPossibleTrain = getMaxPossibleTrainMethod != null
                    ? (int)getMaxPossibleTrainMethod.Invoke(null, null)
                    : 100;

                short latestLevel = CustomSkillRegistry.GetSkillLevel(customDef.SkillId);
                if (latestLevel > hallCap)
                {
                    CustomSkillFrameworkMod.LogTrace($"CustomGuildTsoCompat.HandleCustomSkillTraining (OnButtonClick): early exit (skill level {latestLevel} > hallCap {hallCap}, maxPossibleTrain={maxPossibleTrain}).");
                    TextFile.Token[] capTokens = latestLevel < maxPossibleTrain
                        ? DaggerfallUnity.Instance.TextProvider.CreateTokens(
                            TextFile.Formatting.JustifyCenter,
                            "Train you, " + title + "? Ha, you could probably",
                            "teach me a thing or two about " + customDef.DisplayName + "! If you want",
                            "more training, best find a trainer with more experience.",
                            "",
                            "(Max Training Up To " + hallCap + " Here)")
                        : DaggerfallUnity.Instance.TextProvider.CreateTokens(
                            TextFile.Formatting.JustifyCenter,
                            "It seems the student has become the master, " + title + ". There is nothing",
                            "more I can teach you. A true master in " + customDef.DisplayName,
                            "does not bother with theory their whole life. They",
                            "put those theories to practice and become innovators.",
                            "Now get out there and become a real master, " + title + "!",
                            "",
                            "(Can't Be Trained Further Than " + maxPossibleTrain + " In This Skill)");

                    DaggerfallMessageBox capBox = new DaggerfallMessageBox(uiManager, uiManager.TopWindow);
                    capBox.SetTextTokens(capTokens, guild);
                    capBox.ClickAnywhereToClose = true;
                    capBox.Show();
                    return;
                }

                int hours = binding.HoursPassedOverride >= 0f
                    ? Mathf.RoundToInt(binding.HoursPassedOverride)
                    : (getHoursPassedMethod != null ? (int)getHoursPassedMethod.Invoke(null, null) : 3);

                DaggerfallDateTime now = DaggerfallUnity.Instance.WorldTime.Now;
                playerEntity.TimeOfLastSkillTraining = now.ToClassicDaggerfallTime();
                if (hours > 0)
                    now.RaiseTime(3600 * hours);

                playerEntity.DeductGoldAmount(trainingPrice);

                bool allowHpMpDamage = getAllowHpMpDamageMethod != null && (bool)getAllowHpMpDamageMethod.Invoke(null, null);
                bool reduceHealth = false;
                bool reduceMagicka = false;
                int fatigueMultiplier = 11;
                switch (customDef.GoverningStat)
                {
                    case DFCareer.Stats.Agility:
                    case DFCareer.Stats.Speed:
                        fatigueMultiplier = 15;
                        break;
                    case DFCareer.Stats.Strength:
                    case DFCareer.Stats.Endurance:
                        reduceHealth = true;
                        fatigueMultiplier = 12;
                        break;
                    case DFCareer.Stats.Intelligence:
                    case DFCareer.Stats.Willpower:
                        reduceMagicka = true;
                        fatigueMultiplier = 9;
                        break;
                }
                if (allowHpMpDamage && reduceHealth && healthDecreaseMethod != null)
                {
                    int hpLoss = (int)healthDecreaseMethod.Invoke(trainingWindow, new object[] { playerEntity });
                    if (hpLoss > 0)
                        playerEntity.DecreaseHealth(hpLoss);
                }
                if (allowHpMpDamage && reduceMagicka && magickaDecreaseMethod != null)
                {
                    int mpLoss = (int)magickaDecreaseMethod.Invoke(trainingWindow, new object[] { playerEntity });
                    if (mpLoss > 0)
                        playerEntity.DecreaseMagicka(mpLoss);
                }
                int fatigueCost = binding.FatigueCostOverride >= 0 ? binding.FatigueCostOverride : (fatigueMultiplier * 180);
                if (fatigueCost > 0)
                    playerEntity.DecreaseFatigue(fatigueCost);
                playerEntity.TallySkill(DFCareer.Skills.Mercantile, (short)(Mathf.FloorToInt(trainingPrice / 400f) + 1));
                int rawGain = WithTsoProxySkill(playerEntity, latestLevel, () =>
                (int)calcAmountMethod.Invoke(trainingWindow, new object[] { quality, playerEntity }));
                short finalTally = (short)Mathf.Max(1, Mathf.RoundToInt(rawGain * customDef.AdvancementMultiplier));
                CustomSkillFrameworkMod.LogTrace($"CustomGuildTsoCompat.HandleCustomSkillTraining (OnButtonClick): trained '{customDef.SkillId}' ({customDef.DisplayName}), price={trainingPrice}g, quality={quality}, hours={hours}, tally=+{finalTally}.");
                CustomSkillRegistry.TallySkill(customDef.SkillId, finalTally);
                TextFile.Token[] doneTokens = getTrainedTextMethod != null
                ? (TextFile.Token[])getTrainedTextMethod.Invoke(trainingWindow, null)
                : DaggerfallUnity.Instance.TextProvider.GetRandomTokens(DaggerfallGuildServiceTraining.TrainSkillId);
                DaggerfallMessageBox doneBox = new DaggerfallMessageBox(uiManager, uiManager.TopWindow);
                doneBox.SetTextTokens(doneTokens);
                doneBox.ClickAnywhereToClose = true;
                doneBox.Show();
            };
            confirmBox.Show();
            CustomSkillFrameworkMod.LogTrace($"CustomGuildTsoCompat.HandleCustomSkillTraining: exit (confirmation prompt shown for '{customDef.SkillId}', price={trainingPrice}g).");
        }

    }
}