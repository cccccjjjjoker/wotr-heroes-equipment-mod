using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items;
using UnityEngine;
using UnityModManagerNet;

namespace HeroesEquipmentMod;

internal static class Icons
{
    private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>(StringComparer.Ordinal);

    private static bool _done;

    internal static void Ensure(ModData data, ModEntry entry)
    {
        if (_done || data == null)
        {
            return;
        }
        FieldInfo field = typeof(BlueprintItem).GetField("m_Icon", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (field == null)
        {
            Warn(entry, "icons: BlueprintItem.m_Icon not found");
            return;
        }
        int num = 0;
        foreach (ItemDef item in data.Items)
        {
            if (string.IsNullOrEmpty(item.IconFile))
            {
                continue;
            }
            try
            {
                if (string.IsNullOrEmpty(item.Guid))
                {
                    continue;
                }
                BlueprintItem blueprintItem = ResourcesLibrary.TryGetBlueprint<BlueprintItem>(BlueprintGuid.Parse(item.Guid));
                if (blueprintItem != null)
                {
                    Sprite sprite = Load(item.IconFile, item.Slug);
                    if (!(sprite == null))
                    {
                        field.SetValue(blueprintItem, sprite);
                        num++;
                    }
                }
            }
            catch (Exception ex)
            {
                Warn(entry, "icons: " + item.Slug + ": " + ex.Message);
            }
        }
        if (num > 0)
        {
            _done = true;
        }
        entry.Logger.Log("icon art applied: " + num + " items");
    }

    private static Sprite Load(string path, string slug)
    {
        if (Cache.TryGetValue(path, out var value))
        {
            return value;
        }
        if (!File.Exists(path))
        {
            return null;
        }
        byte[] data = File.ReadAllBytes(path);
        Texture2D texture2D = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
        texture2D.name = "heroes-equipment/" + slug;
        if (!texture2D.LoadImage(data, markNonReadable: false))
        {
            return null;
        }
        texture2D.wrapMode = TextureWrapMode.Clamp;
        texture2D.filterMode = FilterMode.Bilinear;
        Sprite sprite = Sprite.Create(texture2D, new Rect(0f, 0f, texture2D.width, texture2D.height), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
        sprite.name = "heroes-equipment/" + slug;
        Cache[path] = sprite;
        return sprite;
    }

    private static void Warn(ModEntry entry, string message)
    {
        if (entry != null && entry.Logger != null)
        {
            entry.Logger.Warning(message);
        }
    }
}
