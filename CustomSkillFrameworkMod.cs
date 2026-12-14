using System;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings;

namespace CustomSkillFramework
{
    public class CustomSkillFrameworkMod : MonoBehaviour
    {
        public const string ModTitle = "CustomSkillFramework";

        private static Mod mod;
        private static GameObject modHostObject;
        private static CustomSkillFrameworkMod hostBehaviour;
        private bool postStartVerified = false;

        public static Mod ModInstance => mod;
        public static bool VerboseLogging { get; set; } = false;
        public static bool RegisterDefaultTestSkills { get; private set; } = false;
        public static bool AutoRunTestsOnLoad { get; private set; } = false;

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
            // wrap any third-party overrides registered during or after Start() (e.g., Language Skills Overhaul).
            CustomMaterialFormulaHooks.ReverifyOverrides();
            CustomMaterialTextProviderWrapper.EnsureInstalled();
        }





        [Invoke(StateManager.StateTypes.Start, 0)]
        public static void Init(InitParams initParams)
        {
            mod = initParams.Mod;
            modHostObject = new GameObject("CustomSkillFrameworkHost");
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
                    VerboseLogging = settings.GetBool("General", "VerboseLogging");
                    RegisterDefaultTestSkills = settings.GetBool("General", "RegisterDefaultTestSkills");
                    AutoRunTestsOnLoad = settings.GetBool("General", "AutoRunTestsOnLoad");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[CustomSkillFramework] Failed to load modsettings.json: " + ex.Message);
            }
        }
    }
}
