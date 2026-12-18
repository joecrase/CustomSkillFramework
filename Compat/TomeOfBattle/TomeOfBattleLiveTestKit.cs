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
        private const string CRIMSON_MATERIAL_ID = "CSF.LiveTest.TobMagenta";
        private const string AZURE_MATERIAL_ID = "CSF.LiveTest.TobAzure";
        private const string CRIMSON_HEX = "#FF33CC";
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

            string tobaSummary = SpawnEnabledTobaWeapons(player);

            bool drawbackOn = DaggerfallUnity.Settings != null && DaggerfallUnity.Settings.BowDrawback;
            CustomSkillFrameworkMod.LogTrace("TomeOfBattleLiveTestKit.SpawnLiveTestKit: exit.");
            return $"Spawned TOB test kit (Arcane Magenta Warhammer/Broadsword/Claymore/Long Bow + Tempest Azure Dagger + {TEST_ARROW_STACK_COUNT} Arrows{tobaSummary}). Note: TOB trajectory requires DFU BowDrawback={drawbackOn} (must be ON) + TOB ShowTrajectory=ON + Gravity>0.";
        }

        /// <summary>Spawns enabled Tome of Battle Addendum weapons (Crossbow, Spear, Cesti) when TOBA is active.</summary>
        private static string SpawnEnabledTobaWeapons(PlayerEntity player)
        {
            if (!CustomTomeOfBattleAddendumCompat.IsTobaActive() ||
                !CustomTomeOfBattleAddendumCompat.TryGetWeaponToggles(out bool crossbowOn, out bool spearOn, out bool knucklesOn))
            {
                return string.Empty;
            }

            var spawned = new System.Collections.Generic.List<string>(3);
            if (crossbowOn)
            {
                SpawnTobaTemplateWeapon(player, ModCompatKeys.TOBA_TEMPLATE_CROSSBOW, CRIMSON_MATERIAL_ID);
                spawned.Add("Arcane Magenta Crossbow");
            }
            if (spearOn)
            {
                SpawnTobaTemplateWeapon(player, ModCompatKeys.TOBA_TEMPLATE_SPEAR, CRIMSON_MATERIAL_ID);
                spawned.Add("Arcane Magenta Spear");
            }
            if (knucklesOn)
            {
                SpawnTobaTemplateWeapon(player, ModCompatKeys.TOBA_TEMPLATE_KNUCKLES, AZURE_MATERIAL_ID);
                spawned.Add("Tempest Azure Cesti");
            }
            return spawned.Count > 0 ? " + TOBA: " + string.Join(", ", spawned) : string.Empty;
        }

        private static void SpawnTobaTemplateWeapon(PlayerEntity player, int templateIndex, string materialId)
        {
            DaggerfallUnityItem item = ItemBuilder.CreateItem(ItemGroups.Weapons, templateIndex);
            if (item == null)
                return;
            CustomMaterialRegistry.ApplyMaterial(item, materialId);
            player.Items.AddItem(item);
        }

        /// <summary>Registers the Arcane Magenta and Tempest Azure QA custom materials.</summary>
        private static void RegisterQaMaterials()
        {
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CRIMSON_MATERIAL_ID,
                DisplayName = "Arcane Magenta",
                TooltipDescription = "Luminous magenta alloy that unleashes an immediate touch spell burst and venom on hit.",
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
