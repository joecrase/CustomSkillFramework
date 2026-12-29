using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Custom subclass of <see cref="DaggerfallCharacterSheetWindow"/> that hooks the four skill
    /// tier buttons (<c>Primary</c>, <c>Major</c>, <c>Minor</c>, <c>Miscellaneous</c>), hides
    /// neutralized vanilla placeholder skills, formats unlocked custom skills alongside vanilla
    /// skills, and delegates to <see cref="CustomCharacterSheetVspCompat"/> when Viewable Skill Progress is active.
    /// </summary>
    /// <seealso cref="CustomCharacterSheetVspCompat"/>
    /// <seealso cref="PlaceholderSkillNeutralizer"/>
    public class CustomCharacterSheetWindow : DaggerfallCharacterSheetWindow
    {
        private static readonly FieldInfo onMouseClickField =
            typeof(BaseScreenComponent).GetField("OnMouseClick", BindingFlags.Instance | BindingFlags.NonPublic);

        private static bool isHooked = false;
        private static bool isSwappingWindow = false;
        private CustomSkillTier? clickedTierOverride = null;

        public CustomCharacterSheetWindow(IUserInterfaceManager uiManager)
            : base(uiManager)
        {
        }

        public static void Initialize()
        {
            CustomSkillFrameworkMod.LogTrace($"CustomCharacterSheetWindow.Initialize: enter (alreadyHooked={isHooked}).");
            if (isHooked)
            {
                CustomSkillFrameworkMod.LogTrace("CustomCharacterSheetWindow.Initialize: early exit (already initialized).");
                return;
            }

            ForceRegisterWindow();


            // Guard against mods loaded after CSF (such as Viewable Skill Progress)
            // overwriting UIWindowType.CharacterSheet during their Start() method.
            WindowRouter.OnAnyWindowChange(topWindow =>
            {
                if (isSwappingWindow || topWindow == null)
                    return;

                if (topWindow is DaggerfallCharacterSheetWindow sheetWindow && !(sheetWindow is CustomCharacterSheetWindow))
                {
                    isSwappingWindow = true;
                    try
                    {
                        ForceRegisterWindow();
                        IUserInterfaceManager uiMgr = DaggerfallUI.UIManager;
                        sheetWindow.CloseWindow();
                        uiMgr.PushWindow(new CustomCharacterSheetWindow(uiMgr));
                    }
                    finally
                    {
                        isSwappingWindow = false;
                    }
                }
            });

            isHooked = true;
            CustomSkillFrameworkMod.LogTrace("CustomCharacterSheetWindow.Initialize: exit (initialized=true).");
        }

        public static void ForceRegisterWindow()
        {
            CustomSkillFrameworkMod.LogTrace("CustomCharacterSheetWindow.ForceRegisterWindow: enter.");
            UIWindowFactory.RegisterCustomUIWindow(UIWindowType.CharacterSheet, typeof(CustomCharacterSheetWindow));
            CustomSkillFrameworkMod.LogTrace("CustomCharacterSheetWindow.ForceRegisterWindow: exit (registered with UIWindowFactory).");
        }


        protected override void Setup()
        {
            base.Setup();

            // Match the 4 skill buttons created as local variables in DaggerfallCharacterSheetWindow.Setup()
            // at Rect(11, 106/116/126/136, 115, 8)
            for (int i = 0; i < NativePanel.Components.Count; i++)
            {
                if (NativePanel.Components[i] is Button btn && Mathf.Approximately(btn.Position.x, 11f))
                {
                    if (Mathf.Approximately(btn.Position.y, 106f))
                        HookSkillButtonInstance(btn, CustomSkillTier.Primary);
                    else if (Mathf.Approximately(btn.Position.y, 116f))
                        HookSkillButtonInstance(btn, CustomSkillTier.Major);
                    else if (Mathf.Approximately(btn.Position.y, 126f))
                        HookSkillButtonInstance(btn, CustomSkillTier.Minor);
                    else if (Mathf.Approximately(btn.Position.y, 136f))
                        HookSkillButtonInstance(btn, CustomSkillTier.Miscellaneous);
                }
            }
        }

        private void HookSkillButtonInstance(Button btn, CustomSkillTier tier)
        {
            if (onMouseClickField?.GetValue(btn) is BaseScreenComponent.OnMouseClickHandler existingHandler)
            {
                onMouseClickField.SetValue(btn, null);
                btn.OnMouseClick += (sender, position) =>
                {
                    clickedTierOverride = tier;
                    try
                    {
                        existingHandler.Invoke(sender, position);
                    }
                    finally
                    {
                        clickedTierOverride = null;
                    }
                };
            }
        }

        /// <summary>
        /// Displays the character-sheet skill popup for <paramref name="skills"/>, merging unlocked
        /// custom skills for the selected tier, filtering out neutralized placeholder skills, and
        /// keeping legacy-backfilled Miscellaneous skills visible in their original Miscellaneous group.
        /// </summary>
        protected override void ShowSkillsDialog(List<DFCareer.Skills> skills, bool twoColumn = false)
        {
            CustomSkillTier targetTier = clickedTierOverride ?? DetermineTier(skills, twoColumn);
            CustomSkillFrameworkMod.LogTrace($"CustomCharacterSheetWindow.ShowSkillsDialog: enter (targetTier={targetTier}, twoColumn={twoColumn}).");

            List<(CustomSkillDefinition def, CustomSkillState state)> matchingCustomSkills = CollectTierCustomSkills(targetTier);
            List<DFCareer.Skills> visibleVanillaSkills = FilterVisibleVanillaSkills(skills, targetTier, out bool anySkillListAdjusted);

            if (CustomCharacterSheetVspCompat.IsViewableSkillProgressActive)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomCharacterSheetWindow.ShowSkillsDialog: delegating to ViewableSkillProgress compat (vanilla={visibleVanillaSkills.Count}, custom={matchingCustomSkills.Count}).");
                CustomCharacterSheetVspCompat.ShowVspSkillsDialog(
                    uiManager,
                    this,
                    playerEntity,
                    visibleVanillaSkills,
                    matchingCustomSkills,
                    twoColumn
                );
                CustomSkillFrameworkMod.LogTrace("CustomCharacterSheetWindow.ShowSkillsDialog: exit (VSP dialog shown).");
                return;
            }

            if (matchingCustomSkills.Count == 0 && !anySkillListAdjusted)
            {
                CustomSkillFrameworkMod.LogTrace("CustomCharacterSheetWindow.ShowSkillsDialog: early exit (0 custom skills and 0 placeholders filtered; calling base.ShowSkillsDialog).");
                base.ShowSkillsDialog(skills, twoColumn);
                return;
            }

            List<TextFile.Token> tokens = BuildSkillDialogTokens(visibleVanillaSkills, matchingCustomSkills, twoColumn);

            DaggerfallMessageBox messageBox = new DaggerfallMessageBox(uiManager, this);
            messageBox.SetHighlightColor(DaggerfallUI.DaggerfallUnityStatIncreasedTextColor);
            messageBox.SetTextTokens(tokens.ToArray(), null, false);
            messageBox.ClickAnywhereToClose = true;
            messageBox.Show();
            CustomSkillFrameworkMod.LogTrace($"CustomCharacterSheetWindow.ShowSkillsDialog: exit (targetTier={targetTier}, vanillaCount={visibleVanillaSkills.Count}, customCount={matchingCustomSkills.Count}, twoColumn={twoColumn}).");
        }

        /// <summary>
        /// Collects all unlocked custom skills assigned to <paramref name="targetTier"/>.
        /// </summary>
        private static List<(CustomSkillDefinition def, CustomSkillState state)> CollectTierCustomSkills(CustomSkillTier targetTier)
        {
            var matchingCustomSkills = new List<(CustomSkillDefinition def, CustomSkillState state)>();
            foreach (var kvp in CustomSkillRegistry.Definitions)
            {
                if (CustomSkillRegistry.ActiveStates.TryGetValue(kvp.Key, out CustomSkillState state) &&
                    state.IsUnlocked &&
                    state.Tier == targetTier)
                {
                    matchingCustomSkills.Add((kvp.Value, state));
                }
            }
            return matchingCustomSkills;
        }

        /// <summary>
        /// Filters <paramref name="skills"/> to visible vanilla skills for <paramref name="targetTier"/>,
        /// excluding <see cref="DFCareer.Skills.None"/> and neutralized placeholder career skills,
        /// excluding legacy-backfilled slots from Primary/Major/Minor, and restoring legacy-backfilled
        /// Miscellaneous skills back into the Miscellaneous list in vanilla enum order.
        /// </summary>
        /// <param name="skills">The raw DFU skill list passed to <see cref="ShowSkillsDialog"/>.</param>
        /// <param name="targetTier">The resolved <see cref="CustomSkillTier"/> being displayed.</param>
        /// <param name="anySkillListAdjusted">
        /// Set to <see langword="true"/> when any placeholder or legacy-backfilled entry was filtered or restored.
        /// </param>
        /// <returns>The ordered list of visible vanilla skills for <paramref name="targetTier"/>.</returns>
        private static List<DFCareer.Skills> FilterVisibleVanillaSkills(
            List<DFCareer.Skills> skills,
            CustomSkillTier targetTier,
            out bool anySkillListAdjusted)
        {
            var visibleVanillaSkills = new List<DFCareer.Skills>();
            anySkillListAdjusted = false;
            if (skills == null)
                return visibleVanillaSkills;

            bool isMiscTier = targetTier == CustomSkillTier.Miscellaneous;
            for (int i = 0; i < skills.Count; i++)
            {
                DFCareer.Skills s = skills[i];
                if (s == DFCareer.Skills.None || CharacterCreationStaging.IsPlaceholderSkill(s))
                {
                    anySkillListAdjusted = true;
                }
                else if (!isMiscTier && CharacterCreationStaging.IsLegacyBackfilledSkill(s))
                {
                    anySkillListAdjusted = true;
                }
                else
                {
                    visibleVanillaSkills.Add(s);
                }
            }

            if (isMiscTier)
            {
                List<DFCareer.Skills> legacyBackfills = CharacterCreationStaging.ExportLegacyBackfilledCareerSkills();
                if (legacyBackfills.Count > 0)
                {
                    bool addedAny = false;
                    for (int i = 0; i < legacyBackfills.Count; i++)
                    {
                        DFCareer.Skills backfillSkill = legacyBackfills[i];
                        if (backfillSkill != DFCareer.Skills.None && !visibleVanillaSkills.Contains(backfillSkill))
                        {
                            visibleVanillaSkills.Add(backfillSkill);
                            addedAny = true;
                        }
                    }

                    if (addedAny)
                    {
                        visibleVanillaSkills.Sort((a, b) => ((int)a).CompareTo((int)b));
                        anySkillListAdjusted = true;
                    }
                }
            }

            return visibleVanillaSkills;
        }


        /// <summary>
        /// Formats the combined single-column or two-column <see cref="TextFile.Token"/> list for
        /// <paramref name="visibleVanillaSkills"/> and <paramref name="matchingCustomSkills"/>.
        /// </summary>
        private List<TextFile.Token> BuildSkillDialogTokens(
            List<DFCareer.Skills> visibleVanillaSkills,
            List<(CustomSkillDefinition def, CustomSkillState state)> matchingCustomSkills,
            bool twoColumn)
        {
            bool secondColumn = false;
            bool showHandToHandDamage = false;
            var tokens = new List<TextFile.Token>();

            for (int i = 0; i < visibleVanillaSkills.Count; i++)
            {
                DFCareer.Skills skill = visibleVanillaSkills[i];
                if (skill == DFCareer.Skills.HandToHand)
                    showHandToHandDamage = true;

                int xOffset = (twoColumn && secondColumn) ? 136 : 0;
                AppendColumnarSkillTokens(
                    tokens,
                    DaggerfallUnity.Instance.TextProvider.GetSkillSummary(skill, xOffset),
                    twoColumn,
                    appendTrailingNewline: true,
                    ref secondColumn);
            }

            for (int i = 0; i < matchingCustomSkills.Count; i++)
            {
                var (def, state) = matchingCustomSkills[i];
                bool isLast = i == matchingCustomSkills.Count - 1;
                int xOffset = (twoColumn && secondColumn) ? 136 : 0;

                AppendColumnarSkillTokens(
                    tokens,
                    BuildCustomSkillTokens(def, state, xOffset),
                    twoColumn,
                    appendTrailingNewline: !isLast,
                    ref secondColumn);
            }

            if (showHandToHandDamage)
                AppendHandToHandDamageToken(tokens);

            return tokens;
        }

        /// <summary>
        /// Appends a single skill entry's tokens to <paramref name="tokens"/> and advances single/two-column newline state.
        /// </summary>
        private static void AppendColumnarSkillTokens(
            List<TextFile.Token> tokens,
            IEnumerable<TextFile.Token> entryTokens,
            bool twoColumn,
            bool appendTrailingNewline,
            ref bool secondColumn)
        {
            tokens.AddRange(entryTokens);

            if (!twoColumn)
            {
                if (appendTrailingNewline)
                    tokens.Add(TextFile.NewLineToken);
                return;
            }

            if (!secondColumn)
            {
                secondColumn = true;
            }
            else
            {
                secondColumn = false;
                if (appendTrailingNewline)
                    tokens.Add(TextFile.NewLineToken);
            }
        }

        /// <summary>
        /// Appends DFU's Hand-to-Hand unarmed damage range line at the bottom of the skill popup.
        /// </summary>
        private void AppendHandToHandDamageToken(List<TextFile.Token> tokens)
        {
            tokens.Add(TextFile.NewLineToken);
            int liveHth = playerEntity.Skills.GetLiveSkillValue(DFCareer.Skills.HandToHand);
            int minDamage = FormulaHelper.CalculateHandToHandMinDamage(liveHth);
            int maxDamage = FormulaHelper.CalculateHandToHandMaxDamage(liveHth);
            tokens.Add(new TextFile.Token
            {
                text = string.Format(
                    TextManager.Instance.GetLocalizedText("hthDamageFormatString"),
                    DaggerfallUnity.Instance.TextProvider.GetSkillName(DFCareer.Skills.HandToHand),
                    minDamage,
                    maxDamage),
                formatting = TextFile.Formatting.Text
            });
        }

        /// <summary>
        /// Infers which <see cref="CustomSkillTier"/> corresponds to <paramref name="skills"/> when
        /// <see cref="ShowSkillsDialog"/> is invoked without an explicit button-click override.
        /// </summary>
        private CustomSkillTier DetermineTier(List<DFCareer.Skills> skills, bool twoColumn)
        {
            if (twoColumn)
                return CustomSkillTier.Miscellaneous;

            if (skills != null && skills.Count > 0)
            {
                PlayerEntity pe = GameManager.Instance.PlayerEntity;
                List<DFCareer.Skills> primary = pe.GetPrimarySkills();
                List<DFCareer.Skills> major = pe.GetMajorSkills();
                List<DFCareer.Skills> minor = pe.GetMinorSkills();

                if (ReferenceEquals(skills, primary))
                    return CustomSkillTier.Primary;
                if (ReferenceEquals(skills, major))
                    return CustomSkillTier.Major;
                if (ReferenceEquals(skills, minor))
                    return CustomSkillTier.Minor;

                if (TryMatchTierByContainedSkill(skills, primary, major, minor, out CustomSkillTier matchedTier))
                    return matchedTier;

                return InferEmptyPlaceholderTier(skills.Count, primary, major);
            }

            CustomSkillFrameworkMod.LogTrace("DetermineTier defaulted -> Miscellaneous.");
            return CustomSkillTier.Miscellaneous;
        }

        /// <summary>
        /// Matches <paramref name="skills"/> against <paramref name="primary"/>, <paramref name="major"/>,
        /// and <paramref name="minor"/> by checking the first non-<c>None</c> skill entry.
        /// </summary>
        private static bool TryMatchTierByContainedSkill(
            List<DFCareer.Skills> skills,
            List<DFCareer.Skills> primary,
            List<DFCareer.Skills> major,
            List<DFCareer.Skills> minor,
            out CustomSkillTier matchedTier)
        {
            for (int i = 0; i < skills.Count; i++)
            {
                DFCareer.Skills s = skills[i];
                if (s == DFCareer.Skills.None)
                    continue;

                if (primary.Contains(s))
                {
                    matchedTier = CustomSkillTier.Primary;
                    return true;
                }
                if (major.Contains(s))
                {
                    matchedTier = CustomSkillTier.Major;
                    return true;
                }
                if (minor.Contains(s))
                {
                    matchedTier = CustomSkillTier.Minor;
                    return true;
                }
            }

            matchedTier = CustomSkillTier.Miscellaneous;
            return false;
        }

        /// <summary>
        /// Resolves the fallback tier when all skills in the queried list are <see cref="DFCareer.Skills.None"/>.
        /// </summary>
        private static CustomSkillTier InferEmptyPlaceholderTier(
            int skillCount,
            List<DFCareer.Skills> primary,
            List<DFCareer.Skills> major)
        {
            if (skillCount == 6)
                return CustomSkillTier.Minor;

            if (skillCount == 3)
            {
                bool primaryHasVanilla = primary.Exists(s => s != DFCareer.Skills.None);
                bool majorHasVanilla = major.Exists(s => s != DFCareer.Skills.None);
                if (!majorHasVanilla && primaryHasVanilla)
                    return CustomSkillTier.Major;
                return CustomSkillTier.Primary;
            }

            CustomSkillFrameworkMod.LogTrace("DetermineTier defaulted -> Miscellaneous.");
            return CustomSkillTier.Miscellaneous;
        }
        private static List<TextFile.Token> BuildCustomSkillTokens(CustomSkillDefinition def, CustomSkillState state, int xOffset)
        {
            var list = new List<TextFile.Token>();
            if (xOffset > 0)
            {
                TextFile.Token colTab = TextFile.TabToken;
                colTab.x = xOffset;
                list.Add(colTab);
            }
            list.Add(TextFile.CreateTextToken(def.DisplayName));
            short liveLevel = CustomSkillModifierSystem.GetLiveSkillLevel(def.SkillId);
            TextFile.Formatting valueFormat = TextFile.Formatting.Text;
            if (liveLevel > state.Level)
                valueFormat = TextFile.Formatting.TextHighlight;
            else if (liveLevel < state.Level)
                valueFormat = TextFile.Formatting.TextQuestion;
            TextFile.Token pctTab = TextFile.TabToken;
            pctTab.x = xOffset + 85;
            list.Add(pctTab);
            list.Add(new TextFile.Token { text = $"{liveLevel}%", formatting = valueFormat });
            TextFile.Token statTab = TextFile.TabToken;
            statTab.x = xOffset + 114;
            list.Add(statTab);
            list.Add(TextFile.CreateTextToken(GetShortStatName(def.GoverningStat)));
            return list;
        }
        private static string GetShortStatName(DFCareer.Stats stat)
        {
            switch (stat)
            {
                case DFCareer.Stats.Strength: return "STR";
                case DFCareer.Stats.Intelligence: return "INT";
                case DFCareer.Stats.Willpower: return "WIL";
                case DFCareer.Stats.Agility: return "AGI";
                case DFCareer.Stats.Endurance: return "END";
                case DFCareer.Stats.Personality: return "PER";
                case DFCareer.Stats.Speed: return "SPD";
                case DFCareer.Stats.Luck: return "LUC";
                default: return "INT";
            }
        }
    }
}