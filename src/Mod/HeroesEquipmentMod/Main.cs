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

    internal static bool BlocksLegacy(bool enabled, bool active) => enabled || active;

    public static bool Load(ModEntry modEntry)
    {
        var legacy = UnityModManager.FindMod("HeroesEquipmentExpansion");
        if (legacy != null && BlocksLegacy(legacy.Enabled, legacy.Active))
        {
            modEntry.Logger.Error("请在 UMM 中停用旧版 HeroesEquipmentExpansion 或移出旧目录，再重启游戏。"); return false;
        }
        if (legacy != null)
            modEntry.Logger.Log("旧版 HeroesEquipmentExpansion 已停用，可保留或移走其目录。");
        ModEntry = modEntry;
        modEntry.OnToggle = OnToggle;
        try
        {
            ModData modData = ModData.Load(modEntry.Path);
            Resonance.Load(modEntry.Path);
            ChainCasting.Initialize(modEntry);
            if (!HeroesEquipmentExpansion.Main.Load(modEntry)) return false;
            Bootstrap.Init(modEntry.Path, modEntry.Logger);
            SoulreaverRefund.Warn = delegate (string msg)
            {
                modEntry.Logger.Warning(msg);
            };
            SoulreaverRefund.Init(modData);
            ShadowsteelArmorPatch.Init(modData);
            EquipmentVisualTintPatch.Init(modData, HeroesEquipmentExpansion.Main.Content);
            EquipmentMechanics.Init(modData, modEntry);
            EquipmentIndex.Init(modData, HeroesEquipmentExpansion.Main.Content);
            EquipmentRules.Subscribe();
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
        StaffEffects.Refresh();
        ChainCasting.Refresh();
        HeroesEquipmentExpansion.Main.SetEnabled(value);
        if (value)
        {
            Driver.NotifyEnabled();
        }
        return true;
    }
}
