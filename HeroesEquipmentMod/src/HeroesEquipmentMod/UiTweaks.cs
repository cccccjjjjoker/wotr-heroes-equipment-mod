using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Items;
using Kingmaker.UI.Common;
using Kingmaker.UI.MVVM._VM.Tooltip.Templates;
using Kingmaker.UI.Tooltip;

namespace HeroesEquipmentMod
{
    /// <summary>
    /// 0.1.12r: removes the "+N" that the game prints next to the item name on the item card.
    ///
    /// Two independent sources are covered:
    ///  1) TooltipElement.Enhancement — a separate brick the tooltip renders next to the title.
    ///     Filled from UIUtilityItem.GetEnhancementBonus(ItemEntity); blanked here for our items.
    ///  2) TooltipElement.Name — if any path ever bakes "+N" into the name text (vanilla does not,
    ///     it keeps +N in the blueprint name instead), the trailing "+N" is stripped in
    ///     ItemTooltipData.GetText, which is the single choke point both tooltip templates use.
    ///
    /// Both patches key off the item's blueprint guid, so vanilla weapons are untouched.
    /// </summary>
    internal static class UiTweaks
    {
        private static readonly Regex TrailingBonus = new Regex(@"\s*\+\s*\d+\s*$", RegexOptions.Compiled);

        private static HashSet<BlueprintGuid> _ours = new HashSet<BlueprintGuid>();

        internal static void Apply(ModData data)
        {
            _ours = data.ItemGuidSet;
            try
            {
                var harmony = new Harmony("HeroesEquipmentMod.ui");

                var bonus = AccessTools.Method(typeof(UIUtilityItem), "GetEnhancementBonus",
                                               new[] { typeof(ItemEntity) });
                if (bonus == null)
                {
                    Main.ModEntry.Logger.Error("ui tweak: UIUtilityItem.GetEnhancementBonus not found");
                }
                else
                {
                    harmony.Patch(bonus, prefix: new HarmonyMethod(typeof(UiTweaks).GetMethod(
                        nameof(HideEnhancement), BindingFlags.Static | BindingFlags.NonPublic)));
                }

                var getText = AccessTools.Method(typeof(ItemTooltipData), "GetText",
                                                 new[] { typeof(TooltipElement) });
                if (getText == null)
                {
                    Main.ModEntry.Logger.Error("ui tweak: ItemTooltipData.GetText not found");
                }
                else
                {
                    harmony.Patch(getText, postfix: new HarmonyMethod(typeof(UiTweaks).GetMethod(
                        nameof(StripNameBonus), BindingFlags.Static | BindingFlags.NonPublic)));
                }

                Main.ModEntry.Logger.Log($"ui tweak: enhancement readout hidden for {_ours.Count} items");
            }
            catch (Exception e)
            {
                Main.ModEntry.Logger.Error("ui tweak failed: " + e);
            }
        }

        private static bool HideEnhancement(ItemEntity item, ref string __result)
        {
            var blueprint = item?.Blueprint;
            if (blueprint == null || !_ours.Contains(blueprint.AssetGuid))
                return true;
            __result = "";
            return false;
        }

        private static void StripNameBonus(ItemTooltipData __instance, TooltipElement type, ref string __result)
        {
            if (type != TooltipElement.Name || string.IsNullOrEmpty(__result))
                return;
            if (!IsOurs(__instance))
                return;
            __result = TrailingBonus.Replace(__result, "");
        }

        private static bool IsOurs(ItemTooltipData data)
        {
            var item = data?.Item;
            if (item != null)
                return item.Blueprint != null && _ours.Contains(item.Blueprint.AssetGuid);
            var blueprint = data?.BlueprintItem;
            return blueprint != null && _ours.Contains(blueprint.AssetGuid);
        }
    }
}