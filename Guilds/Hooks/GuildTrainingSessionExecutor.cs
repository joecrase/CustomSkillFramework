using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Payload tag attached to injected custom skill items inside a guild training
    /// <see cref="DaggerfallListPickerWindow"/>.
    /// </summary>
    internal sealed class CustomTrainingEntry
    {
        public GuildCustomSkillBinding Binding;
        public CustomSkillDefinition Definition;
        public IGuild Guild;
        public DaggerfallGuildServiceTraining TrainingWindow;
    }

    /// <summary>
    /// Validates and executes custom skill guild training sessions—handling locked-skill popups,
    /// <c>TrainingServiceOverhaul</c> delegation, vanilla cooldown/cap/gold checks, time &amp;
    /// fatigue deduction, tally awards, and <c>OnGuildTrained</c> event dispatch.
    /// </summary>
    internal static class GuildTrainingSessionExecutor
    {
        private const int TOO_SKILLED_TO_TRAIN_TEXT_ID = 4022;
        private const int TRAIN_SKILL_TOO_MANY_TIMES_TEXT_ID = 4023;
        private const int NOT_ENOUGH_GOLD_TEXT_ID = 454;
        private const uint TRAINING_COOLDOWN_MINUTES = 720;
        private const string DEFAULT_LOCKED_TRAINING_MSG = "You haven't even learned the basics to begin serious training.";

        /// <summary>
        /// Executes a guild training session for the selected <paramref name="entry"/>.
        /// </summary>
        /// <param name="entry">The selected custom skill training entry.</param>
        internal static void Execute(CustomTrainingEntry entry)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
            {
                CustomSkillFrameworkMod.LogTrace(
                    $"GuildTrainingSessionExecutor.Execute: enter (SkillId='{entry?.Definition?.SkillId ?? "null"}', DisplayName='{entry?.Definition?.DisplayName ?? "null"}', guild='{entry?.Guild?.GetGuildName() ?? "null"}').");
            }

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null || entry == null)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("GuildTrainingSessionExecutor.Execute: early exit (player or entry is null).");
                return;
            }

            if (!SkillUnlockManager.IsSkillUnlocked(entry.Definition.SkillId))
            {
                ShowLockedSkillMessageBox(entry.Definition);
                return;
            }

            if (TryDelegateToTso(entry))
                return;

            if (!ValidateTrainingPreconditions(player, entry, out int trainingCost, out int maxTrainingCap))
                return;

            ApplyTrainingSession(player, entry, trainingCost, maxTrainingCap);
        }

        private static void ShowLockedSkillMessageBox(CustomSkillDefinition definition)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"GuildTrainingSessionExecutor.Execute: early exit (skill '{definition.SkillId}' is locked).");

            string rawMsg = !string.IsNullOrWhiteSpace(definition.LockedGuildTrainingMessage)
                ? definition.LockedGuildTrainingMessage
                : DEFAULT_LOCKED_TRAINING_MSG;
            string formattedMsg = rawMsg.Contains("%s")
                ? rawMsg.Replace("%s", definition.DisplayName)
                : rawMsg;

            var lockedBox = new DaggerfallMessageBox(DaggerfallUI.UIManager, DaggerfallUI.UIManager.TopWindow);
            lockedBox.SetText(formattedMsg);
            lockedBox.ClickAnywhereToClose = true;
            lockedBox.Show();
        }

        private static bool TryDelegateToTso(CustomTrainingEntry entry)
        {
            if (entry.TrainingWindow == null || !CustomGuildTsoCompat.IsTrainingServiceOverhaulWindow(entry.TrainingWindow))
                return false;

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"GuildTrainingSessionExecutor.Execute: delegating to TrainingServiceOverhaul for '{entry.Definition.SkillId}'.");

            CustomGuildTsoCompat.HandleCustomSkillTraining(
                DaggerfallUI.UIManager,
                entry.TrainingWindow,
                entry.Guild,
                entry.Definition,
                entry.Binding);
            SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_GUILD_TRAINED, 1);

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("GuildTrainingSessionExecutor.Execute: exit (delegated to TSO).");
            return true;
        }

        private static bool ValidateTrainingPreconditions(
            PlayerEntity player,
            CustomTrainingEntry entry,
            out int trainingCost,
            out int maxTrainingCap)
        {
            trainingCost = 0;
            maxTrainingCap = CustomGuildRegistry.GetEffectiveMaxTrainingSkill(entry.Binding, entry.Guild);

            DaggerfallDateTime now = DaggerfallUnity.Instance.WorldTime.Now;
            uint elapsedTrainMinutes = now.ToClassicDaggerfallTime() - player.TimeOfLastSkillTraining;
            if (elapsedTrainMinutes < TRAINING_COOLDOWN_MINUTES)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"GuildTrainingSessionExecutor.Execute: early exit (cooldown active: elapsedMinutes={elapsedTrainMinutes} < {TRAINING_COOLDOWN_MINUTES}).");
                ShowRscMessageBox(TRAIN_SKILL_TOO_MANY_TIMES_TEXT_ID);
                return false;
            }

            short currentSkillValue = CustomSkillRegistry.GetSkillLevel(entry.Definition.SkillId);
            if (currentSkillValue > maxTrainingCap)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"GuildTrainingSessionExecutor.Execute: early exit (skill level {currentSkillValue} > maxTrainingCap {maxTrainingCap}).");
                ShowRscMessageBox(TOO_SKILLED_TO_TRAIN_TEXT_ID);
                return false;
            }

            int vanillaBasePrice = entry.Guild != null
                ? entry.Guild.GetTrainingPrice()
                : (Guild.memberTrainingCost * Mathf.Max(1, player.Level));
            trainingCost = entry.Binding.TrainingPriceOverride >= 0
                ? entry.Binding.TrainingPriceOverride
                : Mathf.Max(0, Mathf.CeilToInt(vanillaBasePrice * CustomGuildTrainingConfig.GlobalPriceMultiplier));

            if (player.GetGoldAmount() < trainingCost)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"GuildTrainingSessionExecutor.Execute: early exit (insufficient gold: has={player.GetGoldAmount()}, cost={trainingCost}).");
                ShowRscMessageBox(NOT_ENOUGH_GOLD_TEXT_ID);
                return false;
            }

            return true;
        }

        private static void ApplyTrainingSession(
            PlayerEntity player,
            CustomTrainingEntry entry,
            int trainingCost,
            int maxTrainingCap)
        {
            int trainingHours = entry.Binding.HoursPassedOverride >= 0f
                ? Mathf.Max(0, Mathf.RoundToInt(entry.Binding.HoursPassedOverride))
                : Mathf.Max(0, CustomGuildTrainingConfig.TrainingHours);
            int fatigueLoss = entry.Binding.FatigueCostOverride >= 0
                ? entry.Binding.FatigueCostOverride
                : (PlayerEntity.DefaultFatigueLoss * 60 * trainingHours);

            player.DeductGoldAmount(trainingCost);
            player.TimeOfLastSkillTraining = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();
            if (trainingHours > 0)
                DaggerfallUnity.Instance.WorldTime.Now.RaiseTime(DaggerfallDateTime.SecondsPerHour * trainingHours);
            if (fatigueLoss > 0)
                player.DecreaseFatigue(fatigueLoss);

            int tallyAward = Random.Range(CustomGuildTrainingConfig.MinTallyAmount, CustomGuildTrainingConfig.MaxTallyAmount + 1);
            CustomSkillRegistry.TallySkill(entry.Definition.SkillId, (short)tallyAward);
            SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_GUILD_TRAINED, 1);
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);

            if (CustomSkillFrameworkMod.VerboseLogging)
            {
                CustomSkillFrameworkMod.LogTrace(
                    $"GuildTrainingSessionExecutor.Execute: exit (SkillId='{entry.Definition.SkillId}', +{tallyAward} uses, cost={trainingCost}g, cap={maxTrainingCap}, hours={trainingHours}).");
            }
        }

        private static void ShowRscMessageBox(int textId)
        {
            TextFile.Token[] tokens = DaggerfallUnity.Instance.TextProvider.GetRSCTokens(textId);
            if (tokens == null || tokens.Length == 0)
                return;

            var box = new DaggerfallMessageBox(DaggerfallUI.UIManager, DaggerfallUI.UIManager.TopWindow);
            box.SetTextTokens(tokens);
            box.ClickAnywhereToClose = true;
            box.Show();
        }
    }
}
