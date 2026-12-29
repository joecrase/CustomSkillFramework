using System.Collections.Generic;

namespace CustomSkillFramework
{
    /// <summary>
    /// Applies partial dictionary field updates onto an existing registered <see cref="CustomMaterialDefinition"/>.
    /// </summary>
    /// <seealso cref="CustomMaterialParser"/>
    internal static class CustomMaterialUpdater
    {
        /// <summary>
        /// Updates only the fields explicitly present in <paramref name="dict"/> on <paramref name="def"/>.
        /// </summary>
        public static void ApplyPartialUpdate(CustomMaterialDefinition def, Dictionary<string, object> dict)
        {
            if (def == null || dict == null)
                return;

            DefinitionFieldMapper<CustomMaterialDefinition>.ApplyFromDictionary(def, dict, isPartialUpdate: true);
        }
    }
}
