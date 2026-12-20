using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Game.Entity;

namespace CustomSkillFramework
{
    /// <summary>
    /// Section 11AH: Verifies split <c>TargetWeaponTags</c> / <c>TargetArmorTags</c> loot filtering
    /// (<c>"None"</c>, <c>"Vanilla"</c>, <c>"RRI"</c>), inline/scoped <c>VisualArmorTypes</c> qualifiers
    /// (<c>"Leather:0"</c>, <c>"Leather:RRI"</c>, <c>"Leather:Vanilla"</c>), <c>MetalTintColor</c> /
    /// <c>MetalDyeColor</c> schema aliases, and <c>LeatherTintColor</c> / <c>LeatherDyeColor</c> two-tone dyeing.
    /// </summary>
    /// <remarks>
    /// <code>
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | Test ID | Scenario / Input                              | Expected Behavior                             |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 11AH.1  | Split TargetWeaponTags/TargetArmorTags &amp;      | Honors "None"/"Vanilla"/"RRI" loot tags and   |
    /// |         | scoped VisualArmorTypes (:0, :Vanilla, :RRI)  | resolves inline/scoped variants &amp; dye aliases |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 11AH.2  | LeatherTintColor &amp; LeatherDyeColor +          | Tints vanilla 0x40..0x5F &amp; R&amp;R brown leather/ |
    /// |         | two-tone metal/leather isolation              | fur without mutating metal or skin pixels     |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// | 11AH.3  | ExcludeWeaponTags &amp; ExcludeArmorTags          | Blacklist tags override whitelist tags across |
    /// |         | blacklist precedence &amp; schema mapping         | weapons, armor, shields &amp; R&amp;R-Items gear      |
    /// +---------+-----------------------------------------------+-----------------------------------------------+
    /// </code>
    /// </remarks>
    internal static class Suite11_MaterialTagsAndDyeingTests
    {
        private const string TAG_NONE = "None";
        private const string TAG_VANILLA = "Vanilla";
        private const string TAG_BRIGANDINE = "Brigandine";
        private const string TAG_FUR = "Fur";
        private const string TAG_LEATHER_0 = "Leather:0";
        private const string TAG_LEATHER_RRI = "Leather:RRI";
        private const string TAG_LEATHER_VANILLA = "Leather:Vanilla";
        private const string TWO_TONE_MAT_ID = "Suite11.RriTwoToneTestMat";

        /// <summary>Executes all <c>11AH</c> target tag, blacklist tag, visual variant, and two-tone leather dyeing checks.</summary>
        internal static void Run(ref int passed, ref int total, List<string> failures)
        {
            TestSplitTargetTagsAndScopedVisualVariants(ref passed, ref total, failures);
            TestLeatherTintAndTwoToneDyeing(ref passed, ref total, failures);
            TestExcludeWeaponAndArmorBlacklistTags(ref passed, ref total, failures);
        }

