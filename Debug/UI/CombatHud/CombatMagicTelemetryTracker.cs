using System;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.MagicAndEffects;

namespace CustomSkillFramework
{
    /// <summary>
    /// Stores the most recent player-involved spell saving-throw, cast-failure, or incumbent-merge
    /// evaluation for display in <see cref="CombatMagicPanelRenderer"/>.
    /// </summary>
    internal struct LastSpellSaveSnapshot
    {
        public bool HasSnapshot;
        public int SequenceNumber;
        public bool IsPlayerCaster;
        public bool IsAlreadyActiveMerge;
        public bool IsSpellChanceFailed;
        public string CasterName;
        public string TargetName;
        public string EffectKey;
        public DFCareer.Elements Element;
        public int UpstreamPercent;
        public int PostMatSavePercent;
        public int FinalPercent;
        public int MaterialSaveBonus;
        public int FlatElementalDr;
        public float ElementalMultiplier;
        public bool IsDamageSpell;
        public int BaseDamageEst;
        public int FinalDamageEst;
        public bool SupportsMagnitude;
        public bool HandledByMightyMagickFormula;
        public string HandlerLabel;
        public bool HasClassicRoll;
        public int ClassicRoll;
        public int ClassicSaveThreshold;
        public SpellSaveBreakdown ClassicBreakdown;
        public int CasterWillpower;
        public int TargetWillpower;
        public float MightyMagickMultiplier;
        public float PoisonDurationMultiplier;
        public bool HasHybridBoWBreakdown;
        public bool UsesTargetEndurance;
        public int TargetDefenseStatValue;
        public int LuckDifferential;
        public int EnemyTraitResistance;
        public int HybridBaseResistance;
        public BoWSaveBreakdown BoWBreakdown;
    }

    /// <summary>
    /// Tracks player-involved spell casts, missile completions, incumbent effect merges, and
    /// saving-throw evaluations for the left-middle Magic &amp; <c>MightyMagick</c> HUD panel.
    /// </summary>
    /// <seealso cref="CombatMagicPanelRenderer"/>
    /// <seealso cref="CustomMaterialMagicHooks"/>
    internal static class CombatMagicTelemetryTracker
    {
        private const int TOUCH_CAST_FALLBACK_FRAMES = 2;
        private const int BASELINE_WILLPOWER = 50;

        private static int spellSaveSequenceCounter;
        private static LastSpellSaveSnapshot lastSpellSave;
        private static bool cacheDirty = true;

        private static EntityEffectManager hookedPlayerEffectManager;
        private static bool missileCompleteListenerAttached;
        private static EntityEffectBundle pendingCastSpell;
        private static int seqAtCast;
        private static int frameAtCast;
        private static bool pendingMissileImpactCheck;

        private static DaggerfallEntity pendingClassicBreakdownTarget;
        private static SpellSaveBreakdown pendingClassicBreakdown;
        private static DaggerfallEntity pendingPoisonMultTarget;
        private static float pendingPoisonDurationMultiplier = 1.0f;
        private static string pendingSavingThrowHandler;

        private static DaggerfallEntity pendingHybridTarget;
        private static bool pendingHybridUsesEndurance;
        private static int pendingHybridTargetStat;
        private static int pendingHybridLuckDiff;
        private static int pendingHybridTraitRes;
        private static int pendingHybridBaseRes;

        private static DaggerfallEntity pendingBoWBreakdownTarget;
        private static BoWSaveBreakdown pendingBoWBreakdown;

        /// <summary>Gets the most recent player-involved spell-save snapshot.</summary>
        internal static LastSpellSaveSnapshot LastSpellSave => lastSpellSave;

        /// <summary>Gets or sets whether the Magic HUD panel needs to rebuild its formatted lines.</summary>
        internal static bool IsCacheDirty
        {
            get => cacheDirty;
            set => cacheDirty = value;
        }

        /// <summary>Gets the most recently consumed <c>SavingThrow</c> handler label.</summary>
        internal static string LastConsumedHandlerLabel { get; private set; }

        /// <summary>Records which formula layer evaluated <c>FormulaHelper.SavingThrow</c>.</summary>
        internal static void RecordSavingThrowHandler(string handlerLabel)
        {
            pendingSavingThrowHandler = handlerLabel;
        }

