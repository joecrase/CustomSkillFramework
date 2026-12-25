using System;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    /// <summary>
    /// Compatibility bridge for RedRoryOTheGlen's <b>Vanilla Combat Event Handler</b>
    /// (<c>GUID: fb086c76-38e7-4d83-91dc-f29e6f1bb17e</c>).
    /// When VCEH loads above CustomSkillFramework, CSF chains its <c>CalculateAttackDamage</c> and
    /// <c>SavingThrow</c> overrides on top of VCEH and forwards VCEH's
    /// <c>OnAttackDamageCalculated</c> and <c>OnSavingThrow</c> multicast delegates whenever CSF
    /// evaluates custom-material combat or saving-throw paths directly.
    /// </summary>
    /// <seealso cref="CustomMaterialFormulaHooks"/>
    /// <seealso cref="CustomMaterialCombatHooks"/>
    /// <seealso cref="MaterialAttackPipeline"/>
    /// <seealso cref="CustomMaterialMagicHooks"/>
    internal static class CustomCombatEventHandlerCompat
    {
        private static Action<DaggerfallEntity, DaggerfallEntity, DaggerfallUnityItem, int, int> testAttackDamageHook;
        private static Action<DFCareer.Elements, DFCareer.EffectFlags, DaggerfallEntity, int> testSavingThrowHook;
        private static int testSuiteIsolationDepth;

        /// <summary>Gets whether temporary self-test subscribers are currently installed.</summary>
        internal static bool HasTestSubscribersForSelfTest => testAttackDamageHook != null || testSavingThrowHook != null;

        /// <summary>Gets whether test-suite isolation is currently suppressing live VCEH forwarding.</summary>
        internal static bool IsTestSuiteIsolated => testSuiteIsolationDepth > 0;

        /// <summary>
        /// Suppresses live third-party VCEH event forwarding during automated test suites so
        /// synthetic test entities do not trigger external combat coroutines (e.g., <c>WeaponFeaturesMod</c>).
        /// Explicit self-test hooks installed via <see cref="SetTestSubscribersForSelfTest"/> remain active.
        /// </summary>
        internal static void BeginTestSuiteIsolation()
        {
            testSuiteIsolationDepth++;
        }

        /// <summary>
        /// Restores live third-party VCEH event forwarding once an isolated test suite finishes.
        /// </summary>
        internal static void EndTestSuiteIsolation()
        {
            if (testSuiteIsolationDepth > 0)
                testSuiteIsolationDepth--;
        }

        /// <summary>Returns <see langword="true"/> when Vanilla Combat Event Handler is enabled in <see cref="ModManager"/>.</summary>
        internal static bool IsVanillaCombatEventHandlerActive()
        {
            return ModCompatHelper.FindEnabledMod(
                ModCompatKeys.GUID_VANILLA_COMBAT_EVENT_HANDLER,
                ModCompatKeys.MOD_VANILLA_COMBAT_EVENT_HANDLER) != null;
        }

        /// <summary>Returns whether <paramref name="del"/> belongs to VCEH's <c>CombatEventHandler</c> class.</summary>
        internal static bool IsVcehDelegate(Delegate del)
        {
            return del?.Method?.DeclaringType != null &&
                   string.Equals(del.Method.DeclaringType.Name, ModCompatKeys.VCEH_TYPE_COMBAT_EVENT_HANDLER, StringComparison.Ordinal);
        }

        /// <summary>
        /// Notifies VCEH's <c>OnAttackDamageCalculated</c> subscribers when CSF evaluates an attack
        /// directly (custom weapon/armor path or ineffective material rejection with <c>damage = -1</c>).
        /// </summary>
        internal static void NotifyAttackDamageCalculated(
            DaggerfallEntity attacker,
            DaggerfallEntity target,
            DaggerfallUnityItem weapon,
            int struckBodyPart,
            int damage)
        {
            Action<DaggerfallEntity, DaggerfallEntity, DaggerfallUnityItem, int, int> hook = ResolveAttackDamageSubscribers();
            hook?.Invoke(attacker, target, weapon, struckBodyPart, damage);
        }

        /// <summary>
        /// Notifies VCEH's <c>OnSavingThrow</c> subscribers when CSF evaluates a saving throw directly
        /// without delegating into VCEH's own <c>CombatEventHandler.SavingThrow</c>.
        /// </summary>
        internal static void NotifySavingThrow(
            DFCareer.Elements elementType,
            DFCareer.EffectFlags effectFlags,
            DaggerfallEntity target,
            int result)
        {
            Action<DFCareer.Elements, DFCareer.EffectFlags, DaggerfallEntity, int> hook = ResolveSavingThrowSubscribers();
            hook?.Invoke(elementType, effectFlags, target, result);
        }

        /// <summary>Installs deterministic test subscribers for Suite 09 self-tests.</summary>
        internal static void SetTestSubscribersForSelfTest(
            Action<DaggerfallEntity, DaggerfallEntity, DaggerfallUnityItem, int, int> attackHook,
            Action<DFCareer.Elements, DFCareer.EffectFlags, DaggerfallEntity, int> savingThrowHook)
        {
            testAttackDamageHook = attackHook;
            testSavingThrowHook = savingThrowHook;
        }

        /// <summary>Clears test subscribers installed by <see cref="SetTestSubscribersForSelfTest"/>.</summary>
        internal static void ClearTestSubscribersForSelfTest()
        {
            testAttackDamageHook = null;
            testSavingThrowHook = null;
        }

        private static Action<DaggerfallEntity, DaggerfallEntity, DaggerfallUnityItem, int, int> ResolveAttackDamageSubscribers()
        {
            if (testAttackDamageHook != null)
                return testAttackDamageHook;

            if (testSuiteIsolationDepth > 0)
                return null;

            Mod vceh = ModCompatHelper.FindEnabledMod(
                ModCompatKeys.GUID_VANILLA_COMBAT_EVENT_HANDLER,
                ModCompatKeys.MOD_VANILLA_COMBAT_EVENT_HANDLER);
            if (vceh == null || ModManager.Instance == null)
                return null;

            Action<DaggerfallEntity, DaggerfallEntity, DaggerfallUnityItem, int, int> resolved = null;
            ModManager.Instance.SendModMessage(
                vceh.Title,
                ModCompatKeys.VCEH_MSG_GET_ATTACK_DAMAGE_EVENT,
                null,
                (_, data) => resolved = data as Action<DaggerfallEntity, DaggerfallEntity, DaggerfallUnityItem, int, int>);
            return resolved;
        }

        private static Action<DFCareer.Elements, DFCareer.EffectFlags, DaggerfallEntity, int> ResolveSavingThrowSubscribers()
        {
            if (testSavingThrowHook != null)
                return testSavingThrowHook;

            if (testSuiteIsolationDepth > 0)
                return null;

            Mod vceh = ModCompatHelper.FindEnabledMod(
                ModCompatKeys.GUID_VANILLA_COMBAT_EVENT_HANDLER,
                ModCompatKeys.MOD_VANILLA_COMBAT_EVENT_HANDLER);
            if (vceh == null || ModManager.Instance == null)
                return null;

            Action<DFCareer.Elements, DFCareer.EffectFlags, DaggerfallEntity, int> resolved = null;
            ModManager.Instance.SendModMessage(
                vceh.Title,
                ModCompatKeys.VCEH_MSG_GET_SAVING_THROW_EVENT,
                null,
                (_, data) => resolved = data as Action<DFCareer.Elements, DFCareer.EffectFlags, DaggerfallEntity, int>);
            return resolved;
        }
    }
}
