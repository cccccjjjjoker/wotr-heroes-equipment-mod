using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items;
using Kingmaker.Items;
using Kingmaker.UI.Common;
using Kingmaker.UI.MVVM._VM.Tooltip.Templates;
using Kingmaker.UI.Tooltip;

namespace HeroesEquipmentMod;

internal static class UiTweaks
{
    private static readonly Regex TrailingBonus = new Regex("\\s*\\+\\s*\\d+\\s*$", RegexOptions.Compiled);

    private static HashSet<BlueprintGuid> _ours = new HashSet<BlueprintGuid>();

    internal static void Apply(ModData data)
    {
        _ours = data.ItemGuidSet;
        try
        {
            Harmony harmony = new Harmony("HeroesEquipmentMod.ui");
            MethodInfo methodInfo = AccessTools.Method(typeof(UIUtilityItem), "GetEnhancementBonus", new Type[1] { typeof(ItemEntity) });
            if (methodInfo == null)
            {
                Main.ModEntry.Logger.Error("ui tweak: UIUtilityItem.GetEnhancementBonus not found");
            }
            else
            {
                harmony.Patch(methodInfo, new HarmonyMethod(typeof(UiTweaks).GetMethod("HideEnhancement", BindingFlags.Static | BindingFlags.NonPublic)));
            }
            MethodInfo methodInfo2 = AccessTools.Method(typeof(ItemTooltipData), "GetText", new Type[1] { typeof(TooltipElement) });
            if (methodInfo2 == null)
            {
                Main.ModEntry.Logger.Error("ui tweak: ItemTooltipData.GetText not found");
            }
            else
            {
                harmony.Patch(methodInfo2, null, new HarmonyMethod(typeof(UiTweaks).GetMethod("StripNameBonus", BindingFlags.Static | BindingFlags.NonPublic)));
            }
            Main.ModEntry.Logger.Log($"ui tweak: enhancement readout hidden for {_ours.Count} items");
        }
        catch (Exception ex)
        {
            Main.ModEntry.Logger.Error("ui tweak failed: " + ex);
        }
    }

    private static bool HideEnhancement(ItemEntity item, ref string __result)
    {
        BlueprintItem blueprintItem = item?.Blueprint;
        if (blueprintItem == null || !_ours.Contains(blueprintItem.AssetGuid))
        {
            return true;
        }
        __result = "";
        return false;
    }

    private static void StripNameBonus(ItemTooltipData __instance, TooltipElement type, ref string __result)
    {
        if (type == TooltipElement.Name && !string.IsNullOrEmpty(__result) && IsOurs(__instance))
        {
            __result = TrailingBonus.Replace(__result, "");
        }
    }

    private static bool IsOurs(ItemTooltipData data)
    {
        ItemEntity itemEntity = data?.Item;
        if (itemEntity != null)
        {
            if (itemEntity.Blueprint != null)
            {
                return _ours.Contains(itemEntity.Blueprint.AssetGuid);
            }
            return false;
        }
        BlueprintItem blueprintItem = data?.BlueprintItem;
        if (blueprintItem != null)
        {
            return _ours.Contains(blueprintItem.AssetGuid);
        }
        return false;
    }
}
