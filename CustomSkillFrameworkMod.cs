using System;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings;

namespace CustomSkillFramework
{
    /// <summary>
    /// Primary Daggerfall Unity mod entry point and lifecycle host for
    /// <c>CustomSkillFramework</c>, coordinating subsystem initialization,
    /// third-party wrapper re-verification, and mod settings loading.
    /// </summary>
    public class CustomSkillFrameworkMod : MonoBehaviour
    {
        /// <summary>
        /// Canonical mod title registered with Daggerfall Unity's <c>ModManager</c>.
        /// </summary>
        public const string ModTitle = "CustomSkillFramework";

        private const string HOST_OBJECT_NAME = "CustomSkillFrameworkHost";
        private const string SETTINGS_SECTION_GENERAL = "General";
        private const string SETTINGS_KEY_VERBOSE_LOGGING = "VerboseLogging";
        private const string SETTINGS_KEY_REGISTER_TEST_SKILLS = "RegisterDefaultTestSkills";
        private const string SETTINGS_KEY_AUTO_RUN_TESTS = "AutoRunTestsOnLoad";
        private const string SETTINGS_SECTION_COMPATIBILITY = "Compatibility";
        private const string SETTINGS_KEY_BOW_MM_HYBRID = "EnableBoWMightyMagickHybrid";

        private static Mod mod;
        private static CustomSkillFrameworkMod hostBehaviour;
        private bool postStartVerified;

        /// <summary>
        /// Gets the active Daggerfall Unity <see cref="Mod"/> instance for this framework.
        /// </summary>
        public static Mod ModInstance => mod;

        /// <summary>
        /// Gets or sets a value indicating whether detailed <c>[TRACE]</c> diagnostic logging is enabled.
        /// </summary>
        public static bool VerboseLogging { get; set; }

        /// <summary>
        /// Gets a value indicating whether built-in sample/test skills are registered on startup.
        /// </summary>
        public static bool RegisterDefaultTestSkills { get; private set; }

        /// <summary>
        /// Gets a value indicating whether the automated self-test runner executes automatically on save load.
        /// </summary>
        public static bool AutoRunTestsOnLoad { get; private set; }

        /// <summary>
        /// Gets whether Hybrid mode is enabled when both <c>SphincterVision Battle of Wills</c>
        /// and <c>MightyMagick</c>'s Saving Throw module are active.
        /// </summary>
        public static bool EnableBoWMightyMagickHybrid { get; private set; } = true;

        /// <summary>
        /// Writes a <c>[CustomSkillFramework][TRACE]</c> entry to the Unity log when <see cref="VerboseLogging"/> is active.
        /// </summary>
        /// <param name="message">The formatted trace message to emit.</param>
        public static void LogTrace(string message)
        {
            if (VerboseLogging)
                Debug.Log($"[CustomSkillFramework][TRACE] {message}");
        }

        private void Start()
        {
            ReverifyThirdPartyWrappers();
            DaggerfallWorkshop.Game.Utility.StartGameBehaviour.OnNewGame += OnNewGameStarted;
            DaggerfallWorkshop.Game.Serialization.SaveLoadManager.OnLoad += OnSaveLoaded;
        }

        private void Update()
        {
            if (!postStartVerified)
            {
                postStartVerified = true;
                ReverifyThirdPartyWrappers();
            }
        }

        private void LateUpdate()
        {
            CustomMaterialWeaponVisualHook.SyncScreenWeaponVisuals();
        }

        private void OnDestroy()
        {
            DaggerfallWorkshop.Game.Utility.StartGameBehaviour.OnNewGame -= OnNewGameStarted;
            DaggerfallWorkshop.Game.Serialization.SaveLoadManager.OnLoad -= OnSaveLoaded;
        }

        private static void OnNewGameStarted()
        {
            ReverifyThirdPartyWrappers();
        }

        private static void OnSaveLoaded(DaggerfallWorkshop.Game.Serialization.SaveData_v1 saveData)
        {
            ReverifyThirdPartyWrappers();
            if (AutoRunTestsOnLoad && hostBehaviour != null)
                hostBehaviour.StartCoroutine(AutoRunTestsAfterLoadCoroutine());
        }

        private static System.Collections.IEnumerator AutoRunTestsAfterLoadCoroutine()
        {
            // Wait two frames so PlayerEntity, EntityEffectManager, and active scene enemies finish initializing
            yield return null;
            yield return null;

            string report = CustomSkillTestRunner.RunCommand("all");
            Debug.Log(report);
        }

