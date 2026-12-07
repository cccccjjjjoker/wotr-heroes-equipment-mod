using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Linq;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Enums.Damage;
using Newtonsoft.Json.Linq;

namespace HeroesEquipmentExpansion
{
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
        public string Slot;
        public string IconFile;
        public int Cost;
        public int Stock = 1;
        public BlueprintGuid FeatureGuid;
        public BlueprintGuid EnchantGuid;
        public BlueprintGuid ArmorComponentGuid;
        public readonly List<string> SetTags = new List<string>();
        public readonly List<BlueprintGuid> AbilityGuids = new List<BlueprintGuid>();
        public readonly List<BlueprintGuid> AbilityResourceGuids = new List<BlueprintGuid>();

        public bool HasTag(string tag) => SetTags.Contains(tag);
    }

    internal sealed class SetTierDef
    {
        public int Threshold;
        public string Feature;
        public string Name;
        public BlueprintGuid FeatureGuid;
    }

    internal sealed class SetDef
    {
        public string Id;
        public string Name;
        public int WeaponPoolCap = 1;
        public bool RequireBaseMember = true;
        public readonly HashSet<BlueprintGuid> MemberItemGuids = new HashSet<BlueprintGuid>();
        public readonly HashSet<BlueprintGuid> ExtraMemberGuids = new HashSet<BlueprintGuid>();
        public readonly HashSet<string> MemberSlugs = new HashSet<string>(StringComparer.Ordinal);
        public readonly HashSet<BlueprintGuid> WeaponPoolGuids = new HashSet<BlueprintGuid>();
        public readonly List<SetTierDef> Tiers = new List<SetTierDef>();
    }

    internal sealed class NecroWildcardConfig
    {
        public readonly HashSet<BlueprintGuid> ExpansionWildcardGuids = new HashSet<BlueprintGuid>();
        public readonly HashSet<BlueprintGuid> V1WildcardGuids = new HashSet<BlueprintGuid>();
        public readonly HashSet<BlueprintGuid> V1NecroWeaponGuids = new HashSet<BlueprintGuid>();
        public readonly HashSet<BlueprintGuid> V1NecroStaffGuids = new HashSet<BlueprintGuid>();
        public readonly HashSet<BlueprintGuid> V1NecroSwordGuids = new HashSet<BlueprintGuid>();

        public BlueprintGuid Lich2 = Phase1NecroCatalog.Lich2;
        public BlueprintGuid Lich4 = Phase1NecroCatalog.Lich4;
        public BlueprintGuid Lich6 = Phase1NecroCatalog.Lich6;
        public BlueprintGuid UndeadKing2 = Phase1NecroCatalog.UndeadKing2;
        public BlueprintGuid UndeadKing3 = Phase1NecroCatalog.UndeadKing3;
        public BlueprintGuid UndeadKing4 = Phase1NecroCatalog.UndeadKing4;
        public BlueprintGuid Cursed2 = Phase1NecroCatalog.Cursed2;
        public BlueprintGuid Cursed3 = Phase1NecroCatalog.Cursed3;

        public readonly HashSet<BlueprintGuid> LichBaseItems = new HashSet<BlueprintGuid>(Phase1NecroCatalog.LichBaseItems);
        public readonly HashSet<BlueprintGuid> UndeadKingBaseItems = new HashSet<BlueprintGuid>(Phase1NecroCatalog.UndeadKingBaseItems);
        public readonly HashSet<BlueprintGuid> CursedArmorBaseItems = new HashSet<BlueprintGuid>(Phase1NecroCatalog.CursedArmorBaseItems);
    }

    internal sealed class MechanicDef
    {
        public string Kind;
        public string Slug;
        public string Feature;
        public string Item;
        public string Weapon;
        public string Buff;
        public string Ability;
        public string Resource;
        public string PerCombatRes;
        public BlueprintGuid FeatureGuid;
        public BlueprintGuid ItemGuid;
        public BlueprintGuid WeaponGuid;
        public BlueprintGuid BuffGuid;
        public BlueprintGuid AbilityGuid;
        public BlueprintGuid ResourceGuid;
        public BlueprintGuid PerCombatResGuid;
        public JObject Raw;

        private Dictionary<string, string> _strFields;
        private Dictionary<string, int> _intFields;
        private Dictionary<string, float> _floatFields;
        private Dictionary<string, bool> _boolFields;
        private Dictionary<string, BlueprintGuid> _guidFields;
        private Dictionary<string, HashSet<BlueprintGuid>> _guidSetFields;
        private Dictionary<string, HashSet<string>> _strSetFields;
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
                        if (!int.TryParse(tok.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var iv))
                            break;
                        if (_intFields == null) _intFields = new Dictionary<string, int>(StringComparer.Ordinal);
                        _intFields[key] = iv;
                        if (_floatFields == null) _floatFields = new Dictionary<string, float>(StringComparer.Ordinal);
                        _floatFields[key] = iv;
                        break;
                    case JTokenType.Float:
                        if (!float.TryParse(tok.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var fv)
                            || float.IsNaN(fv) || float.IsInfinity(fv))
                            break;
                        if (_floatFields == null) _floatFields = new Dictionary<string, float>(StringComparer.Ordinal);
                        _floatFields[key] = fv;
                        if ((double)fv >= int.MinValue && (double)fv <= int.MaxValue)
                        {
                            if (_intFields == null) _intFields = new Dictionary<string, int>(StringComparer.Ordinal);
                            _intFields[key] = (int)fv;
                        }
                        break;
                    case JTokenType.Boolean:
                        if (_boolFields == null) _boolFields = new Dictionary<string, bool>(StringComparer.Ordinal);
                        _boolFields[key] = (bool)tok;
                        break;
                    case JTokenType.Array:
                        HashSet<BlueprintGuid> gset = null;
                        HashSet<string> sset = null;
                        foreach (var elem in (JArray)tok)
                        {
                            if (elem.Type != JTokenType.String)
                                continue;
                            var sv = ModData.ReadString(elem);
                            if (string.IsNullOrEmpty(sv))
                                continue;
                            if (sset == null) sset = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                            sset.Add(sv);
                            if (sv.Length >= 32 && ModData.TryParseGuid(sv, out var ag))
                            {
                                if (gset == null) gset = new HashSet<BlueprintGuid>();
                                gset.Add(ag);
                            }
                        }
                        if (gset != null && gset.Count > 0)
                        {
                            if (_guidSetFields == null) _guidSetFields = new Dictionary<string, HashSet<BlueprintGuid>>(StringComparer.Ordinal);
                            _guidSetFields[key] = gset;
                        }
                        if (sset != null && sset.Count > 0)
                        {
                            if (_strSetFields == null) _strSetFields = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
                            _strSetFields[key] = sset;
                        }
                        break;
                }
            }

            var elemStr = Str("element") ?? Str("damage_type");
            if (!string.IsNullOrEmpty(elemStr) && Enum.TryParse<DamageEnergyType>(elemStr, true, out var elemVal))
            {
                HasParsedElement = true;
                ParsedElement = elemVal;
            }
            var schoolStr = Str("school");
            if (!string.IsNullOrEmpty(schoolStr) && Enum.TryParse<SpellSchool>(schoolStr, true, out var schVal))
            {
                HasParsedSchool = true;
                ParsedSchool = schVal;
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

        public HashSet<BlueprintGuid> GuidSetField(string key)
        {
            if (_guidSetFields != null && _guidSetFields.TryGetValue(key, out var set))
                return set;
            return null;
        }

        public HashSet<string> StrSetField(string key)
        {
            if (_strSetFields != null && _strSetFields.TryGetValue(key, out var set))
                return set;
            return null;
        }
    }

    internal sealed class DynamicAbilityDef
    {
        public string Guid;
        public BlueprintGuid ParsedGuid;
        public string Slug;
        public string ClMode = "dyn";
        public int ClValue;
        public int ClBonus;
        public string DcMode = "dyn";
        public int DcValue;
        public int DcBonus;
        public int SpellLevel = -1;
    }

    internal sealed class CodexRodDef
    {
        public string Mode;
        public BlueprintGuid RodAbilityGuid;
        public BlueprintGuid BuffGuid;
        public BlueprintGuid ResourceGuid;
        public int MaxSpellLevel = 10;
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

    /// <summary>
    /// Phase-1 necromancy set constants used for cross-mod wildcard compatibility when both
    /// HeroesEquipmentMod (0.1.14+) and HeroesEquipmentExpansion (0.2.0) are installed.
    /// </summary>
    internal static class Phase1NecroCatalog
    {
        // Phase-1 set bonus feature GUIDs
        public static readonly BlueprintGuid Lich2 = BlueprintGuid.Parse("e03425714a9357ecb40a10fbae467132");
        public static readonly BlueprintGuid Lich4 = BlueprintGuid.Parse("99540a78675a548bbffa58f87f93c24a");
        public static readonly BlueprintGuid Lich6 = BlueprintGuid.Parse("353a15fa8f4b5c6783bf8d90e3729973");
        public static readonly BlueprintGuid UndeadKing2 = BlueprintGuid.Parse("7481182d395a517bb8dcc1ec2a94172c");
        public static readonly BlueprintGuid UndeadKing3 = BlueprintGuid.Parse("f7b68fca8f705503893af89361d1a619");
        public static readonly BlueprintGuid UndeadKing4 = BlueprintGuid.Parse("2732b39fdc035b8cbb1b965b78123cb2");
        public static readonly BlueprintGuid Cursed2 = BlueprintGuid.Parse("af8a0e39dd1a528e80aa9333406f781c");
        public static readonly BlueprintGuid Cursed3 = BlueprintGuid.Parse("a528bdee5ca6568eacde2ef67694f86f");

        // Phase-1 Lich set base pieces (6)
        public static readonly HashSet<BlueprintGuid> LichBaseItems = new HashSet<BlueprintGuid>
        {
            BlueprintGuid.Parse("855720d1b83156918e3f560ed940e69e"), // cloak-of-the-lich
            BlueprintGuid.Parse("6d07a81f1aad57b9baddff682dcd28d7"), // libram-of-last-rites
            BlueprintGuid.Parse("3f64cfa872265d9a806793ed9bd15c74"), // boots-of-the-walking-dead
            BlueprintGuid.Parse("9b7ba629a7f65b4b82198d2c0cd4d3fa"), // hourglass-of-order
            BlueprintGuid.Parse("49c4d02f305955b28de3cfe59a648074"), // necromancers-chasuble
            BlueprintGuid.Parse("ebef14596fff50999ff9fcc6213dedd4"), // ring-of-the-unrepentant
        };

        // Phase-1 Undead King set base pieces (5)
        public static readonly HashSet<BlueprintGuid> UndeadKingBaseItems = new HashSet<BlueprintGuid>
        {
            BlueprintGuid.Parse("8a8c8694ba605b51931099a16db665a8"), // cloak-of-sandro
            BlueprintGuid.Parse("9abd495d54575d2da423ec39613f0770"), // amulet-of-necromancy
            BlueprintGuid.Parse("ca27cdd3e01552f8b9a56b7f520c88d3"), // heart-of-darkness
            BlueprintGuid.Parse("fcef928f79ce5346a78146590dcbf6b0"), // blood-scarf
            BlueprintGuid.Parse("683e61db85a658369cad795c2029727a"), // skull-ring
        };

        // Phase-1 Cursed Armor set base pieces (3)
        public static readonly HashSet<BlueprintGuid> CursedArmorBaseItems = new HashSet<BlueprintGuid>
        {
            BlueprintGuid.Parse("1c783155b67a531f845a165b1b19c41d"), // bone-spaulders
            BlueprintGuid.Parse("d9c2788a8fc4594b80571a63934fb3e4"), // spiders-helm
            BlueprintGuid.Parse("ec15818295fe5149b8826824e39d30b3"), // shadowsteel-armor
        };

        // Phase-1 Necro weapon token pool (5)
        public static readonly HashSet<BlueprintGuid> NecroWeaponItems = new HashSet<BlueprintGuid>
        {
            BlueprintGuid.Parse("9963b70ce3a057a7b8d147e3f2c2ca50"), // netherworld-staff
            BlueprintGuid.Parse("d96dc5f42ebe5d2b9e76c07ed544fc13"), // sandro-staff
            BlueprintGuid.Parse("498aa40e17195aa2bdf2877df9589ff4"), // soulreaver-staff
            BlueprintGuid.Parse("0bcefa933f20511bb4173284cc28aa2a"), // dragonbone-staff
            BlueprintGuid.Parse("65df8a5df9015c2cbaa122e92f899eab"), // souldrinker
        };

        // Phase-1 native wildcards
        public static readonly BlueprintGuid SkullRingGuid = BlueprintGuid.Parse("683e61db85a658369cad795c2029727a");
        public static readonly BlueprintGuid CloakOfDarknessGuid = BlueprintGuid.Parse("2b9ab85e5dbe536b922befde72cffbde");
    }

    internal sealed class ModData
    {
        public string Root;
        public readonly List<string> BlueprintFiles = new List<string>();
        public readonly HashSet<string> ExpectedBlueprintFiles = new HashSet<string>(StringComparer.Ordinal);
        public readonly List<ItemDef> Items = new List<ItemDef>();
        public readonly HashSet<BlueprintGuid> ItemGuidSet = new HashSet<BlueprintGuid>();
        public readonly Dictionary<BlueprintGuid, ItemDef> ItemsByGuid = new Dictionary<BlueprintGuid, ItemDef>();
        public readonly Dictionary<string, ItemDef> ItemsBySlug = new Dictionary<string, ItemDef>(StringComparer.Ordinal);
        public readonly List<SetDef> Sets = new List<SetDef>();
        public readonly NecroWildcardConfig NecroWildcards = new NecroWildcardConfig();
        public readonly List<MechanicDef> Mechanics = new List<MechanicDef>();
        public readonly Dictionary<string, List<MechanicDef>> MechanicsByKind = new Dictionary<string, List<MechanicDef>>(StringComparer.Ordinal);
        public readonly Dictionary<BlueprintGuid, List<MechanicDef>> MechanicsByFeatureGuid = new Dictionary<BlueprintGuid, List<MechanicDef>>();
        public readonly List<DynamicAbilityDef> DynamicAbilities = new List<DynamicAbilityDef>();
        public readonly Dictionary<BlueprintGuid, DynamicAbilityDef> DynamicAbilitiesByGuid = new Dictionary<BlueprintGuid, DynamicAbilityDef>();
        public readonly Dictionary<BlueprintGuid, int> WeaponRangesFeet = new Dictionary<BlueprintGuid, int>();
        public readonly List<CodexRodDef> CodexRods = new List<CodexRodDef>();
        public readonly List<LocEntry> Loc = new List<LocEntry>();
        public readonly List<VendorEntry> Vendors = new List<VendorEntry>();
        public BlueprintGuid CommanderEnduringT1;
        public BlueprintGuid CommanderEnduringT2;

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

        internal static string ReadString(JToken token)
        {
            return token?.Type == JTokenType.String ? token.Value<string>() : null;
        }

        internal static int ReadInt(JToken token, int fallback = 0)
        {
            if (token?.Type != JTokenType.Integer && token?.Type != JTokenType.String)
                return fallback;
            return int.TryParse(token.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                ? value : fallback;
        }

        private static bool ReadBool(JToken token, bool fallback)
        {
            return token?.Type == JTokenType.Boolean ? token.Value<bool>() : fallback;
        }

        private static JToken ReadJson(string path)
        {
            if (!File.Exists(path))
                return null;
            try
            {
                return JToken.Parse(File.ReadAllText(path));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is Newtonsoft.Json.JsonException)
            {
                Main.ModEntry?.Logger?.Warning(Path.GetFileName(path) + ": " + e.Message);
                return null;
            }
        }

        private static string FindIcon(string modPath, string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath))
                return null;
            try
            {
                var root = Path.GetFullPath(modPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                var path = Path.GetFullPath(Path.Combine(root, relativePath));
                return path.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(path) ? path : null;
            }
            catch (Exception e) when (e is ArgumentException || e is NotSupportedException || e is IOException)
            {
                return null;
            }
        }

        public static ModData Load(string modPath)
        {
            var data = new ModData { Root = modPath };

            var bpDir = Path.Combine(modPath, "blueprints");
            if (Directory.Exists(bpDir))
            {
                data.BlueprintFiles.AddRange(Directory.GetFiles(bpDir, "*.jbp")
                    .OrderBy(p => Path.GetFileName(p).Contains("_WeaponType.") ? 0 : 1)
                    .ThenBy(p => p, StringComparer.Ordinal));
            }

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

            // Optional icon manifest mapping (<slug> -> relative path)
            var iconMap = new Dictionary<string, string>(StringComparer.Ordinal);
            var iconManifestPath = Path.Combine(modPath, "data", "icons", "manifest.json");
            if (ReadJson(iconManifestPath) is JObject iconObj)
            {
                if (iconObj["icons"] is JObject iconsDict)
                {
                    foreach (var p in iconsDict.Properties())
                    {
                        var rel = (string)p.Value;
                        if (!string.IsNullOrEmpty(rel))
                            iconMap[p.Name] = rel;
                    }
                }
            }

            var manifestPath = Path.Combine(modPath, "data", "manifest.json");
            if (ReadJson(manifestPath) is JObject manifest)
            {
                ParseManifest(data, manifest, modPath, iconMap);
            }

            var locPath = Path.Combine(modPath, "data", "localization.json");
            if (ReadJson(locPath) is JObject loc)
            {
                if (loc["LocalizedStrings"] is JArray locArr)
                {
                    foreach (var token in locArr)
                    {
                        if (!(token is JObject o))
                            continue;
                        data.Loc.Add(new LocEntry
                        {
                            Key = ReadString(o["Key"]),
                            SimpleName = ReadString(o["SimpleName"]),
                            En = ReadString(o["enGB"]),
                            Zh = ReadString(o["zhCN"]),
                        });
                    }
                }
            }

            var vendorsPath = Path.Combine(modPath, "data", "vendors.json");
            if (ReadJson(vendorsPath) is JArray vendors)
            {
                foreach (var token in vendors)
                {
                    if (!(token is JObject o))
                        continue;
                    var itemId = ReadString(o["item"]);
                    if (!TryParseGuid(itemId, out var parsedItemGuid))
                        continue;
                    data.Vendors.Add(new VendorEntry
                    {
                        Table = ReadString(o["table"]),
                        Item = itemId,
                        ItemGuid = parsedItemGuid,
                        Name = ReadString(o["name"]),
                        Count = ReadInt(o["count"], 1),
                        Cost = ReadInt(o["cost"], 0),
                    });
                }
            }

            return data;
        }

        private static void ParseManifest(ModData data, JObject manifest, string modPath, Dictionary<string, string> iconMap)
        {
            if (manifest["items"] is JArray itemsArr)
            {
                foreach (var token in itemsArr)
                {
                    if (!(token is JObject io))
                        continue;
                    var item = ParseItem(io, modPath, iconMap);
                    if (item.ItemGuid == BlueprintGuid.Empty || !data.ItemGuidSet.Add(item.ItemGuid))
                        continue;
                    data.Items.Add(item);
                    if (item.ItemGuid != BlueprintGuid.Empty)
                    {
                        data.ItemsByGuid[item.ItemGuid] = item;
                    }
                    if (!string.IsNullOrEmpty(item.Slug))
                        data.ItemsBySlug[item.Slug] = item;
                    if (item.HasTag("UniversalNecroWildcard") && item.ItemGuid != BlueprintGuid.Empty)
                        data.NecroWildcards.ExpansionWildcardGuids.Add(item.ItemGuid);
                }
            }

            ParseNecroWildcards(manifest["necro_wildcards"], manifest["v1_sets"], data);

            if (manifest["commander_enduring"] is JObject ceObj)
            {
                TryParseGuid(ReadString(ceObj["t1"]), out data.CommanderEnduringT1);
                TryParseGuid(ReadString(ceObj["t2"]), out data.CommanderEnduringT2);
            }

            // Generic sets: support both JObject (keyed by set id) and JArray
            if (manifest["sets"] is JObject setsObj)
            {
                foreach (var prop in setsObj.Properties())
                {
                    if (prop.Value is JObject so)
                        data.Sets.Add(ParseSet(prop.Name, so, data));
                }
            }
            else if (manifest["sets"] is JArray setsArr)
            {
                foreach (var tok in setsArr)
                {
                    if (tok is JObject so)
                        data.Sets.Add(ParseSet(ReadString(so["id"]) ?? ReadString(so["name"]) ?? "", so, data));
                }
            }

            // Mechanics array
            if (manifest["mechanics"] is JArray mechsArr)
            {
                foreach (var tok in mechsArr)
                {
                    if (!(tok is JObject mo))
                        continue;
                    var featStr = ReadString(mo["feature"]);
                    var itemStr = ReadString(mo["item"]);
                    var weapStr = ReadString(mo["weapon"]);
                    var buffStr = ReadString(mo["buff"]);
                    var abilStr = ReadString(mo["ability"]);
                    var resStr = ReadString(mo["resource"]);
                    var pcResStr = ReadString(mo["per_combat_res"]);

                    TryParseGuid(featStr, out var featGuid);
                    TryParseGuid(itemStr, out var itemGuid);
                    TryParseGuid(weapStr, out var weapGuid);
                    TryParseGuid(buffStr, out var buffGuid);
                    TryParseGuid(abilStr, out var abilGuid);
                    TryParseGuid(resStr, out var resGuid);
                    TryParseGuid(pcResStr, out var pcResGuid);

                    var mdef = new MechanicDef
                    {
                        Kind = ReadString(mo["kind"]) ?? "",
                        Slug = ReadString(mo["slug"]) ?? "",
                        Feature = featStr,
                        Item = itemStr,
                        Weapon = weapStr,
                        Buff = buffStr,
                        Ability = abilStr,
                        Resource = resStr,
                        PerCombatRes = pcResStr,
                        FeatureGuid = featGuid,
                        ItemGuid = itemGuid,
                        WeaponGuid = weapGuid,
                        BuffGuid = buffGuid,
                        AbilityGuid = abilGuid,
                        ResourceGuid = resGuid,
                        PerCombatResGuid = pcResGuid,
                        Raw = mo,
                    };
                    if (string.IsNullOrWhiteSpace(mdef.Kind))
                        continue;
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

            // Dynamic CL/DC abilities
            if (manifest["dynamic_abilities"] is JArray dynArr)
            {
                foreach (var tok in dynArr)
                {
                    if (!(tok is JObject ao))
                        continue;
                    var guidStr = ReadString(ao["guid"]) ?? ReadString(ao["ability"]);
                    if (!TryParseGuid(guidStr, out var parsedGuid))
                        continue;
                    var ddef = new DynamicAbilityDef
                    {
                        Guid = guidStr,
                        ParsedGuid = parsedGuid,
                        Slug = ReadString(ao["slug"]) ?? "",
                        ClMode = ReadString(ao["cl_mode"]) ?? "dyn",
                        ClValue = ReadInt(ao["cl_value"], 0),
                        ClBonus = ReadInt(ao["cl_bonus"], 0),
                        DcMode = ReadString(ao["dc_mode"]) ?? "dyn",
                        DcValue = ReadInt(ao["dc_value"], 0),
                        DcBonus = ReadInt(ao["dc_bonus"], 0),
                        SpellLevel = ReadInt(ao["spell_level"], -1),
                    };
                    data.DynamicAbilities.Add(ddef);
                    if (parsedGuid != BlueprintGuid.Empty)
                        data.DynamicAbilitiesByGuid[parsedGuid] = ddef;
                }
            }

            // Custom weapon ranges (e.g., Unicorn Horn Bow 100ft)
            if (manifest["weapon_ranges"] is JArray wrArr)
            {
                foreach (var tok in wrArr)
                {
                    if (!(tok is JObject wo))
                        continue;
                    var gStr = ReadString(wo["weapon"]) ?? ReadString(wo["guid"]);
                    if (TryParseGuid(gStr, out var wg))
                    {
                        int feet = ReadInt(wo["range_feet"], ReadInt(wo["range"]));
                        if (feet > 0)
                            data.WeaponRangesFeet[wg] = feet;
                    }
                }
            }
            else if (manifest["weapon_ranges"] is JObject wrObj)
            {
                foreach (var prop in wrObj.Properties())
                {
                    int feet = ReadInt(prop.Value);
                    if (feet <= 0)
                        continue;
                    if (TryParseGuid(prop.Name, out var wg))
                        data.WeaponRangesFeet[wg] = feet;
                    else if (data.ItemsBySlug.TryGetValue(prop.Name, out var bySlug))
                        data.WeaponRangesFeet[bySlug.ItemGuid] = feet;
                }
            }
            // Also inspect mechanics for weapon_range entries
            if (data.MechanicsByKind.TryGetValue("weapon_range", out var wrMechs))
            {
                for (int i = 0; i < wrMechs.Count; i++)
                {
                    var wm = wrMechs[i];
                    var wg = wm.WeaponGuid != BlueprintGuid.Empty ? wm.WeaponGuid : wm.ItemGuid;
                    int feet = wm.Int("range_feet", wm.Int("range", 0));
                    if (wg != BlueprintGuid.Empty && feet > 0)
                        data.WeaponRangesFeet[wg] = feet;
                }
            }
            // Fallback for unicorn-horn-bow 100ft range if present in items
            if (data.ItemsBySlug.TryGetValue("unicorn-horn-bow", out var bowItem)
                && bowItem.ItemGuid != BlueprintGuid.Empty
                && !data.WeaponRangesFeet.ContainsKey(bowItem.ItemGuid))
            {
                data.WeaponRangesFeet[bowItem.ItemGuid] = 100;
            }

            // Codex metamagic rods
            if (manifest["codex_rods"] is JArray rodArr)
            {
                foreach (var tok in rodArr)
                {
                    if (!(tok is JObject ro))
                        continue;
                    TryParseGuid(ReadString(ro["rod_ability"]) ?? ReadString(ro["ability"]), out var rodG);
                    TryParseGuid(ReadString(ro["buff"]), out var buffG);
                    TryParseGuid(ReadString(ro["resource"]), out var resG);
                    if (rodG == BlueprintGuid.Empty)
                        continue;
                    data.CodexRods.Add(new CodexRodDef
                    {
                        Mode = ReadString(ro["mode"]) ?? "generic",
                        RodAbilityGuid = rodG,
                        BuffGuid = buffG,
                        ResourceGuid = resG,
                        MaxSpellLevel = ReadInt(ro["max_spell_level"], 10),
                    });
                }
            }
        }

        private static void ParseNecroWildcards(JToken token, JToken topLevelV1Sets, ModData data)
        {
            var cfg = data.NecroWildcards;
            foreach (var w in Phase1NecroCatalog.NecroWeaponItems)
                cfg.V1NecroWeaponGuids.Add(w);
            cfg.V1WildcardGuids.Add(Phase1NecroCatalog.SkullRingGuid);
            cfg.V1WildcardGuids.Add(Phase1NecroCatalog.CloakOfDarknessGuid);

            JObject v1Sets = null;
            if (token is JObject nwObj)
            {
                AddGuidList(nwObj["expansion_wildcard_guids"], cfg.ExpansionWildcardGuids, data);
                AddGuidList(nwObj["v1_wildcard_guids"], cfg.V1WildcardGuids, data);
                AddGuidList(nwObj["v1_necro_weapon_guids"], cfg.V1NecroWeaponGuids, data);
                AddGuidList(nwObj["v1_necro_staff_guids"], cfg.V1NecroStaffGuids, data);
                AddGuidList(nwObj["v1_necro_sword_guids"], cfg.V1NecroSwordGuids, data);
                v1Sets = nwObj["v1_sets"] as JObject;
            }
            else if (token is JArray nwArr)
            {
                AddGuidList(nwArr, cfg.ExpansionWildcardGuids, data);
            }

            if (v1Sets == null)
                v1Sets = topLevelV1Sets as JObject;

            if (v1Sets != null)
            {
                if (v1Sets["lich"] is JObject lo)
                {
                    if (TryParseGuid(ReadString(lo["f2"]), out var g2)) cfg.Lich2 = g2;
                    if (TryParseGuid(ReadString(lo["f4"]), out var g4)) cfg.Lich4 = g4;
                    if (TryParseGuid(ReadString(lo["f6"]), out var g6)) cfg.Lich6 = g6;
                    AddGuidList(lo["member_guids"], cfg.LichBaseItems, data);
                }
                if (v1Sets["undead_king"] is JObject uo)
                {
                    if (TryParseGuid(ReadString(uo["f2"]), out var g2)) cfg.UndeadKing2 = g2;
                    if (TryParseGuid(ReadString(uo["f3"]), out var g3)) cfg.UndeadKing3 = g3;
                    if (TryParseGuid(ReadString(uo["f4"]), out var g4)) cfg.UndeadKing4 = g4;
                    AddGuidList(uo["member_guids"], cfg.UndeadKingBaseItems, data);
                }
                if (v1Sets["cursed_armor"] is JObject co)
                {
                    if (TryParseGuid(ReadString(co["f2"]), out var g2)) cfg.Cursed2 = g2;
                    if (TryParseGuid(ReadString(co["f3"]), out var g3)) cfg.Cursed3 = g3;
                    AddGuidList(co["member_guids"], cfg.CursedArmorBaseItems, data);
                }
            }
        }

        private static ItemDef ParseItem(JObject o, string modPath, Dictionary<string, string> iconMap)
        {
            var guidStr = ReadString(o["guid"]);
            TryParseGuid(guidStr, out var parsedItemGuid);
            var staticObj = o["static"] as JObject;
            TryParseGuid(ReadString(o["feature"]) ?? ReadString(staticObj?["feature"]), out var featGuid);
            TryParseGuid(ReadString(o["enchant"]) ?? ReadString(staticObj?["enchant"]), out var enchGuid);
            TryParseGuid(ReadString(o["armor_component"]) ?? ReadString(staticObj?["armor_component"]), out var armorCompGuid);

            var slug = ReadString(o["slug"]) ?? "";
            string iconFile = null;
            if (!string.IsNullOrEmpty(slug))
            {
                if (iconMap.TryGetValue(slug, out var relPath))
                {
                    iconFile = FindIcon(modPath, relPath);
                }
                if (iconFile == null)
                {
                    iconFile = FindIcon(modPath, Path.Combine("data", "icons", slug + ".png"));
                }
            }

            var item = new ItemDef
            {
                Slug = slug,
                Name = ReadString(o["name"]) ?? slug,
                Guid = guidStr,
                ItemGuid = parsedItemGuid,
                Cn = ReadString(o["cn"]),
                En = ReadString(o["en"]),
                Shop = ReadString(o["shop"]),
                Kind = ReadString(o["kind"]),
                Slot = ReadString(o["slot"]),
                IconFile = iconFile,
                Cost = ReadInt(o["cost"], 0),
                Stock = ReadInt(o["stock"], 1),
                FeatureGuid = featGuid,
                EnchantGuid = enchGuid,
                ArmorComponentGuid = armorCompGuid,
            };

            if (o["set_tags"] is JArray stArr)
            {
                foreach (var st in stArr)
                {
                    var s = ReadString(st);
                    if (!string.IsNullOrEmpty(s))
                        item.SetTags.Add(s);
                }
            }
            if (staticObj?["abilities"] is JArray abArr)
            {
                foreach (var a in abArr)
                    if (TryParseGuid(ReadString(a), out var ag)) item.AbilityGuids.Add(ag);
            }
            if (staticObj?["ability_resources"] is JArray arArr)
            {
                foreach (var r in arArr)
                    if (TryParseGuid(ReadString(r), out var rg)) item.AbilityResourceGuids.Add(rg);
            }
            return item;
        }

        private static SetDef ParseSet(string id, JObject so, ModData data)
        {
            var set = new SetDef
            {
                Id = id,
                Name = ReadString(so["cn"]) ?? ReadString(so["en"]) ?? ReadString(so["name"]) ?? id,
                WeaponPoolCap = ReadInt(so["weapon_pool_cap"], ReadInt(so["resonance_cap"], 1)),
                RequireBaseMember = ReadBool(so["require_base_member"], true),
            };

            // Members: support members / member_slugs / member_guids / item_guids
            AddSetMembers(so["members"], set, data);
            AddSetMembers(so["member_slugs"], set, data);
            AddSetMembers(so["member_guids"], set, data);
            AddSetMembers(so["item_guids"], set, data);
            AddGuidList(so["extra_member_guids"], set.ExtraMemberGuids, data);

            // Also include any item tagged with this set id
            if (!string.IsNullOrEmpty(id))
            {
                for (int i = 0; i < data.Items.Count; i++)
                {
                    var it = data.Items[i];
                    if (it.HasTag(id) && it.ItemGuid != BlueprintGuid.Empty)
                    {
                        set.MemberItemGuids.Add(it.ItemGuid);
                        if (!string.IsNullOrEmpty(it.Slug))
                            set.MemberSlugs.Add(it.Slug);
                    }
                }
            }

            // Resonance / weapon pool GUIDs (cross-mod Phase-1 weapons/items)
            AddGuidList(so["weapon_pool_guids"], set.WeaponPoolGuids, data);
            AddGuidList(so["resonance_guids"], set.WeaponPoolGuids, data);
            AddGuidList(so["resonance_items"], set.WeaponPoolGuids, data);
            AddGuidList(so["phase1_resonance_guids"], set.WeaponPoolGuids, data);

            // Tiers: support tiers object ({"2": guid}), tiers array ([{"count":2,"feature":guid}]), or f2/f4/f6 keys
            if (so["tiers"] is JObject tierObj)
            {
                foreach (var tp in tierObj.Properties())
                {
                    if (int.TryParse(tp.Name, out int th) && th > 0 && TryParseGuid(ReadString(tp.Value), out var fg))
                        set.Tiers.Add(new SetTierDef { Threshold = th, Feature = ReadString(tp.Value), FeatureGuid = fg });
                }
            }
            else if (so["tiers"] is JArray tierArr)
            {
                foreach (var tt in tierArr)
                {
                    if (!(tt is JObject tto))
                        continue;
                    int th = ReadInt(tto["count"], ReadInt(tto["threshold"]));
                    var fStr = ReadString(tto["feature"]) ?? ReadString(tto["guid"]);
                    if (th > 0 && TryParseGuid(fStr, out var fg))
                        set.Tiers.Add(new SetTierDef { Threshold = th, Feature = fStr, Name = ReadString(tto["name"]), FeatureGuid = fg });
                }
            }
            else
            {
                foreach (var prop in so.Properties())
                {
                    if (prop.Name.Length >= 2 && (prop.Name[0] == 'f' || prop.Name[0] == 'F')
                        && int.TryParse(prop.Name.Substring(1), out int th) && th > 0
                        && TryParseGuid(ReadString(prop.Value), out var fg))
                    {
                        set.Tiers.Add(new SetTierDef { Threshold = th, Feature = ReadString(prop.Value), FeatureGuid = fg });
                    }
                }
            }

            set.Tiers.Sort((a, b) => a.Threshold.CompareTo(b.Threshold));
            return set;
        }

        private static void AddSetMembers(JToken token, SetDef set, ModData data)
        {
            if (!(token is JArray arr))
                return;
            foreach (var elem in arr)
            {
                if (elem.Type == JTokenType.String)
                {
                    var s = ReadString(elem);
                    if (TryParseGuid(s, out var g))
                        set.MemberItemGuids.Add(g);
                    else if (!string.IsNullOrEmpty(s))
                    {
                        set.MemberSlugs.Add(s);
                        if (data.ItemsBySlug.TryGetValue(s, out var it) && it.ItemGuid != BlueprintGuid.Empty)
                            set.MemberItemGuids.Add(it.ItemGuid);
                    }
                }
                else if (elem is JObject eo)
                {
                    var gStr = ReadString(eo["guid"]) ?? ReadString(eo["item"]);
                    if (TryParseGuid(gStr, out var g))
                        set.MemberItemGuids.Add(g);
                    var slug = ReadString(eo["slug"]);
                    if (!string.IsNullOrEmpty(slug))
                    {
                        set.MemberSlugs.Add(slug);
                        if (data.ItemsBySlug.TryGetValue(slug, out var it) && it.ItemGuid != BlueprintGuid.Empty)
                            set.MemberItemGuids.Add(it.ItemGuid);
                    }
                }
            }
        }

        private static void AddGuidList(JToken token, HashSet<BlueprintGuid> target, ModData data)
        {
            if (!(token is JArray arr))
                return;
            foreach (var elem in arr)
            {
                if (elem.Type == JTokenType.String)
                {
                    var s = ReadString(elem);
                    if (TryParseGuid(s, out var g))
                        target.Add(g);
                    else if (!string.IsNullOrEmpty(s) && data.ItemsBySlug.TryGetValue(s, out var it) && it.ItemGuid != BlueprintGuid.Empty)
                        target.Add(it.ItemGuid);
                }
                else if (elem is JObject eo)
                {
                    var gStr = ReadString(eo["guid"]) ?? ReadString(eo["item"]);
                    if (TryParseGuid(gStr, out var g))
                        target.Add(g);
                }
            }
        }
    }
}
