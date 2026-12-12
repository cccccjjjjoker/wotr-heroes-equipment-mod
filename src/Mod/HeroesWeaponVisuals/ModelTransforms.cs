using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityModManagerNet;

namespace HeroesWeaponVisuals;

internal static class ModelTransforms
{
    internal struct TransformSpec
    {
        internal Vector3 Euler;

        internal Vector3 Offset;

        internal float Scale;

        internal float TargetLength;

        internal bool IsIdentity
        {
            get
            {
                if (Euler == Vector3.zero && Offset == Vector3.zero && Mathf.Approximately(Scale, 1f))
                {
                    return TargetLength == 0f;
                }
                return false;
            }
        }
    }

    private const string FileName = "weapon-transforms.json";

    private static string _root;

    private static ModLogger _log;

    private static TransformSpec _default = Identity();

    private static string _file;

    private static JObject _document;

    private static readonly Dictionary<string, TransformSpec> Overrides = new Dictionary<string, TransformSpec>(StringComparer.OrdinalIgnoreCase);

    private static TransformSpec Identity()
    {
        TransformSpec result = default(TransformSpec);
        result.Euler = Vector3.zero;
        result.Offset = Vector3.zero;
        result.Scale = 1f;
        return result;
    }

    internal static void Load(string modPath, ModLogger log)
    {
        _root = modPath;
        _log = log;
        ReadFile();
    }

    internal static void Reload()
    {
        Overrides.Clear();
        _default = Identity();
        ReadFile();
    }

    internal static void Tick()
    {
        if (Input.GetKeyDown(KeyCode.F11))
        {
            WeaponBundle.Reload();
        }
    }

    internal static void SetSpec(string key, TransformSpec spec)
    {
        if (string.Equals(key, "default", StringComparison.OrdinalIgnoreCase))
        {
            _default = spec;
        }
        else
        {
            Overrides[key] = spec;
        }
        if (_document != null)
        {
            _document[key] = SpecToJson(spec);
        }
    }

    internal static string SpecLine(string key)
    {
        TransformSpec transformSpec = Resolve(key, null);
        return $"euler=({transformSpec.Euler.x:0.#},{transformSpec.Euler.y:0.#},{transformSpec.Euler.z:0.#}) " + $"offset=({transformSpec.Offset.x:0.###},{transformSpec.Offset.y:0.###},{transformSpec.Offset.z:0.###}) scale={transformSpec.Scale:0.###}";
    }

    internal static void Save()
    {
        if (_document == null || string.IsNullOrEmpty(_file))
        {
            return;
        }
        try
        {
            File.WriteAllText(_file, _document.ToString());
            ModLogger log = _log;
            if (log != null)
            {
                log.Log("[visuals] transforms saved: " + _file);
            }
        }
        catch (Exception ex)
        {
            ModLogger log2 = _log;
            if (log2 != null)
            {
                log2.Error("[visuals] save failed: " + ex);
            }
        }
    }

    internal static TransformSpec Resolve(string prefabName, string prefabGuid)
    {
        if (!string.IsNullOrEmpty(prefabGuid) && Overrides.TryGetValue(prefabGuid, out var value))
        {
            return value;
        }
        if (!string.IsNullOrEmpty(prefabName) && Overrides.TryGetValue(prefabName, out value))
        {
            return value;
        }
        return _default;
    }

    private static void ReadFile()
    {
        string text = Path.Combine(_root ?? string.Empty, "AssetBundles", "weapon-transforms.json");
        try
        {
            if (!File.Exists(text))
            {
                WriteDefault(text);
                return;
            }
            JObject jObject = JObject.Parse(File.ReadAllText(text));
            _file = text;
            _document = jObject;
            foreach (JProperty item in jObject.Properties())
            {
                string name = item.Name;
                if (!name.StartsWith("_", StringComparison.Ordinal))
                {
                    TransformSpec transformSpec = ParseSpec(item.Value);
                    if (string.Equals(name, "default", StringComparison.OrdinalIgnoreCase))
                    {
                        _default = transformSpec;
                    }
                    else
                    {
                        Overrides[name] = transformSpec;
                    }
                }
            }
            ModLogger log = _log;
            if (log != null)
            {
                log.Log($"weapon transforms: default euler {_default.Euler}, scale {_default.Scale:0.###}, " + $"{Overrides.Count} override(s)");
            }
        }
        catch (Exception ex)
        {
            ModLogger log2 = _log;
            if (log2 != null)
            {
                log2.Error("weapon transforms: could not read " + text + ": " + ex.Message);
            }
        }
    }

    private static void WriteDefault(string path)
    {
        try
        {
            JObject jObject = new JObject
            {
                ["_readme"] = "euler/offset/scale per prefab. 'default' applies to every weapon; keys may be prefab names or 32-char prefab guids. Press F11 in game to reload.",
                ["default"] = SpecToJson(Identity())
            };
            string[] prefabGuids = ModelMap.PrefabGuids;
            foreach (string propertyName in prefabGuids)
            {
                jObject[propertyName] = SpecToJson(Identity());
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
            File.WriteAllText(path, jObject.ToString());
            ModLogger log = _log;
            if (log != null)
            {
                log.Log("weapon transforms: wrote default config to " + path);
            }
        }
        catch (Exception ex)
        {
            ModLogger log2 = _log;
            if (log2 != null)
            {
                log2.Error("weapon transforms: could not write default config: " + ex.Message);
            }
        }
    }

    private static JObject SpecToJson(TransformSpec spec)
    {
        JObject jObject = new JObject();
        jObject["euler"] = new JArray(spec.Euler.x, spec.Euler.y, spec.Euler.z);
        jObject["offset"] = new JArray(spec.Offset.x, spec.Offset.y, spec.Offset.z);
        jObject["scale"] = spec.Scale;
        JObject jObject2 = jObject;
        if (spec.TargetLength > 0f)
        {
            jObject2["length"] = spec.TargetLength;
        }
        return jObject2;
    }

    private static TransformSpec ParseSpec(JToken token)
    {
        TransformSpec result = Identity();
        if (!(token is JObject jObject))
        {
            return result;
        }
        result.Euler = ReadVector(jObject["euler"] ?? jObject["rot"], Vector3.zero);
        result.Offset = ReadVector(jObject["offset"] ?? jObject["pos"], Vector3.zero);
        JToken jToken = jObject["length"];
        if (jToken != null && (jToken.Type == JTokenType.Float || jToken.Type == JTokenType.Integer))
        {
            float num = jToken.Value<float>();
            if (num > 0f && !float.IsInfinity(num))
            {
                result.TargetLength = num;
            }
        }
        JToken jToken2 = jObject["scale"];
        if (jToken2 != null)
        {
            if (jToken2.Type == JTokenType.Array)
            {
                result.Scale = ReadVector(jToken2, Vector3.one).x;
            }
            else
            {
                result.Scale = jToken2.Value<float>();
            }
        }
        if (Mathf.Approximately(result.Scale, 0f))
        {
            result.Scale = 1f;
        }
        return result;
    }

    private static Vector3 ReadVector(JToken token, Vector3 fallback)
    {
        if (!(token is JArray { Count: >= 3 } jArray))
        {
            return fallback;
        }
        return new Vector3(jArray[0].Value<float>(), jArray[1].Value<float>(), jArray[2].Value<float>());
    }

    internal static void SaveDefault(Vector3 euler, Vector3 offset)
    {
        TransformSpec spec = Resolve("default", null);
        spec.Euler = euler;
        spec.Offset = offset;
        SetSpec("default", spec);
        Save();
    }
}
