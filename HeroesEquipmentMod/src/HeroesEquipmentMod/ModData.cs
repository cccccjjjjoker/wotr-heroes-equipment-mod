using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Enums.Damage;
using Newtonsoft.Json.Linq;

namespace HeroesEquipmentMod
{
    internal sealed class TierDef
    {
        public int Stage;
        public int Level;
        public string Feature;
        public string Buff;
        public string Enchant;
        public string Resource;
        public BlueprintGuid FeatureGuid;
        public BlueprintGuid EnchantGuid;
        public readonly List<BlueprintGuid> NativeEnchantGuids = new List<BlueprintGuid>();
        public int Pool;
        public int ThunderClBonus;
        public int ThunderDiceBonus;
        public readonly List<string> Abilities = new List<string>();
        /// <summary>Parallel to Abilities: "prepared" or "fixed" branch of the same native spell.</summary>
        public readonly List<string> AbilityModes = new List<string>();
        /// <summary>Parallel to Abilities: native spell blueprint id, used to test the prepared branch.</summary>
        public readonly List<string> SpellGuids = new List<string>();

        /// <summary>
        /// One ability per native spell: the prepared branch when the unit has that spell
        /// in a prepared spellbook, otherwise the fixed-item branch. Entries that share a
        /// non-empty spell id belong to the same group, so a staff with three spells yields
        /// three abilities, never six. Entries with an empty spell id are item-only fixed
        /// actives (e.g. the oblivion staff dispels) and never take part in that grouping:
        /// each one is granted on its own.
        /// </summary>
        public IEnumerable<string> PickAbilities(UnitEntityData unit)
        {
            string lastSpell = null;
            var groupDone = false;
            for (var i = 0; i < Abilities.Count; i++)
            {
                var mode = i < AbilityModes.Count ? AbilityModes[i] : "fixed";
                var spell = i < SpellGuids.Count ? SpellGuids[i] : null;
                // empty spell id = fixed active that has no native spell behind it;
                // it must start a fresh group of its own so it is not swallowed by the
                // previous spell's prepared/fixed pair
                if (string.IsNullOrEmpty(spell) || spell != lastSpell)
                {
                    lastSpell = spell;
                    groupDone = false;
                }
                if (groupDone)
                    continue;
                if (mode == "prepared")
                {
                    if (string.IsNullOrEmpty(spell) || !Spellbook.Check(unit, spell))
                        continue;
                    groupDone = true;
                    yield return Abilities[i];
                    continue;
                }
                groupDone = true;
                yield return Abilities[i];
            }
        }
    }

    internal sealed class StaticDef
    {
        public string Feature;
        public string Buff;
        public string Enchant;
        public string Resource;
        public BlueprintGuid FeatureGuid;
        public BlueprintGuid EnchantGuid;
        public readonly List<BlueprintGuid> NativeEnchantGuids = new List<BlueprintGuid>();
        public readonly List<string> Abilities = new List<string>();
        public readonly List<string> AbilityModes = new List<string>();
        public readonly List<string> SpellGuids = new List<string>();

        /// <summary>Static items expose every ability they carry (each has its own pool).</summary>
        public IEnumerable<string> PickAbilities(UnitEntityData unit)
        {
            return Abilities;
        }
    }

    internal sealed class BucketDef
    {
        public int Rank;
        public int Max;
        public string Ability;
        public string Resource;
        public string Feature;
        public BlueprintGuid FeatureGuid;
        public string Enchant;
        public BlueprintGuid EnchantGuid;
        /// <summary>path_resource resonance: the mythic path this bucket belongs to.</summary>
        public string Path;
    }

    internal sealed class ResonanceDef
    {
        public string Kind = "skipped";
        public string Path;
        public string NativeGuid;
        public string Native;
        public string Reason;
        public string Feature;
        public string Enchant;
        public int RagePlus;
        public BlueprintGuid NativeBlueprintGuid;
        public BlueprintGuid FeatureGuid;
        public BlueprintGuid EnchantGuid;
        public readonly List<BlueprintGuid> NativeEnchantGuids = new List<BlueprintGuid>();
        public readonly List<BucketDef> Buckets = new List<BucketDef>();
    }

