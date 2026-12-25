using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop;

namespace CustomSkillFramework
{
    /// <summary>
    /// Registers demo elemental-ward materials and spawns a test Orc wearing custom armor
    /// so <c>MightyMagick</c> + CSF spell-save telemetry can be exercised live in-game.
    /// </summary>
    /// <seealso cref="MightyMagickCompat"/>
    /// <seealso cref="CustomMaterialConsoleCommands"/>
    internal static class MightyMagickDemoSpawner
    {
        internal const string DEMO_FIRE_WARD_ID = "csf_demo_emberward";
        internal const string DEMO_PARA_WARD_ID = "csf_demo_freeplate";
        private const string DEMO_ORC_NAME = "Warded Orc";
        private const int DEMO_ORC_HP = 500;
        private const int DEMO_ARMOR_RATING = 12;
        private const int DEMO_SAVE_BONUS = 40;
        private const int DEMO_FIRE_DR = 12;
        private const float SPAWN_FORWARD_DISTANCE = 3.0f;

        /// <summary>
        /// Executes the <c>csf_spawn_warded_orc</c> console command.
        /// </summary>
        /// <param name="args">Unused console command arguments.</param>
        /// <returns>Human-readable status message for the DFU console.</returns>
        internal static string SpawnWardedOrcCommand(params string[] args)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            DaggerfallEntityBehaviour playerBeh = GameManager.Instance?.PlayerEntityBehaviour;
            if (player == null || playerBeh == null)
                return "No active player found.";

            EnsureDemoMaterialsRegistered();

            Vector3 fwd = playerBeh.transform.forward;
            if (fwd.sqrMagnitude < 0.01f)
                fwd = Vector3.forward;
            fwd.Normalize();

            Vector3 spawnPos = playerBeh.transform.position + fwd * SPAWN_FORWARD_DISTANCE;
            GameObject orcGo = GameObjectHelper.CreateEnemy(
                DEMO_ORC_NAME,
                MobileTypes.Orc,
                spawnPos,
                MobileGender.Unspecified,
                playerBeh.transform.parent);
            if (orcGo == null)
                return "Failed to instantiate Orc.";

            DaggerfallEntityBehaviour orcBeh = orcGo.GetComponent<DaggerfallEntityBehaviour>();
            EnemyEntity orcEnt = orcBeh != null ? orcBeh.Entity as EnemyEntity : null;
            if (orcEnt == null)
                return "Spawned Orc has no EnemyEntity.";

            orcEnt.MaxHealth = DEMO_ORC_HP;
            orcEnt.CurrentHealth = DEMO_ORC_HP;
            orcEnt.ItemEquipTable.Clear();

            DaggerfallUnityItem fireCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Steel);
            if (fireCuirass != null && CustomMaterialRegistry.ApplyMaterial(fireCuirass, DEMO_FIRE_WARD_ID))
            {
                orcEnt.Items.AddItem(fireCuirass);
                orcEnt.ItemEquipTable.EquipItem(fireCuirass, alwaysEquip: true, playEquipSounds: false);
            }

            DaggerfallUnityItem paraHelm = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Helm, ArmorMaterialTypes.Steel);
            if (paraHelm != null && CustomMaterialRegistry.ApplyMaterial(paraHelm, DEMO_PARA_WARD_ID))
            {
                orcEnt.Items.AddItem(paraHelm);
                orcEnt.ItemEquipTable.EquipItem(paraHelm, alwaysEquip: true, playEquipSounds: false);
            }

            CustomMaterialEntityArmorSync.SyncEnemyArmorValues(orcEnt);
            CustomSkillFrameworkMod.LogTrace($"MightyMagickDemoSpawner.SpawnWardedOrcCommand: spawned '{DEMO_ORC_NAME}' at {spawnPos}.");
            return $"Spawned '{DEMO_ORC_NAME}' (HP={DEMO_ORC_HP}) wearing Emberward Cuirass (+{DEMO_SAVE_BONUS} Fire save, +{DEMO_FIRE_DR} Fire DR) and Freeplate Helm (+{DEMO_SAVE_BONUS} Paralysis save).";
        }

        private static void EnsureDemoMaterialsRegistered()
        {
            CustomMaterialDefinition existingFire = CustomMaterialRegistry.GetById(DEMO_FIRE_WARD_ID);
            if (existingFire == null || existingFire.IsFallback || existingFire.SavingThrowModifiers == null || existingFire.SavingThrowModifiers.Count == 0)
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = DEMO_FIRE_WARD_ID,
                    DisplayName = "Emberward",
                    ArmorRating = DEMO_ARMOR_RATING,
                    DefenseStackMode = DefenseStackMode.HighestOnly,
                    SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                    {
                        { CombatDomainKeys.ELEMENT_FIRE, DEMO_SAVE_BONUS }
                    },
                    ElementalDamageReduction = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                    {
                        { CombatDomainKeys.ELEMENT_FIRE, DEMO_FIRE_DR }
                    },
                    AllowLoot = false,
                    AllowShops = false
                });
            }

            CustomMaterialDefinition existingPara = CustomMaterialRegistry.GetById(DEMO_PARA_WARD_ID);
            if (existingPara == null || existingPara.IsFallback || existingPara.SavingThrowModifiers == null || existingPara.SavingThrowModifiers.Count == 0)
            {
                CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
                {
                    MaterialId = DEMO_PARA_WARD_ID,
                    DisplayName = "Freeplate",
                    ArmorRating = DEMO_ARMOR_RATING,
                    DefenseStackMode = DefenseStackMode.HighestOnly,
                    SavingThrowModifiers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                    {
                        { CombatDomainKeys.ELEMENT_PARALYSIS, DEMO_SAVE_BONUS }
                    },
                    AllowLoot = false,
                    AllowShops = false
                });
            }
        }
    }
}
