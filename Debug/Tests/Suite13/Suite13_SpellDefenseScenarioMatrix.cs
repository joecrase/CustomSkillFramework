using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.MagicAndEffects;

namespace CustomSkillFramework
{
    /// <summary>
    /// Bundles the live attacker, defender, and player entity references shared across
    /// <see cref="Suite13_SpellDefenseOrderTests"/> and <see cref="Suite13_SpellDefenseCascadeTests"/>.
    /// </summary>
    internal struct SpellDefenseArena
    {
        public PlayerEntity Player;
        public DaggerfallEntityBehaviour AtkBeh;
        public EnemyEntity AtkEnt;
        public EntityEffectManager AtkMgr;
        public DaggerfallEntityBehaviour DefBeh;
        public EnemyEntity DefEnt;
        public EntityEffectManager DefMgr;
    }

    /// <summary>
    /// Enumerates every Daggerfall Unity spell absorption source checked by
    /// <c>EntityEffectManager.TryAbsorption</c> (and future equipped-material absorption).
    /// </summary>
    internal enum AbsorptionVariant
    {
        None = 0,
        EffectBuff = 1,
        CareerAlways = 2,
        CareerInDarkness = 3,
        CareerInLight = 4,
        PersistentFlag = 5
    }

    /// <summary>
    /// Expected winning defense stage for a <see cref="DefenseScenarioCase"/> permutation.
    /// </summary>
    internal enum LayerOutcome
    {
        AbsorbedByL1 = 0,
        ReflectedByL2 = 1,
        ResistedByL3 = 2,
        EvaluatedByL4 = 3
    }

    /// <summary>
    /// Declarative descriptor representing a single permutation across Layers 1–4
    /// (absorption variant, Magicka headroom, time-of-day, reflection, resistance,
    /// attacker/defender custom material wards, bundle/target types, and 5-element sweep).
    /// </summary>
    internal struct DefenseScenarioCase
    {
        public string Name;
        public AbsorptionVariant Absorption;
        public int CustomCurMp;
        public bool IsNight;
        public int ReflectChance;
        public int ResistChance;
        public string DefenderArmorMat;
        public string AttackerArmorMat;
        public TargetTypes TargetType;
        public string EffectKey;
        public BundleTypes BundleType;
        public bool SweepAllFiveElements;
        public LayerOutcome ExpectedOutcome;
        public int MinExpectedLoss;
        public int MaxExpectedLoss;
    }

    /// <summary>
    /// Centralized permutation tables driving <see cref="Suite13_SpellDefenseOrderTests"/>
    /// so new absorption, reflection, resistance, or material ward combinations can be
    /// added as single rows without duplicating test setup or assertion code.
    /// </summary>
    internal static class Suite13_SpellDefenseScenarioMatrix
    {
        internal static readonly AbsorptionVariant[] AllActiveAbsorptionVariants =
        {
            AbsorptionVariant.EffectBuff,
            AbsorptionVariant.CareerAlways,
            AbsorptionVariant.CareerInDarkness,
            AbsorptionVariant.CareerInLight,
            AbsorptionVariant.PersistentFlag
        };