    /// <summary>
    /// Item active that references another mod's registered spell (TTT Base Mage's Disjunction).
    /// The runtime clones the foreign blueprint, patches fixed params + the shared charge pool
    /// and registers the result under our own guid; nothing of the foreign blueprint is mutated.
    /// Patch is the component JSON emitted by tools/gen/emit.py.
    /// </summary>
    internal sealed class DisjunctionDef
    {
        public string Guid;
        public BlueprintGuid FactGuid;
        public string TttGuid;
        public readonly List<string> TttAssemblies = new List<string>();
        public int Stage = 5;
        public string Resource;
        public bool EnemyOnly;
        public string NameKey;
        public string DescKey;
        public JArray Patch = new JArray();
        /// <summary>Set when cloning failed for a non-retryable reason; stops per-tick retries.</summary>
        public bool Failed;
    }

    internal sealed class MechanicDef
    {
        public string Feature;
        public string Weapon;
        public string Slug;
        public int Stage;
        public string Kind;
        public BlueprintGuid FeatureGuid;
        public BlueprintGuid WeaponGuid;
        public BlueprintGuid BuffGuid;
        public BlueprintGuid PerCombatResGuid;
        public JObject Raw;

        // Pre-parsed hot-path caches (populated once at ModData.Load; zero JToken / Guid.TryParse / Enum.TryParse in combat)
        private Dictionary<string, string> _strFields;
        private Dictionary<string, int> _intFields;
        private Dictionary<string, float> _floatFields;
        private Dictionary<string, bool> _boolFields;
        private Dictionary<string, BlueprintGuid> _guidFields;
        public bool HasParsedElement;
        public DamageEnergyType ParsedElement;
        public bool HasParsedSchool;
        public SpellSchool ParsedSchool;

        public void Preparse()
        {
            if (Raw == null)
                return;
            foreach (var prop in Raw.Properties())
            {
                var tok = prop.Value;
                if (tok == null || tok.Type == JTokenType.Null)
                    continue;
                var key = prop.Name;
                switch (tok.Type)
                {
                    case JTokenType.String:
                        var s = (string)tok;
                        if (_strFields == null) _strFields = new Dictionary<string, string>(StringComparer.Ordinal);
                        _strFields[key] = s;
                        if (s != null && s.Length >= 32 && ModData.TryParseGuid(s, out var parsedG))
                        {
                            if (_guidFields == null) _guidFields = new Dictionary<string, BlueprintGuid>(StringComparer.Ordinal);
                            _guidFields[key] = parsedG;
                        }
                        break;
                    case JTokenType.Integer:
                        var iv = (int)tok;
                        if (_intFields == null) _intFields = new Dictionary<string, int>(StringComparer.Ordinal);
                        _intFields[key] = iv;
                        if (_floatFields == null) _floatFields = new Dictionary<string, float>(StringComparer.Ordinal);
                        _floatFields[key] = iv;
                        break;
                    case JTokenType.Float:
                        var fv = (float)tok;
                        if (_floatFields == null) _floatFields = new Dictionary<string, float>(StringComparer.Ordinal);
                        _floatFields[key] = fv;
                        if (_intFields == null) _intFields = new Dictionary<string, int>(StringComparer.Ordinal);
                        _intFields[key] = (int)fv;
                        break;
                    case JTokenType.Boolean:
                        if (_boolFields == null) _boolFields = new Dictionary<string, bool>(StringComparer.Ordinal);
                        _boolFields[key] = (bool)tok;
                        break;
                }
            }
            var elemStr = Str("element");
            if (!string.IsNullOrEmpty(elemStr) && Enum.TryParse<DamageEnergyType>(elemStr, out var elem))
            {
                HasParsedElement = true;
                ParsedElement = elem;
            }
            var schoolStr = Str("school");
            if (!string.IsNullOrEmpty(schoolStr) && Enum.TryParse<SpellSchool>(schoolStr, out var sch))
            {
                HasParsedSchool = true;
                ParsedSchool = sch;
            }
        }

