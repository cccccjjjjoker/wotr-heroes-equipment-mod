using System;
using HarmonyLib;
using UnityEngine;
using UnityModManagerNet;

namespace HeroesEquipmentExpansion;

public static class Main
{
    internal static ModEntry ModEntry;

    internal static bool Enabled = true;

    public static bool Load(ModEntry modEntry)
    {
        ModEntry = modEntry;

        try
        {
            ModData modData = ModData.Load(System.IO.Path.Combine(modEntry.Path, "Expansion"));
            UiTweaks.Apply(modData);
            EquipmentVisualTintPatch.Init(modData);
            MetamagicPatches.Init(modData, modEntry);
            ExpansionMechanics.Init(modData, modEntry);

            GameObject gameObject = new GameObject("HeroesEquipmentExpansion.Driver");
            UnityEngine.Object.DontDestroyOnLoad(gameObject);
            gameObject.hideFlags = HideFlags.HideAndDontSave;
            gameObject.AddComponent<Driver>().Init(modData, modEntry);
            modEntry.Logger.Log($"0.3.0 expansion: {modData.Items.Count} items / {modData.BlueprintFiles.Count} blueprint files / " + $"{modData.Sets.Count} sets / {modData.Mechanics.Count} mechanics / " + $"{modData.Loc.Count} strings / {modData.Vendors.Count} vendor rows");
            return true;
        }
        catch (Exception ex)
        {
            modEntry.Logger.Error("load failed: " + ex);
            return false;
        }
    }

    internal static bool SetEnabled(bool value)
    {
        Enabled = value;

        if (value)
        {
            Driver.NotifyEnabled();
        }
        return true;
    }
}