        private static void TestSplitTargetTagsAndScopedVisualVariants(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            RriTemplateSpec jerkinSpec = CustomMaterialRriClassifier.RriTemplateTable[520];

            var vanillaSword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            var vanillaCuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
            var rriBrigJerkin = new SimulatedBrigandineProbeItem(520) { nativeMaterialValue = (int)ArmorMaterialTypes.Iron };

            // 1. Explicit "None" opt-out on TargetWeaponTags + RRI-only TargetArmorTags
            var armorOnlyRriMat = new CustomMaterialDefinition
            {
                TargetWeaponTags = new List<string> { TAG_NONE },
                TargetArmorTags = new List<string> { TAG_BRIGANDINE }
            };
            if (CustomMaterialLootHook.ItemMatchesMaterialTargetTags(vanillaSword, armorOnlyRriMat))
                issues.Add("TargetWeaponTags_None_DidNotBlockSword");
            if (CustomMaterialLootHook.ItemMatchesMaterialTargetTags(vanillaCuirass, armorOnlyRriMat))
                issues.Add("TargetArmorTags_Brigandine_DidNotBlockVanillaCuirass");
            if (!CustomMaterialLootHook.ItemMatchesMaterialTargetTags(rriBrigJerkin, armorOnlyRriMat))
                issues.Add("TargetArmorTags_Brigandine_BlockedRriJerkin");

            // 2. "Vanilla" vs "RRI" scope tags in TargetArmorTags
            var vanillaOnlyArmorMat = new CustomMaterialDefinition
            {
                TargetWeaponTags = new List<string> { TAG_NONE },
                TargetArmorTags = new List<string> { TAG_VANILLA }
            };
            if (!CustomMaterialLootHook.ItemMatchesMaterialTargetTags(vanillaCuirass, vanillaOnlyArmorMat))
                issues.Add("TargetArmorTags_Vanilla_BlockedVanillaCuirass");
            if (CustomMaterialLootHook.ItemMatchesMaterialTargetTags(rriBrigJerkin, vanillaOnlyArmorMat))
                issues.Add("TargetArmorTags_Vanilla_DidNotBlockRriJerkin");

            // 3. Inline "Leather:0" + "Fur" -> Vanilla Leather gets variant 0; R&R rolls between Fur and Leather
            var hideAndFurDef = new CustomMaterialDefinition
            {
                VisualArmorTypes = new List<string> { TAG_LEATHER_0, TAG_FUR }
            };
            RriSubVariant hideOrFurSubVar = CustomMaterialRriClassifier.ResolveRriSubVariant(jerkinSpec, hideAndFurDef);
            if (hideOrFurSubVar != RriSubVariant.Fur && hideOrFurSubVar != RriSubVariant.Leather)
                issues.Add($"InlineLeather0WithFur_UnexpectedSubVariant(got={hideOrFurSubVar})");

            // 4. "Leather:RRI" -> ignored by vanilla silhouette resolver, while R&R-Items resolves RriSubVariant.Leather
            var rriOnlyLeatherDef = new CustomMaterialDefinition
            {
                ArmorRating = 14,
                VisualArmorTypes = new List<string> { TAG_LEATHER_RRI }
            };
            ArmorMaterialTypes vanillaFromRriOnly = CustomMaterialArmorSilhouetteResolver.ResolveTargetArmorMaterialType(rriOnlyLeatherDef);
            if (vanillaFromRriOnly != ArmorMaterialTypes.Iron)
                issues.Add($"LeatherRri_VanillaSilhouetteNotSkipped(got={vanillaFromRriOnly})");
            if (CustomMaterialRriClassifier.ResolveRriSubVariant(jerkinSpec, rriOnlyLeatherDef) != RriSubVariant.Leather)
                issues.Add("LeatherRri_DidNotSelectRriLeather");

            // 5. "Leather:Vanilla" + "Fur" -> vanilla gets Leather; R&R skips Leather:Vanilla and picks Fur
            var vanillaOnlyLeatherDef = new CustomMaterialDefinition
            {
                VisualArmorTypes = new List<string> { TAG_LEATHER_VANILLA, TAG_FUR }
            };
            if (CustomMaterialRriClassifier.ResolveRriSubVariant(jerkinSpec, vanillaOnlyLeatherDef) != RriSubVariant.Fur)
                issues.Add("LeatherVanilla_NotIgnoredByRri");

            // 6. MetalTintColor & MetalDyeColor primary keys + legacy ItemTintColor / DyeColor aliases
            var primaryMapped = new CustomMaterialDefinition();
            DefinitionFieldMapper<CustomMaterialDefinition>.ApplyFromDictionary(primaryMapped, new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.METAL_TINT_COLOR, "#22AAFF" },
                { MaterialDefinitionKeys.METAL_DYE_COLOR, DyeColors.Aquamarine }
            }, isPartialUpdate: false);
            if (primaryMapped.MetalTintColor != "#22AAFF" || primaryMapped.MetalDyeColor != DyeColors.Aquamarine)
                issues.Add($"MetalTintOrDyePrimaryFailed(tint='{primaryMapped.MetalTintColor}', dye={primaryMapped.MetalDyeColor})");

