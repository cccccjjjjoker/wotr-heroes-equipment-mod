using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Kingmaker.Blueprints;
using UnityEngine;
using UnityModManagerNet;

namespace HeroesWeaponVisuals
{
    /// <summary>
    /// Loads HeroesWeapons_content once, wraps every prefab in a transform-carrying root and
    /// publishes it into ResourcesLibrary's private resource cache under its own guid, so both
    /// PrefabLink.Load (blueprint route) and our hand-slot override resolve to the same object.
    /// </summary>
    internal static class WeaponBundle
    {
        internal const string BundleName = "HeroesWeapons_content";

        private static string _root;
        private static UnityModManager.ModEntry.ModLogger _log;
        private static AssetBundle _bundle;
        private static bool _loaded;

        private static readonly Dictionary<string, GameObject> SeededPrefabs =
            new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, GameObject> BlueprintPrefabs =
            new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

        /// <summary>guid -> untouched prefab straight out of the bundle (no wrapper around it).</summary>
        private static readonly Dictionary<string, GameObject> RawPrefabs =
            new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

        /// <summary>blueprint guid + donor name -> our mesh grafted onto a clone of the donor rig.</summary>
        private static readonly Dictionary<string, GameObject> Grafts =
            new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<string> LoggedOnce =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static object _loadedResources;
        private static Type _loadedResourceType;
        private static ConstructorInfo _loadedResourceCtor;
        private static FieldInfo _loadedResourceField;
        private static FieldInfo _loadedAssetIdField;
        private static FieldInfo _loadedRequestCounter;
        private static FieldInfo _loadedHandleCounter;

        internal static int PrefabCount => SeededPrefabs.Count;
        internal static int BoundBlueprints => BlueprintPrefabs.Count;
        internal static bool Loaded => _loaded;

        internal static void Init(string modPath, UnityModManager.ModEntry.ModLogger log)
        {
            _root = modPath;
            _log = log;

            string path = Path.Combine(modPath, "AssetBundles", BundleName);
            if (!File.Exists(path))
            {
                _log.Error($"weapon visuals disabled: bundle not found at {path}");
                return;
            }

            _bundle = AssetBundle.LoadFromFile(path);
            if (_bundle == null)
            {
                _log.Error($"weapon visuals disabled: AssetBundle.LoadFromFile returned null for {path}");
                return;
            }

            CacheResourceLibrary();
            if (_loadedResources == null)
            {
                _log.Error("weapon visuals disabled: ResourcesLibrary.LoadedResources not reachable");
                return;
            }

            GameObject[] all = _bundle.LoadAllAssets<GameObject>();

            int seeded = 0;
            foreach (string prefabGuid in ModelMap.PrefabGuids)
            {
                GameObject prefab = _bundle.LoadAsset<GameObject>(prefabGuid);
                if (prefab == null)
                {
                    _log.Warning($"weapon visuals: bundle asset missing for guid {prefabGuid}");
                    continue;
                }

                GameObject wrapper = BuildWrapper(prefab, prefabGuid);
                EnsureShaders(wrapper);
                if (!Seed(prefabGuid, wrapper))
                {
                    continue;
                }

                SeededPrefabs[prefabGuid] = wrapper;
                RawPrefabs[prefabGuid] = prefab;
                seeded++;
            }

            foreach (KeyValuePair<string, string> pair in ModelMap.BlueprintToPrefab)
            {
                GameObject prefab;
                if (SeededPrefabs.TryGetValue(pair.Value, out prefab))
                {
                    BlueprintPrefabs[pair.Key] = prefab;
                }
            }

            _loaded = true;
            _log.Log($"weapon visuals: bundle '{BundleName}' -> {all.Length} prefabs, {seeded} seeded into cache, "
                     + $"{BlueprintPrefabs.Count} blueprints bound, {new FileInfo(path).Length / 1024} KiB");
        }


        // ---- live instances (placement tuner) ------------------------------------------------

        internal sealed class LiveModel
        {
            internal Transform Transform;
            internal float Fit;
            internal Vector3 Euler;
            internal string PrefabName;
        }

