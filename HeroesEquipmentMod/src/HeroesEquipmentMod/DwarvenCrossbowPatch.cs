using HarmonyLib;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items.Weapons;
using Kingmaker.UnitLogic;
using Kingmaker.Utility;

namespace HeroesEquipmentMod
{
    /// <summary>
    /// Restores the 70 ft range on Dwarven Crossbow while allowing its BlueprintWeaponType
    /// to point to vanilla HeavyCrossbow so native Weapon Focus / Improved Critical apply.
    /// Scoped strictly to Dwarven Crossbow's weapon blueprint without touching Stats.ReachRange
    /// or any other weapon.
    /// </summary>
    [HarmonyPatch(typeof(UnitDescriptor), nameof(UnitDescriptor.GetWeaponRange), new[] { typeof(BlueprintItemWeapon) })]
    internal static class DwarvenCrossbowRangePatch
    {
        private static readonly BlueprintGuid DwarvenCrossbowGuid =
            BlueprintGuid.Parse("1493644d77cb52bd9e31e8d12b5444ea");

        private static void Postfix(UnitDescriptor __instance, BlueprintItemWeapon weapon, ref Feet __result)
        {
            if (!Main.Enabled || __instance == null || weapon == null)
                return;
            if (weapon.AssetGuid != DwarvenCrossbowGuid)
                return;

            var baseRange = __instance.State.Features.PointBlankRange ? 30.Feet() : 70.Feet();
            __result = baseRange + __instance.Stats.ReachRange;
        }
    }
}
