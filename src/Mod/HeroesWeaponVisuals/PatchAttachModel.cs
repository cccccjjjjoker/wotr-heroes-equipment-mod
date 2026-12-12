using System;
using System.Reflection;
using HarmonyLib;
using Kingmaker.Blueprints.Items.Weapons;
using Kingmaker.Enums;
using Kingmaker.Items;
using Kingmaker.View.Equipment;
using UnityEngine;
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
            string text = PatchGetFxPrefab.BlueprintGuidOf(__instance);
            if (text == null)
            {
                return;
            }
            GameObject visualModel = __instance.VisualModel;
            if (visualModel != null && __instance.VisibleItem is ItemEntityWeapon itemEntityWeapon)
            {
                BlueprintWeaponType type = itemEntityWeapon.Blueprint.Type;
                if (type != null && type.Category == WeaponCategory.Scimitar)
                {
                    WeaponBundle.ApplyScimitarHandRoll(text, visualModel, __instance.IsInHand, __instance.IsOff);
                }
            }
            if (!WeaponBundle.LogOnce("attach:" + text))
            {
                return;
            }
            if (visualModel == null)
            {
                ModLogger log = Bootstrap.Log;
                if (log != null)
                {
                    log.Log("[visuals] AttachModel('" + text + "'): VisualModel is null");
                }
                return;
            }
            Renderer[] componentsInChildren = visualModel.GetComponentsInChildren<Renderer>(includeInactive: true);
            bool flag = false;
            Bounds bounds = default(Bounds);
            string text2 = "<none>";
            foreach (Renderer renderer in componentsInChildren)
            {
                if (!(renderer == null))
                {
                    if (!flag)
                    {
                        bounds = renderer.bounds;
                        flag = true;
                    }
                    else
                    {
                        bounds.Encapsulate(renderer.bounds);
                    }
                    if (text2 == "<none>" && renderer.sharedMaterial != null)
                    {
                        text2 = renderer.sharedMaterial.name + " / " + ((renderer.sharedMaterial.shader == null) ? "<no shader>" : renderer.sharedMaterial.shader.name);
                    }
                }
            }
            Transform parent = visualModel.transform.parent;
            ModLogger log2 = Bootstrap.Log;
            if (log2 != null)
            {
                log2.Log($"[visuals] AttachModel('{text}'): '{visualModel.name}' active={visualModel.activeInHierarchy} " + $"children={visualModel.transform.childCount} renderers={componentsInChildren.Length} " + "parent=" + ((parent == null) ? "<none>" : parent.name) + " " + $"worldPos={visualModel.transform.position} worldScale={visualModel.transform.lossyScale} " + (flag ? $"boundsSize={bounds.size} boundsCenter={bounds.center} " : "bounds=<none> ") + "material=" + text2);
            }
        }
        catch (Exception ex)
        {
            ModLogger log3 = Bootstrap.Log;
            if (log3 != null)
            {
                log3.Error("[visuals] AttachModel diagnostics failed: " + ex);
            }
        }
    }
}
