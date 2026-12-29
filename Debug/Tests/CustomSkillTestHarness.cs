using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    internal struct SuiteOutcome
    {
        public string Name;
        public int Passed;
        public int Total;
        public List<string> Failures;
    }

    internal struct NamedSuite
    {
        public int Number;
        public string Key;
        public Func<SuiteOutcome> Runner;
        public bool OptInOnly;
    }

    internal static class CustomSkillTestHarness
    {
        internal const string TestSkillA = "CSF.SelfTest.SkillA";
        internal const string TestSkillB = "CSF.SelfTest.SkillB";
        internal const string TestHiddenSkill = "CSF.SelfTest.HiddenSkill";
        internal const string TestChainedSkill = "CSF.SelfTest.ChainedSkill";
        internal const string TestPacifyRuleId = "CSF.SelfTest.PacifyRule";

        internal static void CleanupTestArtifacts()
        {
            string[] testIds = new string[] { TestSkillA, TestSkillB, TestHiddenSkill, TestChainedSkill };
            for (int i = 0; i < testIds.Length; i++)
            {
                string id = testIds[i];
                SkillEventTriggerSystem.UnregisterAllTriggersForSkill(id);
                CustomGuildRegistry.UnregisterAllForSkill(id);
                CustomSkillModifierSystem.ClearModifiersForSkill(id);
                CustomSkillRegistry.Unregister(id);
            }


            CustomSkillAutoPacifySystem.UnregisterRule(TestPacifyRuleId);
            SkillEventTriggerSystem.UnregisterAllTriggersForVanillaSkill(DFCareer.Skills.Stealth);
            CharacterCreationStaging.ClearPendingCreationTiers();
        }

        internal static bool SendModMessageSync<T>(string message, object payload, out T typedResult)
        {
            typedResult = default;
            bool gotCallback = false;
            T captured = default;

            ModManager.Instance.SendModMessage(
                CustomSkillFrameworkMod.ModTitle,
                message,
                payload,
                (msg, data) =>
                {
                    gotCallback = true;
                    if (data is T val)
                        captured = val;
                }
            );

            typedResult = captured;
            return gotCallback;
        }

        /// <summary>
        /// Snapshots the active <see cref="UnityEngine.Random.state"/> and seeds Unity's PRNG with
        /// <paramref name="seed"/> so regression suite rolls are 100% reproducible across runs.
        /// </summary>
        /// <param name="seed">Deterministic PRNG seed assigned to the suite.</param>
        /// <returns>The prior <see cref="UnityEngine.Random.State"/> to restore via <see cref="RestoreRng"/>.</returns>
        internal static UnityEngine.Random.State BeginDeterministicRng(int seed)
        {
            UnityEngine.Random.State savedState = UnityEngine.Random.state;
            UnityEngine.Random.InitState(seed);
            return savedState;
        }

        /// <summary>
        /// Restores a previously captured <see cref="UnityEngine.Random.State"/> so test suites never
        /// alter live gameplay PRNG sequences after completion.
        /// </summary>
        /// <param name="savedState">The snapshot returned by <see cref="BeginDeterministicRng"/>.</param>
        internal static void RestoreRng(UnityEngine.Random.State savedState)
        {
            UnityEngine.Random.state = savedState;
        }

        internal static void Assert(bool condition, string message, ref int passed, ref int total, List<string> failures)
        {
            total++;
            if (condition)
                passed++;
            else
                failures.Add(message);
        }

        internal static string FormatExceptionDetail(Exception ex)
        {
            if (ex == null)
                return "UnknownException: <null>";

            Exception root = ex;
            while (root is TargetInvocationException tie && tie.InnerException != null)
                root = tie.InnerException;

            string site = root.TargetSite != null
                ? $"{root.TargetSite.DeclaringType?.Name ?? "<unknown>"}.{root.TargetSite.Name}"
                : "unknown";
            return $"{root.GetType().Name}: {root.Message} (@ {site})";
        }

        internal static void RecordException(string context, Exception ex, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace($"[CustomSkillFramework][TRACE] CustomSkillTestHarness.RecordException: context='{context}'");
            total++;
            string detail = FormatExceptionDetail(ex);
            string prefix = string.IsNullOrWhiteSpace(context) ? string.Empty : $"[{context}] ";
            Debug.LogWarning($"[CustomSkillFramework] {prefix}Unexpected exception during test execution: {ex}");
            if (failures != null)
                failures.Add($"{prefix}{detail}");
        }

        internal static void RunSection(string sectionName, Action section, ref int total, List<string> failures)
        {
            if (section == null)
                return;
            try
            {
                section();
            }
            catch (Exception ex)
            {
                RecordException(sectionName, ex, ref total, failures);
            }
        }

        internal static void CheckField(Type type, string fieldName, BindingFlags flags, ref int passed, ref int total, List<string> failures)
        {
            total++;
            if (type != null && type.GetField(fieldName, flags) != null)
            {
                passed++;
            }
            else
            {
                string msg = $"Missing reflection field: {type?.Name ?? "<null>"}.{fieldName}";
                Debug.LogWarning($"[CustomSkillFramework] {msg}");
                failures.Add(msg);
            }
        }

        internal static void CheckProperty(Type type, string propertyName, BindingFlags flags, ref int passed, ref int total, List<string> failures)
        {
            total++;
            if (type != null && type.GetProperty(propertyName, flags) != null)
            {
                passed++;
            }
            else
            {
                string msg = $"Missing reflection property: {type?.Name ?? "<null>"}.{propertyName}";
                Debug.LogWarning($"[CustomSkillFramework] {msg}");
                failures.Add(msg);
            }
        }

        internal static void CheckMethod(Type type, string methodName, BindingFlags flags, ref int passed, ref int total, List<string> failures)
        {
            total++;
            if (type != null && type.GetMethod(methodName, flags) != null)
            {
                passed++;
            }
            else
            {
                string msg = $"Missing reflection method: {type?.Name ?? "<null>"}.{methodName}";
                Debug.LogWarning($"[CustomSkillFramework] {msg}");
                failures.Add(msg);
            }
        }
    }
}
