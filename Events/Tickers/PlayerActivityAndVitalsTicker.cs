using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.MagicAndEffects;

namespace CustomSkillFramework
{
    /// <summary>
    /// Coordinates per-frame player event subscriptions, status/disease/poison/affliction
    /// polling, and delegates equipment/world-state polling to
    /// <see cref="PlayerEquipmentAndWorldStatePoller"/> and per-minute travel polling to
    /// <see cref="PlayerMinuteActivityPoller"/>.
    /// </summary>
    /// <seealso cref="PlayerEquipmentAndWorldStatePoller"/>
    /// <seealso cref="PlayerMinuteActivityPoller"/>
    internal static class PlayerActivityAndVitalsTicker
    {
        private static PlayerEntity trackedPlayer;
        private static EntityEffectManager trackedEffectManager;

        private static int lastDiseaseCount = 0;
        private static int lastPoisonCount = 0;
        private static bool wasVampire = false;
        private static bool wasLycanthrope = false;

        /// <summary>
        /// Resets all tracked player subscriptions, status counters, and subordinate pollers.
        /// </summary>
        public static void RegisterAll()
        {
            CustomSkillFrameworkMod.LogTrace("PlayerActivityAndVitalsTicker.RegisterAll: enter.");
            UnhookPlayerEvents();
            lastDiseaseCount = 0;
            lastPoisonCount = 0;
            wasVampire = false;
            wasLycanthrope = false;
            PlayerEquipmentAndWorldStatePoller.Reset();
            PlayerMinuteActivityPoller.Reset();
            CustomSkillFrameworkMod.LogTrace("PlayerActivityAndVitalsTicker.RegisterAll: exit.");
        }

        /// <summary>
        /// Advances player vitals, equipment, world-state, and per-minute activity polling on each frame.
        /// </summary>
        public static void TickUpdate()
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null)
                return;

            if (!ReferenceEquals(trackedPlayer, player))
            {
                InitializeTrackedPlayer(player);
                return;
            }

