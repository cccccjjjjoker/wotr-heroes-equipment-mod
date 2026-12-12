using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Items;
using Kingmaker.ResourceLinks;
using Kingmaker.View;
using Kingmaker.Visual.CharacterSystem;
using UnityEngine;
using UnityModManagerNet;

namespace HeroesEquipmentMod;

internal static class EquipmentVisualTintPatch
{
    [HarmonyPatch(typeof(UnitEntityView), "AddItemEquipment", new Type[]
    {
        typeof(ItemEntity),
        typeof(UnitEntityData),
        typeof(Character)
    })]
    internal static class AddPatch
    {
        private static bool Prefix(ItemEntity item, UnitEntityData unit, Character avatar)
        {
            if ((UnityEngine.Object)(object)avatar == null || unit == null || !IsTargetItem(item) || AddEquipmentEntityMethod == null)
            {
                return true;
            }
            KingmakerEquipmentEntity equipmentEntity = item.EquipmentEntity;
            if (equipmentEntity == null)
            {
                return true;
            }
            try
            {
                EquipmentEntityLink[] links = equipmentEntity.GetLinks(unit.Gender, ResolveRace(unit));
                if (links == null || links.Length == 0)
                {
                    return true;
                }
                bool flag = false;
                for (int i = 0; i < links.Length; i++)
                {
                    EquipmentEntity equipmentEntity2 = links[i]?.Load();
                    if (!(equipmentEntity2 == null))
                    {
                        EquipmentEntity orCreateTintedEntity = GetOrCreateTintedEntity(equipmentEntity2);
                        if (orCreateTintedEntity != null)
                        {
                            AddEquipmentEntityMethod.Invoke(avatar, new object[4] { orCreateTintedEntity, false, -1, -1 });
                            flag = true;
                        }
                    }
                }
                if (flag)
                {
                    avatar.IsDirty = true;
                    return false;
                }
            }
            catch (Exception ex)
            {
                if (!_loggedError)
                {
                    _loggedError = true;
                    ModEntry modEntry = Main.ModEntry;
                    if (modEntry != null)
                    {
                        modEntry.Logger.Warning("EquipmentVisualTintPatch Add fallback: " + ex.Message);
                    }
                }
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(UnitEntityView), "RemoveItemEquipment", new Type[]
    {
        typeof(ItemEntity),
        typeof(UnitEntityData),
        typeof(Character)
    })]
    internal static class RemovePatch
    {
        private static bool Prefix(ItemEntity item, UnitEntityData unit, Character avatar)
        {
            if ((UnityEngine.Object)(object)avatar == null || unit == null || !IsTargetItem(item) || RemoveEquipmentEntityMethod == null)
            {
                return true;
            }
            KingmakerEquipmentEntity equipmentEntity = item.EquipmentEntity;
            if (equipmentEntity == null)
            {
                return true;
            }
            try
            {
                EquipmentEntityLink[] links = equipmentEntity.GetLinks(unit.Gender, ResolveRace(unit));
                if (links == null || links.Length == 0)
                {
                    return true;
                }
                for (int i = 0; i < links.Length; i++)
                {
                    EquipmentEntity equipmentEntity2 = links[i]?.Load();
                    if (!(equipmentEntity2 == null))
                    {
                        if (ClonedCache.TryGetValue(equipmentEntity2.GetInstanceID(), out var value) && value != null)
                        {
                            RemoveEquipmentEntityMethod.Invoke(avatar, new object[2] { value, false });
                        }
                        RemoveEquipmentEntityMethod.Invoke(avatar, new object[2] { equipmentEntity2, false });
                    }
                }
                avatar.IsDirty = true;
                return false;
            }
            catch (Exception ex)
            {
                if (!_loggedError)
                {
                    _loggedError = true;
                    ModEntry modEntry = Main.ModEntry;
                    if (modEntry != null)
                    {
                        modEntry.Logger.Warning("EquipmentVisualTintPatch Remove fallback: " + ex.Message);
                    }
                }
            }
            return true;
        }
    }

    private static BlueprintGuid _spidersHelmGuid = BlueprintGuid.Parse("d9c2788a8fc4594b80571a63934fb3e4");

    private static readonly Dictionary<int, EquipmentEntity> ClonedCache = new Dictionary<int, EquipmentEntity>();

    private static readonly Dictionary<int, Texture2D> TextureCache = new Dictionary<int, Texture2D>();

    private static readonly MethodInfo GetActualRaceMethod = AccessTools.Method(typeof(UnitEntityView), "GetActualRace", new Type[1] { typeof(UnitEntityData) });

    private static readonly MethodInfo AddEquipmentEntityMethod = AccessTools.Method(typeof(Character), "AddEquipmentEntity", new Type[4]
    {
        typeof(EquipmentEntity),
        typeof(bool),
        typeof(int),
        typeof(int)
    });

