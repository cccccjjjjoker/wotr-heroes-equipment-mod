using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using Kingmaker.Items.Slots;
using Kingmaker.ResourceLinks;
using Kingmaker.View.Equipment;
using Kingmaker.Visual.Particles;
using Kingmaker.Visual.Particles.FxSpawnSystem;
using Newtonsoft.Json.Linq;
using UnityModManagerNet;
using UnityEngine;

namespace HeroesWeaponVisuals
{
    /// <summary>
    /// Runtime weapon FX mounting.
    ///
    /// The game has exactly one data entry point for a weapon glow - BlueprintWeaponEnchantment.WeaponFxPrefab -
    /// and an enchantment always adds a line to the item card. This class takes the other road: it spawns the
    /// FX itself when the weapon model is shown, next to the enchantment pass, and destroys it when the model is
    /// hidden. Nothing is added to the item, so no enchantment text appears.
    ///
    /// The FX prefab is a vanilla one (Bundles/*.fx, container key = prefab guid), so no art has to ship.
    /// Which prefab goes on which item is read from weapon-fx.json at the mod root, reloadable in game with F10.
    /// </summary>
    internal static class WeaponFx
    {
        private const string FileName = "weapon-fx.json";

        private static string _root;
        private static string _file;
        private static DateTime _stamp;
        private static UnityModManager.ModEntry.ModLogger _log;

        private sealed class Spec
        {
            internal string FxGuid;
            internal string Label;
            internal Vector3 Offset;
            internal Vector3 Euler;
            internal float Scale = 1f;
        }

        private static readonly Dictionary<string, Spec> ByBlueprint =
            new Dictionary<string, Spec>(StringComparer.OrdinalIgnoreCase);

        internal static void Init(string modPath, UnityModManager.ModEntry.ModLogger log)
        {
            _root = modPath;
            _log = log;
            _file = Path.Combine(modPath, FileName);
            Reload();
        }

        internal static void Tick()
        {
            if (Input.GetKeyDown(KeyCode.F10))
            {
                Reload();
            }
        }

        internal static void Reload()
        {
            ByBlueprint.Clear();
            if (string.IsNullOrEmpty(_file) || !File.Exists(_file))
            {
                _log?.Log("[fx] " + FileName + " not found, weapon FX disabled");
                return;
            }

            try
            {
                _stamp = File.GetLastWriteTimeUtc(_file);
                JObject root = JObject.Parse(File.ReadAllText(_file));
                JObject items = root["items"] as JObject;
                if (items == null)
                {
                    _log?.Warning("[fx] " + FileName + " has no 'items' object");
                    return;
                }

                foreach (JProperty property in items.Properties())
                {
                    JObject entry = property.Value as JObject;
                    string fx = entry?["fx"]?.ToString();
                    if (string.IsNullOrEmpty(fx))
                    {
                        continue;
                    }

                    var spec = new Spec
                    {
                        FxGuid = fx.Trim(),
                        Label = entry["name"]?.ToString() ?? fx,
                        Scale = entry["scale"] != null ? (float)entry["scale"] : 1f
                    };
                    JArray offset = entry["offset"] as JArray;
                    if (offset != null && offset.Count == 3)
                    {
                        spec.Offset = new Vector3((float)offset[0], (float)offset[1], (float)offset[2]);
                    }

                    JArray euler = entry["euler"] as JArray;
                    if (euler != null && euler.Count == 3)
                    {
                        spec.Euler = new Vector3((float)euler[0], (float)euler[1], (float)euler[2]);
                    }

                    ByBlueprint[property.Name.Trim()] = spec;
                }

                _log?.Log($"[fx] {ByBlueprint.Count} weapon fx entr{(ByBlueprint.Count == 1 ? "y" : "ies")} loaded");
            }
            catch (Exception e)
            {
                _log?.Error("[fx] parse failed: " + e);
            }
        }

        /// <summary>Keys are blueprint guids; the item's own slug/name is accepted as a fallback.</summary>
        private static Spec Resolve(string blueprintGuid, string prefabName)
        {
            Spec spec;
            if (blueprintGuid != null && ByBlueprint.TryGetValue(blueprintGuid, out spec))
            {
                return spec;
            }

            if (prefabName != null && ByBlueprint.TryGetValue(prefabName, out spec))
            {
                return spec;
            }

            return null;
        }

