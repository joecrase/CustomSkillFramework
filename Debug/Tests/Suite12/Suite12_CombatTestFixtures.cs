using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace CustomSkillFramework
{
    internal static class Suite12_CombatTestFixtures
    {
        internal const string TestMaterialPrefix = "csf_s12_";

        internal struct PlayerSnapshot
        {
            public int Health;
            public int MaxHealth;
            public int Magicka;
            public int MaxMagicka;
            public int Level;
            public bool WasReadyToLevelUp;
            public int CurrentLevelUpSkillSum;
            public int StartingLevelUpSkillSum;
            public sbyte[] ArmorValues;
            public DaggerfallUnityItem[] EquippedItems;
            public short[] Skills;
            public short[] SkillUses;
            public int[] Stats;
        }

        internal static PlayerSnapshot CapturePlayerSnapshot(PlayerEntity player)
        {
            (int curSkillSum, int startSkillSum) = SkillAdvancementFormulas.GetLevelUpSkillSums(player);
            var snap = new PlayerSnapshot
            {
                Health = player.CurrentHealth,
                MaxHealth = player.MaxHealth,
                Magicka = player.CurrentMagicka,
                MaxMagicka = player.MaxMagicka,
                Level = player.Level,
                WasReadyToLevelUp = player.ReadyToLevelUp,
                CurrentLevelUpSkillSum = curSkillSum,
                StartingLevelUpSkillSum = startSkillSum,
                ArmorValues = (sbyte[])player.ArmorValues.Clone(),
                EquippedItems = (DaggerfallUnityItem[])player.ItemEquipTable.EquipTable.Clone(),
                Skills = new short[DaggerfallSkills.Count],
                SkillUses = player.SkillUses != null ? (short[])player.SkillUses.Clone() : null,
                Stats = new int[DaggerfallStats.Count]
            };
            for (int i = 0; i != DaggerfallSkills.Count; i++)
                snap.Skills[i] = player.Skills.GetPermanentSkillValue(i);
            for (int i = 0; i != DaggerfallStats.Count; i++)
                snap.Stats[i] = player.Stats.GetPermanentStatValue(i);

            // Keep live player safely cushioned against fatal damage during live combat tests
            player.MaxHealth = 50000;
            player.CurrentHealth = 50000;
            return snap;
        }

        internal static void RestorePlayerSnapshot(PlayerEntity player, PlayerSnapshot snap)
        {
            if (player == null)
                return;

            player.ItemEquipTable.Clear();
            if (snap.EquippedItems != null)
            {
                foreach (DaggerfallUnityItem eq in snap.EquippedItems)
                {
                    if (eq != null)
                        player.ItemEquipTable.EquipItem(eq, alwaysEquip: true, playEquipSounds: false);
                }
            }

            if (snap.Skills != null)
            {
                for (int i = 0; i != snap.Skills.Length; i++)
                    player.Skills.SetPermanentSkillValue(i, snap.Skills[i]);
            }
            if (snap.SkillUses != null && player.SkillUses != null)
            {
                Array.Copy(snap.SkillUses, player.SkillUses, Mathf.Min(snap.SkillUses.Length, player.SkillUses.Length));
            }
            if (snap.Stats != null)
            {
                for (int i = 0; i != snap.Stats.Length; i++)
                    player.Stats.SetPermanentStatValue(i, snap.Stats[i]);
            }

            EntityEffectManager effMgr = player.EntityBehaviour?.GetComponent<EntityEffectManager>();
            if (effMgr != null)
            {
                effMgr.CureAllPoisons();
                effMgr.CureAllDiseases();
                effMgr.CureAllAttributes();
                effMgr.CureAllSkills();
                effMgr.ClearSpellBundles();
            }

            player.Level = snap.Level;
            var curSumField = typeof(PlayerEntity).GetField("currentLevelUpSkillSum", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var startSumField = typeof(PlayerEntity).GetField("startingLevelUpSkillSum", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            curSumField?.SetValue(player, snap.CurrentLevelUpSkillSum);
            startSumField?.SetValue(player, snap.StartingLevelUpSkillSum);
            if (!snap.WasReadyToLevelUp)
                player.ReadyToLevelUp = false;

            player.MaxHealth = snap.MaxHealth;
            player.CurrentHealth = Mathf.Clamp(snap.Health, 1, snap.MaxHealth);
            player.MaxMagicka = snap.MaxMagicka;
            player.CurrentMagicka = Mathf.Clamp(snap.Magicka, 0, snap.MaxMagicka);

            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
            if (snap.ArmorValues != null)
                Array.Copy(snap.ArmorValues, player.ArmorValues, Mathf.Min(snap.ArmorValues.Length, player.ArmorValues.Length));
        }

        internal static void UnequipAllPlayerGear(PlayerEntity player)
        {
            player.ItemEquipTable.Clear();
            CustomMaterialEquipmentTracker.ForceSyncEquippedMaterials(overridePlayer: player);
        }

        internal static void CleanupSuite12Materials()
        {
            var toRemove = new List<string>();
            foreach (var kvp in CustomMaterialRegistry.DefinitionsById)
            {
                if (kvp.Key != null && kvp.Key.StartsWith(TestMaterialPrefix, StringComparison.OrdinalIgnoreCase))
                    toRemove.Add(kvp.Key);
            }
            foreach (string id in toRemove)
                CustomMaterialRegistry.UnregisterMaterial(id);
        }

        internal static GameObject CreateLiveEnemy(
            string name,
            MobileTypes mobileType,
            EntityTypes entityType,
            WeaponMaterialTypes minMetal,
            int maxHealth,
            Vector3 position,
            out DaggerfallEntityBehaviour behaviour,
            out EnemyEntity enemy)
        {
            // Spawn an authentic DFU enemy prefab via GameObjectHelper.CreateEnemy
            MobileGender gender = entityType == EntityTypes.EnemyClass ? MobileGender.Male : MobileGender.Unspecified;
            GameObject go = GameObjectHelper.CreateEnemy(name, mobileType, position, gender, GameObjectHelper.GetBestParent(), MobileReactions.Hostile);

            // Pause AI locomotion/aggro during deterministic assertions while keeping all real components intact
            EnemyMotor motor = go.GetComponent<EnemyMotor>();
            if (motor != null)
                motor.enabled = false;
            EnemySenses senses = go.GetComponent<EnemySenses>();
            if (senses != null)
                senses.enabled = false;

            behaviour = go.GetComponent<DaggerfallEntityBehaviour>();
            if (behaviour != null)
                behaviour.enabled = true;
            enemy = behaviour.Entity as EnemyEntity;
            enemy.MinMetalToHit = minMetal;
            enemy.MaxHealth = maxHealth;
            enemy.CurrentHealth = maxHealth;
            return go;
        }

        internal static void SetPermissiveHitAc(DaggerfallEntity entity)
        {
            if (entity?.ArmorValues == null)
                return;
            for (int i = 0; i != entity.ArmorValues.Length; i++)
                entity.ArmorValues[i] = 100;
        }

        internal static int ExecuteLiveSwing(
            DaggerfallEntity attacker,
            DaggerfallEntityBehaviour targetBehaviour,
            DaggerfallUnityItem weapon,
            bool isBackstab = false,
            int weaponAnimTime = 1000)
        {
            if (attacker == null || targetBehaviour?.Entity == null)
                return 0;

            // Route Player attacks through the real DFU WeaponManager.WeaponDamage pipeline
            // (which executes CalculateAttackDamage, DamageEquipment, weapon enchantment strike payloads,
            // CustomMaterialHitEffects, DecreaseHealth, and HandleAttackFromSource -> OnMaterialKill)
            if (!isBackstab &&
                attacker == GameManager.Instance?.PlayerEntity &&
                GameManager.Instance?.WeaponManager != null &&
                targetBehaviour.Entity is EnemyEntity)
            {
                CombatAttributionTracker.RecordPlayerHitOnEnemy(targetBehaviour);
                bool isBow = weapon != null && (weapon.TemplateIndex == (int)Weapons.Short_Bow || weapon.TemplateIndex == (int)Weapons.Long_Bow);
                int hpBefore = targetBehaviour.Entity.CurrentHealth;
                for (int attempt = 0; attempt != 35; attempt++)
                {
                    GameManager.Instance.WeaponManager.WeaponDamage(
                        weapon,
                        isBow,
                        false,
                        targetBehaviour.transform,
                        targetBehaviour.transform.position,
                        Vector3.forward);

                    int dealt = hpBefore - targetBehaviour.Entity.CurrentHealth;
                    if (dealt > 0)
                        return dealt;
                }
                return 0;
            }

            // Backstabs, Enemy -> Player, and Enemy -> Enemy use FormulaHelper + DamageHealthFromSource + HandleAttackFromSource
            int dmg = 0;
            for (int attempt = 0; attempt != 35 && dmg <= 0; attempt++)
            {
                dmg = FormulaHelper.CalculateAttackDamage(attacker, targetBehaviour.Entity, isBackstab, weaponAnimTime, weapon);
                if (dmg > 0)
                {
                    targetBehaviour.DamageHealthFromSource(attacker.EntityBehaviour, dmg, false, Vector3.zero);
                    targetBehaviour.HandleAttackFromSource(attacker.EntityBehaviour);
                    break;
                }
            }
            return dmg;
        }

        internal static int CastLiveSpellByTargetType(
            DaggerfallEntityBehaviour casterBehaviour,
            DaggerfallEntityBehaviour primaryTarget,
            TargetTypes targetType,
            ElementTypes element,
            string effectKey,
            int fixedMagnitude,
            int durationRounds = 1,
            float explosionRadius = 4.0f)
        {
            var settings = new EffectSettings
            {
                MagnitudeBaseMin = fixedMagnitude,
                MagnitudeBaseMax = fixedMagnitude,
                MagnitudePlusMin = 0,
                MagnitudePlusMax = 0,
                MagnitudePerLevel = 1,
                DurationBase = durationRounds,
                DurationPlus = 0,
                DurationPerLevel = 1,
                ChanceBase = 100,
                ChancePlus = 0,
                ChancePerLevel = 1
            };

            var bundleSettings = new EffectBundleSettings
            {
                Version = EntityEffectBroker.CurrentSpellVersion,
                Name = "CSF_TestSpell",
                BundleType = BundleTypes.Spell,
                TargetType = targetType,
                ElementType = element,
                Effects = new EffectEntry[] { new EffectEntry(effectKey, settings) }
            };

            var targets = new List<DaggerfallEntityBehaviour>();
            if (targetType == TargetTypes.CasterOnly)
            {
                if (casterBehaviour != null)
                    targets.Add(casterBehaviour);
            }
            else if (targetType == TargetTypes.ByTouch || targetType == TargetTypes.SingleTargetAtRange)
            {
                if (primaryTarget != null)
                    targets.Add(primaryTarget);
            }
            else if (targetType == TargetTypes.AreaAtRange || targetType == TargetTypes.AreaAroundCaster)
            {
                Physics.SyncTransforms();
                Vector3 center = (targetType == TargetTypes.AreaAroundCaster && casterBehaviour != null)
                    ? casterBehaviour.transform.position
                    : (primaryTarget != null ? primaryTarget.transform.position : Vector3.zero);
                Collider[] overlaps = Physics.OverlapSphere(center, explosionRadius);
                foreach (Collider col in overlaps)
                {
                    DaggerfallEntityBehaviour beh = (DaggerfallEntityBehaviour)col.GetComponent(typeof(DaggerfallEntityBehaviour));
                    if (beh == null)
                        continue;
                    if (targetType == TargetTypes.AreaAroundCaster && beh == casterBehaviour)
                        continue;
                    if (Vector3.Distance(center, beh.transform.position) > explosionRadius)
                        continue;
                    if (!targets.Contains(beh))
                        targets.Add(beh);
                }

                // Newly instantiated EnemyEntity CharacterControllers may not register in PhysX until a FixedUpdate step
                DaggerfallEntityBehaviour[] allBehaviours = UnityEngine.Object.FindObjectsOfType<DaggerfallEntityBehaviour>();
                for (int b = 0; b != allBehaviours.Length; b++)
                {
                    DaggerfallEntityBehaviour beh = allBehaviours[b];
                    if (beh == null)
                        continue;
                    if (targetType == TargetTypes.AreaAroundCaster && beh == casterBehaviour)
                        continue;
                    if (Vector3.Distance(center, beh.transform.position) <= explosionRadius && !targets.Contains(beh))
                        targets.Add(beh);
                }
                if (targets.Count > 2)
                {
                    var names = new List<string>(targets.Count);
                    for (int t = 0; t != targets.Count; t++)
                        names.Add($"{targets[t].name}@{targets[t].transform.position}");
                    Debug.LogWarning($"[12E-AoeTargets] center={center}, radius={explosionRadius}, targets=[{string.Join(", ", names)}]");
                }
            }
            AssignBundleFlags flags = element == ElementTypes.Magic
                ? (AssignBundleFlags.BypassChance | AssignBundleFlags.BypassSavingThrows)
                : AssignBundleFlags.BypassChance;
            foreach (DaggerfallEntityBehaviour tgt in targets)
            {
                var perTargetBundle = new EntityEffectBundle(bundleSettings, casterBehaviour);
                EntityEffectManager effMgr = (EntityEffectManager)tgt.GetComponent(typeof(EntityEffectManager));
                effMgr?.AssignBundle(perTargetBundle, flags);
            }
            return targets.Count;
        }
    }
}