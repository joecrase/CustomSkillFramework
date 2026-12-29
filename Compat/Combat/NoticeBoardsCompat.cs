using System;
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Game;

namespace CustomSkillFramework
{
    /// <summary>
    /// Zero-dependency compatibility helper for the <c>Notice Boards</c> mod.
    /// Applies the <c>NoticeBoardMod.EliteFoe</c> damage multiplier (<c>DamageBy</c>) when
    /// <c>Notice Boards</c>' own <c>CalculateAttackDamage</c> registration was skipped by DFU's
    /// <c>LoadPriority</c> check due to an earlier-loaded combat overhaul (such as SVA or PCAO).
    /// </summary>
    /// <seealso cref="CustomMaterialCombatHooks"/>
    internal static class NoticeBoardsCompat
    {
        private const float NEUTRAL_MULTIPLIER = 1.0f;
        private const BindingFlags REFLECTION_FIELD_FLAGS = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static bool initialized = false;
        private static bool isModActive = false;
        private static Type eliteFoeType = null;
        private static FieldInfo hitsField = null;
        private static FieldInfo damageByField = null;

        private static bool? selfTestActiveOverride = null;
        private static bool? selfTestChainPresentOverride = null;
        private static DaggerfallEntity selfTestEliteAttacker = null;
        private static float selfTestEliteMultiplier = NEUTRAL_MULTIPLIER;

        /// <summary>Gets whether the <c>Notice Boards</c> mod is loaded and enabled (or simulated in Suite 09).</summary>
        public static bool IsActive
        {
            get
            {
                if (selfTestActiveOverride.HasValue)
                    return selfTestActiveOverride.Value;
                EnsureInitialized();
                return isModActive;
            }
        }

        /// <summary>Configures deterministic <c>Notice Boards</c> elite boss simulation for Suite 09 regression tests.</summary>
        internal static void SetSelfTestOverrides(
            bool? isActive,
            DaggerfallEntity eliteAttacker = null,
            float eliteMultiplier = 1f,
            bool? alreadyInChain = null)
        {
            selfTestActiveOverride = isActive;
            selfTestEliteAttacker = eliteAttacker;
            selfTestEliteMultiplier = eliteMultiplier;
            selfTestChainPresentOverride = alreadyInChain;
        }

        /// <summary>Clears all Suite 09 self-test overrides on <see cref="NoticeBoardsCompat"/>.</summary>
        internal static void ClearSelfTestOverrides()
        {
            selfTestActiveOverride = null;
            selfTestChainPresentOverride = null;
            selfTestEliteAttacker = null;
            selfTestEliteMultiplier = 1f;
        }

        /// <summary>
        /// Resolves and caches <c>NoticeBoardMod.EliteFoe</c> reflection metadata once when <c>Notice Boards</c> is enabled.
        /// </summary>
        private static void EnsureInitialized()
        {
            if (initialized)
                return;
            initialized = true;

            if (ModManager.Instance == null)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("NoticeBoardsCompat.EnsureInitialized: early exit (ModManager.Instance is null).");
                return;
            }

            Mod nbMod = ModManager.Instance.GetMod(ModCompatKeys.MOD_NOTICE_BOARDS);
            if (nbMod == null || !nbMod.Enabled)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("NoticeBoardsCompat.EnsureInitialized: Notice Boards mod not enabled.");
                return;
            }

