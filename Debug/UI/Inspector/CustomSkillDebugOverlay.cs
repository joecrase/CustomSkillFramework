using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Renders the main CustomSkillFramework Live Debug Inspector overlay window (<c>csf_debug_ui</c>)
    /// and switches between the Skills, Materials, and Equipped Gear tabs.
    /// </summary>
    /// <seealso cref="CustomSkillTabDebugPanel"/>
    /// <seealso cref="CustomMaterialDebugPanel"/>
    /// <seealso cref="CustomEquippedGearDebugPanel"/>
    public class CustomSkillDebugOverlay : MonoBehaviour
    {
        private static CustomSkillDebugOverlay instance;

        /// <summary>
        /// Identifies the active tab in <see cref="CustomSkillDebugOverlay"/>.
        /// </summary>
        private enum InspectorTab
        {
            Skills = 0,
            Materials = 1,
            EquippedGear = 2
        }

        private bool isVisible = false;
        private InspectorTab activeTab = InspectorTab.Skills;

        /// <summary>
        /// Gets a value indicating whether the debug inspector overlay is currently visible.
        /// </summary>
        public static bool IsVisible => instance != null && instance.isVisible;

        /// <summary>
        /// Opens the debug inspector overlay directly to the Materials tab.
        /// </summary>
        /// <returns><see langword="true"/> if the overlay instance is initialized; otherwise, <see langword="false"/>.</returns>
        public static bool OpenMaterialsTab()
        {
            if (instance == null)
                return false;

            instance.activeTab = InspectorTab.Materials;
            instance.isVisible = true;
            CustomSkillFrameworkMod.LogTrace("CustomSkillDebugOverlay opened directly to Materials tab.");
            return true;
        }

        /// <summary>
        /// Opens the debug inspector overlay directly to the Equipped Gear tab.
        /// </summary>
        /// <returns><see langword="true"/> if the overlay instance is initialized; otherwise, <see langword="false"/>.</returns>
        public static bool OpenEquippedGearTab()
        {
            if (instance == null)
                return false;

            instance.activeTab = InspectorTab.EquippedGear;
            instance.isVisible = true;
            CustomSkillFrameworkMod.LogTrace("CustomSkillDebugOverlay opened directly to Equipped Gear tab.");
            return true;
        }

        /// <summary>
        /// Attaches a singleton <see cref="CustomSkillDebugOverlay"/> component to <paramref name="host"/>.
        /// </summary>
        /// <param name="host">The persistent mod host <see cref="GameObject"/>.</param>
        public static void Initialize(GameObject host)
        {
            if (instance != null || host == null)
                return;

            instance = host.AddComponent<CustomSkillDebugOverlay>();
            CustomSkillFrameworkMod.LogTrace("CustomSkillDebugOverlay initialized.");
        }

        /// <summary>
        /// Toggles visibility of the debug inspector overlay window.
        /// </summary>
        /// <returns><see langword="true"/> if the overlay is now visible; otherwise, <see langword="false"/>.</returns>
        public static bool Toggle()
        {
            if (instance == null)
            {
                CustomSkillFrameworkMod.LogTrace("CustomSkillDebugOverlay.Toggle: early exit (instance is null).");
                return false;
            }

            instance.isVisible = !instance.isVisible;
            CustomSkillFrameworkMod.LogTrace($"CustomSkillDebugOverlay toggled: {(instance.isVisible ? "Visible" : "Hidden")}");
            return instance.isVisible;
        }
        /// <summary>
        /// Renders the centered debug inspector window frame, tab switcher, and active tab panel.
        /// </summary>
        private void OnGUI()
        {
            if (!isVisible)
                return;

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return;

            float width = Mathf.Min(790f, Screen.width - 40f);
            float height = Mathf.Min(640f, Screen.height - 40f);
            Rect windowRect = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            GUI.Box(windowRect, string.Empty);
            GUILayout.BeginArea(windowRect, GUI.skin.window);

            DrawHeaderAndTabs(player);
            GUILayout.Space(4f);

            if (activeTab == InspectorTab.Materials)
                CustomMaterialDebugPanel.DrawTabContent(player);
            else if (activeTab == InspectorTab.EquippedGear)
                CustomEquippedGearDebugPanel.DrawTabContent(player);
            else
                CustomSkillTabDebugPanel.DrawTabContent(player);

            GUILayout.EndArea();
        }

        /// <summary>
        /// Draws the window header title, vanilla-skills toggle, close button, and tab selector buttons.
        /// </summary>
        private void DrawHeaderAndTabs(PlayerEntity player)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(ResolveHeaderTitle(), DebugGuiStyleCache.GetRichLabel(14, wordWrap: false));
            GUILayout.FlexibleSpace();
            if (activeTab == InspectorTab.Skills)
                CustomSkillTabDebugPanel.ShowVanillaSkills = GUILayout.Toggle(CustomSkillTabDebugPanel.ShowVanillaSkills, " Show Vanilla Skills", GUILayout.Width(145f));
            if (GUILayout.Button("Close", GUILayout.Width(70f)))
                isVisible = false;
            GUILayout.EndHorizontal();

            int equippedCount = CustomEquippedGearDebugPanel.CountEquippedGear(player);
            GUILayout.BeginHorizontal();
            string skillsTabLabel = activeTab == InspectorTab.Skills
                ? $"<b>[ Skills ({CustomSkillRegistry.Definitions.Count}) ]</b>"
                : $"Skills ({CustomSkillRegistry.Definitions.Count})";
            string matsTabLabel = activeTab == InspectorTab.Materials
                ? $"<b>[ Materials ({CustomMaterialRegistry.DefinitionsById.Count}) ]</b>"
                : $"Materials ({CustomMaterialRegistry.DefinitionsById.Count})";
            string gearTabLabel = activeTab == InspectorTab.EquippedGear
                ? $"<b>[ Equipped Gear ({equippedCount}) ]</b>"
                : $"Equipped Gear ({equippedCount})";

            GUIStyle tabStyle = DebugGuiStyleCache.GetTabButton();
            if (GUILayout.Button(skillsTabLabel, tabStyle, GUILayout.Width(135f), GUILayout.Height(22f)))
                activeTab = InspectorTab.Skills;
            if (GUILayout.Button(matsTabLabel, tabStyle, GUILayout.Width(145f), GUILayout.Height(22f)))
                activeTab = InspectorTab.Materials;
            if (GUILayout.Button(gearTabLabel, tabStyle, GUILayout.Width(160f), GUILayout.Height(22f)))
                activeTab = InspectorTab.EquippedGear;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        /// <summary>
        /// Resolves the bold rich-text title string for the currently selected <see cref="activeTab"/>.
        /// </summary>
        private string ResolveHeaderTitle()
        {
            switch (activeTab)
            {
                case InspectorTab.Materials:
                    return "<b>CustomSkillFramework — Custom &amp; Vanilla Materials Inspector</b>";
                case InspectorTab.EquippedGear:
                    return "<b>CustomSkillFramework — Equipped Gear &amp; Combat Modifiers</b>";
                default:
                    return "<b>CustomSkillFramework — Live Skill &amp; Advancement Inspector</b>";
            }
        }
    }
}
