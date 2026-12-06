using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items;
using UnityEngine;
using UnityModManagerNet;

namespace HeroesEquipmentExpansion
{
    /// <summary>
    /// Loads shipped 128x128 RGBA PNG icons (data/icons/&lt;slug&gt;.png) into Sprites and assigns
    /// them to each item's BlueprintItem.m_Icon at runtime.
    /// </summary>
    internal static class Icons
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private static readonly HashSet<BlueprintGuid> Finished = new HashSet<BlueprintGuid>();
        private static readonly HashSet<string> Reported = new HashSet<string>(StringComparer.Ordinal);

        internal static bool Ensure(ModData data, UnityModManager.ModEntry entry)
        {
            if (data == null)
                return true;

            var field = typeof(BlueprintItem).GetField("m_Icon",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field == null)
            {
                Warn(entry, "icons: BlueprintItem.m_Icon not found");
                return false;
            }

            bool pending = false;
            for (int i = 0; i < data.Items.Count; i++)
            {
                var item = data.Items[i];
                if (string.IsNullOrEmpty(item.IconFile) || item.ItemGuid == BlueprintGuid.Empty
                    || Finished.Contains(item.ItemGuid) || !Registrar.RegisteredModGuids.Contains(item.ItemGuid))
                    continue;
                try
                {
                    var blueprint = Registrar.TryGetRegisteredBlueprint<BlueprintItem>(item.ItemGuid);
                    if (blueprint == null)
                    {
                        pending = true;
                        continue;
                    }
                    var sprite = Load(item.IconFile, item.Slug);
                    field.SetValue(blueprint, sprite);
                    Finished.Add(item.ItemGuid);
                }
                catch (Exception e)
                {
                    pending = true;
                    Warn(entry, "icons: " + item.Slug + ": " + e.Message);
                }
            }

            return !pending;
        }

        private static Sprite Load(string path, string slug)
        {
            if (Cache.TryGetValue(path, out var cached) && cached != null)
                return cached;

            var bytes = File.ReadAllBytes(path);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Sprite sprite = null;
            try
            {
                texture.name = "heroes-equipment-expansion/" + slug;
                if (!ImageConversion.LoadImage(texture, bytes, true))
                    throw new InvalidDataException("could not decode " + path);
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Bilinear;

                sprite = Sprite.Create(
                    texture,
                    new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect);
                if (sprite == null)
                    throw new InvalidOperationException("could not create sprite from " + path);
                sprite.name = texture.name;
                Cache[path] = sprite;
                return sprite;
            }
            catch
            {
                if (sprite != null)
                    UnityEngine.Object.Destroy(sprite);
                UnityEngine.Object.Destroy(texture);
                throw;
            }
        }

        private static void Warn(UnityModManager.ModEntry entry, string message)
        {
            if (Reported.Add(message))
                entry?.Logger?.Warning(message);
        }
    }
}
