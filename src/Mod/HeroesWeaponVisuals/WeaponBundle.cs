using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Kingmaker.Blueprints;
using UnityEngine;
using UnityModManagerNet;

namespace HeroesWeaponVisuals;

internal static class WeaponBundle
{
    internal sealed class LiveModel
    {
        internal Transform Transform;

        internal float Fit;

        internal Vector3 Euler;

        internal string PrefabName;
    }

    internal const string BundleName = "HeroesWeapons_content";

    private static string _root;

    private static ModLogger _log;

    private static AssetBundle _bundle;

    private static bool _loaded;

    private static readonly Dictionary<string, GameObject> SeededPrefabs = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, GameObject> BlueprintPrefabs = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, GameObject> RawPrefabs = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, GameObject> Grafts = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> LoggedOnce = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private static object _loadedResources;

    private static Type _loadedResourceType;

    private static ConstructorInfo _loadedResourceCtor;

    private static FieldInfo _loadedResourceField;

    private static FieldInfo _loadedAssetIdField;

    private static FieldInfo _loadedRequestCounter;

    private static FieldInfo _loadedHandleCounter;

    private static readonly Dictionary<string, List<LiveModel>> Live = new Dictionary<string, List<LiveModel>>(StringComparer.OrdinalIgnoreCase);

    internal static string LastPrefabName;

    private static readonly HashSet<string> Redirected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private static Transform vault;
    private static Transform Vault
    {
        get
        {
            if (vault == null)
            {
                var root = new GameObject("HeroesWeaponVisuals_PrefabVault");
                root.SetActive(false);
                root.hideFlags = HideFlags.HideAndDontSave;
                UnityEngine.Object.DontDestroyOnLoad(root);
                vault = root.transform;
            }
            return vault;
        }
    }

    internal static GameObject Recover(string blueprint)
    {
        var key = BlueprintPrefabGuid(blueprint);
        if (key == null || !SeededPrefabs.TryGetValue(key, out var cached) || cached == null) return null;
        Seed(key, cached);
        return cached;
    }

    private static void ReplaceSeed(string key, GameObject next)
    {
        if (SeededPrefabs.TryGetValue(key, out var old) && old != null && old != next)
            UnityEngine.Object.Destroy(old);
        SeededPrefabs[key] = next;
        foreach (var pair in ModelMap.BlueprintToPrefab)
            if (pair.Value == key) BlueprintPrefabs[pair.Key] = next;
    }

    internal static int PrefabCount => SeededPrefabs.Count;

    internal static int BoundBlueprints => BlueprintPrefabs.Count;

    internal static bool Loaded => _loaded;

    internal static void Init(string modPath, ModLogger log)
    {
        _root = modPath;
        _log = log;
        string text = Path.Combine(modPath, "AssetBundles", "HeroesWeapons_content");
        if (!File.Exists(text))
        {
            _log.Error("weapon visuals disabled: bundle not found at " + text);
            return;
        }
        _bundle = AssetBundle.LoadFromFile(text);
        if (_bundle == null)
        {
            _log.Error("weapon visuals disabled: AssetBundle.LoadFromFile returned null for " + text);
            return;
        }
        CacheResourceLibrary();
        if (_loadedResources == null)
        {
            _log.Error("weapon visuals disabled: ResourcesLibrary.LoadedResources not reachable");
            return;
        }
        GameObject[] array = _bundle.LoadAllAssets<GameObject>();
        int num = 0;
        string[] prefabGuids = ModelMap.PrefabGuids;
        foreach (string text2 in prefabGuids)
        {
            GameObject gameObject = _bundle.LoadAsset<GameObject>(text2);
            if (gameObject == null)
            {
                _log.Warning("weapon visuals: bundle asset missing for guid " + text2);
                continue;
            }
            GameObject gameObject2 = BuildWrapper(gameObject, text2);
            EnsureShaders(gameObject2);
            if (Seed(text2, gameObject2))
            {
                ReplaceSeed(text2, gameObject2);
                RawPrefabs[text2] = gameObject;
                num++;
            }
        }
        foreach (KeyValuePair<string, string> item in ModelMap.BlueprintToPrefab)
        {
            if (SeededPrefabs.TryGetValue(item.Value, out var value))
            {
                BlueprintPrefabs[item.Key] = value;
            }
        }
        _loaded = true;
        _log.Log(string.Format("weapon visuals: bundle '{0}' -> {1} prefabs, {2} seeded into cache, ", "HeroesWeapons_content", array.Length, num) + $"{BlueprintPrefabs.Count} blueprints bound, {new FileInfo(text).Length / 1024} KiB");
    }

