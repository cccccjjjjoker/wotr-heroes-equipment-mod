using System;
using System.IO;
using UnityModManagerNet;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items;
using Kingmaker.Blueprints.JsonSystem;
using Kingmaker.Blueprints.Facts;
using Kingmaker.Blueprints.Loot;
using Kingmaker.Localization;
using Kingmaker.Localization.Shared;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace HeroesEquipmentMod
{
    /// <summary>
    /// Registers the mod blueprints (.jbp written by tools/gen/emit.py) into the running game,
    /// injects the simplified-chinese/english strings and appends our items to the native shared vendor tables.
    /// </summary>
    internal static class Registrar
    {
        /// <summary>Design-table shop key -> native BlueprintSharedVendorTable asset id.</summary>
        internal static readonly Dictionary<string, string> VendorTables = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "PrologueVendor", "dec7a716db665ec498134fae15721325" }, // PrologueVendorTable
            { "C1Barkeep", "fc312b3b4e355a842815b5c519924ef7" },      // Potions_DefendersHeartVendorTable
            { "C1Jorum", "a7948df9d37efc34e841284cf883370e" },        // Equipment_DefendersHeartVendorTable
            { "C2Wilcer", "5753b6f35e7db234aa44085a358c27af" },       // WarCamp_QuartermasterVendorTable
            { "C2Scroll", "cdd7aa16e900b9146bc6963ca53b8e71" },       // WarCamp_ScrollVendorClericTable
            { "C3Arsinoe", "d33d4c7396fc1d74c9569bc38e887e86" },      // Scroll_Chapter3VendorTable
            { "C3Exotic", "9c597a1f92dde2f4f8adb27ee5730188" },       // Exotic_Chapter3VendorTable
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
        };

        internal static int RegisteredBlueprints;
        internal static int InjectedStrings;
        internal static int InjectedVendorEntries;
        internal static readonly HashSet<BlueprintGuid> RegisteredModGuids = new HashSet<BlueprintGuid>();

        internal static void RegisterAll(ModData data, UnityModManagerNet.UnityModManager.ModEntry entry)
        {
            RegisterBlueprintsWhenReady(data, entry);
            InjectLocalization(data);
            InjectVendors(data, entry);
        }

        private static bool _blueprintsReady;
        private static int _lastRegisteredCount = -1;
        private static int _bpAttempts;

        /// <summary>
        /// Registers the mod blueprints, retrying every tick until the game's GuidClassBinder type
        /// cache is ready. StartGameLoader.PrepareTypeCache (which fills it) runs after UMM mod
        /// loading, so every load attempt before that point fails with "Error resolving type" —
        /// observed in-game as registered: 0 (files 876, failed 876) on both the early pass and a
        /// single second pass. A one-file probe per tick keeps the retry cheap; only once the probe
        /// parses does the full pass run.
        /// </summary>
        internal static void RegisterBlueprintsWhenReady(ModData data, UnityModManagerNet.UnityModManager.ModEntry entry)
        {
            if (_blueprintsReady || data.BlueprintFiles.Count == 0)
                return;
            try
            {
                var probePath = data.BlueprintFiles.FirstOrDefault(
                    f => data.ExpectedBlueprintFiles.Count == 0
                         || data.ExpectedBlueprintFiles.Contains(Path.GetFileName(f)));
                if (probePath == null)
                    return;
                var probe = BlueprintJsonWrapper.Load(probePath);
                if (probe?.Data == null)
                    return;                     // binder not ready yet — retry next tick
            }
            catch (Exception)
            {
                return;                         // binder not ready yet — retry next tick
            }
            // the file probe only proves the type BINDER is ready; the native blueprint PACK must be
            // ready too. BlueprintItemWeapon.OnEnableWithLibrary resolves m_Type and chains the item's
            // visual parameters to the weapon type (Prototype = Type.VisualParameters) — registered
            // before the pack loads, that chain never forms and the weapon loses its grip animation
            // (0.1.4-0.1.7 hold bug) and model fallback. Gate on a known native blueprint instead.
            try
            {
                var nativeProbe = ResourcesLibrary.TryGetBlueprint<BlueprintScriptableObject>(
                    BlueprintGuid.Parse(data.Vendors.Count > 0
                        ? VendorTables[data.Vendors[0].Table] ?? ""
                        : "dec7a716db665ec498134fae15721325"));
                if (nativeProbe == null)
                    return;                     // native pack not loaded yet — retry next tick
            }
            catch (Exception)
            {
                return;
            }
            var failed = 0;
            var registered = 0;
            var staleSkipped = 0;
            foreach (var path in data.BlueprintFiles)
            {
                var fileName = Path.GetFileName(path);
                if (data.ExpectedBlueprintFiles.Count > 0 && !data.ExpectedBlueprintFiles.Contains(fileName))
                {
                    staleSkipped++;          // leftover from an older version (overwrite install)
                    continue;
                }
                try
                {
                    var wrapper = BlueprintJsonWrapper.Load(path);
                    var bp = wrapper?.Data;
                    if (bp == null)
                    {
                        failed++;
                        continue;
                    }
                    if (ResourcesLibrary.TryGetBlueprint(bp.AssetGuid) != null)
                        continue;
                    ResourcesLibrary.BlueprintsCache.AddCachedBlueprint(bp.AssetGuid, bp);
                    RegisteredModGuids.Add(bp.AssetGuid);
                    bp.OnEnable();
                    HeroesWeaponVisuals.Bootstrap.ApplyTo(bp);
                    registered++;
                }
                catch (Exception e)
                {
                    failed++;
                    entry.Logger.Error("blueprint load failed: " + path + " :: " + e.Message);
                }
            }
            RegisteredBlueprints += registered;
            if (registered != _lastRegisteredCount)
            {
                entry.Logger.Log($"blueprints registered: {RegisteredBlueprints} (shipped {data.ExpectedBlueprintFiles.Count}, "
                                 + $"registered {registered}, stale skipped {staleSkipped}, failed {failed})");
                _lastRegisteredCount = registered;
            }
            if (failed == 0)
                _blueprintsReady = true;
            else if (++_bpAttempts >= 10)
            {
                entry.Logger.Error($"blueprint registration still failing after {_bpAttempts} attempts "
                                   + $"({failed} of {data.BlueprintFiles.Count} files); giving up to avoid per-tick cost");
                _blueprintsReady = true;
            }
            if (_blueprintsReady)
                SweepStaleBlueprints(data, entry);
        }

        private static bool _staleSwept;

        /// <summary>
        /// Overwrite-install cleanup: once the shipped set is registered, delete .jbp files left in
        /// blueprints/ by older versions. Old saves referencing those guids drop the facts with an
        /// engine warning (proven acceptable when 0.1.6 removed the buff blueprints); keeping the
        /// files instead would re-register stale blueprints and pollute every future session.
        /// </summary>
        private static void SweepStaleBlueprints(ModData data, UnityModManagerNet.UnityModManager.ModEntry entry)
        {
            if (_staleSwept || data.ExpectedBlueprintFiles.Count == 0)
                return;
            _staleSwept = true;
            var removed = 0;
            try
            {
                var dir = Path.Combine(data.Root, "blueprints");
                if (!Directory.Exists(dir))
                    return;
                foreach (var file in Directory.GetFiles(dir, "*.jbp"))
                {
                    if (data.ExpectedBlueprintFiles.Contains(Path.GetFileName(file)))
                        continue;
                    try
                    {
                        File.Delete(file);
                        removed++;
                    }
                    catch (Exception e)
                    {
                        entry.Logger.Error("stale blueprint delete failed: " + file + " :: " + e.Message);
                    }
                }
            }
            catch (Exception e)
            {
                entry.Logger.Error("stale blueprint sweep failed: " + e.Message);
            }
            if (removed > 0)
                entry.Logger.Log($"stale blueprint files removed: {removed} (overwrite-install cleanup)");
        }

        internal static Locale LastLocale;
        internal static bool LocInjected;

        internal static void InjectLocalization(ModData data)
        {
            var pack = LocalizationManager.CurrentPack;
            if (pack == null)
                return;
            if (LocInjected && pack.Locale == LastLocale)
                return;                       // already injected for this language
            LastLocale = pack.Locale;
            LocInjected = true;
            var zh = pack.Locale == Locale.zhCN;
            var n = 0;
            foreach (var e in data.Loc)
            {
                if (string.IsNullOrEmpty(e.Key))
                    continue;
                var text = zh ? (string.IsNullOrEmpty(e.Zh) ? e.En : e.Zh) : (string.IsNullOrEmpty(e.En) ? e.Zh : e.En);
                if (text == null)
                    continue;
                pack.PutString(e.Key, text);
                n++;
            }
            InjectedStrings = n;
        }

        internal static void EnsureLocalizationUpToDate(ModData data)
        {
            var pack = LocalizationManager.CurrentPack;
            if (pack != null && (!LocInjected || pack.Locale != LastLocale))
                InjectLocalization(data);
        }

        private static bool _vendorLogDone;
        private static bool _vendorsDone;
        private static int _vendorAttempts;

        internal static bool IsBootstrapped => _blueprintsReady && _disjunctionDone && LocInjected && _vendorsDone;

    /// <summary>
    /// Idempotent bootstrap that is safe to call every tick until it reports completion.
    /// Blueprint registration retries every tick (probe-gated) until the game's type cache is
    /// ready; the TTT disjunction clone retries until the foreign blueprint shows up. Both steps
    /// are exception-isolated so a persistent cross-mod failure can never block localization or
    /// vendor injection (0.1.3 regressed exactly that way — see ACCEPTANCE 10.7).
    /// </summary>
    internal static bool Bootstrap(ModData data, UnityModManagerNet.UnityModManager.ModEntry entry)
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
        catch (Exception e)
        {
            entry.Logger.Error("disjunction clone pass failed: " + e);
            foreach (var item in data.Items)
                if (item.Disjunction != null && !item.Disjunction.Failed
                                             && !Registered(item.Disjunction.Guid))
                    item.Disjunction.Failed = true;
        }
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
        return LocInjected && _vendorsDone;
    }

    // ------------------------------------------------------------------ TTT disjunction clone
    private static bool _disjunctionDone;
    private static bool _disjunctionWarned;
    private static bool _tttTypeCacheReady;

    /// <summary>
    /// Items can declare a cross-mod active (the oblivion staff, manifest field "disjunction"):
    /// a reference to another mod's registered BlueprintAbility (TTT Base MagesDisjunctionAbility)
    /// plus the patch emitted by tools/gen/emit.py (fixed CL rank config, ContextSetAbilityParams
    /// DC 38, shared charge pool). This clones the foreign blueprint through the game's own JSON
    /// serializer, applies the patch and registers the copy under our guid. The foreign blueprint
    /// object itself is never mutated, so its normal spell use is untouched.
    /// TTT missing => the clone is simply not created and only this one active stays absent;
    /// the staff's other actives and everything else keep working.
    /// </summary>
    internal static void EnsureDisjunctionClones(ModData data, UnityModManagerNet.UnityModManager.ModEntry entry)
    {
        if (_disjunctionDone)
            return;
        var outstanding = false;
        foreach (var item in data.Items)
        {
            var d = item.Disjunction;
            if (d == null || d.Failed || Registered(d.Guid))
                continue;
            var ttt = TryGetAbility(d.TttGuid);
            if (ttt == null)
            {
                outstanding = true;          // TTT not loaded (yet): retry next tick
                continue;
            }
            try
            {
                if (!EnsureTttTypeCache(d, entry))
                {
                    outstanding = true;
                    continue;
                }
                RegisterDisjunctionClone(item.Slug, d, ttt, entry);
            }
            catch (Exception e)
            {
                d.Failed = true;             // non-retryable: stop spamming, keep the other actives
                entry.Logger.Error("disjunction clone failed for " + d.Guid + " :: " + e);
            }
        }
        if (outstanding && !_disjunctionWarned && Game.Instance?.Player != null)
        {
            _disjunctionWarned = true;
            entry.Logger.Log("[warn:ttt] TTT Base MagesDisjunctionAbility not found; Mage's Disjunction "
                             + "stays disabled, the staff's normal/greater dispel actives are unaffected.");
        }
        _disjunctionDone = !outstanding && data.Items.All(i =>
            i.Disjunction == null || i.Disjunction.Failed || Registered(i.Disjunction.Guid));
    }

    private static void RegisterDisjunctionClone(string slug, DisjunctionDef d, BlueprintAbility ttt,
        UnityModManagerNet.UnityModManager.ModEntry entry)
    {
        var serializer = Json.Serializer;
        // 1. serialize the live foreign ability with the game's own blueprint serializer.
        // Via a string: the game's own Save() also writes through a TextWriter — the JTokenWriter
        // path throws "Can not add JObject to JObject" on this blueprint (0.1.9 in-game log).
        string serialized;
        using (var textWriter = new System.IO.StringWriter())
        {
            serializer.Serialize(textWriter, new BlueprintJsonWrapper(ttt));
            serialized = textWriter.ToString();
        }
        var jo = JObject.Parse(serialized);

        // 2. patch the JSON: our identity + our strings + fixed params + shared pool.
        // TTT's own ContextRankConfig stays: it reads context.Params.CasterLevel, which the
        // appended ContextSetAbilityParams pins to 35, so the suppression duration lands on
        // 35 minutes without touching the foreign component.
        jo["AssetId"] = d.Guid;
        var data = (JObject)(jo["Data"] ?? throw new InvalidOperationException("serialized blueprint has no Data"));
        data["AssetGuid"] = d.Guid;
        data["m_DisplayName"] = LocRef(d.NameKey, "", "");
        data["m_Description"] = LocRef(d.DescKey, "", "");
        var comps = (JArray)(data["Components"] ?? new JArray());
        data["Components"] = comps;
        if (d.EnemyOnly)
        {
            // design A44 wants the item version enemies-only; kept behind a manifest switch so the
            // original spell behaviour can be field-tested first (see ACCEPTANCE 0.1.2)
            foreach (var c in comps.OfType<JObject>())
                if (((string)c["$type"] ?? "").Contains("AbilityTargetsAround"))
                    c["m_TargetType"] = "Enemy";
        }
        foreach (var patch in d.Patch)
            comps.Add(patch.DeepClone());

        // 3. deserialize into a fresh object graph (no shared instances with TTT's blueprint)
        BlueprintJsonWrapper wrapper;
        using (var reader = jo.CreateReader())
            wrapper = serializer.Deserialize<BlueprintJsonWrapper>(reader);
        var clone = wrapper?.Data as BlueprintAbility
                    ?? throw new InvalidOperationException("clone is "
                        + (wrapper?.Data == null ? "null" : wrapper.Data.GetType().Name));
        clone.name = slug + "_Disjunction_T" + d.Stage;
        clone.AssetGuid = BlueprintGuid.Parse(d.Guid);
        CopyIcon(ttt, clone);

        // 4. register
        if (ResourcesLibrary.TryGetBlueprint<BlueprintScriptableObject>(clone.AssetGuid) != null)
            return;
        ResourcesLibrary.BlueprintsCache.AddCachedBlueprint(clone.AssetGuid, clone);
        RegisteredModGuids.Add(clone.AssetGuid);
        clone.OnEnable();
        entry.Logger.Log("disjunction clone registered: " + clone.AssetGuid + " (TTT " + d.TttGuid + ")");
    }

    /// <summary>
    /// The game scans only Assembly-CSharp for TypeId attributes (StartGameLoader.PrepareTypeCache),
    /// so mod component types inside a serialized blueprint cannot be resolved by GuidClassBinder.
    /// Register the declared mod assemblies' types the same way the game does — additive, and only
    /// when the assemblies are actually loaded.
    /// </summary>
    private static bool EnsureTttTypeCache(DisjunctionDef d, UnityModManagerNet.UnityModManager.ModEntry entry)
    {
        if (_tttTypeCacheReady)
            return true;
        if (d.TttAssemblies.Count == 0)
            return false;
        var binder = Json.Serializer.Binder as GuidClassBinder;
        if (binder == null)
            return false;
        foreach (var name in d.TttAssemblies)
        {
            // FirstOrDefault, not a ToDictionary: the AppDomain holds multiple assemblies with
            // the same simple name (dynamic "Microsoft.GeneratedCode" ones) and a dictionary
            // build throws ArgumentException — 0.1.3 crashed Bootstrap every tick exactly so
            var asm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(
                a => string.Equals(a.GetName().Name, name, StringComparison.OrdinalIgnoreCase));
            if (asm == null)
                return false;                    // not loaded yet — retry next tick
            foreach (var type in SafeGetTypes(asm))
            {
                try
                {
                    var attr = type.GetCustomAttribute<TypeIdAttribute>();
                    if (attr != null && !string.IsNullOrEmpty(attr.GuidString))
                        binder.AddToCache(type, attr.GuidString);
                }
                catch (Exception)
                {
                    // a single unusable type must not abort the registration
                }
            }
        }
        _tttTypeCacheReady = true;
        entry.Logger.Log("mod type cache registered: " + string.Join(", ", d.TttAssemblies));
        return true;
    }

    /// <summary>
    /// TTT's icon sprite comes from its own bundle and may be absent from the game's asset list,
    /// where the serializer would drop it; copy the live reference instead. Cosmetic only.
    /// </summary>
    private static void CopyIcon(BlueprintUnitFact from, BlueprintUnitFact to)
    {
        try
        {
            var field = typeof(BlueprintUnitFact).GetField("m_Icon",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            field?.SetValue(to, field?.GetValue(from));
        }
        catch (Exception)
        {
            // missing icon degrades gracefully, never blocks the ability
        }
    }

    private static IEnumerable<Type> SafeGetTypes(Assembly asm)
    {
        try
        {
            return asm.GetTypes();
        }
        catch (ReflectionTypeLoadException e)
        {
            return e.Types.Where(t => t != null);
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
            ["Shared"] = JValue.CreateNull(),
        };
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

        private static void InjectVendors(ModData data, UnityModManagerNet.UnityModManager.ModEntry entry)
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

            foreach (var v in data.Vendors)
            {
                try
                {
                    if (!VendorTableGuids.TryGetValue(v.Table ?? "", out var tableGuid))
                    {
                        entry.Logger.Error("unknown vendor table key: " + v.Table);
                        continue;
                    }
                    var table = ResourcesLibrary.TryGetBlueprint<BlueprintSharedVendorTable>(tableGuid);
                    if (table == null)
                    {
                        pending = true;
                        continue;
                    }
                    var itemGuid = v.ItemGuid != BlueprintGuid.Empty ? v.ItemGuid : BlueprintGuid.Parse(v.Item);
                    var item = ResourcesLibrary.TryGetBlueprint<BlueprintItem>(itemGuid);
                    if (item == null)
                    {
                        pending = true;
                        continue;
                    }

                    if (!existingByTable.TryGetValue(table, out var existingGuids))
                    {
                        existingGuids = new HashSet<BlueprintGuid>();
                        var comps = table.ComponentsArray ?? Array.Empty<BlueprintComponent>();
                        for (var i = 0; i < comps.Length; i++)
                        {
                            if (comps[i] is LootItemsPackFixed c && c.Item?.Item != null)
                                existingGuids.Add(c.Item.Item.AssetGuid);
                        }
                        existingByTable[table] = existingGuids;
                    }
                    if (!existingGuids.Add(item.AssetGuid))
                        continue;

                    if (!grouped.TryGetValue(table, out var toAdd))
                        grouped[table] = toAdd = new List<BlueprintComponent>();
                    toAdd.Add(MakePack(table, item, Math.Max(1, v.Count)));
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
                for (var i = 0; i < toAdd.Count; i++)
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
            SetCachedField(lootItem, LootItemItemField, "m_Item", BlueprintReference<BlueprintItem>.CreateTyped<BlueprintItemReference>(item));
            SetCachedField(lootItem, LootItemLootField, "m_Loot", null);

            var pack = new LootItemsPackFixed
            {
                name = "$LootItemsPackFixed$HEM_" + item.AssetGuid.ToString(),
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