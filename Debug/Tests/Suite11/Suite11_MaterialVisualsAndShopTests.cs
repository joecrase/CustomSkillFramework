using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility;

namespace CustomSkillFramework
{
    /// <summary>
    /// Tests custom material item naming, frame-accurate equipment UI sync, armor visual
    /// silhouettes, blade-only weapon tinting, UCC Shop shelves, and the exhaustive
    /// Gender x Race x Armor/Weapon Variant matrix across Sections 11R, 11S, 11V, and 11W.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Test Matrix Overview (Sections 11R, 11S, 11V &amp; 11W):
    /// </para>
    /// <code>
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | Test ID | Scenario / Input                           | Expected Behavior                                |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// | 11R.1   | Formatting custom armor LongName &amp; ID byte | Shows "Astral Steel Cuirass" &amp; low byte &gt;= 16   |
    /// | 11S.1   | Equipping &amp; unequipping via TickEquipSync  | Updates player Chest AC immediately in 1 tick    |
    /// | 11V.1   | Testing VisualArmorTypes, FPSWeapon &amp; UCC  | Sets Plate/Chain/Leather, blade mask &amp; shop items|
    /// | 11W.1   | Testing all 2 Genders x 8 Races x Variants | Preserves all vanilla dyes &amp; readable custom tex |
    /// +---------+--------------------------------------------+--------------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite11_MaterialVisualsAndShopTests
    {
        internal static void Run(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            RunSection11RAnd11S(player, ref passed, ref total, failures);
            RunSection11V(player, ref passed, ref total, failures);
            RunSection11W(ref passed, ref total, failures);
        }

        private static void RunSection11RAnd11S(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            // 11R.1: Custom Armor LongName & Low Byte >= 16
            CustomSkillFrameworkMod.LogTrace("[Suite11][11R] Testing custom armor LongName formatting and auto-hash low-byte safety...");
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition
            {
                MaterialId = CustomSkillTestConstants.MAT_ENEMY_ARMOR,
                DisplayName = "Astral Steel",
                ArmorRating = 14
            });
            CustomMaterialDefinition astralDef = CustomMaterialRegistry.GetById(CustomSkillTestConstants.MAT_ENEMY_ARMOR);
            DaggerfallUnityItem astralCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(astralCuirass, CustomSkillTestConstants.MAT_ENEMY_ARMOR);
            string resolvedLongName = astralCuirass.LongName;

            bool longNameOk = astralDef != null &&
                (astralDef.MaterialValue & 0xFF) >= 16 &&
                string.Equals(resolvedLongName, "Astral Steel Cuirass", StringComparison.Ordinal);
            if (!longNameOk)
                Debug.LogWarning($"[11R.1-Diag] LongName/low-byte mismatch: val={astralDef?.MaterialValue ?? -1}, name='{resolvedLongName}'.");
            CustomSkillTestHarness.Assert(longNameOk,
                $"11R.1: Custom armor LongName or MaterialValue low-byte mismatch (val={astralDef?.MaterialValue ?? -1}, longName='{resolvedLongName}')",
                ref passed, ref total, failures);

            // 11S.1: Immediate Frame-Accurate Equip/Unequip Sync
            CustomSkillFrameworkMod.LogTrace("[Suite11][11S] Testing immediate TickEquipChangeSync on equip and unequip...");
            CustomMaterialInventoryUiHook.ResetEquipTracking();
            int baselineChestAc = player.ArmorValues[(int)BodyParts.Chest];

            DaggerfallUnityItem tempCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(tempCuirass, CustomSkillTestConstants.MAT_ENEMY_ARMOR);
            player.ItemEquipTable.EquipItem(tempCuirass, alwaysEquip: true);
            CustomMaterialInventoryUiHook.TickEquipChangeSync(player);
            int afterEquipChestAc = player.ArmorValues[(int)BodyParts.Chest];

            player.ItemEquipTable.UnequipItem(tempCuirass);
            CustomMaterialInventoryUiHook.TickEquipChangeSync(player);
            int afterUnequipChestAc = player.ArmorValues[(int)BodyParts.Chest];

            bool syncOk = afterEquipChestAc == Mathf.Clamp(baselineChestAc - (14 * 5), sbyte.MinValue, sbyte.MaxValue) &&
                afterUnequipChestAc == baselineChestAc;
            if (!syncOk)
                Debug.LogWarning($"[11S.1-Diag] Immediate equip/unequip sync mismatch: {baselineChestAc}->{afterEquipChestAc}->{afterUnequipChestAc}.");
            CustomSkillTestHarness.Assert(syncOk,
                $"11S.1: Immediate equip/unequip sync mismatch (base={baselineChestAc}, equipped={afterEquipChestAc}, unequipped={afterUnequipChestAc})",
                ref passed, ref total, failures);
        }
        private static void RunSection11V(PlayerEntity player, ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite11][11V] Testing VisualArmorTypes, ArmorVariant, FPSWeapon visual sync, and UCCShopCompat...");

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.REGISTER_MATERIAL, new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_VISUAL_PLATE_SCALE },
                { MaterialDefinitionKeys.DISPLAY_NAME, "Scaleplate" },
                { MaterialDefinitionKeys.ARMOR_RATING, 2 },
                { MaterialDefinitionKeys.VISUAL_ARMOR_TYPES, "Scale, Plate" },
                { MaterialDefinitionKeys.ARMOR_VARIANT, 2 },
                { MaterialDefinitionKeys.VISUAL_METAL_TYPE, MetalTypes.Orcish },
                { MaterialDefinitionKeys.WEAPON_TINT_COLOR, "#40E0D0" },
                { MaterialDefinitionKeys.ITEM_TINT_COLOR, "#40E0D0" }
            }, out bool visPlateRegOk);

            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = CustomSkillTestConstants.MAT_VISUAL_CHAIN_AUTO, DisplayName = "AutoChain", ArmorRating = 6 });
            CustomMaterialRegistry.RegisterMaterial(new CustomMaterialDefinition { MaterialId = CustomSkillTestConstants.MAT_VISUAL_LEATHER_AUTO, DisplayName = "AutoLeather", ArmorRating = 3 });

            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CREATE_CUSTOM_MATERIAL_ITEM, new Dictionary<string, object>
            {
                { ModPayloadKeys.ITEM_GROUP, ItemGroups.Armor }, { ModPayloadKeys.TEMPLATE_INDEX, (int)Armor.Cuirass },
                { MaterialDefinitionKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_VISUAL_PLATE_SCALE }
            }, out DaggerfallUnityItem scalePlateCuirass);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CREATE_CUSTOM_MATERIAL_ITEM, new Dictionary<string, object>
            {
                { ModPayloadKeys.ITEM_GROUP, ItemGroups.Armor }, { ModPayloadKeys.TEMPLATE_INDEX, (int)Armor.Cuirass },
                { MaterialDefinitionKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_VISUAL_CHAIN_AUTO }
            }, out DaggerfallUnityItem autoChainCuirass);
            CustomSkillTestHarness.SendModMessageSync(ModMessageNames.CREATE_CUSTOM_MATERIAL_ITEM, new Dictionary<string, object>
            {
                { ModPayloadKeys.ITEM_GROUP, ItemGroups.Armor }, { ModPayloadKeys.TEMPLATE_INDEX, (int)Armor.Cuirass },
                { MaterialDefinitionKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_VISUAL_LEATHER_AUTO }
            }, out DaggerfallUnityItem autoLeatherCuirass);

            byte[] sampleRawIndices = new byte[] { 0x72, 0x25 };
            Color32[] sampleColors = new Color32[] { new Color32(200, 200, 200, 255), new Color32(180, 130, 90, 255) };
            CustomMaterialFpsWeaponAtlasBuilder.ApplyBladeMaskTintToColor32(
                sampleRawIndices, 2, 1, sampleColors, 2, 0, new Color(0x40 / 255f, 0xE0 / 255f, 0xD0 / 255f, 1f));
            bool bladeOnlyMaskOk =
                sampleColors[0].r == Mathf.RoundToInt(200 * (0x40 / 255f)) &&
                sampleColors[0].g == Mathf.RoundToInt(200 * (0xE0 / 255f)) &&
                sampleColors[0].b == Mathf.RoundToInt(200 * (0xD0 / 255f)) &&
                sampleColors[1].r == 180 && sampleColors[1].g == 130 && sampleColors[1].b == 90;

            DaggerfallUnityItem visSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(visSword, CustomSkillTestConstants.MAT_VISUAL_PLATE_SCALE);
            FPSWeapon screenWeapon = GameManager.Instance?.WeaponManager?.ScreenWeapon;
            DaggerfallUnityItem prevSpecific = screenWeapon?.SpecificWeapon;
            WeaponTypes prevWeaponType = screenWeapon != null ? screenWeapon.WeaponType : WeaponTypes.None;
            MetalTypes prevMetal = screenWeapon != null ? screenWeapon.MetalType : MetalTypes.None;
            Color prevTint = screenWeapon != null ? screenWeapon.Tint : Color.white;
            MetalTypes syncedMetal = MetalTypes.None;
            Color syncedTint = Color.black;
            Color restoredTint = Color.black;
            if (screenWeapon != null)
            {
                screenWeapon.SpecificWeapon = visSword;
                screenWeapon.WeaponType = WeaponTypes.LongBlade;
                screenWeapon.MetalType = MetalTypes.None;
                CustomMaterialWeaponVisualHook.SyncScreenWeaponVisuals();
                syncedMetal = screenWeapon.MetalType;
                syncedTint = screenWeapon.Tint;
                screenWeapon.SpecificWeapon = prevSpecific;
                screenWeapon.WeaponType = prevWeaponType;
                screenWeapon.MetalType = prevMetal;
                CustomMaterialWeaponVisualHook.SyncScreenWeaponVisuals();
                restoredTint = screenWeapon.Tint;
                screenWeapon.Tint = prevTint;
            }

            DaggerfallUnityItem refVanillaCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            int expectedArchive = refVanillaCuirass.PlayerTextureArchive;
            bool fpsSyncOk = bladeOnlyMaskOk && (screenWeapon == null ||
                (syncedMetal == MetalTypes.Orcish &&
                 (syncedTint == Color.white || Mathf.Approximately(syncedTint.r, 0x40 / 255f)) &&
                 restoredTint == Color.white));

            var variantListDef = new CustomMaterialDefinition
            {
                MaterialId = "csf_test_variant_list",
                DisplayName = "VariantList",
                VisualArmorTypes = new List<string> { CombatDomainKeys.ARMOR_VISUAL_PLATE },
                ArmorVariants = new List<int> { 1, 3 }
            };
            DaggerfallUnityItem listCuirass = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Cuirass, ArmorMaterialTypes.Iron);
            CustomMaterialArmorVisualHelper.ApplyArmorVisualSilhouette(listCuirass, variantListDef);
            DaggerfallUnityItem listGauntlets = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Gauntlets, ArmorMaterialTypes.Iron);
            CustomMaterialArmorVisualHelper.ApplyArmorVisualSilhouette(listGauntlets, variantListDef);
            bool armorVariantsListOk = (listCuirass.CurrentVariant == 1 || listCuirass.CurrentVariant == 3) && listGauntlets.CurrentVariant == 1;

            ImageData tintedImg = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(scalePlateCuirass);
            bool itemTintApplied = (int)scalePlateCuirass.dyeColor >= 26 && tintedImg.texture != null && tintedImg.texture.isReadable;

            DaggerfallUnityItem tintedTowerShield = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Tower_Shield, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(tintedTowerShield, CustomSkillTestConstants.MAT_VISUAL_PLATE_SCALE);
            ImageData shieldImg1 = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(tintedTowerShield);
            DaggerfallUnityItem tintedTowerShield2 = ItemBuilder.CreateArmor(player.Gender, player.Race, Armor.Tower_Shield, ArmorMaterialTypes.Iron);
            CustomMaterialRegistry.ApplyMaterial(tintedTowerShield2, CustomSkillTestConstants.MAT_VISUAL_PLATE_SCALE);
            ImageData shieldImg2 = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(tintedTowerShield2);
            bool shieldCached = shieldImg1.texture != null && shieldImg1.texture.isReadable && ReferenceEquals(shieldImg1.texture, shieldImg2.texture);

            bool uccCatalogAndTargetedOk = VerifyUccShopCompatibility(player);
            bool section11VOk = visPlateRegOk && scalePlateCuirass != null &&
                scalePlateCuirass.CurrentVariant == 2 && scalePlateCuirass.PlayerTextureArchive == expectedArchive &&
                armorVariantsListOk && itemTintApplied && shieldCached && uccCatalogAndTargetedOk &&
                autoChainCuirass != null && autoChainCuirass.CurrentVariant == 4 &&
                autoLeatherCuirass != null && autoLeatherCuirass.CurrentVariant == 0 && fpsSyncOk;
            if (!section11VOk)
                Debug.LogWarning($"[11V.1-Diag] Visual silhouette / UCCShop / FPSWeapon check failed (plateVar={scalePlateCuirass?.CurrentVariant ?? -1}, ucc={uccCatalogAndTargetedOk}, fps={fpsSyncOk}).");
            CustomSkillTestHarness.Assert(section11VOk,
                "11V.1: Visual silhouette, ArmorVariants, ItemTintColor, UCCShopCompat, or FPSWeapon sync failed",
                ref passed, ref total, failures);
        }
        private static bool VerifyUccShopCompatibility(PlayerEntity player)
        {
            CustomMaterialRegistry.UpdateMaterialFromDictionary(new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.MATERIAL_ID, CustomSkillTestConstants.MAT_VISUAL_PLATE_SCALE },
                { MaterialDefinitionKeys.DAMAGE_MODIFIER, 2 }
            });

            var expectedShopArmor = new HashSet<int>();
            var expectedShopWep = new HashSet<int>();
            foreach (var kvp in CustomMaterialRegistry.DefinitionsById)
            {
                CustomMaterialDefinition mDef = kvp.Value;
                if (mDef == null || mDef.IsFallback || !mDef.AllowShops || mDef.DropWeight <= 0f) continue;
                if (mDef.ArmorRating > 0) expectedShopArmor.Add(mDef.MaterialValue);
                if (mDef.DamageModifier != 0 || mDef.ToHitModifier != 0 || mDef.EquivalentTier != WeaponMaterialTypes.Iron)
                    expectedShopWep.Add(mDef.MaterialValue);
            }

            ArmorMaterialTypes[] vanillaArmorMats = CustomSkillTestConstants.AllVanillaArmorMaterials;
            WeaponMaterialTypes[] vanillaWeaponMats = CustomSkillTestConstants.AllVanillaWeaponMaterials;
            Array allArmorEnum = DaggerfallUnity.Instance.ItemHelper.GetEnumArray(ItemGroups.Armor);
            Array allWeaponEnum = DaggerfallUnity.Instance.ItemHelper.GetEnumArray(ItemGroups.Weapons);

            var armorCatalog = new ItemCollection();
            for (int m = 0; m < vanillaArmorMats.Length; m++)
                for (int a = 0; a < allArmorEnum.Length; a++)
                    armorCatalog.AddItem(ItemBuilder.CreateArmor(player.Gender, player.Race, (Armor)allArmorEnum.GetValue(a), vanillaArmorMats[m]));
            int armorBefore = armorCatalog.Count;
            int armorAdded = CustomMaterialUccShopCompat.PopulateUccShopShelf(armorCatalog);

            var wepCatalog = new ItemCollection();
            int nonArrowCount = 0;
            for (int m = 0; m < vanillaWeaponMats.Length; m++)
            {
                for (int w = 0; w < allWeaponEnum.Length; w++)
                {
                    Weapons wepSlot = (Weapons)allWeaponEnum.GetValue(w);
                    if (wepSlot == Weapons.Arrow) continue;
                    if (m == 0) nonArrowCount++;
                    wepCatalog.AddItem(ItemBuilder.CreateWeapon(wepSlot, vanillaWeaponMats[m]));
                }
            }
            int wepBefore = wepCatalog.Count;
            int wepAdded = CustomMaterialUccShopCompat.PopulateUccShopShelf(wepCatalog);

            return armorAdded == allArmorEnum.Length * expectedShopArmor.Count &&
                armorCatalog.Count == armorBefore + armorAdded &&
                wepAdded == nonArrowCount * expectedShopWep.Count &&
                wepCatalog.Count == wepBefore + wepAdded;
        }

        private static void RunSection11W(ref int passed, ref int total, List<string> failures)
        {
            CustomSkillFrameworkMod.LogTrace("[Suite11][11W] Testing all 2 Genders x 8 Races x all Armor slots & variants x all Vanilla & Custom materials...");
            Genders[] allGenders = { Genders.Male, Genders.Female };
            Races[] allRaces = { Races.Breton, Races.Redguard, Races.Nord, Races.DarkElf, Races.HighElf, Races.WoodElf, Races.Khajiit, Races.Argonian };
            ArmorMaterialTypes[] vanillaArmorMats = CustomSkillTestConstants.AllVanillaArmorMaterials;
            WeaponMaterialTypes[] vanillaWeaponMats = CustomSkillTestConstants.AllVanillaWeaponMaterials;
            Array allArmorEnum = DaggerfallUnity.Instance.ItemHelper.GetEnumArray(ItemGroups.Armor);
            Array allWeaponEnum = DaggerfallUnity.Instance.ItemHelper.GetEnumArray(ItemGroups.Weapons);

            CustomMaterialDefinition plateDef = CustomMaterialRegistry.GetById(CustomSkillTestConstants.MAT_VISUAL_PLATE_SCALE);
            bool matrixOk = plateDef != null;
            string failureDetail = matrixOk ? string.Empty : "MAT_VISUAL_PLATE_SCALE not registered";
            for (int gIdx = 0; gIdx < allGenders.Length && matrixOk; gIdx++)
            {
                for (int rIdx = 0; rIdx < allRaces.Length && matrixOk; rIdx++)
                {
                    for (int aIdx = 0; aIdx < allArmorEnum.Length && matrixOk; aIdx++)
                    {
                        Armor armorSlot = (Armor)allArmorEnum.GetValue(aIdx);
                        int variants = Mathf.Max(1, DaggerfallUnity.Instance.ItemHelper.GetItemTemplate(ItemGroups.Armor, (int)armorSlot).variants);
                        for (int v = 0; v < variants && matrixOk; v++)
                        {
                            plateDef.ArmorVariant = v;
                            DaggerfallUnityItem customPiece = ItemBuilder.CreateArmor(allGenders[gIdx], allRaces[rIdx], armorSlot, ArmorMaterialTypes.Iron, v);
                            int expectedArch = customPiece.PlayerTextureArchive;
                            CustomMaterialRegistry.ApplyMaterial(customPiece, CustomSkillTestConstants.MAT_VISUAL_PLATE_SCALE);
                            ImageData customInv = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(customPiece);
                            ImageData customDoll = DaggerfallUnity.Instance.ItemHelper.GetItemImage(customPiece, removeMask: false, forPaperDoll: true);
                            if (customPiece.PlayerTextureArchive != expectedArch || customPiece.CurrentVariant != v || (int)customPiece.dyeColor < 26 ||
                                customInv.texture == null || customDoll.texture == null || !customDoll.texture.isReadable)
                            {
                                matrixOk = false;
                                failureDetail = $"custom mismatch ({allGenders[gIdx]}/{allRaces[rIdx]}/{armorSlot}/v{v}, arch={customPiece.PlayerTextureArchive}/{expectedArch}, var={customPiece.CurrentVariant}, dye={(int)customPiece.dyeColor})";
                                break;
                            }
                            for (int m = 0; m < vanillaArmorMats.Length; m++)
                            {
                                ArmorMaterialTypes vanMat = vanillaArmorMats[m];
                                DaggerfallUnityItem vanPiece = ItemBuilder.CreateArmor(allGenders[gIdx], allRaces[rIdx], armorSlot, vanMat, v);
                                if ((int)vanPiece.dyeColor >= 26)
                                {
                                    matrixOk = false;
                                    failureDetail = $"vanilla armor dye collision ({allGenders[gIdx]}/{allRaces[rIdx]}/{armorSlot}/v{v}/{vanMat}, dye={(int)vanPiece.dyeColor})";
                                    break;
                                }
                                if (vanMat == ArmorMaterialTypes.Iron || vanMat == ArmorMaterialTypes.Daedric)
                                {
                                    ImageData vInv = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(vanPiece);
                                    ImageData vDoll = DaggerfallUnity.Instance.ItemHelper.GetItemImage(vanPiece, removeMask: false, forPaperDoll: true);
                                    if (vInv.texture == null || vInv.texture == customInv.texture || vDoll.texture == null || vDoll.texture == customDoll.texture)
                                    {
                                        matrixOk = false;
                                        failureDetail = $"vanilla armor texture collision ({allGenders[gIdx]}/{allRaces[rIdx]}/{armorSlot}/v{v}/{vanMat})";
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }
            }

            for (int wIdx = 0; wIdx < allWeaponEnum.Length && matrixOk; wIdx++)
            {
                Weapons wepSlot = (Weapons)allWeaponEnum.GetValue(wIdx);
                if (wepSlot == Weapons.Arrow) continue;
                DaggerfallUnityItem customWep = ItemBuilder.CreateWeapon(wepSlot, WeaponMaterialTypes.Iron);
                CustomMaterialRegistry.ApplyMaterial(customWep, CustomSkillTestConstants.MAT_VISUAL_PLATE_SCALE);
                ImageData customWepImg = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(customWep);
                if ((int)customWep.dyeColor < 26 || customWepImg.texture == null || !customWepImg.texture.isReadable)
                {
                    matrixOk = false;
                    failureDetail = $"custom weapon tint failed ({wepSlot})";
                    break;
                }
                for (int m = 0; m < vanillaWeaponMats.Length; m++)
                {
                    DaggerfallUnityItem vanWep = ItemBuilder.CreateWeapon(wepSlot, vanillaWeaponMats[m]);
                    ImageData vanWepImg = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(vanWep);
                    if ((int)vanWep.dyeColor >= 26 || vanWepImg.texture == null || vanWepImg.texture == customWepImg.texture)
                    {
                        matrixOk = false;
                        failureDetail = $"vanilla weapon collision ({wepSlot}/{vanillaWeaponMats[m]})";
                        break;
                    }
                }
            }

            if (!matrixOk)
                Debug.LogWarning($"[11W.1-Diag] Gender x Race x Variant matrix failed: {failureDetail}");
            CustomSkillTestHarness.Assert(matrixOk,
                $"11W.1: Gender x Race x Variant matrix failed: {failureDetail}", ref passed, ref total, failures);
        }
    }
}