    private static void Track(string prefabName, Transform transform, float fit, Vector3 euler)
    {
        if (!Live.TryGetValue(prefabName, out var value))
        {
            value = new List<LiveModel>();
            Live[prefabName] = value;
        }
        value.Add(new LiveModel
        {
            Transform = transform,
            Fit = fit,
            Euler = euler,
            PrefabName = prefabName
        });
        LastPrefabName = prefabName;
    }

    internal static int ApplySpec(string prefabName)
    {
        if (string.IsNullOrEmpty(prefabName) || !Live.TryGetValue(prefabName, out var value))
        {
            return 0;
        }
        ModelTransforms.TransformSpec transformSpec = ModelTransforms.Resolve(prefabName, null);
        int num = 0;
        foreach (LiveModel item in value)
        {
            if (!(item.Transform == null))
            {
                item.Transform.localPosition = transformSpec.Offset;
                item.Transform.localRotation = Quaternion.Euler(item.Euler);
                item.Transform.localScale = new Vector3(transformSpec.Scale, transformSpec.Scale * item.Fit, transformSpec.Scale);
                num++;
            }
        }
        return num;
    }

    internal static void ClearLive()
    {
        Live.Clear();
    }

    internal static bool TryGetPrefab(string blueprintGuid, out GameObject prefab)
    {
        return BlueprintPrefabs.TryGetValue(blueprintGuid ?? string.Empty, out prefab);
    }

    internal static bool LogOnce(string key)
    {
        return LoggedOnce.Add(key ?? string.Empty);
    }

    internal static void Reload()
    {
        ClearLive();
        if (_bundle == null)
        {
            ModLogger log = _log;
            if (log != null)
            {
                log.Log("weapon transforms: bundle not loaded");
            }
            return;
        }
        ModelTransforms.Reload();
        foreach (GameObject value2 in Grafts.Values)
        {
            if (value2 != null && !SeededPrefabs.ContainsValue(value2))
            {
                UnityEngine.Object.Destroy(value2);
            }
        }
        Grafts.Clear();
        int num = 0;
        foreach (KeyValuePair<string, GameObject> item in new Dictionary<string, GameObject>(SeededPrefabs))
        {
            GameObject gameObject = _bundle.LoadAsset<GameObject>(item.Key);
            if (!(gameObject == null))
            {
                GameObject gameObject2 = BuildWrapper(gameObject, item.Key);
                if (Seed(item.Key, gameObject2))
                {
                    ReplaceSeed(item.Key, gameObject2);
                    num++;
                }
            }
        }
        foreach (KeyValuePair<string, string> item2 in ModelMap.BlueprintToPrefab)
        {
            if (SeededPrefabs.TryGetValue(item2.Value, out var value))
            {
                BlueprintPrefabs[item2.Key] = value;
            }
        }
        ModLogger log2 = _log;
        if (log2 != null)
        {
            log2.Log($"weapon transforms: {num} prefab(s) rebuilt - re-equip or reopen the inventory");
        }
    }

    private static void EnsureShaders(GameObject wrapper)
    {
        Renderer[] componentsInChildren = wrapper.GetComponentsInChildren<Renderer>(includeInactive: true);
        for (int i = 0; i < componentsInChildren.Length; i++)
        {
            Material sharedMaterial = componentsInChildren[i].sharedMaterial;
            if (sharedMaterial == null)
            {
                _log.Warning("[visuals] " + wrapper.name + ": renderer without material");
                continue;
            }
            Shader shader = sharedMaterial.shader;
            string text = ((shader == null) ? "<null>" : shader.name);
            if (!(shader == null) && !(text == "Hidden/InternalErrorShader") && shader.isSupported)
            {
                if (LoggedOnce.Add("shader:" + text))
                {
                    _log.Log("[visuals] shader in use: " + text);
                }
            }
            else if (LoggedOnce.Add("shaderbroken:" + text))
            {
                _log.Log("[visuals] bundle shader '" + text + "' is not supported (variants stripped) - will graft the game's shader on first use");
            }
        }
    }

