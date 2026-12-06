using System.Collections.Generic;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.UnitLogic;

namespace HeroesEquipmentExpansion
{
    internal static class EquipmentResourcePatches
    {
        private static readonly HashSet<BlueprintGuid> EquipmentResourceGuids = new HashSet<BlueprintGuid>();

        internal static void Init(ModData data)
        {
            EquipmentResourceGuids.Clear();
            if (data == null)
                return;

            foreach (var item in data.Items)
                EquipmentResourceGuids.UnionWith(item.AbilityResourceGuids);
        }

        private static bool IsExpansionEquipmentResource(BlueprintScriptableObject blueprint)
        {
            return blueprint is BlueprintAbilityResource
                && EquipmentResourceGuids.Contains(blueprint.AssetGuid)
                && Registrar.RegisteredModGuids.Contains(blueprint.AssetGuid);
        }

        [HarmonyPatch(typeof(UnitAbilityResourceCollection), nameof(UnitAbilityResourceCollection.Add), new[] { typeof(BlueprintScriptableObject), typeof(bool) })]
        private static class PreserveEquipmentResourceOnAddPatch
        {
            private static void Prefix(UnitAbilityResourceCollection __instance, BlueprintScriptableObject blueprint, ref bool restoreAmount)
            {
                if (restoreAmount && IsExpansionEquipmentResource(blueprint) && __instance.ContainsResource(blueprint))
                    restoreAmount = false;
            }
        }

        [HarmonyPatch(typeof(UnitAbilityResourceCollection), nameof(UnitAbilityResourceCollection.Remove), new[] { typeof(BlueprintScriptableObject) })]
        private static class PreserveEquipmentResourceOnRemovePatch
        {
            private static bool Prefix(BlueprintScriptableObject blueprint, Dictionary<BlueprintScriptableObject, UnitAbilityResource> ___m_Resources)
            {
                if (!IsExpansionEquipmentResource(blueprint)
                    || !___m_Resources.TryGetValue(blueprint, out var resource) || resource.RetainCount > 1)
                    return true;

                // Keep the amount in the native save data at zero retainers so rest and combat resets still work.
                if (resource.RetainCount == 1)
                    resource.Release();
                return false;
            }
        }
    }
}
