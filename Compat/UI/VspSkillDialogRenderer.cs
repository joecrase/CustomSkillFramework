using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game;

namespace CustomSkillFramework
{
    /// <summary>
    /// Builds and renders the <c>Viewable Skill Progress</c> message-box skill list
    /// and progress bar overlays for combined vanilla and custom skill groups.
    /// </summary>
    internal static class VspSkillDialogRenderer
    {
        private struct VspProgressStyle
        {
            public int ProgressDisplayType;
            public bool GovernAttributeText;
            public int ProgressTextType;
            public string BracketLeft;
            public string BracketRight;
            public float ProgressTextScale;
            public Color32 ProgressTextColor;
            public int ProgressBarPosX;
            public int ProgressBarPosY;
            public int ProgressBarWidth;
            public Color32 ProgressBarOutlineColor;
            public Color32 ProgressBarColor;
            public Color32 ReadyToLevelBarColor;
            public Color32 MasteredBarColor;
            public Color32 MaxedBarColor;
            public int MiscOffsetX;
            public int MiscOffsetY;
        }

        private struct VspBarRowContext
        {
            public int RowIndex;
            public bool TwoColumn;
            public bool HasHandToHand;
            public short PermVal;
            public float RawUses;
            public float Needed;
            public bool AnyMastered;
        }

        private struct VspTokenLayout
        {
            public int ProgressBarWidth;
            public bool GovernAttributeText;
            public bool TwoColumn;
            public int StartPosition;
        }

        /// <summary>
        /// Displays the <c>Viewable Skill Progress</c> skill progression dialog for the given
        /// vanilla and custom skills using VSP's active visual settings.
        /// </summary>
        /// <param name="uiManager">The active Daggerfall UI manager.</param>
        /// <param name="parentWindow">The parent character sheet window.</param>
        /// <param name="playerEntity">The player whose skill levels and tallies are displayed.</param>
        /// <param name="visibleVanillaSkills">Visible vanilla skills belonging to the clicked group.</param>
        /// <param name="matchingCustomSkills">Visible custom skills belonging to the clicked group.</param>
        /// <param name="twoColumn">Whether to render skills in two columns (used for Misc skills).</param>
        internal static void ShowDialog(
            IUserInterfaceManager uiManager,
            IUserInterfaceWindow parentWindow,
            PlayerEntity playerEntity,
            List<DFCareer.Skills> visibleVanillaSkills,
            List<(CustomSkillDefinition def, CustomSkillState state)> matchingCustomSkills,
            bool twoColumn)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
            {
                CustomSkillFrameworkMod.LogTrace(
                    $"VspSkillDialogRenderer.ShowDialog: enter (vanillaCount={visibleVanillaSkills?.Count ?? 0}, customCount={matchingCustomSkills?.Count ?? 0}, twoColumn={twoColumn}).");
            }

            VspProgressStyle style = ReadVspProgressStyle(twoColumn);
            List<TextFile.Token> tokens = BuildVspSkillTokens(
                playerEntity, visibleVanillaSkills, matchingCustomSkills, style, twoColumn, out bool showHandToHandDamage);

