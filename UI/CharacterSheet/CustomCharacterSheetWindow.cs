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
    public class CustomCharacterSheetWindow : DaggerfallCharacterSheetWindow
    {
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
            FieldInfo onMouseClickField = typeof(BaseScreenComponent).GetField(
                "OnMouseClick",
                BindingFlags.Instance | BindingFlags.NonPublic
            );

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

        protected override void ShowSkillsDialog(List<DFCareer.Skills> skills, bool twoColumn = false)
        {
            CustomSkillTier targetTier = clickedTierOverride ?? DetermineTier(skills, twoColumn);
            CustomSkillFrameworkMod.LogTrace($"CustomCharacterSheetWindow.ShowSkillsDialog: enter (targetTier={targetTier}, twoColumn={twoColumn}).");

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

            var visibleVanillaSkills = new List<DFCareer.Skills>();
            bool anyPlaceholderFiltered = false;
            if (skills != null)
            {
                foreach (var s in skills)
                {
                    if (s == DFCareer.Skills.None || CharacterCreationStaging.IsPlaceholderSkill(s))
                        anyPlaceholderFiltered = true;
                    else
                        visibleVanillaSkills.Add(s);
                }
            }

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

            if (matchingCustomSkills.Count == 0 && !anyPlaceholderFiltered)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomCharacterSheetWindow.ShowSkillsDialog: early exit (0 custom skills and 0 placeholders filtered; calling base.ShowSkillsDialog).");
                base.ShowSkillsDialog(skills, twoColumn);
                return;
            }

            bool secondColumn = false;
            bool showHandToHandDamage = false;
            List<TextFile.Token> tokens = new List<TextFile.Token>();

            for (int i = 0; i < visibleVanillaSkills.Count; i++)
            {
                if (!showHandToHandDamage && (visibleVanillaSkills[i] == DFCareer.Skills.HandToHand))
                    showHandToHandDamage = true;

                if (!twoColumn)
                {
                    tokens.AddRange(DaggerfallUnity.Instance.TextProvider.GetSkillSummary(visibleVanillaSkills[i], 0));
                    tokens.Add(TextFile.NewLineToken);
                }
                else
                {
                    if (!secondColumn)
                    {
                        tokens.AddRange(DaggerfallUnity.Instance.TextProvider.GetSkillSummary(visibleVanillaSkills[i], 0));
                        secondColumn = true;
                    }
                    else
                    {
                        tokens.AddRange(DaggerfallUnity.Instance.TextProvider.GetSkillSummary(visibleVanillaSkills[i], 136));
                        secondColumn = false;
                        tokens.Add(TextFile.NewLineToken);
                    }
                }
            }

            for (int i = 0; i < matchingCustomSkills.Count; i++)
            {
                var (def, state) = matchingCustomSkills[i];
                bool isLast = (i == matchingCustomSkills.Count - 1);

                if (!twoColumn)
                {
                    tokens.AddRange(BuildCustomSkillTokens(def, state, 0));
                    if (!isLast)
                        tokens.Add(TextFile.NewLineToken);
                }
                else
                {
                    if (!secondColumn)
                    {
                        tokens.AddRange(BuildCustomSkillTokens(def, state, 0));
                        secondColumn = true;
                    }
                    else
                    {
                        tokens.AddRange(BuildCustomSkillTokens(def, state, 136));
                        secondColumn = false;
                        if (!isLast)
                            tokens.Add(TextFile.NewLineToken);
                    }
                }
            }

            if (showHandToHandDamage)
            {
                tokens.Add(TextFile.NewLineToken);
                TextFile.Token hthToken = new TextFile.Token();
                int minDamage = FormulaHelper.CalculateHandToHandMinDamage(playerEntity.Skills.GetLiveSkillValue(DFCareer.Skills.HandToHand));
                int maxDamage = FormulaHelper.CalculateHandToHandMaxDamage(playerEntity.Skills.GetLiveSkillValue(DFCareer.Skills.HandToHand));
                hthToken.text = string.Format(TextManager.Instance.GetLocalizedText("hthDamageFormatString"),
                    DaggerfallUnity.Instance.TextProvider.GetSkillName(DFCareer.Skills.HandToHand), minDamage, maxDamage);
                hthToken.formatting = TextFile.Formatting.Text;
                tokens.Add(hthToken);
            }

            DaggerfallMessageBox messageBox = new DaggerfallMessageBox(uiManager, this);
            messageBox.SetHighlightColor(DaggerfallUI.DaggerfallUnityStatIncreasedTextColor);
            messageBox.SetTextTokens(tokens.ToArray(), null, false);
            messageBox.ClickAnywhereToClose = true;
            messageBox.Show();
            CustomSkillFrameworkMod.LogTrace($"CustomCharacterSheetWindow.ShowSkillsDialog: exit (targetTier={targetTier}, vanillaCount={visibleVanillaSkills.Count}, customCount={matchingCustomSkills.Count}, twoColumn={twoColumn}).");
        }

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
                foreach (DFCareer.Skills s in skills)
                {
                    if (s == DFCareer.Skills.None)
                        continue;
                    if (primary.Contains(s))
                        return CustomSkillTier.Primary;
                    if (major.Contains(s))
                        return CustomSkillTier.Major;
                    if (minor.Contains(s))
                        return CustomSkillTier.Minor;
                }
                if (skills.Count == 6)
                    return CustomSkillTier.Minor;
                if (skills.Count == 3)
                {
                    bool primaryHasVanilla = primary.Exists(s => s != DFCareer.Skills.None);
                    bool majorHasVanilla = major.Exists(s => s != DFCareer.Skills.None);
                    if (!primaryHasVanilla && majorHasVanilla)
                        return CustomSkillTier.Primary;
                    if (!majorHasVanilla && primaryHasVanilla)
                        return CustomSkillTier.Major;
                    return CustomSkillTier.Primary;
                }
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