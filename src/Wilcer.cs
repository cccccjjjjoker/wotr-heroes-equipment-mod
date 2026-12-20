using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Loot;
using Kingmaker.Blueprints.Items;
using Kingmaker.Items;
using Kingmaker.UnitLogic.Parts;

namespace HeroesEquipmentMod;

[HarmonyPatch(typeof(SharedVendorTables), nameof(SharedVendorTables.GetTable))]
internal static class Wilcer
{
    internal const string Key = "HeroesEquipmentMod.036.fix_wilcer_shield_component";
    private static readonly BlueprintGuid Table = BlueprintGuid.Parse(Registrar.VendorTables["C2Wilcer"]);
    private static readonly BlueprintGuid Armor = BlueprintGuid.Parse("76a1f07a520e5f5296f4a9cbad455426");
    private static readonly System.Reflection.FieldInfo Persistent = AccessTools.Field(typeof(SharedVendorTables), "m_PersistentTables");
    private static readonly System.Reflection.FieldInfo Live = AccessTools.Field(typeof(SharedVendorTables), "m_Dictionary");

    // GetTable materializes Entries. PreSave later overwrites Entries from that live inventory.
    private static void Prefix(SharedVendorTables __instance, BlueprintSharedVendorTable blueprint)
    {
        if (!Main.Enabled || blueprint?.AssetGuid != Table) return;
        var player = Game.Instance?.Player;
        if (player?.SharedVendorTables == __instance) Loaded(player);
    }

    internal static void Loaded(Player player)
    {
        try
        {
            if (player == null) return;
            int removed = Migrate(player.SharedVendorTables, player.SettingsList);
            if (removed < 0) return;
            Main.ModEntry.Logger.Log($"C2Wilcer 036: removed {removed} orphan shield component entries.");
        }
        catch (Exception ex) { Main.ModEntry.Logger.Warning("C2Wilcer migration deferred: " + ex); }
    }

    internal static int Migrate(SharedVendorTables tables, Dictionary<string, object> settings)
    {
        if (tables == null || settings == null || (settings.TryGetValue(Key, out var done) && done is true)) return -1;
        int removed = Clean(tables);
        if (removed >= 0) settings[Key] = true;
        return removed;
    }

    // A missing or already materialized table must wait for a later load.
    internal static int Clean(SharedVendorTables tables)
    {
        foreach (var row in (IEnumerable)Persistent.GetValue(tables))
        {
            var type = row.GetType();
            var bp = (BlueprintSharedVendorTable)type.GetField("Table").GetValue(row);
            if (bp?.AssetGuid != Table) continue;
            var live = (Dictionary<BlueprintSharedVendorTable, ItemsCollection>)Live.GetValue(tables);
            if (live.ContainsKey(bp)) return -1;
            var entries = (List<LootEntry>)type.GetField("Entries").GetValue(row);
            return entries.RemoveAll(e => e?.ItemReference?.Guid == Armor);
        }
        return -1;
    }
}
