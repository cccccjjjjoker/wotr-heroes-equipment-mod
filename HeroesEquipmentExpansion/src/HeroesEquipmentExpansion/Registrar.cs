using System;
using System.Collections.Generic;
using System.IO;
using Kingmaker.Blueprints.Items.Shields;
using System.Linq;
using System.Reflection;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items;
using Kingmaker.Blueprints.JsonSystem;
using Kingmaker.Blueprints.Loot;
using Kingmaker.Localization;
using Kingmaker.Localization.Shared;
using UnityModManagerNet;

namespace HeroesEquipmentExpansion
{
    /// <summary>
    /// Registers expansion .jbp blueprints using a two-phase load+enable pass (so shields and
    /// their sub-armor components resolve cleanly regardless of filename order), injects
    /// localization strings, and appends items into safe Act 1-4 vendor tables.
    /// </summary>
    internal static class Registrar
    {
        internal static readonly Dictionary<string, string> VendorTables = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "PrologueVendor", "dec7a716db665ec498134fae15721325" },
            { "C1Barkeep", "fc312b3b4e355a842815b5c519924ef7" },
            { "C1Jorum", "a7948df9d37efc34e841284cf883370e" },
            { "C2Wilcer", "5753b6f35e7db234aa44085a358c27af" },
            { "C2Scroll", "cdd7aa16e900b9146bc6963ca53b8e71" },
            { "C3Arsinoe", "d33d4c7396fc1d74c9569bc38e887e86" },
            { "C3Exotic", "9c597a1f92dde2f4f8adb27ee5730188" },
            { "C4Innkeeper", "7b80ddeaf18d5a740bc12e7325044f29" },
            { "C4Storyteller", "9edaf8d72271d2e45a5f9a4c7362cc1a" },
        };

        private static readonly Dictionary<string, BlueprintGuid> VendorTableGuids = new Dictionary<string, BlueprintGuid>(StringComparer.Ordinal)
        {
            { "PrologueVendor", BlueprintGuid.Parse("dec7a716db665ec498134fae15721325") },
            { "C1Barkeep", BlueprintGuid.Parse("fc312b3b4e355a842815b5c519924ef7") },
            { "C1Jorum", BlueprintGuid.Parse("a7948df9d37efc34e841284cf883370e") },
            { "C2Wilcer", BlueprintGuid.Parse("5753b6f35e7db234aa44085a358c27af") },
            { "C2Scroll", BlueprintGuid.Parse("cdd7aa16e900b9146bc6963ca53b8e71") },
            { "C3Arsinoe", BlueprintGuid.Parse("d33d4c7396fc1d74c9569bc38e887e86") },
            { "C3Exotic", BlueprintGuid.Parse("9c597a1f92dde2f4f8adb27ee5730188") },
            { "C4Innkeeper", BlueprintGuid.Parse("7b80ddeaf18d5a740bc12e7325044f29") },
            { "C4Storyteller", BlueprintGuid.Parse("9edaf8d72271d2e45a5f9a4c7362cc1a") },
        };

        internal static int RegisteredBlueprints;
        internal static int InjectedStrings;
        internal static int InjectedVendorEntries;
        internal static readonly HashSet<BlueprintGuid> RegisteredModGuids = new HashSet<BlueprintGuid>();

        private static bool _blueprintsReady;
        private static int _lastRegisteredCount = -1;
        private static int _bpAttempts;
        private static readonly HashSet<string> LoadedFiles = new HashSet<string>(StringComparer.Ordinal);
        private static readonly Dictionary<BlueprintGuid, SimpleBlueprint> OwnedBlueprints =
            new Dictionary<BlueprintGuid, SimpleBlueprint>();
        private static readonly List<SimpleBlueprint> PendingEnable = new List<SimpleBlueprint>();

        private static LocalizationPack _lastPack;
        internal static bool LocInjected;

        private static bool _vendorLogDone;
        private static bool _vendorsDone;
        private static int _vendorAttempts;

        internal static bool IsBootstrapped => _blueprintsReady && LocInjected && _vendorsDone;

        internal static T TryGetRegisteredBlueprint<T>(BlueprintGuid guid) where T : SimpleBlueprint
        {
            if (!RegisteredModGuids.Contains(guid) || !OwnedBlueprints.TryGetValue(guid, out var owned))
                return null;
            return ReferenceEquals(ResourcesLibrary.TryGetBlueprint(guid), owned) ? owned as T : null;
        }

        internal static bool Bootstrap(ModData data, UnityModManager.ModEntry entry)
        {
            if (IsBootstrapped)
            {
                ModTagExCompat.Apply(data, entry);
                EnsureLocalizationUpToDate(data);
                return true;
            }

            RegisterBlueprintsWhenReady(data, entry);
            if (_blueprintsReady)
                ModTagExCompat.Apply(data, entry);
            InjectLocalization(data);
            if (_blueprintsReady && !_vendorsDone)
                InjectVendors(data, entry);
            if (_vendorsDone && !_vendorLogDone)
            {
                _vendorLogDone = true;
                entry.Logger.Log($"vendor entries injected: {InjectedVendorEntries}");
            }
            return IsBootstrapped;
        }

        internal static void RegisterBlueprintsWhenReady(ModData data, UnityModManager.ModEntry entry)
        {
            if (_blueprintsReady || data == null)
                return;

            // A fixed native table probes the library independently of malformed or missing vendor rows.
            try
            {
                var nativeProbe = ResourcesLibrary.TryGetBlueprint<BlueprintSharedVendorTable>(VendorTableGuids["C1Jorum"]);
                if (nativeProbe == null)
                    return;
            }
            catch (Exception)
            {
                return;
            }

            var failed = 0;
            var registered = 0;
            var staleSkipped = 0;

            // Phase 1: deserialize and insert all blueprints into cache first
            for (int i = 0; i < data.BlueprintFiles.Count; i++)
            {
                var path = data.BlueprintFiles[i];
                if (LoadedFiles.Contains(path))
                    continue;
                var fileName = Path.GetFileName(path);
                if (data.ExpectedBlueprintFiles.Count > 0 && !data.ExpectedBlueprintFiles.Contains(fileName))
                {
                    staleSkipped++;
                    continue;
                }
                try
                {
                    var wrapper = BlueprintJsonWrapper.Load(path);
                    var bp = wrapper?.Data;
                    if (bp == null || bp.AssetGuid == BlueprintGuid.Empty)
                    {
                        failed++;
                        continue;
                    }
                    var cached = ResourcesLibrary.TryGetBlueprint(bp.AssetGuid);
                    if (cached != null || OwnedBlueprints.ContainsKey(bp.AssetGuid))
                        throw BlueprintCollision(bp, cached);

                    OwnedBlueprints.Add(bp.AssetGuid, bp);
                    PendingEnable.Add(bp);
                    LoadedFiles.Add(path);
                    ResourcesLibrary.BlueprintsCache.AddCachedBlueprint(bp.AssetGuid, bp);
                }
                catch (Exception e)
                {
                    failed++;
                    entry.Logger.Error("blueprint load failed: " + path + " :: " + e.Message);
                }
            }

            // Keep our failed enables pending and restore only entries that have become empty.
            foreach (var bp in PendingEnable.OrderBy(bp => bp is BlueprintItemShield).ToArray())
            {
                try
                {
                    var cached = ResourcesLibrary.TryGetBlueprint(bp.AssetGuid);
                    if (cached == null)
                        cached = ResourcesLibrary.BlueprintsCache.AddCachedBlueprint(bp.AssetGuid, bp);
                    if (!ReferenceEquals(cached, bp))
                        throw BlueprintCollision(bp, cached);

                    if (bp is BlueprintItemShield shield)
                    {
                        var armor = shield.ArmorComponent;
                        if (armor == null)
                            throw new InvalidOperationException("shield armor component is missing");
                        if (data.ItemsByGuid.TryGetValue(bp.AssetGuid, out var item)
                            && item.ArmorComponentGuid != BlueprintGuid.Empty
                            && !ReferenceEquals(armor, TryGetRegisteredBlueprint<BlueprintItem>(item.ArmorComponentGuid)))
                            throw new InvalidOperationException("expected shield armor component is not enabled");
                    }
                    bp.OnEnable();
                    RegisteredModGuids.Add(bp.AssetGuid);
                    PendingEnable.Remove(bp);
                    registered++;
                }
                catch (Exception e)
                {
                    failed++;
                    entry.Logger.Error("blueprint OnEnable failed: " + bp.name + " (" + bp.AssetGuid + ") :: " + e.Message);
                }
            }

            RegisteredBlueprints += registered;
            if (registered != _lastRegisteredCount)
            {
                entry.Logger.Log(
                    $"blueprints registered: {RegisteredBlueprints} (shipped {data.ExpectedBlueprintFiles.Count}, "
                    + $"registered {registered}, stale skipped {staleSkipped}, failed {failed})");
                _lastRegisteredCount = registered;
            }

            if (failed == 0)
            {
                _blueprintsReady = true;
            }
            else if (++_bpAttempts >= 10)
            {
                entry.Logger.Error(
                    $"blueprint registration still failing after {_bpAttempts} attempts "
                    + $"({failed} of {data.BlueprintFiles.Count} files); stopping retries");
                foreach (var bp in PendingEnable)
                {
                    try
                    {
                        if (ReferenceEquals(ResourcesLibrary.TryGetBlueprint(bp.AssetGuid), bp))
                            ResourcesLibrary.BlueprintsCache.RemoveCachedBlueprint(bp.AssetGuid);
                    }
                    catch (Exception e)
                    {
                        entry.Logger.Error("blueprint cleanup failed: " + bp.AssetGuid + " :: " + e.Message);
                    }
                    OwnedBlueprints.Remove(bp.AssetGuid);
                }
                PendingEnable.Clear();
                _blueprintsReady = true;
            }
        }

        private static InvalidOperationException BlueprintCollision(SimpleBlueprint expected, SimpleBlueprint cached)
        {
            var existing = cached == null ? "another expansion file" : cached.name + " (" + cached.GetType().Name + ")";
            return new InvalidOperationException(
                $"blueprint GUID collision {expected.AssetGuid}: expected {expected.name} ({expected.GetType().Name}), found {existing}");
        }

        internal static void InjectLocalization(ModData data)
        {
            if (data == null)
                return;
            var pack = LocalizationManager.CurrentPack;
            if (pack == null)
                return;
            if (LocInjected && ReferenceEquals(pack, _lastPack))
                return;
            var zh = pack.Locale == Locale.zhCN;
            var n = 0;
            for (int i = 0; i < data.Loc.Count; i++)
            {
                var e = data.Loc[i];
                if (string.IsNullOrEmpty(e.Key))
                    continue;
                var text = zh
                    ? (string.IsNullOrEmpty(e.Zh) ? e.En : e.Zh)
                    : (string.IsNullOrEmpty(e.En) ? e.Zh : e.En);
                if (text == null)
                    continue;
                pack.PutString(e.Key, text);
                n++;
            }
            _lastPack = pack;
            LocInjected = true;
            InjectedStrings = n;
        }

        internal static void EnsureLocalizationUpToDate(ModData data)
        {
            var pack = LocalizationManager.CurrentPack;
            if (pack != null && (!LocInjected || !ReferenceEquals(pack, _lastPack)))
                InjectLocalization(data);
        }

        private static readonly FieldInfo LootItemTypeField =
            typeof(LootItem).GetField("m_Type", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo LootItemItemField =
            typeof(LootItem).GetField("m_Item", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo LootItemLootField =
            typeof(LootItem).GetField("m_Loot", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo PackItemField =
            typeof(LootItemsPackFixed).GetField("m_Item", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo PackCountField =
            typeof(LootItemsPackFixed).GetField("m_Count", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static void InjectVendors(ModData data, UnityModManager.ModEntry entry)
        {
            if (_vendorsDone)
                return;
            if (data.Vendors.Count == 0)
            {
                _vendorsDone = true;
                return;
            }

            var pending = false;
            var grouped = new Dictionary<BlueprintSharedVendorTable, List<BlueprintComponent>>();
            var existingByTable = new Dictionary<BlueprintSharedVendorTable, HashSet<BlueprintGuid>>();

            for (int idx = 0; idx < data.Vendors.Count; idx++)
            {
                var v = data.Vendors[idx];
                try
                {
                    BlueprintGuid tableGuid;
                    if (!VendorTableGuids.TryGetValue(v.Table ?? "", out tableGuid))
                    {
                        if (!ModData.TryParseGuid(v.Table, out tableGuid))
                        {
                            entry.Logger.Error("unknown vendor table key: " + v.Table);
                            continue;
                        }
                    }

                    var table = ResourcesLibrary.TryGetBlueprint<BlueprintSharedVendorTable>(tableGuid);
                    if (table == null)
                    {
                        pending = true;
                        continue;
                    }

                    var itemGuid = v.ItemGuid != BlueprintGuid.Empty ? v.ItemGuid : BlueprintGuid.Parse(v.Item);
                    var item = data.ItemGuidSet.Contains(itemGuid)
                        ? TryGetRegisteredBlueprint<BlueprintItem>(itemGuid)
                        : ResourcesLibrary.TryGetBlueprint(itemGuid) as BlueprintItem;
                    if (item == null)
                    {
                        pending = true;
                        continue;
                    }

                    if (!existingByTable.TryGetValue(table, out var existingGuids))
                    {
                        existingGuids = new HashSet<BlueprintGuid>();
                        var comps = table.ComponentsArray ?? Array.Empty<BlueprintComponent>();
                        for (int i = 0; i < comps.Length; i++)
                        {
                            if (comps[i] is LootItemsPackFixed c && c.Item != null
                                && LootItemItemField?.GetValue(c.Item) is BlueprintItemReference itemRef)
                                existingGuids.Add(itemRef.Guid);
                        }
                        existingByTable[table] = existingGuids;
                    }
                    if (existingGuids.Contains(item.AssetGuid))
                        continue;

                    if (!grouped.TryGetValue(table, out var toAdd))
                        grouped[table] = toAdd = new List<BlueprintComponent>();
                    toAdd.Add(MakePack(table, item, Math.Max(1, v.Count)));
                    existingGuids.Add(item.AssetGuid);
                }
                catch (Exception e)
                {
                    entry.Logger.Error("vendor inject failed: " + v.Table + "/" + v.Item + " :: " + e);
                }
            }

            foreach (var pair in grouped)
            {
                var table = pair.Key;
                var toAdd = pair.Value;
                if (toAdd.Count == 0)
                    continue;
                var components = table.ComponentsArray ?? Array.Empty<BlueprintComponent>();
                var merged = new BlueprintComponent[components.Length + toAdd.Count];
                Array.Copy(components, 0, merged, 0, components.Length);
                for (int i = 0; i < toAdd.Count; i++)
                    merged[components.Length + i] = toAdd[i];
                table.ComponentsArray = merged;
                InjectedVendorEntries += toAdd.Count;
            }

            if (!pending)
            {
                _vendorsDone = true;
            }
            else if (++_vendorAttempts >= 20)
            {
                entry.Logger.Error($"vendor injection still incomplete after {_vendorAttempts} attempts; stopping retries");
                _vendorsDone = true;
            }
        }

        private static LootItemsPackFixed MakePack(BlueprintSharedVendorTable table, BlueprintItem item, int count)
        {
            var lootItem = new LootItem();
            SetCachedField(lootItem, LootItemTypeField, "m_Type", LootItemType.Item);
            SetCachedField(lootItem, LootItemItemField, "m_Item",
                BlueprintReference<BlueprintItem>.CreateTyped<BlueprintItemReference>(item));
            SetCachedField(lootItem, LootItemLootField, "m_Loot", null);

            var pack = new LootItemsPackFixed
            {
                name = "$LootItemsPackFixed$HEE_" + item.AssetGuid.ToString(),
                OwnerBlueprint = table,
            };
            SetCachedField(pack, PackItemField, "m_Item", lootItem);
            SetCachedField(pack, PackCountField, "m_Count", count);
            return pack;
        }

        private static void SetCachedField(object target, FieldInfo cached, string field, object value)
        {
            var f = cached ?? target.GetType().GetField(field,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (f == null)
                throw new MissingFieldException(target.GetType().Name + "." + field);
            f.SetValue(target, value);
        }
    }
}
