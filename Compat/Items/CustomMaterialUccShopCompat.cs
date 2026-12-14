using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Coordinates lifecycle hooks, console argument capture, and <see cref="WindowRouter"/> interception
    /// for UsefulConsoleCommands' <c>UCCShopWindow</c> (<see cref="ConsoleCommandNames.UCC_OPENSHOP"/>).
    /// </summary>
    /// <seealso cref="UccShopWindowFactory"/>
    /// <seealso cref="UccShopShelfClassifier"/>
    /// <seealso cref="UccShopTargetedShelfBuilder"/>
    internal static class CustomMaterialUccShopCompat
    {
        private static readonly HashSet<int> processedWindowIds = new HashSet<int>();
        private static string[] lastOpenShopArgs = Array.Empty<string>();
        private static bool isHooked = false;

        /// <summary>
        /// Subscribes to <see cref="WindowRouter"/> and console output events and wraps the
        /// <c>openshop</c> console command on first initialization.
        /// </summary>
        /// <seealso cref="ClearProcessedCache"/>
        /// <seealso cref="UccShopWindowFactory.TryWrapOpenShopCommand"/>
        public static void Initialize()
        {
            if (isHooked)
                return;

            WindowRouter.OnWindowPushed<DaggerfallInventoryWindow>(HandleInventoryOrUccShopPushed);
            Wenzil.Console.Console.OnConsoleLog += HandleConsoleLog;
            UccShopWindowFactory.TryWrapOpenShopCommand();
            isHooked = true;
            CustomSkillFrameworkMod.LogTrace("CustomMaterialUccShopCompat.Initialize: hooked UCCShopWindow via WindowRouter + Console.OnConsoleLog.");
        }

        /// <summary>
        /// Clears cached processed window hashes and buffered <c>openshop</c> console arguments.
        /// </summary>
        public static void ClearProcessedCache()
        {
            processedWindowIds.Clear();
            lastOpenShopArgs = Array.Empty<string>();
        }

        /// <summary>
        /// Marks a <c>UCCShopWindow</c> instance hash as already populated so subsequent
        /// <see cref="WindowRouter"/> push callbacks skip duplicate shelf injection.
        /// </summary>
        /// <param name="windowHash">The object hash code of the <c>UCCShopWindow</c> instance.</param>
        internal static void MarkWindowProcessed(int windowHash)
        {
            processedWindowIds.Add(windowHash);
        }

        /// <summary>
        /// Forwards <c>openshop</c> command wrapping to <see cref="UccShopWindowFactory.TryWrapOpenShopCommand"/>.
        /// </summary>
        internal static void TryWrapOpenShopCommand()
        {
            UccShopWindowFactory.TryWrapOpenShopCommand();
        }

        /// <summary>
        /// Populates <paramref name="merchantItems"/> according to the detected <c>openshop</c> shelf mode
        /// via <see cref="UccShopShelfClassifier.PopulateUccShopShelf"/>.
        /// </summary>
        /// <param name="merchantItems">The <c>UCCShopWindow</c> merchant inventory collection.</param>
        /// <param name="openShopArgs">Optional parsed console arguments from the <c>openshop</c> command.</param>
        /// <returns>The number of custom-material items added or converted.</returns>
        internal static int PopulateUccShopShelf(ItemCollection merchantItems, string[] openShopArgs = null)
        {
            return UccShopShelfClassifier.PopulateUccShopShelf(merchantItems, openShopArgs);
        }

        /// <summary>
        /// Captures raw arguments whenever the player executes an <c>openshop</c> console command
        /// and ensures the command callback remains wrapped even if UCC loaded after CSF.
        /// </summary>
        /// <param name="line">The console log line emitted by <see cref="Wenzil.Console.Console"/>.</param>
        private static void HandleConsoleLog(string line)
        {
            if (string.IsNullOrWhiteSpace(line) || !line.StartsWith("> ", StringComparison.Ordinal))
                return;

            string rawCmd = line.Substring(2).Trim();
            string[] tokens = rawCmd.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0 || !string.Equals(tokens[0], ConsoleCommandNames.UCC_OPENSHOP, StringComparison.OrdinalIgnoreCase))
                return;

            // Ensure "openshop" is wrapped even if UsefulConsoleCommands loaded after CustomSkillFramework
            UccShopWindowFactory.TryWrapOpenShopCommand();
            lastOpenShopArgs = tokens.Skip(1).ToArray();
        }

        /// <summary>
        /// Intercepts newly pushed <c>UCCShopWindow</c> instances, extracts their <c>MerchantItems</c>
        /// collection, and populates matching custom-material items once per window instance.
        /// </summary>
        /// <param name="window">The <see cref="DaggerfallInventoryWindow"/> pushed onto the UI stack.</param>
        private static void HandleInventoryOrUccShopPushed(DaggerfallInventoryWindow window)
        {
            if (window == null || !CustomMaterialRegistry.HasAnyMaterials)
                return;

            Type winType = window.GetType();
            if (!string.Equals(winType.Name, UccShopWindowFactory.UCC_SHOP_WINDOW_TYPE_NAME, StringComparison.Ordinal))
                return;

            int winHash = window.GetHashCode();
            if (!processedWindowIds.Add(winHash))
            {
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialUccShopCompat.HandleInventoryOrUccShopPushed: early exit (windowHash={winHash} already processed).");
                return;
            }

            PropertyInfo merchantProp = winType.GetProperty(
                UccShopWindowFactory.MERCHANT_ITEMS_PROPERTY,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (!(merchantProp?.GetValue(window, null) is ItemCollection merchantItems))
            {
                UnityEngine.Debug.LogWarning("[CustomSkillFramework] UCCShopWindow pushed without an accessible 'MerchantItems' ItemCollection; skipping custom material injection.");
                CustomSkillFrameworkMod.LogTrace("CustomMaterialUccShopCompat.HandleInventoryOrUccShopPushed: early exit (MerchantItems property missing or null).");
                return;
            }

            string[] cmdArgs = lastOpenShopArgs;
            lastOpenShopArgs = Array.Empty<string>();

            int added = UccShopShelfClassifier.PopulateUccShopShelf(merchantItems, cmdArgs);
            if (added > 0)
            {
                CustomSkillFrameworkMod.LogTrace($"CustomMaterialUccShopCompat: populated {added} custom material item(s) into UCCShopWindow.");
                window.Refresh(refreshPaperDoll: false);
            }
        }
    }
}