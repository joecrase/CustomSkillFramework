using System.Reflection;

namespace CustomSkillFramework
{
    /// <summary>
    /// Captures and restores live <c>CombatTweaksMod.CombatTweaks</c> settings and
    /// <see cref="SvaReflectionCache"/> test overrides so <c>Suite 15J</c> can verify
    /// both the vanilla SVA pipeline and custom-material <see cref="SvaAttackPipeline"/>
    /// across every SVA setting toggle without mutating user settings permanently.
    /// </summary>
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
                snap.LivePlayerDamage = SvaReflectionCache.ReadLiveFloat(ModCompatKeys.SVA_FIELD_PLAYER_DAMAGE, 1f);
                snap.LiveEnemyDamage = SvaReflectionCache.ReadLiveFloat(ModCompatKeys.SVA_FIELD_ENEMY_DAMAGE, 1f);
                snap.LiveEnemySkill = SvaReflectionCache.ReadLiveInt(ModCompatKeys.SVA_FIELD_ENEMY_SKILL, 18);
                snap.LiveMonsterCriticals = SvaReflectionCache.ReadLiveBool(ModCompatKeys.SVA_FIELD_MONSTER_CRITICALS, false);
                snap.LiveAlwaysHit = SvaReflectionCache.ReadLiveBool(ModCompatKeys.SVA_FIELD_ALWAYS_HIT, false);
                snap.LiveMaxDmgCrit = SvaReflectionCache.ReadLiveBool(ModCompatKeys.SVA_FIELD_MAX_DMG_CRIT, true);
                snap.LiveMaterialsAccuracy = SvaReflectionCache.ReadLiveBool(ModCompatKeys.SVA_FIELD_MATERIALS_ACCURACY, false);
                snap.LiveSkilledPoison = SvaReflectionCache.ReadLiveBool(ModCompatKeys.SVA_FIELD_SKILLED_POISON, true);
            }
            return snap;
        }

        internal static void Apply(
            float playerDamage,
            float enemyDamage,
            int enemySkill,
            bool monsterCriticals,
            bool alwaysHit,
            bool maxDmgCrit,
            bool materialsAccuracy,
            bool skilledPoison)
        {
            if (SvaReflectionCache.HasLiveMod)
            {
                SvaReflectionCache.TestOverrideActive = false;
                SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_PLAYER_DAMAGE, playerDamage);
                SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_ENEMY_DAMAGE, enemyDamage);
                SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_ENEMY_SKILL, enemySkill);
                SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_MONSTER_CRITICALS, monsterCriticals);
                SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_ALWAYS_HIT, alwaysHit);
                SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_MAX_DMG_CRIT, maxDmgCrit);
                SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_MATERIALS_ACCURACY, materialsAccuracy);
                SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_SKILLED_POISON, skilledPoison);
            }
            else
            {
                SvaReflectionCache.TestOverrideActive = true;
                SvaReflectionCache.TestPlayerDamage = playerDamage;
                SvaReflectionCache.TestEnemyDamage = enemyDamage;
                SvaReflectionCache.TestEnemySkill = enemySkill;
                SvaReflectionCache.TestMonsterCriticals = monsterCriticals;
                SvaReflectionCache.TestAlwaysHit = alwaysHit;
                SvaReflectionCache.TestMaxDmgCrit = maxDmgCrit;
                SvaReflectionCache.TestMaterialsAccuracy = materialsAccuracy;
                SvaReflectionCache.TestSkilledPoison = skilledPoison;
            }
        }

        internal void Restore()
        {
            if (HadLiveMod)
            {
                SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_PLAYER_DAMAGE, LivePlayerDamage);
                SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_ENEMY_DAMAGE, LiveEnemyDamage);
                SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_ENEMY_SKILL, LiveEnemySkill);
                SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_MONSTER_CRITICALS, LiveMonsterCriticals);
                SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_ALWAYS_HIT, LiveAlwaysHit);
                SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_MAX_DMG_CRIT, LiveMaxDmgCrit);
                SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_MATERIALS_ACCURACY, LiveMaterialsAccuracy);
                SvaReflectionCache.WriteLiveSetting(ModCompatKeys.SVA_FIELD_SKILLED_POISON, LiveSkilledPoison);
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
    }
}