        /// <summary>Consumes and clears the pending <c>SavingThrow</c> handler label if recorded.</summary>
        internal static string ConsumePendingSavingThrowHandler()
        {
            LastConsumedHandlerLabel = pendingSavingThrowHandler;
            pendingSavingThrowHandler = null;
            return LastConsumedHandlerLabel;
        }

        /// <summary>
        /// Captures the <c>d100</c> roll and saving-throw threshold from CSF's vanilla saving-throw
        /// evaluation so non-magnitude effects display their exact <c>Roll vs Save</c> outcome.
        /// </summary>
        internal static void RecordClassicSavingThrowRoll(DaggerfallEntity target, int roll, int threshold)
        {
            pendingClassicBreakdownTarget = target;
            pendingClassicBreakdown = new SpellSaveBreakdown
            {
                HasClassicBreakdown = true,
                ClampedThreshold = threshold,
                HasRoll = true,
                Roll = roll
            };
        }

        /// <summary>
        /// Captures the full itemized factor breakdown from <see cref="VanillaSavingThrowEvaluator"/>
        /// for display in <see cref="CombatMagicHudFormatter"/>.
        /// </summary>
        internal static void RecordClassicSavingThrowBreakdown(DaggerfallEntity target, SpellSaveBreakdown breakdown)
        {
            pendingClassicBreakdownTarget = target;
            pendingClassicBreakdown = breakdown;
        }

        /// <summary>
        /// Records a custom material <c>PoisonDurationMultiplier</c> applied during <c>OnSavingThrow</c>.
        /// </summary>
        internal static void RecordPoisonDurationMultiplier(DaggerfallEntity target, float multiplier)
        {
            pendingPoisonMultTarget = target;
            pendingPoisonDurationMultiplier = multiplier;
        }

        /// <summary>
        /// Captures the <c>Hybrid (BoW + MightyMagick)</c> stat, Luck, and Bonus/Phobia resistance
        /// breakdown from <see cref="BattleOfWillsHybridEvaluator"/>.
        /// </summary>
        internal static void RecordHybridBoWBreakdown(
            DaggerfallEntity target,
            bool usesEndurance,
            int targetDefStat,
            int luckDiff,
            int enemyTraitResistance,
            int baseResistance)
        {
            pendingHybridTarget = target;
            pendingHybridUsesEndurance = usesEndurance;
            pendingHybridTargetStat = targetDefStat;
            pendingHybridLuckDiff = luckDiff;
            pendingHybridTraitRes = enemyTraitResistance;
            pendingHybridBaseRes = baseResistance;
        }

        /// <summary>
        /// Captures the reconstructed <see cref="BoWSaveBreakdown"/> from <see cref="BattleOfWillsCompat"/>.
        /// </summary>
        internal static void RecordBoWSavingThrowBreakdown(DaggerfallEntity target, BoWSaveBreakdown breakdown)
        {
            pendingBoWBreakdownTarget = target;
            pendingBoWBreakdown = breakdown;
        }

        /// <summary>
        /// Records a player-involved <c>SavingThrowSpellEffect</c> evaluation (either cast by the
        /// player or targeting the player).
        /// </summary>
        internal static void RecordPlayerInvolvedSpellSave(
            IEntityEffect sourceEffect,
            DaggerfallEntity target,
            DFCareer.Elements element,
            int upstreamPct,
            int postMatSavePct,
            int finalPct,
            int matSaveBonus,
            int flatElemDr,
            float elemMult,
            bool isDamageSpell = false,
            int baseDamageEst = 0,
            int finalDamageEst = 0,
            bool handledByMightyMagickFormula = false,
            string handlerLabel = ModCompatKeys.LABEL_VANILLA_DFU)
        {

            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null || target == null)
                return;

            DaggerfallEntity casterEntity = sourceEffect?.Caster?.Entity ?? sourceEffect?.ParentBundle?.caster?.Entity;
            bool isPlayerTarget = target == player;
            bool isPlayerCaster = casterEntity == player;
            if (!isPlayerTarget && !isPlayerCaster)
                return;

            string casterName = isPlayerCaster ? "You" : (casterEntity?.Name ?? "Environment");
            string targetName = isPlayerTarget ? "You" : (target.Name ?? "Target");
            string effectKey = !string.IsNullOrEmpty(sourceEffect?.Properties.Key)
                ? sourceEffect.Properties.Key
                : (sourceEffect?.GetType().Name ?? "SpellEffect");

