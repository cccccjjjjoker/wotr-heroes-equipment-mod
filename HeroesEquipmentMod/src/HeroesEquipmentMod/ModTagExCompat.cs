using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Kingmaker.Blueprints;
using UnityModManagerNet;

namespace HeroesEquipmentMod
{
    /// <summary>
    /// Compatible integration with ModTagEx: registers every blueprint GUID belonging to this mod
    /// (items, tier features/enchantments, actives/resources, aura/bleed/metamagic buffs, TTT clones,
    /// and set bonuses) into ModTagEx.Main.GuidModDict using System.Guid keys so inspect cards
    /// consistently show this mod's display name.
    /// </summary>
    internal static class ModTagExCompat
    {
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

        internal static void Apply(ModData data, UnityModManager.ModEntry entry,
            IEnumerable<BlueprintGuid> extraGuids = null)
        {
            if (data == null || entry == null || !TryResolveDict(entry))
                return;

            var modLabel = entry.Info?.DisplayName;
            if (string.IsNullOrEmpty(modLabel))
                modLabel = entry.Info?.Id ?? "HeroesEquipmentMod";

            var candidates = new HashSet<Guid>();
            foreach (var bpGuid in Registrar.RegisteredModGuids)
            {
                if (bpGuid != BlueprintGuid.Empty)
                    candidates.Add(new Guid(bpGuid.ToByteArray()));
            }

            foreach (var path in data.BlueprintFiles)
            {
                var fileName = Path.GetFileName(path);
                if (data.ExpectedBlueprintFiles.Count > 0 && !data.ExpectedBlueprintFiles.Contains(fileName))
                    continue;
                if (TryExtractFileGuid(fileName, out var sysGuid))
                    candidates.Add(sysGuid);
            }

            foreach (var item in data.Items)
            {
                if (item.Disjunction != null && !string.IsNullOrEmpty(item.Disjunction.Guid)
                    && Guid.TryParse(item.Disjunction.Guid, out var disjGuid))
                    candidates.Add(disjGuid);
            }

            if (extraGuids != null)
            {
                foreach (var bpGuid in extraGuids)
                {
                    if (bpGuid != BlueprintGuid.Empty)
                        candidates.Add(new Guid(bpGuid.ToByteArray()));
                }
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
                entry.Logger.Log($"ModTagEx tagged {added} mod blueprints as '{modLabel}'.");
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