        private static readonly Dictionary<string, List<LiveModel>> Live =
            new Dictionary<string, List<LiveModel>>(StringComparer.OrdinalIgnoreCase);

        internal static string LastPrefabName;

        private static void Track(string prefabName, Transform transform, float fit, Vector3 euler)
        {
            List<LiveModel> list;
            if (!Live.TryGetValue(prefabName, out list))
            {
                list = new List<LiveModel>();
                Live[prefabName] = list;
            }

            list.Add(new LiveModel { Transform = transform, Fit = fit, Euler = euler, PrefabName = prefabName });
            LastPrefabName = prefabName;
        }

        /// <summary>Re-applies the current spec to every spawned copy of one prefab (keeps the fit).</summary>
        internal static int ApplySpec(string prefabName)
        {
            List<LiveModel> list;
            if (string.IsNullOrEmpty(prefabName) || !Live.TryGetValue(prefabName, out list))
            {
                return 0;
            }

            ModelTransforms.TransformSpec spec = ModelTransforms.Resolve(prefabName, null);
            int applied = 0;
            foreach (LiveModel live in list)
            {
                if (live.Transform == null)
                {
                    continue;
                }

                live.Transform.localPosition = spec.Offset;
                live.Transform.localRotation = Quaternion.Euler(live.Euler);
                live.Transform.localScale = new Vector3(spec.Scale, spec.Scale * live.Fit, spec.Scale);
                applied++;
            }

            return applied;
        }

        internal static void ClearLive()
        {
            Live.Clear();
        }

        internal static bool TryGetPrefab(string blueprintGuid, out GameObject prefab)
        {
            return BlueprintPrefabs.TryGetValue(blueprintGuid ?? string.Empty, out prefab);
        }

        /// <summary>true the first time this key is logged - keeps the player log readable.</summary>
        internal static bool LogOnce(string key)
        {
            return LoggedOnce.Add(key ?? string.Empty);
        }

        internal static void Reload()
        {
            ClearLive();
            if (_bundle == null)
            {
                _log?.Log("weapon transforms: bundle not loaded");
                return;
            }

            ModelTransforms.Reload();

            foreach (GameObject graft in Grafts.Values)
            {
                if (graft != null)
                {
                    UnityEngine.Object.Destroy(graft);
                }
            }

            Grafts.Clear();

            int rebuilt = 0;
            foreach (KeyValuePair<string, GameObject> pair in new Dictionary<string, GameObject>(SeededPrefabs))
            {
                GameObject source = _bundle.LoadAsset<GameObject>(pair.Key);
                if (source == null)
                {
                    continue;
                }

                GameObject fresh = BuildWrapper(source, pair.Key);
                if (!Seed(pair.Key, fresh))
                {
                    continue;
                }

                SeededPrefabs[pair.Key] = fresh;
                rebuilt++;
            }

            foreach (KeyValuePair<string, string> pair in ModelMap.BlueprintToPrefab)
            {
                GameObject prefab;
                if (SeededPrefabs.TryGetValue(pair.Value, out prefab))
                {
                    BlueprintPrefabs[pair.Key] = prefab;
                }
            }

            _log?.Log($"weapon transforms: {rebuilt} prefab(s) rebuilt - re-equip or reopen the inventory");
        }

        /// <summary>
        /// Our standalone bundle carries no dependency manifest, so a material whose shader lives in
        /// the game's utility_shaders bundle can come back with the error shader. Repair it in place
        /// and say so in the log instead of rendering a magenta weapon.
        /// </summary>
        private static void EnsureShaders(GameObject wrapper)
        {
            foreach (Renderer renderer in wrapper.GetComponentsInChildren<Renderer>(true))
            {
                Material material = renderer.sharedMaterial;
                if (material == null)
                {
                    _log.Warning($"[visuals] {wrapper.name}: renderer without material");
                    continue;
                }

                Shader shader = material.shader;
                string shaderName = shader == null ? "<null>" : shader.name;
                bool broken = shader == null
                              || shaderName == "Hidden/InternalErrorShader"
                              || !shader.isSupported;

                if (!broken)
                {
                    if (LoggedOnce.Add("shader:" + shaderName))
                    {
                        _log.Log($"[visuals] shader in use: {shaderName}");
                    }

                    continue;
                }

                // The bundle's own copy of the shader has its variants stripped by the build
                // preprocessor, so it reports isSupported=false and draws nothing. The working
                // instance lives in the game's utility_shaders bundle and is grafted on first use
                // from the prefab the game itself was about to spawn (see GraftShaders).
                if (LoggedOnce.Add("shaderbroken:" + shaderName))
                {
                    _log.Log($"[visuals] bundle shader '{shaderName}' is not supported "
                             + "(variants stripped) - will graft the game's shader on first use");
                }
            }
        }

