using System;
using System.Collections.Generic;
using HarmonyLib;
using Kingmaker.Items;
using Kingmaker.ResourceLinks;
using Kingmaker.ResourceManagement;
using Kingmaker.View.Equipment;
using Kingmaker.Visual.CharacterSystem;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HeroesEquipmentMod;

internal sealed partial class EquipmentLook
{
    // Separate caches for each item even if the scythe or bracer model is shared.
    private readonly Dictionary<string, EquipmentEntity> entities = new();
    // Clones share normal maps and renderer prefabs. Keep their source alive for
    // the same lifetime, once per race-specific link rather than once per wearer.
    private readonly Dictionary<string, BundledResourceHandle<EquipmentEntity>> sources = new();
    private readonly Dictionary<string, Texture2D> textures = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Material, Material> materials = new();
    private bool warned;
    private string Suffix => "_HEM_" + Number;

    // CharacterAtlas.Build skips the diffuse pass for shadow-masked textures without a final _D.
    internal static string TintedTextureName(string name, string suffix) =>
        name.EndsWith("_D", StringComparison.Ordinal) ? name.Insert(name.Length - 2, suffix) : name + suffix;

    internal static EquipmentLook For(ItemEntity item)
    {
        if (item == null) return null;
        var source = item.VisualSourceItemBlueprint ?? item.Blueprint;
        return source == null ? null : Find(source.AssetGuid);
    }

    internal void Report(string problem)
    {
        if (warned) return;
        warned = true;
        Main.ModEntry?.Logger.Warning("[appearance] " + Number + " / " + Item + " using native fallback: " + problem);
    }

    // Load only this item's masks on a cache miss. The decompressed maps live for
    // one outfit/model construction, and no work is scheduled on the update loop.
    private Texture2D ColorTexture(Texture2D src, ref Dictionary<string, Map> maps, string maskFor = null)
    {
        if (!src) return src;
        string name = src.name;
        if (textures.TryGetValue(name, out var cached) && cached) return cached;
        maps ??= ReadMaps();
        if (!maps.TryGetValue(maskFor ?? name, out var map)) return src;
        // Packed material data is linear. Reuse the diffuse UV zones without applying sRGB conversion.
        bool isMask = maskFor != null;
        int width = src.width, height = src.height;
        var active = RenderTexture.active;
        var temp = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32,
            isMask ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
        Texture2D result = null;
        try
        {
            Graphics.Blit(src, temp);
            RenderTexture.active = temp;
            result = new Texture2D(width, height, TextureFormat.RGBA32, src.mipmapCount > 1, isMask)
            {
                name = TintedTextureName(name, Suffix), hideFlags = HideFlags.HideAndDontSave,
                wrapMode = src.wrapMode, filterMode = src.filterMode, anisoLevel = src.anisoLevel
            };
            result.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
            var pixels = result.GetPixels32();
            Apply(map, pixels, width, height, isMask);
            result.SetPixels32(pixels);
            result.Apply(true, true);
            textures[name] = result;
            return result;
        }
        catch
        {
            if (result) Object.Destroy(result);
            throw;
        }
        finally
        {
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(temp);
        }
    }

    private static readonly string[] DiffuseSlots = { "_BaseMap", "_MainTex" };

    private Material ColorMaterial(Material src, ref Dictionary<string, Map> maps)
    {
        if (!src) return src;
        if (materials.TryGetValue(src, out var cached) && cached) return cached;
        Material copy = null;
        try
        {
            foreach (string slot in DiffuseSlots)
            {
                if (!src.HasProperty(slot) || src.GetTexture(slot) is not Texture2D diffuse) continue;
                var colored = ColorTexture(diffuse, ref maps);
                if (colored == diffuse) continue;
                copy ??= new Material(src) { name = src.name + Suffix, hideFlags = HideFlags.HideAndDontSave };
                copy.SetTexture(slot, colored);
            }
            if (!copy) return src;
            materials[src] = copy;
            return copy;
        }
        catch
        {
            if (copy) Object.Destroy(copy);
            throw;
        }
    }

