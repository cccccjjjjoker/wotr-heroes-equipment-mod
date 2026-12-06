using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityModManagerNet;

namespace HeroesWeaponVisuals
{
    /// <summary>
    /// JSON-driven placement tuning. Keys are prefab names or 32-char prefab guids, so a tuning
    /// pass is "edit numbers, press F11 in game" - no Unity rebuild and no game restart.
    /// </summary>
    internal static class ModelTransforms
    {
        internal struct TransformSpec
        {
            internal Vector3 Euler;
            internal Vector3 Offset;
            internal float Scale;
            internal float TargetLength;

            internal bool IsIdentity =>
                Euler == Vector3.zero && Offset == Vector3.zero && Mathf.Approximately(Scale, 1f)
                && TargetLength == 0f;
        }

        private const string FileName = "weapon-transforms.json";

        private static string _root;
        private static UnityModManager.ModEntry.ModLogger _log;
        private static TransformSpec _default = Identity();
        private static string _file;
        private static JObject _document;

        private static readonly Dictionary<string, TransformSpec> Overrides =
            new Dictionary<string, TransformSpec>(StringComparer.OrdinalIgnoreCase);

        private static TransformSpec Identity()
        {
            return new TransformSpec
            {
                Euler = Vector3.zero,
                Offset = Vector3.zero,
                Scale = 1f
            };
        }

        internal static void Load(string modPath, UnityModManager.ModEntry.ModLogger log)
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


        /// <summary>Writes one entry back into the in-memory table (name key wins over guid keys).</summary>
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
            TransformSpec s = Resolve(key, null);
            return $"euler=({s.Euler.x:0.#},{s.Euler.y:0.#},{s.Euler.z:0.#}) "
                   + $"offset=({s.Offset.x:0.###},{s.Offset.y:0.###},{s.Offset.z:0.###}) scale={s.Scale:0.###}";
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
                _log?.Log("[visuals] transforms saved: " + _file);
            }
            catch (Exception e)
            {
                _log?.Error("[visuals] save failed: " + e);
            }
        }

        internal static TransformSpec Resolve(string prefabName, string prefabGuid)
        {
            TransformSpec spec;
            if (!string.IsNullOrEmpty(prefabGuid) && Overrides.TryGetValue(prefabGuid, out spec))
            {
                return spec;
            }

            if (!string.IsNullOrEmpty(prefabName) && Overrides.TryGetValue(prefabName, out spec))
            {
                return spec;
            }

            return _default;
        }

        private static void ReadFile()
        {
            string path = Path.Combine(_root ?? string.Empty, "AssetBundles", FileName);
            try
            {
                if (!File.Exists(path))
                {
                    WriteDefault(path);
                    return;
                }

                JObject root = JObject.Parse(File.ReadAllText(path));
                _file = path;
                _document = root;
                foreach (JProperty property in root.Properties())
                {
                    string key = property.Name;
                    if (key.StartsWith("_", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    TransformSpec spec = ParseSpec(property.Value);
                    if (string.Equals(key, "default", StringComparison.OrdinalIgnoreCase))
                    {
                        _default = spec;
                    }
                    else
                    {
                        Overrides[key] = spec;
                    }
                }

                _log?.Log($"weapon transforms: default euler {_default.Euler}, scale {_default.Scale:0.###}, "
                          + $"{Overrides.Count} override(s)");
            }
            catch (Exception e)
            {
                _log?.Error("weapon transforms: could not read " + path + ": " + e.Message);
            }
        }

        private static void WriteDefault(string path)
        {
            try
            {
                var root = new JObject
                {
                    ["_readme"] = "euler/offset/scale per prefab. 'default' applies to every weapon; "
                                  + "keys may be prefab names or 32-char prefab guids. Press F11 in game to reload.",
                    ["default"] = SpecToJson(Identity())
                };

                foreach (string prefabGuid in ModelMap.PrefabGuids)
                {
                    root[prefabGuid] = SpecToJson(Identity());
                }

                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
                File.WriteAllText(path, root.ToString());
                _log?.Log("weapon transforms: wrote default config to " + path);
            }
            catch (Exception e)
            {
                _log?.Error("weapon transforms: could not write default config: " + e.Message);
            }
        }

        private static JObject SpecToJson(TransformSpec spec)
        {
            var value = new JObject
            {
                ["euler"] = new JArray(spec.Euler.x, spec.Euler.y, spec.Euler.z),
                ["offset"] = new JArray(spec.Offset.x, spec.Offset.y, spec.Offset.z),
                ["scale"] = spec.Scale
            };
            if (spec.TargetLength > 0f)
                value["length"] = spec.TargetLength;
            return value;
        }

        private static TransformSpec ParseSpec(JToken token)
        {
            TransformSpec spec = Identity();
            JObject obj = token as JObject;
            if (obj == null)
            {
                return spec;
            }

            spec.Euler = ReadVector(obj["euler"] ?? obj["rot"], Vector3.zero);
            spec.Offset = ReadVector(obj["offset"] ?? obj["pos"], Vector3.zero);
            JToken length = obj["length"];
            if (length != null && (length.Type == JTokenType.Float || length.Type == JTokenType.Integer))
            {
                float meters = length.Value<float>();
                if (meters > 0f && !float.IsInfinity(meters))
                    spec.TargetLength = meters;
            }

            JToken scale = obj["scale"];
            if (scale != null)
            {
                if (scale.Type == JTokenType.Array)
                {
                    Vector3 uniform = ReadVector(scale, Vector3.one);
                    spec.Scale = uniform.x;
                }
                else
                {
                    spec.Scale = scale.Value<float>();
                }
            }

            if (Mathf.Approximately(spec.Scale, 0f))
            {
                spec.Scale = 1f;
            }

            return spec;
        }

        private static Vector3 ReadVector(JToken token, Vector3 fallback)
        {
            JArray array = token as JArray;
            if (array == null || array.Count < 3)
            {
                return fallback;
            }

            return new Vector3(array[0].Value<float>(), array[1].Value<float>(), array[2].Value<float>());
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
}
