using System;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items.Weapons;
using Kingmaker.UnitLogic;
using Kingmaker.Utility;

namespace HeroesEquipmentMod;

[HarmonyPatch(typeof(UnitDescriptor), "GetWeaponRange", new Type[] { typeof(BlueprintItemWeapon) })]
internal static class DwarvenCrossbowRangePatch
{
    private static readonly BlueprintGuid DwarvenCrossbowGuid = BlueprintGuid.Parse("1493644d77cb52bd9e31e8d12b5444ea");

    private static void Postfix(UnitDescriptor __instance, BlueprintItemWeapon weapon, ref Feet __result)
    {
        if (!Main.Enabled || __instance == null || weapon == null) return;
        if (weapon.AssetGuid == DwarvenCrossbowGuid)
        {
            Feet feet = (__instance.State.Features.PointBlankRange ? 30.Feet() : 70.Feet());
            __result = feet + __instance.Stats.ReachRange;
        }
        if (weapon.IsRanged && !__instance.State.Features.PointBlankRange)
            __result += HeroesEquipmentExpansion.ExpansionMechanics.RangeBonus(__instance.Unit, weapon).Feet();
    }
}