            PollStatusAndAfflictionChanges();
            PlayerEquipmentAndWorldStatePoller.Poll(player);
            PlayerMinuteActivityPoller.UpdateMinuteActivityBuckets(player);
        }

        /// <summary>
        /// Subscribes to <paramref name="player"/> and <see cref="EntityEffectManager"/> events and
        /// snapshots initial vitals, equipment, world, and minute baselines.
        /// </summary>
        private static void InitializeTrackedPlayer(PlayerEntity player)
        {
            CustomSkillFrameworkMod.LogTrace("PlayerActivityAndVitalsTicker.InitializeTrackedPlayer: subscribing to player/effect events and snapshotting baselines.");
            UnhookPlayerEvents();
            trackedPlayer = player;
            trackedPlayer.OnCrimeUpdate += HandlePlayerCrimeUpdate;
            trackedPlayer.OnExhausted += HandlePlayerExhausted;
            trackedPlayer.OnDeath += HandlePlayerDeath;
            trackedPlayer.OnMagickaDepleted += HandlePlayerMagickaDepleted;

            trackedEffectManager = GameManager.Instance?.PlayerEntityBehaviour?.GetComponent<EntityEffectManager>();
            if (trackedEffectManager != null)
            {
                trackedEffectManager.OnCastReadySpell += HandlePlayerCastSpell;
                trackedEffectManager.OnAssignBundle += HandlePlayerAssignBundle;
                lastDiseaseCount = trackedEffectManager.DiseaseCount;
                lastPoisonCount = trackedEffectManager.PoisonCount;
                wasVampire = trackedEffectManager.HasVampirism();
                wasLycanthrope = trackedEffectManager.HasLycanthropy();
            }

            PlayerEquipmentAndWorldStatePoller.Initialize(player);
            PlayerMinuteActivityPoller.Initialize();
        }

        /// <summary>
        /// Polls active disease/poison counts and vampirism/lycanthropy flags on
        /// <see cref="trackedEffectManager"/>, firing cure or contraction events on transitions.
        /// </summary>
        private static void PollStatusAndAfflictionChanges()
        {
            if (trackedEffectManager == null)
                return;

            int curDiseases = trackedEffectManager.DiseaseCount;
            if (curDiseases < lastDiseaseCount)
                SkillEventTriggerSystem.FireEvent("OnDiseaseCured", (short)(lastDiseaseCount - curDiseases));
            lastDiseaseCount = curDiseases;

            int curPoisons = trackedEffectManager.PoisonCount;
            if (curPoisons < lastPoisonCount)
                SkillEventTriggerSystem.FireEvent("OnPoisonCured", (short)(lastPoisonCount - curPoisons));
            lastPoisonCount = curPoisons;

            bool curVampire = trackedEffectManager.HasVampirism();
            if (curVampire && !wasVampire)
                SkillEventTriggerSystem.FireEvent("OnVampirismContracted", 1);
            else if (!curVampire && wasVampire)
                SkillEventTriggerSystem.FireEvent("OnVampirismCured", 1);
            wasVampire = curVampire;

            bool curLycanthrope = trackedEffectManager.HasLycanthropy();
            if (curLycanthrope && !wasLycanthrope)
                SkillEventTriggerSystem.FireEvent("OnLycanthropyContracted", 1);
            else if (!curLycanthrope && wasLycanthrope)
                SkillEventTriggerSystem.FireEvent("OnLycanthropyCured", 1);
            wasLycanthrope = curLycanthrope;
        }

        /// <summary>
        /// Detaches all event handlers from <see cref="trackedPlayer"/> and <see cref="trackedEffectManager"/>.
        /// </summary>
        private static void UnhookPlayerEvents()
        {
            if (trackedPlayer != null)
            {
                trackedPlayer.OnCrimeUpdate -= HandlePlayerCrimeUpdate;
                trackedPlayer.OnExhausted -= HandlePlayerExhausted;
                trackedPlayer.OnDeath -= HandlePlayerDeath;
                trackedPlayer.OnMagickaDepleted -= HandlePlayerMagickaDepleted;
                trackedPlayer = null;
            }
            if (trackedEffectManager != null)
            {
                trackedEffectManager.OnCastReadySpell -= HandlePlayerCastSpell;
                trackedEffectManager.OnAssignBundle -= HandlePlayerAssignBundle;
                trackedEffectManager = null;
            }
        }

        private static void HandlePlayerCrimeUpdate(PlayerEntity.Crimes crime)
        {
            if (crime == PlayerEntity.Crimes.None)
                return;
            SkillEventTriggerSystem.FireEvent("OnCrimeCommitted", 1);
            SkillEventTriggerSystem.FireEvent($"OnCrime:{crime}", 1);
        }

        private static void HandlePlayerExhausted(DaggerfallEntity entity) => SkillEventTriggerSystem.FireEvent("OnExhausted", 1);
        private static void HandlePlayerDeath(DaggerfallEntity entity) => SkillEventTriggerSystem.FireEvent("OnPlayerDeath", 1);
        private static void HandlePlayerMagickaDepleted(DaggerfallEntity entity) => SkillEventTriggerSystem.FireEvent("OnMagickaDepleted", 1);
        private static void HandlePlayerCastSpell(EntityEffectBundle spell) => SkillEventTriggerSystem.FireEvent("OnSpellCast", 1);

        private static void HandlePlayerAssignBundle(LiveEffectBundle bundleAdded)
        {
            if (bundleAdded == null)
                return;
            switch (bundleAdded.bundleType)
            {
                case BundleTypes.Potion:
                    SkillEventTriggerSystem.FireEvent("OnPotionDrunk", 1);
                    break;
                case BundleTypes.Disease:
                    SkillEventTriggerSystem.FireEvent("OnDiseaseContracted", 1);
                    break;
                case BundleTypes.Poison:
                    SkillEventTriggerSystem.FireEvent("OnPoisoned", 1);
                    break;
            }
        }
    }
}