using System;
using System.Collections.Generic;
using System.Globalization;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Enums.Damage;
using Newtonsoft.Json.Linq;

namespace HeroesEquipmentExpansion;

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
        {
            return;
        }
        foreach (JProperty item in Raw.Properties())
        {
            JToken value = item.Value;
            if (value == null || value.Type == JTokenType.Null)
            {
                continue;
            }
            string name = item.Name;
            switch (value.Type)
            {
                case JTokenType.String:
                    {
                        string text2 = (string)value;
                        if (_strFields == null)
                        {
                            _strFields = new Dictionary<string, string>(StringComparer.Ordinal);
                        }
                        _strFields[name] = text2;
                        if (text2 != null && text2.Length >= 32 && HeroesEquipmentMod.ModData.TryParseGuid(text2, out var guid2))
                        {
                            if (_guidFields == null)
                            {
                                _guidFields = new Dictionary<string, BlueprintGuid>(StringComparer.Ordinal);
                            }
                            _guidFields[name] = guid2;
                        }
                        break;
                    }
                case JTokenType.Integer:
                    {
                        if (int.TryParse(value.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result2))
                        {
                            if (_intFields == null)
                            {
                                _intFields = new Dictionary<string, int>(StringComparer.Ordinal);
                            }
                            _intFields[name] = result2;
                            if (_floatFields == null)
                            {
                                _floatFields = new Dictionary<string, float>(StringComparer.Ordinal);
                            }
                            _floatFields[name] = result2;
                        }
                        break;
                    }
                case JTokenType.Float:
                    {
                        if (!float.TryParse(value.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var result) || float.IsNaN(result) || float.IsInfinity(result))
                        {
                            break;
                        }
                        if (_floatFields == null)
                        {
                            _floatFields = new Dictionary<string, float>(StringComparer.Ordinal);
                        }
                        _floatFields[name] = result;
                        if ((double)result >= -2147483648.0 && (double)result <= 2147483647.0)
                        {
                            if (_intFields == null)
                            {
                                _intFields = new Dictionary<string, int>(StringComparer.Ordinal);
                            }
                            _intFields[name] = (int)result;
                        }
                        break;
                    }
                case JTokenType.Boolean:
                    if (_boolFields == null)
                    {
                        _boolFields = new Dictionary<string, bool>(StringComparer.Ordinal);
                    }
                    _boolFields[name] = (bool)value;
                    break;
                case JTokenType.Array:
                    {
                        HashSet<BlueprintGuid> hashSet = null;
                        HashSet<string> hashSet2 = null;
                        foreach (JToken item2 in (JArray)value)
                        {
                            if (item2.Type != JTokenType.String)
                            {
                                continue;
                            }
                            string text = AshanRules.ReadString(item2);
                            if (string.IsNullOrEmpty(text))
                            {
                                continue;
                            }
                            if (hashSet2 == null)
                            {
                                hashSet2 = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                            }
                            hashSet2.Add(text);
                            if (text.Length >= 32 && HeroesEquipmentMod.ModData.TryParseGuid(text, out var guid))
                            {
                                if (hashSet == null)
                                {
                                    hashSet = new HashSet<BlueprintGuid>();
                                }
                                hashSet.Add(guid);
                            }
                        }
                        if (hashSet != null && hashSet.Count > 0)
                        {
                            if (_guidSetFields == null)
                            {
                                _guidSetFields = new Dictionary<string, HashSet<BlueprintGuid>>(StringComparer.Ordinal);
                            }
                            _guidSetFields[name] = hashSet;
                        }
                        if (hashSet2 != null && hashSet2.Count > 0)
                        {
                            if (_strSetFields == null)
                            {
                                _strSetFields = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
                            }
                            _strSetFields[name] = hashSet2;
                        }
                        break;
                    }
            }
        }
        string value2 = Str("element") ?? Str("damage_type");
        if (!string.IsNullOrEmpty(value2) && Enum.TryParse<DamageEnergyType>(value2, ignoreCase: true, out var result3))
        {
            HasParsedElement = true;
            ParsedElement = result3;
        }
        string value3 = Str("school");
        if (!string.IsNullOrEmpty(value3) && Enum.TryParse<SpellSchool>(value3, ignoreCase: true, out var result4))
        {
            HasParsedSchool = true;
            ParsedSchool = result4;
        }
    }

    public string Str(string key, string fallback = null)
    {
        if (_strFields != null && _strFields.TryGetValue(key, out var value))
        {
            return value;
        }
        return fallback;
    }

    public int Int(string key, int fallback = 0)
    {
        if (_intFields != null && _intFields.TryGetValue(key, out var value))
        {
            return value;
        }
        return fallback;
    }

    public float Float(string key, float fallback = 0f)
    {
        if (_floatFields != null && _floatFields.TryGetValue(key, out var value))
        {
            return value;
        }
        return fallback;
    }

    public bool Bool(string key, bool fallback = false)
    {
        if (_boolFields != null && _boolFields.TryGetValue(key, out var value))
        {
            return value;
        }
        return fallback;
    }

    public BlueprintGuid GuidField(string key)
    {
        if (_guidFields != null && _guidFields.TryGetValue(key, out var value))
        {
            return value;
        }
        return BlueprintGuid.Empty;
    }

    public HashSet<BlueprintGuid> GuidSetField(string key)
    {
        if (_guidSetFields != null && _guidSetFields.TryGetValue(key, out var value))
        {
            return value;
        }
        return null;
    }

    public HashSet<string> StrSetField(string key)
    {
        if (_strSetFields != null && _strSetFields.TryGetValue(key, out var value))
        {
            return value;
        }
        return null;
    }
}
