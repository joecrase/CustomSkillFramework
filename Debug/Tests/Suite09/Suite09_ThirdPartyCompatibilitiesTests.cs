using System;
using System.Collections.Generic;

namespace CustomSkillFramework
{
    /// <summary>
    /// Runs Suite 09, which tests compatibility bridges with third-party Daggerfall Unity mods:
    /// Penwick Papers (Governing Attributes), Roleplay Realism (guild training caps),
    /// Viewable Skill Progress (ready-to-level notifications), Training Service Overhaul,
    /// Skill Books, and Unofficial Create Custom Items (UCC Shop shelves).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each compatibility bridge is tested both when its third-party mod is installed and when
    /// it is absent (verifying clean fallback behavior), and all temporary skills, materials,
    /// and caches are cleaned up in <c>finally</c>.
    /// </para>
    /// <para>
    /// Test Matrix Overview:
    /// </para>
    /// <code>
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | Section | What Is Tested                                     | Where to Find It                       |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 9A      | Finding enabled mods by GUID/name and safely       | Suite09_ModHelperAndPenwickTests.cs    |
    /// |         | reading null mod settings                          |                                        |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 9B      | Scaling skill practice tallies with Penwick Papers | Suite09_ModHelperAndPenwickTests.cs    |
    /// |         | Governing Attributes (or falling back cleanly)     |                                        |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 9C-9E   | Supporting Roleplay Realism training caps, VSP     | Suite09_GuildAndUiCompatTests.cs       |
    /// |         | level-up alerts, and Training Service Overhaul     |                                        |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 9F-9G   | Supporting Skill Books loot replacement and UCC    | Suite09_BooksAndShopCompatTests.cs     |
    /// |         | Shop custom material shelves                       |                                        |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 9H      | Forwarding Vanilla Combat Event Handler callbacks  | Suite09_CombatEventHandlerCompatTests  |
    /// |         | (OnAttackDamageCalculated & OnSavingThrow)         | .cs                                    |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 9I      | Tome of Battle (TOB) custom material power attacks,| Suite09_TomeOfBattleCompatTests.cs     |
    /// |         | missile/spell OnMissileImpact & dual-wield visuals |                                        |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 9J      | Weapon Widget (FPSWeaponClone) custom atlas tint,  | Suite09_WeaponWidgetCompatTests.cs     |
    /// |         | Crossbow/Spear tinting & ItemKnuckles exclusion    |                                        |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 9K      | Tome of Battle Addendum (TOBA) Crossbow/Spear/Cesti| Suite09_TomeOfBattleAddendumCompatTests|
    /// |         | toggles, tag classification & custom material math | .cs                                    |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// | 9P      | Configurable Armor Progression (CAP) 1300..1306,   | Suite09_CapCompatTests.cs &            |
    /// |         | vanilla variant injection, dye isolation & enchants| Suite09_CapVariantAndEnchantmentTests  |
    /// +---------+----------------------------------------------------+----------------------------------------+
    /// </code>

    /// </remarks>

