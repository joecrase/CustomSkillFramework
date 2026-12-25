using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
    /// <summary>
    /// Centralized <see cref="IUserInterfaceManager.OnWindowChange"/> dispatcher that routes
    /// pushed windows, parent-scoped <see cref="DaggerfallMessageBox"/> popups, parent-scoped
    /// <see cref="DaggerfallListPickerWindow"/> popups, and general window-change listeners.
    /// </summary>
    public static class WindowRouter
    {
        private static readonly Dictionary<Type, List<Action<IUserInterfaceWindow>>> windowPushedHandlers =
            new Dictionary<Type, List<Action<IUserInterfaceWindow>>>();

        private static readonly Dictionary<Type, List<Action<DaggerfallMessageBox>>> messageBoxOverHandlers =
            new Dictionary<Type, List<Action<DaggerfallMessageBox>>>();

        private static readonly Dictionary<Type, List<Action<DaggerfallListPickerWindow>>> listPickerOverHandlers =
            new Dictionary<Type, List<Action<DaggerfallListPickerWindow>>>();

        private static readonly List<Action<IUserInterfaceWindow>> generalWindowHandlers =
            new List<Action<IUserInterfaceWindow>>();

        private static bool isInitialized = false;

        /// <summary>
        /// Subscribes to <see cref="DaggerfallUI.UIManager"/>'s <c>OnWindowChange</c> event once.
        /// </summary>
        public static void Initialize()
        {
            if (isInitialized || DaggerfallUI.UIManager == null)
                return;

            DaggerfallUI.UIManager.OnWindowChange += HandleWindowChange;
            isInitialized = true;
            CustomSkillFrameworkMod.LogTrace("WindowRouter initialized (single centralized OnWindowChange dispatcher).");
        }

        /// <summary>
        /// Unsubscribes from <see cref="DaggerfallUI.UIManager"/>'s <c>OnWindowChange</c> event.
        /// </summary>
        public static void Shutdown()
        {
            if (!isInitialized)
                return;

            if (DaggerfallUI.UIManager != null)
                DaggerfallUI.UIManager.OnWindowChange -= HandleWindowChange;

            isInitialized = false;
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace("WindowRouter.Shutdown: unsubscribed from OnWindowChange.");
        }

        /// <summary>
        /// Registers a callback invoked whenever <typeparamref name="TWindow"/> (or a subclass) becomes the top window.
        /// </summary>
        public static void OnWindowPushed<TWindow>(Action<TWindow> handler)
            where TWindow : class, IUserInterfaceWindow
        {
            if (handler == null)
                return;

            AddTypedHandler(windowPushedHandlers, typeof(TWindow), win =>
            {
                if (win is TWindow typed)
                    handler(typed);
            });
        }

        /// <summary>
        /// Registers a callback invoked when a <see cref="DaggerfallMessageBox"/> opens directly over <typeparamref name="TParentWindow"/>.
        /// </summary>
        public static void OnMessageBoxOver<TParentWindow>(Action<DaggerfallMessageBox> handler)
            where TParentWindow : class, IUserInterfaceWindow
        {
            if (handler != null)
                AddTypedHandler(messageBoxOverHandlers, typeof(TParentWindow), handler);
        }

        /// <summary>
        /// Registers a callback invoked when a <see cref="DaggerfallListPickerWindow"/> opens directly over <typeparamref name="TParentWindow"/>.
        /// </summary>
        public static void OnListPickerOver<TParentWindow>(Action<DaggerfallListPickerWindow> handler)
            where TParentWindow : class, IUserInterfaceWindow
        {
            if (handler != null)
                AddTypedHandler(listPickerOverHandlers, typeof(TParentWindow), handler);
        }

        /// <summary>
        /// Registers a fallback listener invoked on every top-window change.
        /// </summary>
        public static void OnAnyWindowChange(Action<IUserInterfaceWindow> handler)
        {
            if (handler != null && !generalWindowHandlers.Contains(handler))
                generalWindowHandlers.Add(handler);
        }

        /// <summary>
        /// Appends <paramref name="handler"/> to the subscriber list for <paramref name="key"/> in <paramref name="map"/>.
        /// </summary>
        private static void AddTypedHandler<TArg>(
            Dictionary<Type, List<Action<TArg>>> map,
            Type key,
            Action<TArg> handler)
        {
            if (!map.TryGetValue(key, out List<Action<TArg>> list))
            {
                list = new List<Action<TArg>>();
                map[key] = list;
            }
            list.Add(handler);
        }

        /// <summary>
        /// Invokes all handlers in <paramref name="map"/> whose registered key type matches <paramref name="matchedWindow"/>.
        /// </summary>
        private static void DispatchTypedHandlers<TArg>(
            Dictionary<Type, List<Action<TArg>>> map,
            IUserInterfaceWindow matchedWindow,
            TArg payload)
        {
            foreach (var kvp in map)
            {
                if (!kvp.Key.IsInstanceOfType(matchedWindow))
                    continue;

                List<Action<TArg>> list = kvp.Value;
                for (int i = 0; i < list.Count; i++)
                    list[i](payload);
            }
        }

        /// <summary>
        /// Dispatches top-window, parented <see cref="DaggerfallMessageBox"/>, parented
        /// <see cref="DaggerfallListPickerWindow"/>, and general window-change handlers.
        /// </summary>
        private static void HandleWindowChange(object sender, EventArgs e)
        {
            MagicAndItemApiHandlers.ResetEnchantQueryTraceCache();

            IUserInterfaceWindow top = DaggerfallUI.UIManager?.TopWindow;
            if (top == null)
                return;

            DispatchTypedHandlers(windowPushedHandlers, top, top);

            if (top is DaggerfallMessageBox msgBox && msgBox.PreviousWindow != null)
                DispatchTypedHandlers(messageBoxOverHandlers, msgBox.PreviousWindow, msgBox);

            if (top is DaggerfallListPickerWindow picker && picker.PreviousWindow != null)
                DispatchTypedHandlers(listPickerOverHandlers, picker.PreviousWindow, picker);

            for (int i = 0; i < generalWindowHandlers.Count; i++)
                generalWindowHandlers[i](top);
        }
    }
}
