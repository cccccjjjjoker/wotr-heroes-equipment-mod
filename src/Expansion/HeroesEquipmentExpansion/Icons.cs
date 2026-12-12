using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items;
using UnityEngine;
using UnityModManagerNet;

namespace HeroesEquipmentExpansion;

internal static class Icons
{
    private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>(StringComparer.Ordinal);

    private static readonly HashSet<BlueprintGuid> Finished = new HashSet<BlueprintGuid>();

    private static readonly HashSet<string> Reported = new HashSet<string>(StringComparer.Ordinal);

    internal static bool Ensure(ModData data, ModEntry entry)
    {
        if (data == null)
        {
            return true;
        }
        FieldInfo field = typeof(BlueprintItem).GetField("m_Icon", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (field == null)
        {
            Warn(entry, "icons: BlueprintItem.m_Icon not found");
            return false;
        }
        bool flag = false;
        for (int i = 0; i < data.Items.Count; i++)
        {
            ItemDef itemDef = data.Items[i];
            if (string.IsNullOrEmpty(itemDef.IconFile) || itemDef.ItemGuid == BlueprintGuid.Empty || Finished.Contains(itemDef.ItemGuid) || !Registrar.RegisteredModGuids.Contains(itemDef.ItemGuid))
            {
                continue;
            }
            try
            {
                BlueprintItem blueprintItem = Registrar.TryGetRegisteredBlueprint<BlueprintItem>(itemDef.ItemGuid);
                if (blueprintItem == null)
                {
                    flag = true;
                    continue;
                }
                Sprite value = Load(itemDef.IconFile, itemDef.Slug);
                field.SetValue(blueprintItem, value);
                Finished.Add(itemDef.ItemGuid);
            }
            catch (Exception ex)
            {
                flag = true;
                Warn(entry, "icons: " + itemDef.Slug + ": " + ex.Message);
            }
        }
        return !flag;
    }

    private static Sprite Load(string path, string slug)
    {
        if (Cache.TryGetValue(path, out var value) && value != null)
        {
            return value;
        }
        byte[] data = File.ReadAllBytes(path);
        Texture2D texture2D = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
        Sprite sprite = null;
        try
        {
            texture2D.name = "heroes-equipment-expansion/" + slug;
            if (!texture2D.LoadImage(data, markNonReadable: true))
            {
                throw new InvalidDataException("could not decode " + path);
            }
            texture2D.wrapMode = TextureWrapMode.Clamp;
            texture2D.filterMode = FilterMode.Bilinear;
            sprite = Sprite.Create(texture2D, new Rect(0f, 0f, texture2D.width, texture2D.height), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
            if (sprite == null)
            {
                throw new InvalidOperationException("could not create sprite from " + path);
            }
            sprite.name = texture2D.name;
            Cache[path] = sprite;
            return sprite;
        }
        catch
        {
            if (sprite != null)
            {
                UnityEngine.Object.Destroy(sprite);
            }
            UnityEngine.Object.Destroy(texture2D);
            throw;
        }
    }

    private static void Warn(ModEntry entry, string message)
    {
        if (Reported.Add(message) && entry != null)
        {
            ModLogger logger = entry.Logger;
            if (logger != null)
            {
                logger.Warning(message);
            }
        }
    }
}
