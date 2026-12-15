using System;
using HarmonyLib;
using Kingmaker.Localization;

namespace HeroesEquipmentMod;

// The installed game calls OnLocaleChanged after it replaces CurrentPack and
// before it repaints localized text. This build has no ILocaleChangedHandler.
[HarmonyPatch(typeof(LocalizationManager), "OnLocaleChanged", new Type[] { })]
internal static class EquipmentLocale
{
    internal static bool EventDriven { get; private set; }

    private static bool Prepare()
    {
        if (!ChainCasting.Options.EventDrivenLocalization) return false;
        var method = AccessTools.DeclaredMethod(typeof(LocalizationManager), "OnLocaleChanged", Type.EmptyTypes);
        EventDriven = method != null && method.IsStatic && method.ReturnType == typeof(void);
        if (!EventDriven) Main.ModEntry?.Logger.Warning("Locale callback unavailable. Using periodic localization checks.");
        return EventDriven;
    }

    private static void Prefix()
    {
        if (!EventDriven) return;
        try { Driver.RefreshLocalization(); }
        catch (Exception ex)
        {
            if (EventDriven) Main.ModEntry?.Logger.Warning("Using periodic localization checks: " + ex.Message);
            EventDriven = false;
        }
    }
}