        public string Str(string key, string fallback = null)
        {
            if (_strFields != null && _strFields.TryGetValue(key, out var v))
                return v;
            return fallback;
        }

        public int Int(string key, int fallback = 0)
        {
            if (_intFields != null && _intFields.TryGetValue(key, out var v))
                return v;
            return fallback;
        }

        public float Float(string key, float fallback = 0f)
        {
            if (_floatFields != null && _floatFields.TryGetValue(key, out var v))
                return v;
            return fallback;
        }

        public bool Bool(string key, bool fallback = false)
        {
            if (_boolFields != null && _boolFields.TryGetValue(key, out var v))
                return v;
            return fallback;
        }

        public BlueprintGuid GuidField(string key)
        {
            if (_guidFields != null && _guidFields.TryGetValue(key, out var g))
                return g;
            return BlueprintGuid.Empty;
        }
    }

    internal sealed class DynamicAbilityDef
    {
        public string Guid;
        public BlueprintGuid ParsedGuid;
        public string Slug;
        public int Stage;
        public string Native;
        public string ClMode;
        public int ClValue;
        public int ClBonus;
        public string DcMode;
        public int DcValue;
        public int DcBonus;
        public int SpellLevel = -1;
    }

    internal sealed class ItemDef
    {
        public string Slug;
        public string Name;
        public string Guid;
        public BlueprintGuid ItemGuid;
        public string Cn;
        public string En;
        public string Shop;
        public string Kind;
        public string Material;
        /// <summary>Absolute path of the rendered PNG icon shipped for this item, or null.</summary>
        public string IconFile;
        public int Cost;
        public int Stock = 1;
        public readonly List<TierDef> Tiers = new List<TierDef>();
        public StaticDef Static;
        public ResonanceDef Resonance;
        public readonly List<ResonanceDef> Resonances = new List<ResonanceDef>();
        public DisjunctionDef Disjunction;
        public readonly HashSet<BlueprintGuid> TierEnchantGuids = new HashSet<BlueprintGuid>();
        public readonly HashSet<BlueprintGuid> ManagedNativeEnchantGuids = new HashSet<BlueprintGuid>();
        public readonly HashSet<BlueprintGuid> ResonanceEnchantGuids = new HashSet<BlueprintGuid>();
        public readonly List<string> SetTags = new List<string>();
        public string WeaponBranch;

        public bool IsStatic => Tiers.Count == 0 && Static != null;
        public bool HasTag(string tag) => SetTags.Contains(tag);
    }

    internal sealed class SetFeaturesDef
    {
        public BlueprintGuid Lich2;
        public BlueprintGuid Lich4;
        public BlueprintGuid Lich6;
        public BlueprintGuid UndeadKing2;
        public BlueprintGuid UndeadKing3;
        public BlueprintGuid UndeadKing4;
        public BlueprintGuid Cursed2;
        public BlueprintGuid Cursed3;
        public BlueprintGuid Cursed4Staff;
        public BlueprintGuid Cursed4Sword;
        public BlueprintGuid CommanderEnduringT1;
        public BlueprintGuid CommanderEnduringT2;
    }

    internal sealed class LocEntry
    {
        public string Key;
        public string SimpleName;
        public string En;
        public string Zh;
    }

    internal sealed class VendorEntry
    {
        public string Table;
        public string Item;
        public BlueprintGuid ItemGuid;
        public string Name;
        public int Count = 1;
        public int Cost;
    }

