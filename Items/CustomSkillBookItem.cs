using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    public abstract class CustomSkillBookBase : DaggerfallUnityItem
    {
        internal static string PendingSkillId = null;
        private static CustomSkillBookBase activeReadingBook = null;

        public abstract bool IsAdvanced { get; }

        public override string ItemName => ResolveDisplayTitle();
        public override string LongName => ResolveDisplayTitle();

        protected CustomSkillBookBase(int templateIndex)
            : base(ItemGroups.UselessItems2, templateIndex)
        {
            string targetId = PendingSkillId;
            PendingSkillId = null;

            if (string.IsNullOrWhiteSpace(targetId))
            {
                CustomSkillDefinition randomDef = CustomSkillBookService.GetRandomBookEligibleSkill();
                if (randomDef != null)
                    targetId = randomDef.SkillId;
            }

            if (!string.IsNullOrWhiteSpace(targetId))
            {
                BindToSkill(targetId);
            }

            if (UnityEngine.Random.Range(1, 3) > 1)
            {
                dyeColor = DyeColors.Red;
            }
        }

        public void BindToSkill(string skillId)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillBookBase.BindToSkill: enter (SkillId='{skillId ?? "null"}', IsAdvanced={IsAdvanced}).");
            if (string.IsNullOrWhiteSpace(skillId))
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillBookBase.BindToSkill: early exit (null or empty SkillId).");
                return;
            }

            message = CustomSkillBookService.ComputeDeterministicSkillHash(skillId);
            if (CustomSkillRegistry.Definitions.TryGetValue(skillId, out CustomSkillDefinition def))
            {
                shortName = CustomSkillBookService.GetBookTitle(def, IsAdvanced);
            }
            else
            {
                shortName = IsAdvanced ? $"Advanced Treatise on {skillId}" : $"Fundamentals of {skillId}";
            }
            CustomSkillFrameworkMod.LogTrace($"CustomSkillBookBase.BindToSkill: exit (SkillId='{skillId}', title='{shortName}', hash={message}).");
        }


        private string ResolveDisplayTitle()
        {
            CustomSkillDefinition def = CustomSkillBookService.ResolveSkillFromBook(this);
            if (def != null)
                return CustomSkillBookService.GetBookTitle(def, IsAdvanced);

            if (!string.IsNullOrWhiteSpace(shortName))
                return shortName;

            return IsAdvanced ? "Advanced Skill Book" : "Basic Skill Book";
        }

        public override bool UseItem(ItemCollection collection)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillBookBase.UseItem: enter (book='{shortName}', IsAdvanced={IsAdvanced}).");

            PlayerEntity playerEntity = GameManager.Instance?.PlayerEntity;
            if (playerEntity == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillBookBase.UseItem: early exit (playerEntity is null).");
                return false;
            }

            if (GameManager.Instance.AreEnemiesNearby(resting: true))
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillBookBase.UseItem: early exit (enemies nearby).");
                DaggerfallUI.MessageBox("There are enemies nearby.");
                return false;
            }

            CustomSkillDefinition def = CustomSkillBookService.ResolveSkillFromBook(this);
            if (def == null)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillBookBase.UseItem: early exit (unrecognized skill hash={message}).");
                DaggerfallUI.MessageBox("The text is written in an unfamiliar dialect you cannot decipher.");
                return false;
            }

            bool isMagic = def.IsMagicSkill;
            int minIntel = isMagic
                ? (IsAdvanced ? 70 : 50)
                : (IsAdvanced ? 50 : 20);

            if (playerEntity.Stats.LiveIntelligence < minIntel)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillBookBase.UseItem: early exit (intelligence {playerEntity.Stats.LiveIntelligence} < minIntel {minIntel}).");
                DaggerfallUI.MessageBox("Your intelligence is too low to learn anything from this book.");
                return false;
            }

            if (playerEntity.CurrentFatigue <= 990)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillBookBase.UseItem: early exit (CurrentFatigue {playerEntity.CurrentFatigue} <= 990).");
                DaggerfallUI.MessageBox("You do not have the stamina to study.");
                return false;
            }

            if (isMagic && playerEntity.CurrentMagicka <= playerEntity.MaxMagicka / 4)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillBookBase.UseItem: early exit (CurrentMagicka {playerEntity.CurrentMagicka} <= {playerEntity.MaxMagicka / 4}).");
                DaggerfallUI.MessageBox("You do not have the magical energies to study.");
                return false;
            }

            activeReadingBook = this;
            if (CustomSkillBookService.ReadingPromptEnabled)
            {
                DaggerfallMessageBox promptBox = new DaggerfallMessageBox(DaggerfallUI.UIManager, DaggerfallUI.UIManager.TopWindow);
                promptBox.SetText(new string[] { "Do you wish to spend an hour studying?" });
                promptBox.OnButtonClick += SkillBookPopup_OnButtonClick;
                promptBox.AddButton(DaggerfallMessageBox.MessageBoxButtons.Yes);
                promptBox.AddButton(DaggerfallMessageBox.MessageBoxButtons.No, defaultButton: true);
                promptBox.AllowCancel = true;
                promptBox.ClickAnywhereToClose = true;
                promptBox.Show();
                CustomSkillFrameworkMod.LogTrace($"CustomSkillBookBase.UseItem: exit (SkillId='{def.SkillId}', readingPromptShown=true, result=true).");
            }
            else
            {
                CustomSkillBookService.ReadCustomSkillBook(this, def);
                CustomSkillFrameworkMod.LogTrace($"CustomSkillBookBase.UseItem: exit (SkillId='{def.SkillId}', immediateRead=true, result=true).");
            }

            return true;
        }


        private static void SkillBookPopup_OnButtonClick(DaggerfallMessageBox sender, DaggerfallMessageBox.MessageBoxButtons messageBoxButton)
        {
            if (messageBoxButton == DaggerfallMessageBox.MessageBoxButtons.Yes)
            {
                if (activeReadingBook != null)
                {
                    CustomSkillDefinition def = CustomSkillBookService.ResolveSkillFromBook(activeReadingBook);
                    if (def != null)
                        CustomSkillBookService.ReadCustomSkillBook(activeReadingBook, def);
                }
            }
            else
            {
                sender.CloseWindow();
            }
        }
    }

    public class CustomBasicSkillBook : CustomSkillBookBase
    {
        public override bool IsAdvanced => false;

        public CustomBasicSkillBook()
            : base(CustomSkillBookService.BasicCustomSkillBookTemplateIndex)
        {
        }

        public override ItemData_v1 GetSaveData()
        {
            ItemData_v1 saveData = base.GetSaveData();
            saveData.className = typeof(CustomBasicSkillBook).ToString();
            return saveData;
        }
    }

    public class CustomAdvancedSkillBook : CustomSkillBookBase
    {
        public override bool IsAdvanced => true;

        public CustomAdvancedSkillBook()
            : base(CustomSkillBookService.AdvancedCustomSkillBookTemplateIndex)
        {
        }

        public override ItemData_v1 GetSaveData()
        {
            ItemData_v1 saveData = base.GetSaveData();
            saveData.className = typeof(CustomAdvancedSkillBook).ToString();
            return saveData;
        }
    }
}
