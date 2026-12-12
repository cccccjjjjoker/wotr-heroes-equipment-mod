using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Kingmaker.Blueprints;
using UnityModManagerNet;

namespace HeroesEquipmentExpansion;

internal static class ModTagExCompat
{
    private const string FallbackDisplayName = "英雄无敌装备扩展 Mod";

    private static bool _probedAssembly;

    private static IDictionary<Guid, string> _guidModDict;

    private static readonly HashSet<Guid> Applied = new HashSet<Guid>();

    private static bool _loggedUnavailable;

    private static bool TryResolveDict(ModEntry entry)
    {
        if (_guidModDict != null)
        {
            return true;
        }
        if (_probedAssembly)
        {
            return false;
        }
        _probedAssembly = true;
        try
        {
            Assembly assembly = null;
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            foreach (Assembly assembly2 in assemblies)
            {
                if (string.Equals(assembly2.GetName().Name, "ModTagEx", StringComparison.OrdinalIgnoreCase))
                {
                    assembly = assembly2;
                    break;
                }
            }
            if (assembly == null)
            {
                return false;
            }
            Type type = assembly.GetType("ModTagEx.Main", throwOnError: false);
            if (type == null)
            {
                return false;
            }
            FieldInfo field = type.GetField("GuidModDict", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (field == null)
            {
                return false;
            }
            _guidModDict = field.GetValue(null) as IDictionary<Guid, string>;
            if (_guidModDict == null && !_loggedUnavailable)
            {
                _loggedUnavailable = true;
                if (entry != null)
                {
                    entry.Logger.Warning("ModTagEx found, but ModTagEx.Main.GuidModDict is null or incompatible.");
                }
            }
            return _guidModDict != null;
        }
        catch (Exception ex)
        {
            if (!_loggedUnavailable)
            {
                _loggedUnavailable = true;
                if (entry != null)
                {
                    entry.Logger.Warning("ModTagEx integration skipped: " + ex.Message);
                }
            }
            return false;
        }
    }

    internal static void Apply(ModData data, ModEntry entry)
    {
        if (data == null || entry == null || !TryResolveDict(entry))
        {
            return;
        }
        string text = entry.Info?.DisplayName;
        if (string.IsNullOrEmpty(text))
        {
            text = "英雄无敌装备扩展 Mod";
        }
        HashSet<Guid> hashSet = new HashSet<Guid>();
        foreach (BlueprintGuid registeredModGuid in Registrar.RegisteredModGuids)
        {
            if (registeredModGuid != BlueprintGuid.Empty)
            {
                hashSet.Add(new Guid(registeredModGuid.ToByteArray()));
            }
        }
        for (int i = 0; i < data.BlueprintFiles.Count; i++)
        {
            string fileName = Path.GetFileName(data.BlueprintFiles[i]);
            if ((data.ExpectedBlueprintFiles.Count <= 0 || data.ExpectedBlueprintFiles.Contains(fileName)) && TryExtractFileGuid(fileName, out var guid))
            {
                hashSet.Add(guid);
            }
        }
        int num = 0;
        foreach (Guid item in hashSet)
        {
            if (!(item == Guid.Empty) && !Applied.Contains(item))
            {
                if (!_guidModDict.ContainsKey(item))
                {
                    _guidModDict[item] = text;
                    num++;
                }
                Applied.Add(item);
            }
        }
        if (num > 0)
        {
            entry.Logger.Log($"ModTagEx tagged {num} expansion blueprints as '{text}'.");
        }
    }

    private static bool TryExtractFileGuid(string fileName, out Guid guid)
    {
        guid = Guid.Empty;
        if (string.IsNullOrEmpty(fileName) || !fileName.EndsWith(".jbp", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        string text = fileName.Substring(0, fileName.Length - 4);
        int num = text.LastIndexOf('.');
        if (num < 0 || num + 1 >= text.Length)
        {
            return false;
        }
        return Guid.TryParse(text.Substring(num + 1), out guid);
    }
}
