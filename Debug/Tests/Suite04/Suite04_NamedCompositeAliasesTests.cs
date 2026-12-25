using System;
using System.Collections.Generic;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 4I: Verifies all 29 documented named composite event aliases
    /// (<c>OnMountedCombatKill</c> through <c>OnWildernessIngredientCollected</c>)
    /// expand to valid <c>"Anchor + Condition"</c> expressions and register/unregister cleanly.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | Test ID | Scenario / Input                              | Expected Behavior                             |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 4I.1    | ResolveAliasOrSelf, RegisterTrigger &amp;         | Every alias expands to valid condition tokens |
    /// |         | UnregisterTrigger across all 29 named aliases | and binds/unbinds with zero warnings          |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 4I.2    | Live fire check on OnUnarmoredHitTaken &amp;      | Fires when live conditions match and stays    |
    /// |         | OnLowHealthKill (armored/full vs bare/1 HP)   | suppressed when conditions are unmet          |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite04_NamedCompositeAliasesTests
    {
        private static readonly string[] AllNamedCompositeAliases = new[]
        {
            EventTriggerKeys.ON_MOUNTED_COMBAT_KILL,
            EventTriggerKeys.ON_SNEAK_ATTACK_KILL,
            EventTriggerKeys.ON_DUNGEON_KILL,
            EventTriggerKeys.ON_DARKNESS_KILL,
            EventTriggerKeys.ON_NIGHT_KILL,
            EventTriggerKeys.ON_UNDERWATER_KILL,
            EventTriggerKeys.ON_LOW_HEALTH_KILL,
            EventTriggerKeys.ON_UNARMORED_COMBAT_KILL,
            EventTriggerKeys.ON_MOUNTED_WEAPON_HIT,
            EventTriggerKeys.ON_UNARMORED_HIT_TAKEN,
            EventTriggerKeys.ON_DUNGEON_REST,
            EventTriggerKeys.ON_WILDERNESS_CAMP_REST,
            EventTriggerKeys.ON_HARSH_WEATHER_REST,
            EventTriggerKeys.ON_HARSH_WEATHER_TRAVEL_MINUTE,
            EventTriggerKeys.ON_NIGHT_WILDERNESS_TRAVEL_MINUTE,
            EventTriggerKeys.ON_WINTER_WILDERNESS_TRAVEL_MINUTE,
            EventTriggerKeys.ON_OFF_ROAD_WILDERNESS_MINUTE,
            EventTriggerKeys.ON_STORM_SAILING_MINUTE,
            EventTriggerKeys.ON_DUNGEON_SNEAK_MINUTE,
            EventTriggerKeys.ON_TOWN_NIGHT_SNEAK_MINUTE,
            EventTriggerKeys.ON_DUNGEON_LOOT_OPENED,
            EventTriggerKeys.ON_NIGHT_SHOP_STOLEN,
            EventTriggerKeys.ON_NIGHT_CRIME_COMMITTED,
            EventTriggerKeys.ON_COMBAT_SPELL_CAST,
            EventTriggerKeys.ON_FULL_MOON_SPELL_CAST,
            EventTriggerKeys.ON_NIGHT_DAEDRA_SUMMONED,
            EventTriggerKeys.ON_DUNGEON_BOOK_READ,
            EventTriggerKeys.ON_DUNGEON_POTION_BREWED,
            EventTriggerKeys.ON_WILDERNESS_INGREDIENT_COLLECTED
        };

        /// <summary>
        /// Executes Section 4I named composite event alias checks.
        /// </summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            for (int i = 0; i < AllNamedCompositeAliases.Length; i++)
            {
                string alias = AllNamedCompositeAliases[i];
                string expanded = CompositeEventEvaluator.ResolveAliasOrSelf(alias);
                if (string.Equals(alias, expanded, StringComparison.Ordinal) || !CompositeEventEvaluator.IsCompositeExpression(alias))
                {
                    issues.Add($"AliasDidNotExpand('{alias}')");
                    continue;
                }

                string[] parts = expanded.Split('+');
                for (int p = 1; p < parts.Length; p++)
                {
                    if (!CompositeEventEvaluator.IsKnownConditionToken(parts[p]))
                        issues.Add($"UnknownTokenInAlias('{alias}' -> '{parts[p].Trim()}')");
                }

                bool regOk = SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, alias, 1, 0f);
                bool unregOk = SkillEventTriggerSystem.UnregisterTrigger(CustomSkillTestHarness.TestSkillA, alias);
                if (!regOk || !unregOk)
                    issues.Add($"RegisterOrUnregisterFailed('{alias}', reg={regOk}, unreg={unregOk})");
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[4I.1-Diag] Named composite alias failures: [{string.Join(", ", issues)}]");

            CustomSkillTestHarness.Assert(
                ok,
                $"4I.1: All {AllNamedCompositeAliases.Length} named composite aliases expand, register, and unregister cleanly",
                ref passed, ref total, failures);

            RunLiveCompositeAliasExecutionCheck(ref passed, ref total, failures);
        }

        /// <summary>
        /// 4I.2: Verifies named composite aliases fire when their live player conditions match
        /// and stay suppressed when conditions fail.
        /// </summary>
        private static void RunLiveCompositeAliasExecutionCheck(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            var player = DaggerfallWorkshop.Game.GameManager.Instance?.PlayerEntity;
            if (player != null && player.MaxHealth >= 10)
            {
                var savedEquip = (DaggerfallWorkshop.Game.Items.DaggerfallUnityItem[])player.ItemEquipTable.EquipTable.Clone();
                int savedHealth = player.CurrentHealth;
                try
                {
                    CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses = 0;
                    SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, EventTriggerKeys.ON_UNARMORED_HIT_TAKEN, 3, 0f);
                    SkillEventTriggerSystem.RegisterTrigger(CustomSkillTestHarness.TestSkillA, EventTriggerKeys.ON_LOW_HEALTH_KILL, 5, 0f);

                    // 1. Armored + Full Health -> neither alias should fire
                    var helm = DaggerfallWorkshop.Game.Items.ItemBuilder.CreateArmor(
                        player.Gender, player.Race, DaggerfallWorkshop.Game.Items.Armor.Helm, DaggerfallWorkshop.Game.Items.ArmorMaterialTypes.Iron);
                    player.ItemEquipTable.EquipItem(helm, alwaysEquip: true, playEquipSounds: false);
                    player.CurrentHealth = player.MaxHealth;
                    SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_PLAYER_DAMAGED, 4);
                    SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_ENEMY_KILLED, 1);
                    short armoredUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
                    if (armoredUses != 0)
                        issues.Add($"FiredWhenConditionFalse(uses={armoredUses}/0)");

                    // 2. Unarmored + Low Health -> both aliases fire (+3 + +5 = 8)
                    Array.Clear(player.ItemEquipTable.EquipTable, 0, player.ItemEquipTable.EquipTable.Length);
                    player.CurrentHealth = 1;
                    SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_PLAYER_DAMAGED, 4);
                    SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_ENEMY_KILLED, 1);
                    short matchedUses = CustomSkillRegistry.ActiveStates[CustomSkillTestHarness.TestSkillA].Uses;
                    if (matchedUses != 8)
                        issues.Add($"MatchedConditionMismatch(uses={matchedUses}/8)");
                }
                finally
                {
                    Array.Copy(savedEquip, player.ItemEquipTable.EquipTable, savedEquip.Length);
                    player.CurrentHealth = savedHealth;
                    SkillEventTriggerSystem.UnregisterAllTriggersForSkill(CustomSkillTestHarness.TestSkillA);
                }
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[4I.2-Diag] Live composite alias execution failures: [{string.Join(", ", issues)}]");

            CustomSkillTestHarness.Assert(ok, "4I.2: Named composite aliases fire on matching live conditions and stay gated otherwise", ref passed, ref total, failures);
        }
    }
}