    internal static void GraftShaders(GameObject donor, GameObject target)
    {
        if (target == null)
        {
            return;
        }
        Shader shader = null;
        Renderer[] componentsInChildren;
        if (donor != null)
        {
            componentsInChildren = donor.GetComponentsInChildren<Renderer>(includeInactive: true);
            for (int i = 0; i < componentsInChildren.Length; i++)
            {
                Material sharedMaterial = componentsInChildren[i].sharedMaterial;
                if (sharedMaterial != null && sharedMaterial.shader != null && sharedMaterial.shader.isSupported)
                {
                    shader = sharedMaterial.shader;
                    break;
                }
            }
        }
        if (shader == null)
        {
            shader = Shader.Find("Owlcat/Lit");
        }
        if (shader == null)
        {
            if (LoggedOnce.Add("graftfail:" + target.name))
            {
                _log.Warning("[visuals] " + target.name + ": no usable shader (donor had none, Shader.Find failed)");
            }
            return;
        }
        componentsInChildren = target.GetComponentsInChildren<Renderer>(includeInactive: true);
        for (int i = 0; i < componentsInChildren.Length; i++)
        {
            Material sharedMaterial2 = componentsInChildren[i].sharedMaterial;
            if (!(sharedMaterial2 == null) && !(sharedMaterial2.shader == shader))
            {
                sharedMaterial2.shader = shader;
            }
        }
    }

    internal static GameObject GraftOntoDonor(string blueprintGuid, GameObject donor)
    {
        if (donor == null)
        {
            return null;
        }
        string text = (blueprintGuid ?? string.Empty) + "|" + donor.name;
        if (Grafts.TryGetValue(text, out var value) && value != null)
        {
            return value;
        }
        if (!RawPrefabs.TryGetValue(BlueprintPrefabGuid(blueprintGuid) ?? string.Empty, out var value2) || value2 == null)
        {
            return null;
        }
        GameObject gameObject = UnityEngine.Object.Instantiate(donor);
        gameObject.name = value2.name + "_hv";
        gameObject.transform.SetParent(Vault, false);
        gameObject.SetActive(true);
        Vector3 longAxis;
        Vector3 flatAxis;
        float num = DonorFrame(gameObject, out longAxis, out flatAxis);
        if (num < 0.01f)
        {
            num = MaxExtent(gameObject);
        }
        int num2 = 0;
        MeshFilter[] componentsInChildren = gameObject.GetComponentsInChildren<MeshFilter>(includeInactive: true);
        foreach (MeshFilter meshFilter in componentsInChildren)
        {
            if (meshFilter.sharedMesh != null)
            {
                meshFilter.sharedMesh = null;
                num2++;
            }
        }
        SkinnedMeshRenderer[] componentsInChildren2 = gameObject.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
        foreach (SkinnedMeshRenderer skinnedMeshRenderer in componentsInChildren2)
        {
            if (skinnedMeshRenderer.sharedMesh != null)
            {
                skinnedMeshRenderer.sharedMesh = null;
                num2++;
            }
        }
        Renderer[] componentsInChildren3 = gameObject.GetComponentsInChildren<Renderer>(includeInactive: true);
        for (int i = 0; i < componentsInChildren3.Length; i++)
        {
            componentsInChildren3[i].enabled = false;
        }
        GameObject gameObject2 = UnityEngine.Object.Instantiate(value2);
        gameObject2.name = "model";
        float num3 = ModelLength(gameObject2);
        if (num3 < 0.01f)
        {
            num3 = MaxExtent(gameObject2);
        }
        gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
        ModelTransforms.TransformSpec transformSpec = ModelTransforms.Resolve(value2.name, BlueprintPrefabGuid(blueprintGuid));
        float num4 = ((transformSpec.TargetLength > 0f) ? transformSpec.TargetLength : TargetLength(value2.name, num));
        float num5 = ((num4 > 0.01f && num3 > 0.01f) ? Mathf.Clamp(num4 / num3, 0.2f, 6f) : 1f);
        Quaternion identity = Quaternion.identity;
        gameObject2.transform.localRotation = identity * Quaternion.Euler(transformSpec.Euler);
        gameObject2.transform.localScale = new Vector3(transformSpec.Scale, transformSpec.Scale * num5, transformSpec.Scale);
        gameObject2.transform.localPosition = transformSpec.Offset;
        Track(value2.name, gameObject2.transform, num5, transformSpec.Euler);
        GraftShaders(donor, gameObject2);
        Grafts[text] = gameObject;
        return gameObject;
    }