        internal static void Refresh(UnitViewHandSlotData slot, bool visible)
        {
            try
            {
                string blueprintGuid = PatchGetFxPrefab.BlueprintGuidOf(slot);
                if (blueprintGuid == null)
                {
                    return;
                }

                GameObject model = slot == null ? null : slot.VisualModel;
                if (model == null)
                {
                    return;
                }

                WeaponFxHost host = model.GetComponent<WeaponFxHost>();
                Spec spec = Resolve(blueprintGuid, model.name);

                // 只给武器挂：手槽且是 WeaponSlot。衣服/斗篷等其它槽位即使误写进配置也不生效。
                bool wanted = spec != null && visible && slot.IsInHand && slot.Slot is WeaponSlot;
                if (!wanted)
                {
                    if (host != null)
                    {
                        host.Clear();
                    }
                    return;
                }

                if (host == null)
                {
                    host = model.AddComponent<WeaponFxHost>();
                }

                if (host.FxGuid == spec.FxGuid && host.Handle != null && !host.Handle.IsDestroyed)
                {
                    return;
                }

                host.Clear();

                WeaponParticlesSnapMap snap = model.GetComponent<WeaponParticlesSnapMap>();
                if (snap == null)
                {
                    snap = model.GetComponentInChildren<WeaponParticlesSnapMap>(true);
                }
                if (snap == null)
                {
                    snap = model.AddComponent<WeaponParticlesSnapMap>();
                    if (WeaponBundle.LogOnce("snapmap:" + blueprintGuid))
                    {
                        _log?.Log($"[fx] '{model.name}' had no WeaponParticlesSnapMap, added one on the model root");
                    }
                }

                GameObject prefab = new PrefabLink { AssetId = spec.FxGuid }.Load();
                if (prefab == null)
                {
                    if (WeaponBundle.LogOnce("nofx:" + spec.FxGuid))
                    {
                        _log?.Warning($"[fx] prefab '{spec.FxGuid}' ({spec.Label}) did not load");
                    }
                    return;
                }

                IFxHandle handle = FxHelper.SpawnFxOnWeapon(prefab, slot.Owner?.View, snap);
                if (handle == null)
                {
                    if (WeaponBundle.LogOnce("nospawn:" + blueprintGuid))
                    {
                        _log?.Warning($"[fx] SpawnFxOnWeapon returned null for '{blueprintGuid}' "
                                      + $"(view={(slot.Owner?.View == null ? "null" : "ok")}, snap={(snap == null ? "null" : snap.name)})");
                    }
                    return;
                }

                host.Handle = handle;
                host.FxGuid = spec.FxGuid;

                GameObject spawned = handle.SpawnedObject;
                if (spawned != null)
                {
                    spawned.transform.localPosition = spec.Offset;
                    spawned.transform.localRotation = Quaternion.Euler(spec.Euler);
                    if (!Mathf.Approximately(spec.Scale, 1f))
                    {
                        spawned.transform.localScale = Vector3.one * spec.Scale;
                    }
                }

                if (WeaponBundle.LogOnce("spawn:" + blueprintGuid + ":" + spec.FxGuid))
                {
                    _log?.Log($"[fx] '{blueprintGuid}' -> '{spec.Label}' spawned on snap '{snap.name}'");
                }
            }
            catch (Exception e)
            {
                _log?.Error("[fx] refresh failed: " + e);
            }
        }

        internal static void Clear(UnitViewHandSlotData slot)
        {
            try
            {
                GameObject model = slot == null ? null : slot.VisualModel;
                if (model == null)
                {
                    return;
                }

                WeaponFxHost host = model.GetComponent<WeaponFxHost>();
                host?.Clear();
            }
            catch (Exception e)
            {
                _log?.Error("[fx] clear failed: " + e);
            }
        }
    }

    /// <summary>Owns one spawned FX instance for one weapon model instance.</summary>
    public sealed class WeaponFxHost : MonoBehaviour
    {
        internal IFxHandle Handle;
        internal string FxGuid;

        internal void Clear()
        {
            if (Handle != null && !Handle.IsDestroyed)
            {
                FxHelper.Destroy(Handle);
            }

            Handle = null;
            FxGuid = null;
        }

        private void OnDestroy()
        {
            Clear();
        }
    }

    /// <summary>ShowItem runs the enchantment FX pass; we ride along right after it.</summary>
    [HarmonyPatch]
    internal static class PatchShowItemFx
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(UnitViewHandSlotData), "ShowItem", new[] { typeof(bool) });
        }

        private static void Postfix(UnitViewHandSlotData __instance, bool isVisible)
        {
            WeaponFx.Refresh(__instance, isVisible);
        }
    }

    /// <summary>AttachModel builds a fresh model instance, so the FX has to be rebuilt for it.</summary>
    [HarmonyPatch]
    internal static class PatchAttachModelFx
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(UnitViewHandSlotData), "AttachModel", Type.EmptyTypes);
        }

        private static void Postfix(UnitViewHandSlotData __instance)
        {
            WeaponFx.Refresh(__instance, __instance.IsInHand);
        }
    }

    /// <summary>Model teardown: drop the FX with it.</summary>
    [HarmonyPatch]
    internal static class PatchDestroyFx
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(UnitViewHandSlotData), "DestroyFx", Type.EmptyTypes);
        }

        private static void Postfix(UnitViewHandSlotData __instance)
        {
            WeaponFx.Clear(__instance);
        }
    }
}