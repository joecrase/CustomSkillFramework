using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace CustomSkillFramework
{
    [Serializable]
    public class CustomSkillSaveDataBlob
    {
        public List<CustomSkillState> States = new List<CustomSkillState>();
        public List<DFCareer.Skills> PlaceholderCareerSkills = new List<DFCareer.Skills>();
        public List<DFCareer.Skills> LegacyBackfilledCareerSkills = new List<DFCareer.Skills>();
        public List<ItemCustomSkillEnchantment> ItemEnchantments = new List<ItemCustomSkillEnchantment>();
        public List<SerializedMaterialFallback> MaterialFallbacks = new List<SerializedMaterialFallback>();
    }


    public class CustomSkillSaveData : IHasModSaveData
    {
        public Type SaveDataType => typeof(CustomSkillSaveDataBlob);

        public object NewSaveData()
        {
            CustomSkillFrameworkMod.LogTrace("CustomSkillSaveData.NewSaveData: enter.");
            CustomSkillRegistry.ImportActiveStates(null);
            CharacterCreationStaging.SetPlaceholderCareerSkills(null);
            CharacterCreationStaging.SetLegacyBackfilledCareerSkills(null);
            CustomSkillAdvancementSystem.ResetCycleTracking();
            CustomSkillModifierSystem.ClearAll();
            CustomSkillEnchantmentRegistry.ImportAll(null);
            CustomMaterialFallbackSerializer.ImportMaterialFallbacks(null);
            var blob = new CustomSkillSaveDataBlob();
            CustomSkillFrameworkMod.LogTrace("CustomSkillSaveData.NewSaveData: exit (clean save blob created).");
            return blob;
        }



        public object GetSaveData()
        {
            CustomSkillFrameworkMod.LogTrace("CustomSkillSaveData.GetSaveData: enter.");
            var blob = new CustomSkillSaveDataBlob
            {
                States = CustomSkillRegistry.ExportActiveStates(),
                PlaceholderCareerSkills = CharacterCreationStaging.ExportPlaceholderCareerSkills(),
                LegacyBackfilledCareerSkills = CharacterCreationStaging.ExportLegacyBackfilledCareerSkills(),
                ItemEnchantments = CustomSkillEnchantmentRegistry.ExportAll(),
                MaterialFallbacks = CustomMaterialFallbackSerializer.ExportMaterialFallbacks()
            };
            CustomSkillFrameworkMod.LogTrace($"CustomSkillSaveData.GetSaveData: exit (states={blob.States.Count}, placeholders={blob.PlaceholderCareerSkills.Count}, legacyBackfills={blob.LegacyBackfilledCareerSkills.Count}, enchantments={blob.ItemEnchantments.Count}, materialFallbacks={blob.MaterialFallbacks.Count}).");
            return blob;
        }


        public void RestoreSaveData(object saveData)
        {
            CustomSkillFrameworkMod.LogTrace($"CustomSkillSaveData.RestoreSaveData: enter (payloadType='{saveData?.GetType().Name ?? "null"}').");
            CustomSkillAdvancementSystem.ResetCycleTracking();
            CustomSkillModifierSystem.ClearAll();

            if (saveData is CustomSkillSaveDataBlob blob)
            {
                CustomSkillRegistry.ImportActiveStates(blob.States);
                CharacterCreationStaging.SetPlaceholderCareerSkills(blob.PlaceholderCareerSkills);
                CharacterCreationStaging.SetLegacyBackfilledCareerSkills(blob.LegacyBackfilledCareerSkills);
                CustomSkillEnchantmentRegistry.ImportAll(blob.ItemEnchantments);
                CustomMaterialFallbackSerializer.ImportMaterialFallbacks(blob.MaterialFallbacks);
                CustomMaterialItemTintHelper.SyncAllPlayerItemTints();
                CustomClassCreationHook.NeutralizeAndRestorePlaceholderSkills();
                CustomSkillFrameworkMod.LogTrace($"CustomSkillSaveData.RestoreSaveData: exit (states={blob.States?.Count ?? 0}, placeholders={blob.PlaceholderCareerSkills?.Count ?? 0}, legacyBackfills={blob.LegacyBackfilledCareerSkills?.Count ?? 0}, enchantments={blob.ItemEnchantments?.Count ?? 0}, materialFallbacks={blob.MaterialFallbacks?.Count ?? 0}).");
            }
            else
            {
                CustomSkillRegistry.ImportActiveStates(null);
                CharacterCreationStaging.SetPlaceholderCareerSkills(null);
                CharacterCreationStaging.SetLegacyBackfilledCareerSkills(null);
                CustomSkillEnchantmentRegistry.ImportAll(null);
                CustomMaterialFallbackSerializer.ImportMaterialFallbacks(null);
                CustomSkillFrameworkMod.LogTrace("CustomSkillSaveData.RestoreSaveData: early exit (null or non-blob saveData; reset to defaults).");
            }
        }
    }
}
