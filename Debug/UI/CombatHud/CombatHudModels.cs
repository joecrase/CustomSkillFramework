namespace CustomSkillFramework
{
    /// <summary>
    /// Captures complete accuracy, damage, material, and post-hit effect telemetry for the player's
    /// most recent melee or ranged attack, rendered by <see cref="CombatToHitHudOverlay"/>.
    /// </summary>
    /// <seealso cref="LastEnemyAttackSnapshot"/>
    /// <seealso cref="CombatHudFormatter"/>
    public struct LastPlayerAttackSnapshot
    {
        public bool HasAttack;
        public bool IsIneffectiveMaterial;
        public string RequiredMaterialTier;
        public string TargetName;
        public string WeaponName;
        public string SwingDirection;
        public int SwingToHitMod;
        public int SwingDamageMod;
        public int BodyPart;
        public int PreSwingPreAcChance;
        public int TargetArmorMod;
        public string ArmorFormulaProvider;
        public int MaterialTargetToHitMod;
        public int WeaponVsTargetHitMod;
        public string WeaponMatSource;
        public int DefenderEvadeHitMod;
        public int DefenderTargetEvadeHitMod;
        public int DefenderWeaponTypeEvadeHitMod;
        public int DefenderWeaponMatEvadeHitMod;
        public string DefenderArmorSource;
        public int WeaponAdjHitDelta;
        public string WeaponAdjHitProvider;
        public string SuccessfulHitProvider;
        public int BackstabMod;
        public bool BackstabTriggered;
        public int AdrenalineMod;
        public bool CritStrikeRolled;
        public int CritStrikeMod;
        public int FinalClampedChance;
        public int RolledValue;
        public bool IsHit;
        public int StrengthDamageMod;
        public int MaterialDamageMod;
        public int ProfAndRaceDamageMod;
        public int TargetBonusDamageMod;
        public int CustomMaterialVsDamage;
        public string CustomMaterialName;
        public int DefenderDamageReduction;
        public int DefenderFlatDamageReduction;
        public int DefenderTargetDamageReduction;
        public int DefenderWeaponTypeDamageReduction;
        public int DefenderWeaponMatDamageReduction;
        public string DefenderArmorSourceDamage;
        public bool IsSkeletonEdgedHalf;
        public bool IsSkeletonSilverDouble;
        public bool TierBypassedByMaterial;
        public bool PoisonSuppressedByMaterial;
        public string CustomPropsAwareness;
        public string OnHitPoisonName;
        public bool OnHitPoisonSucceeded;
        public string OnHitEffectName;
        public bool OnHitEffectSucceeded;
        public int SvaArmorAbsorption;
        public int ExternalDamageDelta;
        public string ExternalDamageProvider;
        public int DamageDealt;

        /// <summary>
        /// Populates all defender damage-reduction breakdown fields from a resolved
        /// <see cref="CustomMaterialDefenseResolver.PhysicalDefenseBreakdown"/>.
        /// </summary>
        /// <param name="breakdown">The physical defense breakdown evaluated for the defender.</param>
        internal void ApplyDamageDefenseBreakdown(CustomMaterialDefenseResolver.PhysicalDefenseBreakdown breakdown)
        {
            DefenderDamageReduction = breakdown.TotalDamageReduction;
            DefenderFlatDamageReduction = breakdown.FlatDamageReduction;
            DefenderTargetDamageReduction = breakdown.TargetDamageReduction;
            DefenderWeaponTypeDamageReduction = breakdown.WeaponTypeDamageReduction;
            DefenderWeaponMatDamageReduction = breakdown.WeaponMaterialDamageReduction;
            DefenderArmorSourceDamage = breakdown.ContributingMaterials;
        }
    }

    /// <summary>
    /// Captures complete accuracy, reflexes, damage, custom-armor mitigation, and hook telemetry
    /// for the most recent enemy attack against the player, rendered by <see cref="CombatIncomingHudOverlay"/>.
    /// </summary>
    /// <seealso cref="LastPlayerAttackSnapshot"/>
    /// <seealso cref="CombatIncomingHudFormatter"/>
    public struct LastEnemyAttackSnapshot
    {
        public bool HasAttack;
        public bool IsIneffectiveMaterial;
        public string RequiredMaterialTier;
        public string AttackerName;
        public string AttackSourceName;
        public string EnemyWeaponMatSource;
        public bool IsMonsterMultiAttack;
        public int MonsterAttackCount;
        public int MonsterHitsLanded;
        public string MonsterSlotRollSummary;
        public string MonsterSlotDamageSummary;
        public string PlayerReflexesLabel;
        public int PlayerReflexesChance;
        public bool EvadedByReflexes;
        public int BodyPart;
        public int PreAcHitChance;
        public string AttackerSkillName;
        public int AttackerSkillValue;
        public int AttackerEnchantHitMod;
        public int AgiDiffHitMod;
        public int LuckDiffHitMod;
        public int PlayerDodgeHitMod;
        public int BaseAdjustmentHitMod;
        public int AdrenalineHitMod;
        public int WeaponMaterialHitMod;
        public int EnemyWeaponVsTargetHitMod;
        public int PlayerArmorRollMod;
        public string ArmorFormulaProvider;
        public int PlayerAvoidHitBioMod;
        public int PlayerEvadeHitMod;
        public int PlayerTargetEvadeHitMod;
        public int PlayerWeaponTypeEvadeHitMod;
        public int PlayerWeaponMatEvadeHitMod;
        public string PlayerArmorSource;
        public int WeaponAdjHitDelta;
        public string WeaponAdjHitProvider;
        public string SuccessfulHitProvider;
        public int FinalClampedChance;
        public int RolledValue;
        public bool IsHit;
        public int AttackerStrengthDamageMod;
        public int WeaponMaterialDamageMod;
        public int EnemyCareerVsPlayerDamageMod;
        public int EnemyWeaponVsPlayerDamageMod;
        public int PlayerDamageReduction;
        public int PlayerFlatDamageReduction;
        public int PlayerTargetDamageReduction;
        public int PlayerWeaponTypeDamageReduction;
        public int PlayerWeaponMatDamageReduction;
        public string PlayerArmorSourceDamage;
        public int SvaArmorAbsorption;
        public string CustomPropsAwareness;
        public int ExternalDamageDelta;
        public string ExternalDamageProvider;
        public int DamageDealt;

        /// <summary>
        /// Populates all player armor evasion and damage-reduction breakdown fields from a resolved
        /// <see cref="CustomMaterialDefenseResolver.PhysicalDefenseBreakdown"/>.
        /// </summary>
        /// <param name="breakdown">The physical defense breakdown evaluated for the player's equipped armor.</param>
        internal void ApplyPlayerDefenseBreakdown(CustomMaterialDefenseResolver.PhysicalDefenseBreakdown breakdown)
        {
            PlayerEvadeHitMod = breakdown.TotalToHitMod;
            PlayerTargetEvadeHitMod = breakdown.TargetToHitMod;
            PlayerWeaponTypeEvadeHitMod = breakdown.WeaponTypeToHitMod;
            PlayerWeaponMatEvadeHitMod = breakdown.WeaponMaterialToHitMod;
            PlayerArmorSource = breakdown.ContributingMaterials;

            PlayerDamageReduction = breakdown.TotalDamageReduction;
            PlayerFlatDamageReduction = breakdown.FlatDamageReduction;
            PlayerTargetDamageReduction = breakdown.TargetDamageReduction;
            PlayerWeaponTypeDamageReduction = breakdown.WeaponTypeDamageReduction;
            PlayerWeaponMatDamageReduction = breakdown.WeaponMaterialDamageReduction;
            PlayerArmorSourceDamage = breakdown.ContributingMaterials;
        }
    }

    /// <summary>
    /// Identifies why a classic saving throw resolved to immediate <c>0%</c> immunity without a <c>d100</c> roll.
    /// </summary>
    internal enum SpellImmunityReason
    {
        None = 0,
        NativeResistFlag = 1,
        RacialImmunity = 2,
        ThresholdCap = 3
    }

    /// <summary>
    /// Captures the itemized factor stack behind a classic <c>SavingThrow</c> evaluation
    /// (Base 50, Racial, Career tolerance, Biography, active effect resistance, <c>MagicResist</c>,
    /// custom material save bonus, clamped threshold, and <c>d100</c> roll).
    /// </summary>
    internal struct SpellSaveBreakdown
    {
        public bool HasClassicBreakdown;
        public SpellImmunityReason ImmunityReason;
        public int NativeResistChance;
        public int BaseThreshold;
        public int RacialMod;
        public int CareerToleranceMod;
        public int BiographyMod;
        public int BaseResistanceMod;
        public int MaterialSaveBonus;
        public int MagicResistMod;
        public int UnclampedThreshold;
        public int ClampedThreshold;
        public bool HasRoll;
        public int Roll;
    }

    /// <summary>
    /// Captures the itemized factor stack behind a <c>SphincterVision Battle of Wills</c>
    /// (<c>svSavingThrow</c>) evaluation, including opposed Willpower/Endurance, Luck differential,
    /// <c>Bonus to Hit</c>/<c>Phobia</c> traits, custom material save bonus, and threshold clamping.
    /// </summary>
    internal struct BoWSaveBreakdown
    {
        public bool HasBoWBreakdown;
        public SpellImmunityReason ImmunityReason;
        public int NativeResistChance;
        public bool UsesTargetEndurance;
        public int TargetStatValue;
        public int TargetStatSelfMod;
        public int CasterWillpower;
        public int OpposedStatMod;
        public int TargetLuck;
        public int CasterLuck;
        public int LuckDifferential;
        public int BaseThreshold;
        public int RacialMod;
        public int CareerToleranceMod;
        public int BiographyMod;
        public int BaseResistanceMod;
        public int EnemyTraitMod;
        public int MaterialSaveBonus;
        public int UnclampedThreshold;
        public int ClampedThreshold;
    }
}
