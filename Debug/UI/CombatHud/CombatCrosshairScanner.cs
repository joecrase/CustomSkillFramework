using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop;

namespace CustomSkillFramework
{
    /// <summary>
    /// Performs throttled crosshair <see cref="Physics.SphereCast"/> target detection and maintains
    /// sticky target-lock persistence for the outgoing combat HUD overlay.
    /// </summary>
    /// <seealso cref="CombatCrosshairHitEvaluator"/>
    /// <seealso cref="CombatToHitHudOverlay"/>
    internal static class CombatCrosshairScanner
    {
        private static int playerLayerMask = ~0;
        private static EnemyEntity cachedCrosshairEnemy = null;
        private static float cachedCrosshairDistance = 0f;
        private static float nextCrosshairScanTime = 0f;

        /// <summary>
        /// Configures the physics <see cref="LayerMask"/> used by <see cref="FindCrosshairEnemy"/>
        /// to exclude the player's own collider layer.
        /// </summary>
        /// <param name="layerMask">Bitmask of physics layers eligible for crosshair ray/sphere casts.</param>
        public static void SetPlayerLayerMask(int layerMask)
        {
            playerLayerMask = layerMask;
        }

        /// <summary>
        /// Returns the player's active melee or ranged weapon, accounting for off-hand left-handed
        /// weapons when <see cref="WeaponManager.UsingRightHand"/> is <see langword="false"/>.
        /// </summary>
        /// <param name="player">The active <see cref="PlayerEntity"/>.</param>
        /// <returns>
        /// The equipped <see cref="DaggerfallUnityItem"/> weapon, or <see langword="null"/> if unarmed.
        /// </returns>
        public static DaggerfallUnityItem GetActivePlayerWeapon(PlayerEntity player)
        {
            if (player == null)
                return null;

            WeaponManager wm = GameManager.Instance?.WeaponManager;
            if (wm != null && !wm.UsingRightHand)
            {
                DaggerfallUnityItem left = player.ItemEquipTable?.GetItem(EquipSlots.LeftHand);
                if (left != null && !left.IsShield)
                    return left;
            }
            return player.ItemEquipTable?.GetItem(EquipSlots.RightHand);
        }

        /// <summary>
        /// Clears the cached crosshair target enemy, distance, and scan cooldown between automated tests.
        /// </summary>
        internal static void ResetCrosshairTargetForTest()
        {
            cachedCrosshairEnemy = null;
            cachedCrosshairDistance = 0f;
            nextCrosshairScanTime = 0f;
        }

        /// <summary>
        /// Evaluates a single crosshair persistence update step, locking onto a living
        /// <paramref name="newlyScannedEnemy"/> when detected or retaining <paramref name="previousEnemy"/>
        /// until replaced or destroyed.
        /// </summary>
        /// <param name="previousEnemy">The previously locked <see cref="EnemyEntity"/>, if any.</param>
        /// <param name="newlyScannedEnemy">The newly detected <see cref="EnemyEntity"/> under the crosshair, if any.</param>
        /// <param name="newlyScannedDistance">Ray/sphere-cast distance to <paramref name="newlyScannedEnemy"/>.</param>
        /// <param name="cameraPos">Current world-space position of the main camera.</param>
        /// <param name="resolvedDistance">Receives the updated distance to the retained or newly locked enemy.</param>
        /// <returns>The active <see cref="EnemyEntity"/> to display on the HUD, or <see langword="null"/> if none.</returns>
        internal static EnemyEntity EvaluateCrosshairPersistenceStep(
            EnemyEntity previousEnemy,
            EnemyEntity newlyScannedEnemy,
            float newlyScannedDistance,
            Vector3 cameraPos,
            out float resolvedDistance)
        {
            if (newlyScannedEnemy != null && newlyScannedEnemy.CurrentHealth > 0)
            {
                resolvedDistance = newlyScannedDistance;
                return newlyScannedEnemy;
            }

            if (previousEnemy != null)
            {
                DaggerfallEntityBehaviour prevBeh = previousEnemy.EntityBehaviour;
                if (prevBeh != null)
                {
                    resolvedDistance = Vector3.Distance(cameraPos, prevBeh.transform.position);
                    return previousEnemy;
                }
            }

            resolvedDistance = 0f;
            return null;
        }

        /// <summary>
        /// Scans forward from <see cref="Camera.main"/> at <c>0.08s</c> intervals for an enemy entity
        /// and returns the active crosshair target along with its current distance in meters.
        /// </summary>
        /// <param name="distance">Receives the distance in meters to the returned enemy, or <c>0f</c> if none.</param>
        /// <returns>The active <see cref="EnemyEntity"/> target, or <see langword="null"/> if none is locked.</returns>
        /// <seealso cref="EvaluateCrosshairPersistenceStep"/>
        public static EnemyEntity FindCrosshairEnemy(out float distance)
        {
            Camera cam = Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;

            // Clear cached target only if its underlying Unity behaviour was destroyed or unloaded
            if (cachedCrosshairEnemy != null && cachedCrosshairEnemy.EntityBehaviour == null)
            {
                cachedCrosshairEnemy = null;
                cachedCrosshairDistance = 0f;
            }

            float now = Time.unscaledTime;
            if (now >= nextCrosshairScanTime)
            {
                nextCrosshairScanTime = now + 0.08f;
                EnemyEntity scannedEnemy = ScanForwardForLivingEnemy(cam, out float scannedDist);
                EnemyEntity prevEnemy = cachedCrosshairEnemy;
                cachedCrosshairEnemy = EvaluateCrosshairPersistenceStep(
                    cachedCrosshairEnemy, scannedEnemy, scannedDist, camPos, out cachedCrosshairDistance);

                if (cachedCrosshairEnemy != prevEnemy && CustomSkillFrameworkMod.VerboseLogging)
                {
                    CustomSkillFrameworkMod.LogTrace($"CombatCrosshairScanner.FindCrosshairEnemy: target changed -> '{cachedCrosshairEnemy?.Name ?? "None"}'.");
                }
            }
            else if (cachedCrosshairEnemy != null && cachedCrosshairEnemy.EntityBehaviour != null && cam != null)
            {
                cachedCrosshairDistance = Vector3.Distance(camPos, cachedCrosshairEnemy.EntityBehaviour.transform.position);
            }

            distance = cachedCrosshairDistance;
            return cachedCrosshairEnemy;
        }

        /// <summary>
        /// Casts a sphere along <paramref name="cam"/>'s forward ray up to <c>50m</c> to detect a living
        /// <see cref="EntityTypes.EnemyMonster"/> or <see cref="EntityTypes.EnemyClass"/> target.
        /// </summary>
        private static EnemyEntity ScanForwardForLivingEnemy(Camera cam, out float hitDistance)
        {
            hitDistance = 0f;
            if (cam == null)
                return null;

            float radius = GameManager.Instance?.WeaponManager != null
                ? GameManager.Instance.WeaponManager.SphereCastRadius
                : 0.25f;

            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            if (!Physics.SphereCast(ray, radius, out RaycastHit hit, 50f, playerLayerMask))
                return null;

            DaggerfallEntityBehaviour beh = hit.transform.GetComponent<DaggerfallEntityBehaviour>();
            if (beh == null || (beh.EntityType != EntityTypes.EnemyMonster && beh.EntityType != EntityTypes.EnemyClass))
                return null;

            EnemyEntity candidate = beh.Entity as EnemyEntity;
            if (candidate == null || candidate.CurrentHealth <= 0)
                return null;

            hitDistance = hit.distance;
            return candidate;
        }
    }
}
