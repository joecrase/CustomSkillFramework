using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Evaluates player study prerequisites (enemy proximity, intelligence, fatigue, and magicka)
    /// for custom skill books and manages the optional confirmation popup dialog.
    /// </summary>
    /// <seealso cref="CustomSkillBookBase"/>
    /// <seealso cref="CustomSkillBookService"/>
    internal static class SkillBookReaderPromptHelper
    {
        private static CustomSkillBookBase activeReadingBook = null;

        /// <summary>
        /// Validates whether <paramref name="playerEntity"/> satisfies all physical, mental, and
        /// safety requirements to study <paramref name="book"/> for <paramref name="def"/>,
        /// displaying an in-game message box if any prerequisite fails.
        /// </summary>
        /// <param name="playerEntity">The active <see cref="PlayerEntity"/>.</param>
        /// <param name="book">The custom skill book being used.</param>
        /// <param name="def">The resolved <see cref="CustomSkillDefinition"/>.</param>
        /// <returns><see langword="true"/> if the player can study the book; otherwise, <see langword="false"/>.</returns>
        internal static bool CanStudyBook(
            PlayerEntity playerEntity,
            CustomSkillBookBase book,
            CustomSkillDefinition def)
        {
            CustomSkillFrameworkMod.LogTrace($"SkillBookReaderPromptHelper.CanStudyBook: enter (SkillId='{def?.SkillId ?? "null"}', IsAdvanced={book?.IsAdvanced ?? false}).");

            if (playerEntity == null || book == null || def == null)
            {
                CustomSkillFrameworkMod.LogTrace("SkillBookReaderPromptHelper.CanStudyBook: early exit (null player, book, or definition).");
                return false;
            }

            if (GameManager.Instance.AreEnemiesNearby(resting: true))
            {
                CustomSkillFrameworkMod.LogTrace("SkillBookReaderPromptHelper.CanStudyBook: early exit (enemies nearby).");
                DaggerfallUI.MessageBox("There are enemies nearby.");
                return false;
            }

            bool isMagic = def.IsMagicSkill;
            int minIntel = GetMinimumIntelligenceRequirement(isMagic, book.IsAdvanced);
            if (playerEntity.Stats.LiveIntelligence < minIntel)
            {
                CustomSkillFrameworkMod.LogTrace($"SkillBookReaderPromptHelper.CanStudyBook: early exit (intelligence {playerEntity.Stats.LiveIntelligence} < minIntel {minIntel}).");
                DaggerfallUI.MessageBox("Your intelligence is too low to learn anything from this book.");
                return false;
            }

            // DFU fatigue is stored in fixed-point units where <= 990 corresponds to exhausted stamina
            if (playerEntity.CurrentFatigue <= 990)
            {
                CustomSkillFrameworkMod.LogTrace($"SkillBookReaderPromptHelper.CanStudyBook: early exit (CurrentFatigue {playerEntity.CurrentFatigue} <= 990).");
                DaggerfallUI.MessageBox("You do not have the stamina to study.");
                return false;
            }

            if (isMagic && playerEntity.CurrentMagicka <= playerEntity.MaxMagicka / 4)
            {
                CustomSkillFrameworkMod.LogTrace($"SkillBookReaderPromptHelper.CanStudyBook: early exit (CurrentMagicka {playerEntity.CurrentMagicka} <= {playerEntity.MaxMagicka / 4}).");
                DaggerfallUI.MessageBox("You do not have the magical energies to study.");
                return false;
            }

            CustomSkillFrameworkMod.LogTrace($"SkillBookReaderPromptHelper.CanStudyBook: exit (SkillId='{def.SkillId}', result=true).");
            return true;
        }

        /// <summary>
        /// Computes the minimum Intelligence stat required to study a basic or advanced treatise
        /// for magic versus non-magic custom skills.
        /// </summary>
        internal static int GetMinimumIntelligenceRequirement(bool isMagic, bool isAdvanced)
        {
            if (isMagic)
                return isAdvanced ? 70 : 50;

            return isAdvanced ? 50 : 20;
        }

        /// <summary>
        /// Stores <paramref name="book"/> as the active reading target and presents the standard
        /// 1-hour study confirmation <see cref="DaggerfallMessageBox"/>.
        /// </summary>
        /// <param name="book">The custom skill book awaiting player confirmation.</param>
        internal static void ShowReadingConfirmationPrompt(CustomSkillBookBase book)
        {
            CustomSkillFrameworkMod.LogTrace($"SkillBookReaderPromptHelper.ShowReadingConfirmationPrompt: enter (book='{book?.shortName ?? "null"}').");
            activeReadingBook = book;
            DaggerfallMessageBox promptBox = new DaggerfallMessageBox(DaggerfallUI.UIManager, DaggerfallUI.UIManager.TopWindow);
            promptBox.SetText(new string[] { "Do you wish to spend an hour studying?" });
            promptBox.OnButtonClick += SkillBookPopup_OnButtonClick;
            promptBox.AddButton(DaggerfallMessageBox.MessageBoxButtons.Yes);
            promptBox.AddButton(DaggerfallMessageBox.MessageBoxButtons.No, defaultButton: true);
            promptBox.AllowCancel = true;
            promptBox.ClickAnywhereToClose = true;
            promptBox.Show();
            CustomSkillFrameworkMod.LogTrace("SkillBookReaderPromptHelper.ShowReadingConfirmationPrompt: exit (prompt shown).");
        }

        /// <summary>
        /// Handles Yes/No confirmation button clicks on the custom skill book study prompt.
        /// </summary>
        private static void SkillBookPopup_OnButtonClick(
            DaggerfallMessageBox sender,
            DaggerfallMessageBox.MessageBoxButtons messageBoxButton)
        {
            CustomSkillFrameworkMod.LogTrace($"SkillBookReaderPromptHelper.SkillBookPopup_OnButtonClick: enter (button={messageBoxButton}).");
            if (messageBoxButton == DaggerfallMessageBox.MessageBoxButtons.Yes)
            {
                CustomSkillBookBase bookToRead = activeReadingBook;
                activeReadingBook = null;
                if (bookToRead != null)
                {
                    CustomSkillDefinition def = CustomSkillBookService.ResolveSkillFromBook(bookToRead);
                    if (def != null)
                        CustomSkillBookService.ReadCustomSkillBook(bookToRead, def);
                }
            }
            else
            {
                activeReadingBook = null;
                sender.CloseWindow();
            }
            CustomSkillFrameworkMod.LogTrace("SkillBookReaderPromptHelper.SkillBookPopup_OnButtonClick: exit.");
        }
    }
}
