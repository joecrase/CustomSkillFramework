using System;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Lightweight per-frame <see cref="MonoBehaviour"/> driver attached to the mod's host
    /// <see cref="GameObject"/> to poll class-creation summary synchronization and periodic
    /// custom-skill advancement checks.
    /// </summary>
    /// <seealso cref="CustomSkillAdvancementSystem"/>
    public class CustomSkillAdvancementTicker : MonoBehaviour
    {
        /// <summary>
        /// Polls class-creation summary UI synchronization and triggers periodic custom-skill
        /// advancement evaluations whenever a save load is not actively in progress.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Intentionally emits no per-frame trace logs unless a state gate actually triggers inside
        /// <see cref="CustomSkillAdvancementSystem.TickAdvancementCheck"/>.
        /// </para>
        /// </remarks>
        private void Update()
        {
            CustomClassCreationHook.TickSummaryScreenSync();

            if (SaveLoadManager.Instance != null && SaveLoadManager.Instance.LoadInProgress)
                return;

            CustomSkillAdvancementSystem.TickAdvancementCheck();
        }
    }

    /// <summary>
    /// Evaluates accumulated custom-skill uses against advancement thresholds after rest, loitering,
    /// or 6-hour world-time intervals, enforcing Daggerfall's mastery caps (<c>95%</c> vs. <c>100%</c>)
    /// and triggering character level-up checks when qualifying skills advance.
    /// </summary>
    /// <seealso cref="SkillAdvancementFormulas"/>
    /// <seealso cref="CustomSkillAdvancementTicker"/>
    public static class CustomSkillAdvancementSystem
    {
        private const int YouAreNowAMasterOfTextId = 4020;

        private static bool initialized = false;
        private static uint lastCheckMinutes = 0;
        private static bool wasRestingOrLoitering = false;

        /// <summary>
        /// Gets the cumulative number of qualifying (Primary, Major, or Minor) custom-skill level-ups
        /// gained during the current character level-up cycle.
        /// </summary>
        public static int CycleCustomLevelUpGains { get; private set; } = 0;

        /// <summary>
        /// Attaches <see cref="CustomSkillAdvancementTicker"/> to <paramref name="host"/> and marks
        /// the advancement system initialized.
        /// </summary>
        /// <param name="host">
        /// The persistent mod <see cref="GameObject"/> that hosts the ticker component, or <see langword="null"/> in headless test runs.
        /// </param>
        /// <seealso cref="ResetCycleTracking"/>
        public static void Initialize(GameObject host)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillAdvancementSystem.Initialize: enter (hasHost={host != null}, alreadyInitialized={initialized}).");
            if (initialized)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillAdvancementSystem.Initialize: early exit (already initialized).");
                return;
            }

            if (host != null)
            {
                host.AddComponent<CustomSkillAdvancementTicker>();
            }
            initialized = true;
            CustomSkillFrameworkMod.LogTrace("CustomSkillAdvancementSystem.Initialize: exit (initialized=true).");
        }

        /// <summary>
        /// Resets world-time check baselines, rest-state tracking, and <see cref="CycleCustomLevelUpGains"/>
        /// (typically invoked on new game, save load, or after completing a character level-up).
        /// </summary>
        /// <seealso cref="Initialize"/>
        public static void ResetCycleTracking()
        {
            CustomSkillFrameworkMod.LogTrace("CustomSkillAdvancementSystem.ResetCycleTracking: enter.");
            lastCheckMinutes = 0;
            wasRestingOrLoitering = false;
            CycleCustomLevelUpGains = 0;
            CustomSkillFrameworkMod.LogTrace("CustomSkillAdvancementSystem.ResetCycleTracking: exit.");
        }

        /// <summary>
        /// Checks whether at least 6 in-game hours (<c>360</c> classic minutes) have elapsed or the
        /// player has just finished resting/loitering, invoking <see cref="EvaluateAllSkills"/> when triggered.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Mirrors Daggerfall Unity's <c>PlayerEntity.TallySkill</c> cadence so custom skills advance
        /// on the same rest and 6-hour world-time intervals as vanilla skills.
        /// </para>
        /// </remarks>
        /// <seealso cref="EvaluateAllSkills"/>
        public static void TickAdvancementCheck()
        {
            if (DaggerfallUnity.Instance == null || GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return;

            if (GameManager.Instance.PlayerDeath != null && GameManager.Instance.PlayerDeath.DeathInProgress)
                return;

            PlayerEntity player = GameManager.Instance.PlayerEntity;
            uint nowMinutes = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();

            // Initialize or rebase world-time baseline on first tick or backwards clock jump
            if (lastCheckMinutes == 0 || nowMinutes < lastCheckMinutes)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillAdvancementSystem.TickAdvancementCheck: clock baseline initialized/reset (prev={lastCheckMinutes}, now={nowMinutes}).");
                lastCheckMinutes = nowMinutes;
                SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum(player);
                return;
            }

            bool isRestingNow = player.IsResting || player.IsLoitering;
            bool finishedRest = wasRestingOrLoitering && !isRestingNow;
            wasRestingOrLoitering = isRestingNow;

            if ((nowMinutes - lastCheckMinutes) > 360 || finishedRest)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillAdvancementSystem.TickAdvancementCheck: advancement check triggered (elapsedMinutes={nowMinutes - lastCheckMinutes}, finishedRest={finishedRest}).");
                lastCheckMinutes = nowMinutes;
                EvaluateAllSkills(player);
            }
        }

        /// <summary>
        /// Evaluates every unlocked custom skill on <paramref name="player"/>, advancing skills whose
        /// effective uses meet or exceed their advancement threshold, synchronizing the level-up
        /// skill sum, and opening the character sheet when a character level-up is earned.
        /// </summary>
        /// <param name="player">
        /// The active <see cref="PlayerEntity"/> whose custom skills are evaluated.
        /// </param>
        /// <seealso cref="TryAdvanceSingleSkill"/>
        /// <seealso cref="SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum"/>
        public static void EvaluateAllSkills(PlayerEntity player)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillAdvancementSystem.EvaluateAllSkills: enter (hasPlayer={player != null}, registeredDefs={CustomSkillRegistry.Definitions.Count}).");

            if (player == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillAdvancementSystem.EvaluateAllSkills: early exit (player is null).");
                return;
            }

            if (CustomSkillRegistry.Definitions.Count == 0)
            {
                SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum(player);
                CustomSkillFrameworkMod.LogTrace("CustomSkillAdvancementSystem.EvaluateAllSkills: early exit (0 registered custom skills).");
                return;
            }

            bool isLivePlayer = GameManager.Instance != null && ReferenceEquals(player, GameManager.Instance.PlayerEntity);
            bool anyLevelChanged = false;
            bool anyQualifyingSkillIncreased = false;

            foreach (var kvp in CustomSkillRegistry.Definitions)
            {
                if (TryAdvanceSingleSkill(kvp.Value, player, isLivePlayer, out bool countsTowardLevelUp))
                {
                    anyLevelChanged = true;
                    if (countsTowardLevelUp)
                        anyQualifyingSkillIncreased = true;
                }
            }

            if (anyLevelChanged)
            {
                SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum(player, isSkillAdvancement: true);

                if (isLivePlayer && anyQualifyingSkillIncreased && !player.ReadyToLevelUp && player.CheckForLevelUp())
                {
                    CustomSkillFrameworkMod.LogTrace("CustomSkillAdvancementSystem.EvaluateAllSkills: player qualified for character level-up via custom skill advancement!");
                    DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenCharacterSheetWindow);
                }
            }

            CustomSkillFrameworkMod.LogTrace($"CustomSkillAdvancementSystem.EvaluateAllSkills: exit (anyLevelChanged={anyLevelChanged}, anyQualifyingSkillIncreased={anyQualifyingSkillIncreased}).");
        }

        /// <summary>
        /// Evaluates a single unlocked custom skill definition against its required tally threshold,
        /// resetting <see cref="CustomSkillState.Uses"/> when reached and incrementing
        /// <see cref="CustomSkillState.Level"/> if permitted by Daggerfall's mastery cap rules.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Only one primary skill across vanilla and custom skills may advance past <c>95%</c> up to
        /// <c>100%</c> (<see cref="SkillAdvancementFormulas.HasMasteredPrimarySkill"/>).
        /// </para>
        /// </remarks>
        /// <param name="def">The custom skill definition being evaluated.</param>
        /// <param name="player">The active <see cref="PlayerEntity"/>.</param>
        /// <param name="countsTowardLevelUp">
        /// Set to <see langword="true"/> when the skill advanced and its <see cref="CustomSkillState.Tier"/>
        /// contributes toward character level progression.
        /// </param>
        /// <returns>
        /// <see langword="true"/> if the skill's level increased; otherwise, <see langword="false"/>.
        /// </returns>
        /// <seealso cref="EvaluateAllSkills"/>
        /// <seealso cref="NotifySkillImproved"/>
        private static bool TryAdvanceSingleSkill(CustomSkillDefinition def, PlayerEntity player, bool isLivePlayer, out bool countsTowardLevelUp)
        {
            countsTowardLevelUp = false;
            if (def == null ||
                !CustomSkillRegistry.ActiveStates.TryGetValue(def.SkillId, out CustomSkillState state) ||
                !state.IsUnlocked)
            {
                return false;
            }

            int needed = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(def, state, player);
            int effectiveUses = SkillAdvancementFormulas.GetEffectiveSkillUses(state.Uses, player);
            if (effectiveUses < needed)
                return false;

            // Reset accumulated uses once threshold is met, even if mastery cap blocks further level-ups
            state.Uses = 0;

            if (state.Level >= 100 || (state.Level >= 95 && SkillAdvancementFormulas.HasMasteredPrimarySkill(player)))
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillAdvancementSystem.EvaluateAllSkills: '{def.DisplayName}' ({def.SkillId}) reached {effectiveUses}/{needed} uses but remained capped at {state.Level}% (Mastery cap).");
                return false;
            }

            state.Level++;
            if (SkillAdvancementFormulas.CountsTowardCharacterLevel(state.Tier))
            {
                countsTowardLevelUp = true;
                CycleCustomLevelUpGains++;
            }

            CustomSkillFrameworkMod.LogTrace($"CustomSkillAdvancementSystem.EvaluateAllSkills: skill improved '{def.DisplayName}' ({def.SkillId}) -> {state.Level}% (Tier={state.Tier}, effectiveUses={effectiveUses}/{needed}).");
            if (isLivePlayer)
                NotifySkillImproved(def, state.Level);
            return true;
        }

        /// <summary>
        /// Displays Daggerfall's localized <c>"skillImprove"</c> HUD popup for <paramref name="def"/>
        /// and triggers the mastery fanfare dialog if <paramref name="newLevel"/> reached <c>100</c>.
        /// </summary>
        /// <param name="def">The improved custom skill definition.</param>
        /// <param name="newLevel">The skill's newly incremented permanent level.</param>
        /// <seealso cref="ShowMasterSkillPopup"/>
        private static void NotifySkillImproved(CustomSkillDefinition def, short newLevel)
        {
            string improveMsg = TextManager.Instance.GetLocalizedText("skillImprove");
            if (string.IsNullOrEmpty(improveMsg))
                improveMsg = "Your %s skill has improved.";
            DaggerfallUI.Instance.PopupMessage(improveMsg.Replace("%s", def.DisplayName));

            if (newLevel == 100)
                ShowMasterSkillPopup();
        }

        /// <summary>
        /// Displays Daggerfall's classic mastery message box (<c>TextID 4020</c>) and plays the
        /// level-up fanfare when a custom skill reaches <c>100%</c>.
        /// </summary>
        /// <seealso cref="NotifySkillImproved"/>
        private static void ShowMasterSkillPopup()
        {
            if (DaggerfallUnity.Instance?.TextProvider == null || DaggerfallUI.UIManager == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillAdvancementSystem.ShowMasterSkillPopup: early exit (TextProvider or UIManager unavailable).");
                return;
            }

            TextFile.Token[] tokens = DaggerfallUnity.Instance.TextProvider.GetRSCTokens(YouAreNowAMasterOfTextId);
            if (tokens != null && tokens.Length > 0)
            {
                DaggerfallMessageBox messageBox = new DaggerfallMessageBox(DaggerfallUI.UIManager);
                messageBox.SetTextTokens(tokens);
                messageBox.ClickAnywhereToClose = true;
                messageBox.ParentPanel.BackgroundColor = Color.clear;
                messageBox.Show();
            }
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ArenaFanfareLevelUp);
        }
    }
}
