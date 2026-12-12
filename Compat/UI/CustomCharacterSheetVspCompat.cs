using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    public class CustomCharacterSheetVspTicker : MonoBehaviour
    {
        private void FixedUpdate()
        {
            CustomCharacterSheetVspCompat.TickCustomSkillReadyNotifications();
        }
    }

    public static class CustomCharacterSheetVspCompat
    {
        private const string VspModTitle = "Viewable Skill Progress";
        private const string VspModGuid = "b3c70fb9-8d3d-4361-a6e7-f21c3332db2a";

        private static bool detectionDone = false;
        private static bool isVspActive = false;
        private static Type vspMainType = null;
        private static PropertyInfo vspReadyNotificationsProp = null;
        private static PropertyInfo vspNotificationFreqProp = null;
        private static PropertyInfo vspAllowHudProp = null;
        private static PropertyInfo vspAllowSoundProp = null;
        private static PropertyInfo vspSoundClipProp = null;
        private static PropertyInfo vspSoundVolProp = null;
        private static PropertyInfo vspTextTypeProp = null;

        private static bool tickerAttached = false;
        private static int fixedUpdateCounter = 0;
        private static readonly HashSet<string> notifiedReadyCustomSkills =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static readonly short[] validSoundClipIndexArray = new short[]
        {
            361, 74, 300, 316, 362, 363, 364, 383, 380, 449,
            450, 452, 304, 308, 18, 19, 94, 107, 69, 16,
            31, 348, 342, 26, 365, 28, 369, 370, 366, 32,
            33, 99, 100, 101, 102, 103, 129, 134, 158, 196,
            197, 320, 39, 321, 335, 251, 155, 156, 161, 162,
            164, 165, 167, 168, 200, 205, 202, 208, 455, 302,
            345, 456
        };

        public static bool IsViewableSkillProgressActive
        {
            get
            {
                if (!detectionDone)
                    DetectViewableSkillProgress();
                return isVspActive;
            }
        }

        public static void Initialize(GameObject host)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomCharacterSheetVspCompat.Initialize: enter (hasHost={host != null}, tickerAttached={tickerAttached}).");
            DetectViewableSkillProgress();
            if (!tickerAttached && host != null)
            {
                host.AddComponent<CustomCharacterSheetVspTicker>();
                tickerAttached = true;
            }
            CustomSkillFrameworkMod.LogTrace($"CustomCharacterSheetVspCompat.Initialize: exit (tickerAttached={tickerAttached}).");
        }


        public static void DetectViewableSkillProgress()
        {
            CustomSkillFrameworkMod.LogTrace("CustomCharacterSheetVspCompat.DetectViewableSkillProgress: enter.");
            detectionDone = true;
            isVspActive = false;
            vspMainType = null;

            Mod vspMod = ModCompatHelper.FindEnabledMod(VspModGuid, VspModTitle, "ViewableSkillProgress");
            if (vspMod == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomCharacterSheetVspCompat.DetectViewableSkillProgress: early exit (Viewable Skill Progress mod not enabled).");
                return;
            }

            vspMainType = ModCompatHelper.FindLoadedType("ViewableSkillProgress.ViewableSkillProgressMain");
            isVspActive = vspMainType != null;
            if (isVspActive)
            {
                const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                vspReadyNotificationsProp = vspMainType.GetProperty("SkillReadyNotifications", flags);
                vspNotificationFreqProp = vspMainType.GetProperty("NotificationCheckFrequency", flags);
                vspAllowHudProp = vspMainType.GetProperty("AllowHUDTextNotification", flags);
                vspAllowSoundProp = vspMainType.GetProperty("AllowSoundNotification", flags);
                vspSoundClipProp = vspMainType.GetProperty("NotificationSoundClip", flags);
                vspSoundVolProp = vspMainType.GetProperty("SoundClipVolume", flags);
                vspTextTypeProp = vspMainType.GetProperty("NotificationTextType", flags);
            }

            CustomSkillFrameworkMod.LogTrace(
                $"CustomCharacterSheetVspCompat.DetectViewableSkillProgress: exit (Active={isVspActive}, TypeFound={vspMainType != null})."
            );
        }


        public static void ResetCustomReadyNotifications()
        {
            CustomSkillFrameworkMod.LogTrace("CustomCharacterSheetVspCompat.ResetCustomReadyNotifications: enter.");
            notifiedReadyCustomSkills.Clear();
            fixedUpdateCounter = 0;
            CustomSkillFrameworkMod.LogTrace("CustomCharacterSheetVspCompat.ResetCustomReadyNotifications: exit.");
        }


        private static T GetVspProp<T>(string propName, T fallback)
        {
            if (vspMainType == null)
                return fallback;

            try
            {
                PropertyInfo prop = vspMainType.GetProperty(propName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (prop != null)
                {
                    object val = prop.GetValue(null, null);
                    if (val is T typed)
                        return typed;
                }
            }
            catch
            {
            }
            return fallback;
        }

        private static (string left, string right) GetBrackets(int bracketType)
        {
            switch (bracketType)
            {
                case 1: return ("<", ">");
                case 2: return ("[", "]");
                case 3: return ("(", ")");
                case 4: return ("+", "+");
                case 5: return ("*", "*");
                case 6: return ("=", "=");
                default: return (string.Empty, string.Empty);
            }
        }

        public static void ShowVspSkillsDialog(
            IUserInterfaceManager uiManager,
            IUserInterfaceWindow parentWindow,
            PlayerEntity playerEntity,
            List<DFCareer.Skills> visibleVanillaSkills,
            List<(CustomSkillDefinition def, CustomSkillState state)> matchingCustomSkills,
            bool twoColumn)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomCharacterSheetVspCompat.ShowVspSkillsDialog: enter (vanillaCount={visibleVanillaSkills?.Count ?? 0}, customCount={matchingCustomSkills?.Count ?? 0}, twoColumn={twoColumn}).");
            int progressDisplayType = GetVspProp("ProgressDisplayType", 0);
            bool governAttributeText = GetVspProp("GovernAttributeText", true);
            int progressTextType = GetVspProp("ProgressTextType", 0);
            (string bracketLeft, string bracketRight) = GetBrackets(GetVspProp("TextWithOrWithoutBrackets", 0));
            float progressTextScale = GetVspProp("ProgressTextScale", 0.7f);
            Color32 progressTextColor = GetVspProp("ProgressTextColor", new Color32(255, 255, 255, 255));
            int progressBarPosX = GetVspProp("ProgressBarPosX", 50);
            int progressBarPosY = GetVspProp("ProgressBarPosY", 10);
            int progressBarWidth = GetVspProp("ProgressBarWidth", 45);
            Color32 progressBarOutlineColor = GetVspProp("ProgressBarOutlineColor", new Color32(255, 215, 0, 255));
            Color32 progressBarColor = GetVspProp("ProgressBarColor", new Color32(180, 0, 0, 255));
            Color32 readyToLevelBarColor = GetVspProp("ReadyToLevelBarColor", new Color32(0, 160, 0, 255));
            Color32 masteredBarColor = GetVspProp("MasteredBarColor", new Color32(0, 120, 220, 255));
            Color32 maxedBarColor = GetVspProp("MaxedBarColor", new Color32(160, 120, 0, 255));

            int miscOffsetX = 0;
            int miscOffsetY = 0;
            if (twoColumn && CustomSkillFrameworkMod.ModInstance != null)
            {
                try
                {
                    var csfSettings = CustomSkillFrameworkMod.ModInstance.GetSettings();
                    if (csfSettings != null)
                    {
                        miscOffsetX = csfSettings.GetInt("ViewableSkillProgressCompat", "MiscBarOffsetX");
                        miscOffsetY = csfSettings.GetInt("ViewableSkillProgressCompat", "MiscBarOffsetY");
                    }
                }
                catch
                {
                }
            }

            int rightColStart = DaggerfallUnity.Settings.SDFFontRendering ? 100 : 123;
            bool secondColumn = false;
            bool showHandToHandDamage = false;
            var tokens = new List<TextFile.Token>();

            int totalCount = visibleVanillaSkills.Count + matchingCustomSkills.Count;
            int itemIndex = 0;

            for (int i = 0; i < visibleVanillaSkills.Count; i++, itemIndex++)
            {
                DFCareer.Skills skill = visibleVanillaSkills[i];
                if (!showHandToHandDamage && skill == DFCareer.Skills.HandToHand)
                    showHandToHandDamage = true;

                bool isLast = (itemIndex == totalCount - 1);
                if (!twoColumn)
                {
                    tokens.AddRange(CreateVspVanillaTokens(playerEntity, skill, progressBarWidth, governAttributeText, twoColumn: false, startPosition: 0));
                    if (!isLast)
                        tokens.Add(TextFile.NewLineToken);
                }
                else if (!secondColumn)
                {
                    tokens.AddRange(CreateVspVanillaTokens(playerEntity, skill, progressBarWidth, governAttributeText, twoColumn: true, startPosition: 0));
                    secondColumn = true;
                }
                else
                {
                    tokens.AddRange(CreateVspVanillaTokens(playerEntity, skill, progressBarWidth, governAttributeText, twoColumn: true, startPosition: rightColStart + progressBarWidth));
                    secondColumn = false;
                    if (!isLast)
                        tokens.Add(TextFile.NewLineToken);
                }
            }

            for (int i = 0; i < matchingCustomSkills.Count; i++, itemIndex++)
            {
                var (def, state) = matchingCustomSkills[i];
                bool isLast = (itemIndex == totalCount - 1);

                if (!twoColumn)
                {
                    tokens.AddRange(CreateVspCustomTokens(def, state, progressBarWidth, governAttributeText, twoColumn: false, startPosition: 0));
                    if (!isLast)
                        tokens.Add(TextFile.NewLineToken);
                }
                else if (!secondColumn)
                {
                    tokens.AddRange(CreateVspCustomTokens(def, state, progressBarWidth, governAttributeText, twoColumn: true, startPosition: 0));
                    secondColumn = true;
                }
                else
                {
                    tokens.AddRange(CreateVspCustomTokens(def, state, progressBarWidth, governAttributeText, twoColumn: true, startPosition: rightColStart + progressBarWidth));
                    secondColumn = false;
                    if (!isLast)
                        tokens.Add(TextFile.NewLineToken);
                }
            }

            if (showHandToHandDamage)
            {
                tokens.Add(TextFile.NewLineToken);
                TextFile.Token hthToken = default;
                int minDamage = FormulaHelper.CalculateHandToHandMinDamage(playerEntity.Skills.GetLiveSkillValue(DFCareer.Skills.HandToHand));
                int maxDamage = FormulaHelper.CalculateHandToHandMaxDamage(playerEntity.Skills.GetLiveSkillValue(DFCareer.Skills.HandToHand));
                hthToken.text = DaggerfallUnity.Instance.TextProvider.GetSkillName(DFCareer.Skills.HandToHand) + " dmg: " + minDamage + "-" + maxDamage;
                hthToken.formatting = TextFile.Formatting.Text;
                tokens.Add(hthToken);
            }
            DaggerfallMessageBox messageBox = new DaggerfallMessageBox(uiManager, parentWindow);
            messageBox.SetHighlightColor(DaggerfallUI.DaggerfallUnityStatIncreasedTextColor);
            messageBox.SetTextTokens(tokens.ToArray(), null, expandMacros: false);
            messageBox.ClickAnywhereToClose = true;
            messageBox.Show();
            messageBox.ImagePanel.VerticalAlignment = VerticalAlignment.None;
            messageBox.ImagePanel.HorizontalAlignment = HorizontalAlignment.None;
            messageBox.ImagePanel.Position = new Vector2(0f, 0f);
            bool anyMastered = SkillAdvancementFormulas.HasMasteredPrimarySkill(playerEntity);
            bool colToggle = false;
            int barIdx = 0;
            for (int i = 0; i < visibleVanillaSkills.Count; i++, barIdx++)
            {
                DFCareer.Skills skill = visibleVanillaSkills[i];
                short permVal = playerEntity.Skills.GetPermanentSkillValue(skill);
                float rawUses = SkillAdvancementFormulas.GetEffectiveSkillUses(playerEntity.SkillUses[(int)skill], playerEntity);
                float needed = GetVanillaUsesNeeded(skill, permVal, playerEntity);
                RenderVspProgressBar(
                messageBox.ImagePanel,
                barIdx,
                twoColumn,
                ref colToggle,
                showHandToHandDamage,
                permVal,
                rawUses,
                needed,
                anyMastered,
                progressDisplayType,
                progressTextType,
                bracketLeft,
                bracketRight,
                progressTextScale,
                progressTextColor,
                progressBarPosX,
                progressBarPosY,
                progressBarWidth,
                progressBarOutlineColor,
                progressBarColor,
                readyToLevelBarColor,
                masteredBarColor,
                maxedBarColor,
                miscOffsetX,
                miscOffsetY
                );
            }
            for (int i = 0; i < matchingCustomSkills.Count; i++, barIdx++)
            {
                var (def, state) = matchingCustomSkills[i];
                float rawUses = SkillAdvancementFormulas.GetEffectiveSkillUses(state.Uses, playerEntity);
                float needed = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(def, state, playerEntity);
                RenderVspProgressBar(
                messageBox.ImagePanel,
                barIdx,
                twoColumn,
                ref colToggle,
                showHandToHandDamage,
                state.Level,
                rawUses,
                needed,
                anyMastered,
                progressDisplayType,
                progressTextType,
                bracketLeft,
                bracketRight,
                progressTextScale,
                progressTextColor,
                progressBarPosX,
                progressBarPosY,
                progressBarWidth,
                progressBarOutlineColor,
                progressBarColor,
                readyToLevelBarColor,
                masteredBarColor,
                maxedBarColor,
                miscOffsetX,
                miscOffsetY
                );
            }
            CustomSkillFrameworkMod.LogTrace($"CustomCharacterSheetVspCompat.ShowVspSkillsDialog: exit (totalRows={barIdx}, twoColumn={twoColumn}).");
        }
        private static void RenderVspProgressBar(
        Panel targetImagePanel,
        int j,
        bool twoColumn,
        ref bool flag,
        bool hasHandToHand,
        short permVal,
        float rawUses,
        float needed,
        bool anyMastered,
        int progressDisplayType,
        int progressTextType,
        string bracketLeft,
        string bracketRight,
        float progressTextScale,
        Color32 progressTextColor,
        int progressBarPosX,
        int progressBarPosY,
        int progressBarWidth,
        Color32 progressBarOutlineColor,
        Color32 progressBarColor,
        Color32 readyToLevelBarColor,
        Color32 masteredBarColor,
        Color32 maxedBarColor,
        int miscOffsetX,
        int miscOffsetY)
        {
            float clampedUses = Mathf.Min(rawUses, needed);
            Rect rect;
            if (!twoColumn)
            {
                int xAdj = DaggerfallUnity.Settings.SDFFontRendering ? -5 : 13;
                int yAdj = hasHandToHand ? 7 : 0;
                rect = new Rect(progressBarPosX + xAdj, progressBarPosY + yAdj + j * 7 - 8, progressBarWidth, 5f);
            }
            else if (!flag)
            {
                int xAdj = DaggerfallUnity.Settings.SDFFontRendering ? 0 : 15;
                float yAdj = hasHandToHand ? 0f : -7f;
                rect = new Rect(progressBarPosX + xAdj + miscOffsetX, progressBarPosY + yAdj + j * 3.5f + miscOffsetY, progressBarWidth, 5f);
                flag = !flag;
            }
            else
            {
                int xAdj = DaggerfallUnity.Settings.SDFFontRendering ? 100 : 138;
                float yAdj = hasHandToHand ? 0f : -7f;
                rect = new Rect(progressBarPosX + xAdj + progressBarWidth + miscOffsetX, progressBarPosY + yAdj + j * 3.5f - 3f + miscOffsetY, progressBarWidth, 5f);
                flag = !flag;
            }
            Panel barContainer = DaggerfallUI.AddPanel(rect, targetImagePanel);
            if (progressDisplayType == 0 || progressDisplayType == 2)
            {
                Panel fillPanel = DaggerfallUI.AddPanel(new Rect(1f, 0f, progressBarWidth, 5f), barContainer);
                if (permVal >= 100)
                {
                    fillPanel.BackgroundColor = masteredBarColor;
                }
                else if (anyMastered && permVal >= 95)
                {
                    fillPanel.BackgroundColor = maxedBarColor;
                }
                else if (clampedUses >= needed)
                {
                    fillPanel.BackgroundColor = readyToLevelBarColor;
                }
                else
                {
                    fillPanel = DaggerfallUI.AddPanel(new Rect(1f, 0f, (int)Mathf.Floor(clampedUses / Mathf.Max(1f, needed) * progressBarWidth), 5f), barContainer);
                    fillPanel.BackgroundColor = progressBarColor;
                }
                DaggerfallUI.AddOutline(new Rect(0f, 0f, progressBarWidth, 5f), progressBarOutlineColor, barContainer);
            }
            if (progressDisplayType == 0 || progressDisplayType == 1)
            {
                TextLabel label = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(0f, 1f), string.Empty, barContainer);
                label.HorizontalAlignment = HorizontalAlignment.Center;
                label.TextScale = progressTextScale;
                label.TextColor = progressTextColor;
                if (permVal >= 100 && progressTextType != 2)
                    label.Text = bracketLeft + "MASTERED" + bracketRight;
                else if (anyMastered && permVal >= 95 && progressTextType != 2)
                    label.Text = bracketLeft + "MAXED" + bracketRight;
                else if (clampedUses >= needed && progressTextType != 2)
                    label.Text = bracketLeft + "READY" + bracketRight;
                else if (progressTextType == 0)
                    label.Text = string.Format(bracketLeft + "{0} / {1}" + bracketRight, clampedUses, needed);
                else if (progressTextType == 1)
                    label.Text = string.Format(bracketLeft + "{0}" + bracketRight, needed - clampedUses);
                else
                    label.Text = string.Format(bracketLeft + "{0} / {1}" + bracketRight, rawUses, needed);
            }
        }
        private static TextFile.Token[] CreateVspVanillaTokens(
        PlayerEntity playerEntity,
        DFCareer.Skills skill,
        int progressBarWidth,
        bool governAttributeText,
        bool twoColumn,
        int startPosition)
        {
            bool recentlyIncreased = playerEntity.GetSkillRecentlyIncreased(skill);
            TextFile.Formatting formatting = recentlyIncreased ? TextFile.Formatting.TextHighlight : TextFile.Formatting.Text;
            string name = DaggerfallUnity.Instance.TextProvider.GetSkillName(skill);
            string valText = $"{playerEntity.Skills.GetLiveSkillValue(skill)}";
            string statText = DaggerfallUnity.Instance.TextProvider.GetAbbreviatedStatName(DaggerfallSkills.GetPrimaryStat(skill));
            return BuildVspTokenRow(name, valText, statText, formatting, progressBarWidth, governAttributeText, twoColumn, startPosition);
        }
        private static TextFile.Token[] CreateVspCustomTokens(
        CustomSkillDefinition def,
        CustomSkillState state,
        int progressBarWidth,
        bool governAttributeText,
        bool twoColumn,
        int startPosition)
        {
            short liveLevel = CustomSkillModifierSystem.GetLiveSkillLevel(def.SkillId);
            TextFile.Formatting formatting = TextFile.Formatting.Text;
            if (liveLevel > state.Level)
                formatting = TextFile.Formatting.TextHighlight;
            else if (liveLevel < state.Level)
                formatting = TextFile.Formatting.TextQuestion;
            string valText = $"{liveLevel}";
            string statText = DaggerfallUnity.Instance.TextProvider.GetAbbreviatedStatName(def.GoverningStat);
            return BuildVspTokenRow(def.DisplayName, valText, statText, formatting, progressBarWidth, governAttributeText, twoColumn, startPosition);
        }
        private static TextFile.Token[] BuildVspTokenRow(
        string displayName,
        string valText,
        string statText,
        TextFile.Formatting formatting,
        int progressBarWidth,
        bool governAttributeText,
        bool twoColumn,
        int startPosition)
        {
            var list = new List<TextFile.Token>();
            var nameToken = new TextFile.Token { formatting = formatting, text = displayName };
            var valToken = new TextFile.Token { formatting = formatting, text = valText };
            var statToken = new TextFile.Token { formatting = formatting, text = statText };
            var posToken = new TextFile.Token { formatting = TextFile.Formatting.PositionPrefix };
            if (!twoColumn)
            {
                list.Add(nameToken);
                posToken.x = DaggerfallUnity.Settings.SDFFontRendering ? (65 + progressBarWidth) : (75 + progressBarWidth);
                list.Add(posToken);
                list.Add(valToken);
                if (governAttributeText)
                {
                    posToken.x = DaggerfallUnity.Settings.SDFFontRendering ? (startPosition + 78 + progressBarWidth) : (startPosition + 92 + progressBarWidth);
                    list.Add(posToken);
                    list.Add(statToken);
                }
            }
            else
            {
                if (startPosition != 0)
                {
                    posToken.x = startPosition;
                    list.Add(posToken);
                }
                list.Add(nameToken);
                posToken.x = startPosition + 50;
                list.Add(posToken);
                posToken.x = DaggerfallUnity.Settings.SDFFontRendering ? (startPosition + 70 + progressBarWidth) : (startPosition + 80 + progressBarWidth);
                list.Add(posToken);
                list.Add(valToken);
                if (governAttributeText)
                {
                    posToken.x = DaggerfallUnity.Settings.SDFFontRendering ? (startPosition + 83 + progressBarWidth) : (startPosition + 97 + progressBarWidth);
                    list.Add(posToken);
                    list.Add(statToken);
                }
            }
            return list.ToArray();
        }
        private static float GetVanillaUsesNeeded(DFCareer.Skills skill, short skillVal, PlayerEntity player)
        {
            if (CustomSkillPenwickCompat.IsGoverningAttributesActive)
            {
                var pseudoDef = new CustomSkillDefinition
                {
                    SkillId = skill.ToString(),
                    GoverningStat = DaggerfallSkills.GetPrimaryStat(skill),
                    AdvancementMultiplier = DaggerfallSkills.GetAdvancementMultiplier(skill)
                };
                var pseudoState = new CustomSkillState
                {
                    SkillId = skill.ToString(),
                    Level = skillVal
                };
                if (CustomSkillPenwickCompat.TryCalculateTalliesNeeded(pseudoDef, pseudoState, player, out int penwickTallies))
                    return penwickTallies;
            }
            float careerAdvMult = player.Career != null ? player.Career.AdvancementMultiplier : 1.0f;
            int skillAdvMult = DaggerfallSkills.GetAdvancementMultiplier(skill);
            return Mathf.Max(1, FormulaHelper.CalculateSkillUsesForAdvancement(
            skillVal,
            skillAdvMult,
            careerAdvMult,
            player.Level
            ));
        }
        private static T ReadCachedVspProp<T>(PropertyInfo prop, T fallback)
        {
            if (prop == null)
                return fallback;
            try
            {
                object val = prop.GetValue(null, null);
                if (val is T typed)
                    return typed;
            }
            catch
            {
            }
            return fallback;
        }

        public static void TickCustomSkillReadyNotifications()
        {
            if (!IsViewableSkillProgressActive || CustomSkillRegistry.Definitions.Count == 0 || SaveLoadManager.Instance.LoadInProgress || GameManager.IsGamePaused)
                return;
            if (!ReadCachedVspProp(vspReadyNotificationsProp, false))
                return;
            int freq = Mathf.Max(1, ReadCachedVspProp(vspNotificationFreqProp, 1));
            if (++fixedUpdateCounter < 50 * freq)
                return;
            fixedUpdateCounter = 0;
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return;
            bool allowHud = ReadCachedVspProp(vspAllowHudProp, true);
            bool allowSound = ReadCachedVspProp(vspAllowSoundProp, false);
            int soundIdx = ReadCachedVspProp(vspSoundClipProp, 0);
            float soundVol = ReadCachedVspProp(vspSoundVolProp, 1f);
            int textType = ReadCachedVspProp(vspTextTypeProp, 0);
            bool anyMastered = SkillAdvancementFormulas.HasMasteredPrimarySkill(player);
            foreach (var kvp in CustomSkillRegistry.Definitions)
            {
                CustomSkillDefinition def = kvp.Value;
                if (!CustomSkillRegistry.ActiveStates.TryGetValue(def.SkillId, out CustomSkillState state))
                    continue;
                if (!state.IsUnlocked || state.Level >= 100)
                    continue;
                if (anyMastered && state.Level >= 95)
                    continue;
                int needed = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(def, state, player);
                int effectiveUses = SkillAdvancementFormulas.GetEffectiveSkillUses(state.Uses, player);
                if (effectiveUses >= needed)
                {
                    if (notifiedReadyCustomSkills.Add(def.SkillId))
                    {
                        CustomSkillFrameworkMod.LogTrace($"CustomCharacterSheetVspCompat.TickCustomSkillReadyNotifications: skill ready notification triggered for '{def.SkillId}' ({effectiveUses}/{needed}, allowHud={allowHud}, allowSound={allowSound}).");
                        if (allowHud)
                        {
                            DaggerfallUI.AddHUDText(FormatVspReadyText(def.DisplayName, textType), 3f);
                        }
                        if (allowSound && DaggerfallUI.Instance?.DaggerfallAudioSource != null && !DaggerfallUI.Instance.DaggerfallAudioSource.IsPlaying())
                        {
                            int clampedIdx = Mathf.Clamp(soundIdx, 0, validSoundClipIndexArray.Length - 1);
                            DaggerfallUI.Instance.DaggerfallAudioSource.PlayOneShot((SoundClips)validSoundClipIndexArray[clampedIdx], 0f, soundVol);
                        }
                    }
                }

                else
                {
                    notifiedReadyCustomSkills.Remove(def.SkillId);
                }
            }
        }
        private static string FormatVspReadyText(string skillName, int textType)
        {
            if (textType == 1)
            {
                switch (UnityEngine.Random.Range(0, 4))
                {
                    case 0: return "You should meditate on what you have learned about " + skillName + ".";
                    case 1: return "Perhaps it is time to reflect on what you have learned about " + skillName + ".";
                    case 2: return "After much practice, you feel ready to advance further in " + skillName + ".";
                    default: return "You should rest on what you have learned about " + skillName + ".";
                }
            }
            return skillName + " is ready.";
        }
    }
}