using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Coordinates the bottom-center Outgoing Player Attack HUD overlay (<see cref="CombatOutgoingHudRenderer"/>)
    /// and the right-hand Active Combat Formulas panel (<see cref="CombatFormulaPanelRenderer"/>), while
    /// forwarding telemetry and crosshair helpers to their dedicated components.
    /// </summary>
    /// <seealso cref="CombatOutgoingHudRenderer"/>
    /// <seealso cref="CombatFormulaPanelRenderer"/>
    /// <seealso cref="CombatAttackTelemetryStore"/>
    /// <seealso cref="CombatIncomingHudOverlay"/>
    public class CombatToHitHudOverlay : MonoBehaviour
    {
        private static CombatToHitHudOverlay instance;

        private bool showOutgoing = false;
        private bool showFormulas = false;
        private bool showMagic = false;

        /// <summary>
        /// Gets a value indicating whether the outgoing player attack HUD panel is visible.
        /// </summary>
        public static bool IsVisible => instance != null && instance.showOutgoing;

        /// <summary>
        /// Gets a value indicating whether the outgoing player attack HUD panel is visible.
        /// </summary>
        public static bool IsOutgoingVisible => instance != null && instance.showOutgoing;

        /// <summary>
        /// Gets a value indicating whether the right-hand Active Combat Formulas panel is visible.
        /// </summary>
        public static bool IsFormulasVisible => instance != null && instance.showFormulas;

        /// <summary>
        /// Gets a value indicating whether the left-hand Magic &amp; MightyMagick telemetry panel is visible.
        /// </summary>
        public static bool IsMagicVisible => instance != null && instance.showMagic;

        /// <summary>
        /// Gets a value indicating whether any combat HUD panel (outgoing, incoming, formulas, or magic) is visible.
        /// </summary>
        public static bool IsAnyHudVisible =>
            (instance != null && (instance.showOutgoing || instance.showFormulas || instance.showMagic)) || CombatIncomingHudOverlay.IsVisible;

        /// <summary>
        /// Invalidates the cached formula-provider display lines via <see cref="CombatFormulaPanelRenderer.InvalidateFormulaCache"/>.
        /// </summary>
        public static void InvalidateFormulaCache()
        {
            CombatFormulaPanelRenderer.InvalidateFormulaCache();
        }

        /// <summary>
        /// Attaches a singleton <see cref="CombatToHitHudOverlay"/> component to <paramref name="hostObject"/>.
        /// </summary>
        /// <param name="hostObject">The persistent mod host <see cref="GameObject"/>.</param>
        public static void Initialize(GameObject hostObject)
        {
            if (instance != null || hostObject == null)
                return;

            instance = hostObject.AddComponent<CombatToHitHudOverlay>();
            CustomSkillFrameworkMod.LogTrace("CombatToHitHudOverlay.Initialize: attached overlay component.");
        }

        /// <summary>
        /// Sets the visibility of the outgoing attack panel and the active combat formulas panel,
        /// ensuring formula overrides are installed whenever either panel is enabled.
        /// </summary>
        /// <param name="outgoing"><see langword="true"/> to show the bottom-center outgoing attack HUD.</param>
        /// <param name="formulas"><see langword="true"/> to show the right-hand active combat formulas panel.</param>
        public static void SetPanelsVisible(bool outgoing, bool formulas, bool magic = false)
        {
            if (instance == null)
                return;

            instance.showOutgoing = outgoing;
            instance.showFormulas = formulas;
            instance.showMagic = magic;
            if (outgoing || formulas || magic)
                CustomMaterialFormulaHooks.EnsureOverridesInstalledForHud();
        }

        /// <summary>
        /// Toggles all combat HUD panels (outgoing, incoming, active formulas, and magic telemetry) on or off together.
        /// </summary>
        /// <returns><see langword="true"/> if the HUD panels are now visible; otherwise, <see langword="false"/>.</returns>
        public static bool Toggle()
        {
            if (instance == null)
            {
                CustomSkillFrameworkMod.LogTrace("CombatToHitHudOverlay.Toggle: early exit (instance is null).");
                return false;
            }

            bool targetState = !IsAnyHudVisible;
            SetPanelsVisible(outgoing: targetState, formulas: targetState, magic: targetState);
            CombatIncomingHudOverlay.SetVisible(targetState);
            CustomSkillFrameworkMod.LogTrace($"CombatToHitHudOverlay.Toggle: allVisible={targetState}.");
            return targetState;
        }

        /// <summary>
        /// Records the most recent outgoing player attack telemetry snapshot via <see cref="CombatAttackTelemetryStore"/>.
        /// </summary>
        /// <param name="snapshot">The captured <see cref="LastPlayerAttackSnapshot"/>.</param>
        public static void RecordLastPlayerAttack(LastPlayerAttackSnapshot snapshot)
        {
            CombatAttackTelemetryStore.RecordLastPlayerAttack(snapshot);
        }

        /// <summary>
        /// Gets the struck body-part slot index from the most recent outgoing player attack.
        /// </summary>
        internal static int LastAttackBodyPart => CombatAttackTelemetryStore.LastAttackBodyPart;

        /// <summary>
        /// Returns the last recorded outgoing player attack snapshot for automated tests.
        /// </summary>
        internal static LastPlayerAttackSnapshot GetLastAttackSnapshotForTest() =>
            CombatAttackTelemetryStore.GetLastAttackSnapshotForTest();

        /// <summary>
        /// Clears the stored outgoing player attack snapshot between automated test sections.
        /// </summary>
        internal static void ResetLastAttackForTest()
        {
            CombatAttackTelemetryStore.ResetLastAttackForTest();
        }

        /// <summary>
        /// Forwards formula-provider lookup to <see cref="CombatFormulaPanelRenderer.GetFormulaOverrideProviderTitle"/>.
        /// </summary>
        internal static string GetFormulaOverrideProviderTitle(string formulaKey)
        {
            return CombatFormulaPanelRenderer.GetFormulaOverrideProviderTitle(formulaKey);
        }

        /// <summary>
        /// Forwards defender armor material formatting to <see cref="CombatAttackTelemetryStore.DescribeDefenderArmorMaterials"/>.
        /// </summary>
        internal static string DescribeDefenderArmorMaterials(DaggerfallEntity target, int struckBodyPart)
        {
            return CombatAttackTelemetryStore.DescribeDefenderArmorMaterials(target, struckBodyPart);
        }

        /// <summary>
        /// Updates the stored outgoing player attack snapshot with post-hit damage breakdown values
        /// via <see cref="CombatAttackTelemetryStore.UpdateLastPlayerDamage"/>.
        /// </summary>
        /// <param name="ctx">The populated <see cref="PlayerDamageUpdateContext"/>.</param>
        internal static void UpdateLastPlayerDamage(in PlayerDamageUpdateContext ctx)
        {
            CombatAttackTelemetryStore.UpdateLastPlayerDamage(in ctx);
        }



        /// <summary>
        /// Initializes the crosshair physics layer mask and hooks player spell-cast / missile
        /// completion events for the Magic &amp; MightyMagick telemetry panel.
        /// </summary>
        private void Start()
        {
            int playerLayer = LayerMask.NameToLayer("Player");
            int mask = playerLayer >= 0 ? ~(1 << playerLayer) : ~0;
            CombatCrosshairScanner.SetPlayerLayerMask(mask);

            if (GameManager.Instance?.PlayerEffectManager != null)
                GameManager.Instance.PlayerEffectManager.OnCastReadySpell += CombatMagicPanelRenderer.NotifyPlayerCastReadySpell;
            DaggerfallMissile.OnComplete += CombatMagicPanelRenderer.NotifyMissileCompleted;
        }

        private void Update()
        {
            if (showMagic)
                CombatMagicPanelRenderer.EvaluatePendingSpellChanceFailure();
        }

        private void OnDestroy()
        {
            if (GameManager.Instance?.PlayerEffectManager != null)
                GameManager.Instance.PlayerEffectManager.OnCastReadySpell -= CombatMagicPanelRenderer.NotifyPlayerCastReadySpell;
            DaggerfallMissile.OnComplete -= CombatMagicPanelRenderer.NotifyMissileCompleted;
        }

        /// <summary>
        /// Renders the bottom-center outgoing player attack panel and/or the right-hand active
        /// combat formulas panel when visible.
        /// </summary>
        private void OnGUI()
        {
            if (!showOutgoing && !showFormulas && !showMagic)
                return;

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return;

            if (showMagic)
                CombatMagicPanelRenderer.DrawLeftMiddleMagicPanel(player);

            if (showFormulas)
                CombatFormulaPanelRenderer.DrawRightMiddleFormulaPanel();

            if (!showOutgoing)
                return;

            float hudWidth = Mathf.Min(920f, Screen.width * 0.60f);
            float hudHeight = 186f;
            float x = Mathf.Max(14f, (Screen.width - hudWidth) * 0.16f);
            float y = Screen.height - (hudHeight * 1.38f) - 16f;

            GUI.Box(new Rect(x - 6f, y - 4f, hudWidth + 12f, hudHeight + 8f), GUIContent.none);
            GUILayout.BeginArea(new Rect(x, y, hudWidth, hudHeight));
            CombatOutgoingHudRenderer.RenderAllLines(player);
            GUILayout.EndArea();
        }

        /// <summary>
        /// Forwards crosshair target reset to <see cref="CombatCrosshairScanner.ResetCrosshairTargetForTest"/>.
        /// </summary>
        internal static void ResetCrosshairTargetForTest()
        {
            CombatCrosshairScanner.ResetCrosshairTargetForTest();
        }

        /// <summary>
        /// Forwards crosshair persistence evaluation to <see cref="CombatCrosshairScanner.EvaluateCrosshairPersistenceStep"/>.
        /// </summary>
        internal static EnemyEntity EvaluateCrosshairPersistenceStep(
            EnemyEntity previousEnemy,
            EnemyEntity newlyScannedEnemy,
            float newlyScannedDistance,
            Vector3 cameraPos,
            out float resolvedDistance)
        {
            return CombatCrosshairScanner.EvaluateCrosshairPersistenceStep(
                previousEnemy, newlyScannedEnemy, newlyScannedDistance, cameraPos, out resolvedDistance);
        }

        /// <summary>
        /// Forwards live crosshair hit-chance evaluation to <see cref="CombatCrosshairHitEvaluator.ComputeLiveCrosshairHitChance"/>.
        /// </summary>
        internal static int ComputeLiveCrosshairHitChance(
            PlayerEntity player,
            EnemyEntity target,
            DaggerfallUnityItem weapon,
            CustomMaterialDefinition weaponMat,
            CrosshairBaseModifiers baseMods,
            out string breakdown)
        {
            return CombatCrosshairHitEvaluator.ComputeLiveCrosshairHitChance(
                player, target, weapon, weaponMat, baseMods, out breakdown);
        }
    }
}
