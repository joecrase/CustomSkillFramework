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
        private const string MOD_TITLE_NOTICE_BOARDS = "Notice Boards";
        private const string TYPE_ELITE_FOE = "NoticeBoardMod.EliteFoe";
        private const string FIELD_HITS = "Hits";
        private const string FIELD_DAMAGE_BY = "DamageBy";

        private static bool initialized = false;
        private static bool isModActive = false;
        private static Type eliteFoeType = null;
        private static FieldInfo hitsField = null;
        private static FieldInfo damageByField = null;

        private static bool? selfTestActiveOverride = null;
        private static bool? selfTestChainPresentOverride = null;
        private static DaggerfallEntity selfTestEliteAttacker = null;
        private static float selfTestEliteMultiplier = 1f;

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
                return;

            Mod nbMod = ModManager.Instance.GetMod(MOD_TITLE_NOTICE_BOARDS);
            if (nbMod == null || !nbMod.Enabled)
                return;

            isModActive = true;
            eliteFoeType = ModCompatHelper.FindLoadedType(TYPE_ELITE_FOE);
            if (eliteFoeType != null)

            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                hitsField = eliteFoeType.GetField(FIELD_HITS, flags);
                damageByField = eliteFoeType.GetField(FIELD_DAMAGE_BY, flags);
            }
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

        /// <summary>Appends <see cref="MOD_TITLE_NOTICE_BOARDS"/> to <paramref name="existingProvider"/> without duplicates.</summary>
        private static string AppendNoticeBoardsProvider(string existingProvider)
        {
            if (string.IsNullOrEmpty(existingProvider))
                return MOD_TITLE_NOTICE_BOARDS;
            if (existingProvider.IndexOf(MOD_TITLE_NOTICE_BOARDS, StringComparison.OrdinalIgnoreCase) >= 0)
                return existingProvider;
            return $"{existingProvider} + {MOD_TITLE_NOTICE_BOARDS}";
        }

        /// <summary>
        /// Multiplies <paramref name="damage"/> by <c>EliteFoe.DamageBy</c> when <paramref name="attacker"/>
        /// is an active <c>Notice Boards</c> elite boss and <c>Notice Boards</c> is not already chained
        /// in <c>CalculateAttackDamage</c>.
        /// </summary>
        public static int ApplyEliteBossDamageMultiplier(DaggerfallEntity attacker, int damage)
        {
            if (damage <= 0 || !TryGetEliteBossMultiplier(attacker, out float mult) || Mathf.Approximately(mult, 1f))
                return damage;

            return Mathf.CeilToInt(damage * mult);
        }

        /// <summary>
        /// Resolves the active <c>EliteFoe.DamageBy</c> multiplier on <paramref name="attacker"/> when
        /// <c>Notice Boards</c> is active and not already chained in <c>CalculateAttackDamage</c>.
        /// </summary>
        private static bool TryGetEliteBossMultiplier(DaggerfallEntity attacker, out float multiplier)
        {
            multiplier = 1f;
            if (attacker == null)
                return false;

            if (selfTestActiveOverride.HasValue)
            {
                if (!selfTestActiveOverride.Value || IsNoticeBoardsAlreadyInDamageChain())
                    return false;
                if (ReferenceEquals(attacker, selfTestEliteAttacker) && selfTestEliteMultiplier > 0f)
                {
                    multiplier = selfTestEliteMultiplier;
                    return true;
                }
                return false;
            }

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

            object hitsObj = hitsField.GetValue(eliteComp);
            if (!(hitsObj is bool hits) || !hits)
                return false;

            object multObj = damageByField.GetValue(eliteComp);
            multiplier = (multObj is float f && f > 0f) ? f : 1f;
            return true;
        }

        /// <summary>
        /// Updates the active <see cref="CombatIncomingHudOverlay"/> snapshot when a <c>Notice Boards</c>
        /// elite boss strikes the player so <c>DamageDealt</c>, <c>ExternalDamageDelta</c>, and
        /// <c>ExternalDamageProvider</c> (<c>[Notice Boards]</c>) reflect the post-multiplier hit.
        /// </summary>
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
            if (string.IsNullOrEmpty(snap.ExternalDamageProvider))
                snap.ExternalDamageProvider = MOD_TITLE_NOTICE_BOARDS;
            else if (snap.ExternalDamageProvider.IndexOf(MOD_TITLE_NOTICE_BOARDS, StringComparison.OrdinalIgnoreCase) < 0)
                snap.ExternalDamageProvider = $"{snap.ExternalDamageProvider} + {MOD_TITLE_NOTICE_BOARDS}";

            CombatIncomingHudOverlay.RecordLastEnemyAttack(snap);
        }

        /// <summary>
        /// Checks whether <c>Notice Boards</c> is already present in the active <c>CalculateAttackDamage</c> chain
        /// AND will actually be invoked by the vanilla fast-path (i.e., neither SVA nor PCAO pipeline is active).
        /// </summary>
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
            return string.Equals(activeProvider, MOD_TITLE_NOTICE_BOARDS, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(CustomMaterialCombatHooks.chainedAttackDamageProviderTitle, MOD_TITLE_NOTICE_BOARDS, StringComparison.OrdinalIgnoreCase);
        }
    }
}
