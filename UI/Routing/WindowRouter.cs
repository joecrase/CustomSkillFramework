using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace CustomSkillFramework
{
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

        public static void Initialize()
        {
            if (isInitialized || DaggerfallUI.UIManager == null)
                return;

            DaggerfallUI.UIManager.OnWindowChange += HandleWindowChange;
            isInitialized = true;
            CustomSkillFrameworkMod.LogTrace("WindowRouter initialized (single centralized OnWindowChange dispatcher).");
        }

        public static void Shutdown()
        {
            if (!isInitialized)
                return;

            if (DaggerfallUI.UIManager != null)
                DaggerfallUI.UIManager.OnWindowChange -= HandleWindowChange;

            isInitialized = false;
        }

        public static void OnWindowPushed<TWindow>(Action<TWindow> handler)
            where TWindow : class, IUserInterfaceWindow
        {
            if (handler == null)
                return;

            Type key = typeof(TWindow);
            if (!windowPushedHandlers.TryGetValue(key, out List<Action<IUserInterfaceWindow>> list))
            {
                list = new List<Action<IUserInterfaceWindow>>();
                windowPushedHandlers[key] = list;
            }

            list.Add(win =>
            {
                if (win is TWindow typed)
                    handler(typed);
            });
        }

        public static void OnMessageBoxOver<TParentWindow>(Action<DaggerfallMessageBox> handler)
            where TParentWindow : class, IUserInterfaceWindow
        {
            if (handler == null)
                return;

            Type key = typeof(TParentWindow);
            if (!messageBoxOverHandlers.TryGetValue(key, out List<Action<DaggerfallMessageBox>> list))
            {
                list = new List<Action<DaggerfallMessageBox>>();
                messageBoxOverHandlers[key] = list;
            }

            list.Add(handler);
        }

        public static void OnListPickerOver<TParentWindow>(Action<DaggerfallListPickerWindow> handler)
            where TParentWindow : class, IUserInterfaceWindow
        {
            if (handler == null)
                return;

            Type key = typeof(TParentWindow);
            if (!listPickerOverHandlers.TryGetValue(key, out List<Action<DaggerfallListPickerWindow>> list))
            {
                list = new List<Action<DaggerfallListPickerWindow>>();
                listPickerOverHandlers[key] = list;
            }

            list.Add(handler);
        }

        public static void OnAnyWindowChange(Action<IUserInterfaceWindow> handler)
        {
            if (handler != null && !generalWindowHandlers.Contains(handler))
                generalWindowHandlers.Add(handler);
        }

        private static void HandleWindowChange(object sender, EventArgs e)
        {
            MagicAndItemApiHandlers.ResetEnchantQueryTraceCache();

            IUserInterfaceWindow top = DaggerfallUI.UIManager?.TopWindow;
            if (top == null)
                return;

            // 1. Direct TopWindow type dispatch (including subclasses)

            foreach (var kvp in windowPushedHandlers)
            {
                if (kvp.Key.IsInstanceOfType(top))
                {
                    List<Action<IUserInterfaceWindow>> list = kvp.Value;
                    for (int i = 0; i < list.Count; i++)
                        list[i](top);
                }
            }

            // 2. MessageBox over specific PreviousWindow dispatch
            if (top is DaggerfallMessageBox msgBox && msgBox.PreviousWindow != null)
            {
                foreach (var kvp in messageBoxOverHandlers)
                {
                    if (kvp.Key.IsInstanceOfType(msgBox.PreviousWindow))
                    {
                        List<Action<DaggerfallMessageBox>> list = kvp.Value;
                        for (int i = 0; i < list.Count; i++)
                            list[i](msgBox);
                    }
                }
            }

            // 3. ListPickerWindow over specific PreviousWindow dispatch
            if (top is DaggerfallListPickerWindow picker && picker.PreviousWindow != null)
            {
                foreach (var kvp in listPickerOverHandlers)
                {
                    if (kvp.Key.IsInstanceOfType(picker.PreviousWindow))
                    {
                        List<Action<DaggerfallListPickerWindow>> list = kvp.Value;
                        for (int i = 0; i < list.Count; i++)
                            list[i](picker);
                    }
                }
            }

            // 4. General fallback listeners (e.g. non-parented MessageBoxes)
            for (int i = 0; i < generalWindowHandlers.Count; i++)
                generalWindowHandlers[i](top);
        }
    }
}