            DaggerfallMessageBox messageBox = CreateVspMessageBox(uiManager, parentWindow, tokens);
            int totalRows = RenderAllVspProgressBars(
                messageBox.ImagePanel, playerEntity, visibleVanillaSkills, matchingCustomSkills, style, twoColumn, showHandToHandDamage);

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"VspSkillDialogRenderer.ShowDialog: exit (totalRows={totalRows}, twoColumn={twoColumn}).");
        }

        private static VspProgressStyle ReadVspProgressStyle(bool twoColumn)
        {
            (string bracketLeft, string bracketRight) = GetBrackets(
                CustomCharacterSheetVspCompat.GetVspProp(VspReflectionKeys.PROP_TEXT_WITH_OR_WITHOUT_BRACKETS, 0));
            ReadMiscBarOffsets(twoColumn, out int miscOffsetX, out int miscOffsetY);
            return new VspProgressStyle
            {
                ProgressDisplayType = CustomCharacterSheetVspCompat.GetVspProp(VspReflectionKeys.PROP_PROGRESS_DISPLAY_TYPE, 0),
                GovernAttributeText = CustomCharacterSheetVspCompat.GetVspProp(VspReflectionKeys.PROP_GOVERN_ATTRIBUTE_TEXT, true),
                ProgressTextType = CustomCharacterSheetVspCompat.GetVspProp(VspReflectionKeys.PROP_PROGRESS_TEXT_TYPE, 0),
                BracketLeft = bracketLeft,
                BracketRight = bracketRight,
                ProgressTextScale = CustomCharacterSheetVspCompat.GetVspProp(VspReflectionKeys.PROP_PROGRESS_TEXT_SCALE, 0.7f),
                ProgressTextColor = CustomCharacterSheetVspCompat.GetVspProp(VspReflectionKeys.PROP_PROGRESS_TEXT_COLOR, new Color32(255, 255, 255, 255)),
                ProgressBarPosX = CustomCharacterSheetVspCompat.GetVspProp(VspReflectionKeys.PROP_PROGRESS_BAR_POS_X, 50),
                ProgressBarPosY = CustomCharacterSheetVspCompat.GetVspProp(VspReflectionKeys.PROP_PROGRESS_BAR_POS_Y, 10),
                ProgressBarWidth = CustomCharacterSheetVspCompat.GetVspProp(VspReflectionKeys.PROP_PROGRESS_BAR_WIDTH, 45),
                ProgressBarOutlineColor = CustomCharacterSheetVspCompat.GetVspProp(VspReflectionKeys.PROP_PROGRESS_BAR_OUTLINE_COLOR, new Color32(255, 215, 0, 255)),
                ProgressBarColor = CustomCharacterSheetVspCompat.GetVspProp(VspReflectionKeys.PROP_PROGRESS_BAR_COLOR, new Color32(180, 0, 0, 255)),
                ReadyToLevelBarColor = CustomCharacterSheetVspCompat.GetVspProp(VspReflectionKeys.PROP_READY_TO_LEVEL_BAR_COLOR, new Color32(0, 160, 0, 255)),
                MasteredBarColor = CustomCharacterSheetVspCompat.GetVspProp(VspReflectionKeys.PROP_MASTERED_BAR_COLOR, new Color32(0, 120, 220, 255)),
                MaxedBarColor = CustomCharacterSheetVspCompat.GetVspProp(VspReflectionKeys.PROP_MAXED_BAR_COLOR, new Color32(160, 120, 0, 255)),
                MiscOffsetX = miscOffsetX,
                MiscOffsetY = miscOffsetY
            };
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

        private static void ReadMiscBarOffsets(bool twoColumn, out int miscOffsetX, out int miscOffsetY)
        {
            miscOffsetX = 0;
            miscOffsetY = 0;
            if (!twoColumn || CustomSkillFrameworkMod.ModInstance == null)
                return;

            try
            {
                var csfSettings = CustomSkillFrameworkMod.ModInstance.GetSettings();
                if (csfSettings != null)
                {
                    miscOffsetX = csfSettings.GetInt(VspReflectionKeys.SETTINGS_SECTION_VSP_COMPAT, VspReflectionKeys.SETTINGS_KEY_MISC_BAR_OFFSET_X);
                    miscOffsetY = csfSettings.GetInt(VspReflectionKeys.SETTINGS_SECTION_VSP_COMPAT, VspReflectionKeys.SETTINGS_KEY_MISC_BAR_OFFSET_Y);
                }
            }
            catch (Exception ex)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"VspSkillDialogRenderer.ReadMiscBarOffsets: using default offsets ({ex.GetType().Name}: {ex.Message}).");
            }
        }

        private static List<TextFile.Token> BuildVspSkillTokens(
            PlayerEntity playerEntity,
            List<DFCareer.Skills> visibleVanillaSkills,
            List<(CustomSkillDefinition def, CustomSkillState state)> matchingCustomSkills,
            VspProgressStyle style,
            bool twoColumn,
            out bool showHandToHandDamage)
        {
            int rightColStart = DaggerfallUnity.Settings.SDFFontRendering ? 100 : 123;
            bool secondColumn = false;
            showHandToHandDamage = false;
            var tokens = new List<TextFile.Token>();
            int totalCount = visibleVanillaSkills.Count + matchingCustomSkills.Count;
            int itemIndex = 0;

            for (int i = 0; i < visibleVanillaSkills.Count; i++, itemIndex++)
            {
                DFCareer.Skills skill = visibleVanillaSkills[i];
                if (skill == DFCareer.Skills.HandToHand)
                    showHandToHandDamage = true;

                bool isLast = itemIndex == totalCount - 1;
                AppendRowTokensForColumn(
                    tokens,
                    startPos => CreateVspVanillaTokens(playerEntity, skill, new VspTokenLayout
                    {
                        ProgressBarWidth = style.ProgressBarWidth,
                        GovernAttributeText = style.GovernAttributeText,
                        TwoColumn = twoColumn,
                        StartPosition = startPos
                    }),
                    twoColumn,
                    rightColStart + style.ProgressBarWidth,
                    isLast,
                    ref secondColumn);
            }

            for (int i = 0; i < matchingCustomSkills.Count; i++, itemIndex++)
            {
                var (def, state) = matchingCustomSkills[i];
                bool isLast = itemIndex == totalCount - 1;
                AppendRowTokensForColumn(
                tokens,
                startPos => CreateVspCustomTokens(def, state, new VspTokenLayout
                {
                    ProgressBarWidth = style.ProgressBarWidth,
                    GovernAttributeText = style.GovernAttributeText,
                    TwoColumn = twoColumn,
                    StartPosition = startPos
                }),
                twoColumn,
                rightColStart + style.ProgressBarWidth,
                isLast,
                ref secondColumn);
            }
            if (showHandToHandDamage)
                AppendHandToHandDamageToken(playerEntity, tokens);
            return tokens;
        }
        private static void AppendRowTokensForColumn(
        List<TextFile.Token> tokens,
        Func<int, TextFile.Token[]> tokenFactory,
        bool twoColumn,
        int secondColStartPos,
        bool isLast,
        ref bool secondColumn)
        {
            if (!twoColumn)
            {
                tokens.AddRange(tokenFactory(0));
                if (!isLast)
                    tokens.Add(TextFile.NewLineToken);
            }
            else if (!secondColumn)
            {
                tokens.AddRange(tokenFactory(0));
                secondColumn = true;
            }
            else
            {
                tokens.AddRange(tokenFactory(secondColStartPos));
                secondColumn = false;
                if (!isLast)
                    tokens.Add(TextFile.NewLineToken);
            }
        }
        private static void AppendHandToHandDamageToken(PlayerEntity playerEntity, List<TextFile.Token> tokens)
        {
            tokens.Add(TextFile.NewLineToken);
            int liveHth = playerEntity.Skills.GetLiveSkillValue(DFCareer.Skills.HandToHand);
            int minDamage = FormulaHelper.CalculateHandToHandMinDamage(liveHth);
            int maxDamage = FormulaHelper.CalculateHandToHandMaxDamage(liveHth);
            tokens.Add(new TextFile.Token
            {
                text = DaggerfallUnity.Instance.TextProvider.GetSkillName(DFCareer.Skills.HandToHand) + " dmg: " + minDamage + "-" + maxDamage,
                formatting = TextFile.Formatting.Text
            });
        }
        private static DaggerfallMessageBox CreateVspMessageBox(
        IUserInterfaceManager uiManager,
        IUserInterfaceWindow parentWindow,
        List<TextFile.Token> tokens)
        {
            var messageBox = new DaggerfallMessageBox(uiManager, parentWindow);
            messageBox.SetHighlightColor(DaggerfallUI.DaggerfallUnityStatIncreasedTextColor);
            messageBox.SetTextTokens(tokens.ToArray(), null, expandMacros: false);
            messageBox.ClickAnywhereToClose = true;
            messageBox.Show();
            messageBox.ImagePanel.VerticalAlignment = VerticalAlignment.None;
            messageBox.ImagePanel.HorizontalAlignment = HorizontalAlignment.None;
            messageBox.ImagePanel.Position = new Vector2(0f, 0f);
            return messageBox;
        }
        private static int RenderAllVspProgressBars(
        Panel targetImagePanel,
        PlayerEntity playerEntity,
        List<DFCareer.Skills> visibleVanillaSkills,
        List<(CustomSkillDefinition def, CustomSkillState state)> matchingCustomSkills,
        VspProgressStyle style,
        bool twoColumn,
        bool showHandToHandDamage)
        {
            bool anyMastered = SkillAdvancementFormulas.HasMasteredPrimarySkill(playerEntity);
            bool colToggle = false;
            int barIdx = 0;
            for (int i = 0; i < visibleVanillaSkills.Count; i++, barIdx++)
            {
                DFCareer.Skills skill = visibleVanillaSkills[i];
                short permVal = playerEntity.Skills.GetPermanentSkillValue(skill);
                float rawUses = SkillAdvancementFormulas.GetEffectiveSkillUses(playerEntity.SkillUses[(int)skill], playerEntity);
                float needed = GetVanillaUsesNeeded(skill, permVal, playerEntity);
                RenderVspProgressBar(targetImagePanel, style, new VspBarRowContext
                {
                    RowIndex = barIdx,
                    TwoColumn = twoColumn,
                    HasHandToHand = showHandToHandDamage,
                    PermVal = permVal,
                    RawUses = rawUses,
                    Needed = needed,
                    AnyMastered = anyMastered
                }, ref colToggle);
            }
            for (int i = 0; i < matchingCustomSkills.Count; i++, barIdx++)
            {
                var (def, state) = matchingCustomSkills[i];
                float rawUses = SkillAdvancementFormulas.GetEffectiveSkillUses(state.Uses, playerEntity);
                float needed = SkillAdvancementFormulas.GetTalliesNeededForAdvancement(def, state, playerEntity);
                RenderVspProgressBar(targetImagePanel, style, new VspBarRowContext
                {
                    RowIndex = barIdx,
                    TwoColumn = twoColumn,
                    HasHandToHand = showHandToHandDamage,
                    PermVal = state.Level,
                    RawUses = rawUses,
                    Needed = needed,
                    AnyMastered = anyMastered
                }, ref colToggle);
            }
            return barIdx;
        }
        private static void RenderVspProgressBar(
        Panel targetImagePanel,
        VspProgressStyle style,
        VspBarRowContext row,
        ref bool isSecondColumn)
        {
            float clampedUses = Mathf.Min(row.RawUses, row.Needed);
            Rect rect = ComputeVspBarRect(style, row, ref isSecondColumn);
            Panel barContainer = DaggerfallUI.AddPanel(rect, targetImagePanel);
            if (style.ProgressDisplayType == 0 || style.ProgressDisplayType == 2)
                RenderVspBarFill(barContainer, style, row, clampedUses);
            if (style.ProgressDisplayType == 0 || style.ProgressDisplayType == 1)
                RenderVspBarLabel(barContainer, style, row, clampedUses);
        }
        private static Rect ComputeVspBarRect(VspProgressStyle style, VspBarRowContext row, ref bool isSecondColumn)
        {
            if (!row.TwoColumn)
            {
                int xAdj = DaggerfallUnity.Settings.SDFFontRendering ? -5 : 13;
                int yAdj = row.HasHandToHand ? 7 : 0;
                return new Rect(style.ProgressBarPosX + xAdj, style.ProgressBarPosY + yAdj + row.RowIndex * 7 - 8, style.ProgressBarWidth, 5f);
            }
            if (!isSecondColumn)
            {
                int xAdj = DaggerfallUnity.Settings.SDFFontRendering ? 0 : 15;
                float yAdj = row.HasHandToHand ? 0f : -7f;
                isSecondColumn = true;
                return new Rect(style.ProgressBarPosX + xAdj + style.MiscOffsetX, style.ProgressBarPosY + yAdj + row.RowIndex * 3.5f + style.MiscOffsetY, style.ProgressBarWidth, 5f);
            }
            int rightXAdj = DaggerfallUnity.Settings.SDFFontRendering ? 100 : 138;
            float rightYAdj = row.HasHandToHand ? 0f : -7f;
            isSecondColumn = false;
            return new Rect(style.ProgressBarPosX + rightXAdj + style.ProgressBarWidth + style.MiscOffsetX, style.ProgressBarPosY + rightYAdj + row.RowIndex * 3.5f - 3f + style.MiscOffsetY, style.ProgressBarWidth, 5f);
        }
        private static void RenderVspBarFill(Panel barContainer, VspProgressStyle style, VspBarRowContext row, float clampedUses)
        {
            Panel fillPanel = DaggerfallUI.AddPanel(new Rect(1f, 0f, style.ProgressBarWidth, 5f), barContainer);
            if (row.PermVal >= 100)
            {
                fillPanel.BackgroundColor = style.MasteredBarColor;
            }
            else if (row.AnyMastered && row.PermVal >= 95)
            {
                fillPanel.BackgroundColor = style.MaxedBarColor;
            }
            else if (clampedUses >= row.Needed)
            {
                fillPanel.BackgroundColor = style.ReadyToLevelBarColor;
            }
            else
            {
                int partialWidth = (int)Mathf.Floor(clampedUses / Mathf.Max(1f, row.Needed) * style.ProgressBarWidth);
                fillPanel = DaggerfallUI.AddPanel(new Rect(1f, 0f, partialWidth, 5f), barContainer);
                fillPanel.BackgroundColor = style.ProgressBarColor;
            }
            DaggerfallUI.AddOutline(new Rect(0f, 0f, style.ProgressBarWidth, 5f), style.ProgressBarOutlineColor, barContainer);
        }
        private static void RenderVspBarLabel(Panel barContainer, VspProgressStyle style, VspBarRowContext row, float clampedUses)
        {
            TextLabel label = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(0f, 1f), string.Empty, barContainer);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.TextScale = style.ProgressTextScale;
            label.TextColor = style.ProgressTextColor;
            label.Text = FormatVspBarLabelText(style, row, clampedUses);
        }
        private static string FormatVspBarLabelText(VspProgressStyle style, VspBarRowContext row, float clampedUses)
        {
            if (style.ProgressTextType != 2)
            {
                if (row.PermVal >= 100)
                    return style.BracketLeft + "MASTERED" + style.BracketRight;
                if (row.AnyMastered && row.PermVal >= 95)
                    return style.BracketLeft + "MAXED" + style.BracketRight;
                if (clampedUses >= row.Needed)
                    return style.BracketLeft + "READY" + style.BracketRight;
            }
            if (style.ProgressTextType == 0)
                return string.Format(style.BracketLeft + "{0} / {1}" + style.BracketRight, clampedUses, row.Needed);
            if (style.ProgressTextType == 1)
                return string.Format(style.BracketLeft + "{0}" + style.BracketRight, row.Needed - clampedUses);
            return string.Format(style.BracketLeft + "{0} / {1}" + style.BracketRight, row.RawUses, row.Needed);
        }
        private static TextFile.Token[] CreateVspVanillaTokens(
        PlayerEntity playerEntity,
        DFCareer.Skills skill,
        VspTokenLayout layout)
        {
            bool recentlyIncreased = playerEntity.GetSkillRecentlyIncreased(skill);
            TextFile.Formatting formatting = recentlyIncreased ? TextFile.Formatting.TextHighlight : TextFile.Formatting.Text;
            string name = DaggerfallUnity.Instance.TextProvider.GetSkillName(skill);
            string valText = $"{playerEntity.Skills.GetLiveSkillValue(skill)}";
            string statText = DaggerfallUnity.Instance.TextProvider.GetAbbreviatedStatName(DaggerfallSkills.GetPrimaryStat(skill));
            return BuildVspTokenRow(name, valText, statText, formatting, layout);
        }
        private static TextFile.Token[] CreateVspCustomTokens(
        CustomSkillDefinition def,
        CustomSkillState state,
        VspTokenLayout layout)
        {
            short liveLevel = CustomSkillModifierSystem.GetLiveSkillLevel(def.SkillId);
            TextFile.Formatting formatting = TextFile.Formatting.Text;
            if (liveLevel > state.Level)
                formatting = TextFile.Formatting.TextHighlight;
            else if (liveLevel < state.Level)
                formatting = TextFile.Formatting.TextQuestion;
            string valText = $"{liveLevel}";
            string statText = DaggerfallUnity.Instance.TextProvider.GetAbbreviatedStatName(def.GoverningStat);
            return BuildVspTokenRow(def.DisplayName, valText, statText, formatting, layout);
        }
        private static TextFile.Token[] BuildVspTokenRow(
        string displayName,
        string valText,
        string statText,
        TextFile.Formatting formatting,
        VspTokenLayout layout)
        {
            var list = new List<TextFile.Token>();
            var nameToken = new TextFile.Token { formatting = formatting, text = displayName };
            var valToken = new TextFile.Token { formatting = formatting, text = valText };
            var statToken = new TextFile.Token { formatting = formatting, text = statText };
            if (!layout.TwoColumn)
                BuildSingleColumnTokenRow(list, nameToken, valToken, statToken, layout);
            else
                BuildTwoColumnTokenRow(list, nameToken, valToken, statToken, layout);
            return list.ToArray();
        }
        private static void BuildSingleColumnTokenRow(
        List<TextFile.Token> list,
        TextFile.Token nameToken,
        TextFile.Token valToken,
        TextFile.Token statToken,
        VspTokenLayout layout)
        {
            var posToken = new TextFile.Token { formatting = TextFile.Formatting.PositionPrefix };
            list.Add(nameToken);
            posToken.x = DaggerfallUnity.Settings.SDFFontRendering ? (65 + layout.ProgressBarWidth) : (75 + layout.ProgressBarWidth);
            list.Add(posToken);
            list.Add(valToken);
            AppendGoverningStatTokens(list, statToken, layout, sdfOffset: 78, classicOffset: 92);
        }
        private static void BuildTwoColumnTokenRow(
        List<TextFile.Token> list,
        TextFile.Token nameToken,
        TextFile.Token valToken,
        TextFile.Token statToken,
        VspTokenLayout layout)
        {
            var posToken = new TextFile.Token { formatting = TextFile.Formatting.PositionPrefix };
            if (layout.StartPosition != 0)
            {
                posToken.x = layout.StartPosition;
                list.Add(posToken);
            }
            list.Add(nameToken);
            posToken.x = layout.StartPosition + 50;
            list.Add(posToken);
            posToken.x = DaggerfallUnity.Settings.SDFFontRendering
            ? (layout.StartPosition + 70 + layout.ProgressBarWidth)
            : (layout.StartPosition + 80 + layout.ProgressBarWidth);
            list.Add(posToken);
            list.Add(valToken);
            AppendGoverningStatTokens(list, statToken, layout, sdfOffset: 83, classicOffset: 97);
        }
        private static void AppendGoverningStatTokens(
        List<TextFile.Token> list,
        TextFile.Token statToken,
        VspTokenLayout layout,
        int sdfOffset,
        int classicOffset)
        {
            if (!layout.GovernAttributeText)
                return;
            var posToken = new TextFile.Token
            {
                formatting = TextFile.Formatting.PositionPrefix,
                x = DaggerfallUnity.Settings.SDFFontRendering
            ? (layout.StartPosition + sdfOffset + layout.ProgressBarWidth)
            : (layout.StartPosition + classicOffset + layout.ProgressBarWidth)
            };
            list.Add(posToken);
            list.Add(statToken);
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
            player.Level));
        }
    }
}