            isModActive = true;
            eliteFoeType = ModCompatHelper.FindLoadedType(ModCompatKeys.NB_TYPE_ELITE_FOE);
            if (eliteFoeType != null)
            {
                hitsField = eliteFoeType.GetField(ModCompatKeys.NB_FIELD_HITS, REFLECTION_FIELD_FLAGS);
                damageByField = eliteFoeType.GetField(ModCompatKeys.NB_FIELD_DAMAGE_BY, REFLECTION_FIELD_FLAGS);
            }

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"NoticeBoardsCompat.EnsureInitialized: active=true, eliteTypeFound={eliteFoeType != null}, hitsField={hitsField != null}, damageByField={damageByField != null}.");
        }

        /// <summary>
        /// Returns whether <paramref name="attacker"/> is an active <c>Notice Boards</c> elite boss
        /// that should have its pre-armor attack damage scaled by CSF.
        /// </summary>
        public static bool IsEliteBoss(DaggerfallEntity attacker)
        {
            return TryGetEliteBossMultiplier(attacker, out float mult) && !Mathf.Approximately(mult, 1f);
        }

        /// <summary>
        /// Multiplies <paramref name="damage"/> by <c>EliteFoe.DamageBy</c> before armor absorption
        /// and outputs the net damage increase in <paramref name="eliteDelta"/> for HUD telemetry.
        /// </summary>
        public static int ApplyPreArmorEliteBossDamage(DaggerfallEntity attacker, int damage, out int eliteDelta)
        {
            int scaled = ApplyEliteBossDamageMultiplier(attacker, damage);
            eliteDelta = scaled - damage;
            return scaled;
        }

        /// <summary>
        /// Multiplies <paramref name="damage"/> by <c>EliteFoe.DamageBy</c> before armor absorption,
        /// accumulating the net delta and <c>Notice Boards</c> provider label into the caller's
        /// telemetry fields when non-zero.
        /// </summary>
        public static int ApplyPreArmorEliteBossDamage(
            DaggerfallEntity attacker,
            int damage,
            ref int externalDamageDelta,
            ref string externalDamageProvider)
        {
            int scaled = ApplyPreArmorEliteBossDamage(attacker, damage, out int eliteDelta);
            if (eliteDelta != 0)
            {
                externalDamageDelta += eliteDelta;
                externalDamageProvider = AppendNoticeBoardsProvider(externalDamageProvider);
            }
            return scaled;
        }

        /// <summary>
        /// Appends <see cref="ModCompatKeys.MOD_NOTICE_BOARDS"/> to <paramref name="existingProvider"/> without duplicates.
        /// </summary>
        /// <param name="existingProvider">Existing upstream damage provider label, or <see langword="null"/>/empty.</param>
        /// <returns>Combined provider label containing <c>Notice Boards</c>.</returns>
        private static string AppendNoticeBoardsProvider(string existingProvider)
        {
            if (string.IsNullOrEmpty(existingProvider))
                return ModCompatKeys.MOD_NOTICE_BOARDS;
            if (existingProvider.IndexOf(ModCompatKeys.MOD_NOTICE_BOARDS, StringComparison.OrdinalIgnoreCase) >= 0)
                return existingProvider;
            return $"{existingProvider} + {ModCompatKeys.MOD_NOTICE_BOARDS}";
        }

        /// <summary>
        /// Multiplies <paramref name="damage"/> by <c>EliteFoe.DamageBy</c> when <paramref name="attacker"/>
        /// is an active <c>Notice Boards</c> elite boss and <c>Notice Boards</c> is not already chained
        /// in <c>CalculateAttackDamage</c>.
        /// </summary>
        /// <param name="attacker">Attacking entity being evaluated for <c>EliteFoe</c>.</param>
        /// <param name="damage">Pre-multiplier attack damage.</param>
        /// <returns>Scaled damage rounded up with <see cref="Mathf.CeilToInt"/>, or <paramref name="damage"/> unchanged.</returns>
        public static int ApplyEliteBossDamageMultiplier(DaggerfallEntity attacker, int damage)
        {
            if (damage <= 0 || !TryGetEliteBossMultiplier(attacker, out float mult) || Mathf.Approximately(mult, NEUTRAL_MULTIPLIER))
                return damage;

            int scaled = Mathf.CeilToInt(damage * mult);
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"NoticeBoardsCompat.ApplyEliteBossDamageMultiplier: attacker='{attacker?.Name}', baseDamage={damage}, mult={mult:F2}x -> scaled={scaled}.");

            return scaled;
        }

        /// <summary>
        /// Resolves the active <c>EliteFoe.DamageBy</c> multiplier on <paramref name="attacker"/> when
        /// <c>Notice Boards</c> is active and not already chained in <c>CalculateAttackDamage</c>.
        /// </summary>
        /// <param name="attacker">Attacking entity to inspect.</param>
        /// <param name="multiplier">Resolved <c>DamageBy</c> multiplier, or <c>1.0f</c> when inactive.</param>
        /// <returns><see langword="true"/> if an active <c>EliteFoe</c> multiplier applies; otherwise <see langword="false"/>.</returns>
        private static bool TryGetEliteBossMultiplier(DaggerfallEntity attacker, out float multiplier)
        {
            multiplier = NEUTRAL_MULTIPLIER;
            if (attacker == null)
                return false;

            if (selfTestActiveOverride.HasValue)
                return TryGetSelfTestEliteMultiplier(attacker, out multiplier);

            if (attacker.EntityBehaviour == null)
                return false;

            EnsureInitialized();
            if (!isModActive || eliteFoeType == null || hitsField == null || damageByField == null)
                return false;

            // Avoid double-multiplying if Notice Boards actually succeeded in wrapping CalculateAttackDamage
            if (IsNoticeBoardsAlreadyInDamageChain())
                return false;

            Component eliteComp = attacker.EntityBehaviour.GetComponent(eliteFoeType);
            if (eliteComp == null)
                return false;

            // EliteFoe.Hits gates whether the spawned boss uses DamageBy scaling
            if (!(hitsField.GetValue(eliteComp) is bool hits) || !hits)
                return false;

            object multObj = damageByField.GetValue(eliteComp);
            multiplier = (multObj is float f && f > 0f) ? f : NEUTRAL_MULTIPLIER;
            return true;
        }

        /// <summary>
        /// Evaluates simulated <c>Notice Boards</c> elite-boss overrides configured by Suite 09 tests.
        /// </summary>
        /// <param name="attacker">Attacking entity under test.</param>
        /// <param name="multiplier">Simulated multiplier if matched; otherwise <c>1.0f</c>.</param>
        /// <returns><see langword="true"/> when the simulated override applies; otherwise <see langword="false"/>.</returns>
        private static bool TryGetSelfTestEliteMultiplier(DaggerfallEntity attacker, out float multiplier)
        {
            multiplier = NEUTRAL_MULTIPLIER;
            if (!selfTestActiveOverride.Value || IsNoticeBoardsAlreadyInDamageChain())
                return false;

            if (ReferenceEquals(attacker, selfTestEliteAttacker) && selfTestEliteMultiplier > 0f)
            {
                multiplier = selfTestEliteMultiplier;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Updates the active <see cref="CombatIncomingHudOverlay"/> snapshot when a <c>Notice Boards</c>
        /// elite boss strikes the player so <c>DamageDealt</c>, <c>ExternalDamageDelta</c>, and
        /// <c>ExternalDamageProvider</c> (<c>[Notice Boards]</c>) reflect the post-multiplier hit.
        /// </summary>
        /// <param name="attacker">Elite boss attacker.</param>
        /// <param name="target">Defending entity (only updates HUD when target is the player).</param>
        /// <param name="baseDamage">Damage before <c>EliteFoe</c> scaling.</param>
        /// <param name="finalDamage">Damage after <c>EliteFoe</c> scaling.</param>
        public static void UpdateIncomingHudForEliteBoss(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            int baseDamage,
            int finalDamage)
        {
            int delta = finalDamage - baseDamage;
            if (delta == 0 || !CombatIncomingHudOverlay.IsVisible || target != GameManager.Instance?.PlayerEntity)
                return;

            LastEnemyAttackSnapshot snap = CombatIncomingHudOverlay.GetLastEnemyAttackSnapshotForTest();
            if (!snap.HasAttack)
                return;

            snap.DamageDealt = finalDamage;
            snap.ExternalDamageDelta += delta;
            snap.ExternalDamageProvider = AppendNoticeBoardsProvider(snap.ExternalDamageProvider);
            CombatIncomingHudOverlay.RecordLastEnemyAttack(snap);
        }

        /// <summary>
        /// Checks whether <c>Notice Boards</c> is already present in the active <c>CalculateAttackDamage</c> chain
        /// AND will actually be invoked by the vanilla fast-path (i.e., neither SVA nor PCAO pipeline is active).
        /// </summary>
        /// <returns><see langword="true"/> if <c>Notice Boards</c> already handles damage in the active chain; otherwise <see langword="false"/>.</returns>
        public static bool IsNoticeBoardsAlreadyInDamageChain()
        {
            if (selfTestChainPresentOverride.HasValue)
                return selfTestChainPresentOverride.Value;

            // When SVA or PCAO is active, CSF routes EliteFoe attackers through SvaAttackPipeline /
            // PcaoAttackPipeline (bypassing the upstream CalculateAttackDamage chain) so Notice Boards'
            // multiplier runs BEFORE armor absorption and records DmgHook telemetry.
            if (SvaCompatBridge.IsActive || PcaoCompatBridge.IsArmorHitFormulaActive)
                return false;

            string activeProvider = CombatFormulaPanelRenderer.GetFormulaOverrideProviderTitle(FormulaHookNames.CALCULATE_ATTACK_DAMAGE);
            return string.Equals(activeProvider, ModCompatKeys.MOD_NOTICE_BOARDS, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(CustomMaterialCombatHooks.chainedAttackDamageProviderTitle, ModCompatKeys.MOD_NOTICE_BOARDS, StringComparison.OrdinalIgnoreCase);
        }
    }
}
