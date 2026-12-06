using System;
using HarmonyLib;
using UnityEngine;
using UnityModManagerNet;

namespace HeroesEquipmentExpansion
{
    public static class Main
    {
        internal static UnityModManager.ModEntry ModEntry;
        internal static bool Enabled = true;

        public static bool Load(UnityModManager.ModEntry modEntry)
        {
            ModEntry = modEntry;
            modEntry.OnToggle = OnToggle;
            try
            {
                var data = ModData.Load(modEntry.Path);
                UiTweaks.Apply(data);
                MetamagicPatches.Init(data, modEntry);
                ExpansionMechanics.Init(data, modEntry);
                new Harmony("HeroesEquipmentExpansion.hooks").PatchAll(typeof(Main).Assembly);

                var host = new GameObject("HeroesEquipmentExpansion.Driver");
                UnityEngine.Object.DontDestroyOnLoad(host);
                host.hideFlags = HideFlags.HideAndDontSave;
                var driver = host.AddComponent<Driver>();
                driver.Init(data, modEntry);

                modEntry.Logger.Log(
                    $"loaded v0.2.0: {data.Items.Count} items / {data.BlueprintFiles.Count} blueprint files / "
                    + $"{data.Sets.Count} sets / {data.Mechanics.Count} mechanics / "
                    + $"{data.Loc.Count} strings / {data.Vendors.Count} vendor rows");
                return true;
            }
            catch (Exception e)
            {
                modEntry.Logger.Error("load failed: " + e);
                return false;
            }
        }

        private static bool OnToggle(UnityModManager.ModEntry modEntry, bool value)
        {
            Enabled = value;
            Driver.NotifyPhase1();
            if (value)
                Driver.NotifyEnabled();
            return true;
        }
    }
}
