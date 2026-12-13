using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HeroesWeaponVisuals;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Facts;
using Kingmaker.Blueprints.Items;
using Kingmaker.Blueprints.JsonSystem;
using Kingmaker.Blueprints.Loot;
using Kingmaker.Localization;
using Kingmaker.Localization.Shared;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityModManagerNet;

namespace HeroesEquipmentMod;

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
        { "C3Exotic", "9c597a1f92dde2f4f8adb27ee5730188" }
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
        }
    };

    internal static int RegisteredBlueprints;

    internal static int InjectedStrings;

    internal static int InjectedVendorEntries;

    internal static readonly HashSet<BlueprintGuid> RegisteredModGuids = new HashSet<BlueprintGuid>();

    private static bool _blueprintsReady;

    private static int _lastRegisteredCount = -1;

    private static int _bpAttempts;

    private static bool _staleSwept;

    private static LocalizationPack lastPack;
    internal static Locale LastLocale;

    internal static bool LocInjected;

    private static bool _vendorLogDone;

    private static bool _vendorsDone;

    private static int _vendorAttempts;

    private static bool _disjunctionDone;

    private static bool _disjunctionWarned;

    private static bool _tttTypeCacheReady;

    private static readonly FieldInfo LootItemTypeField = typeof(LootItem).GetField("m_Type", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    private static readonly FieldInfo LootItemItemField = typeof(LootItem).GetField("m_Item", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    private static readonly FieldInfo LootItemLootField = typeof(LootItem).GetField("m_Loot", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    private static readonly FieldInfo PackItemField = typeof(LootItemsPackFixed).GetField("m_Item", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    private static readonly FieldInfo PackCountField = typeof(LootItemsPackFixed).GetField("m_Count", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    internal static bool IsBootstrapped
    {
        get
        {
            if (_blueprintsReady && _disjunctionDone && LocInjected)
            {
                return _vendorsDone;
            }
            return false;
        }
    }

    internal static void RegisterAll(ModData data, ModEntry entry)
    {
        RegisterBlueprintsWhenReady(data, entry);
        InjectLocalization(data);
        InjectVendors(data, entry);
    }

    internal static void RegisterBlueprintsWhenReady(ModData data, ModEntry entry)
    {
        if (_blueprintsReady || data.BlueprintFiles.Count == 0)
        {
            return;
        }
        try
        {
            string text = data.BlueprintFiles.FirstOrDefault((string f) => data.ExpectedBlueprintFiles.Count == 0 || data.ExpectedBlueprintFiles.Contains(Path.GetFileName(f)));
            if (text == null || BlueprintJsonWrapper.Load(text)?.Data == null)
            {
                return;
            }
        }
        catch (Exception)
        {
            return;
        }
        try
        {
            if (ResourcesLibrary.TryGetBlueprint<BlueprintScriptableObject>(BlueprintGuid.Parse((data.Vendors.Count > 0) ? (VendorTables[data.Vendors[0].Table] ?? "") : "dec7a716db665ec498134fae15721325")) == null)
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
        foreach (string blueprintFile in data.BlueprintFiles)
        {
            string fileName = Path.GetFileName(blueprintFile);
            if (data.ExpectedBlueprintFiles.Count > 0 && !data.ExpectedBlueprintFiles.Contains(fileName))
            {
                num3++;
                continue;
            }
            try
            {
                SimpleBlueprint simpleBlueprint = BlueprintJsonWrapper.Load(blueprintFile)?.Data;
                if (simpleBlueprint == null)
                {
                    num++;
                }
                else if (ResourcesLibrary.TryGetBlueprint(simpleBlueprint.AssetGuid) == null)
                {
                    ResourcesLibrary.BlueprintsCache.AddCachedBlueprint(simpleBlueprint.AssetGuid, simpleBlueprint);
                    RegisteredModGuids.Add(simpleBlueprint.AssetGuid);
                    simpleBlueprint.OnEnable();
                    HeroesWeaponVisuals.Bootstrap.ApplyTo(simpleBlueprint);
                    num2++;
                }
            }
            catch (Exception ex3)
            {
                num++;
                entry.Logger.Error("blueprint load failed: " + blueprintFile + " :: " + ex3.Message);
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
        else if (++_bpAttempts >= 10)
        {
            entry.Logger.Error($"blueprint registration still failing after {_bpAttempts} attempts " + $"({num} of {data.BlueprintFiles.Count} files); giving up to avoid per-tick cost");
            _blueprintsReady = true;
        }
        if (_blueprintsReady)
        {
            SweepStaleBlueprints(data, entry);
        }
    }

    private static void SweepStaleBlueprints(ModData data, ModEntry entry)
    {
        if (_staleSwept || data.ExpectedBlueprintFiles.Count == 0)
        {
            return;
        }
        _staleSwept = true;
        int num = 0;
        try
        {
            string path = Path.Combine(data.Root, "blueprints");
            if (!Directory.Exists(path))
            {
                return;
            }
            string[] files = Directory.GetFiles(path, "*.jbp");
            foreach (string text in files)
            {
                if (!data.ExpectedBlueprintFiles.Contains(Path.GetFileName(text)))
                {
                    try
                    {
                        File.Delete(text);
                        num++;
                    }
                    catch (Exception ex)
                    {
                        entry.Logger.Error("stale blueprint delete failed: " + text + " :: " + ex.Message);
                    }
                }
            }
        }
        catch (Exception ex2)
        {
            entry.Logger.Error("stale blueprint sweep failed: " + ex2.Message);
        }
        if (num > 0)
        {
            entry.Logger.Log($"stale blueprint files removed: {num} (overwrite-install cleanup)");
        }
    }

    internal static void InjectLocalization(ModData data)
    {
        LocalizationPack currentPack = LocalizationManager.CurrentPack;
        if (currentPack == null || (LocInjected && currentPack == lastPack && currentPack.Locale == LastLocale))
        {
            return;
        }
        lastPack = currentPack;
        LastLocale = currentPack.Locale;
        LocInjected = true;
        bool flag = currentPack.Locale == Locale.zhCN;
        int num = 0;
        foreach (LocEntry item in data.Loc)
        {
            if (!string.IsNullOrEmpty(item.Key))
            {
                string text = ((!flag) ? (string.IsNullOrEmpty(item.En) ? item.Zh : item.En) : (string.IsNullOrEmpty(item.Zh) ? item.En : item.Zh));
                if (text != null)
                {
                    currentPack.PutString(item.Key, text);
                    num++;
                }
            }
        }
        InjectedStrings = num;
        Resonance.RefreshChainText();
    }

    internal static void EnsureLocalizationUpToDate(ModData data)
    {
        LocalizationPack currentPack = LocalizationManager.CurrentPack;
        if (currentPack != null && (!LocInjected || currentPack != lastPack || currentPack.Locale != LastLocale))
        {
            InjectLocalization(data);
        }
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
        try
        {
            EnsureDisjunctionClones(data, entry);
        }
        catch (Exception ex)
        {
            entry.Logger.Error("disjunction clone pass failed: " + ex);
            foreach (ItemDef item in data.Items)
            {
                if (item.Disjunction != null && !item.Disjunction.Failed && !Registered(item.Disjunction.Guid))
                {
                    item.Disjunction.Failed = true;
                }
            }
        }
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
        if (LocInjected)
        {
            return _vendorsDone;
        }
        return false;
    }

    internal static void EnsureDisjunctionClones(ModData data, ModEntry entry)
    {
        if (_disjunctionDone)
        {
            return;
        }
        bool flag = false;
        foreach (ItemDef item in data.Items)
        {
            DisjunctionDef disjunction = item.Disjunction;
            if (disjunction == null || disjunction.Failed || Registered(disjunction.Guid))
            {
                continue;
            }
            BlueprintAbility blueprintAbility = TryGetAbility(disjunction.TttGuid);
            if (blueprintAbility == null)
            {
                flag = true;
                continue;
            }
            try
            {
                if (!EnsureTttTypeCache(disjunction, entry))
                {
                    flag = true;
                }
                else
                {
                    RegisterDisjunctionClone(item.Slug, disjunction, blueprintAbility, entry);
                }
            }
            catch (Exception ex)
            {
                disjunction.Failed = true;
                entry.Logger.Error("disjunction clone failed for " + disjunction.Guid + " :: " + ex);
            }
        }
        if (flag && !_disjunctionWarned && Game.Instance?.Player != null)
        {
            _disjunctionWarned = true;
            entry.Logger.Log("[warn:ttt] TTT Base MagesDisjunctionAbility not found; Mage's Disjunction stays disabled, the staff's normal/greater dispel actives are unaffected.");
        }
        _disjunctionDone = !flag && data.Items.All((ItemDef i) => i.Disjunction == null || i.Disjunction.Failed || Registered(i.Disjunction.Guid));
    }

    private static void RegisterDisjunctionClone(string slug, DisjunctionDef d, BlueprintAbility ttt, ModEntry entry)
    {
        JsonSerializer serializer = Json.Serializer;
        string json;
        using (StringWriter stringWriter = new StringWriter())
        {
            serializer.Serialize(stringWriter, new BlueprintJsonWrapper(ttt));
            json = stringWriter.ToString();
        }
        JObject jObject = JObject.Parse(json);
        jObject["AssetId"] = d.Guid;
        JObject obj = (JObject)(jObject["Data"] ?? throw new InvalidOperationException("serialized blueprint has no Data"));
        obj["AssetGuid"] = d.Guid;
        obj["m_DisplayName"] = LocRef(d.NameKey, "", "");
        obj["m_Description"] = LocRef(d.DescKey, "", "");
        JArray jArray = (JArray)(obj["Components"] = (JArray)(obj["Components"] ?? new JArray()));
        if (d.EnemyOnly)
        {
            foreach (JObject item in jArray.OfType<JObject>())
            {
                if ((((string)item["$type"]) ?? "").Contains("AbilityTargetsAround"))
                {
                    item["m_TargetType"] = "Enemy";
                }
            }
        }
        foreach (JToken item2 in d.Patch)
        {
            jArray.Add(item2.DeepClone());
        }
        BlueprintJsonWrapper blueprintJsonWrapper;
        using (JsonReader reader = jObject.CreateReader())
        {
            blueprintJsonWrapper = serializer.Deserialize<BlueprintJsonWrapper>(reader);
        }
        BlueprintAbility blueprintAbility = (blueprintJsonWrapper?.Data as BlueprintAbility) ?? throw new InvalidOperationException("clone is " + ((blueprintJsonWrapper?.Data == null) ? "null" : blueprintJsonWrapper.Data.GetType().Name));
        blueprintAbility.name = slug + "_Disjunction_T" + d.Stage;
        blueprintAbility.AssetGuid = BlueprintGuid.Parse(d.Guid);
        CopyIcon(ttt, blueprintAbility);
        if (ResourcesLibrary.TryGetBlueprint<BlueprintScriptableObject>(blueprintAbility.AssetGuid) == null)
        {
            ResourcesLibrary.BlueprintsCache.AddCachedBlueprint(blueprintAbility.AssetGuid, blueprintAbility);
            RegisteredModGuids.Add(blueprintAbility.AssetGuid);
            blueprintAbility.OnEnable();
            ModLogger logger = entry.Logger;
            string[] obj2 = new string[5] { "disjunction clone registered: ", null, null, null, null };
            BlueprintGuid assetGuid = blueprintAbility.AssetGuid;
            obj2[1] = assetGuid.ToString();
            obj2[2] = " (TTT ";
            obj2[3] = d.TttGuid;
            obj2[4] = ")";
            logger.Log(string.Concat(obj2));
        }
    }

    private static bool EnsureTttTypeCache(DisjunctionDef d, ModEntry entry)
    {
        if (_tttTypeCacheReady)
        {
            return true;
        }
        if (d.TttAssemblies.Count == 0)
        {
            return false;
        }
        if (!(Json.Serializer.Binder is GuidClassBinder guidClassBinder))
        {
            return false;
        }
        foreach (string name in d.TttAssemblies)
        {
            Assembly assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault((Assembly a) => string.Equals(a.GetName().Name, name, StringComparison.OrdinalIgnoreCase));
            if (assembly == null)
            {
                return false;
            }
            foreach (Type item in SafeGetTypes(assembly))
            {
                try
                {
                    TypeIdAttribute customAttribute = item.GetCustomAttribute<TypeIdAttribute>();
                    if (customAttribute != null && !string.IsNullOrEmpty(customAttribute.GuidString))
                    {
                        guidClassBinder.AddToCache(item, customAttribute.GuidString);
                    }
                }
                catch (Exception)
                {
                }
            }
        }
        _tttTypeCacheReady = true;
        entry.Logger.Log("mod type cache registered: " + string.Join(", ", d.TttAssemblies));
        return true;
    }

    private static void CopyIcon(BlueprintUnitFact from, BlueprintUnitFact to)
    {
        try
        {
            FieldInfo field = typeof(BlueprintUnitFact).GetField("m_Icon", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            field?.SetValue(to, field?.GetValue(from));
        }
        catch (Exception)
        {
        }
    }

    private static IEnumerable<Type> SafeGetTypes(Assembly asm)
    {
        try
        {
            return asm.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.Where((Type t) => t != null);
        }
    }

    private static BlueprintAbility TryGetAbility(string guid)
    {
        try
        {
            return ResourcesLibrary.TryGetBlueprint<BlueprintAbility>(BlueprintGuid.Parse(guid));
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static bool Registered(string guid)
    {
        try
        {
            return ResourcesLibrary.TryGetBlueprint<BlueprintScriptableObject>(BlueprintGuid.Parse(guid)) != null;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static JObject LocRef(string key, string owner, string prop)
    {
        return new JObject
        {
            ["m_Key"] = key,
            ["m_OwnerString"] = owner,
            ["m_OwnerPropertyPath"] = prop,
            ["m_JsonPath"] = "",
            ["Shared"] = JValue.CreateNull()
        };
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
        foreach (VendorEntry vendor in data.Vendors)
        {
            try
            {
                if (!VendorTableGuids.TryGetValue(vendor.Table ?? "", out var value))
                {
                    entry.Logger.Error("unknown vendor table key: " + vendor.Table);
                    continue;
                }
                BlueprintSharedVendorTable blueprintSharedVendorTable = ResourcesLibrary.TryGetBlueprint<BlueprintSharedVendorTable>(value);
                if (blueprintSharedVendorTable == null)
                {
                    flag = true;
                    continue;
                }
                BlueprintItem blueprintItem = ResourcesLibrary.TryGetBlueprint<BlueprintItem>((vendor.ItemGuid != BlueprintGuid.Empty) ? vendor.ItemGuid : BlueprintGuid.Parse(vendor.Item));
                if (blueprintItem == null)
                {
                    flag = true;
                    continue;
                }
                if (!dictionary2.TryGetValue(blueprintSharedVendorTable, out var value2))
                {
                    value2 = new HashSet<BlueprintGuid>();
                    BlueprintComponent[] array = blueprintSharedVendorTable.ComponentsArray ?? Array.Empty<BlueprintComponent>();
                    for (int i = 0; i < array.Length; i++)
                    {
                        if (array[i] is LootItemsPackFixed lootItemsPackFixed && lootItemsPackFixed.Item?.Item != null)
                        {
                            value2.Add(lootItemsPackFixed.Item.Item.AssetGuid);
                        }
                    }
                    dictionary2[blueprintSharedVendorTable] = value2;
                }
                if (value2.Add(blueprintItem.AssetGuid))
                {
                    if (!dictionary.TryGetValue(blueprintSharedVendorTable, out var value3))
                    {
                        value3 = (dictionary[blueprintSharedVendorTable] = new List<BlueprintComponent>());
                    }
                    value3.Add(MakePack(blueprintSharedVendorTable, blueprintItem, Math.Max(1, vendor.Count)));
                }
            }
            catch (Exception ex)
            {
                entry.Logger.Error("vendor inject failed: " + vendor.Table + "/" + vendor.Item + " :: " + ex);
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
                for (int j = 0; j < value4.Count; j++)
                {
                    array3[array2.Length + j] = value4[j];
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
            name = "$LootItemsPackFixed$HEM_" + item.AssetGuid.ToString(),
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
