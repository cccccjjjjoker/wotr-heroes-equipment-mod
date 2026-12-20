using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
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
        private static bool Prepare() => add != null && remove != null;

        private static bool Prefix(ItemEntity item, UnitEntityData unit, Character avatar)
        {
            if (avatar == null || unit == null || add == null) return true;
            var look = EquipmentLook.For(item);
            if (look != null)
            {
                if (look.Hand || !Main.Enabled) return true;
                try
                {
                    var entity = item.EquipmentEntity;
                    if (entity == null) return true;
                    var pieces = entity.GetLinks(unit.Gender, ResolveRace(unit));
                    return pieces == null || pieces.Length == 0 || !look.Wear(pieces, avatar, add);
                }
                catch (Exception e) { look.Report(e.Message); return true; }
            }
            var palette = SelectPalette(item);
            if (palette == null)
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
                        EquipmentEntity orCreateTintedEntity = GetOrCreateTintedEntity(equipmentEntity2, palette);
                        if (orCreateTintedEntity != null)
                        {
                            add(avatar, orCreateTintedEntity, false, -1, -1);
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
        private static bool Prepare() => add != null && remove != null;

        private static bool Prefix(ItemEntity item, UnitEntityData unit, Character avatar)
        {
            if (avatar == null || unit == null || remove == null) return true;
            var look = EquipmentLook.For(item);
            if (look != null)
            {
                if (look.Hand) return true;
                try
                {
                    var entity = item.EquipmentEntity;
                    if (entity == null) return true;
                    var pieces = entity.GetLinks(unit.Gender, ResolveRace(unit));
                    return pieces == null || pieces.Length == 0 || !look.TakeOff(pieces, avatar, remove);
                }
                catch (Exception e) { look.Report(e.Message); return true; }
            }
            var palette = SelectPalette(item);
            if (palette == null)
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
                        if (palette.Models.TryGetValue(equipmentEntity2, out var value) && value != null)
                        {
                            remove(avatar, value, false);
                        }
                        remove(avatar, equipmentEntity2, false);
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

    // Separate palettes even when the game reuses a source asset for both helmets.
    private sealed class Palette
    {
        internal readonly bool Bronze;
        internal readonly ConditionalWeakTable<EquipmentEntity, EquipmentEntity> Models = new();
        internal readonly ConditionalWeakTable<Texture2D, Texture2D> Textures = new();
        internal Palette(bool bronze) => Bronze = bronze;
    }
    private static readonly Palette Cyan = new(false), Bronze = new(true);
    private static readonly HashSet<BlueprintGuid> Targets = new();
    private static BlueprintGuid spider, crag;
    private static Func<UnitEntityData, Race> race;
    private static Action<Character, EquipmentEntity, bool, int, int> add;
    private static Action<Character, EquipmentEntity, bool> remove;
    private static bool _loggedError;

    internal static bool Bind()
    {
        try
        {
            var signature = new[] { typeof(ItemEntity), typeof(UnitEntityData), typeof(Character) };
            foreach (var name in new[] { "AddItemEquipment", "RemoveItemEquipment" })
                if (AccessTools.DeclaredMethod(typeof(UnitEntityView), name, signature) == null)
                    throw new MissingMethodException(typeof(UnitEntityView).FullName, name);
            var get = AccessTools.Method(typeof(UnitEntityView), "GetActualRace", new[] { typeof(UnitEntityData) });
            var attach = AccessTools.Method(typeof(Character), "AddEquipmentEntity",
                new[] { typeof(EquipmentEntity), typeof(bool), typeof(int), typeof(int) });
            var detach = AccessTools.Method(typeof(Character), "RemoveEquipmentEntity",
                new[] { typeof(EquipmentEntity), typeof(bool) });
            race = (Func<UnitEntityData, Race>)Delegate.CreateDelegate(typeof(Func<UnitEntityData, Race>), get);
            add = (Action<Character, EquipmentEntity, bool, int, int>)Delegate.CreateDelegate(
                typeof(Action<Character, EquipmentEntity, bool, int, int>), attach);
            remove = (Action<Character, EquipmentEntity, bool>)Delegate.CreateDelegate(
                typeof(Action<Character, EquipmentEntity, bool>), detach);
            return true;
        }
        catch (Exception ex)
        {
            add = null;
            remove = null;
            Main.ModEntry?.Logger.Warning("Equipment tint unavailable, using native visuals: " + ex.Message);
            return false;
        }
    }

    internal static void Init(ModData data, HeroesEquipmentExpansion.ModData extra)
    {
        spider = BlueprintGuid.Parse("d9c2788a8fc4594b80571a63934fb3e4");
        crag = BlueprintGuid.Parse("1c9941ee972e5143bd7e7b8d21975c2c");
        foreach (var item in data.Items)
            if (item?.Slug == "spiders-helm" && item.ItemGuid != BlueprintGuid.Empty) spider = item.ItemGuid;
        foreach (var item in extra.Items)
            if (item?.Slug == "crag-hack-helmet" && item.ItemGuid != BlueprintGuid.Empty) crag = item.ItemGuid;
        Targets.Clear();
        Targets.Add(spider);
        Targets.Add(crag);
        Bind();
    }

    internal static int Style(BlueprintGuid id)
    {
        if (ChainCasting.Options.IndexTintItems && !Targets.Contains(id)) return 0;
        return id == spider ? 1 : id == crag ? 2 : 0;
    }

    private static Palette SelectPalette(ItemEntity item)
    {
        if (!Main.Enabled || item == null) return null;
        var bp = item.VisualSourceItemBlueprint ?? item.Blueprint;
        if (bp == null) return null;
        return Style(bp.AssetGuid) switch { 1 => Cyan, 2 => Bronze, _ => null };
    }

    private static Race ResolveRace(UnitEntityData unit)
    {
        try { return race(unit); }
        catch { return (unit?.Descriptor?.Progression?.Race?.RaceId).GetValueOrDefault(); }
    }

    private static EquipmentEntity GetOrCreateTintedEntity(EquipmentEntity orig, Palette palette)
    {
        if (orig == null)
        {
            return null;
        }
        if (palette.Models.TryGetValue(orig, out var value) && value != null)
        {
            return value;
        }
        EquipmentEntity equipmentEntity = UnityEngine.Object.Instantiate(orig);
        equipmentEntity.hideFlags = HideFlags.HideAndDontSave;
        equipmentEntity.name = orig.name + (palette.Bronze ? "_HEE_CragBronze" : "_HEM_SpiderDarkCyan");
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
                            characterTextureDescription.DiffuseTexture = GetOrCreateTintedTexture(characterTextureDescription.DiffuseTexture, palette);
                        }
                        if (characterTextureDescription.ActiveTexture != null)
                        {
                            characterTextureDescription.ActiveTexture = GetOrCreateTintedTexture(characterTextureDescription.ActiveTexture, palette);
                        }
                    }
                }
            }
        }
        palette.Models.Remove(orig);
        palette.Models.Add(orig, equipmentEntity);
        return equipmentEntity;
    }

    private static Texture2D GetOrCreateTintedTexture(Texture2D src, Palette palette)
    {
        if (src == null)
        {
            return null;
        }
        if (palette.Textures.TryGetValue(src, out var value) && value != null)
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
                name = src.name + (palette.Bronze ? "_HEE_Bronze" : "_HEM_DarkCyan"),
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
            float f = palette.Bronze ? num * 1.42f + 22f : num * 0.56f + (float)(int)color.r * 0.12f + num2 * 0.55f;
            float f2 = palette.Bronze ? num * 0.98f + 10f : num * 0.72f + (float)(int)color.g * 0.14f + num2 * 0.85f;
            float f3 = palette.Bronze ? num * 0.54f + 2f : num * 0.9f + (float)(int)color.b * 0.16f + 6f + num2 * 1.15f;
            pixels[i] = new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(f), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(f2), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(f3), 0, 255), color.a);
        }
        texture2D.SetPixels32(pixels);
        texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
        palette.Textures.Remove(src);
        palette.Textures.Add(src, texture2D);
        return texture2D;
    }
}
