using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    public static class CustomSkillBookService
    {
        public const string SkillBooksGuid = "c92d5264-c384-4fbc-886b-bbc695510eaa";
        public const int BasicCustomSkillBookTemplateIndex = 580;
        public const int AdvancedCustomSkillBookTemplateIndex = 581;

        private static bool detectionDone = false;
        private static bool isSkillBooksActive = false;
        private static bool readingPromptEnabled = false;

        public static bool IsSkillBooksActive
        {
            get
            {
                if (!detectionDone)
                    Initialize();
                return isSkillBooksActive;
            }
        }

        public static bool ReadingPromptEnabled => readingPromptEnabled;

        public static void Initialize()
        {
            CustomSkillFrameworkMod.LogTrace("CustomSkillBookService.Initialize: enter.");
            detectionDone = true;
            isSkillBooksActive = false;
            readingPromptEnabled = false;

            Mod sbMod = ModCompatHelper.FindEnabledMod(SkillBooksGuid, ModCompatKeys.MOD_SKILL_BOOKS, "SkillBooks");
            if (sbMod == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillBookService.Initialize: early exit (Skill Books mod not active).");
                return;
            }

            isSkillBooksActive = true;

            try
            {
                if (ModCompatHelper.TryGetSettings(sbMod, out var settings))
                {
                    readingPromptEnabled = settings.GetValue<bool>("General", "ReadingPrompt");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[CustomSkillFramework] Could not read Skill Books ReadingPrompt setting: " + ex.Message);
            }

            DaggerfallUnity.Instance.ItemHelper.RegisterCustomItem(
                BasicCustomSkillBookTemplateIndex,
                ItemGroups.UselessItems2,
                typeof(CustomBasicSkillBook)
            );
            DaggerfallUnity.Instance.ItemHelper.RegisterCustomItem(
                AdvancedCustomSkillBookTemplateIndex,
                ItemGroups.UselessItems2,
                typeof(CustomAdvancedSkillBook)
            );

            CustomSkillBookLootHook.Initialize();
            CustomSkillFrameworkMod.LogTrace($"CustomSkillBookService.Initialize: exit (active=true, ReadingPrompt={readingPromptEnabled}, Templates={BasicCustomSkillBookTemplateIndex}/{AdvancedCustomSkillBookTemplateIndex}).");
        }


        public static List<CustomSkillDefinition> GetBookEligibleSkills()
        {
            var eligible = new List<CustomSkillDefinition>();
            foreach (var kvp in CustomSkillRegistry.Definitions)
            {
                CustomSkillDefinition def = kvp.Value;
                if (def != null && def.AllowSkillBook &&
                    (SkillUnlockManager.IsSkillUnlocked(def.SkillId) || def.AllowBookWhileHidden))
                {
                    eligible.Add(def);
                }
            }
            return eligible;
        }

        public static CustomSkillDefinition GetRandomBookEligibleSkill()
        {
            List<CustomSkillDefinition> eligible = GetBookEligibleSkills();
            if (eligible.Count == 0)
                return null;

            return eligible[UnityEngine.Random.Range(0, eligible.Count)];
        }

        public static string GetBookTitle(CustomSkillDefinition def, bool isAdvanced)
        {
            if (def == null)
                return isAdvanced ? "Advanced Skill Book" : "Basic Skill Book";

            if (isAdvanced)
            {
                return !string.IsNullOrWhiteSpace(def.AdvancedBookTitle)
                    ? def.AdvancedBookTitle
                    : $"Advanced Treatise on {def.DisplayName}";
            }

            return !string.IsNullOrWhiteSpace(def.BasicBookTitle)
                ? def.BasicBookTitle
                : $"Fundamentals of {def.DisplayName}";
        }

        public static DaggerfallUnityItem CreateCustomSkillBook(string specificSkillId = null, bool isAdvanced = false)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillBookService.CreateCustomSkillBook: enter (specificSkillId='{specificSkillId ?? "null"}', isAdvanced={isAdvanced}).");

            if (!IsSkillBooksActive)
            {
                Debug.LogWarning("[CustomSkillFramework] Skill Books mod was not found or is disabled; cannot spawn custom skill book.");
                CustomSkillFrameworkMod.LogTrace("CustomSkillBookService.CreateCustomSkillBook: early exit (Skill Books mod inactive).");
                return null;
            }

            CustomSkillDefinition targetDef = !string.IsNullOrWhiteSpace(specificSkillId)
                ? CustomSkillRegistry.FindDefinition(specificSkillId)
                : GetRandomBookEligibleSkill();

            if (targetDef == null)
            {
                Debug.LogWarning($"[CustomSkillFramework] Cannot create custom skill book: no book-eligible custom skill matched '{specificSkillId ?? "<random>"}'.");
                CustomSkillFrameworkMod.LogTrace($"CustomSkillBookService.CreateCustomSkillBook: early exit (no book-eligible skill matched '{specificSkillId ?? "<random>"}').");
                return null;
            }

            int templateIndex = isAdvanced
                ? AdvancedCustomSkillBookTemplateIndex
                : BasicCustomSkillBookTemplateIndex;

            CustomSkillBookBase.PendingSkillId = targetDef.SkillId;
            try
            {
                DaggerfallUnityItem item = ItemBuilder.CreateItem(ItemGroups.UselessItems2, templateIndex);
                if (item is CustomSkillBookBase customBook)
                {
                    customBook.BindToSkill(targetDef.SkillId);
                }
                CustomSkillFrameworkMod.LogTrace($"CustomSkillBookService.CreateCustomSkillBook: exit (SkillId='{targetDef.SkillId}', isAdvanced={isAdvanced}, title='{item?.shortName ?? "null"}').");
                return item;
            }
            finally
            {
                CustomSkillBookBase.PendingSkillId = null;
            }
        }

        public static void ReadCustomSkillBook(CustomSkillBookBase book, CustomSkillDefinition def)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillBookService.ReadCustomSkillBook: enter (SkillId='{def?.SkillId ?? "null"}', isAdvanced={book?.IsAdvanced ?? false}).");

            PlayerEntity playerEntity = GameManager.Instance?.PlayerEntity;
            if (book == null || def == null || playerEntity == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillBookService.ReadCustomSkillBook: early exit (book, def, or playerEntity is null).");
                return;
            }

            SkillEventTriggerSystem.FireEvent("OnSkillBookRead", 1);
            SkillEventTriggerSystem.FireEvent($"OnSkillBookRead:{def.SkillId}", 1);

            bool isAdvanced = book.IsAdvanced;
            int maxCap = GetSkillCapForTier(CustomSkillRegistry.GetSkillTier(def.SkillId));
            int minReq = 0;

            if (isAdvanced)
            {
                maxCap += 20;
                minReq += 40;
            }

            short liveSkill = CustomSkillModifierSystem.GetLiveSkillLevel(def.SkillId);
            bool eligible = liveSkill <= maxCap && liveSkill >= minReq;
            bool tooSkilled = liveSkill > maxCap;

            if (!eligible && !tooSkilled)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillBookService.ReadCustomSkillBook: early exit (liveSkill {liveSkill} < minReq {minReq}; too advanced).");
                DaggerfallUI.MessageBox("This book is too advanced for you.");
                return;
            }


            DaggerfallDateTime now = DaggerfallUnity.Instance.WorldTime.Now;
            now.RaiseTime(3600f);

            if (def.IsMagicSkill)
            {
                playerEntity.CurrentMagicka = Mathf.Max(0, playerEntity.CurrentMagicka - (playerEntity.MaxMagicka / 4));
            }
            playerEntity.DecreaseFatigue(990);

            if (eligible)
            {
                ApplySkillBookTally(def, isAdvanced, playerEntity);
            }

            book.currentCondition--;
            if (book.currentCondition <= 0)
            {
                if (playerEntity.Items.Contains(book))
                    playerEntity.Items.RemoveItem(book);
                else
                    playerEntity.WagonItems.RemoveItem(book);

                if (def.IsMagicSkill && isAdvanced)
                    DaggerfallUI.MessageBox("The tablet cracks, and the magic energies within fades away.");
                else if (def.IsMagicSkill)
                    DaggerfallUI.MessageBox("The tomes have become so worn you are no longer able to decipher them.");
                else
                    DaggerfallUI.MessageBox("The book is so old and worn it has become unreadable.");

                DaggerfallUI.Instance?.InventoryWindow?.Refresh();
            }
            else if (eligible)
            {
                DaggerfallUI.MessageBox($"You learn more about the skill {def.DisplayName}.");
            }
            else
            {
                DaggerfallUI.MessageBox("You spend an hour reading, but learn nothing new.");
            }
            CustomSkillFrameworkMod.LogTrace($"CustomSkillBookService.ReadCustomSkillBook: exit (SkillId='{def.SkillId}', eligible={eligible}, tooSkilled={tooSkilled}, remainingCondition={book.currentCondition}).");
        }

        internal static void ApplySkillBookTally(CustomSkillDefinition def, bool isAdvanced, PlayerEntity playerEntity)
        {
            int intDiv = playerEntity.Stats.LiveIntelligence / 10;
            int advBonus = isAdvanced ? 5 : 0;
            int advMult = Mathf.Max(1, Mathf.RoundToInt(def.AdvancementMultiplier));
            int rawTally = UnityEngine.Random.Range(intDiv - 1, intDiv + advBonus) * advMult;
            short finalTally = (short)Mathf.Max(1, rawTally);
            CustomSkillFrameworkMod.LogTrace($"SkillBook study tallied +{finalTally} uses for '{def.SkillId}' ({def.DisplayName}).");
            CustomSkillRegistry.TallySkill(def.SkillId, finalTally);
        }

        internal static int GetSkillCapForTier(CustomSkillTier tier)
        {
            switch (tier)
            {
                case CustomSkillTier.Primary: return 70;
                case CustomSkillTier.Major: return 60;
                case CustomSkillTier.Minor: return 50;
                default: return 40;
            }
        }

        public static int ComputeDeterministicSkillHash(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId))
                return 0;

            string normalized = skillId.Trim().ToLowerInvariant();
            unchecked
            {
                uint hash = 2166136261u;
                for (int i = 0; i < normalized.Length; i++)
                {
                    hash ^= normalized[i];
                    hash *= 16777619u;
                }
                return (int)hash;
            }
        }
        public static CustomSkillDefinition ResolveSkillFromBook(CustomSkillBookBase book)
        {
            if (book == null)
                return null;
            CustomSkillDefinition hashMatch = null;
            foreach (var kvp in CustomSkillRegistry.Definitions)
            {
                CustomSkillDefinition def = kvp.Value;
                if (def == null)
                    continue;
                if (ComputeDeterministicSkillHash(def.SkillId) == book.message)
                {
                    if (!string.IsNullOrWhiteSpace(book.shortName) &&
                    string.Equals(GetBookTitle(def, book.IsAdvanced), book.shortName, StringComparison.OrdinalIgnoreCase))
                    {
                        return def;
                    }
                    if (hashMatch == null)
                        hashMatch = def;
                }
            }
            return hashMatch;
        }
    }
}