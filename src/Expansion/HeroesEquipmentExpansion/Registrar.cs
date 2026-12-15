using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items;
using Kingmaker.Blueprints.Items.Shields;
using Kingmaker.Blueprints.JsonSystem;
using Kingmaker.Blueprints.Loot;
using Kingmaker.Localization;
using Kingmaker.Localization.Shared;
using UnityModManagerNet;

namespace HeroesEquipmentExpansion;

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
        { "C4Storyteller", "9edaf8d72271d2e45a5f9a4c7362cc1a" }
    };

    private static readonly Dictionary<string, BlueprintGuid> VendorTableGuids = new Dictionary<string, BlueprintGuid>(StringComparer.Ordinal)
    {
        {
            "PrologueVendor",
            BlueprintGuid.Parse("dec7a716db665ec498134fae15721325")
        },
        {
            "C1Barkeep",
            BlueprintGuid.Parse("fc312b3b4e355a842815b5c519924ef7")
        },
        {
            "C1Jorum",
            BlueprintGuid.Parse("a7948df9d37efc34e841284cf883370e")
        },
        {
            "C2Wilcer",
            BlueprintGuid.Parse("5753b6f35e7db234aa44085a358c27af")
        },
        {
            "C2Scroll",
            BlueprintGuid.Parse("cdd7aa16e900b9146bc6963ca53b8e71")
        },
        {
            "C3Arsinoe",
            BlueprintGuid.Parse("d33d4c7396fc1d74c9569bc38e887e86")
        },
        {
            "C3Exotic",
            BlueprintGuid.Parse("9c597a1f92dde2f4f8adb27ee5730188")
        },
        {
            "C4Innkeeper",
            BlueprintGuid.Parse("7b80ddeaf18d5a740bc12e7325044f29")
        },
        {
            "C4Storyteller",
            BlueprintGuid.Parse("9edaf8d72271d2e45a5f9a4c7362cc1a")
        }
    };

    internal static int RegisteredBlueprints;

    internal static int InjectedStrings;

    internal static int InjectedVendorEntries;

    internal static readonly HashSet<BlueprintGuid> RegisteredModGuids = new HashSet<BlueprintGuid>();

    private static bool _blueprintsReady;

    private static int _lastRegisteredCount = -1;

    private static int _bpAttempts;

    private static readonly HashSet<string> LoadedFiles = new HashSet<string>(StringComparer.Ordinal);

    private static readonly Dictionary<BlueprintGuid, SimpleBlueprint> OwnedBlueprints = new Dictionary<BlueprintGuid, SimpleBlueprint>();

    private static readonly List<SimpleBlueprint> PendingEnable = new List<SimpleBlueprint>();

    private static LocalizationPack _lastPack;
    private static Locale _lastLocale;

    internal static bool LocInjected;

    private static bool _vendorLogDone;

    private static bool _vendorsDone;

    private static int _vendorAttempts;

    private static readonly FieldInfo LootItemTypeField = typeof(LootItem).GetField("m_Type", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    private static readonly FieldInfo LootItemItemField = typeof(LootItem).GetField("m_Item", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    private static readonly FieldInfo LootItemLootField = typeof(LootItem).GetField("m_Loot", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    private static readonly FieldInfo PackItemField = typeof(LootItemsPackFixed).GetField("m_Item", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    private static readonly FieldInfo PackCountField = typeof(LootItemsPackFixed).GetField("m_Count", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    internal static bool IsBootstrapped
    {
        get
        {
            if (_blueprintsReady && LocInjected)
            {
                return _vendorsDone;
            }
            return false;
        }
    }

    internal static T TryGetRegisteredBlueprint<T>(BlueprintGuid guid) where T : SimpleBlueprint
    {
        if (!RegisteredModGuids.Contains(guid) || !OwnedBlueprints.TryGetValue(guid, out var value))
        {
            return null;
        }
        if (ResourcesLibrary.TryGetBlueprint(guid) != value)
        {
            return null;
        }
        return value as T;
    }

    internal static bool Bootstrap(ModData data, ModEntry entry)
    {
        if (IsBootstrapped)
        {
            ModTagExCompat.Apply(data, entry);
            EnsureLocalizationUpToDate(data);
            return true;
        }
        RegisterBlueprintsWhenReady(data, entry);
        if (_blueprintsReady)
        {
            ModTagExCompat.Apply(data, entry);
        }
        InjectLocalization(data);
        if (_blueprintsReady && !_vendorsDone)
        {
            InjectVendors(data, entry);
        }
        if (_vendorsDone && !_vendorLogDone)
        {
            _vendorLogDone = true;
            entry.Logger.Log($"vendor entries injected: {InjectedVendorEntries}");
        }
        return IsBootstrapped;
    }

    internal static void RegisterBlueprintsWhenReady(ModData data, ModEntry entry)
    {
        if (_blueprintsReady || data == null)
        {
            return;
        }
        try
        {
            if (ResourcesLibrary.TryGetBlueprint<BlueprintSharedVendorTable>(VendorTableGuids["C1Jorum"]) == null)
            {
                return;
            }
        }
        catch (Exception)
        {
            return;
        }
        int num = 0;
        int num2 = 0;
        int num3 = 0;
        for (int i = 0; i < data.BlueprintFiles.Count; i++)
        {
            string text = data.BlueprintFiles[i];
            if (LoadedFiles.Contains(text))
            {
                continue;
            }
            string fileName = Path.GetFileName(text);
            if (data.ExpectedBlueprintFiles.Count > 0 && !data.ExpectedBlueprintFiles.Contains(fileName))
            {
                num3++;
                continue;
            }
            try
            {
                SimpleBlueprint simpleBlueprint = BlueprintJsonWrapper.Load(text)?.Data;
                if (simpleBlueprint == null || simpleBlueprint.AssetGuid == BlueprintGuid.Empty)
                {
                    num++;
                    continue;
                }
                SimpleBlueprint simpleBlueprint2 = ResourcesLibrary.TryGetBlueprint(simpleBlueprint.AssetGuid);
                if (simpleBlueprint2 != null || OwnedBlueprints.ContainsKey(simpleBlueprint.AssetGuid))
                {
                    throw BlueprintCollision(simpleBlueprint, simpleBlueprint2);
                }
                OwnedBlueprints.Add(simpleBlueprint.AssetGuid, simpleBlueprint);
                PendingEnable.Add(simpleBlueprint);
                LoadedFiles.Add(text);
                ResourcesLibrary.BlueprintsCache.AddCachedBlueprint(simpleBlueprint.AssetGuid, simpleBlueprint);
            }
            catch (Exception ex2)
            {
                num++;
                entry.Logger.Error("blueprint load failed: " + text + " :: " + ex2.Message);
            }
        }
        SimpleBlueprint[] array = PendingEnable.OrderBy((SimpleBlueprint bp) => bp is BlueprintItemShield).ToArray();
        foreach (SimpleBlueprint simpleBlueprint3 in array)
        {
            try
            {
                SimpleBlueprint simpleBlueprint4 = ResourcesLibrary.TryGetBlueprint(simpleBlueprint3.AssetGuid);
                if (simpleBlueprint4 == null)
                {
                    simpleBlueprint4 = ResourcesLibrary.BlueprintsCache.AddCachedBlueprint(simpleBlueprint3.AssetGuid, simpleBlueprint3);
                }
                if (simpleBlueprint4 != simpleBlueprint3)
                {
                    throw BlueprintCollision(simpleBlueprint3, simpleBlueprint4);
                }
                if (simpleBlueprint3 is BlueprintItemShield { ArmorComponent: var armorComponent })
                {
                    if (armorComponent == null)
                    {
                        throw new InvalidOperationException("shield armor component is missing");
                    }
                    if (data.ItemsByGuid.TryGetValue(simpleBlueprint3.AssetGuid, out var value) && value.ArmorComponentGuid != BlueprintGuid.Empty && armorComponent != TryGetRegisteredBlueprint<BlueprintItem>(value.ArmorComponentGuid))
                    {
                        throw new InvalidOperationException("expected shield armor component is not enabled");
                    }
                }
                simpleBlueprint3.OnEnable();
                RegisteredModGuids.Add(simpleBlueprint3.AssetGuid);
                PendingEnable.Remove(simpleBlueprint3);
                num2++;
            }
            catch (Exception ex3)
            {
                num++;
                ModLogger logger = entry.Logger;
                string[] obj = new string[6] { "blueprint OnEnable failed: ", simpleBlueprint3.name, " (", null, null, null };
                BlueprintGuid assetGuid = simpleBlueprint3.AssetGuid;
                obj[3] = assetGuid.ToString();
                obj[4] = ") :: ";
                obj[5] = ex3.Message;
                logger.Error(string.Concat(obj));
            }
        }
        RegisteredBlueprints += num2;
        if (num2 != _lastRegisteredCount)
        {
            entry.Logger.Log($"blueprints registered: {RegisteredBlueprints} (shipped {data.ExpectedBlueprintFiles.Count}, " + $"registered {num2}, stale skipped {num3}, failed {num})");
            _lastRegisteredCount = num2;
        }
        if (num == 0)
        {
            _blueprintsReady = true;
        }
        else
        {
            if (++_bpAttempts < 10)
            {
                return;
            }
            entry.Logger.Error($"blueprint registration still failing after {_bpAttempts} attempts " + $"({num} of {data.BlueprintFiles.Count} files); stopping retries");
            foreach (SimpleBlueprint item in PendingEnable)
            {
                try
                {
                    if (ResourcesLibrary.TryGetBlueprint(item.AssetGuid) == item)
                    {
                        ResourcesLibrary.BlueprintsCache.RemoveCachedBlueprint(item.AssetGuid);
                    }
                }
                catch (Exception ex4)
                {
                    ModLogger logger2 = entry.Logger;
                    BlueprintGuid assetGuid = item.AssetGuid;
                    logger2.Error("blueprint cleanup failed: " + assetGuid.ToString() + " :: " + ex4.Message);
                }
                OwnedBlueprints.Remove(item.AssetGuid);
            }
            PendingEnable.Clear();
            _blueprintsReady = true;
        }
    }

    private static InvalidOperationException BlueprintCollision(SimpleBlueprint expected, SimpleBlueprint cached)
    {
        string text = ((cached == null) ? "another expansion file" : (cached.name + " (" + cached.GetType().Name + ")"));
        return new InvalidOperationException($"blueprint GUID collision {expected.AssetGuid}: expected {expected.name} ({expected.GetType().Name}), found {text}");
    }

    internal static void InjectLocalization(ModData data)
    {
        if (data == null)
        {
            return;
        }
        LocalizationPack currentPack = LocalizationManager.CurrentPack;
        if (currentPack == null || (LocInjected && currentPack == _lastPack && currentPack.Locale == _lastLocale))
        {
            return;
        }
        bool flag = currentPack.Locale == Locale.zhCN;
        int num = 0;
        for (int i = 0; i < data.Loc.Count; i++)
        {
            LocEntry locEntry = data.Loc[i];
            if (!string.IsNullOrEmpty(locEntry.Key))
            {
                string text = ((!flag) ? (string.IsNullOrEmpty(locEntry.En) ? locEntry.Zh : locEntry.En) : (string.IsNullOrEmpty(locEntry.Zh) ? locEntry.En : locEntry.Zh));
                if (text != null)
                {
                    currentPack.PutString(locEntry.Key, text);
                    num++;
                }
            }
        }
        _lastPack = currentPack;
        _lastLocale = currentPack.Locale;
        LocInjected = true;
        InjectedStrings = num;
    }

    internal static void EnsureLocalizationUpToDate(ModData data)
    {
        LocalizationPack currentPack = LocalizationManager.CurrentPack;
        if (currentPack != null && (!LocInjected || currentPack != _lastPack || currentPack.Locale != _lastLocale))
        {
            InjectLocalization(data);
        }
    }

    private static void InjectVendors(ModData data, ModEntry entry)
    {
        if (_vendorsDone)
        {
            return;
        }
        if (data.Vendors.Count == 0)
        {
            _vendorsDone = true;
            return;
        }
        bool flag = false;
        Dictionary<BlueprintSharedVendorTable, List<BlueprintComponent>> dictionary = new Dictionary<BlueprintSharedVendorTable, List<BlueprintComponent>>();
        Dictionary<BlueprintSharedVendorTable, HashSet<BlueprintGuid>> dictionary2 = new Dictionary<BlueprintSharedVendorTable, HashSet<BlueprintGuid>>();
        for (int i = 0; i < data.Vendors.Count; i++)
        {
            VendorEntry vendorEntry = data.Vendors[i];
            try
            {
                if (!VendorTableGuids.TryGetValue(vendorEntry.Table ?? "", out var value) && !ModData.TryParseGuid(vendorEntry.Table, out value))
                {
                    entry.Logger.Error("unknown vendor table key: " + vendorEntry.Table);
                    continue;
                }
                BlueprintSharedVendorTable blueprintSharedVendorTable = ResourcesLibrary.TryGetBlueprint<BlueprintSharedVendorTable>(value);
                if (blueprintSharedVendorTable == null)
                {
                    flag = true;
                    continue;
                }
                BlueprintGuid blueprintGuid = ((vendorEntry.ItemGuid != BlueprintGuid.Empty) ? vendorEntry.ItemGuid : BlueprintGuid.Parse(vendorEntry.Item));
                BlueprintItem blueprintItem = (data.ItemGuidSet.Contains(blueprintGuid) ? TryGetRegisteredBlueprint<BlueprintItem>(blueprintGuid) : (ResourcesLibrary.TryGetBlueprint(blueprintGuid) as BlueprintItem));
                if (blueprintItem == null)
                {
                    flag = true;
                    continue;
                }
                if (!dictionary2.TryGetValue(blueprintSharedVendorTable, out var value2))
                {
                    value2 = new HashSet<BlueprintGuid>();
                    BlueprintComponent[] array = blueprintSharedVendorTable.ComponentsArray ?? Array.Empty<BlueprintComponent>();
                    for (int j = 0; j < array.Length; j++)
                    {
                        if (array[j] is LootItemsPackFixed { Item: not null } lootItemsPackFixed && LootItemItemField?.GetValue(lootItemsPackFixed.Item) is BlueprintItemReference blueprintItemReference)
                        {
                            value2.Add(blueprintItemReference.Guid);
                        }
                    }
                    dictionary2[blueprintSharedVendorTable] = value2;
                }
                if (!value2.Contains(blueprintItem.AssetGuid))
                {
                    if (!dictionary.TryGetValue(blueprintSharedVendorTable, out var value3))
                    {
                        value3 = (dictionary[blueprintSharedVendorTable] = new List<BlueprintComponent>());
                    }
                    value3.Add(MakePack(blueprintSharedVendorTable, blueprintItem, Math.Max(1, vendorEntry.Count)));
                    value2.Add(blueprintItem.AssetGuid);
                }
            }
            catch (Exception ex)
            {
                entry.Logger.Error("vendor inject failed: " + vendorEntry.Table + "/" + vendorEntry.Item + " :: " + ex);
            }
        }
        foreach (KeyValuePair<BlueprintSharedVendorTable, List<BlueprintComponent>> item in dictionary)
        {
            BlueprintSharedVendorTable key = item.Key;
            List<BlueprintComponent> value4 = item.Value;
            if (value4.Count != 0)
            {
                BlueprintComponent[] array2 = key.ComponentsArray ?? Array.Empty<BlueprintComponent>();
                BlueprintComponent[] array3 = new BlueprintComponent[array2.Length + value4.Count];
                Array.Copy(array2, 0, array3, 0, array2.Length);
                for (int k = 0; k < value4.Count; k++)
                {
                    array3[array2.Length + k] = value4[k];
                }
                key.ComponentsArray = array3;
                InjectedVendorEntries += value4.Count;
            }
        }
        if (!flag)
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
        LootItem lootItem = new LootItem();
        SetCachedField(lootItem, LootItemTypeField, "m_Type", LootItemType.Item);
        SetCachedField(lootItem, LootItemItemField, "m_Item", BlueprintReference<BlueprintItem>.CreateTyped<BlueprintItemReference>(item));
        SetCachedField(lootItem, LootItemLootField, "m_Loot", null);
        LootItemsPackFixed obj = new LootItemsPackFixed
        {
            name = "$LootItemsPackFixed$HEE_" + item.AssetGuid.ToString(),
            OwnerBlueprint = table
        };
        SetCachedField(obj, PackItemField, "m_Item", lootItem);
        SetCachedField(obj, PackCountField, "m_Count", count);
        return obj;
    }

    private static void SetCachedField(object target, FieldInfo cached, string field, object value)
    {
        FieldInfo obj = cached ?? target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (obj == null)
        {
            throw new MissingFieldException(target.GetType().Name + "." + field);
        }
        obj.SetValue(target, value);
    }
}