    /// <summary>Loads the build output written by tools/gen/emit.py (manifest + localization + vendors + blueprints).</summary>
    internal sealed class ModData
    {
        public string Root;
        public readonly List<string> BlueprintFiles = new List<string>();
        /// <summary>Exact .jbp file names shipped with this version (data/blueprints.lst). Overwrite
        /// installs accumulate stale files from older versions; the registrar registers only files on
        /// this list and sweeps the rest, so an overwrite install converges to the current state.</summary>
        public readonly HashSet<string> ExpectedBlueprintFiles = new HashSet<string>(StringComparer.Ordinal);
        public readonly List<ItemDef> Items = new List<ItemDef>();
        /// <summary>Asset guids of the mod's own item blueprints, used by UiTweaks to keep the
        /// generated "+N" enhancement out of the item-card title.</summary>
        public readonly HashSet<string> ItemGuids = new HashSet<string>(StringComparer.Ordinal);
        public readonly HashSet<BlueprintGuid> ItemGuidSet = new HashSet<BlueprintGuid>();
        public readonly Dictionary<BlueprintGuid, ItemDef> ItemsByGuid = new Dictionary<BlueprintGuid, ItemDef>();
        public readonly List<BlueprintGuid> PathResourceFeatureGuids = new List<BlueprintGuid>();
        public readonly List<MechanicDef> Mechanics = new List<MechanicDef>();
        public readonly Dictionary<string, List<MechanicDef>> MechanicsByKind = new Dictionary<string, List<MechanicDef>>(StringComparer.Ordinal);
        public readonly Dictionary<BlueprintGuid, List<MechanicDef>> MechanicsByFeatureGuid = new Dictionary<BlueprintGuid, List<MechanicDef>>();
        public readonly List<DynamicAbilityDef> DynamicAbilities = new List<DynamicAbilityDef>();
        public readonly Dictionary<BlueprintGuid, DynamicAbilityDef> DynamicAbilitiesByGuid = new Dictionary<BlueprintGuid, DynamicAbilityDef>();
        public readonly List<LocEntry> Loc = new List<LocEntry>();
        public readonly List<VendorEntry> Vendors = new List<VendorEntry>();
        public readonly SetFeaturesDef Sets = new SetFeaturesDef();
        public readonly List<BlueprintGuid> LegacyStubGuids = new List<BlueprintGuid>();
        public readonly HashSet<BlueprintGuid> LegacyStubGuidSet = new HashSet<BlueprintGuid>();
        public bool ShadowsteelUseFallbackScheme2;

        internal static bool TryParseGuid(string value, out BlueprintGuid guid)
        {
            if (!string.IsNullOrEmpty(value) && System.Guid.TryParse(value, out var parsed))
            {
                guid = new BlueprintGuid(parsed);
                return guid != BlueprintGuid.Empty;
            }
            guid = BlueprintGuid.Empty;
            return false;
        }

