using System;
using System.Collections.Generic;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Blueprints.Items.Components;
using Kingmaker.Items;
using Kingmaker.UnitLogic;

namespace HeroesEquipmentMod;

[HarmonyPatch(typeof(ItemEntityArmor), "CanBeEquippedInternal", new Type[] { typeof(UnitDescriptor) })]
internal static class ShadowsteelArmorPatch
{
    internal static bool Enabled = true;

    private static BlueprintGuid _shadowsteelArmorGuid = BlueprintGuid.Parse("ec15818295fe5149b8826824e39d30b3");

    private static readonly BlueprintGuid LichMythicClassGuid = BlueprintGuid.Parse("5d501618a28bdc24c80007a5c937dcb7");

    private static readonly BlueprintGuid LichSpellbookGuid = BlueprintGuid.Parse("08a80074263809c4b9616aac05af90ae");

    private static readonly BlueprintGuid LichIncorporateFeatureGuid = BlueprintGuid.Parse("3f16e9caf7c683c40884c7c455ed26af");

    private static readonly HashSet<BlueprintGuid> FallbackMergeSpellbookGuids = new HashSet<BlueprintGuid>
    {
        BlueprintGuid.Parse("5a38c9ac8607890409fcb8f6342da6f4"),
        BlueprintGuid.Parse("5785f40e7b1bfc94ea078e7156aa9711"),
        BlueprintGuid.Parse("97cd3941ce333ce46ae09436287ed699"),
        BlueprintGuid.Parse("74b87962a97d56c4583979216631eb4c"),
        BlueprintGuid.Parse("05b105ddee654db4fb1547ba48ffa160"),
        BlueprintGuid.Parse("9e4b96d7b02f8c8498964aeee6eaef9b"),
        BlueprintGuid.Parse("cbc30bcc7b8adec48a53a6540f5596ae"),
        BlueprintGuid.Parse("58b15cc36ceda8942a7a29aafa755452"),
        BlueprintGuid.Parse("b3db3766a4b605040b366265e2af0e50"),
        BlueprintGuid.Parse("cc2052732997b654e93eac268a39a0a9"),
        BlueprintGuid.Parse("cb9d75e5cb08572439a6b5cd562297a5"),
        BlueprintGuid.Parse("cb0be5988031ebe4c947086a1170eacc"),
        BlueprintGuid.Parse("b897fe0947e4b804082b1a687c21e6e2"),
        BlueprintGuid.Parse("fb4e216b322d3924e9c7041016b46999"),
        BlueprintGuid.Parse("dd04f9239f655ea438976742728e4909"),
        BlueprintGuid.Parse("67b574abd845f3e42983ea6eb53a6f90"),
        BlueprintGuid.Parse("b242f991107095d41ae129f46ed5d97a"),
        BlueprintGuid.Parse("33903fe5c4abeaa45bc249adb9d98848"),
        BlueprintGuid.Parse("3ed7e38dc8134af28e1a2b105f74fb7b"),
        BlueprintGuid.Parse("d09794fb6f93e4a40929a965b434070d")
    };

    private static BlueprintCharacterClass _cachedLichClass;

    private static BlueprintFeatureSelectMythicSpellbook _cachedMergeSelect;

    internal static void Init(ModData data)
    {
        if (data == null)
        {
            Enabled = true;
            return;
        }
        Enabled = !data.ShadowsteelUseFallbackScheme2;
        foreach (ItemDef item in data.Items)
        {
            if (item != null && string.Equals(item.Slug, "shadowsteel-armor", StringComparison.Ordinal) && item.ItemGuid != BlueprintGuid.Empty)
            {
                _shadowsteelArmorGuid = item.ItemGuid;
                break;
            }
        }
    }

    private static void Postfix(ItemEntityArmor __instance, UnitDescriptor owner, ref bool __result)
    {
        if (__result || !Enabled || !Main.Enabled || __instance?.Blueprint == null || owner == null || __instance.Blueprint.AssetGuid != _shadowsteelArmorGuid)
        {
            return;
        }
        foreach (EquipmentRestriction component in __instance.Blueprint.GetComponents<EquipmentRestriction>())
        {
            if (component != null && !component.CanBeEquippedBy(owner))
            {
                return;
            }
        }
        if (IsLichOrMergeableArcane(owner))
        {
            __result = true;
        }
    }

    private static bool IsLichOrMergeableArcane(UnitDescriptor owner)
    {
        BlueprintCharacterClass blueprintCharacterClass = _cachedLichClass ?? (_cachedLichClass = ResourcesLibrary.TryGetBlueprint<BlueprintCharacterClass>(LichMythicClassGuid));
        if (blueprintCharacterClass != null && owner.Progression.GetClassLevel(blueprintCharacterClass) > 0)
        {
            return true;
        }
        foreach (Kingmaker.UnitLogic.Spellbook spellbook in owner.Spellbooks)
        {
            if (spellbook?.Blueprint != null && (spellbook.Blueprint.AssetGuid == LichSpellbookGuid || (spellbook.IsMythic && spellbook.Blueprint.IsArcane)))
            {
                return true;
            }
        }
        BlueprintFeatureSelectMythicSpellbook blueprintFeatureSelectMythicSpellbook = _cachedMergeSelect ?? (_cachedMergeSelect = ResourcesLibrary.TryGetBlueprint<BlueprintFeatureSelectMythicSpellbook>(LichIncorporateFeatureGuid));
        if (blueprintFeatureSelectMythicSpellbook != null && blueprintFeatureSelectMythicSpellbook.AllowedSpellbooks.Length > 0)
        {
            ReferenceArrayProxy<BlueprintSpellbook, BlueprintSpellbookReference> allowedSpellbooks = blueprintFeatureSelectMythicSpellbook.AllowedSpellbooks;
            for (int i = 0; i < allowedSpellbooks.Length; i++)
            {
                BlueprintSpellbook blueprintSpellbook = allowedSpellbooks[i];
                if (blueprintSpellbook != null && owner.GetSpellbook(blueprintSpellbook) != null)
                {
                    return true;
                }
            }
        }
        foreach (Kingmaker.UnitLogic.Spellbook spellbook2 in owner.Spellbooks)
        {
            if (spellbook2?.Blueprint != null && FallbackMergeSpellbookGuids.Contains(spellbook2.Blueprint.AssetGuid))
            {
                return true;
            }
        }
        return false;
    }
}
