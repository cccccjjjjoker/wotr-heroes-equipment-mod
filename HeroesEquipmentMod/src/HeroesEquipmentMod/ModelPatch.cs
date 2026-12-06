using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Enums;
using Kingmaker.Items;
using Kingmaker.View.Equipment;
using UnityEngine;

namespace HeroesWeaponVisuals
{
    /// <summary>
    /// Forces the hand slot to render our prefab for the mapped blueprints and leaves a one-shot
    /// diagnostic trail in Player.log (what the game asked for, what we returned, what got attached).
    /// </summary>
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
                string blueprintGuid = BlueprintGuidOf(__instance);
                if (blueprintGuid == null)
                {
                    return;
                }

                // 蓝图已经指到我们自己的 prefab，游戏原生链路会返回嫁接好的 rig，
                // 这里再包一次反而会把我们的网格当供体几何剥掉
                if (WeaponBundle.IsRedirected(blueprintGuid))
                {
                    return;
                }

                GameObject prefab;
                if (!WeaponBundle.TryGetPrefab(blueprintGuid, out prefab))
                {
                    return;
                }

                if (WeaponBundle.LogOnce("ask:" + blueprintGuid))
                {
                    Bootstrap.Log?.Log($"[visuals] GetFxPrefab('{blueprintGuid}') game wanted "
                                  + $"{(__result == null ? "<null>" : __result.name)} inHand={__instance.IsInHand} "
                                  + $"-> override '{prefab.name}'");
                }

                // mount our mesh inside the donor's rig so its EquipmentOffsets / grip offsets /
                // joint anchors keep working (off-hand placement depends on them); falls back to the
                // bare wrapper if the blueprint has no donor prefab at all
                GameObject grafted = WeaponBundle.GraftOntoDonor(blueprintGuid, __result);
                if (grafted == null)
                {
                    WeaponBundle.GraftShaders(__result, prefab);
                    __result = prefab;
                }
                else
                {
                    __result = grafted;
                }
            }
            catch (Exception e)
            {
                Bootstrap.Log?.Error("[visuals] GetFxPrefab override failed: " + e);
            }
        }

        internal static string BlueprintGuidOf(UnitViewHandSlotData slot)
        {
            try
            {
                ItemEntity item = slot.VisibleItem;
                if (item == null)
                {
                    return null;
                }

                BlueprintScriptableObject blueprint = item.Blueprint as BlueprintScriptableObject;
                return blueprint == null ? null : blueprint.AssetGuid.ToString();
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    /// <summary>
    /// The blueprints inherit their donor's sheath model, which is a native weapon in its own right
    /// (for a staff: a second, longer quarterstaff lying across the character's back). With our own
    /// model also drawn the doll shows the weapon twice. The hand slot knows which item it is
    /// showing, so intercept there and simply skip the sheath pass for our blueprints; when the
    /// weapon is sheathed our own model is used instead (BeltModel stays null).
    /// </summary>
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
                string blueprintGuid = PatchGetFxPrefab.BlueprintGuidOf(__instance);
                if (blueprintGuid == null || !ModelMap.BlueprintToPrefab.ContainsKey(blueprintGuid))
                {
                    return true;
                }

                if (WeaponBundle.LogOnce("nosheath:" + blueprintGuid))
                {
                    Bootstrap.Log?.Log($"[visuals] skipped inherited sheath model for '{blueprintGuid}'");
                }

                return false;
            }
            catch (Exception e)
            {
                Bootstrap.Log?.Error("[visuals] sheath suppression failed: " + e);
                return true;
            }
        }
    }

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
                string blueprintGuid = PatchGetFxPrefab.BlueprintGuidOf(__instance);
                if (blueprintGuid == null)
                {
                    return;
                }

                GameObject model = __instance.VisualModel;
                if (model != null && __instance.VisibleItem is ItemEntityWeapon weapon
                    && weapon.Blueprint.Type?.Category == WeaponCategory.Scimitar)
                {
                    WeaponBundle.ApplyScimitarHandRoll(blueprintGuid, model, __instance.IsInHand, __instance.IsOff);
                }

                if (!WeaponBundle.LogOnce("attach:" + blueprintGuid))
                {
                    return;
                }

                if (model == null)
                {
                    Bootstrap.Log?.Log($"[visuals] AttachModel('{blueprintGuid}'): VisualModel is null");
                    return;
                }

                Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
                bool hasBounds = false;
                Bounds bounds = default(Bounds);
                string firstMaterial = "<none>";
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer renderer = renderers[i];
                    if (renderer == null)
                    {
                        continue;
                    }

                    if (!hasBounds)
                    {
                        bounds = renderer.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        bounds.Encapsulate(renderer.bounds);
                    }

                    if (firstMaterial == "<none>" && renderer.sharedMaterial != null)
                    {
                        firstMaterial = renderer.sharedMaterial.name + " / "
                                        + (renderer.sharedMaterial.shader == null
                                            ? "<no shader>"
                                            : renderer.sharedMaterial.shader.name);
                    }
                }

                Transform parent = model.transform.parent;
                Bootstrap.Log?.Log($"[visuals] AttachModel('{blueprintGuid}'): '{model.name}' active={model.activeInHierarchy} "
                              + $"children={model.transform.childCount} renderers={renderers.Length} "
                              + $"parent={(parent == null ? "<none>" : parent.name)} "
                              + $"worldPos={model.transform.position} worldScale={model.transform.lossyScale} "
                              + (hasBounds ? $"boundsSize={bounds.size} boundsCenter={bounds.center} " : "bounds=<none> ")
                              + $"material={firstMaterial}");
            }
            catch (Exception e)
            {
                Bootstrap.Log?.Error("[visuals] AttachModel diagnostics failed: " + e);
            }
        }
    }
}
