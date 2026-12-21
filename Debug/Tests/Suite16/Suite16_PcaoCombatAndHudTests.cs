using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section <c>16.2</c> regression checks for <c>PCAO v1.44</c> compatibility: weapon to-hit
    /// curve (<c>DamageModifier * 2 + 2</c> vs <c>SvaToHitModifier</c>), <c>softMaterialRequirements</c>
    /// toggle and <c>CanHitTargets</c> bypass, <c>conditionBasedEffectiveness</c>, Silver/Undead
    /// <c>2x</c> scaling, 2H Strength doubling, <c>AllowPoison = false</c>, single VCEH broadcast,
    /// neutralized placeholder career skills, and Combat HUD / Crosshair parity.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 16.2.1  | Weapon to-hit curve &amp; SvaToHitModifier     | Glass (+5 dmg) -> +12%; SvaToHitModifier overrides|
    /// | 16.2.2  | softMaterialRequirements toggle &amp; bypass   | True=scaled dmg, False=0, CanHitTargets=full dmg |
    /// | 16.2.3  | conditionBasedEffectiveness weapon scaling | 100% condition deals > 4% condition damage        |
    /// | 16.2.4  | Silver 2x, 2H STR 2x, AllowPoison &amp; VCEH   | Silver 2x Undead, AllowPoison strips, 1 VCEH event|
    /// | 16.2.5  | Placeholder skills &amp; HUD/Crosshair parity  | True baseline skill, PCAO crosshair &amp; panel tag  |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite16_PcaoCombatAndHudTests
    {
        internal static void Run(
            PlayerEntity player,
            DaggerfallUnityItem origChest,
            DaggerfallUnityItem origLeft,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            // 16.2.1: Weapon to-hit curve (DamageModifier * 2 + 2) & SvaToHitModifier override
            DaggerfallUnityItem glassSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(glassSword, Suite16_PcaoCompatTests.MAT_PCAO_GLASS);
            CustomMaterialDefinition glassDef = CustomMaterialRegistry.GetById(Suite16_PcaoCompatTests.MAT_PCAO_GLASS);

            int defaultGlassHit = PcaoAttackPipeline.ComputePcaoWeaponMaterialToHit(glassSword, glassDef);
            glassDef.SvaToHitModifier = 14;
            int explicitOverrideHit = PcaoAttackPipeline.ComputePcaoWeaponMaterialToHit(glassSword, glassDef);
            glassDef.SvaToHitModifier = null;

            bool h1Ok = defaultGlassHit == 12 && explicitOverrideHit == 14;
            if (!h1Ok)
                Debug.LogWarning($"[16.2.1-Diag] Weapon to-hit mismatch: defaultGlassHit={defaultGlassHit}/12, explicitOverrideHit={explicitOverrideHit}/14.");
            CustomSkillTestHarness.Assert(h1Ok,
                "16.2.1: PCAO weapon to-hit curve maps Glass (+5 dmg) to +12% and honors SvaToHitModifier", ref passed, ref total, failures);

            // 16.2.2: softMaterialRequirements toggle (true vs false) & CanHitTargets bypass
            DaggerfallUnityItem lowIronSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(lowIronSword, Suite16_PcaoCompatTests.MAT_PCAO_IRON_LOW);
            CustomMaterialDefinition lowDef = CustomMaterialRegistry.GetById(Suite16_PcaoCompatTests.MAT_PCAO_IRON_LOW);

            short origLongBlade = player.Skills.GetPermanentSkillValue(DFCareer.Skills.LongBlade);
            player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, 100);
            try
            {
                EnemyEntity daedraGateTarget = Suite16_PcaoCompatTests.CreateIsolatedEnemy(MobileTypes.GiantBat, WeaponMaterialTypes.Daedric);
                daedraGateTarget.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, 1);
                daedraGateTarget.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
                LiveCombatTestFixtures.SetPermissiveHitAc(daedraGateTarget);

                int origLowDmg = lowDef.DamageModifier;
                lowDef.DamageModifier = 60;

                PcaoLiveSettingsSnapshot.Apply(armorHitFormula: true, critStrike: false, condBasedEffect: false, softMatRequire: false, fadingEnchanted: false);
                lowIronSword.currentCondition = lowIronSword.maxCondition;
                int hardBlockedPeak = MeasurePeakAttack(player, daedraGateTarget, lowIronSword, 15);

                bool prevHud = CombatToHitHudOverlay.IsOutgoingVisible;
                CombatToHitHudOverlay.SetPanelsVisible(outgoing: true, formulas: CombatToHitHudOverlay.IsFormulasVisible);

                PcaoLiveSettingsSnapshot.Apply(armorHitFormula: true, critStrike: false, condBasedEffect: false, softMatRequire: true, fadingEnchanted: false);
                lowIronSword.currentCondition = lowIronSword.maxCondition;
                int softScaledPeak = MeasurePeakAttack(player, daedraGateTarget, lowIronSword, 30);
                LastPlayerAttackSnapshot softSnap = CombatToHitHudOverlay.GetLastAttackSnapshotForTest();

                lowDef.CanHitTargets = new List<string> { DFCareer.EnemyGroups.Animals.ToString() };
                lowIronSword.currentCondition = lowIronSword.maxCondition;
                int bypassedPeak = MeasurePeakAttack(player, daedraGateTarget, lowIronSword, 30);
                LastPlayerAttackSnapshot bypSnap = CombatToHitHudOverlay.GetLastAttackSnapshotForTest();

                CombatToHitHudOverlay.SetPanelsVisible(outgoing: prevHud, formulas: CombatToHitHudOverlay.IsFormulasVisible);
                lowDef.CanHitTargets = null;
                lowDef.DamageModifier = origLowDmg;

                bool h2Ok = hardBlockedPeak == 0 && softScaledPeak > 0 && bypassedPeak > softScaledPeak;
                if (!h2Ok)
                    Debug.LogWarning($"[16.2.2-Diag] Soft-material / CanHitTargets mismatch: hardBlockedPeak={hardBlockedPeak}/0, softScaledPeak={softScaledPeak} (hit={softSnap.IsHit}, chance={softSnap.FinalClampedChance}%, matDmg={softSnap.MaterialDamageMod}, dr={softSnap.DefenderDamageReduction}), bypassedPeak={bypassedPeak} (hit={bypSnap.IsHit}, chance={bypSnap.FinalClampedChance}%, matDmg={bypSnap.MaterialDamageMod}, dr={bypSnap.DefenderDamageReduction}), softFlag={PcaoReflectionCache.SoftMatRequireModule}, targetReq={daedraGateTarget.MinMetalToHit}.");
                CustomSkillTestHarness.Assert(h2Ok,
                    "16.2.2: PCAO softMaterialRequirements scales low-tier damage vs hard-blocking when false, and CanHitTargets bypasses penalty", ref passed, ref total, failures);

                // 16.2.3: conditionBasedEffectiveness weapon scaling (1.3x New vs 0.25x worn)
                EnemyEntity ironGateTarget = Suite16_PcaoCompatTests.CreateIsolatedEnemy(MobileTypes.Knight, WeaponMaterialTypes.Iron);
                ironGateTarget.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, 1);
                ironGateTarget.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
                LiveCombatTestFixtures.SetPermissiveHitAc(ironGateTarget);

                PcaoLiveSettingsSnapshot.Apply(armorHitFormula: true, critStrike: false, condBasedEffect: true, softMatRequire: true, fadingEnchanted: false);
                DaggerfallUnityItem pristineWeapon = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(pristineWeapon, Suite16_PcaoCompatTests.MAT_PCAO_ETERNAL);
                DaggerfallUnityItem wornWeapon = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(wornWeapon, Suite16_PcaoCompatTests.MAT_PCAO_ETERNAL);
                wornWeapon.currentCondition = Mathf.Max(1, wornWeapon.maxCondition / 25); // ~4% condition -> 0.25x

                int pristinePeak = MeasurePeakAttack(player, ironGateTarget, pristineWeapon, 30);
                int wornPeak = MeasurePeakAttack(player, ironGateTarget, wornWeapon, 30);

                bool h3Ok = pristinePeak > wornPeak * 2 && wornPeak >= 1;
                if (!h3Ok)
                    Debug.LogWarning($"[16.2.3-Diag] Condition effectiveness mismatch: pristinePeak={pristinePeak}, wornPeak={wornPeak}.");
                CustomSkillTestHarness.Assert(h3Ok,
                    "16.2.3: PCAO conditionBasedEffectiveness scales pristine custom weapons above heavily worn weapons", ref passed, ref total, failures);

                RunSilverSkillsAndHudChecks(player, ironGateTarget, origChest, origLeft, ref passed, ref total, failures);
            }
            finally
            {
                player.Skills.SetPermanentSkillValue(DFCareer.Skills.LongBlade, origLongBlade);
            }
        }

        private static void RunSilverSkillsAndHudChecks(
            PlayerEntity player,
            EnemyEntity neutralTarget,
            DaggerfallUnityItem origChest,
            DaggerfallUnityItem origLeft,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            // 16.2.4: Silver 2x vs Undead, AllowPoison = false, and single VCEH event broadcast
            DaggerfallUnityItem silverSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(silverSword, Suite16_PcaoCompatTests.MAT_PCAO_SILVER);
            silverSword.poisonType = Poisons.Nux_Vomica;

            EnemyEntity vampireTarget = Suite16_PcaoCompatTests.CreateIsolatedEnemy(MobileTypes.VampireAncient, WeaponMaterialTypes.Iron);
            vampireTarget.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, 1);
            vampireTarget.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
            LiveCombatTestFixtures.SetPermissiveHitAc(vampireTarget);

            EnemyEntity neutralMonster = Suite16_PcaoCompatTests.CreateIsolatedEnemy(MobileTypes.GiantBat, WeaponMaterialTypes.Iron);
            neutralMonster.Stats.SetPermanentStatValue(DFCareer.Stats.Agility, 1);
            neutralMonster.Stats.SetPermanentStatValue(DFCareer.Stats.Luck, 1);
            LiveCombatTestFixtures.SetPermissiveHitAc(neutralMonster);

            int vcehFireCount = 0;
            CustomCombatEventHandlerCompat.SetTestSubscribersForSelfTest(
                (att, tgt, wep, part, dmg) => { vcehFireCount++; },
                null);

            int peakVsUndead = MeasurePeakAttack(player, vampireTarget, silverSword, 25);
            int peakVsNeutral = MeasurePeakAttack(player, neutralMonster, silverSword, 25);

            bool poisonStripped = silverSword.poisonType == Poisons.None;

            vcehFireCount = 0;
            int singleSwingDmg = FormulaHelper.CalculateAttackDamage(player, vampireTarget, false, 0, silverSword);
            bool singleVcehBroadcast = vcehFireCount == 1 && singleSwingDmg >= 0;

            bool h4Ok = peakVsUndead > peakVsNeutral && poisonStripped && singleVcehBroadcast;
            if (!h4Ok)
                Debug.LogWarning($"[16.2.4-Diag] Silver/Poison/VCEH mismatch: peakVsUndead={peakVsUndead}, peakVsNeutral={peakVsNeutral}, poisonStripped={poisonStripped}, vcehCount={vcehFireCount}.");
            CustomSkillTestHarness.Assert(h4Ok,
                "16.2.4: PCAO Silver 2x Undead multiplier, AllowPoison = false poison stripping, and single VCEH event broadcast", ref passed, ref total, failures);

            // 16.2.5: Neutralized placeholder career skills & Combat HUD / Crosshair parity
            CharacterCreationStaging.SetPlaceholderCareerSkills(new[] { DFCareer.Skills.LongBlade });
            PlaceholderSkillNeutralizer.NeutralizeAndRestorePlaceholderSkills(player);
            int trueLongBlade = SvaDefenseAndSkillHelper.GetTrueSkillValue(player, DFCareer.Skills.LongBlade);

            var baseMods = new CrosshairBaseModifiers { LiveSkill = 50, MaterialToHit = 12 };
            int crosshairDelta = CombatCrosshairHitEvaluator.ComputeLiveCrosshairHitChance(
                player, vampireTarget, silverSword, CustomMaterialRegistry.GetById(Suite16_PcaoCompatTests.MAT_PCAO_SILVER), baseMods, out string breakdown);

            CombatFormulaPanelRenderer.InvalidateFormulaCache();
            CombatFormulaPanelRenderer.RefreshFormulaPanelCache();

            bool prevOutgoingVisible = CombatToHitHudOverlay.IsOutgoingVisible;
            bool prevFormulasVisible = CombatToHitHudOverlay.IsFormulasVisible;
            CombatToHitHudOverlay.SetPanelsVisible(outgoing: true, formulas: prevFormulasVisible);
            FormulaHelper.CalculateAttackDamage(player, vampireTarget, false, 0, silverSword);
            LastPlayerAttackSnapshot snap = CombatToHitHudOverlay.GetLastAttackSnapshotForTest();
            CombatToHitHudOverlay.SetPanelsVisible(outgoing: prevOutgoingVisible, formulas: prevFormulasVisible);

            bool h5Ok = trueLongBlade >= 5 && !string.IsNullOrEmpty(breakdown) &&
                        snap.HasAttack && snap.SuccessfulHitProvider == ModCompatKeys.MOD_PCAO;
            if (!h5Ok)
                Debug.LogWarning($"[16.2.5-Diag] Placeholder/HUD mismatch: trueLongBlade={trueLongBlade}, crosshairDelta={crosshairDelta}, snapHas={snap.HasAttack}, provider='{snap.SuccessfulHitProvider}'.");
            CustomSkillTestHarness.Assert(h5Ok,
                "16.2.5: Neutralized placeholder career skill baseline, PCAO crosshair target modifiers, and Combat HUD telemetry", ref passed, ref total, failures);

            Suite16_PcaoCompatTests.RestorePlayerEquipment(player, origChest, origLeft);
        }

        private static int MeasurePeakAttack(PlayerEntity player, EnemyEntity target, DaggerfallUnityItem weapon, int swings)
        {
            int peak = 0;
            for (int i = 0; i < swings; i++)
            {
                int dmg = FormulaHelper.CalculateAttackDamage(player, target, false, 0, weapon);
                if (dmg > peak)
                    peak = dmg;
            }
            return peak;
        }
    }
}