        public static ModData Load(string modPath)
        {
            var data = new ModData { Root = modPath };

            var bpDir = Path.Combine(modPath, "blueprints");
            if (!Directory.Exists(bpDir))
                throw new DirectoryNotFoundException("missing blueprints directory: " + bpDir);
            // An item's OnEnableWithLibrary resolves its weapon type once to inherit its visuals.
            // Register the generated weapon types before the items that reference them.
            data.BlueprintFiles.AddRange(Directory.GetFiles(bpDir, "*.jbp")
                .OrderBy(p => Path.GetFileName(p).Contains("_WeaponType.") ? 0 : 1)
                .ThenBy(p => p, StringComparer.Ordinal));
            var lstPath = Path.Combine(modPath, "data", "blueprints.lst");
            if (File.Exists(lstPath))
            {
                foreach (var line in File.ReadAllLines(lstPath))
                {
                    var name = line.Trim();
                    if (!string.IsNullOrEmpty(name))
                        data.ExpectedBlueprintFiles.Add(name);
                }
            }

            var manifest = JObject.Parse(File.ReadAllText(Path.Combine(modPath, "data", "manifest.json")));
            data.ShadowsteelUseFallbackScheme2 = manifest["shadowsteel_scheme2"] != null && (bool)manifest["shadowsteel_scheme2"];
            if (manifest["legacy_stub_guids"] is JArray legacyArr)
            {
                foreach (var t in legacyArr)
                {
                    if (TryParseGuid((string)t, out var lg) && data.LegacyStubGuidSet.Add(lg))
                        data.LegacyStubGuids.Add(lg);
                }
            }
            if (manifest["sets"] is JObject setsObj)
            {
                if (setsObj["lich"] is JObject lo)
                {
                    TryParseGuid((string)lo["f2"], out data.Sets.Lich2);
                    TryParseGuid((string)lo["f4"], out data.Sets.Lich4);
                    TryParseGuid((string)lo["f6"], out data.Sets.Lich6);
                }
                if (setsObj["undead_king"] is JObject uo)
                {
                    TryParseGuid((string)uo["f2"], out data.Sets.UndeadKing2);
                    TryParseGuid((string)uo["f3"], out data.Sets.UndeadKing3);
                    TryParseGuid((string)uo["f4"], out data.Sets.UndeadKing4);
                }
                if (setsObj["cursed_armor"] is JObject co)
                {
                    TryParseGuid((string)co["f2"], out data.Sets.Cursed2);
                    TryParseGuid((string)co["f3"], out data.Sets.Cursed3);
                    TryParseGuid((string)co["f4_staff"], out data.Sets.Cursed4Staff);
                    TryParseGuid((string)co["f4_sword"], out data.Sets.Cursed4Sword);
                }
            }
            if (manifest["commander_enduring"] is JObject ceObj)
            {
                TryParseGuid((string)ceObj["t1"], out data.Sets.CommanderEnduringT1);
                TryParseGuid((string)ceObj["t2"], out data.Sets.CommanderEnduringT2);
            }
            var pathResourceSet = new HashSet<BlueprintGuid>();
            foreach (var token in (JArray)manifest["items"])
                data.Items.Add(ParseItem((JObject)token));
            foreach (var item in data.Items)
            {
                if (!string.IsNullOrEmpty(item.Guid))
                    data.ItemGuids.Add(item.Guid);
                if (item.ItemGuid != BlueprintGuid.Empty)
                {
                    data.ItemGuidSet.Add(item.ItemGuid);
                    data.ItemsByGuid[item.ItemGuid] = item;
                }
                if (item.Resonances.Count > 0)
                {
                    foreach (var r in item.Resonances)
                    {
                        if (r?.Kind != "path_resource")
                            continue;
                        foreach (var bucket in r.Buckets)
                        {
                            if (bucket.FeatureGuid != BlueprintGuid.Empty && pathResourceSet.Add(bucket.FeatureGuid))
                                data.PathResourceFeatureGuids.Add(bucket.FeatureGuid);
                        }
                    }
                }
                else if (item.Resonance?.Kind == "path_resource")
                {
                    foreach (var bucket in item.Resonance.Buckets)
                    {
                        if (bucket.FeatureGuid != BlueprintGuid.Empty && pathResourceSet.Add(bucket.FeatureGuid))
                            data.PathResourceFeatureGuids.Add(bucket.FeatureGuid);
                    }
                }
            }
            if (manifest["mechanics"] is JArray mechs)
            {
                foreach (var token in mechs)
                {
                    if (!(token is JObject mo))
                        continue;
                    var featStr = (string)mo["feature"];
                    var weapStr = (string)mo["weapon"];
                    var buffStr = (string)mo["buff"];
                    var resStr = (string)mo["per_combat_res"];
                    TryParseGuid(featStr, out var featGuid);
                    TryParseGuid(weapStr, out var weapGuid);
                    TryParseGuid(buffStr, out var buffGuid);
                    TryParseGuid(resStr, out var resGuid);
                    var mdef = new MechanicDef
                    {
                        Feature = featStr,
                        Weapon = weapStr,
                        Slug = (string)mo["slug"],
                        Stage = mo["stage"] != null && mo["stage"].Type != JTokenType.Null ? (int)mo["stage"] : 0,
                        Kind = (string)mo["kind"] ?? "",
                        FeatureGuid = featGuid,
                        WeaponGuid = weapGuid,
                        BuffGuid = buffGuid,
                        PerCombatResGuid = resGuid,
                        Raw = mo,
                    };
                    mdef.Preparse();
                    data.Mechanics.Add(mdef);
                    if (!data.MechanicsByKind.TryGetValue(mdef.Kind, out var list))
                        data.MechanicsByKind[mdef.Kind] = list = new List<MechanicDef>();
                    list.Add(mdef);
                    if (featGuid != BlueprintGuid.Empty)
                    {
                        if (!data.MechanicsByFeatureGuid.TryGetValue(featGuid, out var flist))
                            data.MechanicsByFeatureGuid[featGuid] = flist = new List<MechanicDef>();
                        flist.Add(mdef);
                    }
                }
            }
            if (manifest["dynamic_abilities"] is JArray dynAbils)
            {
                foreach (var token in dynAbils)
                {
                    if (!(token is JObject ao))
                        continue;
                    var guidStr = (string)ao["guid"];
                    TryParseGuid(guidStr, out var parsedGuid);
                    var ddef = new DynamicAbilityDef
                    {
                        Guid = guidStr,
                        ParsedGuid = parsedGuid,
                        Slug = (string)ao["slug"],
                        Stage = ao["stage"] != null && ao["stage"].Type != JTokenType.Null ? (int)ao["stage"] : 0,
                        Native = (string)ao["native"],
                        ClMode = (string)ao["cl_mode"] ?? "none",
                        ClValue = ao["cl_value"] != null && ao["cl_value"].Type != JTokenType.Null ? (int)ao["cl_value"] : 0,
                        ClBonus = ao["cl_bonus"] != null && ao["cl_bonus"].Type != JTokenType.Null ? (int)ao["cl_bonus"] : 0,
                        DcMode = (string)ao["dc_mode"] ?? "none",
                        DcValue = ao["dc_value"] != null && ao["dc_value"].Type != JTokenType.Null ? (int)ao["dc_value"] : 0,
                        DcBonus = ao["dc_bonus"] != null && ao["dc_bonus"].Type != JTokenType.Null ? (int)ao["dc_bonus"] : 0,
                        SpellLevel = ao["spell_level"] != null && ao["spell_level"].Type != JTokenType.Null ? (int)ao["spell_level"] : -1,
                    };
                    data.DynamicAbilities.Add(ddef);
                    if (parsedGuid != BlueprintGuid.Empty)
                        data.DynamicAbilitiesByGuid[parsedGuid] = ddef;
                }
            }
            foreach (var item in data.Items)
            {
                var icon = Path.Combine(modPath, "data", "icons", item.Slug + ".png");
                if (File.Exists(icon))
                    item.IconFile = icon;
            }

            var loc = JObject.Parse(File.ReadAllText(Path.Combine(modPath, "data", "localization.json")));
            foreach (var token in (JArray)loc["LocalizedStrings"])
            {
                var o = (JObject)token;
                data.Loc.Add(new LocEntry
                {
                    Key = (string)o["Key"],
                    SimpleName = (string)o["SimpleName"],
                    En = (string)o["enGB"],
                    Zh = (string)o["zhCN"],
                });
            }

            var vendors = JArray.Parse(File.ReadAllText(Path.Combine(modPath, "data", "vendors.json")));
            foreach (var token in vendors)
            {
                var o = (JObject)token;
                var itemId = (string)o["item"];
                TryParseGuid(itemId, out var parsedItemGuid);
                data.Vendors.Add(new VendorEntry
                {
                    Table = (string)o["table"],
                    Item = itemId,
                    ItemGuid = parsedItemGuid,
                    Name = (string)o["name"],
                    Count = o["count"] != null ? (int)o["count"] : 1,
                    Cost = o["cost"] != null ? (int)o["cost"] : 0,
                });
            }

            return data;
        }

