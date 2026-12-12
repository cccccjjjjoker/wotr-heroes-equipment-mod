using System;
using System.Reflection;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items.Equipment;
using UnityModManagerNet;

namespace HeroesWeaponVisuals;

internal static class Bootstrap
{
    internal static ModLogger Log;

    internal static bool Enabled = true;

    internal static int NamelessComponents;

    internal const string BuildTag = "2026-11-23 mesh-baked";

    private static bool _inited;

    private static int _applied;

    private static FieldInfo _visualParamsField;

    private static FieldInfo _weaponModelField;

    private static FieldInfo _assetIdField;

    private static FieldInfo _cachedLinksField;

    private static FieldInfo _sheathField;

    private static FieldInfo _beltField;

    internal static void Init(string modPath, ModLogger log)
    {
        Log = log;
        if (_inited)
        {
            return;
        }
        _inited = true;
        try
        {
            WeaponBundle.Init(modPath, log);
            ModelTransforms.Load(modPath, log);
            Log.Log(string.Format("[visuals] build '{0}': {1} blueprints mapped, ", "2026-11-23 mesh-baked", ModelMap.BlueprintCount) + string.Format("{0} prefabs loaded from '{1}'", WeaponBundle.PrefabCount, "HeroesWeapons_content"));
        }
        catch (Exception ex)
        {
            Log.Error("[visuals] init failed: " + ex);
        }
    }

    internal static void Update()
    {
        if (!Enabled)
        {
            return;
        }
        try
        {
            ModelTransforms.Tick();
        }
        catch (Exception ex)
        {
            Log.Error("[visuals] update failed: " + ex);
        }
    }

    private static void RedirectOverride(object visual, FieldInfo field, object templateLink, string prefabGuid)
    {
        if (field == null || templateLink == null)
        {
            return;
        }
        try
        {
            object obj = field.GetValue(visual);
            if (obj == null)
            {
                obj = Activator.CreateInstance(templateLink.GetType());
                field.SetValue(visual, obj);
            }
            obj.GetType().GetField("AssetId", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(obj, prefabGuid);
        }
        catch (Exception ex)
        {
            Log.Warning("[visuals] override link failed: " + ex.Message);
        }
    }

    internal static void ApplyTo(SimpleBlueprint bp)
    {
        if (!Enabled || bp == null || !(bp is BlueprintScriptableObject blueprintScriptableObject))
        {
            return;
        }
        string text = blueprintScriptableObject.AssetGuid.ToString();
        if (!ModelMap.BlueprintToPrefab.TryGetValue(text, out var value))
        {
            return;
        }
        try
        {
            if (_visualParamsField == null)
            {
                _visualParamsField = AccessTools.Field(typeof(BlueprintItemEquipmentHand), "m_VisualParameters");
            }
            object obj = _visualParamsField?.GetValue(blueprintScriptableObject);
            if (obj == null)
            {
                if (WeaponBundle.LogOnce("novisual:" + text))
                {
                    Log.Warning("[visuals] no visual parameters on '" + blueprintScriptableObject.name + "'");
                }
                return;
            }
            Type type = obj.GetType();
            if (_weaponModelField == null || _weaponModelField.DeclaringType != type)
            {
                _weaponModelField = AccessTools.Field(type, "m_WeaponModel");
            }
            if (_cachedLinksField == null || _cachedLinksField.DeclaringType != type)
            {
                _cachedLinksField = AccessTools.Field(type, "m_CachedEquipLinksUpToDate");
            }
            if (_sheathField == null || _sheathField.DeclaringType != type)
            {
                _sheathField = AccessTools.Field(type, "m_WeaponSheathModelOverride");
            }
            if (_beltField == null || _beltField.DeclaringType != type)
            {
                _beltField = AccessTools.Field(type, "m_WeaponBeltModelOverride");
            }
            object obj2 = _weaponModelField?.GetValue(obj);
            if (obj2 == null)
            {
                return;
            }
            if (_assetIdField == null)
            {
                _assetIdField = obj2.GetType().GetField("AssetId", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            }
            string text2 = _assetIdField?.GetValue(obj2) as string;
            if (!WeaponBundle.PrepareFor(text, text2))
            {
                if (WeaponBundle.LogOnce("prepfail:" + text))
                {
                    Log.Warning("[visuals] could not prepare prefab for '" + blueprintScriptableObject.name + "' (donor " + text2 + ")");
                }
                return;
            }
            _assetIdField.SetValue(obj2, value);
            if (_cachedLinksField != null && _cachedLinksField.FieldType == typeof(bool))
            {
                _cachedLinksField.SetValue(obj, false);
            }
            _applied++;
            if (WeaponBundle.LogOnce("redirect:" + text))
            {
                Log.Log("[visuals] '" + blueprintScriptableObject.name + "' model " + text2 + " -> " + value + " " + $"({_applied}/{ModelMap.BlueprintCount})");
            }
        }
        catch (Exception ex)
        {
            Log.Error("[visuals] ApplyTo failed for " + text + ": " + ex);
        }
    }
}
