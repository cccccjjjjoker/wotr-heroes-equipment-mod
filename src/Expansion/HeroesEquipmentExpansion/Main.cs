using System;
using UnityModManagerNet;

namespace HeroesEquipmentExpansion;

public static class Main
{
    internal static ModEntry ModEntry;

    internal static bool Enabled = true;

    internal static ModData Content { get; private set; }
    internal static Driver Equipment { get; private set; }

    public static bool Load(ModEntry modEntry)
    {
        ModEntry = modEntry;

        try
        {
            ModData modData = ModData.Load(System.IO.Path.Combine(modEntry.Path, "Expansion"));
            Content = modData;
            MetamagicPatches.Init(modData, modEntry);
            ExpansionMechanics.Init(modData, modEntry);

            Equipment = new Driver();
            Equipment.Init(modData, modEntry);
            modEntry.Logger.Log($"{modEntry.Info.Version} expansion: {modData.Items.Count} items / {modData.BlueprintFiles.Count} blueprint files / " + $"{modData.Sets.Count} sets / {modData.Mechanics.Count} mechanics / " + $"{modData.Loc.Count} strings / {modData.Vendors.Count} vendor rows");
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

        return true;
    }
}