        private static ItemDef ParseItem(JObject o)
        {
            var guidStr = (string)o["guid"];
            TryParseGuid(guidStr, out var parsedItemGuid);
            var item = new ItemDef
            {
                Slug = (string)o["slug"],
                Name = (string)o["name"],
                Guid = guidStr,
                ItemGuid = parsedItemGuid,
                Cn = (string)o["cn"],
                En = (string)o["en"],
                Shop = (string)o["shop"],
                Kind = (string)o["kind"],
                Material = (string)o["material"],
                Cost = o["cost"] != null ? (int)o["cost"] : 0,
                Stock = o["stock"] != null ? (int)o["stock"] : 1,
                WeaponBranch = (string)o["weapon_branch"],
            };
            if (o["set_tags"] is JArray stArr)
            {
                foreach (var st in stArr)
                {
                    var s = (string)st;
                    if (!string.IsNullOrEmpty(s))
                        item.SetTags.Add(s);
                }
            }

            if (o["tiers"] is JArray tiers)
            {
                foreach (var t in tiers)
                {
                    var to = (JObject)t;
                    var featureStr = (string)to["feature"];
                    var enchantStr = (string)to["enchant"];
                    TryParseGuid(featureStr, out var featureGuid);
                    TryParseGuid(enchantStr, out var enchantGuid);
                    var tier = new TierDef
                    {
                        Stage = (int)to["stage"],
                        Level = (int)to["level"],
                        Feature = featureStr,
                        Buff = (string)to["buff"],
                        Enchant = enchantStr,
                        Resource = (string)to["resource"],
                        FeatureGuid = featureGuid,
                        EnchantGuid = enchantGuid,
                        Pool = to["pool"] != null && to["pool"].Type != JTokenType.Null ? (int)to["pool"] : 0,
                        ThunderClBonus = (int?)to["thunder_cl"] ?? 0,
                        ThunderDiceBonus = (int?)to["thunder_dice"] ?? 0,
                    };
                    if (enchantGuid != BlueprintGuid.Empty)
                        item.TierEnchantGuids.Add(enchantGuid);
                    if (to["native_enchants"] is JArray neArr)
                    {
                        foreach (var ne in neArr)
                        {
                            if (TryParseGuid((string)ne, out var neg))
                            {
                                tier.NativeEnchantGuids.Add(neg);
                                item.ManagedNativeEnchantGuids.Add(neg);
                            }
                        }
                    }
                    if (to["abilities"] is JArray ab)
                        foreach (var a in ab)
                            tier.Abilities.Add((string)a);
                    if (to["ability_modes"] is JArray am)
                        foreach (var a in am)
                            tier.AbilityModes.Add((string)a);
                    if (to["spell_guids"] is JArray sg)
                        foreach (var a in sg)
                            tier.SpellGuids.Add((string)a ?? "");
                    item.Tiers.Add(tier);
                }
            }

            if (o["static"] is JObject so)
            {
                var featureStr = (string)so["feature"];
                var enchantStr = (string)so["enchant"];
                TryParseGuid(featureStr, out var featureGuid);
                TryParseGuid(enchantStr, out var enchantGuid);
                item.Static = new StaticDef
                {
                    Feature = featureStr,
                    Buff = (string)so["buff"],
                    Enchant = enchantStr,
                    Resource = (string)so["resource"],
                    FeatureGuid = featureGuid,
                    EnchantGuid = enchantGuid,
                };
                if (enchantGuid != BlueprintGuid.Empty)
                    item.TierEnchantGuids.Add(enchantGuid);
                if (so["abilities"] is JArray ab)
                    foreach (var a in ab)
                        item.Static.Abilities.Add((string)a);
                if (so["ability_modes"] is JArray am)
                    foreach (var a in am)
                        item.Static.AbilityModes.Add((string)a);
                if (so["spell_guids"] is JArray sg)
                    foreach (var a in sg)
                        item.Static.SpellGuids.Add((string)a ?? "");
            }

            if (o["resonances"] is JArray resList)
            {
                foreach (var rt in resList)
                {
                    if (rt is JObject ro)
                        item.Resonances.Add(ParseResonance(ro));
                }
            }
            if (o["resonance"] is JObject singleRo)
            {
                item.Resonance = ParseResonance(singleRo);
                if (item.Resonances.Count == 0 && item.Resonance != null)
                    item.Resonances.Add(item.Resonance);
            }
            else if (item.Resonances.Count > 0)
            {
                item.Resonance = item.Resonances[0];
            }
            for (int i = 0; i < item.Resonances.Count; i++)
            {
                var r = item.Resonances[i];
                if (r.EnchantGuid != BlueprintGuid.Empty)
                    item.ResonanceEnchantGuids.Add(r.EnchantGuid);
                for (int j = 0; j < r.Buckets.Count; j++)
                {
                    if (r.Buckets[j].EnchantGuid != BlueprintGuid.Empty)
                        item.ResonanceEnchantGuids.Add(r.Buckets[j].EnchantGuid);
                }
            }

            if (o["disjunction"] is JObject dj)
            {
                var djGuidStr = (string)dj["guid"];
                TryParseGuid(djGuidStr, out var djGuid);
                var dis = new DisjunctionDef
                {
                    Guid = djGuidStr,
                    FactGuid = djGuid,
                    TttGuid = (string)dj["ttt_guid"],
                    Stage = dj["stage"] != null && dj["stage"].Type != JTokenType.Null ? (int)dj["stage"] : 5,
                    Resource = (string)dj["resource"],
                    EnemyOnly = dj["enemy_only"] != null && (bool)dj["enemy_only"],
                    NameKey = (string)dj["name_key"],
                    DescKey = (string)dj["desc_key"],
                };
                if (dj["ttt_assemblies"] is JArray asm)
                    foreach (var a in asm)
                        dis.TttAssemblies.Add((string)a);
                if (dj["patch"] is JArray patch)
                    dis.Patch = patch;
                item.Disjunction = dis;
            }

            return item;
        }

