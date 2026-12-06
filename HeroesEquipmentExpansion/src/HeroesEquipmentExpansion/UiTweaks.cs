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

namespace HeroesEquipmentExpansion
{
    /// <summary>
    /// Hides the redundant "+N" enhancement badge next to item titles strictly for this
    /// expansion's own item blueprints so vanilla and phase-1 items stay untouched.
    /// </summary>
    internal static class UiTweaks
    {
        private static readonly Regex TrailingBonus = new Regex(@"\s*\+\s*\d+\s*$", RegexOptions.Compiled);
        private static HashSet<BlueprintGuid> _ours = new HashSet<BlueprintGuid>();

        internal static void Apply(ModData data)
        {
            _ours = data?.ItemGuidSet ?? new HashSet<BlueprintGuid>();
            try
            {
                var harmony = new Harmony("HeroesEquipmentExpansion.ui");

                var bonus = AccessTools.Method(typeof(UIUtilityItem), "GetEnhancementBonus",
                    new[] { typeof(ItemEntity) });
                if (bonus == null)
                {
                    Main.ModEntry?.Logger.Warning("ui tweak: UIUtilityItem.GetEnhancementBonus not found");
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
                    Main.ModEntry?.Logger.Warning("ui tweak: ItemTooltipData.GetText not found");
                }
                else
                {
                    harmony.Patch(getText, postfix: new HarmonyMethod(typeof(UiTweaks).GetMethod(
                        nameof(StripNameBonus), BindingFlags.Static | BindingFlags.NonPublic)));
                }

                Main.ModEntry?.Logger.Log($"ui tweak: enhancement readout hidden for {_ours.Count} expansion items");
            }
            catch (Exception e)
            {
                Main.ModEntry?.Logger.Error("ui tweak failed: " + e);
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
