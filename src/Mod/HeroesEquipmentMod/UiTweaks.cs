using System;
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

    [HarmonyPatch(typeof(UIUtilityItem), "GetEnhancementBonus", new Type[] { typeof(ItemEntity) })]
    private static class Enhancement
    {
        static bool Prefix(ItemEntity item, ref string __result)
        {
            if (!Main.Enabled || !Resonance.IsEquipment(item?.Blueprint)) return true;
            __result = "";
            return false;
        }
    }

    [HarmonyPatch(typeof(ItemTooltipData), "GetText", new Type[] { typeof(TooltipElement) })]
    private static class Name
    {
        static void Postfix(ItemTooltipData __instance, TooltipElement type, ref string __result)
        {
            if (Main.Enabled && type == TooltipElement.Name && !string.IsNullOrEmpty(__result) &&
                Resonance.IsEquipment(__instance.Item?.Blueprint ?? __instance.BlueprintItem))
                __result = TrailingBonus.Replace(__result, "");
        }
    }
}