    private void PaintHeld(GameObject instance, ref Dictionary<string, Map> maps)
    {
        if (!instance) return;
        foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer is not (MeshRenderer or SkinnedMeshRenderer)) continue;
            var slots = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < slots.Length; i++)
            {
                var colored = ColorMaterial(slots[i], ref maps);
                if (slots[i] == colored) continue;
                slots[i] = colored;
                changed = true;
            }
            if (changed) renderer.sharedMaterials = slots;
        }
    }

    // The ornate glaive donor has an identity mesh rotation. Match the fauchard's
    // quarter turn around its shaft, keeping both grip and off-hand IK unchanged.
    private static void AlignStormFauchard(GameObject instance)
    {
        if (!instance) return;
        Transform root = instance.transform;
        Transform blade = root.Find("THW_GlaiveOrnate");
        if (!blade || Quaternion.Angle(blade.localRotation, Quaternion.identity) > 0.01f) return;
        Quaternion turn = Quaternion.AngleAxis(90f, Vector3.up);
        blade.localRotation = turn;
        for (int i = 0; i < root.childCount; i++)
        {
            var child = root.GetChild(i);
            if (!child.name.StartsWith("Locator_Weapon", StringComparison.Ordinal)) continue;
            child.localPosition = turn * child.localPosition;
            child.localRotation = turn * child.localRotation;
        }
    }

    [HarmonyPatch(typeof(UnitViewHandSlotData), "RecreateModel", new Type[] { })]
    private static class OnModelCreated
    {
        private static void Postfix(UnitViewHandSlotData __instance)
        {
            StaffEffects.Bind(__instance.VisualModel);
            if (!Main.Enabled) return;
            EquipmentLook look = null;
            try
            {
                look = For(__instance.VisibleItem);
                if (look == null || !look.Hand) return;
                if (look.Number == 11) AlignStormFauchard(__instance.VisualModel);
                Dictionary<string, Map> maps = null;
                look.PaintHeld(__instance.VisualModel, ref maps);
                look.PaintHeld(__instance.SheathVisualModel, ref maps);
                if (look.textures.Count == 0 && __instance.IsInHand && __instance.VisualModel)
                    look.Report("held texture not found");
            }
            catch (Exception e) { look?.Report(e.Message); }
        }
    }

    private EquipmentEntity BuildBody(EquipmentEntity source, ref Dictionary<string, Map> maps)
    {
        var copy = Object.Instantiate(source);
        try
        {
            copy.name = source.name + Suffix;
            copy.hideFlags = HideFlags.HideAndDontSave;
            copy.ColorPresets = null;
            if (copy.BodyParts != null)
            foreach (var part in copy.BodyParts)
            {
                if (part?.Textures == null) continue;
                foreach (var t in part.Textures)
                {
                    if (t == null || t.Channel != CharacterTextureChannel.Diffuse || !t.DiffuseActive) continue;
                    var diffuse = ColorTexture(t.DiffuseTexture, ref maps);
                    var active = ColorTexture(t.ActiveTexture, ref maps);
                    if (diffuse == t.DiffuseTexture && active == t.ActiveTexture) continue;
                    // Look 28 shares this helmet texture. Only the Guardian's Helm gets polished steel.
                    if (Number == 47 && t.MaskTexture && t.MaskTexture.name == "HH_FullplateDragonscale_M")
                        t.MaskTexture = ColorTexture(t.MaskTexture, ref maps, "HH_FullplateDragonscale_D");
                    t.DiffuseTexture = diffuse;
                    t.ActiveTexture = active ? active : diffuse;
                    t.UseRamp1Mask = t.UseRamp2Mask = t.UseDefaultMask1 = t.UseDefaultMask2 = false;
                }
            }
            if (copy.OutfitParts != null)
            foreach (var outfit in copy.OutfitParts)
            {
                if (outfit == null) continue;
                var material = ColorMaterial(outfit.material, ref maps);
                if (material == outfit.material) continue;
                outfit.material = material;
                outfit.DiffuseTexture = ColorTexture(outfit.DiffuseTexture, ref maps);
                // Prevent a baked cape palette from superseding the selected material.
                copy.BakedTextures = null;
            }
            return copy;
        }
        catch
        {
            Object.Destroy(copy);
            throw;
        }
    }

    internal bool Wear(EquipmentEntityLink[] links, Character avatar, Action<Character, EquipmentEntity, bool, int, int> add)
    {
        Dictionary<string, Map> maps = null;
        // Resolve all race/sex links first so an unavailable one can fall back as a unit.
        foreach (var link in links)
        {
            if (link == null || string.IsNullOrEmpty(link.AssetId)) return false;
            if (entities.TryGetValue(link.AssetId, out var known) && known) continue;
            var handle = BundledResourceHandle<EquipmentEntity>.Request(link.AssetId);
            if (handle == null) return false;
            try
            {
                var source = handle.Object;
                if (!source) return false;
                entities[link.AssetId] = BuildBody(source, ref maps);
                if (sources.TryGetValue(link.AssetId, out var old)) old.Dispose();
                sources[link.AssetId] = handle;
                handle = null;
            }
            finally { handle?.Dispose(); }
        }
        if (textures.Count == 0) { Report("outfit textures not found"); return false; }
        foreach (var link in links) add(avatar, entities[link.AssetId], false, -1, -1);
        return true;
    }

    internal bool TakeOff(EquipmentEntityLink[] links, Character avatar, Action<Character, EquipmentEntity, bool> remove)
    {
        bool removed = false;
        foreach (var link in links)
            if (link != null && !string.IsNullOrEmpty(link.AssetId) &&
                entities.TryGetValue(link.AssetId, out var copy) && copy && avatar.EquipmentEntities.Contains(copy))
            {
                remove(avatar, copy, false);
                removed = true;
            }
        return removed && textures.Count > 0;
    }

    internal static void Release()
    {
        foreach (var look in All)
        {
            foreach (var copy in look.entities.Values) if (copy) Object.Destroy(copy);
            foreach (var mat in look.materials.Values) if (mat) Object.Destroy(mat);
            foreach (var tex in look.textures.Values) if (tex) Object.Destroy(tex);
            foreach (var handle in look.sources.Values) handle.Dispose();
            look.sources.Clear();
            look.entities.Clear();
            look.materials.Clear();
            look.textures.Clear();
        }
    }
}
