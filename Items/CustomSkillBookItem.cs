using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Serialization;

namespace CustomSkillFramework
{
    /// <summary>
    /// Base <see cref="DaggerfallUnityItem"/> implementation for custom skill training books,
    /// storing a deterministic skill hash in <see cref="DaggerfallUnityItem.message"/> for save-game
    /// persistence and delegating study validation/prompting to <see cref="SkillBookReaderPromptHelper"/>.
    /// </summary>
    /// <seealso cref="CustomBasicSkillBook"/>
    /// <seealso cref="CustomAdvancedSkillBook"/>
    /// <seealso cref="SkillBookReaderPromptHelper"/>
    /// <seealso cref="CustomSkillBookService"/>
    public abstract class CustomSkillBookBase : DaggerfallUnityItem
    {
        /// <summary>
        /// Gets or sets the target custom skill ID consumed when <see cref="ItemBuilder"/>
        /// instantiates a new custom skill book instance.
        /// </summary>
        internal static string PendingSkillId { get; set; } = null;

        /// <summary>Gets whether this volume is an advanced treatise rather than a basic primer.</summary>
        public abstract bool IsAdvanced { get; }

        /// <inheritdoc />
        public override string ItemName => ResolveDisplayTitle();

        /// <inheritdoc />
        public override string LongName => ResolveDisplayTitle();

        /// <summary>
        /// Initializes a new custom skill book instance for <paramref name="templateIndex"/>,
        /// binding it to <see cref="PendingSkillId"/> or a random book-eligible custom skill.
        /// </summary>
        /// <param name="templateIndex">Registered DFU custom item template index.</param>
        protected CustomSkillBookBase(int templateIndex)
            : base(ItemGroups.UselessItems2, templateIndex)
        {
            string targetId = ConsumePendingSkillId();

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

        /// <summary>
        /// Binds this book instance to <paramref name="skillId"/> by storing its deterministic hash
        /// and resolving its localized/configured display title.
        /// </summary>
        /// <param name="skillId">Target custom skill identifier.</param>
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

        /// <summary>
        /// Atomically reads and clears <see cref="PendingSkillId"/> for constructor initialization.
        /// </summary>
        private static string ConsumePendingSkillId()
        {
            string pending = PendingSkillId;
            PendingSkillId = null;
            return pending;
        }

        /// <summary>
        /// Resolves the live display title from the bound <see cref="CustomSkillDefinition"/>,
        /// falling back to <see cref="DaggerfallUnityItem.shortName"/> or a generic book label.
        /// </summary>
        private string ResolveDisplayTitle()
        {
            CustomSkillDefinition def = CustomSkillBookService.ResolveSkillFromBook(this);
            if (def != null)
                return CustomSkillBookService.GetBookTitle(def, IsAdvanced);

            if (!string.IsNullOrWhiteSpace(shortName))
                return shortName;

            return IsAdvanced ? "Advanced Skill Book" : "Basic Skill Book";
        }

        /// <inheritdoc />
        public override bool UseItem(ItemCollection collection)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillBookBase.UseItem: enter (book='{shortName}', IsAdvanced={IsAdvanced}).");

            PlayerEntity playerEntity = GameManager.Instance?.PlayerEntity;
            if (playerEntity == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillBookBase.UseItem: early exit (playerEntity is null).");
                return false;
            }

            CustomSkillDefinition def = CustomSkillBookService.ResolveSkillFromBook(this);
            if (def == null)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillBookBase.UseItem: early exit (unrecognized skill hash={message}).");
                DaggerfallUI.MessageBox("The text is written in an unfamiliar dialect you cannot decipher.");
                return false;
            }

            if (!SkillBookReaderPromptHelper.CanStudyBook(playerEntity, this, def))
            {
                CustomSkillFrameworkMod.LogTrace($"CustomSkillBookBase.UseItem: early exit (study prerequisites not met for '{def.SkillId}').");
                return false;
            }

            if (CustomSkillBookService.ReadingPromptEnabled)
            {
                SkillBookReaderPromptHelper.ShowReadingConfirmationPrompt(this);
                CustomSkillFrameworkMod.LogTrace($"CustomSkillBookBase.UseItem: exit (SkillId='{def.SkillId}', readingPromptShown=true, result=true).");
            }
            else
            {
                CustomSkillBookService.ReadCustomSkillBook(this, def);
                CustomSkillFrameworkMod.LogTrace($"CustomSkillBookBase.UseItem: exit (SkillId='{def.SkillId}', immediateRead=true, result=true).");
            }

            return true;
        }
    }

    /// <summary>
    /// Concrete basic custom skill primer item (<see cref="CustomSkillBookBase.IsAdvanced"/> = <see langword="false"/>).
    /// </summary>
    public class CustomBasicSkillBook : CustomSkillBookBase
    {
        /// <inheritdoc />
        public override bool IsAdvanced => false;

        /// <summary>Initializes a new basic custom skill book.</summary>
        public CustomBasicSkillBook()
            : base(CustomSkillBookService.BasicCustomSkillBookTemplateIndex)
        {
        }

        /// <inheritdoc />
        public override ItemData_v1 GetSaveData()
        {
            ItemData_v1 saveData = base.GetSaveData();
            saveData.className = typeof(CustomBasicSkillBook).ToString();
            return saveData;
        }
    }

    /// <summary>
    /// Concrete advanced custom skill treatise item (<see cref="CustomSkillBookBase.IsAdvanced"/> = <see langword="true"/>).
    /// </summary>
    public class CustomAdvancedSkillBook : CustomSkillBookBase
    {
        /// <inheritdoc />
        public override bool IsAdvanced => true;

        /// <summary>Initializes a new advanced custom skill book.</summary>
        public CustomAdvancedSkillBook()
            : base(CustomSkillBookService.AdvancedCustomSkillBookTemplateIndex)
        {
        }

        /// <inheritdoc />
        public override ItemData_v1 GetSaveData()
        {
            ItemData_v1 saveData = base.GetSaveData();
            saveData.className = typeof(CustomAdvancedSkillBook).ToString();
            return saveData;
        }
    }
}
