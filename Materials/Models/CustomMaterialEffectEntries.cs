using System;

namespace CustomSkillFramework
{
    /// <summary>
    /// Declarative on-hit magic effect entry inside <see cref="CustomMaterialDefinition.OnHitEffects"/>.
    /// Supports any vanilla DFU <c>IEntityEffect</c> key as well as future custom magic school effect keys.
    /// </summary>
    /// <seealso cref="CustomMaterialDefinition"/>
    /// <seealso cref="CustomMaterialHitEffects"/>
    [Serializable]
    public class CustomMaterialOnHitEffect
    {
        /// <summary>DFU <c>IEntityEffect</c> key (e.g., <c>"Paralyze"</c>, <c>"Drain-Health"</c>, <c>"Silence"</c>).</summary>
        [DefinitionField(SaveFallback = true, RequireNonEmptyString = true)]
        public string EffectKey;

        /// <summary>Percentage chance (<c>0–100</c>) per damaging hit to inflict this effect.</summary>
        [DefinitionField(SaveFallback = true, MinInt = 0, MaxInt = 100)]
        public int Chance = 100;

        /// <summary>Base magnitude/potency passed to <c>EffectSettings</c>.</summary>
        [DefinitionField(SaveFallback = true, MinInt = 1)]
        public int Magnitude = 5;

        /// <summary>Base duration (in magic rounds) passed to <c>EffectSettings</c>.</summary>
        [DefinitionField(SaveFallback = true, MinInt = 1)]
        public int Duration = 1;

        /// <summary>When <see langword="true"/>, bypasses target saving throws on bundle assignment.</summary>
        [DefinitionField(SaveFallback = true)]
        public bool BypassSavingThrows = true;
    }

    /// <summary>
    /// Declarative constant/equipped magic effect entry inside <see cref="CustomMaterialDefinition.EquippedEffects"/>.
    /// Activated while an unbroken item of this material is equipped or held, and automatically
    /// removed when unequipped or broken (<c>currentCondition &lt;= 0</c>).
    /// </summary>
    /// <seealso cref="CustomMaterialDefinition"/>
    /// <seealso cref="CustomMaterialEquippedEffectSync"/>
    [Serializable]
    public class CustomMaterialEquippedEffect
    {
        /// <summary>DFU <c>IEntityEffect</c> key (e.g., <c>"Fortify-Strength"</c>, <c>"WaterBreathing"</c>, <c>"Levitate"</c>, <c>"SpellReflection"</c>).</summary>
        [DefinitionField(SaveFallback = true, RequireNonEmptyString = true)]
        public string EffectKey;

        /// <summary>Base magnitude/potency passed to <c>EffectSettings</c>.</summary>
        [DefinitionField(SaveFallback = true, MinInt = 1)]
        public int Magnitude = 5;

        /// <summary>Optional duration in magic rounds (<c>0</c> = continuous while equipped/held).</summary>
        [DefinitionField(SaveFallback = true, MinInt = 0)]
        public int Duration = 0;

        /// <summary>When <see langword="true"/>, activates only while the item is wielded in <c>RightHand</c> or <c>LeftHand</c>.</summary>
        [DefinitionField(SaveFallback = true)]
        public bool RequireWielded = false;

        /// <summary>When <see langword="false"/>, multiple equipped pieces of the same material activate this effect only once.</summary>
        [DefinitionField(SaveFallback = true)]
        public bool StackAcrossPieces = true;
    }
}
