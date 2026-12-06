using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Kingmaker.Blueprints;
using UnityModManagerNet;

namespace HeroesEquipmentExpansion
{
    /// <summary>
    /// Integrates with ModTagEx when installed: registers all blueprint GUIDs owned by this
    /// expansion into ModTagEx.Main.GuidModDict under the mod's display name.
    /// </summary>
    internal static class ModTagExCompat
    {
        private const string FallbackDisplayName = "英雄无敌装备扩展 Mod";

        private static bool _probedAssembly;
        private static IDictionary<Guid, string> _guidModDict;
        private static readonly HashSet<Guid> Applied = new HashSet<Guid>();
        private static bool _loggedUnavailable;

        private static bool TryResolveDict(UnityModManager.ModEntry entry)
        {
            if (_guidModDict != null)
                return true;
            if (_probedAssembly)
                return false;

            _probedAssembly = true;
            try
            {
                Assembly modTagExAsm = null;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (string.Equals(asm.GetName().Name, "ModTagEx", StringComparison.OrdinalIgnoreCase))
                    {
                        modTagExAsm = asm;
                        break;
                    }
                }
                if (modTagExAsm == null)
                    return false;

                var mainType = modTagExAsm.GetType("ModTagEx.Main", throwOnError: false);
                if (mainType == null)
                    return false;

                var field = mainType.GetField("GuidModDict",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (field == null)
                    return false;

                _guidModDict = field.GetValue(null) as IDictionary<Guid, string>;
                if (_guidModDict == null && !_loggedUnavailable)
                {
                    _loggedUnavailable = true;
                    entry?.Logger.Warning("ModTagEx found, but ModTagEx.Main.GuidModDict is null or incompatible.");
                }
                return _guidModDict != null;
            }
            catch (Exception ex)
            {
                if (!_loggedUnavailable)
                {
                    _loggedUnavailable = true;
                    entry?.Logger.Warning("ModTagEx integration skipped: " + ex.Message);
                }
                return false;
            }
        }

        internal static void Apply(ModData data, UnityModManager.ModEntry entry)
        {
            if (data == null || entry == null || !TryResolveDict(entry))
                return;

            var modLabel = entry.Info?.DisplayName;
            if (string.IsNullOrEmpty(modLabel))
                modLabel = FallbackDisplayName;

            var candidates = new HashSet<Guid>();
            foreach (var bpGuid in Registrar.RegisteredModGuids)
            {
                if (bpGuid != BlueprintGuid.Empty)
                    candidates.Add(new Guid(bpGuid.ToByteArray()));
            }

            for (int i = 0; i < data.BlueprintFiles.Count; i++)
            {
                var fileName = Path.GetFileName(data.BlueprintFiles[i]);
                if (data.ExpectedBlueprintFiles.Count > 0 && !data.ExpectedBlueprintFiles.Contains(fileName))
                    continue;
                if (TryExtractFileGuid(fileName, out var sysGuid))
                    candidates.Add(sysGuid);
            }

            var added = 0;
            foreach (var guid in candidates)
            {
                if (guid == Guid.Empty || Applied.Contains(guid))
                    continue;
                if (!_guidModDict.ContainsKey(guid))
                {
                    _guidModDict[guid] = modLabel;
                    added++;
                }
                Applied.Add(guid);
            }

            if (added > 0)
                entry.Logger.Log($"ModTagEx tagged {added} expansion blueprints as '{modLabel}'.");
        }

        private static bool TryExtractFileGuid(string fileName, out Guid guid)
        {
            guid = Guid.Empty;
            if (string.IsNullOrEmpty(fileName) || !fileName.EndsWith(".jbp", StringComparison.OrdinalIgnoreCase))
                return false;
            var stem = fileName.Substring(0, fileName.Length - 4);
            var dot = stem.LastIndexOf('.');
            if (dot < 0 || dot + 1 >= stem.Length)
                return false;
            return Guid.TryParse(stem.Substring(dot + 1), out guid);
        }
    }
}