        private static ResonanceDef ParseResonance(JObject ro)
        {
            var nativeStr = (string)ro["native_guid"];
            var featureStr = (string)ro["feature"];
            var enchantStr = (string)ro["enchant"];
            TryParseGuid(nativeStr, out var nativeGuid);
            TryParseGuid(featureStr, out var featureGuid);
            TryParseGuid(enchantStr, out var enchantGuid);
            var res = new ResonanceDef
            {
                Kind = (string)ro["kind"] ?? "skipped",
                Path = (string)ro["path"],
                NativeGuid = nativeStr,
                Native = (string)ro["native"],
                Reason = (string)ro["reason"],
                Feature = featureStr,
                Enchant = enchantStr,
                RagePlus = ro["rage_plus"] != null ? (int)ro["rage_plus"] : 0,
                NativeBlueprintGuid = nativeGuid,
                FeatureGuid = featureGuid,
                EnchantGuid = enchantGuid,
            };
            if (ro["buckets"] is JArray buckets)
            {
                foreach (var b in buckets)
                {
                    var bo = (JObject)b;
                    var bFeatureStr = (string)bo["feature"];
                    var bEnchantStr = (string)bo["enchant"];
                    TryParseGuid(bFeatureStr, out var bFeatureGuid);
                    TryParseGuid(bEnchantStr, out var bEnchantGuid);
                    res.Buckets.Add(new BucketDef
                    {
                        Rank = (int)bo["rank"],
                        Max = (int)bo["max"],
                        Ability = (string)bo["ability"],
                        Resource = (string)bo["resource"],
                        Feature = bFeatureStr,
                        FeatureGuid = bFeatureGuid,
                        Enchant = bEnchantStr,
                        EnchantGuid = bEnchantGuid,
                        Path = (string)bo["path"],
                    });
                }
            }
            return res;
        }
    }
}