            var legacyMapped = new CustomMaterialDefinition();
            DefinitionFieldMapper<CustomMaterialDefinition>.ApplyFromDictionary(legacyMapped, new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.ITEM_TINT_COLOR, "#FF6633" },
                { MaterialDefinitionKeys.DYE_COLOR, DyeColors.Red }
            }, isPartialUpdate: false);
            if (legacyMapped.MetalTintColor != "#FF6633" || legacyMapped.MetalDyeColor != DyeColors.Red)
                issues.Add($"ItemTintOrDyeAliasFailed(tint='{legacyMapped.MetalTintColor}', dye={legacyMapped.MetalDyeColor})");

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[11AH.1-Diag] Split target tags / scoped visual variant failures: [{string.Join(", ", issues)}]");

            CustomSkillTestHarness.Assert(ok, "11AH.1: Split TargetWeaponTags/TargetArmorTags ('None', 'Vanilla', 'RRI') and VisualArmorTypes inline qualifiers ('Leather:0', 'Leather:RRI', 'Leather:Vanilla') pass", ref passed, ref total, failures);
        }

        private static void TestLeatherTintAndTwoToneDyeing(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();
            VerifyLeatherSchemaAndPresetComposition(issues);
            VerifyVanillaRampAndFootwearIsolation(issues);
            VerifyRealVanillaAndRriDyedTextures(issues);

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[11AH.2-Diag] LeatherTintColor / two-tone dyeing failures: [{string.Join(", ", issues)}]");

            CustomSkillTestHarness.Assert(ok, "11AH.2: LeatherTintColor & LeatherDyeColor schema mapping, preset composition, footwear calf isolation, and real vanilla/R&R dyed textures pass", ref passed, ref total, failures);
        }

        private static void VerifyLeatherSchemaAndPresetComposition(List<string> issues)
        {
            var leatherMapped = new CustomMaterialDefinition();
            DefinitionFieldMapper<CustomMaterialDefinition>.ApplyFromDictionary(leatherMapped, new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.LEATHER_TINT_COLOR, "#2E8B57" },
{ MaterialDefinitionKeys.LEATHER_DYE_COLOR, DyeColors.Green }
}, isPartialUpdate: false);
            if (leatherMapped.LeatherTintColor != "#2E8B57" || leatherMapped.LeatherDyeColor != DyeColors.Green)
                issues.Add($"LeatherSchemaMappingFailed(tint='{leatherMapped.LeatherTintColor}', dye={leatherMapped.LeatherDyeColor})");
            var twoTonePresetDef = new CustomMaterialDefinition
            {
                MetalDyeColor = DyeColors.Blue,
                LeatherDyeColor = DyeColors.Red
            };
            if (!CustomMaterialItemTintHelper.ResolveEffectiveSurfaceTints(twoTonePresetDef, out Color? metalCol, out Color? leatherCol) ||
                !metalCol.HasValue || !leatherCol.HasValue)
            {
                issues.Add("TwoToneDyePresetCompositionFailed");
            }
        }

        private static void VerifyVanillaRampAndFootwearIsolation(List<string> issues)
        {
            byte[] rawIndices = new byte[] { 0x00, 0x48, 0x7A, 0x65, 0x75 };
            Color32[] vanillaPixels = new Color32[]
            {
new Color32(50, 45, 34, 255),
new Color32(140, 90, 50, 255),
new Color32(123, 92, 60, 255),
new Color32(210, 170, 140, 255),
new Color32(160, 160, 165, 255)
            };
            CustomMaterialItemTintTextureBuilder.ApplyLeatherRampTint(rawIndices, vanillaPixels, Color.green, includeFleshBrownRamp: true);
            if (vanillaPixels[0].g <= vanillaPixels[0].r || vanillaPixels[1].g <= vanillaPixels[1].r || vanillaPixels[2].g <= vanillaPixels[2].r)
                issues.Add($"VanillaLeatherPixelsNotTintedGreen({vanillaPixels[0]}, {vanillaPixels[1]}, {vanillaPixels[2]})");
            if (vanillaPixels[3].r != 210 || vanillaPixels[3].g != 170 || vanillaPixels[3].b != 140)
                issues.Add($"VanillaSkinPixelMutated(got={vanillaPixels[3]})");
            if (vanillaPixels[4].r != 160 || vanillaPixels[4].g != 160 || vanillaPixels[4].b != 165)
                issues.Add($"VanillaMetalPixelMutatedByLeatherTint(got={vanillaPixels[4]})");
            Color32[] footwearPixels = new Color32[]
            {
new Color32(134, 103, 65, 255),
new Color32(123, 92, 60, 255)
            };
            CustomMaterialItemTintTextureBuilder.ApplyLeatherRampTint(new byte[] { 0x48, 0x7A }, footwearPixels, Color.green, includeFleshBrownRamp: false);
            if (footwearPixels[0].r != 134 || footwearPixels[0].g != 103 || footwearPixels[0].b != 65)
                issues.Add($"FootwearCalfSkinMutated(got={footwearPixels[0]})");
            if (footwearPixels[1].g <= footwearPixels[1].r)
                issues.Add($"FootwearShoeToeNotTinted(got={footwearPixels[1]})");
            Color32[] rriPixels = new Color32[]
            {
new Color32(150, 150, 155, 255),
new Color32(135, 85, 45, 255)
            };
            CustomMaterialRriVisualBridge.ApplyRriSurfaceTints(rriPixels, null, Color.blue, Color.green);
            if (rriPixels[0].b <= rriPixels[0].r || rriPixels[0].b <= rriPixels[0].g)
                issues.Add($"RriMetalStudNotBlue(got={rriPixels[0]})");
            if (rriPixels[1].g <= rriPixels[1].r || rriPixels[1].g <= rriPixels[1].b)
                issues.Add($"RriLeatherBodyNotGreen(got={rriPixels[1]})");
        }

        private static void VerifyRealVanillaAndRriDyedTextures(List<string> issues)
        {
            if (CustomMaterialItemTintTextureBuilder.TryBuildTintedItemImageData(
            251, 0, removeMask: true, metalTintColor: null, leatherTintColor: new Color(0.18f, 0.55f, 0.34f), out ImageData leatherImg) &&
            leatherImg.texture != null)
            {
                Color32[] texPixels = leatherImg.texture.GetPixels32();
                int greenDominant = 0;
                for (int i = 0; i < texPixels.Length; i++)
                {
                    if (texPixels[i].a > 0 && texPixels[i].g > texPixels[i].r + 10)
                        greenDominant++;
                }
                if (greenDominant == 0)
                    issues.Add("RealVanillaLeatherCuirassHadZeroGreenPixels");
            }
            if (CustomMaterialRriClassifier.IsRoleplayRealismItemsActive())
            {
                ModManager.Instance.SendModMessage(
                CustomSkillFrameworkMod.ModTitle,
                ModMessageNames.REGISTER_MATERIAL,
                new Dictionary<string, object>
                {
                    { MaterialDefinitionKeys.MATERIAL_ID, TWO_TONE_MAT_ID },
                    { MaterialDefinitionKeys.DISPLAY_NAME, "Crimson-Gilt" },
                    { MaterialDefinitionKeys.EQUIVALENT_TIER, WeaponMaterialTypes.Ebony },
                    { MaterialDefinitionKeys.METAL_TINT_COLOR, "#FFD700" },
                    { MaterialDefinitionKeys.LEATHER_TINT_COLOR, "#9B111E" },
                    { MaterialDefinitionKeys.ALLOW_LOOT, false },
                    { MaterialDefinitionKeys.ALLOW_SHOPS, false }
                });
                try
                {
                    var jerkin = new SimulatedBrigandineProbeItem(520) { PlayerTextureArchive = 251 };
                    CustomMaterialRegistry.ApplyMaterial(jerkin, TWO_TONE_MAT_ID);
                    if (DaggerfallUnity.Instance?.ItemHelper != null)
                    {
                        ImageData img = DaggerfallUnity.Instance.ItemHelper.GetItemImage(jerkin, true, true);
                        if (img.texture == null)
                            issues.Add("RealRriTwoToneJerkinNullTexture");
                        CustomMaterialItemTintHelper.EvictItemFromItemHelperCacheForTest(jerkin);
                    }
                }
                finally
                {
                    CustomMaterialRegistry.UnregisterMaterial(TWO_TONE_MAT_ID);
                }
            }
        }
        /// <summary>
        /// Test 11AH.3: Verifies <see cref="CustomMaterialDefinition.ExcludeWeaponTags"/> and
        /// <see cref="CustomMaterialDefinition.ExcludeArmorTags"/> schema mapping and blacklist
        /// precedence over <see cref="CustomMaterialDefinition.TargetWeaponTags"/> and
        /// <see cref="CustomMaterialDefinition.TargetArmorTags"/>.
        /// </summary>
        private static void TestExcludeWeaponAndArmorBlacklistTags(ref int passed, ref int total, List<string> failures)
        {
            var issues = new List<string>();

            DaggerfallUnityItem longsword = ItemBuilder.CreateWeapon(Weapons.Longsword, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem dagger = ItemBuilder.CreateWeapon(Weapons.Dagger, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem longBow = ItemBuilder.CreateWeapon(Weapons.Long_Bow, WeaponMaterialTypes.Iron);
            DaggerfallUnityItem cuirass = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Cuirass, ArmorMaterialTypes.Iron);
            DaggerfallUnityItem helm = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Helm, ArmorMaterialTypes.Iron);
            DaggerfallUnityItem towerShield = ItemBuilder.CreateArmor(Genders.Male, Races.Breton, Armor.Tower_Shield, ArmorMaterialTypes.Iron);
            var rriBrigJerkin = new SimulatedBrigandineProbeItem(520) { nativeMaterialValue = (int)ArmorMaterialTypes.Iron };

            // 1. Schema mapping & export round-trip via DefinitionFieldMapper
            var mappedDef = new CustomMaterialDefinition();
            DefinitionFieldMapper<CustomMaterialDefinition>.ApplyFromDictionary(mappedDef, new Dictionary<string, object>
            {
                { MaterialDefinitionKeys.TARGET_WEAPON_TAGS, new List<string> { "Weapon" } },
                { MaterialDefinitionKeys.EXCLUDE_WEAPON_TAGS, new List<string> { "Dagger", "Bow" } },
                { MaterialDefinitionKeys.TARGET_ARMOR_TAGS, new List<string> { "Armor", "Shield" } },
                { MaterialDefinitionKeys.EXCLUDE_ARMOR_TAGS, new List<string> { "Shield", "Helm", TAG_BRIGANDINE } }
            }, isPartialUpdate: false);

            if (mappedDef.ExcludeWeaponTags.Count != 2 || mappedDef.ExcludeArmorTags.Count != 3)
                issues.Add($"ExcludeSchemaCountMismatch(wep={mappedDef.ExcludeWeaponTags.Count}/2, arm={mappedDef.ExcludeArmorTags.Count}/3)");

            // 2. Blacklist precedence on weapons: Longsword allowed, Dagger & Long_Bow blocked
            if (!CustomMaterialLootHook.ItemMatchesMaterialTargetTags(longsword, mappedDef))
                issues.Add("ExcludeWeaponTags_BlockedEligibleLongsword");
            if (CustomMaterialLootHook.ItemMatchesMaterialTargetTags(dagger, mappedDef))
                issues.Add("ExcludeWeaponTags_DidNotBlockDagger");
            if (CustomMaterialLootHook.ItemMatchesMaterialTargetTags(longBow, mappedDef))
                issues.Add("ExcludeWeaponTags_DidNotBlockLongBow");

            // 3. Blacklist precedence on armor & shields: Cuirass allowed, Helm, Tower_Shield & RRI Brigandine blocked
            if (!CustomMaterialLootHook.ItemMatchesMaterialTargetTags(cuirass, mappedDef))
                issues.Add("ExcludeArmorTags_BlockedEligibleCuirass");
            if (CustomMaterialLootHook.ItemMatchesMaterialTargetTags(helm, mappedDef))
                issues.Add("ExcludeArmorTags_DidNotBlockHelm");
            if (CustomMaterialLootHook.ItemMatchesMaterialTargetTags(towerShield, mappedDef))
                issues.Add("ExcludeArmorTags_DidNotBlockShield");
            if (CustomMaterialLootHook.ItemMatchesMaterialTargetTags(rriBrigJerkin, mappedDef))
                issues.Add("ExcludeArmorTags_DidNotBlockRriBrigandine");

            // 4. "None" inside ExcludeWeaponTags / ExcludeArmorTags must not falsely exclude items
            var noneOnlyExcludeMat = new CustomMaterialDefinition
            {
                ExcludeWeaponTags = new List<string> { TAG_NONE },
                ExcludeArmorTags = new List<string> { TAG_NONE }
            };
            if (!CustomMaterialLootHook.ItemMatchesMaterialTargetTags(dagger, noneOnlyExcludeMat) ||
                !CustomMaterialLootHook.ItemMatchesMaterialTargetTags(helm, noneOnlyExcludeMat))
            {
                issues.Add("ExcludeTags_NoneFalselyBlockedItems");
            }

            // 5. WeaponTooltipDescription & ArmorTooltipDescription item-group overrides + fallback
            var splitTooltipDef = new CustomMaterialDefinition
            {
                DisplayName = "HybridAlloy",
                DamageModifier = 4,
                ArmorRating = 10,
                TooltipDescription = "General hybrid alloy.",
                WeaponTooltipDescription = "Cleaves Daedric armor cleanly.",
                ArmorTooltipDescription = "Wards against hellfire."
            };
            if (CustomMaterialExporter.BuildMaterialTooltipSummary(splitTooltipDef, longsword) != "Cleaves Daedric armor cleanly." ||
                CustomMaterialExporter.BuildMaterialTooltipSummary(splitTooltipDef, cuirass) != "Wards against hellfire.")
            {
                issues.Add("SplitWeaponArmorTooltipOverrideMismatch");
            }

            var weaponOnlyTooltipDef = new CustomMaterialDefinition
            {
                DisplayName = "HybridAlloy",
                DamageModifier = 4,
                ArmorRating = 10,
                TooltipDescription = "Fallback summary.",
                WeaponTooltipDescription = "Blade-only summary."
            };
            if (CustomMaterialExporter.BuildMaterialTooltipSummary(weaponOnlyTooltipDef, longsword) != "Blade-only summary." ||
                CustomMaterialExporter.BuildMaterialTooltipSummary(weaponOnlyTooltipDef, cuirass) != "Fallback summary.")
            {
                issues.Add("SplitTooltipFallbackMismatch");
            }

            bool ok = issues.Count == 0;
            if (!ok)
                Debug.LogWarning($"[11AH.3-Diag] ExcludeWeaponTags / ExcludeArmorTags failures: [{string.Join(", ", issues)}]");

            CustomSkillTestHarness.Assert(
                ok,
                "11AH.3: ExcludeWeaponTags & ExcludeArmorTags blacklist precedence and schema mapping pass across weapons, armor, shields, and R&R-Items",
                ref passed, ref total, failures);
        }

        private sealed class SimulatedBrigandineProbeItem : DaggerfallUnityItem
        {
            public SimulatedBrigandineProbeItem(int templateIndex) : base(ItemGroups.Armor, templateIndex) { }
            public override int InventoryTextureArchive => TemplateIndex;
            public override int InventoryTextureRecord => 14;
            public override int NativeMaterialValue => nativeMaterialValue >= (int)ArmorMaterialTypes.Iron ? nativeMaterialValue - 0x0200 : nativeMaterialValue;
            public override EquipSlots GetEquipSlot() => CustomMaterialRriClassifier.RriTemplateTable[TemplateIndex].EquipSlot;
            public override int GetMaterialArmorValue() => 0;
        }
    }
}