        /// <summary>
        /// Copies the shader of the prefab the game wanted (a native weapon, so its materials use the
        /// live Owlcat/Lit from utility_shaders) onto our materials. Without this the bundle's own
        /// shader asset - stripped of variants at build time - leaves the mesh completely undrawn.
        /// </summary>
        internal static void GraftShaders(GameObject donor, GameObject target)
        {
            if (target == null)
            {
                return;
            }

            Shader shader = null;
            string source = "<none>";
            if (donor != null)
            {
                foreach (Renderer renderer in donor.GetComponentsInChildren<Renderer>(true))
                {
                    Material material = renderer.sharedMaterial;
                    if (material != null && material.shader != null && material.shader.isSupported)
                    {
                        shader = material.shader;
                        source = donor.name;
                        break;
                    }
                }
            }

            if (shader == null)
            {
                shader = Shader.Find("Owlcat/Lit");
                source = "<Shader.Find>";
            }

            if (shader == null)
            {
                if (LoggedOnce.Add("graftfail:" + target.name))
                {
                    _log.Warning($"[visuals] {target.name}: no usable shader (donor had none, Shader.Find failed)");
                }

                return;
            }

            int patched = 0;
            foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
            {
                Material material = renderer.sharedMaterial;
                if (material == null || material.shader == shader)
                {
                    continue;
                }

                material.shader = shader;
                patched++;
            }

            if (patched > 0 && LoggedOnce.Add("graft:" + target.name))
            {
                _log.Log($"[visuals] {target.name}: grafted shader '{shader.name}' from {source} onto {patched} material(s)");
            }
        }

        /// <summary>
        /// Returns our mesh parented under a clone of the prefab the game was about to spawn.
        /// A bare wrapper is not enough: UnitViewHandSlotData reads EquipmentOffsets off the *root*
        /// only and uses it for the per-slot grip offsets (m_OffHand / m_DollRoomOffHand), the IK
        /// race offsets and the joint/flail anchors. Without that component the weapon is dropped at
        /// the bone origin with identity rotation, which is exactly what looks broken in the off hand.
        /// Cloning the donor keeps every one of those references wired to a live hierarchy; we only
        /// switch its own renderers off and slide ours in.
        /// </summary>
        internal static GameObject GraftOntoDonor(string blueprintGuid, GameObject donor)
        {
            if (donor == null)
            {
                return null;
            }

            string key = (blueprintGuid ?? string.Empty) + "|" + donor.name;
            GameObject cached;
            if (Grafts.TryGetValue(key, out cached) && cached != null)
            {
                return cached;
            }

            GameObject raw;
            if (!RawPrefabs.TryGetValue(BlueprintPrefabGuid(blueprintGuid) ?? string.Empty, out raw) || raw == null)
            {
                return null;
            }

            GameObject rig = UnityEngine.Object.Instantiate(donor);
            rig.name = raw.name + "_hv";
            UnityEngine.Object.DontDestroyOnLoad(rig);

            // measure the donor before its renderers go dark - the native weapon defines what the
            // slot, the animations and the other party members expect a weapon of this kind to be
            // mesh-space measurement: renderer.bounds is only valid once a renderer has been
            // updated at least once, and half our prefabs get their geometry torn out below, so the
            // authoritative length is the mesh's own bounds scaled by its transform.
            // 用 donor 网格的主成分定"刃轴 / 刃面法线"。包围盒不可靠：法杖的装饰布让盒子在 Z 上
            // 更长，于是整根杖被翻 180°；PCA 只看几何本身的走向。
            Vector3 donorAxis;
            Vector3 donorFlat;
            float donorExtent = DonorFrame(rig, out donorAxis, out donorFlat);
            if (donorExtent < 0.01f)
                donorExtent = MaxExtent(rig);

            // enabled=false is not enough: UnitViewHandSlotData.AttachModel caches every renderer
            // under the model (GetComponentsInChildren) and ShowItem then does
            // `renderer.enabled = isVisible` on that list - which turns the donor's mesh back on and
            // leaves two weapons drawn on top of each other. Take the geometry away instead; the
            // transforms, colliders and EquipmentOffsets references stay intact.
            int stripped = 0;
            foreach (MeshFilter filter in rig.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh != null)
                {
                    filter.sharedMesh = null;
                    stripped++;
                }
            }