        private static void ReverifyThirdPartyWrappers()
        {
            // Re-register after all mods' Start() methods so CustomCharacterSheetWindow
            // wraps both vanilla CharacterSheet and ViewableSkillProgress (VSP).
            CustomCharacterSheetWindow.ForceRegisterWindow();

            // Re-verify custom material FormulaHelper and TextProvider wrappers so they
            // wrap any third-party overrides registered during or after Start() (e.g., Language Skills Overhaul, SVA, PCAO).
            SvaCompatBridge.ReverifyWrappers();
            PcaoCompatBridge.ReverifyWrappers();
            CustomMaterialFormulaHooks.ReverifyOverrides();
            CustomMaterialTextProviderWrapper.EnsureInstalled();
            CustomTomeOfBattleCompat.EnsureSubscribed();
        }





        /// <summary>
        /// Daggerfall Unity mod startup hook that initializes the persistent host <see cref="GameObject"/>,
        /// save data interface, message receiver, subsystems, third-party compat hooks, and console commands.
        /// </summary>
        /// <param name="initParams">Initialization parameters supplied by Daggerfall Unity's <c>StateManager</c>.</param>
        [Invoke(StateManager.StateTypes.Start, 0)]
        public static void Init(InitParams initParams)
        {
            mod = initParams.Mod;
            var modHostObject = new GameObject(HOST_OBJECT_NAME);
            DontDestroyOnLoad(modHostObject);

            hostBehaviour = modHostObject.AddComponent<CustomSkillFrameworkMod>();
            mod.SaveDataInterface = new CustomSkillSaveData();
            mod.MessageReceiver = CustomSkillMessageHandler.OnModMessage;

            LoadModSettings();
            mod.LoadSettingsCallback = OnLoadSettings;

            // 1. Initialize centralized window router first so all UI hooks can subscribe cleanly
            WindowRouter.Initialize();

            // 2. Initialize core progression, debug, and trigger subsystems
            CustomSkillAdvancementSystem.Initialize(modHostObject);
            CustomSkillDebugOverlay.Initialize(modHostObject);
            CombatToHitHudOverlay.Initialize(modHostObject);
            CombatIncomingHudOverlay.Initialize(modHostObject);
            SkillEventTriggerSystem.Initialize(modHostObject);
            CustomSkillAutoPacifySystem.Initialize();

            // 3. Initialize UI, guild, magic, and item hooks
            CustomClassCreationHook.Initialize();
            CustomCharacterSheetWindow.Initialize();
            CustomGuildProgressionHook.Initialize();
            CustomGuildTrainingHook.Initialize();
            CustomSkillEnchantmentSyncBehaviour.Initialize(modHostObject);
            CustomSkillItemMakerHook.Initialize();
            CustomSkillItemTooltipHook.Initialize();
            CustomSkillLootHook.Initialize();
            CustomMaterialLootHook.Initialize();
            CustomMaterialInventoryUiHook.Initialize(modHostObject);
            CustomMaterialItemHooks.InitializeRepairWindowTracker();


            // 4. Initialize optional third-party mod compatibility integrations
            CustomSkillPenwickCompat.DetectPenwickPapers();
            CustomGuildRrCompat.DetectRoleplayRealism();
            CustomCharacterSheetVspCompat.Initialize(modHostObject);
            CustomSkillBookService.Initialize();
            CustomTomeOfBattleCompat.Initialize();

            // 5. Register console commands (and optional built-in test skills)
            CustomSkillConsoleCommands.RegisterCommands();
            if (RegisterDefaultTestSkills)
            {
                CustomSkillConsoleCommands.RegisterDefaultTestSkill();
            }

            mod.IsReady = true;
            Debug.Log("[CustomSkillFramework] Initialized successfully.");
        }

        private static void OnLoadSettings(ModSettings settings, ModSettingsChange change)
        {
            LoadModSettings();
        }

        private static void LoadModSettings()
        {
            if (mod == null)
                return;

            try
            {
                ModSettings settings = mod.GetSettings();
                if (settings != null)
                {
                    VerboseLogging = settings.GetBool(SETTINGS_SECTION_GENERAL, SETTINGS_KEY_VERBOSE_LOGGING);
                    RegisterDefaultTestSkills = settings.GetBool(SETTINGS_SECTION_GENERAL, SETTINGS_KEY_REGISTER_TEST_SKILLS);
                    AutoRunTestsOnLoad = settings.GetBool(SETTINGS_SECTION_GENERAL, SETTINGS_KEY_AUTO_RUN_TESTS);
                    EnableBoWMightyMagickHybrid = settings.GetBool(SETTINGS_SECTION_COMPATIBILITY, SETTINGS_KEY_BOW_MM_HYBRID);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[CustomSkillFramework] Failed to load modsettings.json: " + ex.Message);
            }
        }
    }
}
