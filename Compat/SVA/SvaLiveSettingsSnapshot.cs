namespace CustomSkillFramework
{
    /// <summary>
    /// Parameter object encapsulating <c>SphincterVision Attacks!</c> (<c>SVA</c>) setting toggles
    /// for <see cref="SvaLiveSettingsSnapshot.Apply"/> so test callers remain self-documenting
    /// without 8-argument positional calls.
    /// </summary>
    /// <seealso cref="SvaLiveSettingsSnapshot"/>
    internal struct SvaTestSettingsPreset
    {
        internal const float DEFAULT_DAMAGE_MULTIPLIER = 1.0f;
        internal const int DEFAULT_ENEMY_SKILL = 18;

        public float PlayerDamage;
        public float EnemyDamage;
        public int EnemySkill;
        public bool MonsterCriticals;
        public bool AlwaysHit;
        public bool MaxDmgCrit;
        public bool MaterialsAccuracy;
        public bool SkilledPoison;

        /// <summary>
        /// Returns baseline neutral SVA test settings (<c>1.0x</c> damage, <c>EnemySkill=18</c>, all toggles off).
        /// </summary>
        internal static SvaTestSettingsPreset CreateNeutral()
        {
            return new SvaTestSettingsPreset
            {
                PlayerDamage = DEFAULT_DAMAGE_MULTIPLIER,
                EnemyDamage = DEFAULT_DAMAGE_MULTIPLIER,
                EnemySkill = DEFAULT_ENEMY_SKILL
            };
        }

        /// <summary>
        /// Returns neutral SVA test settings with <c>AlwaysHit = true</c> so combat tests hit deterministically.
        /// </summary>
        internal static SvaTestSettingsPreset CreateAlwaysHit()
        {
            SvaTestSettingsPreset preset = CreateNeutral();
            preset.AlwaysHit = true;
            return preset;
        }
    }

    /// <summary>
    /// Captures and restores live <c>CombatTweaksMod.CombatTweaks</c> settings and
    /// <see cref="SvaReflectionCache"/> test overrides so automated regression suites can verify
    /// both the vanilla SVA pipeline and custom-material <see cref="SvaAttackPipeline"/>
    /// across every SVA setting toggle without mutating user settings permanently.
    /// </summary>
    /// <seealso cref="SvaTestSettingsPreset"/>
    /// <seealso cref="SvaReflectionCache"/>
    internal struct SvaLiveSettingsSnapshot
    {
        public bool HadLiveMod;
        public float LivePlayerDamage;
        public float LiveEnemyDamage;
        public int LiveEnemySkill;
        public bool LiveMonsterCriticals;
        public bool LiveAlwaysHit;
        public bool LiveMaxDmgCrit;
        public bool LiveMaterialsAccuracy;
        public bool LiveSkilledPoison;

        public bool PrevTestOverride;
        public float PrevTestPlayerDamage;
        public float PrevTestEnemyDamage;
        public int PrevTestEnemySkill;
        public bool PrevTestMonsterCriticals;
        public bool PrevTestAlwaysHit;
        public bool PrevTestMaxDmgCrit;
        public bool PrevTestMaterialsAccuracy;
        public bool PrevTestSkilledPoison;

        /// <summary>
        /// Captures the current live <c>CombatTweaks</c> fields and <see cref="SvaReflectionCache"/> overrides.
        /// </summary>
        /// <returns>Snapshot that can be passed to <see cref="Restore"/> inside a <c>finally</c> block.</returns>
        internal static SvaLiveSettingsSnapshot Capture()
        {
            SvaReflectionCache.Refresh();
            var snap = new SvaLiveSettingsSnapshot
            {
                HadLiveMod = SvaReflectionCache.HasLiveMod,
                PrevTestOverride = SvaReflectionCache.TestOverrideActive,
                PrevTestPlayerDamage = SvaReflectionCache.TestPlayerDamage,
                PrevTestEnemyDamage = SvaReflectionCache.TestEnemyDamage,
                PrevTestEnemySkill = SvaReflectionCache.TestEnemySkill,
                PrevTestMonsterCriticals = SvaReflectionCache.TestMonsterCriticals,
                PrevTestAlwaysHit = SvaReflectionCache.TestAlwaysHit,
                PrevTestMaxDmgCrit = SvaReflectionCache.TestMaxDmgCrit,
                PrevTestMaterialsAccuracy = SvaReflectionCache.TestMaterialsAccuracy,
                PrevTestSkilledPoison = SvaReflectionCache.TestSkilledPoison
            };

            if (snap.HadLiveMod)
            {
                snap.LivePlayerDamage = SvaReflectionCache.ReadLiveFloat(ModCompatKeys.SVA_FIELD_PLAYER_DAMAGE, SvaTestSettingsPreset.DEFAULT_DAMAGE_MULTIPLIER);
                snap.LiveEnemyDamage = SvaReflectionCache.ReadLiveFloat(ModCompatKeys.SVA_FIELD_ENEMY_DAMAGE, SvaTestSettingsPreset.DEFAULT_DAMAGE_MULTIPLIER);
                snap.LiveEnemySkill = SvaReflectionCache.ReadLiveInt(ModCompatKeys.SVA_FIELD_ENEMY_SKILL, SvaTestSettingsPreset.DEFAULT_ENEMY_SKILL);
                snap.LiveMonsterCriticals = SvaReflectionCache.ReadLiveBool(ModCompatKeys.SVA_FIELD_MONSTER_CRITICALS, false);
                snap.LiveAlwaysHit = SvaReflectionCache.ReadLiveBool(ModCompatKeys.SVA_FIELD_ALWAYS_HIT, false);
                snap.LiveMaxDmgCrit = SvaReflectionCache.ReadLiveBool(ModCompatKeys.SVA_FIELD_MAX_DMG_CRIT, true);
                snap.LiveMaterialsAccuracy = SvaReflectionCache.ReadLiveBool(ModCompatKeys.SVA_FIELD_MATERIALS_ACCURACY, false);
                snap.LiveSkilledPoison = SvaReflectionCache.ReadLiveBool(ModCompatKeys.SVA_FIELD_SKILLED_POISON, true);
            }

            if (CustomSkillFrameworkMod.VerboseLogging)
                CustomSkillFrameworkMod.LogTrace($"SvaLiveSettingsSnapshot.Capture: hadLiveMod={snap.HadLiveMod}, prevTestOverride={snap.PrevTestOverride}.");

            return snap;
        }

        /// <summary>
        /// Applies <paramref name="settings"/> to the live <c>CombatTweaks</c> instance (when installed)
        /// or to <see cref="SvaReflectionCache"/> test overrides (when absent).
        /// </summary>
        /// <param name="settings">SVA setting preset to activate.</param>
        internal static void Apply(in SvaTestSettingsPreset settings)
        {
            if (SvaReflectionCache.HasLiveMod)
            {
                SvaReflectionCache.TestOverrideActive = false;
                WriteLiveSettings(in settings);
            }
            else
            {
                SvaReflectionCache.TestOverrideActive = true;
                WriteTestOverrides(in settings);
            }
        }

        /// <summary>
        /// Restores live <c>CombatTweaks</c> settings and <see cref="SvaReflectionCache"/> test overrides
        /// to the exact state captured by <see cref="Capture"/>.
        /// </summary>
        internal void Restore()
        {
            if (HadLiveMod)
            {
                var liveSettings = new SvaTestSettingsPreset
                {
                    PlayerDamage = LivePlayerDamage,
                    EnemyDamage = LiveEnemyDamage,
                    EnemySkill = LiveEnemySkill,
                    MonsterCriticals = LiveMonsterCriticals,
                    AlwaysHit = LiveAlwaysHit,
                    MaxDmgCrit = LiveMaxDmgCrit,
                    MaterialsAccuracy = LiveMaterialsAccuracy,
                    SkilledPoison = LiveSkilledPoison
                };
                WriteLiveSettings(in liveSettings);
            }

            SvaReflectionCache.TestOverrideActive = PrevTestOverride;
            SvaReflectionCache.TestPlayerDamage = PrevTestPlayerDamage;
            SvaReflectionCache.TestEnemyDamage = PrevTestEnemyDamage;
            SvaReflectionCache.TestEnemySkill = PrevTestEnemySkill;
            SvaReflectionCache.TestMonsterCriticals = PrevTestMonsterCriticals;
            SvaReflectionCache.TestAlwaysHit = PrevTestAlwaysHit;
            SvaReflectionCache.TestMaxDmgCrit = PrevTestMaxDmgCrit;
            SvaReflectionCache.TestMaterialsAccuracy = PrevTestMaterialsAccuracy;
            SvaReflectionCache.TestSkilledPoison = PrevTestSkilledPoison;
        }

        private static void WriteLiveSettings(in SvaTestSettingsPreset settings)
        {
            SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_PLAYER_DAMAGE, settings.PlayerDamage);
            SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_ENEMY_DAMAGE, settings.EnemyDamage);
            SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_ENEMY_SKILL, settings.EnemySkill);
            SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_MONSTER_CRITICALS, settings.MonsterCriticals);
            SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_ALWAYS_HIT, settings.AlwaysHit);
            SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_MAX_DMG_CRIT, settings.MaxDmgCrit);
            SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_MATERIALS_ACCURACY, settings.MaterialsAccuracy);
            SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_SKILLED_POISON, settings.SkilledPoison);
        }

        private static void WriteTestOverrides(in SvaTestSettingsPreset settings)
        {
            SvaReflectionCache.TestPlayerDamage = settings.PlayerDamage;
            SvaReflectionCache.TestEnemyDamage = settings.EnemyDamage;
            SvaReflectionCache.TestEnemySkill = settings.EnemySkill;
            SvaReflectionCache.TestMonsterCriticals = settings.MonsterCriticals;
            SvaReflectionCache.TestAlwaysHit = settings.AlwaysHit;
            SvaReflectionCache.TestMaxDmgCrit = settings.MaxDmgCrit;
            SvaReflectionCache.TestMaterialsAccuracy = settings.MaterialsAccuracy;
            SvaReflectionCache.TestSkilledPoison = settings.SkilledPoison;
        }
    }
}
