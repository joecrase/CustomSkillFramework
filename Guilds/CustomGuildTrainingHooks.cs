using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    public static class CustomGuildTrainingConfig
    {
        public static int TrainingHours = 3;
        public static int BaseGoldCostPerLevel = 10;
        public static int MinTallyAmount = 10;
        public static int MaxTallyAmount = 20;
        public static float GlobalPriceMultiplier = 1.0f;
        public static int? GlobalTrainingMax = null;

        public static void ApplyFromDictionary(Dictionary<string, object> dict)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomGuildTrainingConfig.ApplyFromDictionary: enter (keys={dict?.Count ?? 0}).");
            if (dict == null)
            {
                Debug.LogWarning("[CustomSkillFramework] SetTrainingConfig ignored: payload dictionary is null.");
                CustomSkillFrameworkMod.LogTrace("CustomGuildTrainingConfig.ApplyFromDictionary: early exit (null dictionary).");
                return;
            }


            int hours = ModPayloadMapper.GetInt(dict, "TrainingHours", TrainingHours);
            if (hours < 0)
            {
                Debug.LogWarning($"[CustomSkillFramework] SetTrainingConfig clamped negative TrainingHours ({hours}) to 0.");
                hours = 0;
            }
            TrainingHours = hours;

            int costPerLvl = ModPayloadMapper.GetInt(dict, "BaseGoldCostPerLevel", BaseGoldCostPerLevel);
            if (costPerLvl < 0)
            {
                Debug.LogWarning($"[CustomSkillFramework] SetTrainingConfig clamped negative BaseGoldCostPerLevel ({costPerLvl}) to 0.");
                costPerLvl = 0;
            }
            BaseGoldCostPerLevel = costPerLvl;

            int minTally = ModPayloadMapper.GetInt(dict, "MinTallyAmount", MinTallyAmount);
            if (minTally < 0)
            {
                Debug.LogWarning($"[CustomSkillFramework] SetTrainingConfig clamped negative MinTallyAmount ({minTally}) to 0.");
                minTally = 0;
            }
            MinTallyAmount = minTally;

            int maxTally = ModPayloadMapper.GetInt(dict, "MaxTallyAmount", MaxTallyAmount);
            if (maxTally < MinTallyAmount)
            {
                Debug.LogWarning($"[CustomSkillFramework] SetTrainingConfig clamped MaxTallyAmount ({maxTally}) to MinTallyAmount ({MinTallyAmount}).");
                maxTally = MinTallyAmount;
            }
            MaxTallyAmount = maxTally;

            float priceMult = ModPayloadMapper.GetFloat(dict, "GlobalPriceMultiplier", GlobalPriceMultiplier);
            if (priceMult < 0f)
            {
                Debug.LogWarning($"[CustomSkillFramework] SetTrainingConfig clamped negative GlobalPriceMultiplier ({priceMult}) to 0.");
                priceMult = 0f;
            }
            GlobalPriceMultiplier = priceMult;

            if (dict.TryGetValue("GlobalTrainingMax", out object maxObj))
            {
                if (maxObj == null)
                {
                    GlobalTrainingMax = null;
                }
                else
                {
                    int parsedMax = Convert.ToInt32(maxObj);
                    if (parsedMax <= 0)
                    {
                        Debug.LogWarning($"[CustomSkillFramework] SetTrainingConfig ignored non-positive GlobalTrainingMax ({parsedMax}); clearing global cap.");
                        GlobalTrainingMax = null;
                    }
                    else
                    {
                        GlobalTrainingMax = parsedMax;
                    }
                }
            }
            CustomSkillFrameworkMod.LogTrace($"CustomGuildTrainingConfig.ApplyFromDictionary: exit (Hours={TrainingHours}, CostPerLvl={BaseGoldCostPerLevel}, Tally={MinTallyAmount}-{MaxTallyAmount}, PriceMult={GlobalPriceMultiplier}, GlobalMax={GlobalTrainingMax}).");
        }


    }

    public static class CustomGuildTrainingHook
    {
        private class CustomTrainingEntry
        {
            public GuildCustomSkillBinding Binding;
            public CustomSkillDefinition Definition;
            public IGuild Guild;
            public DaggerfallGuildServiceTraining TrainingWindow;
        }

        private const int TooSkilledToTrainTextId = 4022;
        private const int TrainSkillTooManyTimesTextId = 4023;
        private const int NotEnoughGoldTextId = 454;

        private static bool isHooked = false;
        private static IGuild activeGuildForTraining = null;
        private static DaggerfallGuildServiceTraining activeTrainingWindow = null;
        private static DaggerfallListPickerWindow pendingTrainingPicker = null;

        // Verified against DaggerfallGuildServicePopupWindow.cs line 64 (protected IGuild guild;)
        private static readonly FieldInfo guildWindowGuildField =
            typeof(DaggerfallGuildServicePopupWindow).GetField("guild", BindingFlags.Instance | BindingFlags.NonPublic);

        // Verified against DaggerfallGuildServiceTraining.cs line 33 (protected IGuild Guild { get; private set; })
        private static readonly PropertyInfo trainingWindowGuildProp =
            typeof(DaggerfallGuildServiceTraining).GetProperty("Guild", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo listBoxOnUseSelectedField =
            typeof(ListBox).GetField("OnUseSelectedItem", BindingFlags.Instance | BindingFlags.NonPublic);

        public static void Initialize()
        {
            CustomSkillFrameworkMod.LogTrace($"CustomGuildTrainingHook.Initialize: enter (alreadyHooked={isHooked}).");
            if (isHooked)
            {
                CustomSkillFrameworkMod.LogTrace("CustomGuildTrainingHook.Initialize: early exit (already initialized).");
                return;
            }

            WindowRouter.OnAnyWindowChange(OnWindowChange);
            isHooked = true;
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

            if (firstTag is int intTag && Enum.IsDefined(typeof(DFCareer.Skills), intTag))
                return true;

            return false;
        }

        private static void InjectCustomSkillsIntoTrainingPicker(
            DaggerfallListPickerWindow picker,
            IGuild guild,
            DaggerfallGuildServiceTraining trainingWindow)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomGuildTrainingHook.InjectCustomSkillsIntoTrainingPicker: enter (guild='{guild?.GetGuildName() ?? "null"}', factionId={guild?.GetFactionId() ?? -1}, existingItems={picker?.ListBox?.ListItems.Count ?? -1}).");

            if (picker?.ListBox == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomGuildTrainingHook.InjectCustomSkillsIntoTrainingPicker: early exit (picker or ListBox is null).");
                return;
            }

            List<GuildCustomSkillBinding> customTrainSkills = CustomGuildRegistry.GetTrainingSkillsForGuild(guild);
            if (customTrainSkills.Count == 0)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomGuildTrainingHook.InjectCustomSkillsIntoTrainingPicker: early exit (0 matched custom training skills out of {CustomGuildRegistry.Bindings.Count} total bindings).");
                return;
            }

            for (int i = 0; i < picker.ListBox.ListItems.Count; i++)
            {
                if (picker.ListBox.ListItems[i].tag is CustomTrainingEntry)
                {
                    CustomSkillFrameworkMod.LogTrace("CustomGuildTrainingHook.InjectCustomSkillsIntoTrainingPicker: early exit (custom training entries already injected).");
                    return;
                }
            }

            var combinedEntries = new List<KeyValuePair<string, object>>();
            for (int i = 0; i < picker.ListBox.ListItems.Count; i++)
            {
                ListBox.ListItem existing = picker.ListBox.ListItems[i];
                combinedEntries.Add(new KeyValuePair<string, object>(existing.textLabel.Text, existing.tag));
            }

            int addedCount = 0;
            for (int i = 0; i < customTrainSkills.Count; i++)
            {
                GuildCustomSkillBinding binding = customTrainSkills[i];
                if (!CustomSkillRegistry.Definitions.TryGetValue(binding.SkillId, out CustomSkillDefinition def))
                    continue;

                var entry = new CustomTrainingEntry
                {
                    Binding = binding,
                    Definition = def,
                    Guild = guild,
                    TrainingWindow = trainingWindow
                };
                combinedEntries.Add(new KeyValuePair<string, object>(def.DisplayName, entry));
                addedCount++;
            }

            if (addedCount == 0)
            {
                CustomSkillFrameworkMod.LogTrace("CustomGuildTrainingHook.InjectCustomSkillsIntoTrainingPicker: early exit (0 valid CustomSkillDefinitions resolved).");
                return;
            }

            combinedEntries.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));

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
            CustomSkillFrameworkMod.LogTrace($"CustomGuildTrainingHook.InjectCustomSkillsIntoTrainingPicker: exit (guild='{guild.GetGuildName()}', addedCount={addedCount}, totalItems={combinedEntries.Count}).");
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
                ExecuteCustomSkillTraining(customEntry);
            }
        }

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
                    ExecuteCustomSkillTraining(customEntry);
                    return;
                }
                if (originalHandler != null)
                    originalHandler.DynamicInvoke();
                else
                    picker.CloseWindow();
            };
        }

        private static void ExecuteCustomSkillTraining(CustomTrainingEntry entry)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomGuildTrainingHook.ExecuteCustomSkillTraining: enter (SkillId='{entry?.Definition?.SkillId ?? "null"}', DisplayName='{entry?.Definition?.DisplayName ?? "null"}', guild='{entry?.Guild?.GetGuildName() ?? "null"}').");

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null || entry == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomGuildTrainingHook.ExecuteCustomSkillTraining: early exit (player or entry is null).");
                return;
            }
            if (!SkillUnlockManager.IsSkillUnlocked(entry.Definition.SkillId))
            {
                CustomSkillFrameworkMod.LogTrace($"CustomGuildTrainingHook.ExecuteCustomSkillTraining: early exit (skill '{entry.Definition.SkillId}' is locked).");
                string rawMsg = !string.IsNullOrWhiteSpace(entry.Definition.LockedGuildTrainingMessage)
                ? entry.Definition.LockedGuildTrainingMessage
                : "You haven't even learned the basics to begin serious training.";
                string formattedMsg = rawMsg.Contains("%s")
                ? rawMsg.Replace("%s", entry.Definition.DisplayName)
                : rawMsg;
                DaggerfallMessageBox lockedBox = new DaggerfallMessageBox(DaggerfallUI.UIManager, DaggerfallUI.UIManager.TopWindow);
                lockedBox.SetText(formattedMsg);
                lockedBox.ClickAnywhereToClose = true;
                lockedBox.Show();
                return;
            }
            if (entry.TrainingWindow != null &&
            CustomGuildTsoCompat.IsTrainingServiceOverhaulWindow(entry.TrainingWindow))
            {
                CustomSkillFrameworkMod.LogTrace($"CustomGuildTrainingHook.ExecuteCustomSkillTraining: delegating to TrainingServiceOverhaul for '{entry.Definition.SkillId}'.");
                CustomGuildTsoCompat.HandleCustomSkillTraining(
                DaggerfallUI.UIManager,
                entry.TrainingWindow,
                entry.Guild,
                entry.Definition,
                entry.Binding
                );
                SkillEventTriggerSystem.FireEvent("OnGuildTrained", 1);
                CustomSkillFrameworkMod.LogTrace("CustomGuildTrainingHook.ExecuteCustomSkillTraining: exit (delegated to TSO).");
                return;
            }
            DaggerfallDateTime now = DaggerfallUnity.Instance.WorldTime.Now;
            uint elapsedTrainMinutes = now.ToClassicDaggerfallTime() - player.TimeOfLastSkillTraining;
            if (elapsedTrainMinutes < 720)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomGuildTrainingHook.ExecuteCustomSkillTraining: early exit (cooldown active: elapsedMinutes={elapsedTrainMinutes} < 720).");
                ShowRscMessageBox(TrainSkillTooManyTimesTextId);
                return;
            }
            short currentSkillValue = CustomSkillRegistry.GetSkillLevel(entry.Definition.SkillId);
            int maxTrainingCap = CustomGuildRegistry.GetEffectiveMaxTrainingSkill(entry.Binding, entry.Guild);
            if (currentSkillValue > maxTrainingCap)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomGuildTrainingHook.ExecuteCustomSkillTraining: early exit (skill level {currentSkillValue} > maxTrainingCap {maxTrainingCap}).");
                ShowRscMessageBox(TooSkilledToTrainTextId);
                return;
            }
            int vanillaBasePrice = entry.Guild != null
                ? entry.Guild.GetTrainingPrice()
                : (Guild.memberTrainingCost * Mathf.Max(1, player.Level));
            int trainingCost = entry.Binding.TrainingPriceOverride >= 0
                ? entry.Binding.TrainingPriceOverride
                : Mathf.Max(0, Mathf.CeilToInt(vanillaBasePrice * CustomGuildTrainingConfig.GlobalPriceMultiplier));
            if (player.GetGoldAmount() < trainingCost)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomGuildTrainingHook.ExecuteCustomSkillTraining: early exit (insufficient gold: has={player.GetGoldAmount()}, cost={trainingCost}).");
                ShowRscMessageBox(NotEnoughGoldTextId);
                return;
            }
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
            int tallyAward = UnityEngine.Random.Range(CustomGuildTrainingConfig.MinTallyAmount, CustomGuildTrainingConfig.MaxTallyAmount + 1);
            CustomSkillRegistry.TallySkill(entry.Definition.SkillId, (short)tallyAward);
            SkillEventTriggerSystem.FireEvent("OnGuildTrained", 1);
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            CustomSkillFrameworkMod.LogTrace($"CustomGuildTrainingHook.ExecuteCustomSkillTraining: exit (SkillId='{entry.Definition.SkillId}', +{tallyAward} uses, cost={trainingCost}g, cap={maxTrainingCap}, hours={trainingHours}).");
        }

        private static void ShowRscMessageBox(int textId)
        {
            TextFile.Token[] tokens = DaggerfallUnity.Instance.TextProvider.GetRSCTokens(textId);
            if (tokens == null || tokens.Length == 0)
                return;
            DaggerfallMessageBox box = new DaggerfallMessageBox(DaggerfallUI.UIManager, DaggerfallUI.UIManager.TopWindow);
            box.SetTextTokens(tokens);
            box.ClickAnywhereToClose = true;
            box.Show();
        }
    }
}