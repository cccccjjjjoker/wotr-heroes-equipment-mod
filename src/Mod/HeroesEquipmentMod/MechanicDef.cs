using System;
using System.Collections.Generic;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Enums.Damage;
using Newtonsoft.Json.Linq;

namespace HeroesEquipmentMod;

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
                        string text = (string)value;
                        if (_strFields == null)
                        {
                            _strFields = new Dictionary<string, string>(StringComparer.Ordinal);
                        }
                        _strFields[name] = text;
                        if (text != null && text.Length >= 32 && ModData.TryParseGuid(text, out var guid))
                        {
                            if (_guidFields == null)
                            {
                                _guidFields = new Dictionary<string, BlueprintGuid>(StringComparer.Ordinal);
                            }
                            _guidFields[name] = guid;
                        }
                        break;
                    }
                case JTokenType.Integer:
                    {
                        int num = (int)value;
                        if (_intFields == null)
                        {
                            _intFields = new Dictionary<string, int>(StringComparer.Ordinal);
                        }
                        _intFields[name] = num;
                        if (_floatFields == null)
                        {
                            _floatFields = new Dictionary<string, float>(StringComparer.Ordinal);
                        }
                        _floatFields[name] = num;
                        break;
                    }
                case JTokenType.Float:
                    {
                        float num2 = (float)value;
                        if (_floatFields == null)
                        {
                            _floatFields = new Dictionary<string, float>(StringComparer.Ordinal);
                        }
                        _floatFields[name] = num2;
                        if (_intFields == null)
                        {
                            _intFields = new Dictionary<string, int>(StringComparer.Ordinal);
                        }
                        _intFields[name] = (int)num2;
                        break;
                    }
                case JTokenType.Boolean:
                    if (_boolFields == null)
                    {
                        _boolFields = new Dictionary<string, bool>(StringComparer.Ordinal);
                    }
                    _boolFields[name] = (bool)value;
                    break;
            }
        }
        string value2 = Str("element");
        if (!string.IsNullOrEmpty(value2) && Enum.TryParse<DamageEnergyType>(value2, out var result))
        {
            HasParsedElement = true;
            ParsedElement = result;
        }
        string value3 = Str("school");
        if (!string.IsNullOrEmpty(value3) && Enum.TryParse<SpellSchool>(value3, out var result2))
        {
            HasParsedSchool = true;
            ParsedSchool = result2;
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
}
