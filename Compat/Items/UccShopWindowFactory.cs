using System;
using System.Reflection;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Wraps UsefulConsoleCommands' <c>openshop</c> console command and instantiates
    /// <c>UCCShopWindow</c> via reflection when a targeted custom-material query would otherwise fail.
    /// </summary>
    /// <seealso cref="CustomMaterialUccShopCompat"/>
    /// <seealso cref="UccShopTargetedShelfBuilder"/>
    internal static class UccShopWindowFactory
    {
        internal const string UCC_SHOP_WINDOW_TYPE_NAME = "UCCShopWindow";
        internal const string MERCHANT_ITEMS_PROPERTY = "MerchantItems";

        private const string UCC_SHOP_WINDOW_FULL_NAME = "DaggerfallWorkshop.Game.UserInterfaceWindows.UCCShopWindow";
        private const string NO_ITEMS_FOUND_PREFIX = "Error - No items were found";
        private const string NO_ITEMS_FOUND_ERROR = "Error - No items were found, check the usage notes.";
        private const string SHOP_WINDOW_OPENED_MSG = "Shop Window has been opened.";

        private static Wenzil.Console.ConsoleCommandCallback originalOpenShopCallback;
        private static Type cachedUccShopWindowType;

        /// <summary>
        /// Replaces UsefulConsoleCommands' <c>openshop</c> callback with <see cref="ExecuteWrappedOpenShop"/>
        /// if the command is registered and not already wrapped.
        /// </summary>
        /// <seealso cref="ExecuteWrappedOpenShop"/>
        public static void TryWrapOpenShopCommand()
        {
            if (!Wenzil.Console.ConsoleCommandsDatabase.TryGetCommand(ConsoleCommandNames.UCC_OPENSHOP, out Wenzil.Console.ConsoleCommand cmd))
            {
                CustomSkillFrameworkMod.LogTrace("UccShopWindowFactory.TryWrapOpenShopCommand: early exit ('openshop' command not registered in ConsoleCommandsDatabase).");
                return;
            }

            if (cmd.callback == null || cmd.callback == ExecuteWrappedOpenShop)
            {
                CustomSkillFrameworkMod.LogTrace("UccShopWindowFactory.TryWrapOpenShopCommand: early exit ('openshop' callback is null or already wrapped).");
                return;
            }


            originalOpenShopCallback = cmd.callback;
            cachedUccShopWindowType = cmd.callback.Method?.DeclaringType?.Assembly?.GetType(UCC_SHOP_WINDOW_FULL_NAME)
                ?? FindUccShopWindowType();

            Wenzil.Console.ConsoleCommandsDatabase.RegisterCommand(
                ConsoleCommandNames.UCC_OPENSHOP,
                cmd.description,
                cmd.usage,
                ExecuteWrappedOpenShop);
        }

        /// <summary>
        /// Locates and caches the runtime <see cref="Type"/> for <c>UCCShopWindow</c> across loaded assemblies.
        /// </summary>
        /// <returns>
        /// The <see cref="Type"/> representing <c>UCCShopWindow</c>, or <see langword="null"/> if UsefulConsoleCommands is not loaded.
        /// </returns>
        public static Type FindUccShopWindowType()
        {
            if (cachedUccShopWindowType != null)
                return cachedUccShopWindowType;

            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type t = assemblies[i].GetType(UCC_SHOP_WINDOW_FULL_NAME, throwOnError: false);
                if (t != null)
                {
                    cachedUccShopWindowType = t;
                    return t;
                }
            }
            return null;
        }

        /// <summary>
        /// Invokes the original <c>openshop</c> command callback and, if UCC reports no matching vanilla items,
        /// attempts to open a targeted <c>UCCShopWindow</c> populated with matching custom-material items.
        /// </summary>
        /// <param name="args">
        /// Raw console command arguments passed to <c>openshop</c>.
        /// </param>
        /// <returns>
        /// <see cref="SHOP_WINDOW_OPENED_MSG"/> when a custom-material window was opened; otherwise, the original UCC response string.
        /// </returns>
        /// <seealso cref="TryOpenTargetedShopWindow"/>
        private static string ExecuteWrappedOpenShop(params string[] args)
        {
            string result = originalOpenShopCallback != null
                ? originalOpenShopCallback(args)
                : NO_ITEMS_FOUND_ERROR;

            if (!string.IsNullOrEmpty(result) &&
                result.StartsWith(NO_ITEMS_FOUND_PREFIX, StringComparison.OrdinalIgnoreCase) &&
                args != null && args.Length > 0 &&
                CustomMaterialRegistry.HasAnyMaterials &&
                TryOpenTargetedShopWindow(args))
            {
                return SHOP_WINDOW_OPENED_MSG;
            }

            return result;
        }

        /// <summary>
        /// Builds a targeted custom-material <see cref="ItemCollection"/> for <paramref name="args"/>,
        /// instantiates <c>UCCShopWindow</c> via reflection, assigns <c>MerchantItems</c>, and pushes the window.
        /// </summary>
        /// <param name="args">
        /// Targeted query arguments (for example, <c>["armor", "glass"]</c> or <c>["glass"]</c>).
        /// </param>
        /// <returns>
        /// <see langword="true"/> if at least one matching custom-material item was built and the window was pushed;
        /// otherwise, <see langword="false"/>.
        /// </returns>
        /// <seealso cref="CreateUccShopWindowInstance"/>
        private static bool TryOpenTargetedShopWindow(string[] args)
        {
            var targetedShelf = new ItemCollection();
            int added = UccShopTargetedShelfBuilder.TryPopulateTargetedMaterialShelf(targetedShelf, args);
            if (added <= 0)
            {
                CustomSkillFrameworkMod.LogTrace($"UccShopWindowFactory.TryOpenTargetedShopWindow: early exit (no custom material items matched args='{string.Join(" ", args)}').");
                return false;
            }

            Type uccType = FindUccShopWindowType();
            if (uccType == null || DaggerfallUI.UIManager == null)
            {
                UnityEngine.Debug.LogWarning($"[CustomSkillFramework] Cannot open targeted UCCShopWindow (uccTypeFound={uccType != null}, uiManagerReady={DaggerfallUI.UIManager != null}).");
                CustomSkillFrameworkMod.LogTrace("UccShopWindowFactory.TryOpenTargetedShopWindow: early exit (UCCShopWindow type or UIManager unavailable).");
                return false;
            }

            object winObj = CreateUccShopWindowInstance(uccType, DaggerfallUI.UIManager);
            if (!(winObj is DaggerfallInventoryWindow uccInvWin))
            {
                UnityEngine.Debug.LogWarning("[CustomSkillFramework] Failed to instantiate UCCShopWindow via reflection; no compatible constructor matched.");
                CustomSkillFrameworkMod.LogTrace("UccShopWindowFactory.TryOpenTargetedShopWindow: early exit (CreateUccShopWindowInstance returned non-DaggerfallInventoryWindow).");
                return false;
            }

            PropertyInfo merchantProp = uccType.GetProperty(
                MERCHANT_ITEMS_PROPERTY,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            merchantProp?.SetValue(uccInvWin, targetedShelf, null);

            // Mark window ID processed before PushWindow so WindowRouter does not double-populate it
            CustomMaterialUccShopCompat.MarkWindowProcessed(uccInvWin.GetHashCode());
            DaggerfallUI.UIManager.PushWindow(uccInvWin);
            CustomSkillFrameworkMod.LogTrace($"CustomMaterialUccShopCompat: opened targeted UCCShopWindow with {added} item(s).");
            return true;
        }

        /// <summary>
        /// Constructs an instance of <paramref name="uccType"/> by matching its first constructor accepting
        /// an <see cref="IUserInterfaceManager"/> and filling any trailing optional parameters with defaults.
        /// </summary>
        /// <param name="uccType">The reflected <c>UCCShopWindow</c> <see cref="Type"/>.</param>
        /// <param name="uiManager">The active <see cref="IUserInterfaceManager"/> passed as argument 0.</param>
        /// <returns>
        /// The constructed <c>UCCShopWindow</c> object, or <see langword="null"/> if no compatible constructor exists.
        /// </returns>
        private static object CreateUccShopWindowInstance(Type uccType, IUserInterfaceManager uiManager)
        {
            ConstructorInfo[] ctors = uccType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            for (int i = 0; i < ctors.Length; i++)
            {
                ParameterInfo[] parameters = ctors[i].GetParameters();
                if (parameters.Length >= 1 && parameters[0].ParameterType.IsInstanceOfType(uiManager))
                {
                    object[] ctorArgs = new object[parameters.Length];
                    ctorArgs[0] = uiManager;
                    for (int p = 1; p < parameters.Length; p++)
                        ctorArgs[p] = parameters[p].HasDefaultValue ? parameters[p].DefaultValue : null;
                    return ctors[i].Invoke(ctorArgs);
                }
            }
            return null;
        }
    }
}
