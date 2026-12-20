using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kingmaker.Blueprints;
using Newtonsoft.Json.Linq;

namespace HeroesEquipmentMod;

internal sealed class ModData
{
    // Shared objects, indexed separately only where the legacy rule handlers differ.
    internal readonly HeroesEquipmentExpansion.AshanRules Ashan = new();
    internal readonly Dictionary<BlueprintGuid, ItemDef> PrimaryItems = new();

    public readonly List<string> BlueprintFiles = new List<string>();

    public readonly HashSet<string> ExpectedBlueprintFiles = new HashSet<string>(StringComparer.Ordinal);

    public readonly List<ItemDef> Items = new List<ItemDef>();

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
        if (!string.IsNullOrEmpty(value) && Guid.TryParse(value, out var result))
        {
            guid = new BlueprintGuid(result);
            return guid != BlueprintGuid.Empty;
        }
        guid = BlueprintGuid.Empty;
        return false;
    }

    public static ModData Load(string modPath)
    {
        var modData = new ModData();
        // The shipping list is exhaustive. Never enumerate the installation tree.
        foreach (string file in File.ReadAllLines(Path.Combine(modPath, "data", "blueprints.lst")))
        {
            if (file != Path.GetFileName(file) || !file.EndsWith(".jbp", StringComparison.Ordinal) ||
                !modData.ExpectedBlueprintFiles.Add(file))
                throw new InvalidDataException("Invalid blueprint filename: " + file);
            modData.BlueprintFiles.Add(Path.Combine(modPath, "blueprints", file));
        }
        modData.BlueprintFiles.Sort((a, b) => {
            int order = b.Contains("_WeaponType.").CompareTo(a.Contains("_WeaponType."));
            return order != 0 ? order : string.CompareOrdinal(a, b);
        });
        JObject jObject = JObject.Parse(File.ReadAllText(Path.Combine(modPath, "data", "manifest.json")));
        var ashan = (JObject)jObject["ashan"];
        foreach (var id in ashan["blueprint_guids"])
            modData.Ashan.Guids.Add(BlueprintGuid.Parse((string)id));
        modData.ShadowsteelUseFallbackScheme2 = jObject["shadowsteel_scheme2"] != null && (bool)jObject["shadowsteel_scheme2"];
        if (jObject["legacy_stub_guids"] is JArray jArray)
        {
            foreach (JToken item in jArray)
            {
                if (TryParseGuid((string)item, out var guid) && modData.LegacyStubGuidSet.Add(guid))
                {
                    modData.LegacyStubGuids.Add(guid);
                }
            }
        }
        if (jObject["sets"] is JObject jObject2)
        {
            if (jObject2["lich"] is JObject jObject3)
            {
                TryParseGuid((string)jObject3["f2"], out modData.Sets.Lich2);
                TryParseGuid((string)jObject3["f4"], out modData.Sets.Lich4);
                TryParseGuid((string)jObject3["f6"], out modData.Sets.Lich6);
            }
            if (jObject2["undead_king"] is JObject jObject4)
            {
                TryParseGuid((string)jObject4["f2"], out modData.Sets.UndeadKing2);
                TryParseGuid((string)jObject4["f3"], out modData.Sets.UndeadKing3);
                TryParseGuid((string)jObject4["f4"], out modData.Sets.UndeadKing4);
            }
            if (jObject2["cursed_armor"] is JObject jObject5)
            {
                TryParseGuid((string)jObject5["f2"], out modData.Sets.Cursed2);
                TryParseGuid((string)jObject5["f3"], out modData.Sets.Cursed3);
                TryParseGuid((string)jObject5["f4_staff"], out modData.Sets.Cursed4Staff);
                TryParseGuid((string)jObject5["f4_sword"], out modData.Sets.Cursed4Sword);
            }
        }
        if (jObject["commander_enduring"] is JObject jObject6)
        {
            TryParseGuid((string)jObject6["t1"], out modData.Sets.CommanderEnduringT1);
            TryParseGuid((string)jObject6["t2"], out modData.Sets.CommanderEnduringT2);
        }
        HashSet<BlueprintGuid> hashSet = new HashSet<BlueprintGuid>();
        foreach (JToken item2 in (JArray)jObject["items"])
        {
            modData.Items.Add(ParseItem((JObject)item2));
        }
        foreach (ItemDef item3 in modData.Items)
        {
            if (!string.IsNullOrEmpty(item3.Guid))
            {
                modData.ItemGuids.Add(item3.Guid);
            }
            if (item3.ItemGuid != BlueprintGuid.Empty)
            {
                modData.ItemGuidSet.Add(item3.ItemGuid);
                modData.ItemsByGuid.Add(item3.ItemGuid, item3);
                if (modData.Ashan.Guids.Contains(item3.ItemGuid))
                    modData.Ashan.Index(item3);
                else modData.PrimaryItems.Add(item3.ItemGuid, item3);
            }
            if (item3.Resonances.Count > 0)
            {
                foreach (ResonanceDef resonance in item3.Resonances)
                {
                    if (resonance?.Kind != "path_resource")
                    {
                        continue;
                    }
                    foreach (BucketDef bucket in resonance.Buckets)
                    {
                        if (bucket.FeatureGuid != BlueprintGuid.Empty && hashSet.Add(bucket.FeatureGuid))
                        {
                            modData.PathResourceFeatureGuids.Add(bucket.FeatureGuid);
                        }
                    }
                }
            }
            else
            {
                if (!(item3.Resonance?.Kind == "path_resource"))
                {
                    continue;
                }
                foreach (BucketDef bucket2 in item3.Resonance.Buckets)
                {
                    if (bucket2.FeatureGuid != BlueprintGuid.Empty && hashSet.Add(bucket2.FeatureGuid))
                    {
                        modData.PathResourceFeatureGuids.Add(bucket2.FeatureGuid);
                    }
                }
            }
        }
        if (jObject["mechanics"] is JArray jArray2)
        {
            foreach (JToken item4 in jArray2)
            {
                if (!(item4 is JObject jObject7))
                {
                    continue;
                }
                string text3 = (string)jObject7["feature"];
                string text4 = (string)jObject7["weapon"];
                string value = (string)jObject7["buff"];
                string value2 = (string)jObject7["per_combat_res"];
                TryParseGuid(text3, out var guid2);
                if (modData.Ashan.Guids.Contains(guid2))
                {
                    modData.Ashan.AddMechanic(jObject7);
                    continue;
                }
                TryParseGuid(text4, out var guid3);
                TryParseGuid(value, out var guid4);
                TryParseGuid(value2, out var guid5);
                MechanicDef mechanicDef = new MechanicDef
                {
                    Feature = text3,
                    Weapon = text4,
                    Slug = (string)jObject7["slug"],
                    Stage = ((jObject7["stage"] != null && jObject7["stage"].Type != JTokenType.Null) ? ((int)jObject7["stage"]) : 0),
                    Kind = (((string)jObject7["kind"]) ?? ""),
                    FeatureGuid = guid2,
                    WeaponGuid = guid3,
                    BuffGuid = guid4,
                    PerCombatResGuid = guid5,
                    Raw = jObject7
                };
                mechanicDef.Preparse();
                modData.Mechanics.Add(mechanicDef);
                if (!modData.MechanicsByKind.TryGetValue(mechanicDef.Kind, out var value3))
                {
                    value3 = (modData.MechanicsByKind[mechanicDef.Kind] = new List<MechanicDef>());
                }
                value3.Add(mechanicDef);
                if (guid2 != BlueprintGuid.Empty)
                {
                    if (!modData.MechanicsByFeatureGuid.TryGetValue(guid2, out var value4))
                    {
                        value4 = (modData.MechanicsByFeatureGuid[guid2] = new List<MechanicDef>());
                    }
                    value4.Add(mechanicDef);
                }
            }
        }
        if (jObject["dynamic_abilities"] is JArray jArray3)
        {
            foreach (JToken item5 in jArray3)
            {
                if (item5 is JObject jObject8)
                {
                    string text5 = (string)jObject8["guid"];
                    TryParseGuid(text5, out var guid6);
                    if (modData.Ashan.Guids.Contains(guid6))
                    {
                        modData.Ashan.AddAbility(jObject8, guid6);
                        continue;
                    }
                    DynamicAbilityDef dynamicAbilityDef = new DynamicAbilityDef
                    {
                        Guid = text5,
                        ParsedGuid = guid6,
                        Slug = (string)jObject8["slug"],
                        Stage = ((jObject8["stage"] != null && jObject8["stage"].Type != JTokenType.Null) ? ((int)jObject8["stage"]) : 0),
                        Native = (string)jObject8["native"],
                        ClMode = (((string)jObject8["cl_mode"]) ?? "none"),
                        ClValue = ((jObject8["cl_value"] != null && jObject8["cl_value"].Type != JTokenType.Null) ? ((int)jObject8["cl_value"]) : 0),
                        ClBonus = ((jObject8["cl_bonus"] != null && jObject8["cl_bonus"].Type != JTokenType.Null) ? ((int)jObject8["cl_bonus"]) : 0),
                        DcMode = (((string)jObject8["dc_mode"]) ?? "none"),
                        DcValue = ((jObject8["dc_value"] != null && jObject8["dc_value"].Type != JTokenType.Null) ? ((int)jObject8["dc_value"]) : 0),
                        DcBonus = ((jObject8["dc_bonus"] != null && jObject8["dc_bonus"].Type != JTokenType.Null) ? ((int)jObject8["dc_bonus"]) : 0),
                        SpellLevel = ((jObject8["spell_level"] != null && jObject8["spell_level"].Type != JTokenType.Null) ? ((int)jObject8["spell_level"]) : (-1))
                    };
                    modData.DynamicAbilities.Add(dynamicAbilityDef);
                    if (guid6 != BlueprintGuid.Empty)
                    {
                        modData.DynamicAbilitiesByGuid[guid6] = dynamicAbilityDef;
                    }
                }
            }
        }
        modData.Ashan.Configure(ashan, jObject["sets"]);
        foreach (ItemDef item6 in modData.Items)
        {
            string text6 = Path.Combine(modPath, "data", "icons", item6.Slug + ".png");
            if (File.Exists(text6))
            {
                item6.IconFile = text6;
            }
        }
        foreach (JObject item7 in (JArray)JObject.Parse(File.ReadAllText(Path.Combine(modPath, "data", "localization.json")))["LocalizedStrings"])
        {
            modData.Loc.Add(new LocEntry
            {
                Key = (string)item7["Key"],
                SimpleName = (string)item7["SimpleName"],
                En = (string)item7["enGB"],
                Zh = (string)item7["zhCN"]
            });
        }
        foreach (JObject item8 in JArray.Parse(File.ReadAllText(Path.Combine(modPath, "data", "vendors.json"))))
        {
            string text7 = (string)item8["item"];
            TryParseGuid(text7, out var guid7);
            modData.Vendors.Add(new VendorEntry
            {
                Table = (string)item8["table"],
                Item = text7,
                ItemGuid = guid7,
                Name = (string)item8["name"],
                Count = ((item8["count"] == null) ? 1 : ((int)item8["count"])),
                Cost = ((item8["cost"] != null) ? ((int)item8["cost"]) : 0)
            });
        }
        return modData;
    }

    private static ItemDef ParseItem(JObject o)
    {
        string text = (string)o["guid"];
        TryParseGuid(text, out var guid);
        ItemDef itemDef = new ItemDef
        {
            Slug = (string)o["slug"],
            Name = (string)o["name"],
            Guid = text,
            ItemGuid = guid,
            Cn = (string)o["cn"],
            En = (string)o["en"],
            Shop = (string)o["shop"],
            Kind = (string)o["kind"],
            Slot = (string)o["slot"],
            Material = (string)o["material"],
            Cost = ((o["cost"] != null) ? ((int)o["cost"]) : 0),
            Stock = ((o["stock"] == null) ? 1 : ((int)o["stock"])),
            WeaponBranch = (string)o["weapon_branch"]
        };
        if (o["set_tags"] is JArray jArray)
        {
            foreach (JToken item in jArray)
            {
                string text2 = (string)item;
                if (!string.IsNullOrEmpty(text2))
                {
                    itemDef.SetTags.Add(text2);
                }
            }
        }
        if (o["tiers"] is JArray jArray2)
        {
            foreach (JObject item2 in jArray2)
            {
                string text3 = (string)item2["feature"];
                string text4 = (string)item2["enchant"];
                TryParseGuid(text3, out var guid2);
                TryParseGuid(text4, out var guid3);
                TierDef tierDef = new TierDef
                {
                    Stage = (int)item2["stage"],
                    Level = (int)item2["level"],
                    Feature = text3,
                    Buff = (string)item2["buff"],
                    Enchant = text4,
                    Resource = (string)item2["resource"],
                    FeatureGuid = guid2,
                    EnchantGuid = guid3,
                    Pool = ((item2["pool"] != null && item2["pool"].Type != JTokenType.Null) ? ((int)item2["pool"]) : 0),
                    ThunderClBonus = ((int?)item2["thunder_cl"]).GetValueOrDefault(),
                    ThunderDiceBonus = ((int?)item2["thunder_dice"]).GetValueOrDefault()
                };
                if (guid3 != BlueprintGuid.Empty)
                {
                    itemDef.TierEnchantGuids.Add(guid3);
                }
                if (item2["native_enchants"] is JArray jArray3)
                {
                    foreach (JToken item3 in jArray3)
                    {
                        if (TryParseGuid((string)item3, out var guid4))
                        {
                            tierDef.NativeEnchantGuids.Add(guid4);
                            itemDef.ManagedNativeEnchantGuids.Add(guid4);
                        }
                    }
                }
                if (item2["abilities"] is JArray jArray4)
                {
                    foreach (JToken item4 in jArray4)
                    {
                        tierDef.Abilities.Add((string)item4);
                    }
                }
                if (item2["ability_modes"] is JArray jArray5)
                {
                    foreach (JToken item5 in jArray5)
                    {
                        tierDef.AbilityModes.Add((string)item5);
                    }
                }
                if (item2["spell_guids"] is JArray jArray6)
                {
                    foreach (JToken item6 in jArray6)
                    {
                        tierDef.SpellGuids.Add(((string)item6) ?? "");
                    }
                }
                itemDef.Tiers.Add(tierDef);
            }
        }
        if (o["static"] is JObject jObject2)
        {
            string text5 = (string)jObject2["feature"];
            string text6 = (string)jObject2["enchant"];
            TryParseGuid(text5, out var guid5);
            TryParseGuid(text6, out var guid6);
            itemDef.FeatureGuid = guid5;
            itemDef.EnchantGuid = guid6;
            TryParseGuid((string)jObject2["armor_component"], out itemDef.ArmorComponentGuid);
            if (jObject2["ability_resources"] is JArray resources)
                foreach (var id in resources)
                    if (TryParseGuid((string)id, out var resource)) itemDef.AbilityResourceGuids.Add(resource);
            itemDef.Static = new StaticDef
            {
                Feature = text5,
                Buff = (string)jObject2["buff"],
                Enchant = text6,
                Resource = (string)jObject2["resource"],
                FeatureGuid = guid5,
                EnchantGuid = guid6
            };
            if (guid6 != BlueprintGuid.Empty)
            {
                itemDef.TierEnchantGuids.Add(guid6);
            }
            if (jObject2["abilities"] is JArray jArray7)
            {
                foreach (JToken item7 in jArray7)
                {
                    itemDef.Static.Abilities.Add((string)item7);
                    if (TryParseGuid((string)item7, out var ability)) itemDef.AbilityGuids.Add(ability);
                }
            }
            if (jObject2["ability_modes"] is JArray jArray8)
            {
                foreach (JToken item8 in jArray8)
                {
                    itemDef.Static.AbilityModes.Add((string)item8);
                }
            }
            if (jObject2["spell_guids"] is JArray jArray9)
            {
                foreach (JToken item9 in jArray9)
                {
                    itemDef.Static.SpellGuids.Add(((string)item9) ?? "");
                }
            }
        }
        if (o["resonances"] is JArray jArray10)
        {
            foreach (JToken item10 in jArray10)
            {
                if (item10 is JObject ro)
                {
                    itemDef.Resonances.Add(ParseResonance(ro));
                }
            }
        }
        if (o["resonance"] is JObject ro2)
        {
            itemDef.Resonance = ParseResonance(ro2);
            if (itemDef.Resonances.Count == 0 && itemDef.Resonance != null)
            {
                itemDef.Resonances.Add(itemDef.Resonance);
            }
        }
        else if (itemDef.Resonances.Count > 0)
        {
            itemDef.Resonance = itemDef.Resonances[0];
        }
        for (int i = 0; i < itemDef.Resonances.Count; i++)
        {
            ResonanceDef resonanceDef = itemDef.Resonances[i];
            if (resonanceDef.EnchantGuid != BlueprintGuid.Empty)
            {
                itemDef.ResonanceEnchantGuids.Add(resonanceDef.EnchantGuid);
            }
            for (int j = 0; j < resonanceDef.Buckets.Count; j++)
            {
                if (resonanceDef.Buckets[j].EnchantGuid != BlueprintGuid.Empty)
                {
                    itemDef.ResonanceEnchantGuids.Add(resonanceDef.Buckets[j].EnchantGuid);
                }
            }
        }
        if (o["disjunction"] is JObject jObject3)
        {
            string text7 = (string)jObject3["guid"];
            TryParseGuid(text7, out var guid7);
            DisjunctionDef disjunctionDef = new DisjunctionDef
            {
                Guid = text7,
                FactGuid = guid7,
                TttGuid = (string)jObject3["ttt_guid"],
                Stage = ((jObject3["stage"] != null && jObject3["stage"].Type != JTokenType.Null) ? ((int)jObject3["stage"]) : 5),
                Resource = (string)jObject3["resource"],
                EnemyOnly = (jObject3["enemy_only"] != null && (bool)jObject3["enemy_only"]),
                NameKey = (string)jObject3["name_key"],
                DescKey = (string)jObject3["desc_key"]
            };
            if (jObject3["ttt_assemblies"] is JArray jArray11)
            {
                foreach (JToken item11 in jArray11)
                {
                    disjunctionDef.TttAssemblies.Add((string)item11);
                }
            }
            if (jObject3["patch"] is JArray patch)
            {
                disjunctionDef.Patch = patch;
            }
            itemDef.Disjunction = disjunctionDef;
        }
        return itemDef;
    }

    private static ResonanceDef ParseResonance(JObject ro)
    {
        string text = (string)ro["native_guid"];
        string text2 = (string)ro["feature"];
        string text3 = (string)ro["enchant"];
        TryParseGuid(text, out var guid);
        TryParseGuid(text2, out var guid2);
        TryParseGuid(text3, out var guid3);
        ResonanceDef resonanceDef = new ResonanceDef
        {
            Kind = (((string)ro["kind"]) ?? "skipped"),
            Path = (string)ro["path"],
            NativeGuid = text,
            Native = (string)ro["native"],
            Reason = (string)ro["reason"],
            Feature = text2,
            Enchant = text3,
            RagePlus = ((ro["rage_plus"] != null) ? ((int)ro["rage_plus"]) : 0),
            NativeBlueprintGuid = guid,
            FeatureGuid = guid2,
            EnchantGuid = guid3
        };
        if (ro["buckets"] is JArray jArray)
        {
            foreach (JObject item in jArray)
            {
                string text4 = (string)item["feature"];
                string text5 = (string)item["enchant"];
                TryParseGuid(text4, out var guid4);
                TryParseGuid(text5, out var guid5);
                resonanceDef.Buckets.Add(new BucketDef
                {
                    Rank = (int)item["rank"],
                    Max = (int)item["max"],
                    Ability = (string)item["ability"],
                    Resource = (string)item["resource"],
                    Feature = text4,
                    FeatureGuid = guid4,
                    Enchant = text5,
                    EnchantGuid = guid5,
                    Path = (string)item["path"]
                });
            }
        }
        return resonanceDef;
    }
}
