using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Utility;

namespace CustomSkillFramework
{
    internal sealed class CustomMaterialTextProviderWrapper : ITextProvider
    {
        private readonly ITextProvider inner;

        private CustomMaterialTextProviderWrapper(ITextProvider inner)
        {
            this.inner = inner;
        }

        public static void EnsureInstalled()
        {
            if (!DaggerfallUnity.HasInstance || DaggerfallUnity.Instance.TextProvider == null)
                return;

            if (DaggerfallUnity.Instance.TextProvider is CustomMaterialTextProviderWrapper)
                return;

            DaggerfallUnity.Instance.TextProvider = new CustomMaterialTextProviderWrapper(DaggerfallUnity.Instance.TextProvider);
        }

        public string GetArmorMaterialName(ArmorMaterialTypes material)
        {
            if (CustomMaterialRegistry.HasAnyMaterials)
            {
                CustomMaterialDefinition mat = CustomMaterialRegistry.GetByValue((int)material);
                if (mat != null)
                    return mat.DisplayName ?? string.Empty;
            }

            return inner.GetArmorMaterialName(material);
        }

        public string GetWeaponMaterialName(WeaponMaterialTypes material)
        {
            if (CustomMaterialRegistry.HasAnyMaterials)
            {
                CustomMaterialDefinition mat = CustomMaterialRegistry.GetByValue((int)material);
                if (mat != null)
                    return mat.DisplayName ?? string.Empty;
            }

            return inner.GetWeaponMaterialName(material);
        }

        public TextFile.Token[] GetRSCTokens(int id) => inner.GetRSCTokens(id);
        public TextFile.Token[] GetRSCTokens(string id) => inner.GetRSCTokens(id);
        public TextFile.Token[] GetRandomTokens(int id, bool dfRand = false) => inner.GetRandomTokens(id, dfRand);
        public TextFile.Token[] CreateTokens(TextFile.Formatting formatting, params string[] lines) => inner.CreateTokens(formatting, lines);
        public string GetText(int id) => inner.GetText(id);
        public string GetRandomText(int id) => inner.GetRandomText(id);
        public string GetSkillName(DFCareer.Skills skill) => inner.GetSkillName(skill);
        public TextFile.Token[] GetSkillSummary(DFCareer.Skills skill, int startPosition) => inner.GetSkillSummary(skill, startPosition);
        public string GetStatName(DFCareer.Stats stat) => inner.GetStatName(stat);
        public string GetAbbreviatedStatName(DFCareer.Stats stat) => inner.GetAbbreviatedStatName(stat);
        public int GetStatDescriptionTextID(DFCareer.Stats stat) => inner.GetStatDescriptionTextID(stat);
        public string GetCustomEnemyName(int enemyId) => inner.GetCustomEnemyName(enemyId);
        public bool GetLocalizedString(string collection, string id, out string result) => inner.GetLocalizedString(collection, id, out result);
        public void EnableLocalizedStringDebug(bool enable) => inner.EnableLocalizedStringDebug(enable);
    }
}