    internal static void ApplyScimitarHandRoll(string blueprintGuid, GameObject rig, bool inHand, bool offHand)
    {
        if (!ModelMap.BlueprintToPrefab.TryGetValue(blueprintGuid, out var value) || !RawPrefabs.TryGetValue(value, out var value2) || value2 == null)
        {
            return;
        }
        Transform transform = rig.transform.Find("model");
        if (transform == null)
        {
            return;
        }
        float num = ((!inHand) ? 0f : (offHand ? (-90f) : 180f));
        transform.localRotation = Quaternion.Euler(ModelTransforms.Resolve(value2.name, value).Euler) * Quaternion.AngleAxis(num, Vector3.up);
    }

    private static float TargetLength(string prefabName, float donorExtent)
    {
        string text = prefabName ?? string.Empty;
        if (text.IndexOf("Staff", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("Spear", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("Halberd", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("Pike", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("Bardiche", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("Glaive", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("Polearm", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return Mathf.Max(2.4f, donorExtent * 1.4f);
        }
        if (text.IndexOf("Dagger", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("Knife", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return 0.55f;
        }
        return Mathf.Max(donorExtent * 1.15f, 1.15f);
    }

    private static Vector3[] Samples(Mesh mesh)
    {
        if (mesh.isReadable) return mesh.vertices;
        Bounds box = mesh.bounds;
        var points = new Vector3[8];
        for (int i = 0; i < points.Length; i++)
            points[i] = new Vector3((i & 1) == 0 ? box.min.x : box.max.x,
                (i & 2) == 0 ? box.min.y : box.max.y, (i & 4) == 0 ? box.min.z : box.max.z);
        return points;
    }

    private static float DonorFrame(GameObject rig, out Vector3 longAxis, out Vector3 flatAxis)
    {
        longAxis = Vector3.up;
        flatAxis = Vector3.forward;
        List<Vector3> list = new List<Vector3>(2048);
        MeshFilter[] componentsInChildren = rig.GetComponentsInChildren<MeshFilter>(includeInactive: true);
        foreach (MeshFilter meshFilter in componentsInChildren)
        {
            Mesh sharedMesh = meshFilter.sharedMesh;
            if (!(sharedMesh == null))
            {
                Vector3[] vertices = Samples(sharedMesh);
                Matrix4x4 matrix4x = rig.transform.worldToLocalMatrix * meshFilter.transform.localToWorldMatrix;
                int num = Mathf.Max(1, vertices.Length / 512);
                for (int j = 0; j < vertices.Length; j += num)
                {
                    list.Add(matrix4x.MultiplyPoint3x4(vertices[j]));
                }
            }
        }
        SkinnedMeshRenderer[] componentsInChildren2 = rig.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
        foreach (SkinnedMeshRenderer skinnedMeshRenderer in componentsInChildren2)
        {
            Mesh sharedMesh2 = skinnedMeshRenderer.sharedMesh;
            if (!(sharedMesh2 == null))
            {
                Vector3[] vertices2 = Samples(sharedMesh2);
                Matrix4x4 matrix4x2 = rig.transform.worldToLocalMatrix * skinnedMeshRenderer.transform.localToWorldMatrix;
                int num2 = Mathf.Max(1, vertices2.Length / 512);
                for (int k = 0; k < vertices2.Length; k += num2)
                {
                    list.Add(matrix4x2.MultiplyPoint3x4(vertices2[k]));
                }
            }
        }
        if (list.Count < 8)
        {
            return 0f;
        }
        Vector3 zero = Vector3.zero;
        for (int l = 0; l < list.Count; l++)
        {
            zero += list[l];
        }
        zero /= (float)list.Count;
        double num3 = 0.0;
        double num4 = 0.0;
        double num5 = 0.0;
        double num6 = 0.0;
        double num7 = 0.0;
        double num8 = 0.0;
        for (int m = 0; m < list.Count; m++)
        {
            Vector3 vector = list[m] - zero;
            num3 += (double)(vector.x * vector.x);
            num4 += (double)(vector.x * vector.y);
            num5 += (double)(vector.x * vector.z);
            num6 += (double)(vector.y * vector.y);
            num7 += (double)(vector.y * vector.z);
            num8 += (double)(vector.z * vector.z);
        }
        double[,] input = new double[3, 3]
        {
            { num3, num4, num5 },
            { num4, num6, num7 },
            { num5, num7, num8 }
        };
        double[] array = new double[3];
        double[,] array2 = new double[3, 3];
        Jacobi(input, array, array2);
        int num9 = 0;
        int num10 = 0;
        for (int n = 1; n < 3; n++)
        {
            if (array[n] > array[num9])
            {
                num9 = n;
            }
            if (array[n] < array[num10])
            {
                num10 = n;
            }
        }
        Vector3 vector2 = new Vector3((float)array2[0, num9], (float)array2[1, num9], (float)array2[2, num9]).normalized;
        Vector3 normalized = new Vector3((float)array2[0, num10], (float)array2[1, num10], (float)array2[2, num10]).normalized;
        if (vector2.sqrMagnitude < 0.5f || normalized.sqrMagnitude < 0.5f)
        {
            return 0f;
        }
        float num11 = float.MaxValue;
        float num12 = float.MinValue;
        for (int num13 = 0; num13 < list.Count; num13++)
        {
            float num14 = Vector3.Dot(list[num13], vector2);
            if (num14 < num11)
            {
                num11 = num14;
            }
            if (num14 > num12)
            {
                num12 = num14;
            }
        }
        if (Mathf.Abs(num11) > Mathf.Abs(num12))
        {
            vector2 = -vector2;
            float num15 = num11;
            num11 = 0f - num12;
            num12 = 0f - num15;
        }
        normalized = (normalized - vector2 * Vector3.Dot(normalized, vector2)).normalized;
        if (normalized.sqrMagnitude < 0.1f)
        {
            normalized = Vector3.Cross(vector2, Vector3.right).normalized;
        }
        longAxis = vector2;
        flatAxis = normalized;
        return num12 - num11;
    }

    private static void Jacobi(double[,] input, double[] values, double[,] vectors)
    {
        double[,] array = (double[,])input.Clone();
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                vectors[i, j] = ((i == j) ? 1.0 : 0.0);
            }
        }
        for (int k = 0; k < 32; k++)
        {
            if (Math.Abs(array[0, 1]) + Math.Abs(array[0, 2]) + Math.Abs(array[1, 2]) < 1E-12)
            {
                break;
            }
            for (int l = 0; l < 2; l++)
            {
                for (int m = l + 1; m < 3; m++)
                {
                    if (!(Math.Abs(array[l, m]) < 1E-15))
                    {
                        double num = (array[m, m] - array[l, l]) / (2.0 * array[l, m]);
                        double num2 = (double)Math.Sign(num) / (Math.Abs(num) + Math.Sqrt(num * num + 1.0));
                        if (Math.Abs(num) < 1E-12)
                        {
                            num2 = 1.0;
                        }
                        double num3 = 1.0 / Math.Sqrt(num2 * num2 + 1.0);
                        double num4 = num2 * num3;
                        for (int n = 0; n < 3; n++)
                        {
                            double num5 = array[n, l];
                            double num6 = array[n, m];
                            array[n, l] = num3 * num5 - num4 * num6;
                            array[n, m] = num4 * num5 + num3 * num6;
                        }
                        for (int num7 = 0; num7 < 3; num7++)
                        {
                            double num8 = array[l, num7];
                            double num9 = array[m, num7];
                            array[l, num7] = num3 * num8 - num4 * num9;
                            array[m, num7] = num4 * num8 + num3 * num9;
                        }
                        for (int num10 = 0; num10 < 3; num10++)
                        {
                            double num11 = vectors[num10, l];
                            double num12 = vectors[num10, m];
                            vectors[num10, l] = num3 * num11 - num4 * num12;
                            vectors[num10, m] = num4 * num11 + num3 * num12;
                        }
                    }
                }
            }
        }
        values[0] = array[0, 0];
        values[1] = array[1, 1];
        values[2] = array[2, 2];
    }

    private static float ModelLength(GameObject root)
    {
        float num = 0f;
        MeshFilter[] componentsInChildren = root.GetComponentsInChildren<MeshFilter>(includeInactive: true);
        foreach (MeshFilter meshFilter in componentsInChildren)
        {
            if (meshFilter.sharedMesh != null)
            {
                num = Mathf.Max(num, meshFilter.sharedMesh.bounds.size.y * Math.Abs(meshFilter.transform.lossyScale.y));
            }
        }
        SkinnedMeshRenderer[] componentsInChildren2 = root.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
        foreach (SkinnedMeshRenderer skinnedMeshRenderer in componentsInChildren2)
        {
            if (skinnedMeshRenderer.sharedMesh != null)
            {
                num = Mathf.Max(num, skinnedMeshRenderer.sharedMesh.bounds.size.y * Math.Abs(skinnedMeshRenderer.transform.lossyScale.y));
            }
        }
        float num2 = Mathf.Abs(root.transform.lossyScale.y);
        if (num > 0.0001f && num2 > 0.0001f)
        {
            num /= num2;
        }
        return num;
    }

    private static Bounds ComputeBounds(GameObject root)
    {
        Renderer[] componentsInChildren = root.GetComponentsInChildren<Renderer>(includeInactive: true);
        bool flag = false;
        Bounds result = new Bounds(root.transform.position, Vector3.zero);
        Renderer[] array = componentsInChildren;
        foreach (Renderer renderer in array)
        {
            if (!(renderer == null) && (!(renderer.sharedMaterial == null) || !(renderer.GetComponent<MeshFilter>() != null)))
            {
                if (!flag)
                {
                    result = renderer.bounds;
                    flag = true;
                }
                else
                {
                    result.Encapsulate(renderer.bounds);
                }
            }
        }
        if (!flag)
        {
            result = new Bounds(root.transform.position, Vector3.zero);
        }
        return result;
    }

    private static float MeshExtent(GameObject root)
    {
        float num = 0f;
        MeshFilter[] componentsInChildren = root.GetComponentsInChildren<MeshFilter>(includeInactive: true);
        for (int i = 0; i < componentsInChildren.Length; i++)
        {
            Mesh sharedMesh = componentsInChildren[i].sharedMesh;
            if (!(sharedMesh == null))
            {
                Vector3 vector = Vector3.Scale(sharedMesh.bounds.size, componentsInChildren[i].transform.lossyScale);
                num = Mathf.Max(num, Mathf.Max(vector.x, Mathf.Max(vector.y, vector.z)));
            }
        }
        SkinnedMeshRenderer[] componentsInChildren2 = root.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
        for (int j = 0; j < componentsInChildren2.Length; j++)
        {
            Mesh sharedMesh2 = componentsInChildren2[j].sharedMesh;
            if (!(sharedMesh2 == null))
            {
                Vector3 vector2 = Vector3.Scale(sharedMesh2.bounds.size, componentsInChildren2[j].transform.lossyScale);
                num = Mathf.Max(num, Mathf.Max(vector2.x, Mathf.Max(vector2.y, vector2.z)));
            }
        }
        return num;
    }

    private static float MaxExtent(GameObject root)
    {
        bool flag = false;
        Bounds bounds = default(Bounds);
        Renderer[] componentsInChildren = root.GetComponentsInChildren<Renderer>(includeInactive: true);
        foreach (Renderer renderer in componentsInChildren)
        {
            if (!(renderer == null))
            {
                if (!flag)
                {
                    bounds = renderer.bounds;
                    flag = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }
        }
        if (!flag)
        {
            return 0f;
        }
        Vector3 size = bounds.size;
        return Mathf.Max(size.x, Mathf.Max(size.y, size.z));
    }

    private static string BlueprintPrefabGuid(string blueprintGuid)
    {
        if (blueprintGuid == null || !ModelMap.BlueprintToPrefab.TryGetValue(blueprintGuid, out var value))
        {
            return null;
        }
        return value;
    }

    internal static bool IsRedirected(string blueprintGuid)
    {
        if (!string.IsNullOrEmpty(blueprintGuid))
        {
            return Redirected.Contains(blueprintGuid);
        }
        return false;
    }

    internal static bool PrepareFor(string blueprintGuid, string donorAssetId)
    {
        if (string.IsNullOrEmpty(blueprintGuid) || string.IsNullOrEmpty(donorAssetId))
        {
            return false;
        }
        string text = BlueprintPrefabGuid(blueprintGuid);
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }
        if (Redirected.Contains(blueprintGuid))
        {
            return true;
        }
        GameObject gameObject;
        try
        {
            gameObject = ResourcesLibrary.TryGetResource<GameObject>(donorAssetId, ignorePreloadWarning: true, hold: true);
        }
        catch (Exception ex)
        {
            ModLogger log = _log;
            if (log != null)
            {
                log.Warning("[visuals] donor load failed for " + blueprintGuid + ": " + ex.Message);
            }
            return false;
        }
        if (gameObject == null)
        {
            ModLogger log2 = _log;
            if (log2 != null)
            {
                log2.Warning("[visuals] donor missing for " + blueprintGuid + " (" + donorAssetId + ")");
            }
            return false;
        }
        GameObject gameObject2 = GraftOntoDonor(blueprintGuid, gameObject);
        if (gameObject2 == null)
        {
            return false;
        }
        if (!Seed(text, gameObject2))
        {
            return false;
        }
        ReplaceSeed(text, gameObject2);
        Redirected.Add(blueprintGuid);
        return true;
    }

    private static GameObject BuildWrapper(GameObject source, string prefabGuid)
    {
        ModelTransforms.TransformSpec transformSpec = ModelTransforms.Resolve(source.name, prefabGuid);
        GameObject gameObject = new GameObject(source.name + "_hv");
        gameObject.transform.SetParent(Vault, false);
        gameObject.SetActive(true);
        GameObject gameObject2 = UnityEngine.Object.Instantiate(source);
        gameObject2.name = "model";
        gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
        gameObject2.transform.localPosition = transformSpec.Offset;
        gameObject2.transform.localEulerAngles = transformSpec.Euler;
        gameObject2.transform.localScale = Vector3.one * transformSpec.Scale;
        return gameObject;
    }

    private static void CacheResourceLibrary()
    {
        _loadedResources = typeof(ResourcesLibrary).GetProperty("LoadedResources", BindingFlags.Static | BindingFlags.Public)?.GetValue(null, null);
        _loadedResourceType = typeof(ResourcesLibrary).GetNestedType("LoadedResource", BindingFlags.Public | BindingFlags.NonPublic);
        if (_loadedResourceType == null)
        {
            return;
        }
        ConstructorInfo[] constructors = _loadedResourceType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        foreach (ConstructorInfo constructorInfo in constructors)
        {
            ParameterInfo[] parameters = constructorInfo.GetParameters();
            if (parameters.Length == 1 && parameters[0].ParameterType == typeof(UnityEngine.Object))
            {
                _loadedResourceCtor = constructorInfo;
                _loadedResourceField = _loadedResourceType.GetField("Resource");
                _loadedAssetIdField = _loadedResourceType.GetField("AssetId");
                _loadedRequestCounter = _loadedResourceType.GetField("RequestCounter");
                _loadedHandleCounter = _loadedResourceType.GetField("HandleCounter");
                break;
            }
        }
    }

    private static bool Seed(string guid, GameObject prefab)
    {
        IDictionary dictionary = _loadedResources as IDictionary;
        if (_loadedResourceCtor == null || dictionary == null)
        {
            return false;
        }
        try
        {
            object obj = _loadedResourceCtor.Invoke(new object[1] { prefab });
            _loadedAssetIdField?.SetValue(obj, guid);
            _loadedResourceField?.SetValue(obj, prefab);
            _loadedRequestCounter?.SetValue(obj, 1);
            _loadedHandleCounter?.SetValue(obj, 1);
            dictionary[guid] = obj;
            return true;
        }
        catch (Exception ex)
        {
            ModLogger log = _log;
            if (log != null)
            {
                log.Error("weapon visuals: seeding failed for " + guid + ": " + ex);
            }
            return false;
        }
    }
}
