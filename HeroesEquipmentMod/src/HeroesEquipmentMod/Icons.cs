using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items;
using UnityEngine;

namespace HeroesEquipmentMod
{
    /// <summary>
    /// Gives our items their own inventory art.
    ///
    /// A blueprint JSON can only point m_Icon at a Sprite that already lives in a bundle, so the icons
    /// ship as PNGs (data/icons/&lt;slug&gt;.png) and are turned into Sprites at runtime, then written
    /// straight into the live blueprint instance. m_Icon is a private field on the instance: the
    /// "Data" wrapper people expect only exists inside the JSON reader, never on a loaded blueprint —
    /// that mismatch is what made the 0.1.11b attempt silently do nothing.
    ///
    /// Items without a rendered icon (no Heroes VI model exists for them) keep the native icon the
    /// blueprint already carries, so nothing regresses to a blank slot.
    /// </summary>
    internal static class Icons
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private static bool _done;

        internal static void Ensure(ModData data, UnityModManagerNet.UnityModManager.ModEntry entry)
        {
            if (_done || data == null)
                return;

            var field = typeof(BlueprintItem).GetField("m_Icon",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field == null)
            {
                Warn(entry, "icons: BlueprintItem.m_Icon not found");
                return;
            }

            int applied = 0;
            foreach (var item in data.Items)
            {
                if (string.IsNullOrEmpty(item.IconFile))
                    continue;
                try
                {
                    if (string.IsNullOrEmpty(item.Guid))
                        continue;
                    var blueprint = ResourcesLibrary.TryGetBlueprint<BlueprintItem>(BlueprintGuid.Parse(item.Guid));
                    if (blueprint == null)
                        continue;
                    var sprite = Load(item.IconFile, item.Slug);
                    if (sprite == null)
                        continue;
                    field.SetValue(blueprint, sprite);
                    applied++;
                }
                catch (Exception e)
                {
                    Warn(entry, "icons: " + item.Slug + ": " + e.Message);
                }
            }

            if (applied > 0)
                _done = true;
            entry.Logger.Log("icon art applied: " + applied + " items");
        }

        private static Sprite Load(string path, string slug)
        {
            Sprite cached;
            if (Cache.TryGetValue(path, out cached))
                return cached;
            if (!File.Exists(path))
                return null;

            var bytes = File.ReadAllBytes(path);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.name = "heroes-equipment/" + slug;
            if (!ImageConversion.LoadImage(texture, bytes, false))
                return null;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;

            var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.name = "heroes-equipment/" + slug;
            Cache[path] = sprite;
            return sprite;
        }

        private static void Warn(UnityModManagerNet.UnityModManager.ModEntry entry, string message)
        {
            if (entry != null && entry.Logger != null)
                entry.Logger.Warning(message);
        }
    }
}