            foreach (SkinnedMeshRenderer skinned in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skinned.sharedMesh != null)
                {
                    skinned.sharedMesh = null;
                    stripped++;
                }
            }

            foreach (Renderer renderer in rig.GetComponentsInChildren<Renderer>(true))
            {
                renderer.enabled = false;
            }

            GameObject model = UnityEngine.Object.Instantiate(raw);
            model.name = "model";

            float modelLength = ModelLength(model);
            if (modelLength < 0.01f)
                modelLength = MaxExtent(model);

            model.transform.SetParent(rig.transform, false);

            ModelTransforms.TransformSpec spec = ModelTransforms.Resolve(raw.name, BlueprintPrefabGuid(blueprintGuid));

            // 长度：不再照抄 donor。近战沿用原版量级（donor 的网格长度就是游戏里给这类武器定的
            // 尺寸），法杖/长柄按实机观感放大——用户的判断是"现在这根法杖要两倍才正常"。
            float target = spec.TargetLength > 0f ? spec.TargetLength : TargetLength(raw.name, donorExtent);
            float stretch = target > 0.01f && modelLength > 0.01f
                ? Mathf.Clamp(target / modelLength, 0.2f, 6f)
                : 1f;

            // 朝向：不转。游戏给武器准备的 rig 本来就是"握把在原点、刃朝 +Y、刃面法线朝 +Z"，
            // 我们从 GOBJ 导出时也是同一套约定（实测源文件就是 Y 上、握把贴原点），两边一致，
            // 任何自动旋转都只会把它弄反：按名字猜把近战全翻成握反，按包围盒把法杖翻 180°，
            // 按 PCA 又把海盗王的刃转上去。默认 identity，个别歪的按名字写进 weapon-transforms.json。
            Quaternion auto = Quaternion.identity;

            model.transform.localRotation = auto * Quaternion.Euler(spec.Euler);
            // 只顺着刀身/杖身拉长，横向粗细保持原样——之前整体等比放大把法杖杆子一起撑粗了
            model.transform.localScale = new Vector3(spec.Scale, spec.Scale * stretch, spec.Scale);
            // 握把对齐 donor 原点：不再按包围盒中心对中，否则剑会整体上移（海盗王"太靠上"就是这个）
            model.transform.localPosition = spec.Offset;

            if (LoggedOnce.Add("fit:" + key))
            {
                _log?.Log($"[visuals] {rig.name}: stretch x{stretch:0.###} target {target:0.###}m "
                          + $"(donor '{donor.name}' {donorExtent:0.###}m, ours {modelLength:0.###}m, "
                          + $"json scale {spec.Scale:0.###}, "
                          + $"euler {spec.Euler.x:0.#}/{spec.Euler.y:0.#}/{spec.Euler.z:0.#})");
            }

            Track(raw.name, model.transform, stretch, spec.Euler);

            GraftShaders(donor, model);

            Grafts[key] = rig;
            if (LoggedOnce.Add("rig:" + key))
            {
                _log?.Log($"[visuals] {rig.name}: grafted onto donor rig '{donor.name}' "
                          + $"(EquipmentOffsets kept, donor renderers hidden)");
            }

