using System;
using HarmonyLib;
using HeroesWeaponVisuals;
using UnityEngine;
using UnityModManagerNet;

namespace HeroesEquipmentMod;

public static class Main
{
    internal static ModEntry ModEntry;

    internal static bool Enabled = true;

    public static bool Load(ModEntry modEntry)
    {
        if (UnityModManager.FindMod("HeroesEquipmentExpansion") != null)
        {
            modEntry.Logger.Error("请先移出旧 HeroesEquipmentExpansion 文件夹，避免重复注册。"); return false;
        }
        ModEntry = modEntry;
        modEntry.OnToggle = OnToggle;
        try
        {
            ModData modData = ModData.Load(modEntry.Path);
            Resonance.Load(modEntry.Path);
            if (!HeroesEquipmentExpansion.Main.Load(modEntry)) return false;
            Bootstrap.Init(modEntry.Path, modEntry.Logger);
            UiTweaks.Apply(modData);
            SoulreaverRefund.Warn = delegate (string msg)
            {
                modEntry.Logger.Warning(msg);
            };
            SoulreaverRefund.Init(modData);
            ThunderStaffBonuses.Init(modData);
            ShadowsteelArmorPatch.Init(modData);
            EquipmentVisualTintPatch.Init(modData);
            EquipmentMechanics.Init(modData, modEntry);
            new Harmony("HeroesEquipmentMod.hooks").PatchAll(typeof(Main).Assembly);
            GameObject gameObject = new GameObject("HeroesEquipmentMod.Driver");
            UnityEngine.Object.DontDestroyOnLoad(gameObject);
            gameObject.hideFlags = HideFlags.HideAndDontSave;
            gameObject.AddComponent<Driver>().Init(modData, modEntry);
            modEntry.Logger.Log($"loaded: {modData.Items.Count} items / {modData.BlueprintFiles.Count} blueprint files / " + $"{modData.Loc.Count} strings / {modData.Vendors.Count} vendor rows " + "(registration retried each tick until the game's type cache is ready)");
            return true;
        }
        catch (Exception ex)
        {
            modEntry.Logger.Error("load failed: " + ex);
            return false;
        }
    }

    private static bool OnToggle(ModEntry modEntry, bool value)
    {
        Enabled = value;
        HeroesEquipmentExpansion.Main.SetEnabled(value);
        if (value)
        {
            Driver.NotifyEnabled();
        }
        return true;
    }
}