        /// <summary>
        /// Core single-layer, skip-condition, and stacked-priority permutations evaluated
        /// across all 5 elements (<c>Fire</c>, <c>Cold</c>, <c>Shock</c>, <c>Poison</c>, <c>Magic</c>).
        /// </summary>
        internal static readonly DefenseScenarioCase[] CoreLayerPermutations =
        {
            // Layer 1 Absorption with Magicka headroom (100/500) across all 5 elements
            new DefenseScenarioCase
            {
                Name = "L1_EffectBuff_Room_5Elem",
                Absorption = AbsorptionVariant.EffectBuff, CustomCurMp = 100, IsNight = true,
                DefenderArmorMat = Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_VULN,
                TargetType = TargetTypes.ByTouch, EffectKey = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH,
                BundleType = BundleTypes.Spell, SweepAllFiveElements = true, ExpectedOutcome = LayerOutcome.AbsorbedByL1
            },
            // Layer 1 Partial Magicka headroom (496/500 -> 4 SP free < 5 SP min cost) falls through to L4
            new DefenseScenarioCase
            {
                Name = "L1_EffectBuff_PartialMp_FallsToL4",
                Absorption = AbsorptionVariant.EffectBuff, CustomCurMp = 496, IsNight = true,
                DefenderArmorMat = Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_VULN,
                TargetType = TargetTypes.ByTouch, EffectKey = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH,
                BundleType = BundleTypes.Spell, SweepAllFiveElements = false, ExpectedOutcome = LayerOutcome.EvaluatedByL4,
                MinExpectedLoss = 45, MaxExpectedLoss = 60
            },
            // Layer 1 Full Magicka (500/500) skips L1 across all 5 elements -> L4 amplifies (-15 DR)
            new DefenseScenarioCase
            {
                Name = "L1_EffectBuff_FullMp_5Elem_FallsToL4",
                Absorption = AbsorptionVariant.EffectBuff, CustomCurMp = 500, IsNight = true,
                DefenderArmorMat = Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_VULN,
                TargetType = TargetTypes.ByTouch, EffectKey = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH,
                BundleType = BundleTypes.Spell, SweepAllFiveElements = true, ExpectedOutcome = LayerOutcome.EvaluatedByL4,
                MinExpectedLoss = 45, MaxExpectedLoss = 60
            },
            // Layer 2 Reflection across all 5 elements onto Caster's positive (+15 DR) & negative (-15 DR) wards
            new DefenseScenarioCase
            {
                Name = "L2_Reflect_5Elem_CasterPosDr",
                ReflectChance = 100,
                DefenderArmorMat = Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_VULN,
                AttackerArmorMat = Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_DR_WARD,
                TargetType = TargetTypes.SingleTargetAtRange, EffectKey = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH,
                BundleType = BundleTypes.Spell, SweepAllFiveElements = true, ExpectedOutcome = LayerOutcome.ReflectedByL2,
                MinExpectedLoss = 15, MaxExpectedLoss = 30
            },
            new DefenseScenarioCase
            {
                Name = "L2_Reflect_5Elem_CasterNegDr",
                ReflectChance = 100,
                DefenderArmorMat = Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_VULN,
                AttackerArmorMat = Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_VULN,
                TargetType = TargetTypes.SingleTargetAtRange, EffectKey = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH,
                BundleType = BundleTypes.Spell, SweepAllFiveElements = true, ExpectedOutcome = LayerOutcome.ReflectedByL2,
                MinExpectedLoss = 45, MaxExpectedLoss = 60
            },
            // Layer 3 Resistance across all 5 elements
            new DefenseScenarioCase
            {
                Name = "L3_Resist_5Elem_Hostile",
                ResistChance = 100,
                DefenderArmorMat = Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_VULN,
                TargetType = TargetTypes.ByTouch, EffectKey = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH,
                BundleType = BundleTypes.Spell, SweepAllFiveElements = true, ExpectedOutcome = LayerOutcome.ResistedByL3
            },
            // Stacked L1 + L2 + L3: L1 pre-empts L2/L3 across all 5 elements when MP room exists
            new DefenseScenarioCase
            {
                Name = "L1_Preempts_L2_L3_5Elem",
                Absorption = AbsorptionVariant.EffectBuff, CustomCurMp = 100, ReflectChance = 100, ResistChance = 100,
                DefenderArmorMat = Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_VULN,
                TargetType = TargetTypes.SingleTargetAtRange, EffectKey = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH,
                BundleType = BundleTypes.Spell, SweepAllFiveElements = true, ExpectedOutcome = LayerOutcome.AbsorbedByL1
            },
            // Stacked L1 (Full MP) + L2: L1 skips -> L2 reflects across all 5 elements
            new DefenseScenarioCase
            {
                Name = "L1_FullMp_SkipsTo_L2_5Elem",
                Absorption = AbsorptionVariant.EffectBuff, CustomCurMp = 500, ReflectChance = 100,
                DefenderArmorMat = Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_VULN,
                TargetType = TargetTypes.SingleTargetAtRange, EffectKey = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH,
                BundleType = BundleTypes.Spell, SweepAllFiveElements = true, ExpectedOutcome = LayerOutcome.ReflectedByL2,
                MinExpectedLoss = 30, MaxExpectedLoss = 40
            },
            // Stacked L1 (Full MP) + L3: L1 skips -> L3 resists across all 5 elements
            new DefenseScenarioCase
            {
                Name = "L1_FullMp_SkipsTo_L3_5Elem",
                Absorption = AbsorptionVariant.EffectBuff, CustomCurMp = 500, ResistChance = 100,
                DefenderArmorMat = Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_VULN,
                TargetType = TargetTypes.ByTouch, EffectKey = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH,
                BundleType = BundleTypes.Spell, SweepAllFiveElements = true, ExpectedOutcome = LayerOutcome.ResistedByL3
            },
            // Non-Spell bundle (Potion) bypasses L1 + L2 + L3 and hits L4 directly
            new DefenseScenarioCase
            {
                Name = "PotionBundle_Bypasses_L1_L2_L3_HitsL4",
                Absorption = AbsorptionVariant.EffectBuff, CustomCurMp = 100, ReflectChance = 100, ResistChance = 100,
                DefenderArmorMat = Suite13_MaterialCatalog.MAT_SDO_ALL_ELEM_VULN,
                TargetType = TargetTypes.ByTouch, EffectKey = CombatDomainKeys.SPELL_EFFECT_DAMAGE_HEALTH,
                BundleType = BundleTypes.Potion, SweepAllFiveElements = false, ExpectedOutcome = LayerOutcome.EvaluatedByL4,
                MinExpectedLoss = 45, MaxExpectedLoss = 60
            }
        };
    }
}
