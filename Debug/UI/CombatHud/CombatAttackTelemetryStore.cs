using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;

namespace CustomSkillFramework
{
    /// <summary>
    /// Groups all post-damage-roll breakdown values recorded during a player weapon or unarmed
    /// hit so <see cref="CombatAttackTelemetryStore.UpdateLastPlayerDamage"/> stays concise and well
    /// below SonarQube's parameter-count threshold.
    /// </summary>
    /// <seealso cref="CombatAttackTelemetryStore"/>
    /// <seealso cref="LastPlayerAttackSnapshot"/>
    internal struct PlayerDamageUpdateContext
    {
        public int Damage;
        public string WeaponName;
        public int StrDmg;
        public int MatDmg;
        public int SwingDmg;
        public int ProfRaceDmg;
        public int CareerEnemyDmg;
        public int CustomMatVsDmg;
        public string CustomMatName;
        public CustomMaterialDefenseResolver.PhysicalDefenseBreakdown DefBreakdown;
        public bool IsSkeletonEdgedHalf;
        public bool IsSkeletonSilverDouble;
        public int ExternalDamageDelta;
        public string ExternalDamageProvider;
        public int BackstabMod;
        public bool BackstabTriggered;
    }

    /// <summary>
    /// Stores the player's most recent outgoing attack telemetry snapshot (<see cref="LastAttack"/>)
    /// and formats equipped defender armor material labels for combat HUD attribution.
    /// </summary>
    /// <seealso cref="CombatToHitHudOverlay"/>
    /// <seealso cref="CombatOutgoingHudRenderer"/>
    internal static class CombatAttackTelemetryStore
    {
        private static LastPlayerAttackSnapshot lastAttack;

        /// <summary>
        /// Gets the most recently recorded outgoing player attack snapshot.
        /// </summary>
        internal static LastPlayerAttackSnapshot LastAttack => lastAttack;

        /// <summary>
        /// Gets the body-part slot index struck on the most recent outgoing player attack,
        /// defaulting to <see cref="BodyParts.Chest"/> when no attack has been recorded.
        /// </summary>
        internal static int LastAttackBodyPart => lastAttack.HasAttack ? lastAttack.BodyPart : (int)BodyParts.Chest;

        /// <summary>
        /// Stores a newly captured outgoing player attack snapshot and marks <see cref="LastPlayerAttackSnapshot.HasAttack"/>.
        /// </summary>
        /// <param name="snapshot">The populated <see cref="LastPlayerAttackSnapshot"/> to store.</param>
        public static void RecordLastPlayerAttack(LastPlayerAttackSnapshot snapshot)
        {
            snapshot.HasAttack = true;
            lastAttack = snapshot;
        }

        /// <summary>
        /// Returns the last recorded <see cref="LastPlayerAttackSnapshot"/> for automated test assertions.
        /// </summary>
        internal static LastPlayerAttackSnapshot GetLastAttackSnapshotForTest() => lastAttack;

        /// <summary>
        /// Clears the stored outgoing player attack snapshot between automated test sections.
        /// </summary>
        internal static void ResetLastAttackForTest()
        {
            lastAttack = default(LastPlayerAttackSnapshot);
        }

        /// <summary>
        /// Updates the stored <see cref="LastAttack"/> snapshot with post-hit damage breakdown values
        /// from <paramref name="ctx"/> when an active attack snapshot is present.
        /// </summary>
        /// <param name="ctx">The populated <see cref="PlayerDamageUpdateContext"/>.</param>
        internal static void UpdateLastPlayerDamage(in PlayerDamageUpdateContext ctx)
        {
            if (!lastAttack.HasAttack)
                return;

            lastAttack.DamageDealt = ctx.Damage;
            if (!string.IsNullOrEmpty(ctx.WeaponName))
                lastAttack.WeaponName = ctx.WeaponName;
            lastAttack.StrengthDamageMod = ctx.StrDmg;
            lastAttack.MaterialDamageMod = ctx.MatDmg;
            lastAttack.SwingDamageMod = ctx.SwingDmg;
            lastAttack.ProfAndRaceDamageMod = ctx.ProfRaceDmg;
            lastAttack.TargetBonusDamageMod = ctx.CareerEnemyDmg;
            lastAttack.CustomMaterialVsDamage = ctx.CustomMatVsDmg;
            lastAttack.CustomMaterialName = ctx.CustomMatName;
            lastAttack.ApplyDamageDefenseBreakdown(ctx.DefBreakdown);
            lastAttack.IsSkeletonEdgedHalf = ctx.IsSkeletonEdgedHalf;
            lastAttack.IsSkeletonSilverDouble = ctx.IsSkeletonSilverDouble;
            lastAttack.ExternalDamageDelta = ctx.ExternalDamageDelta;
            lastAttack.ExternalDamageProvider = ctx.ExternalDamageProvider;
            if (ctx.BackstabMod != 0)
                lastAttack.BackstabMod = ctx.BackstabMod;
            if (ctx.BackstabTriggered)
                lastAttack.BackstabTriggered = true;
        }

        /// <summary>
        /// Builds a slash-delimited display string of distinct custom material names protecting
        /// <paramref name="target"/> on <paramref name="struckBodyPart"/> (falling back to all equipped items).
        /// </summary>
        /// <param name="target">The defending <see cref="DaggerfallEntity"/>.</param>
        /// <param name="struckBodyPart">The struck body-part slot index.</param>
        /// <returns>A slash-delimited material name string, or <see langword="null"/> if none are equipped.</returns>
        internal static string DescribeDefenderArmorMaterials(DaggerfallEntity target, int struckBodyPart)
        {
            if (target == null || !CustomMaterialRegistry.HasAnyMaterials)
                return null;

            List<DaggerfallUnityItem> items = CustomMaterialDefenseResolver.GetPhysicalDefenseItemsForBodyPart(target, struckBodyPart);
            if (items == null || items.Count == 0)
                items = CustomMaterialDefenseResolver.GetDistinctEquippedItems(target);
            if (items == null || items.Count == 0)
                return null;

            var names = new List<string>(2);
            for (int i = 0; i < items.Count; i++)
            {
                CustomMaterialDefinition mat = CustomMaterialRegistry.GetMaterialForItem(items[i]);
                if (mat != null && !string.IsNullOrEmpty(mat.DisplayName) && !names.Contains(mat.DisplayName))
                    names.Add(mat.DisplayName);
            }
            return names.Count > 0 ? string.Join("/", names) : null;
        }
    }
}
