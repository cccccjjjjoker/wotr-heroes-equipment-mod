using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Kingmaker;
using Kingmaker.AreaLogic.Etudes;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items;
using Kingmaker.Blueprints.Loot;
using Kingmaker.Designers.EventConditionActionSystem.Actions;
using Kingmaker.Items;
using Kingmaker.UnitLogic.Parts;
using UnityEngine;

namespace HeroesEquipmentMod;

internal static class Stock037
{
    private const string Key = "HeroesEquipmentMod.037.stock";
    private static readonly Dictionary<BlueprintGuid,List<VendorEntry>> byTable = new();
    private static readonly List<VendorEntry> additions = new();
    private static readonly BlueprintGuid Inn = BlueprintGuid.Parse(Registrar.VendorTables["C4Innkeeper"]);
    private static readonly BlueprintGuid Story = BlueprintGuid.Parse(Registrar.VendorTables["C4Storyteller"]);
    private static readonly BlueprintGuid Quiver = BlueprintGuid.Parse("24da428cbed35c5f8829a6b8a709cbde");

    internal static void Configure(IEnumerable<VendorEntry> rows)
    {
        byTable.Clear();
        additions.Clear();
        foreach (var row in rows)
        {
            var table = BlueprintGuid.Parse(Registrar.VendorTables[row.Table]);
            if (!byTable.TryGetValue(table, out var list)) byTable[table] = list = new();
            list.Add(row);
            if (row.Name is "kierans-armor" or "captains-hat" or "snatching-gloves"
                or "treeborn-quiver" or "elraths-judgment-glaive") additions.Add(row);
        }
    }

    [HarmonyPatch(typeof(BlueprintUnitLoot), nameof(BlueprintUnitLoot.AddItemsTo))]
    private static class NewStock
    {
        static void Postfix(BlueprintUnitLoot __instance, List<LootEntry> __0)
        {
            if (!Main.Enabled || !byTable.TryGetValue(__instance.AssetGuid, out var rows)) return;
            foreach (var row in rows)
            {
                var item = ResourcesLibrary.TryGetBlueprint<BlueprintItem>(row.ItemGuid);
                if (item != null && !__0.Any(e => e.Item == item))
                    __0.Add(new LootEntry(BlueprintReference<BlueprintItem>.CreateTyped<BlueprintItemReference>(item), row.Count));
            }
        }
    }

    [HarmonyPatch(typeof(SharedVendorTables), nameof(SharedVendorTables.GetFixedItems))]
    private static class KnownStock
    {
        static void Postfix(List<BlueprintUnitLoot> __0, Dictionary<BlueprintItem,int> __result)
        {
            if (!Main.Enabled) return;
            foreach (var table in __0)
                if (table != null && byTable.TryGetValue(table.AssetGuid, out var rows))
                    foreach (var row in rows)
                    {
                        var item = ResourcesLibrary.TryGetBlueprint<BlueprintItem>(row.ItemGuid);
                        if (item != null) __result[item] = row.Count;
                    }
        }
    }

    internal static bool Backfill(int chapter, bool processed, int count) =>
        chapter == 4 && !processed && count == 5;
    internal static bool AtStoryteller(BlueprintGuid item) => item == Quiver;

    // During chapter four the Drezen shops cannot be visited. Only backfill
    // characters already in the Abyss on their first load with this release.
    internal static void Loaded(Player p)
    {
        if (p.SharedVendorTables == null) return;
        if (!Backfill((int)p.Chapter,p.SettingsList.ContainsKey(Key),additions.Count))
        {
            if ((int)p.Chapter != 4 && additions.Count == 5) p.SettingsList[Key] = true;
            return;
        }
        try
        {
            var inn = p.SharedVendorTables.GetTable(ResourcesLibrary.TryGetBlueprint<BlueprintSharedVendorTable>(Inn));
            var story = p.SharedVendorTables.GetTable(ResourcesLibrary.TryGetBlueprint<BlueprintSharedVendorTable>(Story));
            if (inn?.IsVendorTable != true || story?.IsVendorTable != true) return;
            foreach (var row in additions)
            {
                var item = ResourcesLibrary.TryGetBlueprint<BlueprintItem>(row.ItemGuid);
                if (item == null) return;
                if (inn.Contains(item) || story.Contains(item) || p.Inventory.Contains(item) ||
                    p.SharedStash?.Contains(item) == true || p.SecondSharedStash?.Contains(item) == true ||
                    p.ThirdSharedStash?.Contains(item) == true || p.AllCharacters.Any(u =>
                        u?.Body != null && (u.Body.EquipmentSlots.Any(slot => slot.MaybeItem?.Blueprint == item) ||
                        u.Body.HandsEquipmentSets.Any(pair => pair?.PrimaryHand?.MaybeItem?.Blueprint == item ||
                            pair?.SecondaryHand?.MaybeItem?.Blueprint == item)))) continue;
                var target = AtStoryteller(row.ItemGuid) ? story : inn;
                target.Add(item, 1, entity => entity.Identify());
                if (!target.Contains(item)) return;
            }
            p.SettingsList[Key] = true;
        }
        catch (Exception ex) { Main.ModEntry.Logger.Warning("Chapter 4 stock deferred: " + ex); }
    }
}
