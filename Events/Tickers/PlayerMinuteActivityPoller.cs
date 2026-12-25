using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tracks elapsed in-game minutes during active non-resting gameplay and emits per-minute
    /// movement, transport, and environment activity events (wilderness travel, riding, sailing,
    /// swimming, submerged, climbing, levitating, and crouching).
    /// </summary>
    /// <seealso cref="PlayerActivityAndVitalsTicker"/>
    /// <seealso cref="PlayerEquipmentAndWorldStatePoller"/>
    internal static class PlayerMinuteActivityPoller
    {
        private static uint lastTrackedGameMinute = 0;

        /// <summary>
        /// Resets the last tracked classic Daggerfall game minute to zero.
        /// </summary>
        internal static void Reset()
        {
            lastTrackedGameMinute = 0;
        }

        /// <summary>
        /// Initializes <see cref="lastTrackedGameMinute"/> to the current world clock minute.
        /// </summary>
        internal static void Initialize()
        {
            lastTrackedGameMinute = GetCurrentGameMinute();
        }

        /// <summary>
        /// Advances the tracked game minute and fires active per-minute movement/environment events
        /// when 1–2 game minutes have elapsed outside resting or loitering.
        /// </summary>
        /// <param name="player">The active <see cref="PlayerEntity"/>.</param>
        internal static void UpdateMinuteActivityBuckets(PlayerEntity player)
        {
            uint currentGameMinute = GetCurrentGameMinute();
            if (currentGameMinute == 0 || currentGameMinute == lastTrackedGameMinute)
                return;

            uint minuteDelta = currentGameMinute > lastTrackedGameMinute ? (currentGameMinute - lastTrackedGameMinute) : 0;
            lastTrackedGameMinute = currentGameMinute;

            // Ignore large time jumps (fast travel, rest/loiter blocks) so only real-time minutes count
            if (minuteDelta == 0 || minuteDelta > 2 || player.IsResting || player.IsLoitering)
                return;

            FireMovementAndTravelMinuteEvents(
                GameManager.Instance?.PlayerEnterExit,
                GameManager.Instance?.PlayerMotor);
        }

        /// <summary>
        /// Evaluates current transport, interior/exterior, and locomotion flags to emit matching
        /// per-minute skill trigger events.
        /// </summary>
        private static void FireMovementAndTravelMinuteEvents(PlayerEnterExit enterExit, PlayerMotor motor)
        {
            bool isInside = enterExit?.IsPlayerInside ?? false;
            bool inLocationRect = GameManager.Instance?.PlayerGPS?.IsPlayerInLocationRect ?? false;
            TransportManager transportMgr = GameManager.Instance?.TransportManager;
            TransportModes transport = transportMgr?.TransportMode ?? TransportModes.Foot;

            bool onShip = transport == TransportModes.Ship || (transportMgr != null && transportMgr.IsOnShip());
            bool isMoving = !(motor?.IsStandingStill ?? true);
            bool isWildernessTraveling = !isInside && !inLocationRect && !onShip && isMoving;
            bool isSwimming = (enterExit?.IsPlayerSwimming ?? false) || (motor?.IsSwimming ?? false);
            bool isSubmerged = enterExit?.IsPlayerSubmerged ?? false;
            bool isClimbing = GameManager.Instance?.ClimbingMotor?.IsClimbing ?? false;
            bool isLevitating = motor?.IsLevitating ?? false;
            bool isCrouching = (motor?.IsCrouching ?? false) && isMoving;

            if (isWildernessTraveling)
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_WILDERNESS_TRAVEL_MINUTE, 1);
            if (transport == TransportModes.Horse || transport == TransportModes.Cart)
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_RIDING_MINUTE, 1);
            if (onShip)
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_SAILING_MINUTE, 1);
            if (isSwimming)
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_SWIMMING_MINUTE, 1);
            if (isSubmerged)
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_SUBMERGED_MINUTE, 1);
            if (isClimbing)
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_CLIMBING_MINUTE, 1);
            if (isLevitating)
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_LEVITATING_MINUTE, 1);
            if (isCrouching)
                SkillEventTriggerSystem.FireEvent(EventTriggerKeys.ON_CROUCHING_MINUTE, 1);

        }

        /// <summary>
        /// Returns the current classic Daggerfall world timestamp in minutes, or <c>0</c> if unavailable.
        /// </summary>
        private static uint GetCurrentGameMinute()
        {
            return DaggerfallUnity.Instance?.WorldTime?.DaggerfallDateTime?.ToClassicDaggerfallTime() ?? 0;
        }
    }
}
