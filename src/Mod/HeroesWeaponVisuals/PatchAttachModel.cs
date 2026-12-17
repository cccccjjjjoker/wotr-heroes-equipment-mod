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

    private static readonly MethodInfo Recreate = AccessTools.Method(typeof(UnitViewHandSlotData), "RecreateModel", Type.EmptyTypes);
    [ThreadStatic] private static bool rebuilding;

    private static void Prefix(UnitViewHandSlotData __instance)
    {
        var slot = __instance;
        if (rebuilding || !slot.IsInHand || slot.VisualModel != null || slot.VisibleItem == null ||
            slot.Character == null || !slot.Character.gameObject.activeSelf || slot.Slot.Disabled ||
            slot.Slot.Owner?.Unit?.IsPlayerFaction != true) return;
        try { rebuilding = true; Recreate.Invoke(slot, null); }
        catch (Exception ex) { Bootstrap.Log?.Error("[visuals] RecreateModel: " + ex); }
        finally { rebuilding = false; }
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
