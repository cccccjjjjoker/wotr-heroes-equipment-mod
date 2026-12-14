using System;
using System.Reflection;
using HarmonyLib;
using Kingmaker.Blueprints.Items.Weapons;
using Kingmaker.Enums;
using Kingmaker.Items;
using Kingmaker.View.Equipment;
using UnityModManagerNet;

namespace HeroesWeaponVisuals;

[HarmonyPatch]
internal static class PatchAttachModel
{
    private static MethodBase TargetMethod()
    {
        return AccessTools.Method(typeof(UnitViewHandSlotData), "AttachModel", Type.EmptyTypes);
    }

    private static void Postfix(UnitViewHandSlotData __instance)
    {
        try
        {
            if (__instance.VisibleItem is not ItemEntityWeapon item ||
                item.Blueprint?.Type?.Category != WeaponCategory.Scimitar) return;
            var model = __instance.VisualModel;
            if (model != null)
                WeaponBundle.ApplyScimitarHandRoll(item.Blueprint.AssetGuid.ToString(), model, __instance.IsInHand, __instance.IsOff);
        }
        catch (Exception ex)
        {
            ModLogger log3 = Bootstrap.Log;
            if (log3 != null)
            {
                log3.Error("[visuals] AttachModel failed: " + ex);
            }
        }
    }
}
