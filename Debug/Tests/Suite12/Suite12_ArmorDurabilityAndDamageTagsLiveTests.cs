using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using UnityEngine;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 12P: Exhaustive live physical combat verification for armor durability scaling
    /// (<see cref="CustomMaterialDefinition.ConditionLossMultiplier"/> via
    /// <see cref="FormulaHelper.ApplyConditionDamageThroughPhysicalHit"/>) through natural
    /// mid-combat breakage, and live custom weapon <c>DamageTags</c> resolution against
    /// weapon-type resistance and vulnerability armors across Player, Enemy, and HUD paths.
    /// </summary>
    /// <remarks>
    /// <code>
    /// Test ID | Scenario / Input                                      | Expected Behavior
    /// --------+-------------------------------------------------------+----------------------------------------------------
    /// 12P.1   | Live physical hits &amp; condition wear across 4.0x, 0.5x | Fragile cuirass wears 4x, breaks at 0 condition,
    ///         | &amp; 0.0x armor/shield through mid-combat breakage       | drops AC/DR &amp; hit events while 0.0x shield holds
    /// 12P.2   | Live swings with custom DamageTags ("Polearm",        | Overrides blunt/edged fallback, scales live damage,
    ///         | "Piercing") vs. resistant &amp; vulnerable custom armors  | updates HUD telemetry &amp; isolates Enemy vs. Enemy
    /// 12P.3   | Option A VolcanicGlass weapon vs. armor wear        | Cuirass wears 2.25x vs Blunt / 0.75x vs Slashing;
    ///         | (WeaponConditionLossMultiplier + VsWeaponType)       | Weapon uses 0.8x base * own type multiplier
    /// 12P.4   | Live Fire vs. Poison spell ticks on custom armor    | Fire wears 2.5x &amp; scales dmg; Poison wears 0.25x
    /// </code>
    /// </remarks>
    internal static class Suite12_ArmorDurabilityAndDamageTagsLiveTests
    {
        private const string SKILL_12P_BROKEN_CUIRASS_HIT = "CSF.S12.12P.BrokenCuirassHit";
        private const string SKILL_12P_INTACT_SHIELD_HIT = "CSF.S12.12P.IntactShieldHit";

        /// <summary>Executes all Section <c>12P</c> live armor durability and custom <c>DamageTags</c> tests.</summary>
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite12][12P] Running live armor durability breakage & custom DamageTags combat checks...");
            Suite12_MaterialCatalog.RegisterDurabilityAndDamageTagMaterials();

            VerifyArmorDurabilityWearAndMidCombatBreakage(player, ref passed, ref total, failures);
            VerifyLiveCustomDamageTagsCombatMatrix(player, ref passed, ref total, failures);
            VerifyGranularWeaponAndElementalDurabilityLive(player, ref passed, ref total, failures);
        }

        /// <summary>
        /// Test 12P.1: Verifies proportional <c>ConditionLossMultiplier</c> wear (<c>4.0x</c> vs <c>0.5x</c>
        /// vs <c>0.0x</c>), natural mid-combat breakage (<c>currentCondition == 0</c>), automatic AC/DR
        /// suspension on the broken cuirass while an indestructible shield remains active, and armor-hit event gating.
        /// </summary>
        private static void VerifyArmorDurabilityWearAndMidCombatBreakage(
            PlayerEntity player,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            var issues = new List<string>();
            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            sbyte unarmoredChestAc = player.ArmorValues[(int)BodyParts.Chest];

            DaggerfallUnityItem fragileCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, Suite12_MaterialCatalog.MAT_12P_FRAGILE_ARMOR);
            DaggerfallUnityItem reinforcedGreaves = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Greaves, Suite12_MaterialCatalog.MAT_12P_REINFORCED_ARMOR);
            DaggerfallUnityItem eternalShield = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Tower_Shield, Suite12_MaterialCatalog.MAT_12P_ETERNAL_SHIELD);
            DaggerfallUnityItem knightSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Daedric);

            GameObject knightGo = LiveCombatTestFixtures.SpawnEnemyClass(
                "CSF_S12_12P_DurabilityKnight", MobileTypes.Knight, 400, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity knight);

            LiveCombatAssertionHelpers.RegisterTestSkillWithTriggers(
                SKILL_12P_BROKEN_CUIRASS_HIT, "12P Broken Cuirass Listener", "Endurance",
                ($"{EventTriggerKeys.ON_ARMOR_MATERIAL_HIT}:{Suite12_MaterialCatalog.MAT_12P_FRAGILE_ARMOR}", 1));
            LiveCombatAssertionHelpers.RegisterTestSkillWithTriggers(
                SKILL_12P_INTACT_SHIELD_HIT, "12P Intact Shield Listener", "Endurance",
                ($"{EventTriggerKeys.ON_ARMOR_MATERIAL_HIT}:{Suite12_MaterialCatalog.MAT_12P_ETERNAL_SHIELD}", 1));

            try
            {
                // 1. Compare proportional wear across 4.0x, 0.5x, and 0.0x under identical physical hit damage
                int startFragile = fragileCuirass.currentCondition;
                int startReinforced = reinforcedGreaves.currentCondition;
                int startEternal = eternalShield.currentCondition;

                FormulaHelper.ApplyConditionDamageThroughPhysicalHit(fragileCuirass, player, 40);
                FormulaHelper.ApplyConditionDamageThroughPhysicalHit(reinforcedGreaves, player, 40);
                FormulaHelper.ApplyConditionDamageThroughPhysicalHit(eternalShield, player, 40);

                int fragileLoss = startFragile - fragileCuirass.currentCondition;
                int reinforcedLoss = startReinforced - reinforcedGreaves.currentCondition;
                int eternalLoss = startEternal - eternalShield.currentCondition;
                if (fragileLoss != 16 || reinforcedLoss != 2 || eternalLoss != 0)
                    issues.Add($"WearMultiplierMismatch(fragile={fragileLoss}/16, reinforced={reinforcedLoss}/2, eternal={eternalLoss}/0)");

                // 2. Add items to player inventory so DFU assigns non-zero UIDs for CustomMaterialEquipmentTracker,
                //    then equip fragile cuirass (set to 10 HP remaining) + indestructible shield on player
                fragileCuirass.currentCondition = 10;
                player.Items.AddItem(fragileCuirass);
                player.Items.AddItem(eternalShield);
                player.ItemEquipTable.EquipItem(fragileCuirass, alwaysEquip: true, playEquipSounds: false);
                player.ItemEquipTable.EquipItem(eternalShield, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

                int preBreakChestAc = player.ArmorValues[(int)BodyParts.Chest];
                int preBreakDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, knight, (int)BodyParts.Chest, knightSword);
                bool preBreakAcOk = PcaoCompatBridge.IsArmorHitFormulaActive ? (preBreakChestAc == unarmoredChestAc) : (preBreakChestAc < unarmoredChestAc);
                if (preBreakDr != 10 || !preBreakAcOk)
                    issues.Add($"PreBreakDefenseMismatch(dr={preBreakDr}/10, ac={preBreakChestAc}/{unarmoredChestAc}, pcao={PcaoCompatBridge.IsArmorHitFormulaActive})");

                // 3. Drive live swings + condition hits until fragile cuirass naturally breaks (currentCondition == 0)
                LiveCombatTestFixtures.SetPermissiveHitAc(player);
                int liveHitDmg = LiveCombatTestFixtures.ExecuteLiveSwing(knight, player.EntityBehaviour, knightSword);
                if (liveHitDmg <= 0)
                    issues.Add($"LiveKnightSwingZeroDamage(dmg={liveHitDmg})");

                for (int blow = 0; blow < 6 && fragileCuirass.currentCondition > 0; blow++)
                {
                    FormulaHelper.ApplyConditionDamageThroughPhysicalHit(fragileCuirass, player, 30);
                    FormulaHelper.ApplyConditionDamageThroughPhysicalHit(eternalShield, player, 30);
                }

                // Extra hit after breakage must clamp cleanly at 0 (never negative)
                FormulaHelper.ApplyConditionDamageThroughPhysicalHit(fragileCuirass, player, 30);
                if (fragileCuirass.currentCondition != 0 || fragileCuirass.ConditionPercentage != 0 || eternalShield.currentCondition != startEternal)
                    issues.Add($"BreakageClampMismatch(cuirassCond={fragileCuirass.currentCondition}/0, condPct={fragileCuirass.ConditionPercentage}/0, shieldCond={eternalShield.currentCondition}/{startEternal})");

                // 4. Restore unarmored base AC (clearing SetPermissiveHitAc's 127 clamp) & re-sync equipped materials:
                //    broken cuirass (+12 ArmorRating) drops off Chest, while indestructible Tower_Shield (+6 ArmorRating = -30 AC, +4 DR)
                //    remains active on shield-protected slots (Head, LeftArm, Hands, Legs)
                CustomMaterialEquipmentTracker.ClearCache();
                for (int slot = 0; slot < player.ArmorValues.Length; slot++)
                    player.ArmorValues[slot] = unarmoredChestAc;
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                int postBreakChestAc = player.ArmorValues[(int)BodyParts.Chest];
                int postBreakLeftArmAc = player.ArmorValues[(int)BodyParts.LeftArm];
                int postBreakChestDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, knight, (int)BodyParts.Chest, knightSword);
                int postBreakLeftArmDr = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(player, knight, (int)BodyParts.LeftArm, knightSword);
                int expectedShieldProtectedAc = PcaoCompatBridge.IsArmorHitFormulaActive
                    ? unarmoredChestAc
                    : Mathf.Clamp(unarmoredChestAc - (6 * 5), sbyte.MinValue, sbyte.MaxValue);
                int expectedPostBreakChestAc = SvaCompatBridge.IsImprovedShieldsActive ? expectedShieldProtectedAc : unarmoredChestAc;
                if (postBreakChestDr != 4 || postBreakChestAc != expectedPostBreakChestAc || postBreakLeftArmDr != 4 || postBreakLeftArmAc != expectedShieldProtectedAc)
                    issues.Add($"PostBreakDefenseMismatch(chestDr={postBreakChestDr}/4, chestAc={postBreakChestAc}/{expectedPostBreakChestAc}, leftArmDr={postBreakLeftArmDr}/4, leftArmAc={postBreakLeftArmAc}/{expectedShieldProtectedAc}, pcao={PcaoCompatBridge.IsArmorHitFormulaActive})");

                // 5. Subsequent Chest strike after breakage must NOT fire OnArmorMaterialHit for broken cuirass,
                //    and a LeftArm strike MUST fire OnArmorMaterialHit for the intact indestructible Tower_Shield
                CustomSkillRegistry.ActiveStates[SKILL_12P_BROKEN_CUIRASS_HIT].Uses = 0;
                CustomSkillRegistry.ActiveStates[SKILL_12P_INTACT_SHIELD_HIT].Uses = 0;
                PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(player, knight, knightSword, (int)BodyParts.Chest, finalDamageTaken: 9);
                PlayerArmorHitEventEmitter.EmitPlayerStruckArmorEvents(player, knight, knightSword, (int)BodyParts.LeftArm, finalDamageTaken: 9);
                short cuirassUsesAfterPostHit = CustomSkillRegistry.ActiveStates[SKILL_12P_BROKEN_CUIRASS_HIT].Uses;
                short shieldUsesAfterPostHit = CustomSkillRegistry.ActiveStates[SKILL_12P_INTACT_SHIELD_HIT].Uses;
                short expectedShieldPostHits = (short)(SvaCompatBridge.IsImprovedShieldsActive ? 2 : 1);
                if (cuirassUsesAfterPostHit != 0 || shieldUsesAfterPostHit != expectedShieldPostHits)
                    issues.Add($"PostBreakEventGateMismatch(cuirassUses={cuirassUsesAfterPostHit}/0, shieldUses={shieldUsesAfterPostHit}/{expectedShieldPostHits})");
            }
            finally
            {
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                player.Items.RemoveItem(fragileCuirass);
                player.Items.RemoveItem(eternalShield);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                CustomSkillRegistry.Unregister(SKILL_12P_BROKEN_CUIRASS_HIT);
                CustomSkillRegistry.Unregister(SKILL_12P_INTACT_SHIELD_HIT);
                UnityEngine.Object.DestroyImmediate(knightGo);
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[12P.1-Diag] Live armor durability & mid-combat breakage failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(
            ok,
            $"12P.1: Live armor durability wear & mid-combat breakage failed: [{string.Join(", ", issues)}]",
            ref passed, ref total, failures);
        }
        /// <summary>
        /// Test 12P.2: Verifies custom <c>DamageTags</c> (<c>"Polearm"</c> on a Staff overriding broad
        /// <c>"Blunt"</c>, and <c>"Piercing"</c>) across defender defense breakdown, live
        /// Player-vs-Enemy swings, Combat HUD telemetry, and Enemy-vs-Enemy isolation.
        /// </summary>
        private static void VerifyLiveCustomDamageTagsCombatMatrix(
            PlayerEntity player,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            var issues = new List<string>();
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 100);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.ShortBlade, 100);
            DaggerfallUnityItem polearmStaff = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Staff, Suite12_MaterialCatalog.MAT_12P_POLEARM_WEP);
            DaggerfallUnityItem piercingDagger = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Dagger, Suite12_MaterialCatalog.MAT_12P_PIERCING_WEP);
            DaggerfallUnityItem untaggedStaff = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Staff, Suite12_MaterialCatalog.MAT_12P_UNTAGGED_WEP);
            DaggerfallUnityItem pikewardCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite12_MaterialCatalog.MAT_12P_POLEARM_WARD_ARMOR);
            DaggerfallUnityItem cavalryCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, Suite12_MaterialCatalog.MAT_12P_POLEARM_VULN_ARMOR);
            GameObject knightGo = LiveCombatTestFixtures.SpawnEnemyClass(
            "CSF_S12_12P_TagKnight", MobileTypes.Knight, 2000, new Vector3(0f, 0f, 3f), out DaggerfallEntityBehaviour knightBeh, out EnemyEntity knight);
            GameObject attackerNpcGo = LiveCombatTestFixtures.SpawnEnemyClass(
            "CSF_S12_12P_TagNpcAttacker", MobileTypes.Knight, 500, new Vector3(2f, 0f, 3f), out DaggerfallEntityBehaviour _, out EnemyEntity attackerNpc);
            bool prevHudOut = CombatToHitHudOverlay.IsOutgoingVisible;
            if (!prevHudOut)
                CombatToHitHudOverlay.SetPanelsVisible(true, CombatToHitHudOverlay.IsFormulasVisible);
            try
            {
                LiveCombatTestFixtures.SetEnemyAwareOfAttacker(knightGo, player.EntityBehaviour);
                LiveCombatTestFixtures.SetPermissiveHitAc(knight);
                // 1. Against Pikeward (+8 DR / +15 Evade vs Polearm; -4 DR vs Blunt):
                //    Polearm Staff must resolve Tier-1 "Polearm" (+10 DR, -15 ToHit) instead of Tier-2 "Blunt" (-2 DR)
                knight.ItemEquipTable.Clear();
                knight.ItemEquipTable.EquipItem(pikewardCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(knight);
                int drPolearmVsWard = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(knight, player, (int)BodyParts.Chest, polearmStaff);
                int hitPolearmVsWard = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(knight, player, (int)BodyParts.Chest, polearmStaff);
                int drUntaggedVsWard = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(knight, player, (int)BodyParts.Chest, untaggedStaff);
                int drPiercingVsWard = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(knight, player, (int)BodyParts.Chest, piercingDagger);
                if (drPolearmVsWard != 10 || hitPolearmVsWard != -15 || drUntaggedVsWard != -2 || drPiercingVsWard != 7)
                    issues.Add($"PikewardTagMathMismatch(poleDr={drPolearmVsWard}/10, poleHit={hitPolearmVsWard}/-15, untaggedDr={drUntaggedVsWard}/-2, pierceDr={drPiercingVsWard}/7)");
                int dmgPolearmVsWard = LiveCombatTestFixtures.ExecuteLiveSwing(player, knightBeh, polearmStaff);
                LastPlayerAttackSnapshot wardHudSnap = CombatToHitHudOverlay.GetLastAttackSnapshotForTest();
                string wardDmgSummary = CombatHudFormatter.BuildDamageSpecialEffectsText(wardHudSnap);
                string wardAccSummary = CombatHudFormatter.BuildAccuracySpecialEffectsText(wardHudSnap);
                if (!wardHudSnap.HasAttack || !wardHudSnap.IsHit || !wardDmgSummary.Contains("-8") || !wardAccSummary.Contains("-15"))
                    issues.Add($"WardHudTagMismatch(hasAtk={wardHudSnap.HasAttack}, isHit={wardHudSnap.IsHit}, dmgText='{wardDmgSummary}', accText='{wardAccSummary}')");
                // 2. Against Cavalryplate (-8 DR / -15 Evade vs Polearm; +6 DR vs Blunt):
                //    Polearm Staff must take advantage of -8 Polearm vulnerability (dealing higher live damage than vs Pikeward)
                knight.ItemEquipTable.Clear();
                knight.ItemEquipTable.EquipItem(cavalryCuirass, alwaysEquip: true, playEquipSounds: false);
                CustomMaterialEntityArmorSync.SyncEnemyArmorValues(knight);
                LiveCombatTestFixtures.SetPermissiveHitAc(knight);
                int drPolearmVsVuln = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(knight, player, (int)BodyParts.Chest, polearmStaff);
                int hitPolearmVsVuln = CustomMaterialDefenseResolver.ComputeDefenderPhysicalToHitMod(knight, player, (int)BodyParts.Chest, polearmStaff);
                int drUntaggedVsVuln = CustomMaterialDefenseResolver.ComputeDefenderPhysicalDamageReduction(knight, player, (int)BodyParts.Chest, untaggedStaff);
                if (drPolearmVsVuln != -6 || hitPolearmVsVuln != 15 || drUntaggedVsVuln != 8)
                    issues.Add($"CavalryTagMathMismatch(poleDr={drPolearmVsVuln}/-6, poleHit={hitPolearmVsVuln}/15, untaggedDr={drUntaggedVsVuln}/8)");
                int dmgPolearmVsVuln = (SvaCompatBridge.IsActive || PcaoCompatBridge.IsArmorHitFormulaActive)
                    ? LiveCombatAssertionHelpers.MeasurePeakLiveSwing(player, knightBeh, knight, polearmStaff, 10)
                    : LiveCombatTestFixtures.ExecuteLiveSwing(player, knightBeh, polearmStaff);
                if (dmgPolearmVsVuln <= dmgPolearmVsWard)
                    issues.Add($"LivePolearmDamageScalingFailed(vsVuln={dmgPolearmVsVuln} <= vsWard={dmgPolearmVsWard}, drWard={drPolearmVsWard}, drVuln={drPolearmVsVuln}, pcao={PcaoCompatBridge.IsArmorHitFormulaActive})");
                // 3. Enemy-vs-Enemy swing with Polearm Staff must apply tag vulnerability without leaking into player HUD
                CombatToHitHudOverlay.ResetLastAttackForTest();
                attackerNpc.Stats.SetPermanentStatValue(DFCareer.Stats.Strength, 80);
                attackerNpc.Skills.SetPermanentSkillValue(DFCareer.Skills.BluntWeapon, 100);
                int hpBeforeEve = knight.CurrentHealth;
                int evePolearmDmg = LiveCombatTestFixtures.ExecuteLiveSwing(attackerNpc, knightBeh, polearmStaff);
                if (evePolearmDmg <= 0 || knight.CurrentHealth != hpBeforeEve - evePolearmDmg || CombatToHitHudOverlay.GetLastAttackSnapshotForTest().HasAttack)
                    issues.Add($"EvePolearmTagLeakOrDamageFailed(dmg={evePolearmDmg}, hpDelta={hpBeforeEve - knight.CurrentHealth}, hudLeaked={CombatToHitHudOverlay.GetLastAttackSnapshotForTest().HasAttack})");
            }
            finally
            {
                if (!prevHudOut)
                    CombatToHitHudOverlay.SetPanelsVisible(false, CombatToHitHudOverlay.IsFormulasVisible);
                CombatToHitHudOverlay.ResetLastAttackForTest();
                UnityEngine.Object.DestroyImmediate(knightGo);
                UnityEngine.Object.DestroyImmediate(attackerNpcGo);
            }
            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[12P.2-Diag] Live custom DamageTags combat matrix failures: [{string.Join(", ", issues)}]");
            CustomSkillTestHarness.Assert(
            ok,
            $"12P.2: Live custom DamageTags combat matrix failed: [{string.Join(", ", issues)}]",
            ref passed, ref total, failures);
        }

        /// <summary>
        /// Tests 12P.3 &amp; 12P.4: Verifies Option A separate weapon vs. armor condition loss on the same
        /// material (<c>WeaponConditionLossMultiplier</c> + <c>ConditionLossMultiplierVsWeaponType</c>) and
        /// live <c>ConditionLossMultiplierVsElement</c> wear under incoming Fire vs. Poison damage effects.
        /// </summary>
        private static void VerifyGranularWeaponAndElementalDurabilityLive(
            PlayerEntity player,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            const string matVolcanicId = "CSF.S12.12P.VolcanicGlass";
            var payload = new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.MATERIAL_ID, matVolcanicId },
                { MaterialDefinitionKeys.DISPLAY_NAME, "12P Volcanic Glass" },
                { MaterialDefinitionKeys.CONDITION_LOSS_MULTIPLIER, 1.0f },
                { MaterialDefinitionKeys.WEAPON_CONDITION_LOSS_MULTIPLIER, 0.8f },
                { MaterialDefinitionKeys.CONDITION_LOSS_MULTIPLIER_VS_WEAPON_TYPE, new Dictionary<string, float>
                    {
                        { CombatDomainKeys.WEAPON_BLUNT, 2.25f },
                        { CombatDomainKeys.WEAPON_SLASHING, 0.75f }
                    }
                },
                { MaterialDefinitionKeys.CONDITION_LOSS_MULTIPLIER_VS_ELEMENT, new Dictionary<string, float>
                    {
                        { CombatDomainKeys.ELEMENT_FIRE, 2.5f },
                        { CombatDomainKeys.ELEMENT_MAGIC, 0.25f }
                    }
                }
            };
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_MATERIAL, payload, out bool regOk);

            DaggerfallUnityItem cuirass = LiveCombatAssertionHelpers.CreateCustomArmor(player.Gender, player.Race, Armor.Cuirass, matVolcanicId);
            DaggerfallUnityItem glassMace = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Mace, matVolcanicId);
            DaggerfallUnityItem glassSword = LiveCombatAssertionHelpers.CreateCustomWeapon(Weapons.Longsword, matVolcanicId);
            DaggerfallUnityItem ironMace = ItemBuilder.CreateWeapon(Weapons.Mace, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem ironSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);

            LiveCombatTestFixtures.UnequipAllPlayerGear(player);
            player.Items.AddItem(cuirass);
            player.ItemEquipTable.EquipItem(cuirass, alwaysEquip: true, playEquipSounds: false);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);

            try
            {
                // 12P.3: Option A physical wear (baseAmount for dmg=100 is 10)
                int c0 = cuirass.currentCondition;
                CustomMaterialItemHooks.ActivePhysicalAttackWeapon = ironMace;
                FormulaHelper.ApplyConditionDamageThroughPhysicalHit(cuirass, player, 100);
                int armorBluntLoss = c0 - cuirass.currentCondition;

                int c1 = cuirass.currentCondition;
                CustomMaterialItemHooks.ActivePhysicalAttackWeapon = ironSword;
                FormulaHelper.ApplyConditionDamageThroughPhysicalHit(cuirass, player, 100);
                int armorSlashLoss = c1 - cuirass.currentCondition;
                CustomMaterialItemHooks.ActivePhysicalAttackWeapon = null;

                int m0 = glassMace.currentCondition;
                FormulaHelper.ApplyConditionDamageThroughPhysicalHit(glassMace, player, 100);
                int wepBluntLoss = m0 - glassMace.currentCondition; // 10 * 0.8 * 2.25 = 18

                int s0 = glassSword.currentCondition;
                FormulaHelper.ApplyConditionDamageThroughPhysicalHit(glassSword, player, 100);
                int wepSlashLoss = s0 - glassSword.currentCondition; // 10 * 0.8 * 0.75 = 6

                // Mathf.RoundToInt(10 * 2.25f) = 22 (round-to-even on 22.5f); Mathf.RoundToInt(10 * 0.75f) = 8
                bool p3Ok = regOk && armorBluntLoss == 22 && armorSlashLoss == 8 && wepBluntLoss == 18 && wepSlashLoss == 6;
                if (!p3Ok)
                    Debug.LogWarning($"[12P.3-Diag] Granular physical wear mismatch: armorBlunt={armorBluntLoss}/22, armorSlash={armorSlashLoss}/8, wepBlunt={wepBluntLoss}/18, wepSlash={wepSlashLoss}/6.");
                CustomSkillTestHarness.Assert(p3Ok, "12P.3: Option A weapon vs. armor ConditionLossMultiplierVsWeaponType failed", ref passed, ref total, failures);

                // 12P.4: Live elemental spell damage tick condition wear (Fire 2.5x vs Poison 0.25x)
                GameObject targetGo = LiveCombatTestFixtures.SpawnEnemyClass(
                    "CSF_S12_12P_SpellTarget", MobileTypes.Knight, 200, new Vector3(0f, 0f, 3f), out _, out EnemyEntity spellTarget);
                var targetEffMgr = targetGo.GetComponent<DaggerfallWorkshop.Game.MagicAndEffects.EntityEffectManager>();
                try
                {
                    spellTarget.Level = 5;
                    LiveCombatAssertionHelpers.ConfigureMagicWeaknessTarget(spellTarget, includeElements: true);
                    DaggerfallUnityItem enemyCuirass = LiveCombatAssertionHelpers.CreateCustomArmor(Genders.Male, Races.Breton, Armor.Cuirass, matVolcanicId);
                    spellTarget.Items.AddItem(enemyCuirass);
                    spellTarget.ItemEquipTable.Clear();
                    spellTarget.ItemEquipTable.EquipItem(enemyCuirass, alwaysEquip: true, playEquipSounds: false);

                    var fireBundleSettings = new DaggerfallWorkshop.Game.MagicAndEffects.EffectBundleSettings
                    {
                        Version = DaggerfallWorkshop.Game.MagicAndEffects.EntityEffectBroker.CurrentSpellVersion,
                        Name = CustomSkillTestConstants.LIVE_TEST_SPELL_NAME,
                        BundleType = DaggerfallWorkshop.Game.MagicAndEffects.BundleTypes.Spell,
                        TargetType = DaggerfallWorkshop.Game.MagicAndEffects.TargetTypes.ByTouch,
                        ElementType = DaggerfallWorkshop.Game.MagicAndEffects.ElementTypes.Fire,
                        Effects = new DaggerfallWorkshop.Game.MagicAndEffects.EffectEntry[]
                        {
                            new DaggerfallWorkshop.Game.MagicAndEffects.EffectEntry(
                                CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH,
                                new DaggerfallWorkshop.Game.MagicAndEffects.EffectSettings
                                {
                                    MagnitudeBaseMin = 40, MagnitudeBaseMax = 40,
                                    MagnitudePlusMin = 0, MagnitudePlusMax = 0, MagnitudePerLevel = 1,
                                    DurationBase = 1, DurationPlus = 0, DurationPerLevel = 1,
                                    ChanceBase = 100, ChancePlus = 0, ChancePerLevel = 1
                                })
                        }
                    };
                    targetEffMgr.ClearSpellBundles();
                    targetEffMgr.AssignBundle(
                        new DaggerfallWorkshop.Game.MagicAndEffects.EntityEffectBundle(fireBundleSettings, player.EntityBehaviour),
                        DaggerfallWorkshop.Game.MagicAndEffects.AssignBundleFlags.BypassSavingThrows);
                    var fireEffect = FindLastSpellLiveEffect(targetEffMgr);

                    int beforeFireCond = enemyCuirass.currentCondition;
                    CustomMaterialMagicHooks.OnSavingThrowSpellEffect(fireEffect, spellTarget);
                    int fireCondLoss = beforeFireCond - enemyCuirass.currentCondition; // baseWear=4 * 2.5 = 10

                    var magicBundleSettings = fireBundleSettings;
                    magicBundleSettings.ElementType = DaggerfallWorkshop.Game.MagicAndEffects.ElementTypes.Magic;
                    magicBundleSettings.Effects[0].Settings.MagnitudeBaseMin = 80;
                    magicBundleSettings.Effects[0].Settings.MagnitudeBaseMax = 80;
                    targetEffMgr.ClearSpellBundles();
                    targetEffMgr.AssignBundle(
                        new DaggerfallWorkshop.Game.MagicAndEffects.EntityEffectBundle(magicBundleSettings, player.EntityBehaviour),
                        DaggerfallWorkshop.Game.MagicAndEffects.AssignBundleFlags.BypassSavingThrows);
                    var poisonEffect = FindLastSpellLiveEffect(targetEffMgr);

                    int beforePoisonCond = enemyCuirass.currentCondition;
                    CustomMaterialMagicHooks.OnSavingThrowSpellEffect(poisonEffect, spellTarget);
                    int poisonCondLoss = beforePoisonCond - enemyCuirass.currentCondition; // baseWear=8 * 0.25 = 2

                    bool p4Ok = fireCondLoss == 10 && poisonCondLoss == 2;
                    if (!p4Ok)
                        Debug.LogWarning($"[12P.4-Diag] Elemental condition wear mismatch: fireLoss={fireCondLoss}/10, poisonLoss={poisonCondLoss}/2.");
                    CustomSkillTestHarness.Assert(p4Ok, "12P.4: Live elemental ConditionLossMultiplierVsElement wear failed", ref passed, ref total, failures);
                }
                finally
                {
                    targetEffMgr?.ClearSpellBundles();
                    UnityEngine.Object.DestroyImmediate(targetGo);
                }
            }
            finally
            {
                CustomMaterialItemHooks.ActivePhysicalAttackWeapon = null;
                LiveCombatTestFixtures.UnequipAllPlayerGear(player);
                player.Items.RemoveItem(cuirass);
                CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
                CustomMaterialRegistry.UnregisterMaterial(matVolcanicId);
            }
        }

        private static DaggerfallWorkshop.Game.MagicAndEffects.IEntityEffect FindLastSpellLiveEffect(
            DaggerfallWorkshop.Game.MagicAndEffects.EntityEffectManager effMgr)
        {
            DaggerfallWorkshop.Game.MagicAndEffects.LiveEffectBundle[] bundles = effMgr?.EffectBundles;
            if (bundles == null)
                return null;

            for (int i = bundles.Length - 1; i >= 0; i--)
            {
                if (bundles[i].bundleType == DaggerfallWorkshop.Game.MagicAndEffects.BundleTypes.Spell &&
                    string.Equals(bundles[i].name, CustomSkillTestConstants.LIVE_TEST_SPELL_NAME, StringComparison.Ordinal) &&
                    bundles[i].liveEffects != null && bundles[i].liveEffects.Count > 0)
                {
                    return bundles[i].liveEffects[0];
                }
            }
            return null;
        }
    }
}