    private static readonly MethodInfo RemoveEquipmentEntityMethod = AccessTools.Method(typeof(Character), "RemoveEquipmentEntity", new Type[2]
    {
        typeof(EquipmentEntity),
        typeof(bool)
    });

    private static bool _loggedError;

    internal static void Init(ModData data)
    {
        if (data == null)
        {
            return;
        }
        foreach (ItemDef item in data.Items)
        {
            if (item != null && string.Equals(item.Slug, "spiders-helm", StringComparison.Ordinal) && item.ItemGuid != BlueprintGuid.Empty)
            {
                _spidersHelmGuid = item.ItemGuid;
                break;
            }
        }
    }

    private static bool IsTargetItem(ItemEntity item)
    {
        if (!Main.Enabled || item == null)
        {
            return false;
        }
        BlueprintItem blueprintItem = item.VisualSourceItemBlueprint ?? item.Blueprint;
        if (blueprintItem != null)
        {
            return blueprintItem.AssetGuid == _spidersHelmGuid;
        }
        return false;
    }

    private static Race ResolveRace(UnitEntityData unit)
    {
        if (GetActualRaceMethod != null)
        {
            try
            {
                return (Race)GetActualRaceMethod.Invoke(null, new object[1] { unit });
            }
            catch
            {
            }
        }
        return (unit?.Descriptor?.Progression?.Race?.RaceId).GetValueOrDefault();
    }

    private static EquipmentEntity GetOrCreateTintedEntity(EquipmentEntity orig)
    {
        if (orig == null)
        {
            return null;
        }
        int instanceID = orig.GetInstanceID();
        if (ClonedCache.TryGetValue(instanceID, out var value) && value != null)
        {
            return value;
        }
        EquipmentEntity equipmentEntity = UnityEngine.Object.Instantiate(orig);
        equipmentEntity.hideFlags = HideFlags.HideAndDontSave;
        equipmentEntity.name = orig.name + "_HEM_SpiderDarkCyan";
        equipmentEntity.ColorPresets = null;
        if (equipmentEntity.BodyParts != null)
        {
            for (int i = 0; i < equipmentEntity.BodyParts.Count; i++)
            {
                BodyPart bodyPart = equipmentEntity.BodyParts[i];
                if (bodyPart?.Textures == null)
                {
                    continue;
                }
                for (int j = 0; j < bodyPart.Textures.Count; j++)
                {
                    CharacterTextureDescription characterTextureDescription = bodyPart.Textures[j];
                    if (characterTextureDescription != null && characterTextureDescription.Channel == CharacterTextureChannel.Diffuse)
                    {
                        if (characterTextureDescription.DiffuseTexture != null)
                        {
                            characterTextureDescription.DiffuseTexture = GetOrCreateTintedTexture(characterTextureDescription.DiffuseTexture);
                        }
                        if (characterTextureDescription.ActiveTexture != null)
                        {
                            characterTextureDescription.ActiveTexture = GetOrCreateTintedTexture(characterTextureDescription.ActiveTexture);
                        }
                    }
                }
            }
        }
        ClonedCache[instanceID] = equipmentEntity;
        return equipmentEntity;
    }

    private static Texture2D GetOrCreateTintedTexture(Texture2D src)
    {
        if (src == null)
        {
            return null;
        }
        int instanceID = src.GetInstanceID();
        if (TextureCache.TryGetValue(instanceID, out var value) && value != null)
        {
            return value;
        }
        int width = src.width;
        int height = src.height;
        RenderTexture temporary = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture active = RenderTexture.active;
        Texture2D texture2D;
        try
        {
            Graphics.Blit(src, temporary);
            RenderTexture.active = temporary;
            texture2D = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: true, linear: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                name = src.name + "_HEM_DarkCyan",
                wrapMode = src.wrapMode,
                filterMode = src.filterMode,
                anisoLevel = src.anisoLevel
            };
            texture2D.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
        }
        finally
        {
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(temporary);
        }
        Color32[] pixels = texture2D.GetPixels32();
        for (int i = 0; i < pixels.Length; i++)
        {
            Color32 color = pixels[i];
            float num = 0.299f * (float)(int)color.r + 0.587f * (float)(int)color.g + 0.114f * (float)(int)color.b;
            float num2 = ((num > 95f) ? ((num - 95f) * 0.18f) : 0f);
            float f = num * 0.56f + (float)(int)color.r * 0.12f + num2 * 0.55f;
            float f2 = num * 0.72f + (float)(int)color.g * 0.14f + num2 * 0.85f;
            float f3 = num * 0.9f + (float)(int)color.b * 0.16f + 6f + num2 * 1.15f;
            pixels[i] = new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(f), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(f2), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(f3), 0, 255), color.a);
        }
        texture2D.SetPixels32(pixels);
        texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
        TextureCache[instanceID] = texture2D;
        return texture2D;
    }
}
