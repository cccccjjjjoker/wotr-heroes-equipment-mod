using System;
using System.Reflection;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items.Equipment;
using UnityEngine;
using UnityModManagerNet;

namespace HeroesWeaponVisuals
{
    /// <summary>
    /// 武器外观接线的入口。Harmony 补丁由宿主 mod 的 PatchAll(typeof(Main).Assembly) 统一注册，
    /// 这里只负责加载 bundle、把蓝图的 m_WeaponModel 指到我们的 prefab、以及 F11 热重载。
    /// </summary>
    internal static class Bootstrap
    {
        internal static UnityModManager.ModEntry.ModLogger Log;
        internal static bool Enabled = true;
        internal static int NamelessComponents; // PatchFactComponents 的诊断计数
        internal const string BuildTag = "2026-11-23 mesh-baked";

        private static bool _inited;
        private static int _applied;

        private static FieldInfo _visualParamsField;
        private static FieldInfo _weaponModelField;
        private static FieldInfo _assetIdField;
        private static FieldInfo _cachedLinksField;
        private static FieldInfo _sheathField;
        private static FieldInfo _beltField;

        internal static void Init(string modPath, UnityModManager.ModEntry.ModLogger log)
        {
            Log = log;
            if (_inited)
                return;
            _inited = true;

            try
            {
                WeaponBundle.Init(modPath, log);
                ModelTransforms.Load(modPath, log);
                Log.Log($"[visuals] build '{BuildTag}': {ModelMap.BlueprintCount} blueprints mapped, "
                        + $"{WeaponBundle.PrefabCount} prefabs loaded from '{WeaponBundle.BundleName}'");
            }
            catch (Exception e)
            {
                Log.Error("[visuals] init failed: " + e);
            }
        }

        internal static void Update()
        {
            if (!Enabled)
                return;

            try
            {
                ModelTransforms.Tick();
            }
            catch (Exception e)
            {
                Log.Error("[visuals] update failed: " + e);
            }
        }

        /// <summary>
        /// 蓝图完成注册后，把它自己的 m_WeaponModel.AssetId 换成我们打包的 prefab。
        /// 走游戏原生的 PrefabLink 意味着纸娃娃、场景角色、读档重建都由游戏自己实例化，
        /// 不再依赖 GetFxPrefab 那条补丁（那条只覆盖装备栏）。
        /// </summary>
        private static void RedirectOverride(object visual, FieldInfo field, object templateLink, string prefabGuid)
        {
            if (field == null || templateLink == null)
                return;

            try
            {
                object link = field.GetValue(visual);
                if (link == null)
                {
                    link = Activator.CreateInstance(templateLink.GetType());
                    field.SetValue(visual, link);
                }

                FieldInfo assetId = link.GetType().GetField(
                    "AssetId", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                assetId?.SetValue(link, prefabGuid);
            }
            catch (Exception e)
            {
                Log.Warning("[visuals] override link failed: " + e.Message);
            }
        }

        internal static void ApplyTo(SimpleBlueprint bp)
        {
            if (!Enabled || bp == null)
                return;

            BlueprintScriptableObject scriptable = bp as BlueprintScriptableObject;
            if (scriptable == null)
                return;

            string blueprintGuid = scriptable.AssetGuid.ToString();
            string prefabGuid;
            if (!ModelMap.BlueprintToPrefab.TryGetValue(blueprintGuid, out prefabGuid))
                return;

            try
            {
                if (_visualParamsField == null)
                    _visualParamsField = AccessTools.Field(typeof(BlueprintItemEquipmentHand), "m_VisualParameters");

                object visual = _visualParamsField?.GetValue(scriptable);
                if (visual == null)
                {
                    if (WeaponBundle.LogOnce("novisual:" + blueprintGuid))
                        Log.Warning($"[visuals] no visual parameters on '{scriptable.name}'");
                    return;
                }

                Type visualType = visual.GetType();
                if (_weaponModelField == null || _weaponModelField.DeclaringType != visualType)
                    _weaponModelField = AccessTools.Field(visualType, "m_WeaponModel");
                if (_cachedLinksField == null || _cachedLinksField.DeclaringType != visualType)
                    _cachedLinksField = AccessTools.Field(visualType, "m_CachedEquipLinksUpToDate");
                if (_sheathField == null || _sheathField.DeclaringType != visualType)
                    _sheathField = AccessTools.Field(visualType, "m_WeaponSheathModelOverride");
                if (_beltField == null || _beltField.DeclaringType != visualType)
                    _beltField = AccessTools.Field(visualType, "m_WeaponBeltModelOverride");

                object link = _weaponModelField?.GetValue(visual);
                if (link == null)
                    return;

                if (_assetIdField == null)
                {
                    _assetIdField = link.GetType().GetField(
                        "AssetId", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                }

                string donor = _assetIdField?.GetValue(link) as string;
                if (!WeaponBundle.PrepareFor(blueprintGuid, donor))
                {
                    if (WeaponBundle.LogOnce("prepfail:" + blueprintGuid))
                        Log.Warning($"[visuals] could not prepare prefab for '{scriptable.name}' (donor {donor})");
                    return;
                }

                _assetIdField.SetValue(link, prefabGuid);

                if (_cachedLinksField != null && _cachedLinksField.FieldType == typeof(bool))
                    _cachedLinksField.SetValue(visual, false);

                _applied++;
                if (WeaponBundle.LogOnce("redirect:" + blueprintGuid))
                {
                    Log.Log($"[visuals] '{scriptable.name}' model {donor} -> {prefabGuid} "
                            + $"({_applied}/{ModelMap.BlueprintCount})");
                }
            }
            catch (Exception e)
            {
                Log.Error("[visuals] ApplyTo failed for " + blueprintGuid + ": " + e);
            }
        }
    }
}
