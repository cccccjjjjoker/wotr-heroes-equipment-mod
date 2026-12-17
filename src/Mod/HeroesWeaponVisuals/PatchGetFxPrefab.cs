using System;
using System.Reflection;
using HarmonyLib;
using Kingmaker.View.Equipment;
using UnityEngine;
using UnityModManagerNet;

namespace HeroesWeaponVisuals;

[HarmonyPatch]
internal static class PatchGetFxPrefab
{
    private static MethodBase TargetMethod()
    {
        return AccessTools.Method(typeof(UnitViewHandSlotData), "GetFxPrefab", Type.EmptyTypes);
    }

    private static void Postfix(UnitViewHandSlotData __instance, ref GameObject __result)
    {
        try
        {
            string text = BlueprintGuidOf(__instance);
            if (text == null) return;
            if (WeaponBundle.IsRedirected(text))
            {
                if (__result == null) __result = WeaponBundle.Recover(text);
                return;
            }
            if (!WeaponBundle.TryGetPrefab(text, out var prefab))
            {
                return;
            }
            GameObject gameObject = WeaponBundle.GraftOntoDonor(text, __result);
            if (gameObject == null)
            {
                WeaponBundle.GraftShaders(__result, prefab);
                __result = prefab;
            }
            else
            {
                __result = gameObject;
            }
        }
        catch (Exception ex)
        {
            ModLogger log2 = Bootstrap.Log;
            if (log2 != null)
            {
                log2.Error("[visuals] GetFxPrefab override failed: " + ex);
            }
        }
    }

    internal static string BlueprintGuidOf(UnitViewHandSlotData slot)
    {
        try
        {
            return slot.VisibleItem?.Blueprint?.AssetGuid.ToString();
        }
        catch (Exception)
        {
            return null;
        }
    }
}
