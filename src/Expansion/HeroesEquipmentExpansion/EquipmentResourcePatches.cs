using ItemDef = HeroesEquipmentMod.ItemDef;
using System;
using System.Collections.Generic;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.UnitLogic;

namespace HeroesEquipmentExpansion;

internal static class EquipmentResourcePatches
{
    [HarmonyPatch(typeof(UnitAbilityResourceCollection), "Add", new Type[]
    {
        typeof(BlueprintScriptableObject),
        typeof(bool)
    })]
    private static class PreserveEquipmentResourceOnAddPatch
    {
        private static void Prefix(UnitAbilityResourceCollection __instance, BlueprintScriptableObject blueprint, ref bool restoreAmount)
        {
            if (restoreAmount && IsExpansionEquipmentResource(blueprint) && __instance.ContainsResource(blueprint))
            {
                restoreAmount = false;
            }
        }
    }

    [HarmonyPatch(typeof(UnitAbilityResourceCollection), "Remove", new Type[] { typeof(BlueprintScriptableObject) })]
    private static class PreserveEquipmentResourceOnRemovePatch
    {
        private static bool Prefix(BlueprintScriptableObject blueprint, Dictionary<BlueprintScriptableObject, UnitAbilityResource> ___m_Resources)
        {
            if (!IsExpansionEquipmentResource(blueprint) || !___m_Resources.TryGetValue(blueprint, out var value) || value.RetainCount > 1)
            {
                return true;
            }
            if (value.RetainCount == 1)
            {
                value.Release();
            }
            return false;
        }
    }

    private static readonly HashSet<BlueprintGuid> EquipmentResourceGuids = new HashSet<BlueprintGuid>();

    internal static void Init(AshanRules data)
    {
        EquipmentResourceGuids.Clear();
        if (data == null)
        {
            return;
        }
        foreach (ItemDef item in data.Items)
        {
            EquipmentResourceGuids.UnionWith(item.AbilityResourceGuids);
        }
    }

    private static bool IsExpansionEquipmentResource(BlueprintScriptableObject blueprint)
    {
        if (HeroesEquipmentMod.PathCharges.Owns(blueprint)) return true;
        if (blueprint is BlueprintAbilityResource && EquipmentResourceGuids.Contains(blueprint.AssetGuid))
        {
            return HeroesEquipmentMod.Registrar.AshanGuids.Contains(blueprint.AssetGuid);
        }
        return false;
    }
}