            return rig;
        }

        internal static void ApplyScimitarHandRoll(string blueprintGuid, GameObject rig, bool inHand, bool offHand)
        {
            if (!ModelMap.BlueprintToPrefab.TryGetValue(blueprintGuid, out string prefabGuid)
                || !RawPrefabs.TryGetValue(prefabGuid, out GameObject raw) || raw == null)
            {
                return;
            }

            Transform model = rig.transform.Find("model");
            if (model == null)
            {
                return;
            }

            // Apply after the donor's hand offsets. Rotate just the blade model around its
            // length. Reapply from the configured baseline on every grip or sheath change.
            // In the off-hand pose, +90 rolls the edge from 3 to 12 o'clock.
            float roll = inHand ? (offHand ? -90f : 180f) : 0f;
            ModelTransforms.TransformSpec spec = ModelTransforms.Resolve(raw.name, prefabGuid);
            model.localRotation = Quaternion.Euler(spec.Euler) * Quaternion.AngleAxis(roll, Vector3.up);
            if (inHand && LoggedOnce.Add($"scimitar-grip:{blueprintGuid}:{offHand}"))
            {
                _log?.Log($"[visuals] {raw.name}: scimitar {(offHand ? "off" : "main")}-hand roll {roll:0} degrees");
            }
        }

        /// <summary>Longest axis of the combined renderer bounds, in metres.</summary>


        /// <summary>
        /// Base orientation for our model, which always exports as +Y = blade/tip with the grip at
        /// the origin. The donor's bounding box turned out to be too weak a hint (a quarterstaff's
        /// box is longer along Z once its cloth strips are counted, which flipped every staff upside
        /// down), so this now keys off the native weapon family instead: swords hang blade-down in
        /// the doll, everything else keeps +Y. Anything still off is a per-weapon json euler.
        /// </summary>
        /// <summary>
        /// 目标长度（米）。近战沿用原版尺寸，法杖/长柄放大到实机观感正常的两倍左右。
        /// 用户明确说过：长度不必照原版，法杖目前至少得翻倍。
        /// </summary>
        private static float TargetLength(string prefabName, float donorExtent)
        {
            string n = prefabName ?? string.Empty;
            bool pole = n.IndexOf("Staff", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Spear", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Halberd", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Pike", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Bardiche", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Glaive", StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Polearm", StringComparison.OrdinalIgnoreCase) >= 0;
            if (pole)
                return Mathf.Max(2.4f, donorExtent * 1.4f);

            bool light = n.IndexOf("Dagger", StringComparison.OrdinalIgnoreCase) >= 0
                         || n.IndexOf("Knife", StringComparison.OrdinalIgnoreCase) >= 0;
            if (light)
                return 0.55f;

            return Mathf.Max(donorExtent * 1.15f, 1.15f);
        }

        /// <summary>
        /// donor 的根节点原点就在握把上：几何体质量偏向哪一侧，刃/杖头就朝哪一侧。
        /// 我们的模型握把在原点、刃尖朝 +Y、刃面法线朝 +Z，于是把 +Y 转到质量方向，
        /// 再绕刃轴把 +Z 转到 donor 最薄的那根轴上。
        /// </summary>
        /// <summary>
        /// donor 网格的主成分：最大方差方向 = 刃/杖身的长轴，最小方差方向 = 刃面法线（薄的那一维）。
        /// 长轴的正负号按"离握把更远的那一头"定，这样刃尖不会反。
        /// </summary>
        private static float DonorFrame(GameObject rig, out Vector3 longAxis, out Vector3 flatAxis)
        {
            longAxis = Vector3.up;
            flatAxis = Vector3.forward;

            List<Vector3> points = new List<Vector3>(2048);
            foreach (MeshFilter filter in rig.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = filter.sharedMesh;
                if (mesh == null)
                    continue;
                Vector3[] vertices = mesh.vertices;
                Matrix4x4 toRig = rig.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                int step = Mathf.Max(1, vertices.Length / 512);
                for (int i = 0; i < vertices.Length; i += step)
                    points.Add(toRig.MultiplyPoint3x4(vertices[i]));
            }

            foreach (SkinnedMeshRenderer skinned in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh mesh = skinned.sharedMesh;
                if (mesh == null)
                    continue;
                Vector3[] vertices = mesh.vertices;
                Matrix4x4 toRig = rig.transform.worldToLocalMatrix * skinned.transform.localToWorldMatrix;
                int step = Mathf.Max(1, vertices.Length / 512);
                for (int i = 0; i < vertices.Length; i += step)
                    points.Add(toRig.MultiplyPoint3x4(vertices[i]));
            }

            if (points.Count < 8)
                return 0f;

            Vector3 mean = Vector3.zero;
            for (int i = 0; i < points.Count; i++)
                mean += points[i];
            mean /= points.Count;

            double xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 d = points[i] - mean;
                xx += d.x * d.x; xy += d.x * d.y; xz += d.x * d.z;
                yy += d.y * d.y; yz += d.y * d.z; zz += d.z * d.z;
            }

            double[,] a = { { xx, xy, xz }, { xy, yy, yz }, { xz, yz, zz } };
            double[] values = new double[3];
            double[,] vectors = new double[3, 3];
            Jacobi(a, values, vectors);

            int iMax = 0, iMin = 0;
            for (int i = 1; i < 3; i++)
            {
                if (values[i] > values[iMax]) iMax = i;
                if (values[i] < values[iMin]) iMin = i;
            }

            Vector3 axis = new Vector3((float)vectors[0, iMax], (float)vectors[1, iMax], (float)vectors[2, iMax]).normalized;
            Vector3 flat = new Vector3((float)vectors[0, iMin], (float)vectors[1, iMin], (float)vectors[2, iMin]).normalized;
            if (axis.sqrMagnitude < 0.5f || flat.sqrMagnitude < 0.5f)
                return 0f;

            float minProj = float.MaxValue;
            float maxProj = float.MinValue;
            for (int i = 0; i < points.Count; i++)
            {
                float proj = Vector3.Dot(points[i], axis);
                if (proj < minProj) minProj = proj;
                if (proj > maxProj) maxProj = proj;
            }

            // 刃尖朝"离握把更远"的那一头
            if (Mathf.Abs(minProj) > Mathf.Abs(maxProj))
            {
                axis = -axis;
                float tmp = minProj;
                minProj = -maxProj;
                maxProj = -tmp;
            }

            // 法线正交化，避免非正交基让 LookRotation 抖动
            flat = (flat - axis * Vector3.Dot(flat, axis)).normalized;
            if (flat.sqrMagnitude < 0.1f)
                flat = Vector3.Cross(axis, Vector3.right).normalized;

            longAxis = axis;
            flatAxis = flat;
            return maxProj - minProj;
        }

        /// <summary>3x3 对称矩阵的 Jacobi 特征分解（按列存特征向量）。</summary>
        private static void Jacobi(double[,] input, double[] values, double[,] vectors)
        {
            double[,] m = (double[,])input.Clone();
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++)
                    vectors[i, j] = i == j ? 1.0 : 0.0;
            }

            for (int sweep = 0; sweep < 32; sweep++)
            {
                double off = Math.Abs(m[0, 1]) + Math.Abs(m[0, 2]) + Math.Abs(m[1, 2]);
                if (off < 1e-12)
                    break;

                for (int p = 0; p < 2; p++)
                {
                    for (int q = p + 1; q < 3; q++)
                    {
                        if (Math.Abs(m[p, q]) < 1e-15)
                            continue;

                        double theta = (m[q, q] - m[p, p]) / (2.0 * m[p, q]);
                        double t = Math.Sign(theta) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1.0));
                        if (Math.Abs(theta) < 1e-12)
                            t = 1.0;
                        double c = 1.0 / Math.Sqrt(t * t + 1.0);
                        double sn = t * c;

                        for (int k = 0; k < 3; k++)
                        {
                            double mkp = m[k, p];
                            double mkq = m[k, q];
                            m[k, p] = c * mkp - sn * mkq;
                            m[k, q] = sn * mkp + c * mkq;
                        }

                        for (int k = 0; k < 3; k++)
                        {
                            double mpk = m[p, k];
                            double mqk = m[q, k];
                            m[p, k] = c * mpk - sn * mqk;
                            m[q, k] = sn * mpk + c * mqk;
                        }

                        for (int k = 0; k < 3; k++)
                        {
                            double vkp = vectors[k, p];
                            double vkq = vectors[k, q];
                            vectors[k, p] = c * vkp - sn * vkq;
                            vectors[k, q] = sn * vkp + c * vkq;
                        }
                    }
                }
            }

            values[0] = m[0, 0];
            values[1] = m[1, 1];
            values[2] = m[2, 2];
        }

        /// <summary>模型沿自身 +Y（刃尖方向）的长度，局部单位。</summary>
        private static float ModelLength(GameObject root)
        {
            float best = 0f;
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh != null)
                    best = Mathf.Max(best, filter.sharedMesh.bounds.size.y * Math.Abs(filter.transform.lossyScale.y));
            }

            foreach (SkinnedMeshRenderer skinned in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skinned.sharedMesh != null)
                    best = Mathf.Max(best, skinned.sharedMesh.bounds.size.y * Math.Abs(skinned.transform.lossyScale.y));
            }

            float rootScale = Mathf.Abs(root.transform.lossyScale.y);
            if (best > 0.0001f && rootScale > 0.0001f)
                best /= rootScale;
            return best;
        }

        /// <summary>World-space bounds over every renderer under the object (disabled ones included).</summary>
        private static Bounds ComputeBounds(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            bool has = false;
            Bounds bounds = new Bounds(root.transform.position, Vector3.zero);
            foreach (Renderer renderer in renderers)
            {
                if (renderer == null || renderer.sharedMaterial == null && renderer.GetComponent<MeshFilter>() != null)
                {
                    continue;
                }

                if (!has)
                {
                    bounds = renderer.bounds;
                    has = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            if (!has)
            {
                bounds = new Bounds(root.transform.position, Vector3.zero);
            }

            return bounds;
        }

        /// <summary>
        /// Longest世界边长，按 mesh.bounds × lossyScale 计算。用于 donor 与我们的模型互相比长度：
        /// renderer.bounds 依赖渲染器本帧是否 active，被剥掉几何或尚未激活时会给出 0 或旧值，
        /// 这正是之前近战武器普遍偏短（fit 被低估）的原因。
        /// </summary>
        private static float MeshExtent(GameObject root)
        {
            float best = 0f;
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                Mesh mesh = filters[i].sharedMesh;
                if (mesh == null)
                    continue;
                Vector3 size = Vector3.Scale(mesh.bounds.size, filters[i].transform.lossyScale);
                best = Mathf.Max(best, Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
            }

            SkinnedMeshRenderer[] skinned = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skinned.Length; i++)
            {
                Mesh mesh = skinned[i].sharedMesh;
                if (mesh == null)
                    continue;
                Vector3 size = Vector3.Scale(mesh.bounds.size, skinned[i].transform.lossyScale);
                best = Mathf.Max(best, Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
            }

            return best;
        }

        private static float MaxExtent(GameObject root)
        {
            bool any = false;
            Bounds bounds = default(Bounds);
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null)
                {
                    continue;
                }

                if (!any)
                {
                    bounds = renderer.bounds;
                    any = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            if (!any)
            {
                return 0f;
            }

            Vector3 size = bounds.size;
            return Mathf.Max(size.x, Mathf.Max(size.y, size.z));
        }

        private static string BlueprintPrefabGuid(string blueprintGuid)
        {
            string prefabGuid;
            return blueprintGuid != null && ModelMap.BlueprintToPrefab.TryGetValue(blueprintGuid, out prefabGuid)
                ? prefabGuid
                : null;
        }

        private static readonly HashSet<string> Redirected =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal static bool IsRedirected(string blueprintGuid)
        {
            return !string.IsNullOrEmpty(blueprintGuid) && Redirected.Contains(blueprintGuid);
        }

        /// <summary>
        /// 把蓝图自己的 m_WeaponModel 指到我们打包/嫁接好的 prefab。这样装备栏纸娃娃、场景里的角色、
        /// 读档重建全都走游戏自己的 PrefabLink，而不是只依赖 GetFxPrefab 那条补丁。
        /// donor 用蓝图原本的 AssetId（原生 prefab），因为要继承它的 EquipmentOffsets。
        /// </summary>
        internal static bool PrepareFor(string blueprintGuid, string donorAssetId)
        {
            if (string.IsNullOrEmpty(blueprintGuid) || string.IsNullOrEmpty(donorAssetId))
                return false;

            string prefabGuid = BlueprintPrefabGuid(blueprintGuid);
            if (string.IsNullOrEmpty(prefabGuid))
                return false;
            if (Redirected.Contains(blueprintGuid))
                return true;

            GameObject donor;
            try
            {
                donor = ResourcesLibrary.TryGetResource<GameObject>(donorAssetId, true, true);
            }
            catch (Exception e)
            {
                _log?.Warning("[visuals] donor load failed for " + blueprintGuid + ": " + e.Message);
                return false;
            }

            if (donor == null)
            {
                _log?.Warning("[visuals] donor missing for " + blueprintGuid + " (" + donorAssetId + ")");
                return false;
            }

            GameObject rig = GraftOntoDonor(blueprintGuid, donor);
            if (rig == null)
                return false;
            if (!Seed(prefabGuid, rig))
                return false;

            SeededPrefabs[prefabGuid] = rig;
            Redirected.Add(blueprintGuid);
            return true;
        }

        private static GameObject BuildWrapper(GameObject source, string prefabGuid)
        {
            ModelTransforms.TransformSpec spec = ModelTransforms.Resolve(source.name, prefabGuid);

            GameObject root = new GameObject(source.name + "_hv");
            UnityEngine.Object.DontDestroyOnLoad(root);

            GameObject child = UnityEngine.Object.Instantiate(source);
            child.name = "model";
            child.transform.SetParent(root.transform, false);
            child.transform.localPosition = spec.Offset;
            child.transform.localEulerAngles = spec.Euler;
            child.transform.localScale = Vector3.one * spec.Scale;
            return root;
        }

        private static void CacheResourceLibrary()
        {
            _loadedResources = typeof(ResourcesLibrary)
                .GetProperty("LoadedResources", BindingFlags.Public | BindingFlags.Static)
                ?.GetValue(null, null);

            _loadedResourceType = typeof(ResourcesLibrary)
                .GetNestedType("LoadedResource", BindingFlags.NonPublic | BindingFlags.Public);
            if (_loadedResourceType == null)
            {
                return;
            }

            foreach (ConstructorInfo ctor in _loadedResourceType.GetConstructors(
                         BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                ParameterInfo[] parameters = ctor.GetParameters();
                if (parameters.Length == 1 && parameters[0].ParameterType == typeof(UnityEngine.Object))
                {
                    _loadedResourceCtor = ctor;
                    _loadedResourceField = _loadedResourceType.GetField("Resource");
                    _loadedAssetIdField = _loadedResourceType.GetField("AssetId");
                    _loadedRequestCounter = _loadedResourceType.GetField("RequestCounter");
                    _loadedHandleCounter = _loadedResourceType.GetField("HandleCounter");
                    break;
                }
            }
        }

        /// <summary>
        /// ResourcesLibrary.TryGetResource consults s_LoadedResources first and only falls back to
        /// BundlesLoadService on a miss, so a pre-seeded entry makes PrefabLink.Load return our object.
        /// </summary>
        private static bool Seed(string guid, GameObject prefab)
        {
            IDictionary dict = _loadedResources as IDictionary;
            if (_loadedResourceCtor == null || dict == null)
            {
                return false;
            }

            try
            {
                object loaded = _loadedResourceCtor.Invoke(new object[] { prefab });
                _loadedAssetIdField?.SetValue(loaded, guid);
                _loadedResourceField?.SetValue(loaded, prefab);
                _loadedRequestCounter?.SetValue(loaded, 1);
                _loadedHandleCounter?.SetValue(loaded, 1);
                dict[guid] = loaded;
                return true;
            }
            catch (Exception e)
            {
                _log?.Error("weapon visuals: seeding failed for " + guid + ": " + e);
                return false;
            }
        }
    }
}
