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

        /// <summary>
        /// Determines whether the provided guild training window instance is a
        /// <c>TrainingServiceOverhaulWindow</c> subclass and lazily caches its reflection bindings.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Reflection discovery runs at most once per session on the first non-null training window
        /// encountered. Subsequent calls compare runtime types directly against the cached
        /// <see cref="Type"/> reference without additional reflection overhead.
        /// </para>
        /// </remarks>
        /// <param name="trainingWindow">
        /// The active guild training window instance to inspect. May be <see langword="null"/>.
        /// </param>
        /// <returns>
        /// <see langword="true"/> if <paramref name="trainingWindow"/> is an instance of Training Service
        /// Overhaul's window type and all required reflection members resolved cleanly; otherwise,
        /// <see langword="false"/>.
        /// </returns>
        /// <seealso cref="ResolveReflection"/>
        /// <seealso cref="HandleCustomSkillTraining"/>
        public static bool IsTrainingServiceOverhaulWindow(DaggerfallGuildServiceTraining trainingWindow)
        {
            if (trainingWindow == null)
                return false;

            Type runtimeType = trainingWindow.GetType();
            if (!reflectionResolved)
                ResolveReflection(runtimeType);

            return tsoWindowType != null && runtimeType == tsoWindowType;
        }

        /// <summary>
        /// Resolves and caches all reflection <see cref="PropertyInfo"/> and <see cref="MethodInfo"/>
        /// handles from <c>TrainingServiceOverhaulWindow</c> and <c>TrainingServiceOverhaulMain</c>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Sets <see cref="reflectionResolved"/> to <see langword="true"/> unconditionally so missing
        /// or incompatible TSO versions are not re-probed on every window open. If any essential
        /// pricing, cap, or skill-gain member is missing, <see cref="tsoWindowType"/> is cleared to
        /// <see langword="null"/> so callers fall back to vanilla guild training behavior.
        /// </para>
        /// </remarks>
        /// <param name="runtimeWindowType">
        /// The runtime <see cref="Type"/> of the training window being inspected.
        /// </param>
        /// <seealso cref="IsTrainingServiceOverhaulWindow"/>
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
            Type tsoMainType = runtimeWindowType.Assembly.GetType(TSO_MAIN_FULL_NAME);

            // Core TSO window members used for pricing, hall caps, skill gain, and optional HP/MP training drain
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

            // Require all essential pricing/cap/gain hooks before enabling TSO delegation
            bool ready = skillToTrainProp != null &&
                         calcPriceMethod != null &&
                         calcMaxMethod != null &&
                         calcAmountMethod != null &&
                         tsoMainType != null;

            CustomSkillFrameworkMod.LogTrace($"CustomGuildTsoCompat.ResolveReflection: exit (ready={ready}).");
            if (!ready)
                tsoWindowType = null;
        }

        /// <summary>
        /// Temporarily mirrors a custom skill's permanent level onto a vanilla proxy skill
        /// (<see cref="DFCareer.Skills.Centaurian"/>) while invoking a Training Service Overhaul calculation.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Training Service Overhaul's pricing and skill-gain methods read the static
        /// <c>SkillToTrain</c> property (typed as <see cref="DFCareer.Skills"/>) and query the player's
        /// permanent skill value for that enum. Mirroring the custom skill's level onto a proxy slot
        /// allows TSO's native formulas to execute unmodified while restoring both the player's
        /// underlying proxy skill value and TSO's <c>SkillToTrain</c> state in a <see langword="finally"/> block.
        /// </para>
        /// </remarks>
        /// <typeparam name="T">
        /// The return type produced by the TSO calculation delegate.
        /// </typeparam>
        /// <param name="playerEntity">
        /// The active <see cref="PlayerEntity"/> whose proxy skill slot is temporarily mirrored.
        /// </param>
        /// <param name="customSkillLevel">
        /// The current permanent level of the custom skill being priced or trained.
        /// </param>
        /// <param name="action">
        /// The delegate invoking TSO's reflected pricing or skill-gain method.
        /// </param>
        /// <returns>
        /// The value returned by <paramref name="action"/>.
        /// </returns>
        /// <seealso cref="HandleCustomSkillTraining"/>
        /// <seealso cref="ExecuteConfirmedTsoTraining"/>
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
                // Always restore both the player's underlying proxy skill value and TSO's active skill property
                playerEntity.Skills.SetPermanentSkillValue(proxySkill, savedBase);
                skillToTrainProp.SetValue(null, savedTsoSkill);
            }
        }

        /// <summary>
        /// Encapsulates the resolved UI, guild, player, pricing, and binding state for a single
        /// Training Service Overhaul custom-skill confirmation session.
        /// </summary>
        private sealed class TsoTrainingSessionContext
        {
            public IUserInterfaceManager UiManager;
            public DaggerfallGuildServiceTraining TrainingWindow;
            public IGuild Guild;
            public CustomSkillDefinition CustomDef;
            public GuildCustomSkillBinding Binding;
            public PlayerEntity Player;
            public int Quality;
            public int TrainingPrice;
            public string Title;
        }

        /// <summary>
        /// Calculates the Training Service Overhaul session price for a custom skill, displays the
        /// confirmation prompt, and delegates confirmed sessions to <see cref="ExecuteConfirmedTsoTraining"/>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// If <see cref="GuildCustomSkillBinding.TrainingPriceOverride"/> is non-negative, that fixed
        /// gold cost is used directly; otherwise, TSO's <c>CalculateTrainingPrice</c> is invoked via
        /// <see cref="WithTsoProxySkill{T}"/> and scaled by <see cref="CustomGuildTrainingConfig.GlobalPriceMultiplier"/>.
        /// </para>
        /// </remarks>
        /// <param name="uiManager">
        /// The active UI manager used to push confirmation and feedback message boxes.
        /// </param>
        /// <param name="trainingWindow">
        /// The active <c>TrainingServiceOverhaulWindow</c> instance handling the service interaction.
        /// </param>
        /// <param name="guild">
        /// The guild offering training, or <see langword="null"/> for non-guild trainers.
        /// </param>
        /// <param name="customDef">
        /// The <see cref="CustomSkillDefinition"/> metadata for the skill selected for training.
        /// </param>
        /// <param name="binding">
        /// The <see cref="GuildCustomSkillBinding"/> specifying overrides for price, cap, hours, and fatigue.
        /// </param>
        /// <seealso cref="IsTrainingServiceOverhaulWindow"/>
        /// <seealso cref="ExecuteConfirmedTsoTraining"/>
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

            // Use binding price override if specified; otherwise delegate pricing to TSO via the proxy skill
            int trainingPrice = binding.TrainingPriceOverride >= 0
                ? binding.TrainingPriceOverride
                : WithTsoProxySkill(playerEntity, currentLevel, () =>
                    Mathf.CeilToInt((int)calcPriceMethod.Invoke(trainingWindow, new object[] { quality, playerEntity }) * CustomGuildTrainingConfig.GlobalPriceMultiplier));

            string title = (guild != null && guild.IsMember()) ? guild.GetTitle() : "Stranger";

            var session = new TsoTrainingSessionContext
            {
                UiManager = uiManager,
                TrainingWindow = trainingWindow,
                Guild = guild,
                CustomDef = customDef,
                Binding = binding,
                Player = playerEntity,
                Quality = quality,
                TrainingPrice = trainingPrice,
                Title = title
            };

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

                ExecuteConfirmedTsoTraining(session);
            };
            confirmBox.Show();
            CustomSkillFrameworkMod.LogTrace($"CustomGuildTsoCompat.HandleCustomSkillTraining: exit (confirmation prompt shown for '{customDef.SkillId}', price={trainingPrice}g).");
        }

        /// <summary>
        /// Executes a player-confirmed Training Service Overhaul training session for a custom skill.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Validates that the player has sufficient gold (displaying vanilla message <c>454</c> if short)
        /// and checks the latest custom skill level against the hall's training cap before advancing time,
        /// deducting gold/vitals, tallying skill progress, and presenting TSO's completion dialog.
        /// </para>
        /// </remarks>
        /// <param name="session">
        /// The <see cref="TsoTrainingSessionContext"/> captured when the confirmation prompt was opened.
        /// </param>
        /// <seealso cref="ShowTsoTrainingCapReachedBox"/>
        /// <seealso cref="ApplyTsoTrainingCostsAndVitals"/>
        private static void ExecuteConfirmedTsoTraining(TsoTrainingSessionContext session)
        {
            if (session.Player.GetGoldAmount() < session.TrainingPrice)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomGuildTsoCompat.HandleCustomSkillTraining (OnButtonClick): early exit (insufficient gold: has={session.Player.GetGoldAmount()}, needed={session.TrainingPrice}).");
                DaggerfallUI.MessageBox(454);
                return;
            }

            int hallCap = session.Binding.TrainingMaxOverride > 0
                ? session.Binding.TrainingMaxOverride
                : (CustomGuildTrainingConfig.GlobalTrainingMax ?? (int)calcMaxMethod.Invoke(session.TrainingWindow, new object[] { session.Quality }));

            int maxPossibleTrain = getMaxPossibleTrainMethod != null
                ? (int)getMaxPossibleTrainMethod.Invoke(null, null)
                : 100;

            short latestLevel = CustomSkillRegistry.GetSkillLevel(session.CustomDef.SkillId);
            if (latestLevel > hallCap)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomGuildTsoCompat.HandleCustomSkillTraining (OnButtonClick): early exit (skill level {latestLevel} > hallCap {hallCap}, maxPossibleTrain={maxPossibleTrain}).");
                ShowTsoTrainingCapReachedBox(session, hallCap, latestLevel, maxPossibleTrain);
                return;
            }

            int hours = ResolveTsoTrainingHours(session.Binding);
            ApplyTsoTrainingCostsAndVitals(session, hours);

            // Compute TSO's raw tally gain via proxy skill, then scale by the custom skill's advancement multiplier
            int rawGain = WithTsoProxySkill(session.Player, latestLevel, () =>
                (int)calcAmountMethod.Invoke(session.TrainingWindow, new object[] { session.Quality, session.Player }));
            short finalTally = (short)Mathf.Max(1, Mathf.RoundToInt(rawGain * session.CustomDef.AdvancementMultiplier));
            CustomSkillFrameworkMod.LogTrace($"CustomGuildTsoCompat.HandleCustomSkillTraining (OnButtonClick): trained '{session.CustomDef.SkillId}' ({session.CustomDef.DisplayName}), price={session.TrainingPrice}g, quality={session.Quality}, hours={hours}, tally=+{finalTally}.");
            CustomSkillRegistry.TallySkill(session.CustomDef.SkillId, finalTally);

            TextFile.Token[] doneTokens = getTrainedTextMethod != null
                ? (TextFile.Token[])getTrainedTextMethod.Invoke(session.TrainingWindow, null)
                : DaggerfallUnity.Instance.TextProvider.GetRandomTokens(DaggerfallGuildServiceTraining.TrainSkillId);
            DaggerfallMessageBox doneBox = new DaggerfallMessageBox(session.UiManager, session.UiManager.TopWindow);
            doneBox.SetTextTokens(doneTokens);
            doneBox.ClickAnywhereToClose = true;
            doneBox.Show();
        }

        /// <summary>
        /// Displays Training Service Overhaul's cap-reached message box when the player's custom skill
        /// level already exceeds the trainer's maximum allowed level.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Renders the standard trainer-limit message when <paramref name="latestLevel"/> is below
        /// <paramref name="maxPossibleTrain"/>, or TSO's master-level message once the global ceiling
        /// has been reached.
        /// </para>
        /// </remarks>
        /// <param name="session">
        /// The active <see cref="TsoTrainingSessionContext"/> providing UI, guild, title, and skill metadata.
        /// </param>
        /// <param name="hallCap">
        /// The maximum skill level this specific trainer or guild hall can train up to.
        /// </param>
        /// <param name="latestLevel">
        /// The player's current permanent level in the custom skill.
        /// </param>
        /// <param name="maxPossibleTrain">
        /// TSO's global maximum trainable skill level across all trainers (defaults to <c>100</c>).
        /// </param>
        /// <seealso cref="ExecuteConfirmedTsoTraining"/>
        private static void ShowTsoTrainingCapReachedBox(
            TsoTrainingSessionContext session,
            int hallCap,
            short latestLevel,
            int maxPossibleTrain)
        {
            TextFile.Token[] capTokens = latestLevel < maxPossibleTrain
                ? DaggerfallUnity.Instance.TextProvider.CreateTokens(
                    TextFile.Formatting.JustifyCenter,
                    "Train you, " + session.Title + "? Ha, you could probably",
                    "teach me a thing or two about " + session.CustomDef.DisplayName + "! If you want",
                    "more training, best find a trainer with more experience.",
                    "",
                    "(Max Training Up To " + hallCap + " Here)")
                : DaggerfallUnity.Instance.TextProvider.CreateTokens(
                    TextFile.Formatting.JustifyCenter,
                    "It seems the student has become the master, " + session.Title + ". There is nothing",
                    "more I can teach you. A true master in " + session.CustomDef.DisplayName,
                    "does not bother with theory their whole life. They",
                    "put those theories to practice and become innovators.",
                    "Now get out there and become a real master, " + session.Title + "!",
                    "",
                    "(Can't Be Trained Further Than " + maxPossibleTrain + " In This Skill)");

            DaggerfallMessageBox capBox = new DaggerfallMessageBox(session.UiManager, session.UiManager.TopWindow);
            capBox.SetTextTokens(capTokens, session.Guild);
            capBox.ClickAnywhereToClose = true;
            capBox.Show();
        }

        /// <summary>
        /// Resolves the number of in-game hours elapsed by a Training Service Overhaul session.
        /// </summary>
        /// <param name="binding">
        /// The <see cref="GuildCustomSkillBinding"/> whose <see cref="GuildCustomSkillBinding.HoursPassedOverride"/>
        /// takes precedence when non-negative.
        /// </param>
        /// <returns>
        /// The rounded override hours if specified; otherwise TSO's configured <c>GetHoursPassedTraining</c>
        /// value, or <c>3</c> hours if unavailable.
        /// </returns>
        /// <seealso cref="ApplyTsoTrainingCostsAndVitals"/>
        private static int ResolveTsoTrainingHours(GuildCustomSkillBinding binding)
        {
            if (binding.HoursPassedOverride >= 0f)
                return Mathf.RoundToInt(binding.HoursPassedOverride);
            if (getHoursPassedMethod != null)
                return (int)getHoursPassedMethod.Invoke(null, null);
            return 3;
        }

        /// <summary>
        /// Applies all side effects of a completed Training Service Overhaul session to world time and player vitals.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Updates <see cref="PlayerEntity.TimeOfLastSkillTraining"/>, advances world time by
        /// <paramref name="hours"/>, deducts <see cref="TsoTrainingSessionContext.TrainingPrice"/> gold,
        /// applies optional TSO health/magicka drains and fatigue cost based on the skill's governing
        /// attribute, and tallies <see cref="DFCareer.Skills.Mercantile"/>.
        /// </para>
        /// </remarks>
        /// <param name="session">
        /// The <see cref="TsoTrainingSessionContext"/> containing the player, window, binding, and price.
        /// </param>
        /// <param name="hours">
        /// The resolved duration of the training session in in-game hours.
        /// </param>
        /// <seealso cref="ResolveTsoTrainingHours"/>
        /// <seealso cref="GetTsoStatTrainingModifiers"/>
        private static void ApplyTsoTrainingCostsAndVitals(TsoTrainingSessionContext session, int hours)
        {
            DaggerfallDateTime now = DaggerfallUnity.Instance.WorldTime.Now;
            session.Player.TimeOfLastSkillTraining = now.ToClassicDaggerfallTime();
            if (hours > 0)
                now.RaiseTime(3600 * hours);

            session.Player.DeductGoldAmount(session.TrainingPrice);

            bool allowHpMpDamage = getAllowHpMpDamageMethod != null && (bool)getAllowHpMpDamageMethod.Invoke(null, null);
            GetTsoStatTrainingModifiers(session.CustomDef.GoverningStat, out bool reduceHealth, out bool reduceMagicka, out int fatigueMultiplier);

            // Physical governing stats (Strength/Endurance) may drain HP; mental stats (Intelligence/Willpower) may drain Magicka
            if (allowHpMpDamage && reduceHealth && healthDecreaseMethod != null)
            {
                int hpLoss = (int)healthDecreaseMethod.Invoke(session.TrainingWindow, new object[] { session.Player });
                if (hpLoss > 0)
                    session.Player.DecreaseHealth(hpLoss);
            }
            if (allowHpMpDamage && reduceMagicka && magickaDecreaseMethod != null)
            {
                int mpLoss = (int)magickaDecreaseMethod.Invoke(session.TrainingWindow, new object[] { session.Player });
                if (mpLoss > 0)
                    session.Player.DecreaseMagicka(mpLoss);
            }

            int fatigueCost = session.Binding.FatigueCostOverride >= 0 ? session.Binding.FatigueCostOverride : (fatigueMultiplier * 180);
            if (fatigueCost > 0)
                session.Player.DecreaseFatigue(fatigueCost);

            session.Player.TallySkill(DFCareer.Skills.Mercantile, (short)(Mathf.FloorToInt(session.TrainingPrice / 400f) + 1));
        }

        /// <summary>
        /// Maps a custom skill's governing attribute to Training Service Overhaul's health drain flag,
        /// magicka drain flag, and fatigue cost multiplier.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Mirrors TSO's attribute-category rules: <see cref="DFCareer.Stats.Agility"/> and
        /// <see cref="DFCareer.Stats.Speed"/> increase fatigue cost (<c>15x</c>);
        /// <see cref="DFCareer.Stats.Strength"/> and <see cref="DFCareer.Stats.Endurance"/> enable health
        /// drain (<c>12x</c> fatigue); <see cref="DFCareer.Stats.Intelligence"/> and
        /// <see cref="DFCareer.Stats.Willpower"/> enable magicka drain (<c>9x</c> fatigue); all other
        /// stats use the baseline <c>11x</c> fatigue multiplier with no HP/MP drain.
        /// </para>
        /// </remarks>
        /// <param name="governingStat">
        /// The <see cref="DFCareer.Stats"/> governing attribute of the custom skill being trained.
        /// </param>
        /// <param name="reduceHealth">
        /// Set to <see langword="true"/> when physical training may reduce player health.
        /// </param>
        /// <param name="reduceMagicka">
        /// Set to <see langword="true"/> when mental training may reduce player magicka.
        /// </param>
        /// <param name="fatigueMultiplier">
        /// Receives the TSO fatigue multiplier (multiplied by <c>180</c> when no override is configured).
        /// </param>
        /// <seealso cref="ApplyTsoTrainingCostsAndVitals"/>
        private static void GetTsoStatTrainingModifiers(
            DFCareer.Stats governingStat,
            out bool reduceHealth,
            out bool reduceMagicka,
            out int fatigueMultiplier)
        {
            reduceHealth = false;
            reduceMagicka = false;
            fatigueMultiplier = 11;

            switch (governingStat)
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
        }
    }
}