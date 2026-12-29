using System;
using System.Collections.Generic;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Hooks Daggerfall Unity's guild training windows and skill picker <see cref="ListBox"/>
    /// to inject eligible custom skills alongside vanilla skills and delegate selection to
    /// <see cref="GuildTrainingSessionExecutor"/>.
    /// </summary>
    public static class CustomGuildTrainingHook
    {
        private const string FIELD_GUILD = "guild";
        private const string PROP_GUILD = "Guild";

        private static bool isHooked;
        private static IGuild activeGuildForTraining;
        private static DaggerfallGuildServiceTraining activeTrainingWindow;
        private static DaggerfallListPickerWindow pendingTrainingPicker;

        // Verified against DaggerfallGuildServicePopupWindow.cs line 64 (protected IGuild guild;)
        private static readonly FieldInfo guildWindowGuildField =
            typeof(DaggerfallGuildServicePopupWindow).GetField(FIELD_GUILD, BindingFlags.Instance | BindingFlags.NonPublic);

        // Verified against DaggerfallGuildServiceTraining.cs line 33 (protected IGuild Guild { get; private set; })
        private static readonly PropertyInfo trainingWindowGuildProp =
            typeof(DaggerfallGuildServiceTraining).GetProperty(PROP_GUILD, BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo listBoxOnUseSelectedField =
            typeof(ListBox).GetField(DfuReflectionKeys.FIELD_ON_USE_SELECTED_ITEM, BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>
        /// Subscribes to <see cref="WindowRouter"/> window-change notifications once to intercept guild training pickers.
        /// </summary>
        public static void Initialize()
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomGuildTrainingHook.Initialize: enter (alreadyHooked={isHooked}).");

            if (isHooked)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("CustomGuildTrainingHook.Initialize: early exit (already initialized).");
                return;
            }

            WindowRouter.OnAnyWindowChange(OnWindowChange);
            isHooked = true;

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("CustomGuildTrainingHook.Initialize: exit (initialized=true).");
        }


        private static void OnWindowChange(IUserInterfaceWindow topWindow)
        {
            if (topWindow is DaggerfallGuildServicePopupWindow guildWindow)
            {
                activeGuildForTraining = guildWindowGuildField?.GetValue(guildWindow) as IGuild;
                return;
            }

            if (topWindow is DaggerfallGuildServiceTraining trainWindow)
            {
                activeTrainingWindow = trainWindow;
                IGuild winGuild = trainingWindowGuildProp?.GetValue(trainWindow, null) as IGuild;
                if (winGuild != null)
                    activeGuildForTraining = winGuild;
                return;
            }

            if (topWindow is DaggerfallListPickerWindow picker)
            {
                if (picker.PreviousWindow is DaggerfallGuildServiceTraining parentTrainingWin)
                {
                    activeTrainingWindow = parentTrainingWin;
                    IGuild winGuild = trainingWindowGuildProp?.GetValue(parentTrainingWin, null) as IGuild;
                    if (winGuild != null)
                        activeGuildForTraining = winGuild;
                }

                bool isTraining = IsSkillTrainingPicker(picker);
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"ListPicker opened: prev={picker.PreviousWindow?.GetType().Name ?? "null"}, activeGuild={activeGuildForTraining?.GetGuildName() ?? "null"}, isTraining={isTraining}, items={picker.ListBox?.ListItems.Count ?? 0}.");

                if (activeGuildForTraining != null && isTraining)
                {
                    DaggerfallGuildServiceTraining parentTraining =
                        (picker.PreviousWindow as DaggerfallGuildServiceTraining) ?? activeTrainingWindow;
                    InjectCustomSkillsIntoTrainingPicker(picker, activeGuildForTraining, parentTraining);
                }
            }
        }

        private static bool IsSkillTrainingPicker(DaggerfallListPickerWindow picker)
        {
            if (picker?.ListBox == null)
                return false;

            if (picker.PreviousWindow is DaggerfallGuildServiceTraining)
                return true;

            if (picker.ListBox.ListItems.Count == 0)
                return false;

            object firstTag = picker.ListBox.ListItems[0].tag;
            if (firstTag is DFCareer.Skills)
                return true;

            return firstTag is int intTag && Enum.IsDefined(typeof(DFCareer.Skills), intTag);
        }

        private static void InjectCustomSkillsIntoTrainingPicker(
            DaggerfallListPickerWindow picker,
            IGuild guild,
            DaggerfallGuildServiceTraining trainingWindow)
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomGuildTrainingHook.InjectCustomSkillsIntoTrainingPicker: enter (guild='{guild?.GetGuildName() ?? "null"}', factionId={guild?.GetFactionId() ?? -1}, existingItems={picker?.ListBox?.ListItems.Count ?? -1}).");

            if (picker?.ListBox == null)
                return;

            List<GuildCustomSkillBinding> customTrainSkills = CustomGuildRegistry.GetTrainingSkillsForGuild(guild);
            if (customTrainSkills.Count == 0 || ContainsCustomTrainingEntries(picker.ListBox))
                return;

            List<KeyValuePair<string, object>> combinedEntries =
                BuildSortedTrainingEntries(picker.ListBox, customTrainSkills, guild, trainingWindow, out int addedCount);
            if (addedCount == 0)
                return;

            PopulateAndHookTrainingPicker(picker, combinedEntries);

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CustomGuildTrainingHook.InjectCustomSkillsIntoTrainingPicker: exit (guild='{guild.GetGuildName()}', addedCount={addedCount}, totalItems={combinedEntries.Count}).");
        }

        private static bool ContainsCustomTrainingEntries(ListBox listBox)
        {
            for (int i = 0; i < listBox.ListItems.Count; i++)
            {
                if (listBox.ListItems[i].tag is CustomTrainingEntry)
                    return true;
            }
            return false;
        }

        private static List<KeyValuePair<string, object>> BuildSortedTrainingEntries(
            ListBox listBox,
            List<GuildCustomSkillBinding> customTrainSkills,
            IGuild guild,
            DaggerfallGuildServiceTraining trainingWindow,
            out int addedCount)
        {
            var combinedEntries = new List<KeyValuePair<string, object>>(listBox.ListItems.Count + customTrainSkills.Count);
            for (int i = 0; i < listBox.ListItems.Count; i++)
            {
                ListBox.ListItem existing = listBox.ListItems[i];
                combinedEntries.Add(new KeyValuePair<string, object>(existing.textLabel.Text, existing.tag));
            }

            addedCount = 0;
            for (int i = 0; i < customTrainSkills.Count; i++)
            {
                GuildCustomSkillBinding binding = customTrainSkills[i];
                if (!CustomSkillRegistry.Definitions.TryGetValue(binding.SkillId, out CustomSkillDefinition def))
                    continue;

                combinedEntries.Add(new KeyValuePair<string, object>(def.DisplayName, new CustomTrainingEntry
                {
                    Binding = binding,
                    Definition = def,
                    Guild = guild,
                    TrainingWindow = trainingWindow
                }));
                addedCount++;
            }

            combinedEntries.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
            return combinedEntries;
        }

        private static void PopulateAndHookTrainingPicker(
            DaggerfallListPickerWindow picker,
            List<KeyValuePair<string, object>> combinedEntries)
        {
            picker.ListBox.ClearItems();
            for (int i = 0; i < combinedEntries.Count; i++)
            {
                picker.ListBox.AddItem(combinedEntries[i].Key, out ListBox.ListItem item);
                item.tag = combinedEntries[i].Value;
            }

            pendingTrainingPicker = picker;
            if (listBoxOnUseSelectedField?.GetValue(picker.ListBox) != null)
            {
                TickPendingTrainingPickerWrap();
            }
            else
            {
                // Attach immediately so programmatic/early UseSelectedItem() works before Setup(),
                // while TickPendingTrainingPickerWrap() will wrap Setup()'s ListBox_OnUseSelectedItem once Draw() runs
                picker.ListBox.OnUseSelectedItem += OnEarlyCustomTrainingSelected;
            }
        }

        private static void OnEarlyCustomTrainingSelected()
        {
            DaggerfallListPickerWindow picker = pendingTrainingPicker;
            if (picker?.ListBox == null)
                return;

            int idx = picker.ListBox.SelectedIndex;
            ListBox.ListItem selected = (idx >= 0 && idx < picker.ListBox.ListItems.Count)
                ? picker.ListBox.ListItems[idx]
                : null;

            if (selected?.tag is CustomTrainingEntry customEntry)
            {
                pendingTrainingPicker = null;
                picker.ListBox.ClearItems();
                picker.CloseWindow();
                GuildTrainingSessionExecutor.Execute(customEntry);
            }
        }

        /// <summary>
        /// Wraps <see cref="DaggerfallListPickerWindow"/>'s <c>OnUseSelectedItem</c> handler once
        /// <c>Setup()</c> attaches it, routing custom skill selections to <see cref="GuildTrainingSessionExecutor"/>.
        /// </summary>
        internal static void TickPendingTrainingPickerWrap()
        {
            if (pendingTrainingPicker?.ListBox == null)
                return;

            Delegate currentDelegate = listBoxOnUseSelectedField?.GetValue(pendingTrainingPicker.ListBox) as Delegate;
            if (currentDelegate == null)
                return; // Wait until DaggerfallListPickerWindow.Setup() attaches ListBox_OnUseSelectedItem

            DaggerfallListPickerWindow picker = pendingTrainingPicker;
            pendingTrainingPicker = null;

            if (currentDelegate.Method.DeclaringType == typeof(CustomGuildTrainingHook) &&
                currentDelegate.GetInvocationList().Length == 1)
                return;

            Delegate originalHandler = currentDelegate;
            listBoxOnUseSelectedField?.SetValue(picker.ListBox, null);
            picker.ListBox.OnUseSelectedItem += () =>
            {
                int idx = picker.ListBox.SelectedIndex;
                ListBox.ListItem selected = (idx >= 0 && idx < picker.ListBox.ListItems.Count)
                    ? picker.ListBox.ListItems[idx]
                    : null;
                if (selected?.tag is CustomTrainingEntry customEntry)
                {
                    picker.CloseWindow();
                    GuildTrainingSessionExecutor.Execute(customEntry);
                    return;
                }
                if (originalHandler != null)
                    originalHandler.DynamicInvoke();
                else
                    picker.CloseWindow();
            };
        }
    }
}