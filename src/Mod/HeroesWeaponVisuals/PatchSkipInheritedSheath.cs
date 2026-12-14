using System;
using System.Reflection;
using HarmonyLib;
using Kingmaker.View.Equipment;
using UnityModManagerNet;

namespace HeroesWeaponVisuals;

[HarmonyPatch]
internal static class PatchSkipInheritedSheath
{
    private static MethodBase TargetMethod()
    {
        return AccessTools.Method(typeof(UnitViewHandSlotData), "ReattachSheath", Type.EmptyTypes);
    }

    private static bool Prefix(UnitViewHandSlotData __instance)
    {
        try
        {
            string text = PatchGetFxPrefab.BlueprintGuidOf(__instance);
            if (text == null || !ModelMap.BlueprintToPrefab.ContainsKey(text))
            {
                return true;
            }
            return false;
        }
        catch (Exception ex)
        {
            ModLogger log2 = Bootstrap.Log;
            if (log2 != null)
            {
                log2.Error("[visuals] sheath suppression failed: " + ex);
            }
            return true;
        }
    }
}