            bool hasClassic = !handledByMightyMagickFormula && pendingClassicBreakdownTarget == target && pendingClassicBreakdown.HasClassicBreakdown;
            SpellSaveBreakdown classicBreakdown = hasClassic ? pendingClassicBreakdown : default(SpellSaveBreakdown);
            bool hasRoll = hasClassic && classicBreakdown.HasRoll;
            int classicRoll = hasRoll ? classicBreakdown.Roll : 0;
            int classicThreshold = hasClassic ? classicBreakdown.ClampedThreshold : 0;
            pendingClassicBreakdownTarget = null;

            float poisonDurMult = pendingPoisonMultTarget == target ? pendingPoisonDurationMultiplier : 1.0f;
            pendingPoisonMultTarget = null;
            pendingPoisonDurationMultiplier = 1.0f;

            int casterWill = casterEntity?.Stats != null ? casterEntity.Stats.LiveWillpower : BASELINE_WILLPOWER;
            int targetWill = target.Stats != null ? target.Stats.LiveWillpower : BASELINE_WILLPOWER;

            bool hasHybrid = pendingHybridTarget == target;
            bool hybridUsesEnd = hasHybrid && pendingHybridUsesEndurance;
            int hybridTargetStat = hasHybrid ? pendingHybridTargetStat : targetWill;
            int hybridLuckDiff = hasHybrid ? pendingHybridLuckDiff : 0;
            int hybridTraitRes = hasHybrid ? pendingHybridTraitRes : 0;
            int hybridBaseRes = hasHybrid ? pendingHybridBaseRes : 0;
            pendingHybridTarget = null;

            bool hasBoW = pendingBoWBreakdownTarget == target && pendingBoWBreakdown.HasBoWBreakdown;
            BoWSaveBreakdown bowBreakdown = hasBoW ? pendingBoWBreakdown : default(BoWSaveBreakdown);
            pendingBoWBreakdownTarget = null;

            spellSaveSequenceCounter++;
            lastSpellSave = new LastSpellSaveSnapshot
            {
                HasSnapshot = true,
                SequenceNumber = spellSaveSequenceCounter,
                IsPlayerCaster = isPlayerCaster,
                CasterName = casterName,
                TargetName = targetName,
                EffectKey = effectKey,
                Element = element,
                UpstreamPercent = upstreamPct,
                PostMatSavePercent = postMatSavePct,
                FinalPercent = finalPct,
                MaterialSaveBonus = matSaveBonus,
                FlatElementalDr = flatElemDr,
                ElementalMultiplier = elemMult,
                IsDamageSpell = isDamageSpell,
                BaseDamageEst = baseDamageEst,
                FinalDamageEst = finalDamageEst,
                SupportsMagnitude = sourceEffect != null && sourceEffect.Properties.SupportMagnitude,
                HandledByMightyMagickFormula = handledByMightyMagickFormula,
                HandlerLabel = !string.IsNullOrEmpty(handlerLabel) ? handlerLabel : ModCompatKeys.LABEL_VANILLA_DFU,
                HasClassicRoll = hasRoll,
                ClassicRoll = classicRoll,
                ClassicSaveThreshold = classicThreshold,
                ClassicBreakdown = classicBreakdown,
                CasterWillpower = casterWill,
                TargetWillpower = targetWill,
                MightyMagickMultiplier = handledByMightyMagickFormula ? MightyMagickCompat.SavingThrowMultiplier : 1.0f,
                PoisonDurationMultiplier = poisonDurMult,
                HasHybridBoWBreakdown = hasHybrid,
                UsesTargetEndurance = hybridUsesEnd,
                TargetDefenseStatValue = hybridTargetStat,
                LuckDifferential = hybridLuckDiff,
                EnemyTraitResistance = hybridTraitRes,
                HybridBaseResistance = hybridBaseRes,
                BoWBreakdown = bowBreakdown
            };
            cacheDirty = true;
        }

