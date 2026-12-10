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
    public class CustomSkillAdvancementTicker : MonoBehaviour
    {
        private void Update()
        {
            CustomClassCreationHook.TickSummaryScreenSync();

            if (SaveLoadManager.Instance != null && SaveLoadManager.Instance.LoadInProgress)
                return;

            CustomSkillAdvancementSystem.TickAdvancementCheck();
        }
    }

    public static class CustomSkillAdvancementSystem
    {
        private const int YouAreNowAMasterOfTextId = 4020;

        private static bool initialized = false;
        private static uint lastCheckMinutes = 0;
        private static bool wasRestingOrLoitering = false;

        public static int CycleCustomLevelUpGains { get; private set; } = 0;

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


        public static void ResetCycleTracking()
        {
            CustomSkillFrameworkMod.LogTrace("CustomSkillAdvancementSystem.ResetCycleTracking: enter.");
            lastCheckMinutes = 0;
            wasRestingOrLoitering = false;
            CycleCustomLevelUpGains = 0;
            CustomSkillFrameworkMod.LogTrace("CustomSkillAdvancementSystem.ResetCycleTracking: exit.");
        }

        public static void TickAdvancementCheck()
        {
            if (DaggerfallUnity.Instance == null || GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return;

            if (GameManager.Instance.PlayerDeath != null && GameManager.Instance.PlayerDeath.DeathInProgress)
                return;

            PlayerEntity player = GameManager.Instance.PlayerEntity;
            uint nowMinutes = DaggerfallUnity.Instance.WorldTime.Now.ToClassicDaggerfallTime();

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

            bool anyLevelChanged = false;
            bool anyQualifyingSkillIncreased = false;

            foreach (var kvp in CustomSkillRegistry.Definitions)
            {
                CustomSkillDefinition def = kvp.Value;
                if (!CustomSkillRegistry.ActiveStates.TryGetValue(def.SkillId, out CustomSkillState state))
                    continue;

                if (!state.IsUnlocked)
                    continue;

                int needed = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(def, state, player);
                int effectiveUses = SkillAdvancementFormulas.GetEffectiveSkillUses(state.Uses, player);

                if (effectiveUses >= needed)
                {
                    state.Uses = 0;

                    if (state.Level < 100 && (state.Level < 95 || !SkillAdvancementFormulas.HasMasteredPrimarySkill(player)))
                    {
                        state.Level++;
                        anyLevelChanged = true;

                        if (SkillAdvancementFormulas.CountsTowardCharacterLevel(state.Tier))
                        {
                            anyQualifyingSkillIncreased = true;
                            CycleCustomLevelUpGains++;
                        }

                        CustomSkillFrameworkMod.LogTrace($"CustomSkillAdvancementSystem.EvaluateAllSkills: skill improved '{def.DisplayName}' ({def.SkillId}) -> {state.Level}% (Tier={state.Tier}, effectiveUses={effectiveUses}/{needed}).");

                        string improveMsg = TextManager.Instance.GetLocalizedText("skillImprove");
                        if (string.IsNullOrEmpty(improveMsg))
                            improveMsg = "Your %s skill has improved.";
                        DaggerfallUI.Instance.PopupMessage(improveMsg.Replace("%s", def.DisplayName));

                        if (state.Level == 100)
                        {
                            ShowMasterSkillPopup();
                        }
                    }
                    else
                    {
                        CustomSkillFrameworkMod.LogTrace($"CustomSkillAdvancementSystem.EvaluateAllSkills: '{def.DisplayName}' ({def.SkillId}) reached {effectiveUses}/{needed} uses but remained capped at {state.Level}% (Mastery cap).");
                    }
                }
            }

            if (anyLevelChanged)
            {
                SkillAdvancementFormulas.SyncPlayerLevelUpSkillSum(player, isSkillAdvancement: true);

                if (anyQualifyingSkillIncreased && !player.ReadyToLevelUp && player.CheckForLevelUp())
                {
                    CustomSkillFrameworkMod.LogTrace("CustomSkillAdvancementSystem.EvaluateAllSkills: player qualified for character level-up via custom skill advancement!");
                    DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenCharacterSheetWindow);
                }
            }

            CustomSkillFrameworkMod.LogTrace($"CustomSkillAdvancementSystem.EvaluateAllSkills: exit (anyLevelChanged={anyLevelChanged}, anyQualifyingSkillIncreased={anyQualifyingSkillIncreased}).");
        }


        private static void ShowMasterSkillPopup()
        {
            if (DaggerfallUnity.Instance?.TextProvider == null || DaggerfallUI.UIManager == null)
                return;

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
