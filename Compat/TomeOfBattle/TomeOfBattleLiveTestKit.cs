using DaggerfallConnect;
using DaggerfallConnect.FallExe;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Registers high-visibility QA custom materials and spawns a Tome of Battle test loadout
    /// (2H Warhammer, dual-wield Broadsword + Dagger, Claymore, Long Bow, and Arrows) for manual
    /// in-game verification via <c>csf_test_tob_kit</c>.
    /// </summary>
    internal static class TomeOfBattleLiveTestKit
    {
        private const string CRIMSON_MATERIAL_ID = "CSF.LiveTest.TobCrimson";
        private const string AZURE_MATERIAL_ID = "CSF.LiveTest.TobAzure";
        private const string CRIMSON_HEX = "#E02424";
        private const string AZURE_HEX = "#2488E0";
        private const string EFFECT_DAMAGE_HEALTH = "Damage-Health";
        private const string EFFECT_PARALYZE = "Paralyze";
        private const int TEST_ARROW_STACK_COUNT = 100;

        /// <summary>
        /// Registers the two QA custom materials and adds the full Tome of Battle test weapon kit
        /// to the active player's inventory.
        /// </summary>
        internal static string SpawnLiveTestKit()
        {
            CustomSkillFrameworkMod.LogTrace("TomeOfBattleLiveTestKit.SpawnLiveTestKit: enter.");
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
            {
                CustomSkillFrameworkMod.LogTrace("TomeOfBattleLiveTestKit.SpawnLiveTestKit: early exit (PlayerEntity is null).");
                return "No active PlayerEntity found.";
            }

            RegisterQaMaterials();
            SpawnKitWeapon(player, Weapons.Warhammer, CRIMSON_MATERIAL_ID);
            SpawnKitWeapon(player, Weapons.Broadsword, CRIMSON_MATERIAL_ID);
            SpawnKitWeapon(player, Weapons.Dagger, AZURE_MATERIAL_ID);
            SpawnKitWeapon(player, Weapons.Claymore, CRIMSON_MATERIAL_ID);
            SpawnKitWeapon(player, Weapons.Long_Bow, CRIMSON_MATERIAL_ID);

            DaggerfallUnityItem arrows = ItemBuilder.CreateWeapon(Weapons.Arrow, WeaponMaterialTypes.Iron);
            arrows.stackCount = TEST_ARROW_STACK_COUNT;
            player.Items.AddItem(arrows);

            bool drawbackOn = DaggerfallUnity.Settings != null && DaggerfallUnity.Settings.BowDrawback;
            CustomSkillFrameworkMod.LogTrace("TomeOfBattleLiveTestKit.SpawnLiveTestKit: exit (spawned 6 QA items).");
            return $"Spawned TOB test kit (Infernal Crimson Warhammer/Broadsword/Claymore/Long Bow + Tempest Azure Dagger + {TEST_ARROW_STACK_COUNT} Arrows). Note: TOB trajectory requires DFU BowDrawback={drawbackOn} (must be ON) + TOB ShowTrajectory=ON + Gravity>0.";
        }

        /// <summary>Registers the Infernal Crimson and Tempest Azure QA custom materials.</summary>
        private static void RegisterQaMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CRIMSON_MATERIAL_ID,
                DisplayName = "Infernal Crimson",
                TooltipDescription = "Blazing crimson alloy that unleashes an immediate touch spell burst and venom on hit.",
                EquivalentTier = WeaponMaterialTypes.Ebony,
                VisualMetalType = MetalTypes.Silver,
                MetalTintColor = CRIMSON_HEX,
                WeaponTintColor = CRIMSON_HEX,
                DamageModifier = 6,
                ToHitModifier = 15,
                ApplyEffectOnHit = EFFECT_DAMAGE_HEALTH,
                EffectChance = 100,
                EffectMagnitude = 12,
                EffectDuration = 1,
                ApplyPoisonOnHit = Poisons.Nux_Vomica,
                PoisonChance = 100,
                BypassPoisonResistance = true
            });

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = AZURE_MATERIAL_ID,
                DisplayName = "Tempest Azure",
                TooltipDescription = "Crackling azure off-hand alloy that paralyzes foes on hit.",
                EquivalentTier = WeaponMaterialTypes.Ebony,
                VisualMetalType = MetalTypes.Mithril,
                MetalTintColor = AZURE_HEX,
                WeaponTintColor = AZURE_HEX,
                DamageModifier = 4,
                ToHitModifier = 20,
                ApplyEffectOnHit = EFFECT_PARALYZE,
                EffectChance = 100,
                EffectMagnitude = 1,
                EffectDuration = 2
            });
        }

        /// <summary>Creates an iron base weapon, applies <paramref name="materialId"/>, and adds it to <paramref name="player"/>.</summary>
        private static void SpawnKitWeapon(PlayerEntity player, Weapons weaponType, string materialId)
        {
            DaggerfallUnityItem item = ItemBuilder.CreateWeapon(weaponType, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(item, materialId);
            player.Items.AddItem(item);
        }
    }
}