        /// <summary>
        /// Records a player-involved incumbent spell cast that merged into an already-active
        /// <see cref="IncumbentEffect"/> on <paramref name="target"/> without rolling a saving throw.
        /// </summary>
        internal static void RecordIncumbentAlreadyActive(LiveEffectBundle bundle, DaggerfallEntity target)
        {
            PlayerEntity player = GameManager.Instance?.PlayerEntity;
            if (player == null || target == null || bundle == null)
                return;

            DaggerfallEntity casterEntity = bundle.caster?.Entity;
            bool isPlayerTarget = target == player;
            bool isPlayerCaster = casterEntity == player;
            if (!isPlayerTarget && !isPlayerCaster)
                return;

            string casterName = isPlayerCaster ? "You" : (casterEntity?.Name ?? "Environment");
            string targetName = isPlayerTarget ? "You" : (target.Name ?? "Target");
            string bundleName = !string.IsNullOrEmpty(bundle.name) ? bundle.name : "Incumbent Spell";
            DFCareer.Elements mappedElement = bundle.elementType == ElementTypes.None
                ? DFCareer.Elements.None
                : (DFCareer.Elements)(int)bundle.elementType;

            bool alreadyActiveOnTarget = HasMatchingActiveBundleOnTarget(target, bundle);
            spellSaveSequenceCounter++;
            lastSpellSave = new LastSpellSaveSnapshot
            {
                HasSnapshot = true,
                SequenceNumber = spellSaveSequenceCounter,
                IsPlayerCaster = isPlayerCaster,
                IsAlreadyActiveMerge = alreadyActiveOnTarget,
                IsSpellChanceFailed = !alreadyActiveOnTarget,
                CasterName = casterName,
                TargetName = targetName,
                EffectKey = bundleName,
                Element = mappedElement
            };
            cacheDirty = true;
        }

        /// <summary>
        /// Tracks a player spell release from <see cref="EntityEffectManager.OnCastReadySpell"/> so
        /// cast-chance failures can be surfaced when DFU aborts before rolling a saving throw.
        /// </summary>
        internal static void NotifyPlayerCastReadySpell(EntityEffectBundle spell)
        {
            if (spell == null)
                return;

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CombatMagicTelemetryTracker.NotifyPlayerCastReadySpell: name='{spell.Settings.Name}', targetType={spell.Settings.TargetType}, frame={Time.frameCount}, seq={spellSaveSequenceCounter}.");

            if (spell.Settings.TargetType == TargetTypes.CasterOnly)
            {
                if (spellSaveSequenceCounter == seqAtCast)
                    RecordSpellChanceFailed(spell, "You");
                pendingCastSpell = null;
                pendingMissileImpactCheck = false;
                return;
            }
            pendingCastSpell = spell;
            seqAtCast = spellSaveSequenceCounter;
            frameAtCast = Time.frameCount;
            pendingMissileImpactCheck = false;
        }
        /// <summary>
        /// Marks that a <see cref="DaggerfallMissile"/> completed so <see cref="EvaluatePendingSpellChanceFailure"/>
        /// can verify whether a saving throw was rolled or the spell failed its cast chance.
        /// </summary>
        internal static void NotifyMissileCompleted()
        {
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CombatMagicTelemetryTracker.NotifyMissileCompleted: pending={(pendingCastSpell != null ? pendingCastSpell.Settings.Name : "null")}, frame={Time.frameCount}, seq={spellSaveSequenceCounter}.");
            if (pendingCastSpell == null)
                return;
            pendingMissileImpactCheck = true;
        }

        /// <summary>
        /// Lazily subscribes to <see cref="EntityEffectManager.OnCastReadySpell"/> and
        /// <see cref="DaggerfallMissile.OnComplete"/> across new games and save loads.
        /// </summary>
        internal static void EnsurePlayerCastListenerAttached()
        {
            if (!missileCompleteListenerAttached)
            {
                DaggerfallMissile.OnComplete -= NotifyMissileCompleted;
                DaggerfallMissile.OnComplete += NotifyMissileCompleted;
                missileCompleteListenerAttached = true;
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace("CombatMagicTelemetryTracker.EnsurePlayerCastListenerAttached: subscribed DaggerfallMissile.OnComplete.");
            }
            EntityEffectManager currentPlayerMgr = GameManager.Instance?.PlayerEffectManager;
            if (currentPlayerMgr == null || currentPlayerMgr == hookedPlayerEffectManager)
                return;
            if (hookedPlayerEffectManager != null)
                hookedPlayerEffectManager.OnCastReadySpell -= NotifyPlayerCastReadySpell;
            hookedPlayerEffectManager = currentPlayerMgr;
            hookedPlayerEffectManager.OnCastReadySpell -= NotifyPlayerCastReadySpell;
            hookedPlayerEffectManager.OnCastReadySpell += NotifyPlayerCastReadySpell;
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CombatMagicTelemetryTracker.EnsurePlayerCastListenerAttached: subscribed OnCastReadySpell (id={currentPlayerMgr.GetInstanceID()}).");
        }