    /// <seealso cref="Suite09_ModHelperAndPenwickTests"/>
    /// <seealso cref="Suite09_GuildAndUiCompatTests"/>
    /// <seealso cref="Suite09_BooksAndShopCompatTests"/>
    internal static class Suite09_ThirdPartyCompatibilitiesTests
    {
        /// <summary>
        /// Executes all Suite 09 sections (9A through 9G) sequentially and cleans up test artifacts.
        /// </summary>
        /// <returns>
        /// A <see cref="SuiteOutcome"/> containing total checks executed, passed count, and failure descriptions.
        /// </returns>
        internal static SuiteOutcome Run()
        {
            int passed = 0;
            int total = 0;
            var failures = new List<string>();
            CleanupAllSuite09Artifacts();

            try
            {
                CustomSkillFrameworkMod.LogTrace("[Suite09] Starting Third-Party Mod Compatibilities exhaustive tests...");

                // Sections 9A-9B: ModCompatHelper lookups & Penwick Papers Governing Attributes bridge
                Suite09_ModHelperAndPenwickTests.Run(ref passed, ref total, failures);

                // Sections 9C-9E: Roleplay Realism, Viewable Skill Progress, and Training Service Overhaul bridges
                Suite09_GuildAndUiCompatTests.Run(ref passed, ref total, failures);

                // Sections 9F-9G: Skill Books loot/hash bridge and UCC Shop custom material shelves
                Suite09_BooksAndShopCompatTests.Run(ref passed, ref total, failures);

                // Section 9H: Vanilla Combat Event Handler (VCEH) attack & saving-throw event forwarding
                Suite09_CombatEventHandlerCompatTests.Run(ref passed, ref total, failures);

                // Section 9I: Tome of Battle (TOB) custom material power attack, missile/spell & dual-wield bridges
                Suite09_TomeOfBattleCompatTests.Run(ref passed, ref total, failures);

                // Section 9J: Weapon Widget (FPSWeaponClone) custom atlas tinting & ItemKnuckles exclusion
                Suite09_WeaponWidgetCompatTests.Run(ref passed, ref total, failures);

                // Section 9K: Tome of Battle Addendum (TOBA) custom weapons, tag matching & material math
                Suite09_TomeOfBattleAddendumCompatTests.Run(ref passed, ref total, failures);

                // Section 9L: Notice Boards EliteFoe pre-armor damage multiplier & Incoming HUD attribution
                Suite09_NoticeBoardsCompatTests.Run(ref passed, ref total, failures);

                // Section 9M: MightyMagick EquipmentPenalty tiers, SavingThrow TotalResistance blending,
                // SpellAbsorb equipped effects & placeholder magic-skill migration
                Suite09_MightyMagickCompatTests.Run(ref passed, ref total, failures);

                // Section 9N: SphincterVision Battle of Wills standalone & Hybrid (BoW + MightyMagick)
                Suite09_BattleOfWillsCompatTests.Run(ref passed, ref total, failures);

                // Section 9O: Daggerfall Enemy Expansion (DEX) 35 monsters & 15 custom enemy classes
                Suite09_DaggerfallEnemyExpansionCompatTests.Run(ref passed, ref total, failures);

                // Section 9P: Configurable Armor Progression (CAP / VanillaArmorReplacer) & community add-ons
                Suite09_CapCompatTests.Run(ref passed, ref total, failures);

                CustomSkillFrameworkMod.LogTrace($"[Suite09] Completed ({passed}/{total} checks passed).");




            }
            catch (Exception ex)
            {
                CustomSkillTestHarness.RecordException("Suite09", ex, ref total, failures);
            }
            finally
            {
                CleanupAllSuite09Artifacts();
            }

            return new SuiteOutcome
            {
                Name = "9. Third-Party Mod Compatibilities",
                Passed = passed,
                Total = total,
                Failures = failures
            };
        }

        /// <summary>
        /// Unregisters temporary test skills and resets compatibility overrides, HUD crosshair state,
        /// combat attribution state, and VSP ready-notification state.
        /// </summary>
        internal static void CleanupAllSuite09Artifacts()
        {
            CustomTomeOfBattleCompat.EndTestSuiteIsolation();
            CustomTomeOfBattleCompat.ClearSelfTestOverrides();
            CustomWeaponWidgetCompat.ClearSelfTestOverrides();
            CustomTomeOfBattleAddendumCompat.ClearSelfTestOverrides();
            NoticeBoardsCompat.ClearSelfTestOverrides();
            MightyMagickCompat.ClearSelfTestOverrides();
            BattleOfWillsCompat.ClearSelfTestOverrides();
            DaggerfallEnemyExpansionCompat.ClearSelfTestOverrides();
            CombatToHitHudOverlay.ResetCrosshairTargetForTest();
            CombatToHitHudOverlay.ResetLastAttackForTest();
            CombatAttributionTracker.Clear();
            CustomSkillTestHarness.CleanupTestArtifacts();
            SkillEventTriggerSystem.UnregisterAllTriggersForSkill(CustomSkillTestConstants.TEST_MAGIC_BOOK_SKILL);
            CustomSkillRegistry.Unregister(CustomSkillTestConstants.TEST_MAGIC_BOOK_SKILL);
            CustomCharacterSheetVspCompat.ResetCustomReadyNotifications();
        }
    }
}
