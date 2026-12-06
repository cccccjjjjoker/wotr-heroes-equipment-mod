using System;
using HarmonyLib;
using UnityEngine;
using UnityModManagerNet;

namespace HeroesEquipmentMod
{
    public static class Main
    {
        internal static UnityModManagerNet.UnityModManager.ModEntry ModEntry;
        internal static bool Enabled = true;

        public static bool Load(UnityModManagerNet.UnityModManager.ModEntry modEntry)
        {
            ModEntry = modEntry;
            modEntry.OnToggle = OnToggle;
            try
            {
                var data = ModData.Load(modEntry.Path);
                HeroesWeaponVisuals.Bootstrap.Init(modEntry.Path, modEntry.Logger);
                UiTweaks.Apply(data);
                SoulreaverRefund.Warn = msg => modEntry.Logger.Warning(msg);
                SoulreaverRefund.Init(data);
                ThunderStaffBonuses.Init(data);
                ShadowsteelArmorPatch.Init(data);
                EquipmentMechanics.Init(data, modEntry);
                // attribute-driven patches (damage / buff / rest hooks) are applied here; the
                // single UiTweaks patch above is applied by hand in its own class
                new Harmony("HeroesEquipmentMod.hooks").PatchAll(typeof(Main).Assembly);
                // Blueprint registration cannot succeed at mod-load time: the game fills its
                // GuidClassBinder type cache (StartGameLoader.PrepareTypeCache) only after all UMM
                // mods are loaded, so every .jbp parse before that fails with "Error resolving
                // type". The Driver therefore probes and registers every tick until it succeeds
                // (Registrar.RegisterBlueprintsWhenReady), then injects strings and vendor rows.

                var host = new GameObject("HeroesEquipmentMod.Driver");
                UnityEngine.Object.DontDestroyOnLoad(host);
                host.hideFlags = HideFlags.HideAndDontSave;
                var driver = host.AddComponent<Driver>();
                driver.Init(data, modEntry);

                modEntry.Logger.Log($"loaded: {data.Items.Count} items / {data.BlueprintFiles.Count} blueprint files / "
                                    + $"{data.Loc.Count} strings / {data.Vendors.Count} vendor rows "
                                    + "(registration retried each tick until the game's type cache is ready)");
                return true;
            }
            catch (Exception e)
            {
                modEntry.Logger.Error("load failed: " + e);
                return false;
            }
        }

        private static bool OnToggle(UnityModManagerNet.UnityModManager.ModEntry modEntry, bool value)
        {
            Enabled = value;
            if (value)
                Driver.NotifyEnabled();
            return true;
        }
    }
}