        /// <summary>
        /// Checks whether a pending player spell release completed without rolling a saving throw
        /// or merging into an incumbent effect, recording a cast-chance failure if so.
        /// </summary>
        internal static void EvaluatePendingSpellChanceFailure()
        {
            EnsurePlayerCastListenerAttached();
            if (pendingCastSpell == null)
                return;
            if (spellSaveSequenceCounter != seqAtCast)
            {
                if (CustomSkillFrameworkMod.VerboseLogging)
                    CustomSkillFrameworkMod.LogTrace($"CombatMagicTelemetryTracker.EvaluatePendingSpellChanceFailure: resolved by save/merge (seq {seqAtCast} -> {spellSaveSequenceCounter}).");
                pendingCastSpell = null;
                pendingMissileImpactCheck = false;
                return;
            }
            bool touchCompletedWithoutMissile =
                pendingCastSpell.Settings.TargetType == TargetTypes.ByTouch &&
                Time.frameCount >= frameAtCast + TOUCH_CAST_FALLBACK_FRAMES;
            if (!pendingMissileImpactCheck && !touchCompletedWithoutMissile)
                return;
            bool hadMissileComplete = pendingMissileImpactCheck;
            EntityEffectBundle spell = pendingCastSpell;
            pendingCastSpell = null;
            pendingMissileImpactCheck = false;
            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"CombatMagicTelemetryTracker.EvaluatePendingSpellChanceFailure: recording SpellFailedToCast #{spellSaveSequenceCounter + 1} for '{spell.Settings.Name}' (missile={hadMissileComplete}, touch={touchCompletedWithoutMissile}).");
            RecordSpellChanceFailed(spell, "Target");
        }

        /// <summary>
        /// Clears stored spell-save snapshots and pending state between automated tests.
        /// </summary>
        internal static void ResetLastSpellSaveForTest()
        {
            lastSpellSave = default(LastSpellSaveSnapshot);
            pendingCastSpell = null;
            pendingMissileImpactCheck = false;
            cacheDirty = true;
        }

        private static bool HasMatchingActiveBundleOnTarget(DaggerfallEntity target, LiveEffectBundle incomingBundle)
        {
            EntityEffectManager effMgr = target?.EntityBehaviour?.GetComponent<EntityEffectManager>();
            LiveEffectBundle[] activeBundles = effMgr?.EffectBundles;
            if (activeBundles == null || activeBundles.Length == 0 || string.IsNullOrEmpty(incomingBundle?.name))
                return false;
            string incomingName = incomingBundle.name.TrimStart('!');
            for (int b = 0; b < activeBundles.Length; b++)
            {
                LiveEffectBundle active = activeBundles[b];
                if (active == null || active.liveEffects == null || active.liveEffects.Count == 0)
                    continue;
                if (!string.IsNullOrEmpty(active.name) &&
                string.Equals(active.name.TrimStart('!'), incomingName, StringComparison.OrdinalIgnoreCase))
                    return true;
                for (int l = 0; l < active.liveEffects.Count; l++)
                {
                    IEntityEffect fx = active.liveEffects[l];
                    if (fx == null)
                        continue;
                    if (string.Equals(fx.DisplayName, incomingName, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(fx.Key, incomingName, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            return false;
        }
        private static void RecordSpellChanceFailed(EntityEffectBundle spell, string targetName)
        {
            string spellName = !string.IsNullOrEmpty(spell.Settings.Name) ? spell.Settings.Name : "Spell";
            DFCareer.Elements mappedElement = spell.Settings.ElementType == ElementTypes.None
            ? DFCareer.Elements.None
            : (DFCareer.Elements)(int)spell.Settings.ElementType;
            spellSaveSequenceCounter++;
            lastSpellSave = new LastSpellSaveSnapshot
            {
                HasSnapshot = true,
                SequenceNumber = spellSaveSequenceCounter,
                IsPlayerCaster = true,
                IsSpellChanceFailed = true,
                CasterName = "You",
                TargetName = targetName,
                EffectKey = spellName,
                Element = mappedElement
            };
            cacheDirty = true;
        }
    }
}