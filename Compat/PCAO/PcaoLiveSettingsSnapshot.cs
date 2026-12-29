namespace CustomSkillFramework
{
    /// <summary>
    /// Captures and restores live <c>PhysicalCombatAndArmorOverhaul</c> static module properties
    /// and <see cref="PcaoReflectionCache"/> test overrides so <c>Suite 16</c> can toggle PCAO
    /// settings deterministically without mutating user settings permanently.
    /// </summary>
    internal struct PcaoLiveSettingsSnapshot
    {
        public bool HadLiveMod;
        public bool LiveArmorHitFormula;
        public bool LiveCritStrike;
        public bool LiveCondBasedEffect;
        public bool LiveSoftMatRequire;
        public bool LiveFadingEnchanted;
        public bool LiveArchery;

        public bool PrevTestOverride;
        public bool PrevTestArmorHitFormula;
        public bool PrevTestEquipmentDamage;
        public bool PrevTestCritStrike;
        public bool PrevTestCondBasedEffect;
        public bool PrevTestSoftMatRequire;
        public bool PrevTestFadingEnchanted;
        public bool PrevTestArchery;

        internal static PcaoLiveSettingsSnapshot Capture()
        {
            PcaoReflectionCache.Refresh();
            var snap = new PcaoLiveSettingsSnapshot
            {
                HadLiveMod = PcaoReflectionCache.HasLiveMod,
                PrevTestOverride = PcaoReflectionCache.TestOverrideActive,
                PrevTestArmorHitFormula = PcaoReflectionCache.TestArmorHitFormulaRedone,
                PrevTestEquipmentDamage = PcaoReflectionCache.TestEquipmentDamageEnhanced,
                PrevTestCritStrike = PcaoReflectionCache.TestCritStrikeModule,
                PrevTestCondBasedEffect = PcaoReflectionCache.TestCondBasedEffectModule,
                PrevTestSoftMatRequire = PcaoReflectionCache.TestSoftMatRequireModule,
                PrevTestFadingEnchanted = PcaoReflectionCache.TestFadingEnchantedItemsModule,
                PrevTestArchery = PcaoReflectionCache.TestArcheryModule
            };

            if (snap.HadLiveMod)
            {
                snap.LiveArmorHitFormula = PcaoReflectionCache.ReadLiveBoolProp(ModCompatKeys.PCAO_PROP_ARMOR_HIT_FORMULA_MODULE, false);
                snap.LiveCritStrike = PcaoReflectionCache.ReadLiveBoolProp(ModCompatKeys.PCAO_PROP_CRIT_STRIKE_MODULE, false);
                snap.LiveCondBasedEffect = PcaoReflectionCache.ReadLiveBoolProp(ModCompatKeys.PCAO_PROP_COND_BASED_EFFECT_MODULE, false);
                snap.LiveSoftMatRequire = PcaoReflectionCache.ReadLiveBoolProp(ModCompatKeys.PCAO_PROP_SOFT_MAT_REQUIRE_MODULE, false);
                snap.LiveFadingEnchanted = PcaoReflectionCache.ReadLiveBoolProp(ModCompatKeys.PCAO_PROP_FADING_ENCHANTED_MODULE, false);
                snap.LiveArchery = PcaoReflectionCache.ReadLiveBoolProp(ModCompatKeys.PCAO_PROP_ARCHERY_MODULE, false);
            }
            return snap;
        }

        internal static void Apply(
            bool armorHitFormula,
            bool critStrike,
            bool condBasedEffect,
            bool softMatRequire,
            bool fadingEnchanted,
            bool archery = false)
        {
            if (PcaoReflectionCache.HasLiveMod)
            {
                PcaoReflectionCache.TestOverrideActive = false;
                PcaoReflectionCache.WriteLiveBoolProp(ModCompatKeys.PCAO_PROP_ARMOR_HIT_FORMULA_MODULE, armorHitFormula);
                PcaoReflectionCache.WriteLiveBoolProp(ModCompatKeys.PCAO_PROP_CRIT_STRIKE_MODULE, critStrike);
                PcaoReflectionCache.WriteLiveBoolProp(ModCompatKeys.PCAO_PROP_COND_BASED_EFFECT_MODULE, condBasedEffect);
                PcaoReflectionCache.WriteLiveBoolProp(ModCompatKeys.PCAO_PROP_SOFT_MAT_REQUIRE_MODULE, softMatRequire);
                PcaoReflectionCache.WriteLiveBoolProp(ModCompatKeys.PCAO_PROP_FADING_ENCHANTED_MODULE, fadingEnchanted);
                PcaoReflectionCache.WriteLiveBoolProp(ModCompatKeys.PCAO_PROP_ARCHERY_MODULE, archery);
            }
            else
            {
                PcaoReflectionCache.TestOverrideActive = true;
                PcaoReflectionCache.TestArmorHitFormulaRedone = armorHitFormula;
                PcaoReflectionCache.TestEquipmentDamageEnhanced = true;
                PcaoReflectionCache.TestCritStrikeModule = critStrike;
                PcaoReflectionCache.TestCondBasedEffectModule = condBasedEffect;
                PcaoReflectionCache.TestSoftMatRequireModule = softMatRequire;
                PcaoReflectionCache.TestFadingEnchantedItemsModule = fadingEnchanted;
                PcaoReflectionCache.TestArcheryModule = archery;
            }
        }

        internal void Restore()
        {
            if (HadLiveMod)
            {
                PcaoReflectionCache.WriteLiveBoolProp(ModCompatKeys.PCAO_PROP_ARMOR_HIT_FORMULA_MODULE, LiveArmorHitFormula);
                PcaoReflectionCache.WriteLiveBoolProp(ModCompatKeys.PCAO_PROP_CRIT_STRIKE_MODULE, LiveCritStrike);
                PcaoReflectionCache.WriteLiveBoolProp(ModCompatKeys.PCAO_PROP_COND_BASED_EFFECT_MODULE, LiveCondBasedEffect);
                PcaoReflectionCache.WriteLiveBoolProp(ModCompatKeys.PCAO_PROP_SOFT_MAT_REQUIRE_MODULE, LiveSoftMatRequire);
                PcaoReflectionCache.WriteLiveBoolProp(ModCompatKeys.PCAO_PROP_FADING_ENCHANTED_MODULE, LiveFadingEnchanted);
                PcaoReflectionCache.WriteLiveBoolProp(ModCompatKeys.PCAO_PROP_ARCHERY_MODULE, LiveArchery);
            }
            PcaoReflectionCache.TestOverrideActive = PrevTestOverride;
            PcaoReflectionCache.TestArmorHitFormulaRedone = PrevTestArmorHitFormula;
            PcaoReflectionCache.TestEquipmentDamageEnhanced = PrevTestEquipmentDamage;
            PcaoReflectionCache.TestCritStrikeModule = PrevTestCritStrike;
            PcaoReflectionCache.TestCondBasedEffectModule = PrevTestCondBasedEffect;
            PcaoReflectionCache.TestSoftMatRequireModule = PrevTestSoftMatRequire;
            PcaoReflectionCache.TestFadingEnchantedItemsModule = PrevTestFadingEnchanted;
            PcaoReflectionCache.TestArcheryModule = PrevTestArchery;
        }
    }
}
