using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Kingmaker.Blueprints;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityModManagerNet;

namespace HeroesEquipmentExpansion;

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
        if (!string.IsNullOrEmpty(value) && Guid.TryParse(value, out var result))
        {
            guid = new BlueprintGuid(result);
            return guid != BlueprintGuid.Empty;
        }
        guid = BlueprintGuid.Empty;
        return false;
    }

    internal static string ReadString(JToken token)
    {
        if (token == null || token.Type != JTokenType.String)
        {
            return null;
        }
        return token.Value<string>();
    }

    internal static int ReadInt(JToken token, int fallback = 0)
    {
        if ((token == null || token.Type != JTokenType.Integer) && (token == null || token.Type != JTokenType.String))
        {
            return fallback;
        }
        if (!int.TryParse(token.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
        {
            return fallback;
        }
        return result;
    }

    private static bool ReadBool(JToken token, bool fallback)
    {
        if (token == null || token.Type != JTokenType.Boolean)
        {
            return fallback;
        }
        return token.Value<bool>();
    }

    private static JToken ReadJson(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }
        try
        {
            return JToken.Parse(File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException)
        {
            ModEntry modEntry = Main.ModEntry;
            if (modEntry != null)
            {
                ModLogger logger = modEntry.Logger;
                if (logger != null)
                {
                    logger.Warning(Path.GetFileName(path) + ": " + ex.Message);
                }
            }
            return null;
        }
    }

    private static string FindIcon(string modPath, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath))
        {
            return null;
        }
        try
        {
            string text = Path.GetFullPath(modPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string fullPath = Path.GetFullPath(Path.Combine(text, relativePath));
            return (fullPath.StartsWith(text, StringComparison.OrdinalIgnoreCase) && File.Exists(fullPath)) ? fullPath : null;
        }
        catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is IOException)
        {
            return null;
        }
    }

    public static ModData Load(string modPath)
    {
        ModData modData = new ModData
        {
            Root = modPath
        };
        string path = Path.Combine(modPath, "blueprints");
        if (Directory.Exists(path))
        {
            modData.BlueprintFiles.AddRange((from p in Directory.GetFiles(path, "*.jbp")
                                             orderby (!Path.GetFileName(p).Contains("_WeaponType.")) ? 1 : 0
                                             select p).ThenBy((string p) => p, StringComparer.Ordinal));
        }
        string path2 = Path.Combine(modPath, "data", "blueprints.lst");
        if (File.Exists(path2))
        {
            string[] array = File.ReadAllLines(path2);
            for (int i = 0; i < array.Length; i++)
            {
                string text = array[i].Trim();
                if (!string.IsNullOrEmpty(text))
                {
                    modData.ExpectedBlueprintFiles.Add(text);
                }
            }
        }
        Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.Ordinal);
        if (ReadJson(Path.Combine(modPath, "data", "icons", "manifest.json")) is JObject jObject && jObject["icons"] is JObject jObject2)
        {
            foreach (JProperty item in jObject2.Properties())
            {
                string value = (string)item.Value;
                if (!string.IsNullOrEmpty(value))
                {
                    dictionary[item.Name] = value;
                }
            }
        }
        if (ReadJson(Path.Combine(modPath, "data", "manifest.json")) is JObject manifest)
        {
            ParseManifest(modData, manifest, modPath, dictionary);
        }
        if (ReadJson(Path.Combine(modPath, "data", "localization.json")) is JObject jObject3 && jObject3["LocalizedStrings"] is JArray jArray)
        {
            foreach (JToken item2 in jArray)
            {
                if (item2 is JObject jObject4)
                {
                    modData.Loc.Add(new LocEntry
                    {
                        Key = ReadString(jObject4["Key"]),
                        SimpleName = ReadString(jObject4["SimpleName"]),
                        En = ReadString(jObject4["enGB"]),
                        Zh = ReadString(jObject4["zhCN"])
                    });
                }
            }
        }
        if (ReadJson(Path.Combine(modPath, "data", "vendors.json")) is JArray jArray2)
        {
            foreach (JToken item3 in jArray2)
            {
                if (item3 is JObject jObject5)
                {
                    string text2 = ReadString(jObject5["item"]);
                    if (TryParseGuid(text2, out var guid))
                    {
                        modData.Vendors.Add(new VendorEntry
                        {
                            Table = ReadString(jObject5["table"]),
                            Item = text2,
                            ItemGuid = guid,
                            Name = ReadString(jObject5["name"]),
                            Count = ReadInt(jObject5["count"], 1),
                            Cost = ReadInt(jObject5["cost"])
                        });
                    }
                }
            }
        }
        return modData;
    }

    private static void ParseManifest(ModData data, JObject manifest, string modPath, Dictionary<string, string> iconMap)
    {
        if (manifest["items"] is JArray jArray)
        {
            foreach (JToken item in jArray)
            {
                if (!(item is JObject o))
                {
                    continue;
                }
                ItemDef itemDef = ParseItem(o, modPath, iconMap);
                if (!(itemDef.ItemGuid == BlueprintGuid.Empty) && data.ItemGuidSet.Add(itemDef.ItemGuid))
                {
                    data.Items.Add(itemDef);
                    if (itemDef.ItemGuid != BlueprintGuid.Empty)
                    {
                        data.ItemsByGuid[itemDef.ItemGuid] = itemDef;
                    }
                    if (!string.IsNullOrEmpty(itemDef.Slug))
                    {
                        data.ItemsBySlug[itemDef.Slug] = itemDef;
                    }
                    if (itemDef.HasTag("UniversalNecroWildcard") && itemDef.ItemGuid != BlueprintGuid.Empty)
                    {
                        data.NecroWildcards.ExpansionWildcardGuids.Add(itemDef.ItemGuid);
                    }
                }
            }
        }
        ParseNecroWildcards(manifest["necro_wildcards"], manifest["v1_sets"], data);
        if (manifest["commander_enduring"] is JObject jObject)
        {
            TryParseGuid(ReadString(jObject["t1"]), out data.CommanderEnduringT1);
            TryParseGuid(ReadString(jObject["t2"]), out data.CommanderEnduringT2);
        }
        if (manifest["sets"] is JObject jObject2)
        {
            foreach (JProperty item2 in jObject2.Properties())
            {
                if (item2.Value is JObject so)
                {
                    data.Sets.Add(ParseSet(item2.Name, so, data));
                }
            }
        }
        else if (manifest["sets"] is JArray jArray2)
        {
            foreach (JToken item3 in jArray2)
            {
                if (item3 is JObject jObject3)
                {
                    data.Sets.Add(ParseSet(ReadString(jObject3["id"]) ?? ReadString(jObject3["name"]) ?? "", jObject3, data));
                }
            }
        }
        if (manifest["mechanics"] is JArray jArray3)
        {
            foreach (JToken item4 in jArray3)
            {
                if (!(item4 is JObject jObject4))
                {
                    continue;
                }
                string text = ReadString(jObject4["feature"]);
                string text2 = ReadString(jObject4["item"]);
                string text3 = ReadString(jObject4["weapon"]);
                string text4 = ReadString(jObject4["buff"]);
                string text5 = ReadString(jObject4["ability"]);
                string text6 = ReadString(jObject4["resource"]);
                string text7 = ReadString(jObject4["per_combat_res"]);
                TryParseGuid(text, out var guid);
                TryParseGuid(text2, out var guid2);
                TryParseGuid(text3, out var guid3);
                TryParseGuid(text4, out var guid4);
                TryParseGuid(text5, out var guid5);
                TryParseGuid(text6, out var guid6);
                TryParseGuid(text7, out var guid7);
                MechanicDef mechanicDef = new MechanicDef
                {
                    Kind = (ReadString(jObject4["kind"]) ?? ""),
                    Slug = (ReadString(jObject4["slug"]) ?? ""),
                    Feature = text,
                    Item = text2,
                    Weapon = text3,
                    Buff = text4,
                    Ability = text5,
                    Resource = text6,
                    PerCombatRes = text7,
                    FeatureGuid = guid,
                    ItemGuid = guid2,
                    WeaponGuid = guid3,
                    BuffGuid = guid4,
                    AbilityGuid = guid5,
                    ResourceGuid = guid6,
                    PerCombatResGuid = guid7,
                    Raw = jObject4
                };
                if (string.IsNullOrWhiteSpace(mechanicDef.Kind))
                {
                    continue;
                }
                mechanicDef.Preparse();
                data.Mechanics.Add(mechanicDef);
                if (!data.MechanicsByKind.TryGetValue(mechanicDef.Kind, out var value))
                {
                    value = (data.MechanicsByKind[mechanicDef.Kind] = new List<MechanicDef>());
                }
                value.Add(mechanicDef);
                if (guid != BlueprintGuid.Empty)
                {
                    if (!data.MechanicsByFeatureGuid.TryGetValue(guid, out var value2))
                    {
                        value2 = (data.MechanicsByFeatureGuid[guid] = new List<MechanicDef>());
                    }
                    value2.Add(mechanicDef);
                }
            }
        }
        if (manifest["dynamic_abilities"] is JArray jArray4)
        {
            foreach (JToken item5 in jArray4)
            {
                if (!(item5 is JObject jObject5))
                {
                    continue;
                }
                string text8 = ReadString(jObject5["guid"]) ?? ReadString(jObject5["ability"]);
                if (TryParseGuid(text8, out var guid8))
                {
                    DynamicAbilityDef dynamicAbilityDef = new DynamicAbilityDef
                    {
                        Guid = text8,
                        ParsedGuid = guid8,
                        Slug = (ReadString(jObject5["slug"]) ?? ""),
                        ClMode = (ReadString(jObject5["cl_mode"]) ?? "dyn"),
                        ClValue = ReadInt(jObject5["cl_value"]),
                        ClBonus = ReadInt(jObject5["cl_bonus"]),
                        DcMode = (ReadString(jObject5["dc_mode"]) ?? "dyn"),
                        DcValue = ReadInt(jObject5["dc_value"]),
                        DcBonus = ReadInt(jObject5["dc_bonus"]),
                        SpellLevel = ReadInt(jObject5["spell_level"], -1)
                    };
                    data.DynamicAbilities.Add(dynamicAbilityDef);
                    if (guid8 != BlueprintGuid.Empty)
                    {
                        data.DynamicAbilitiesByGuid[guid8] = dynamicAbilityDef;
                    }
                }
            }
        }
        if (manifest["weapon_ranges"] is JArray jArray5)
        {
            foreach (JToken item6 in jArray5)
            {
                if (item6 is JObject jObject6 && TryParseGuid(ReadString(jObject6["weapon"]) ?? ReadString(jObject6["guid"]), out var guid9))
                {
                    int num = ReadInt(jObject6["range_feet"], ReadInt(jObject6["range"]));
                    if (num > 0)
                    {
                        data.WeaponRangesFeet[guid9] = num;
                    }
                }
            }
        }
        else if (manifest["weapon_ranges"] is JObject jObject7)
        {
            foreach (JProperty item7 in jObject7.Properties())
            {
                int num2 = ReadInt(item7.Value);
                if (num2 > 0)
                {
                    ItemDef value3;
                    if (TryParseGuid(item7.Name, out var guid10))
                    {
                        data.WeaponRangesFeet[guid10] = num2;
                    }
                    else if (data.ItemsBySlug.TryGetValue(item7.Name, out value3))
                    {
                        data.WeaponRangesFeet[value3.ItemGuid] = num2;
                    }
                }
            }
        }
        if (data.MechanicsByKind.TryGetValue("weapon_range", out var value4))
        {
            for (int i = 0; i < value4.Count; i++)
            {
                MechanicDef mechanicDef2 = value4[i];
                BlueprintGuid blueprintGuid = ((mechanicDef2.WeaponGuid != BlueprintGuid.Empty) ? mechanicDef2.WeaponGuid : mechanicDef2.ItemGuid);
                int num3 = mechanicDef2.Int("range_feet", mechanicDef2.Int("range"));
                if (blueprintGuid != BlueprintGuid.Empty && num3 > 0)
                {
                    data.WeaponRangesFeet[blueprintGuid] = num3;
                }
            }
        }
        if (data.ItemsBySlug.TryGetValue("unicorn-horn-bow", out var value5) && value5.ItemGuid != BlueprintGuid.Empty && !data.WeaponRangesFeet.ContainsKey(value5.ItemGuid))
        {
            data.WeaponRangesFeet[value5.ItemGuid] = 100;
        }
        if (!(manifest["codex_rods"] is JArray jArray6))
        {
            return;
        }
        foreach (JToken item8 in jArray6)
        {
            if (item8 is JObject jObject8)
            {
                TryParseGuid(ReadString(jObject8["rod_ability"]) ?? ReadString(jObject8["ability"]), out var guid11);
                TryParseGuid(ReadString(jObject8["buff"]), out var guid12);
                TryParseGuid(ReadString(jObject8["resource"]), out var guid13);
                if (!(guid11 == BlueprintGuid.Empty))
                {
                    data.CodexRods.Add(new CodexRodDef
                    {
                        Mode = (ReadString(jObject8["mode"]) ?? "generic"),
                        RodAbilityGuid = guid11,
                        BuffGuid = guid12,
                        ResourceGuid = guid13,
                        MaxSpellLevel = ReadInt(jObject8["max_spell_level"], 10)
                    });
                }
            }
        }
    }

    private static void ParseNecroWildcards(JToken token, JToken topLevelV1Sets, ModData data)
    {
        NecroWildcardConfig necroWildcards = data.NecroWildcards;
        foreach (BlueprintGuid necroWeaponItem in Phase1NecroCatalog.NecroWeaponItems)
        {
            necroWildcards.V1NecroWeaponGuids.Add(necroWeaponItem);
        }
        necroWildcards.V1WildcardGuids.Add(Phase1NecroCatalog.SkullRingGuid);
        necroWildcards.V1WildcardGuids.Add(Phase1NecroCatalog.CloakOfDarknessGuid);
        JObject jObject = null;
        if (token is JObject jObject2)
        {
            AddGuidList(jObject2["expansion_wildcard_guids"], necroWildcards.ExpansionWildcardGuids, data);
            AddGuidList(jObject2["v1_wildcard_guids"], necroWildcards.V1WildcardGuids, data);
            AddGuidList(jObject2["v1_necro_weapon_guids"], necroWildcards.V1NecroWeaponGuids, data);
            AddGuidList(jObject2["v1_necro_staff_guids"], necroWildcards.V1NecroStaffGuids, data);
            AddGuidList(jObject2["v1_necro_sword_guids"], necroWildcards.V1NecroSwordGuids, data);
            jObject = jObject2["v1_sets"] as JObject;
        }
        else if (token is JArray token2)
        {
            AddGuidList(token2, necroWildcards.ExpansionWildcardGuids, data);
        }
        if (jObject == null)
        {
            jObject = topLevelV1Sets as JObject;
        }
        if (jObject == null)
        {
            return;
        }
        if (jObject["lich"] is JObject jObject3)
        {
            if (TryParseGuid(ReadString(jObject3["f2"]), out var guid))
            {
                necroWildcards.Lich2 = guid;
            }
            if (TryParseGuid(ReadString(jObject3["f4"]), out var guid2))
            {
                necroWildcards.Lich4 = guid2;
            }
            if (TryParseGuid(ReadString(jObject3["f6"]), out var guid3))
            {
                necroWildcards.Lich6 = guid3;
            }
            AddGuidList(jObject3["member_guids"], necroWildcards.LichBaseItems, data);
        }
        if (jObject["undead_king"] is JObject jObject4)
        {
            if (TryParseGuid(ReadString(jObject4["f2"]), out var guid4))
            {
                necroWildcards.UndeadKing2 = guid4;
            }
            if (TryParseGuid(ReadString(jObject4["f3"]), out var guid5))
            {
                necroWildcards.UndeadKing3 = guid5;
            }
            if (TryParseGuid(ReadString(jObject4["f4"]), out var guid6))
            {
                necroWildcards.UndeadKing4 = guid6;
            }
            AddGuidList(jObject4["member_guids"], necroWildcards.UndeadKingBaseItems, data);
        }
        if (jObject["cursed_armor"] is JObject jObject5)
        {
            if (TryParseGuid(ReadString(jObject5["f2"]), out var guid7))
            {
                necroWildcards.Cursed2 = guid7;
            }
            if (TryParseGuid(ReadString(jObject5["f3"]), out var guid8))
            {
                necroWildcards.Cursed3 = guid8;
            }
            AddGuidList(jObject5["member_guids"], necroWildcards.CursedArmorBaseItems, data);
        }
    }

    private static ItemDef ParseItem(JObject o, string modPath, Dictionary<string, string> iconMap)
    {
        string text = ReadString(o["guid"]);
        TryParseGuid(text, out var guid);
        JObject jObject = o["static"] as JObject;
        TryParseGuid(ReadString(o["feature"]) ?? ReadString(jObject?["feature"]), out var guid2);
        TryParseGuid(ReadString(o["enchant"]) ?? ReadString(jObject?["enchant"]), out var guid3);
        TryParseGuid(ReadString(o["armor_component"]) ?? ReadString(jObject?["armor_component"]), out var guid4);
        string text2 = ReadString(o["slug"]) ?? "";
        string text3 = null;
        if (!string.IsNullOrEmpty(text2))
        {
            if (iconMap.TryGetValue(text2, out var value))
            {
                text3 = FindIcon(modPath, value);
            }
            if (text3 == null)
            {
                text3 = FindIcon(modPath, Path.Combine("data", "icons", text2 + ".png"));
            }
        }
        ItemDef itemDef = new ItemDef
        {
            Slug = text2,
            Name = (ReadString(o["name"]) ?? text2),
            Guid = text,
            ItemGuid = guid,
            Cn = ReadString(o["cn"]),
            En = ReadString(o["en"]),
            Shop = ReadString(o["shop"]),
            Kind = ReadString(o["kind"]),
            Slot = ReadString(o["slot"]),
            IconFile = text3,
            Cost = ReadInt(o["cost"]),
            Stock = ReadInt(o["stock"], 1),
            FeatureGuid = guid2,
            EnchantGuid = guid3,
            ArmorComponentGuid = guid4
        };
        if (o["set_tags"] is JArray jArray)
        {
            foreach (JToken item in jArray)
            {
                string text4 = ReadString(item);
                if (!string.IsNullOrEmpty(text4))
                {
                    itemDef.SetTags.Add(text4);
                }
            }
        }
        if (jObject?["abilities"] is JArray jArray2)
        {
            foreach (JToken item2 in jArray2)
            {
                if (TryParseGuid(ReadString(item2), out var guid5))
                {
                    itemDef.AbilityGuids.Add(guid5);
                }
            }
        }
        if (jObject?["ability_resources"] is JArray jArray3)
        {
            foreach (JToken item3 in jArray3)
            {
                if (TryParseGuid(ReadString(item3), out var guid6))
                {
                    itemDef.AbilityResourceGuids.Add(guid6);
                }
            }
        }
        return itemDef;
    }

    private static SetDef ParseSet(string id, JObject so, ModData data)
    {
        SetDef setDef = new SetDef
        {
            Id = id,
            Name = (ReadString(so["cn"]) ?? ReadString(so["en"]) ?? ReadString(so["name"]) ?? id),
            WeaponPoolCap = ReadInt(so["weapon_pool_cap"], ReadInt(so["resonance_cap"], 1)),
            RequireBaseMember = ReadBool(so["require_base_member"], fallback: true)
        };
        AddSetMembers(so["members"], setDef, data);
        AddSetMembers(so["member_slugs"], setDef, data);
        AddSetMembers(so["member_guids"], setDef, data);
        AddSetMembers(so["item_guids"], setDef, data);
        AddGuidList(so["extra_member_guids"], setDef.ExtraMemberGuids, data);
        if (!string.IsNullOrEmpty(id))
        {
            for (int i = 0; i < data.Items.Count; i++)
            {
                ItemDef itemDef = data.Items[i];
                if (itemDef.HasTag(id) && itemDef.ItemGuid != BlueprintGuid.Empty)
                {
                    setDef.MemberItemGuids.Add(itemDef.ItemGuid);
                    if (!string.IsNullOrEmpty(itemDef.Slug))
                    {
                        setDef.MemberSlugs.Add(itemDef.Slug);
                    }
                }
            }
        }
        AddGuidList(so["weapon_pool_guids"], setDef.WeaponPoolGuids, data);
        AddGuidList(so["resonance_guids"], setDef.WeaponPoolGuids, data);
        AddGuidList(so["resonance_items"], setDef.WeaponPoolGuids, data);
        AddGuidList(so["phase1_resonance_guids"], setDef.WeaponPoolGuids, data);
        if (so["tiers"] is JObject jObject)
        {
            foreach (JProperty item in jObject.Properties())
            {
                if (int.TryParse(item.Name, out var result) && result > 0 && TryParseGuid(ReadString(item.Value), out var guid))
                {
                    setDef.Tiers.Add(new SetTierDef
                    {
                        Threshold = result,
                        Feature = ReadString(item.Value),
                        FeatureGuid = guid
                    });
                }
            }
        }
        else if (so["tiers"] is JArray jArray)
        {
            foreach (JToken item2 in jArray)
            {
                if (item2 is JObject jObject2)
                {
                    int num = ReadInt(jObject2["count"], ReadInt(jObject2["threshold"]));
                    string text = ReadString(jObject2["feature"]) ?? ReadString(jObject2["guid"]);
                    if (num > 0 && TryParseGuid(text, out var guid2))
                    {
                        setDef.Tiers.Add(new SetTierDef
                        {
                            Threshold = num,
                            Feature = text,
                            Name = ReadString(jObject2["name"]),
                            FeatureGuid = guid2
                        });
                    }
                }
            }
        }
        else
        {
            foreach (JProperty item3 in so.Properties())
            {
                if (item3.Name.Length >= 2 && (item3.Name[0] == 'f' || item3.Name[0] == 'F') && int.TryParse(item3.Name.Substring(1), out var result2) && result2 > 0 && TryParseGuid(ReadString(item3.Value), out var guid3))
                {
                    setDef.Tiers.Add(new SetTierDef
                    {
                        Threshold = result2,
                        Feature = ReadString(item3.Value),
                        FeatureGuid = guid3
                    });
                }
            }
        }
        setDef.Tiers.Sort((SetTierDef a, SetTierDef b) => a.Threshold.CompareTo(b.Threshold));
        return setDef;
    }

    private static void AddSetMembers(JToken token, SetDef set, ModData data)
    {
        if (!(token is JArray jArray))
        {
            return;
        }
        foreach (JToken item in jArray)
        {
            if (item.Type == JTokenType.String)
            {
                string text = ReadString(item);
                if (TryParseGuid(text, out var guid))
                {
                    set.MemberItemGuids.Add(guid);
                }
                else if (!string.IsNullOrEmpty(text))
                {
                    set.MemberSlugs.Add(text);
                    if (data.ItemsBySlug.TryGetValue(text, out var value) && value.ItemGuid != BlueprintGuid.Empty)
                    {
                        set.MemberItemGuids.Add(value.ItemGuid);
                    }
                }
            }
            else
            {
                if (!(item is JObject jObject))
                {
                    continue;
                }
                if (TryParseGuid(ReadString(jObject["guid"]) ?? ReadString(jObject["item"]), out var guid2))
                {
                    set.MemberItemGuids.Add(guid2);
                }
                string text2 = ReadString(jObject["slug"]);
                if (!string.IsNullOrEmpty(text2))
                {
                    set.MemberSlugs.Add(text2);
                    if (data.ItemsBySlug.TryGetValue(text2, out var value2) && value2.ItemGuid != BlueprintGuid.Empty)
                    {
                        set.MemberItemGuids.Add(value2.ItemGuid);
                    }
                }
            }
        }
    }

    private static void AddGuidList(JToken token, HashSet<BlueprintGuid> target, ModData data)
    {
        if (!(token is JArray jArray))
        {
            return;
        }
        foreach (JToken item in jArray)
        {
            BlueprintGuid guid2;
            if (item.Type == JTokenType.String)
            {
                string text = ReadString(item);
                ItemDef value;
                if (TryParseGuid(text, out var guid))
                {
                    target.Add(guid);
                }
                else if (!string.IsNullOrEmpty(text) && data.ItemsBySlug.TryGetValue(text, out value) && value.ItemGuid != BlueprintGuid.Empty)
                {
                    target.Add(value.ItemGuid);
                }
            }
            else if (item is JObject jObject && TryParseGuid(ReadString(jObject["guid"]) ?? ReadString(jObject["item"]), out guid2))
            {
                target.Add(guid2);
            }
        }
    }
}
