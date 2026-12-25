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
    /// Section <c>16.1</c> regression checks for <c>PCAO v1.44</c> compatibility: fast-path
    /// involvement gate, <c>ToHitAndDamageMods</c> adaptation, <c>1..10</c> armor/shield tier
    /// mapping, <c>PlayerEntity.ArmorValues</c> non-double-dipping, under-armor shield comparison,
    /// percentage mitigation + CSF flat DR/multipliers, and <c>ConditionLossMultiplier</c> /
    /// <c>fadingEnchantedItems</c> durability wear.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 16.1.1  | Involvement gate &amp; ToHitAndDamageMods adapt| Vanilla fast-paths; custom routes &amp; adapts tuple |
    /// | 16.1.2  | Armor/Shield 1..10 tiers &amp; AC non-double-dip| Glass Armor=9, Shield=10; player AC unchanged    |
    /// | 16.1.3  | CompareShieldToUnderArmor tier comparison  | Tier 10 shield beats Tier 5 armor; Leather yields|
    /// | 16.1.4  | % Mitigation + CSF FlatDR &amp; TypeMultiplier | Applies PCAO % DR + FlatDR + Slashing 0.5x mult  |
    /// | 16.1.5  | ConditionLossMultiplier &amp; fadingEnchanted  | 0.0x=0 loss, 3.0x=wears &amp; destroys enchanted item|
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite16_PcaoArmorAndShieldTests
    {
        internal static void Run(
            PlayerEntity player,
            DaggerfallUnityItem origChest,
            DaggerfallUnityItem origLeft,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            // 16.1.1: Involvement gate, override wiring & ToHitAndDamageMods adaptation
            CharacterCreationStaging.SetPlaceholderCareerSkills(null);
            DaggerfallUnityItem vanillaSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem glassSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(glassSword, Suite16_PcaoCompatTests.MAT_PCAO_GLASS);

            EnemyEntity dummyEnemy = Suite16_PcaoCompatTests.CreateIsolatedEnemy(MobileTypes.SkeletalWarrior, WeaponMaterialTypes.Iron);
            bool fastPathVanilla = !PcaoCompatBridge.HasCustomInvolvement(player, dummyEnemy, vanillaSword);
            bool routesCustom = PcaoCompatBridge.HasCustomInvolvement(player, dummyEnemy, glassSword);
            PcaoCompatBridge.ReverifyWrappers();
            CustomMaterialFormulaHooks.ReverifyOverrides();
            var profProbe = FormulaHelper.CalculateProficiencyModifiers(player, glassSword);
            var racialProbe = FormulaHelper.CalculateRacialModifiers(player, glassSword, player);
            bool s1Ok = fastPathVanilla && routesCustom && CustomMaterialFormulaHooks.AreOverridesInstalled &&
                        profProbe.toHitMod >= 0 && racialProbe.toHitMod >= 0;
            if (!s1Ok)
                Debug.LogWarning($"[16.1.1-Diag] Routing/hooks mismatch: fastPathVanilla={fastPathVanilla}, routesCustom={routesCustom}, overrides={CustomMaterialFormulaHooks.AreOverridesInstalled}, profHit={profProbe.toHitMod}, racialHit={racialProbe.toHitMod}.");
            CustomSkillTestHarness.Assert(s1Ok,
                "16.1.1: PCAO fast-path involvement gate, FormulaHelper override wiring, and ToHitAndDamageMods adaptation", ref passed, ref total, failures);

            // 16.1.2: 1..10 Armor/Shield Tier Mapping & Player ArmorValues non-double-dip
            DaggerfallUnityItem glassCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(glassCuirass, Suite16_PcaoCompatTests.MAT_PCAO_GLASS);
            DaggerfallUnityItem glassShield = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Tower_Shield, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(glassShield, Suite16_PcaoCompatTests.MAT_PCAO_GLASS);

            int armorTier = PcaoDefenseAndArmorHelper.ResolvePcaoArmorTier(glassCuirass);
            int shieldTier = PcaoDefenseAndArmorHelper.ResolvePcaoArmorTier(glassShield);

            sbyte chestAcBefore = player.ArmorValues[(int)BodyParts.Chest];
            player.ItemEquipTable.EquipItem(glassCuirass, alwaysEquip: true);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(player);
            sbyte chestAcWithPcao = player.ArmorValues[(int)BodyParts.Chest];

            PcaoLiveSettingsSnapshot.Apply(armorHitFormula: false, critStrike: false, condBasedEffect: false, softMatRequire: false, fadingEnchanted: false);
            player.ItemEquipTable.UnequipItem(glassCuirass);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(player);
            player.ItemEquipTable.EquipItem(glassCuirass, alwaysEquip: true);
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(player);
            sbyte chestAcWithoutPcao = player.ArmorValues[(int)BodyParts.Chest];
            PcaoLiveSettingsSnapshot.Apply(armorHitFormula: true, critStrike: true, condBasedEffect: true, softMatRequire: true, fadingEnchanted: true);

            bool s2Ok = armorTier == 9 && shieldTier == 10 && chestAcWithPcao == chestAcBefore && chestAcWithoutPcao < chestAcBefore;
            if (!s2Ok)
                Debug.LogWarning($"[16.1.2-Diag] Tier/AC mismatch: armorTier={armorTier}/9, shieldTier={shieldTier}/10, chestBefore={chestAcBefore}, chestWithPcao={chestAcWithPcao}, chestWithoutPcao={chestAcWithoutPcao}.");
            CustomSkillTestHarness.Assert(s2Ok,
                "16.1.2: Custom Glass armor (tier 9) & shield (tier 10) mapping and PlayerEntity.ArmorValues non-double-dip", ref passed, ref total, failures);

            // 16.1.3: CompareShieldToUnderArmor
            DaggerfallUnityItem steelCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Steel);
            DaggerfallUnityItem leatherShield = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Buckler, ArmorMaterialTypes.Leather);
            player.ItemEquipTable.EquipItem(steelCuirass, alwaysEquip: true);
            player.ItemEquipTable.EquipItem(glassShield, alwaysEquip: true);
            bool strongShieldWins = PcaoDefenseAndArmorHelper.CompareShieldToUnderArmor(player, glassShield, (int)BodyParts.Chest, 0f);

            player.ItemEquipTable.EquipItem(glassCuirass, alwaysEquip: true);
            player.ItemEquipTable.EquipItem(leatherShield, alwaysEquip: true);
            bool weakShieldYields = !PcaoDefenseAndArmorHelper.CompareShieldToUnderArmor(player, leatherShield, (int)BodyParts.Chest, 0f);

            bool s3Ok = strongShieldWins && weakShieldYields;
            if (!s3Ok)
                Debug.LogWarning($"[16.1.3-Diag] CompareShieldToUnderArmor mismatch: strongShieldWins={strongShieldWins}, weakShieldYields={weakShieldYields}.");
            CustomSkillTestHarness.Assert(s3Ok,
                "16.1.3: CompareShieldToUnderArmor lets Tier 10 custom shield block over Steel and yields Tier 1 Leather shield to Tier 9 Plate", ref passed, ref total, failures);

            RunMitigationAndDurabilityChecks(player, origChest, origLeft, ref passed, ref total, failures);
        }
        private static void RunMitigationAndDurabilityChecks(
            PlayerEntity player,
            DaggerfallUnityItem origChest,
            DaggerfallUnityItem origLeft,
            ref int passed,
            ref int total,
            List<string> failures)
        {
            // 16.1.4: Percentage mitigation + CSF FlatDamageReduction & DamageMultiplierVsWeaponType
            DaggerfallUnityItem wardCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(wardCuirass, Suite16_PcaoCompatTests.MAT_PCAO_WARD_PLATE);
            DaggerfallUnityItem curLeft = player.ItemEquipTable.GetItem(EquipSlots.LeftHand);
            if (curLeft != null)
                player.ItemEquipTable.UnequipItem(curLeft);
            player.ItemEquipTable.EquipItem(wardCuirass, alwaysEquip: true);

            EnemyEntity attacker = Suite16_PcaoCompatTests.CreateIsolatedEnemy(MobileTypes.Knight, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem slashSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem bluntMace = ItemBuilder.CreateWeapon(Weapons.Mace, WeaponMaterialTypes.Iron);

            var slashMitInput = new PcaoDefenseAndArmorHelper.PcaoMitigationInput
            {
                Attacker = attacker,
                Target = player,
                Weapon = slashSword,
                StruckBodyPart = (int)BodyParts.Chest,
                Damage = 100
            };
            var bluntMitInput = new PcaoDefenseAndArmorHelper.PcaoMitigationInput
            {
                Attacker = attacker,
                Target = player,
                Weapon = bluntMace,
                StruckBodyPart = (int)BodyParts.Chest,
                Damage = 100,
                IsBluntWeapon = true
            };
            int postSlash = PcaoDefenseAndArmorHelper.ApplyArmorAndCustomMitigation(in slashMitInput);
            int postBlunt = PcaoDefenseAndArmorHelper.ApplyArmorAndCustomMitigation(in bluntMitInput);

            // Tier 9 Slashing (42% * 0.85 cond - 3 FlatDR = 33) * 0.5x Slashing mult = 16; Tier 9 Blunt (48% * 0.85 cond - 3 FlatDR = 38)
            bool s4Ok = postSlash < postBlunt && postSlash <= 25 && postBlunt >= 35;
            if (!s4Ok)
                Debug.LogWarning($"[16.1.4-Diag] Mitigation composition mismatch: postSlash={postSlash} (expected <=25), postBlunt={postBlunt} (expected >=35).");
            CustomSkillTestHarness.Assert(s4Ok,
                "16.1.4: PCAO percentage mitigation composes with CSF FlatDamageReduction and DamageMultiplierVsWeaponType", ref passed, ref total, failures);

            // 16.1.5: ConditionLossMultiplier (0.0x vs 3.0x) & fadingEnchantedItems destruction
            DaggerfallUnityItem eternalSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(eternalSword, Suite16_PcaoCompatTests.MAT_PCAO_ETERNAL);
            DaggerfallUnityItem brittleSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(brittleSword, Suite16_PcaoCompatTests.MAT_PCAO_BRITTLE);
            int eternalBefore = eternalSword.currentCondition;
            int brittleBefore = brittleSword.currentCondition;

            for (int i = 0; i < 8; i++)
            {
                PcaoDefenseAndArmorHelper.ApplyEquipmentWear(player, attacker, 40, eternalSword, (int)BodyParts.Chest, shieldBlocked: false);
                PcaoDefenseAndArmorHelper.ApplyEquipmentWear(player, attacker, 40, brittleSword, (int)BodyParts.Chest, shieldBlocked: false);
            }

            // Test fadingEnchantedItems condition depletion when enchanted player weapon reaches 0 condition
            DaggerfallUnityItem enchantedBrittle = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(enchantedBrittle, Suite16_PcaoCompatTests.MAT_PCAO_BRITTLE);
            enchantedBrittle.legacyMagic = new DaggerfallConnect.FallExe.DaggerfallEnchantment[]
            {
                new DaggerfallConnect.FallExe.DaggerfallEnchantment { type = DaggerfallConnect.FallExe.EnchantmentTypes.ExtraSpellPts, param = 0 }
            };
            enchantedBrittle.currentCondition = 1;
            player.Items.AddItem(enchantedBrittle);
            PcaoDefenseAndArmorHelper.ApplyEquipmentWear(player, attacker, 50, enchantedBrittle, (int)BodyParts.Chest, shieldBlocked: false);
            bool brokenAfterWear = enchantedBrittle.currentCondition == 0;
            if (player.Items.Contains(enchantedBrittle))
                player.Items.RemoveItem(enchantedBrittle);

            bool s5Ok = eternalSword.currentCondition == eternalBefore && brittleSword.currentCondition < brittleBefore && brokenAfterWear;
            if (!s5Ok)
                Debug.LogWarning($"[16.1.5-Diag] Durability/fading mismatch: eternal={eternalSword.currentCondition}/{eternalBefore}, brittle={brittleSword.currentCondition}/{brittleBefore}, enchCond={enchantedBrittle.currentCondition}, isEnch={enchantedBrittle.IsEnchanted}, fadeFlag={PcaoReflectionCache.FadingEnchantedItemsModule}.");
            CustomSkillTestHarness.Assert(s5Ok,
                "16.1.5: PCAO equipment wear scales by ConditionLossMultiplier (0.0x vs 3.0x) and honors fadingEnchantedItems", ref passed, ref total, failures);
            Suite16_PcaoCompatTests.RestorePlayerEquipment(player, origChest, origLeft);
        }
    }
}
